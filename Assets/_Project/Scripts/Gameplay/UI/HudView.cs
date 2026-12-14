using System;
using System.Collections.Generic;
using System.Globalization;
using JewelForge.Core;
using TMPro;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>
    /// Score, moves, goals, level navigation, restart and game-over panel. Purely presentational:
    /// it shows values pushed to it and raises events for the buttons.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        /// <summary>One goal slot: icon plus remaining count, hidden when the level has fewer goals.</summary>
        [Serializable]
        public struct GoalChip
        {
            public GameObject root;
            public UnityEngine.UI.Image icon;
            public TMP_Text count;
            [Tooltip("Check mark shown instead of the icon once the goal is complete.")]
            public GameObject doneMark;
            public PunchScale punch;
        }

        private const string GoalDoneLabel = "Done";

        [Header("Top bar")]
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text targetText;
        [SerializeField] private TMP_Text movesText;
        [Tooltip("Fill bar for score-goal progress; its anchorMax.x is driven from 0 to 1. Its parent is hidden without a score goal.")]
        [SerializeField] private RectTransform progressFill;
        [SerializeField] private PunchScale movesPunch;
        [SerializeField] private PunchScale scorePunch;
        [Tooltip("Moves left at which the counter turns to the warning colour and pulses on every move.")]
        [SerializeField, Min(0)] private int lowMovesThreshold = 5;
        [SerializeField] private Color movesNormalColor = Color.white;
        [SerializeField] private Color movesWarningColor = new Color(1f, 0.42f, 0.42f, 1f);

        [Header("Goals")]
        [SerializeField] private GoalChip[] goalChips = Array.Empty<GoalChip>();
        [SerializeField] private Sprite scoreGoalIcon;
        [SerializeField] private Sprite blockerGoalIcon;
        [SerializeField] private Color goalTextColor = Color.white;
        [SerializeField] private Color goalDoneColor = new Color(0.45f, 0.9f, 0.5f, 1f);

        [Header("Bottom bar")]
        [SerializeField] private UnityEngine.UI.Button restartButton;
        [SerializeField] private TMP_Text seedText;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private UnityEngine.UI.Button levelsButton;
        [SerializeField] private UnityEngine.UI.Button settingsButton;

        [Header("Game over")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private TMP_Text gameOverTitle;
        [SerializeField] private TMP_Text gameOverScore;
        [Tooltip("Shown after a win that improved the level's best stars or score.")]
        [SerializeField] private TMP_Text gameOverNewBest;
        [SerializeField] private UnityEngine.UI.Image[] gameOverStars = Array.Empty<UnityEngine.UI.Image>();
        [SerializeField] private Color starEarnedColor = Color.white;
        [SerializeField] private Color starMissingColor = new Color(0.25f, 0.27f, 0.4f, 1f);
        [SerializeField] private UnityEngine.UI.Button playAgainButton;
        [SerializeField] private UnityEngine.UI.Button gameOverNextButton;
        [SerializeField] private UnityEngine.UI.Button gameOverLevelsButton;
        [Tooltip("Horizontal distance between the centres of neighbouring game-over buttons.")]
        [SerializeField, Min(0f)] private float gameOverButtonSpacing = 290f;
        [Tooltip("Seconds between the stars popping in on the game-over card.")]
        [SerializeField, Min(0f)] private float starRevealInterval = 0.35f;
        [SerializeField, Min(0.01f)] private float starRevealDuration = 0.3f;

        [Header("Feel")]
        [Tooltip("Seconds for the score counter to roll up to a new value.")]
        [SerializeField, Min(0f)] private float scoreRollDuration = 0.5f;

        private TileTheme _theme;
        private int _targetScore;
        private int _score;
        private float _displayedScore;
        private float _rollSpeed;
        private bool _hasNextLevel;
        private int _moves = -1;
        private Coroutine _starReveal;

        /// <summary>Restart from the bottom bar or "Retry" on the game-over card.</summary>
        public event Action RestartRequested;
        public event Action NextLevelRequested;
        /// <summary>Open the level selection screen.</summary>
        public event Action LevelsRequested;
        public event Action SettingsRequested;
        /// <summary>An earned star finished popping in on the game-over card (index 0-2).</summary>
        public event Action<int> StarRevealed;

        public int DisplayedScore => Mathf.RoundToInt(_displayedScore);
        public bool IsGameOverVisible => gameOverPanel != null && gameOverPanel.activeSelf;
        public bool IsNextLevelOfferedOnGameOver => IsGameOverVisible && gameOverNextButton != null && gameOverNextButton.gameObject.activeSelf;
        public string LevelLabel => levelText != null ? levelText.text : string.Empty;

        /// <summary>Stars lit on the game-over card (for tests and tools).</summary>
        public int ShownStars { get; private set; }
        public bool IsNewBestShown => IsGameOverVisible && gameOverNewBest != null && gameOverNewBest.gameObject.activeSelf;
        public UnityEngine.UI.Button RetryButton => playAgainButton;
        public UnityEngine.UI.Button GameOverNextButton => gameOverNextButton;
        public UnityEngine.UI.Button GameOverLevelsButton => gameOverLevelsButton;
        public UnityEngine.UI.Button LevelsButton => levelsButton;
        public UnityEngine.UI.Button SettingsButton => settingsButton;

        /// <summary>Text currently shown on each visible goal chip, in goal order (for tests and tools).</summary>
        public IReadOnlyList<string> GoalLabels
        {
            get
            {
                var labels = new List<string>();
                foreach (GoalChip chip in goalChips)
                {
                    if (chip.root != null && chip.root.activeSelf && chip.count != null) labels.Add(chip.count.text);
                }

                return labels;
            }
        }

        private void Awake()
        {
            AddListener(restartButton, OnRestartClicked);
            AddListener(playAgainButton, OnRestartClicked);
            AddListener(gameOverNextButton, OnNextClicked);
            AddListener(levelsButton, OnLevelsClicked);
            AddListener(gameOverLevelsButton, OnLevelsClicked);
            AddListener(settingsButton, OnSettingsClicked);
            HideGameOver();
        }

        private void OnDestroy()
        {
            RemoveListener(restartButton, OnRestartClicked);
            RemoveListener(playAgainButton, OnRestartClicked);
            RemoveListener(gameOverNextButton, OnNextClicked);
            RemoveListener(levelsButton, OnLevelsClicked);
            RemoveListener(gameOverLevelsButton, OnLevelsClicked);
            RemoveListener(settingsButton, OnSettingsClicked);
        }

        private void Update()
        {
            if (Mathf.Approximately(_displayedScore, _score)) return;

            _displayedScore = Mathf.MoveTowards(_displayedScore, _score, _rollSpeed * Time.deltaTime);
            RefreshScore();
        }

        /// <summary>Theme used for collect-goal icons.</summary>
        public void Initialize(TileTheme theme)
        {
            _theme = theme;
        }

        /// <summary>Rolls the counter up to a higher score; lower values (new game) apply instantly.</summary>
        public void SetScore(int score)
        {
            _score = score;
            if (score < _displayedScore || scoreRollDuration <= 0f)
            {
                _displayedScore = score;
            }
            else
            {
                if (scorePunch != null) scorePunch.Play(0.12f);
                _rollSpeed = Mathf.Max(1f, (score - _displayedScore) / scoreRollDuration);
            }

            RefreshScore();
        }

        public void SetMoves(int moves)
        {
            bool low = moves <= lowMovesThreshold;
            if (movesText != null)
            {
                movesText.text = moves.ToString(CultureInfo.InvariantCulture);
                movesText.color = low ? movesWarningColor : movesNormalColor;
            }

            // Pulse when a move is spent while few are left (not when a level starts).
            if (low && moves < _moves && movesPunch != null) movesPunch.Play(0.22f);
            _moves = moves;
        }

        public void SetSeed(int seed)
        {
            if (seedText != null) seedText.text = "Seed " + seed.ToString(CultureInfo.InvariantCulture);
        }

        public void SetLevel(int index, int count, string displayName)
        {
            if (levelText != null)
            {
                levelText.text = $"Level {index + 1}/{count}  {displayName}";
            }

            _hasNextLevel = index < count - 1;
        }

        /// <summary>Shows each goal's remaining amount; the score goal also drives the progress bar.</summary>
        public void SetGoals(IReadOnlyList<GoalProgress> goals)
        {
            _targetScore = 0;
            for (int i = 0; i < goalChips.Length; i++)
            {
                GoalChip chip = goalChips[i];
                bool used = i < goals.Count;
                if (chip.root != null) chip.root.SetActive(used);
                if (!used) continue;

                GoalProgress progress = goals[i];
                if (progress.Goal.Kind == GoalKind.Score) _targetScore = progress.Target;
                if (chip.icon != null) chip.icon.sprite = GoalIcon(progress.Goal);
                if (chip.doneMark != null) chip.doneMark.SetActive(progress.IsComplete);
                if (chip.count != null)
                {
                    string label = progress.IsComplete ? GoalDoneLabel : progress.Remaining.ToString("N0", CultureInfo.InvariantCulture);
                    // Acknowledge progress, but not the reset when a level starts (the remaining amount goes up then).
                    bool progressed = chip.count.text != label && (progress.IsComplete || progress.Remaining < progress.Target);
                    chip.count.text = label;
                    chip.count.color = progress.IsComplete ? goalDoneColor : goalTextColor;
                    if (progressed && chip.punch != null) chip.punch.Play(progress.IsComplete ? 0.25f : 0.14f);
                }
            }

            if (goals.Count > goalChips.Length)
            {
                Debug.LogWarning($"{name}: the level has {goals.Count} goals but the HUD shows {goalChips.Length}.", this);
            }

            bool hasScoreGoal = _targetScore > 0;
            if (targetText != null)
            {
                targetText.gameObject.SetActive(hasScoreGoal);
                targetText.text = "Target " + _targetScore.ToString("N0", CultureInfo.InvariantCulture);
            }

            if (progressFill != null && progressFill.parent != null) progressFill.parent.gameObject.SetActive(hasScoreGoal);
            RefreshScore();
        }

        /// <summary>Restart and level-selection buttons are disabled while a swap is played back.</summary>
        public void SetRestartInteractable(bool interactable)
        {
            if (restartButton != null) restartButton.interactable = interactable;
            if (levelsButton != null) levelsButton.interactable = interactable;
        }

        /// <param name="stars">Stars earned (0 for a loss).</param>
        /// <param name="newBest">True when the win improved the level's saved best stars or score.</param>
        public void ShowGameOver(bool won, int finalScore, int stars, bool newBest)
        {
            if (gameOverPanel == null) return;

            gameOverPanel.SetActive(true);
            if (gameOverTitle != null) gameOverTitle.text = won ? "Level Complete!" : "Out of Moves";
            if (gameOverScore != null) gameOverScore.text = "Score " + finalScore.ToString("N0", CultureInfo.InvariantCulture);
            if (gameOverNewBest != null) gameOverNewBest.gameObject.SetActive(won && newBest);

            ShownStars = won ? Mathf.Clamp(stars, 0, gameOverStars.Length) : 0;
            for (int i = 0; i < gameOverStars.Length; i++)
            {
                if (gameOverStars[i] == null) continue;
                gameOverStars[i].gameObject.SetActive(won);
                gameOverStars[i].color = i < ShownStars ? starEarnedColor : starMissingColor;
                // Earned stars pop in one after another; missing ones are shown dimmed straight away.
                gameOverStars[i].transform.localScale = i < ShownStars ? Vector3.zero : Vector3.one;
            }

            if (_starReveal != null) StopCoroutine(_starReveal);
            _starReveal = ShownStars > 0 ? StartCoroutine(RevealStars(ShownStars)) : null;

            bool offerNext = won && _hasNextLevel && gameOverNextButton != null;
            if (gameOverNextButton != null) gameOverNextButton.gameObject.SetActive(offerNext);
            LayOutGameOverButtons();
        }

        public void HideGameOver()
        {
            if (_starReveal != null) StopCoroutine(_starReveal);
            _starReveal = null;
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
        }

        private System.Collections.IEnumerator RevealStars(int count)
        {
            for (int i = 0; i < count; i++)
            {
                float wait = starRevealInterval;
                while (wait > 0f)
                {
                    wait -= Time.unscaledDeltaTime;
                    yield return null;
                }

                Transform star = gameOverStars[i] != null ? gameOverStars[i].transform : null;
                float elapsed = 0f;
                while (star != null && elapsed < starRevealDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    star.localScale = Vector3.one * Easing.OutBack(Mathf.Clamp01(elapsed / starRevealDuration));
                    yield return null;
                }

                if (star != null) star.localScale = Vector3.one;
                StarRevealed?.Invoke(i);
            }

            _starReveal = null;
        }

        private Sprite GoalIcon(LevelGoal goal)
        {
            switch (goal.Kind)
            {
                case GoalKind.Score: return scoreGoalIcon;
                case GoalKind.ClearBlockers: return blockerGoalIcon;
                case GoalKind.CollectTiles: return _theme != null && goal.TileType < _theme.Count ? _theme.GetSprite(goal.TileType) : null;
                default: return null;
            }
        }

        private void RefreshScore()
        {
            int shown = DisplayedScore;
            if (scoreText != null) scoreText.text = shown.ToString("N0", CultureInfo.InvariantCulture);
            if (progressFill != null && _targetScore > 0)
            {
                Vector2 anchorMax = progressFill.anchorMax;
                anchorMax.x = Mathf.Clamp01((float)shown / _targetScore);
                progressFill.anchorMax = anchorMax;
            }
        }

        /// <summary>Centres the visible game-over buttons (Levels, Retry, Next) on one row.</summary>
        private void LayOutGameOverButtons()
        {
            var visible = new List<RectTransform>(3);
            foreach (UnityEngine.UI.Button button in new[] { gameOverLevelsButton, playAgainButton, gameOverNextButton })
            {
                if (button != null && button.gameObject.activeSelf) visible.Add((RectTransform)button.transform);
            }

            float start = -0.5f * (visible.Count - 1) * gameOverButtonSpacing;
            for (int i = 0; i < visible.Count; i++)
            {
                visible[i].anchoredPosition = new Vector2(start + i * gameOverButtonSpacing, visible[i].anchoredPosition.y);
            }
        }

        private void OnRestartClicked() => RestartRequested?.Invoke();
        private void OnNextClicked() => NextLevelRequested?.Invoke();
        private void OnLevelsClicked() => LevelsRequested?.Invoke();
        private void OnSettingsClicked() => SettingsRequested?.Invoke();

        private static void AddListener(UnityEngine.UI.Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null) button.onClick.AddListener(action);
        }

        private static void RemoveListener(UnityEngine.UI.Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null) button.onClick.RemoveListener(action);
        }
    }
}
