using System;
using System.Collections;
using JewelForge.Core;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>
    /// Composition root of the game scene. Creates the domain <see cref="GameSession"/> from
    /// config and connects it to the view, input and HUD through events. It holds no rules.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        [SerializeField] private GameConfig config;
        [SerializeField] private BoardView boardView;
        [SerializeField] private BoardInputHandler inputHandler;
        [SerializeField] private HudView hud;
        [SerializeField] private CameraFitter cameraFitter;

        private GameSession _session;
        private Coroutine _playback;
        private int _levelIndex;
        private float _idleTime;

        /// <summary>Raised after a swap's playback finished and the session decided the next state.</summary>
        public event Action<SwapResult> SwapPlaybackCompleted;

        public GameSession Session => _session;
        public BoardView BoardView => boardView;
        public HudView Hud => hud;
        public GameConfig Config => config;
        public int LevelIndex => _levelIndex;
        public bool IsPlayingBack => _playback != null;

        private void Awake()
        {
            if (config == null || boardView == null || inputHandler == null || hud == null)
            {
                Debug.LogError($"{name}: GameController is missing references; the game cannot start.", this);
                enabled = false;
                return;
            }

            if (config.LevelCount == 0)
            {
                Debug.LogError($"{name}: '{config.name}' has no levels; the game cannot start.", this);
                enabled = false;
                return;
            }

            _session = new GameSession(config.CreateSessionSettings(_levelIndex));
            boardView.Initialize(config.TileTheme, config.Animation);
            hud.Initialize(config.TileTheme);

            _session.GameStarted += OnGameStarted;
            _session.ScoreChanged += hud.SetScore;
            _session.MovesChanged += hud.SetMoves;
            _session.GoalsChanged += hud.SetGoals;
            _session.StateChanged += OnStateChanged;
            inputHandler.SwapRequested += OnSwapRequested;
            inputHandler.SelectionChanged += OnSelectionChanged;
            hud.RestartRequested += RestartGame;
            hud.NextLevelRequested += LoadNextLevel;
            hud.PreviousLevelRequested += LoadPreviousLevel;
        }

        private void Start()
        {
            if (_session != null) StartNewGame(config.NextSeed());
        }

        private void Update()
        {
            if (_session == null || _session.State != GameState.Idle || boardView.IsHintVisible) return;

            _idleTime += Time.deltaTime;
            if (_idleTime >= config.Animation.hintDelay) ShowHint();
        }

        private void OnDestroy()
        {
            if (_session == null) return;

            _session.GameStarted -= OnGameStarted;
            _session.ScoreChanged -= hud.SetScore;
            _session.MovesChanged -= hud.SetMoves;
            _session.GoalsChanged -= hud.SetGoals;
            _session.StateChanged -= OnStateChanged;
            inputHandler.SwapRequested -= OnSwapRequested;
            inputHandler.SelectionChanged -= OnSelectionChanged;
            hud.RestartRequested -= RestartGame;
            hud.NextLevelRequested -= LoadNextLevel;
            hud.PreviousLevelRequested -= LoadPreviousLevel;
        }

        /// <summary>Restarts the current level with a specific seed. Ignored while a swap is being played back.</summary>
        public bool StartNewGame(int seed)
        {
            return LoadLevel(_levelIndex, seed);
        }

        /// <summary>Starts a level by index with a specific seed. Ignored while a swap is being played back.</summary>
        public bool LoadLevel(int levelIndex, int seed)
        {
            if (_session == null || _session.State == GameState.Resolving) return false;
            if (levelIndex < 0 || levelIndex >= config.LevelCount) return false;

            GameSessionSettings settings = levelIndex == _levelIndex ? _session.Settings : config.CreateSessionSettings(levelIndex);
            _levelIndex = levelIndex;
            hud.HideGameOver();
            _session.StartNewGame(settings, seed);
            return true;
        }

        public void RestartGame() => StartNewGame(config.NextSeed());

        public void LoadNextLevel() => LoadLevel(_levelIndex + 1, config.NextSeed());

        public void LoadPreviousLevel() => LoadLevel(_levelIndex - 1, config.NextSeed());

        /// <summary>Shows the session's suggested move now (normally after an idle delay). Returns false when there is none.</summary>
        public bool ShowHint()
        {
            _idleTime = 0f;
            if (_session == null || !_session.TryGetHint(out SwapMove hint)) return false;

            boardView.ShowHint(hint);
            return true;
        }

        /// <summary>Entry point for swaps from input (and from tests/tools). Returns the domain result.</summary>
        public SwapResult RequestSwap(GridPosition from, GridPosition to)
        {
            SwapResult result = _session.RequestSwap(from, to);
            if (result.RequiresPlayback)
            {
                _playback = StartCoroutine(PlayBack(result));
            }

            return result;
        }

        private void OnSwapRequested(GridPosition from, GridPosition to)
        {
            RequestSwap(from, to);
        }

        private void OnSelectionChanged(GridPosition? selection)
        {
            _idleTime = 0f;
            boardView.SetSelection(selection);
        }

        private IEnumerator PlayBack(SwapResult result)
        {
            yield return boardView.PlaySwap(result);
            _playback = null;
            _session.CompleteResolution();
            SwapPlaybackCompleted?.Invoke(result);
        }

        private void OnGameStarted(GameSession session)
        {
            LevelConfig level = config.GetLevel(_levelIndex);
            boardView.Build(session.Board);
            hud.SetLevel(_levelIndex, config.LevelCount, level.DisplayName);
            hud.SetSeed(session.Seed);
            if (cameraFitter != null) cameraFitter.Fit(boardView.GetWorldBounds());
        }

        private void OnStateChanged(GameState previous, GameState current)
        {
            _idleTime = 0f;
            inputHandler.IsLocked = current != GameState.Idle;
            hud.SetRestartInteractable(current != GameState.Resolving);

            if (current == GameState.Won || current == GameState.Lost)
            {
                hud.ShowGameOver(current == GameState.Won, _session.Score);
            }
        }
    }
}
