using System;
using System.Collections;
using System.Collections.Generic;
using JewelForge.Core;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>
    /// Composition root of the game scene. Creates the domain <see cref="GameSession"/> from
    /// config and connects it to the view, input, HUD, level selection and saved progress through
    /// events. It holds no rules: unlocks, stars and best results come from the Core.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        private const int AndroidFrameRate = 60;

        [SerializeField] private GameConfig config;
        [SerializeField] private BoardView boardView;
        [SerializeField] private BoardInputHandler inputHandler;
        [SerializeField] private HudView hud;
        [SerializeField] private LevelSelectView levelSelect;
        [SerializeField] private CameraFitter cameraFitter;
        [SerializeField] private AudioDirector audioDirector;
        [SerializeField] private BoardFeedback feedback;
        [SerializeField] private SettingsView settingsView;

        private GameSession _session;
        private IProgressStore _progressStore;
        private ISettingsStore _settingsStore;
        private GameSettings _settings = new GameSettings();
        private PlayerProgress _progress = new PlayerProgress();
        private Coroutine _playback;
        private int _levelIndex;
        private float _idleTime;

        /// <summary>Raised after a swap's playback finished and the session decided the next state.</summary>
        public event Action<SwapResult> SwapPlaybackCompleted;

        public GameSession Session => _session;
        public BoardView BoardView => boardView;
        public HudView Hud => hud;
        public LevelSelectView LevelSelect => levelSelect;
        public GameConfig Config => config;
        public PlayerProgress Progress => _progress;
        public int LevelIndex => _levelIndex;
        public bool IsPlayingBack => _playback != null;
        public bool IsLevelSelectVisible => levelSelect.IsVisible;
        public bool IsSettingsVisible => settingsView.IsVisible;
        public SettingsView Settings => settingsView;
        public AudioDirector Audio => audioDirector;
        public BoardFeedback Feedback => feedback;
        public GameSettings CurrentSettings => _settings.Clone();

        private void Awake()
        {
            if (config == null || boardView == null || inputHandler == null || hud == null || levelSelect == null
                || audioDirector == null || feedback == null || settingsView == null)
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

            // Android otherwise caps the player at 30 FPS. Other platforms keep their default (vSync or the browser).
            if (Application.platform == RuntimePlatform.Android) Application.targetFrameRate = AndroidFrameRate;

            _session = new GameSession(config.CreateSessionSettings(_levelIndex));
            boardView.Initialize(config.TileTheme, config.Animation);
            hud.Initialize(config.TileTheme);
            feedback.Bind(boardView, audioDirector, config.TileTheme);

            _session.GameStarted += OnGameStarted;
            _session.ScoreChanged += hud.SetScore;
            _session.MovesChanged += hud.SetMoves;
            _session.GoalsChanged += hud.SetGoals;
            _session.StateChanged += OnStateChanged;
            inputHandler.SwapRequested += OnSwapRequested;
            inputHandler.SelectionChanged += OnSelectionChanged;
            hud.RestartRequested += OnRestartClicked;
            hud.NextLevelRequested += OnNextClicked;
            hud.LevelsRequested += OnLevelsRequested;
            hud.SettingsRequested += OpenSettings;
            hud.StarRevealed += OnStarRevealed;
            levelSelect.LevelChosen += OnLevelChosen;
            levelSelect.SettingsRequested += OpenSettings;
            settingsView.MusicToggled += OnMusicToggled;
            settingsView.SoundToggled += OnSoundToggled;
            settingsView.CloseRequested += CloseSettings;
            settingsView.Hide();
        }

        private void Start()
        {
            if (_session == null) return;

            // Tests and tools may inject a store before Start; the game uses the default save file.
            if (_progressStore == null) SetProgressStore(JsonProgressStore.CreateDefault());
            if (_settingsStore == null) SetSettingsStore(JsonSettingsStore.CreateDefault());
            audioDirector.PlayMusic();
            ShowLevelSelect();
        }

        private void Update()
        {
            if (_session == null || _session.State != GameState.Idle || boardView.IsHintVisible || levelSelect.IsVisible || settingsView.IsVisible) return;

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
            hud.RestartRequested -= OnRestartClicked;
            hud.NextLevelRequested -= OnNextClicked;
            hud.LevelsRequested -= OnLevelsRequested;
            hud.SettingsRequested -= OpenSettings;
            hud.StarRevealed -= OnStarRevealed;
            levelSelect.LevelChosen -= OnLevelChosen;
            levelSelect.SettingsRequested -= OpenSettings;
            settingsView.MusicToggled -= OnMusicToggled;
            settingsView.SoundToggled -= OnSoundToggled;
            settingsView.CloseRequested -= CloseSettings;
        }

        /// <summary>Switches where progress is loaded from and saved to, and reloads it (used by tests and tools).</summary>
        public void SetProgressStore(IProgressStore store)
        {
            _progressStore = store ?? throw new ArgumentNullException(nameof(store));
            _progress = _progressStore.Load();
            if (levelSelect.IsVisible) ShowLevelSelect();
        }

        public bool IsLevelUnlocked(int levelIndex) => LevelProgression.IsUnlocked(config.GetLevelIds(), _progress, levelIndex);

        /// <summary>Shows the level selection screen with current unlocks and records. Ignored while a swap is being played back.</summary>
        public bool ShowLevelSelect()
        {
            if (_session == null || _session.State == GameState.Resolving) return false;

            List<string> ids = config.GetLevelIds();
            var entries = new List<LevelSelectEntry>(ids.Count);
            for (int i = 0; i < ids.Count; i++)
            {
                LevelRecord record = _progress.GetRecord(ids[i]);
                entries.Add(new LevelSelectEntry(i, config.GetLevel(i).DisplayName, LevelProgression.IsUnlocked(ids, _progress, i),
                    record?.BestStars ?? 0, record?.BestScore ?? 0));
            }

            hud.HideGameOver();
            boardView.HideHint();
            levelSelect.Show(entries, _progress.TotalStars, ids.Count * StarThresholds.MaxStars);
            UpdateInputLock();
            return true;
        }

        /// <summary>Starts a level for the player: only unlocked levels can be played.</summary>
        public bool PlayLevel(int levelIndex)
        {
            if (!IsLevelUnlocked(levelIndex)) return false;
            return LoadLevel(levelIndex, config.NextSeed(levelIndex));
        }

        /// <summary>Restarts the current level with a specific seed. Ignored while a swap is being played back.</summary>
        public bool StartNewGame(int seed)
        {
            return LoadLevel(_levelIndex, seed);
        }

        /// <summary>
        /// Starts a level by index with a specific seed, without checking unlocks (tools, tests and
        /// replays use it; the player goes through <see cref="PlayLevel"/>). Ignored while a swap is being played back.
        /// </summary>
        public bool LoadLevel(int levelIndex, int seed)
        {
            if (_session == null || _session.State == GameState.Resolving) return false;
            if (levelIndex < 0 || levelIndex >= config.LevelCount) return false;

            GameSessionSettings settings = levelIndex == _levelIndex ? _session.Settings : config.CreateSessionSettings(levelIndex);
            _levelIndex = levelIndex;
            hud.HideGameOver();
            levelSelect.Hide();
            _session.StartNewGame(settings, seed);
            return true;
        }

        /// <summary>Restart in play or "Retry" after a game: same level, next seed.</summary>
        public void RestartGame() => StartNewGame(config.NextSeed(_levelIndex));

        public void LoadNextLevel() => PlayLevel(_levelIndex + 1);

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

        /// <summary>Switches where settings are loaded from and saved to, and applies them (used by tests and tools).</summary>
        public void SetSettingsStore(ISettingsStore store)
        {
            _settingsStore = store ?? throw new ArgumentNullException(nameof(store));
            _settings = _settingsStore.Load();
            audioDirector.SetMusicEnabled(_settings.musicEnabled);
            audioDirector.SetSfxEnabled(_settings.soundEnabled);
            if (settingsView.IsVisible) settingsView.Show(_settings);
        }

        public void OpenSettings()
        {
            audioDirector.Play(SoundId.Click);
            boardView.HideHint();
            settingsView.Show(_settings);
            if (_session != null) UpdateInputLock();
        }

        public void CloseSettings()
        {
            audioDirector.Play(SoundId.Click);
            settingsView.Hide();
            _idleTime = 0f;
            if (_session != null) UpdateInputLock();
        }

        private void OnMusicToggled(bool on)
        {
            _settings.musicEnabled = on;
            audioDirector.SetMusicEnabled(on);
            _settingsStore?.Save(_settings);
        }

        private void OnSoundToggled(bool on)
        {
            _settings.soundEnabled = on;
            audioDirector.SetSfxEnabled(on);
            audioDirector.Play(SoundId.Click);
            _settingsStore?.Save(_settings);
        }

        private void OnStarRevealed(int index) => audioDirector.Play(SoundId.Star, 1f + 0.12f * index);

        private void OnRestartClicked()
        {
            audioDirector.Play(SoundId.Click);
            RestartGame();
        }

        private void OnNextClicked()
        {
            audioDirector.Play(SoundId.Click);
            LoadNextLevel();
        }

        private void OnLevelsRequested()
        {
            audioDirector.Play(SoundId.Click);
            ShowLevelSelect();
        }

        private void OnLevelChosen(int levelIndex)
        {
            audioDirector.Play(SoundId.Click);
            PlayLevel(levelIndex);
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
            UpdateInputLock();
            hud.SetRestartInteractable(current != GameState.Resolving);

            if (current == GameState.Won)
            {
                int stars = _session.Stars;
                bool improved = RecordWin(stars);
                hud.ShowGameOver(true, _session.Score, stars, improved);
                audioDirector.DuckMusic();
                audioDirector.Play(SoundId.Win);
                feedback.PlayWin();
            }
            else if (current == GameState.Lost)
            {
                hud.ShowGameOver(false, _session.Score, 0, false);
                audioDirector.DuckMusic();
                audioDirector.Play(SoundId.Lose);
            }
        }

        /// <summary>Saves the win; returns true when it improved the level's best stars or score.</summary>
        private bool RecordWin(int stars)
        {
            string levelId = config.GetLevel(_levelIndex).LevelId;
            if (string.IsNullOrWhiteSpace(levelId))
            {
                Debug.LogError($"{name}: level {_levelIndex + 1} has no id, so its result cannot be saved. Run the content builder or the Level Editor.", this);
                return false;
            }

            bool improved = _progress.RecordWin(levelId, _session.Score, stars);
            if (improved) _progressStore?.Save(_progress);
            return improved;
        }

        private void UpdateInputLock()
        {
            inputHandler.IsLocked = _session.State != GameState.Idle || levelSelect.IsVisible || settingsView.IsVisible;
        }
    }
}
