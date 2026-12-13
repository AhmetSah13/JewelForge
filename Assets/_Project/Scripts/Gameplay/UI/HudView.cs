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
        }

        private const string GoalDoneLabel = "Done";

        [Header("Top bar")]
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text targetText;
        [SerializeField] private TMP_Text movesText;
        [Tooltip("Fill bar for score-goal progress; its anchorMax.x is driven from 0 to 1. Its parent is hidden without a score goal.")]
        [SerializeField] private RectTransform progressFill;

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
        [SerializeField] private UnityEngine.UI.Button previousLevelButton;
        [SerializeField] private UnityEngine.UI.Button nextLevelButton;

        [Header("Game over")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private TMP_Text gameOverTitle;
        [SerializeField] private TMP_Text gameOverScore;
        [SerializeField] private UnityEngine.UI.Button playAgainButton;
        [SerializeField] private UnityEngine.UI.Button gameOverNextButton;
        [Tooltip("Horizontal offset of the two game-over buttons when both are shown.")]
        [SerializeField, Min(0f)] private float gameOverButtonSpread = 220f;

        [Header("Feel")]
        [Tooltip("Seconds for the score counter to roll up to a new value.")]
        [SerializeField, Min(0f)] private float scoreRollDuration = 0.5f;

        private TileTheme _theme;
        private int _targetScore;
        private int _score;
        private float _displayedScore;
        private float _rollSpeed;
        private bool _hasNextLevel;
        private bool _hasPreviousLevel;
        private bool _navigationInteractable = true;

        public event Action RestartRequested;
        public event Action NextLevelRequested;
        public event Action PreviousLevelRequested;

        public int DisplayedScore => Mathf.RoundToInt(_displayedScore);
        public bool IsGameOverVisible => gameOverPanel != null && gameOverPanel.activeSelf;
        public bool IsNextLevelOfferedOnGameOver => IsGameOverVisible && gameOverNextButton != null && gameOverNextButton.gameObject.activeSelf;
        public string LevelLabel => levelText != null ? levelText.text : string.Empty;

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
            AddListener(nextLevelButton, OnNextClicked);
            AddListener(gameOverNextButton, OnNextClicked);
            AddListener(previousLevelButton, OnPreviousClicked);
            HideGameOver();
        }

        private void OnDestroy()
        {
            RemoveListener(restartButton, OnRestartClicked);
            RemoveListener(playAgainButton, OnRestartClicked);
            RemoveListener(nextLevelButton, OnNextClicked);
            RemoveListener(gameOverNextButton, OnNextClicked);
            RemoveListener(previousLevelButton, OnPreviousClicked);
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
                _rollSpeed = Mathf.Max(1f, (score - _displayedScore) / scoreRollDuration);
            }

            RefreshScore();
        }

        public void SetMoves(int moves)
        {
            if (movesText != null) movesText.text = moves.ToString(CultureInfo.InvariantCulture);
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

            _hasPreviousLevel = index > 0;
            _hasNextLevel = index < count - 1;
            RefreshNavigation();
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
                if (chip.count != null)
                {
                    chip.count.text = progress.IsComplete ? GoalDoneLabel : progress.Remaining.ToString("N0", CultureInfo.InvariantCulture);
                    chip.count.color = progress.IsComplete ? goalDoneColor : goalTextColor;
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

        public void SetRestartInteractable(bool interactable)
        {
            if (restartButton != null) restartButton.interactable = interactable;
            _navigationInteractable = interactable;
            RefreshNavigation();
        }

        public void ShowGameOver(bool won, int finalScore)
        {
            if (gameOverPanel == null) return;

            gameOverPanel.SetActive(true);
            if (gameOverTitle != null) gameOverTitle.text = won ? "Level Complete!" : "Out of Moves";
            if (gameOverScore != null) gameOverScore.text = "Score " + finalScore.ToString("N0", CultureInfo.InvariantCulture);

            bool offerNext = won && _hasNextLevel && gameOverNextButton != null;
            if (gameOverNextButton != null) gameOverNextButton.gameObject.SetActive(offerNext);
            if (playAgainButton != null)
            {
                var rect = (RectTransform)playAgainButton.transform;
                rect.anchoredPosition = new Vector2(offerNext ? -gameOverButtonSpread : 0f, rect.anchoredPosition.y);
            }
        }

        public void HideGameOver()
        {
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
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

        private void RefreshNavigation()
        {
            if (previousLevelButton != null) previousLevelButton.interactable = _navigationInteractable && _hasPreviousLevel;
            if (nextLevelButton != null) nextLevelButton.interactable = _navigationInteractable && _hasNextLevel;
        }

        private void OnRestartClicked() => RestartRequested?.Invoke();
        private void OnNextClicked() => NextLevelRequested?.Invoke();
        private void OnPreviousClicked() => PreviousLevelRequested?.Invoke();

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
