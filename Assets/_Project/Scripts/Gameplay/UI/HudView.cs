using System;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>
    /// Score, moves, target progress, restart and game-over panel. Purely presentational:
    /// it shows values pushed to it and raises <see cref="RestartRequested"/>.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        [Header("Top bar")]
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text targetText;
        [SerializeField] private TMP_Text movesText;
        [Tooltip("Fill bar for score progress; its anchorMax.x is driven from 0 to 1.")]
        [SerializeField] private RectTransform progressFill;

        [Header("Bottom bar")]
        [SerializeField] private UnityEngine.UI.Button restartButton;
        [SerializeField] private TMP_Text seedText;

        [Header("Game over")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private TMP_Text gameOverTitle;
        [SerializeField] private TMP_Text gameOverScore;
        [SerializeField] private UnityEngine.UI.Button playAgainButton;

        [Header("Feel")]
        [Tooltip("Seconds for the score counter to roll up to a new value.")]
        [SerializeField, Min(0f)] private float scoreRollDuration = 0.5f;

        private int _targetScore = 1;
        private int _score;
        private float _displayedScore;
        private float _rollSpeed;

        public event Action RestartRequested;

        public int DisplayedScore => Mathf.RoundToInt(_displayedScore);
        public bool IsGameOverVisible => gameOverPanel != null && gameOverPanel.activeSelf;

        private void Awake()
        {
            if (restartButton != null) restartButton.onClick.AddListener(OnRestartClicked);
            if (playAgainButton != null) playAgainButton.onClick.AddListener(OnRestartClicked);
            HideGameOver();
        }

        private void OnDestroy()
        {
            if (restartButton != null) restartButton.onClick.RemoveListener(OnRestartClicked);
            if (playAgainButton != null) playAgainButton.onClick.RemoveListener(OnRestartClicked);
        }

        private void Update()
        {
            if (Mathf.Approximately(_displayedScore, _score)) return;

            _displayedScore = Mathf.MoveTowards(_displayedScore, _score, _rollSpeed * Time.deltaTime);
            RefreshScore();
        }

        public void SetTargetScore(int target)
        {
            _targetScore = Mathf.Max(1, target);
            if (targetText != null) targetText.text = "Target " + _targetScore.ToString("N0", CultureInfo.InvariantCulture);
            RefreshScore();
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

        public void SetRestartInteractable(bool interactable)
        {
            if (restartButton != null) restartButton.interactable = interactable;
        }

        public void ShowGameOver(bool won, int finalScore)
        {
            if (gameOverPanel == null) return;

            gameOverPanel.SetActive(true);
            if (gameOverTitle != null) gameOverTitle.text = won ? "Level Complete!" : "Out of Moves";
            if (gameOverScore != null) gameOverScore.text = "Score " + finalScore.ToString("N0", CultureInfo.InvariantCulture);
        }

        public void HideGameOver()
        {
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
        }

        private void RefreshScore()
        {
            int shown = DisplayedScore;
            if (scoreText != null) scoreText.text = shown.ToString("N0", CultureInfo.InvariantCulture);
            if (progressFill != null)
            {
                Vector2 anchorMax = progressFill.anchorMax;
                anchorMax.x = Mathf.Clamp01((float)shown / _targetScore);
                progressFill.anchorMax = anchorMax;
            }
        }

        private void OnRestartClicked()
        {
            RestartRequested?.Invoke();
        }
    }
}
