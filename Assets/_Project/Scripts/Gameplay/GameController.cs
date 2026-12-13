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

        /// <summary>Raised after a swap's playback finished and the session decided the next state.</summary>
        public event Action<SwapResult> SwapPlaybackCompleted;

        public GameSession Session => _session;
        public BoardView BoardView => boardView;
        public HudView Hud => hud;
        public bool IsPlayingBack => _playback != null;

        private void Awake()
        {
            if (config == null || boardView == null || inputHandler == null || hud == null)
            {
                Debug.LogError($"{name}: GameController is missing references; the game cannot start.", this);
                enabled = false;
                return;
            }

            _session = new GameSession(config.CreateSessionSettings());
            boardView.Initialize(config.TileTheme, config.Animation);

            _session.GameStarted += OnGameStarted;
            _session.ScoreChanged += hud.SetScore;
            _session.MovesChanged += hud.SetMoves;
            _session.StateChanged += OnStateChanged;
            inputHandler.SwapRequested += OnSwapRequested;
            inputHandler.SelectionChanged += boardView.SetSelection;
            hud.RestartRequested += RestartGame;
        }

        private void Start()
        {
            if (_session != null) StartNewGame(config.NextSeed());
        }

        private void OnDestroy()
        {
            if (_session == null) return;

            _session.GameStarted -= OnGameStarted;
            _session.ScoreChanged -= hud.SetScore;
            _session.MovesChanged -= hud.SetMoves;
            _session.StateChanged -= OnStateChanged;
            inputHandler.SwapRequested -= OnSwapRequested;
            inputHandler.SelectionChanged -= boardView.SetSelection;
            hud.RestartRequested -= RestartGame;
        }

        /// <summary>Starts a game with a specific seed. Ignored while a swap is being played back.</summary>
        public bool StartNewGame(int seed)
        {
            if (_session == null || _session.State == GameState.Resolving) return false;

            hud.HideGameOver();
            _session.StartNewGame(seed);
            return true;
        }

        public void RestartGame()
        {
            StartNewGame(config.NextSeed());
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

        private IEnumerator PlayBack(SwapResult result)
        {
            yield return boardView.PlaySwap(result);
            _playback = null;
            _session.CompleteResolution();
            SwapPlaybackCompleted?.Invoke(result);
        }

        private void OnGameStarted(GameSession session)
        {
            boardView.Build(session.Board);
            hud.SetTargetScore(session.Settings.TargetScore);
            hud.SetSeed(session.Seed);
            if (cameraFitter != null) cameraFitter.Fit(boardView.GetWorldBounds());
        }

        private void OnStateChanged(GameState previous, GameState current)
        {
            inputHandler.IsLocked = current != GameState.Idle;
            hud.SetRestartInteractable(current != GameState.Resolving);

            if (current == GameState.Won || current == GameState.Lost)
            {
                hud.ShowGameOver(current == GameState.Won, _session.Score);
            }
        }
    }
}
