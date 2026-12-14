using System.Collections;
using JewelForge.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace JewelForge.Gameplay.Tests
{
    /// <summary>Phase 4 in the real Game scene: settings panel, audio and effect feedback, star reveal and the landscape layout.</summary>
    public class PolishSceneTests
    {
        private const string SceneName = "Game";
        private const float TestTimeScale = 8f;
        private const float TimeoutSeconds = 20f;
        private const int BootSeed = 2026;

        private GameController _controller;
        private MemorySettingsStore _settings;
        private float _previousTimeScale;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _previousTimeScale = Time.timeScale;
            Time.timeScale = TestTimeScale;
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            _controller = Object.FindAnyObjectByType<GameController>();
            Assert.IsNotNull(_controller);

            // Before Start(): never touch the player's real save or settings files.
            _controller.SetProgressStore(new MemoryProgressStore());
            _settings = new MemorySettingsStore();
            _controller.SetSettingsStore(_settings);
            yield return null;
            Assert.IsTrue(_controller.LoadLevel(0, BootSeed));
        }

        [TearDown]
        public void TearDown() => Time.timeScale = _previousTimeScale;

        [UnityTest]
        public IEnumerator Settings_LockTheBoard_AndPersistSwitches()
        {
            Assert.IsTrue(_controller.Audio.IsMusicPlaying, "music starts with the game");

            _controller.Hud.SettingsButton.onClick.Invoke();
            Assert.IsTrue(_controller.IsSettingsVisible);
            Assert.IsTrue(_controller.Settings.MusicSwitch.IsOn);

            _controller.Settings.MusicSwitch.Button.onClick.Invoke();
            Assert.IsFalse(_controller.Audio.MusicEnabled);
            Assert.IsFalse(_controller.Audio.IsMusicPlaying);
            Assert.IsFalse(_settings.Stored.musicEnabled, "the switch is saved at once");

            _controller.Settings.SoundSwitch.Button.onClick.Invoke();
            Assert.IsFalse(_controller.Audio.SfxEnabled);
            Assert.IsFalse(_settings.Stored.soundEnabled);
            int played = _controller.Audio.PlayedSoundCount;
            _controller.Audio.Play(SoundId.Click);
            Assert.AreEqual(played, _controller.Audio.PlayedSoundCount, "no sound plays while sound is off");

            _controller.Settings.CloseButton.onClick.Invoke();
            Assert.IsFalse(_controller.IsSettingsVisible);
            yield return null;
            Assert.AreEqual(GameState.Idle, _controller.Session.State);

            // A new store with saved values is applied as soon as it is set.
            var saved = new MemorySettingsStore();
            saved.Save(new GameSettings { musicEnabled = true, soundEnabled = true });
            _controller.SetSettingsStore(saved);
            Assert.IsTrue(_controller.Audio.MusicEnabled && _controller.Audio.SfxEnabled);
        }

        [UnityTest]
        public IEnumerator ValidSwap_PlaysSoundsParticlesAndScoreText()
        {
            int soundsBefore = _controller.Audio.PlayedSoundCount;
            int burstsBefore = _controller.Feedback.EmittedBursts;
            Assert.IsTrue(_controller.Session.TryGetHint(out SwapMove hint));

            SwapResult result = _controller.RequestSwap(hint.From, hint.To);
            Assert.IsTrue(result.IsSuccess);
            yield return WaitForPlayback();

            Assert.GreaterOrEqual(_controller.Audio.PlayedSoundCount - soundsBefore, 2, "swap and match sounds");
            Assert.Greater(_controller.Feedback.EmittedBursts, burstsBefore, "a particle burst per cleared step");
        }

        [UnityTest]
        public IEnumerator WinCard_RevealsEachEarnedStar()
        {
            int revealed = 0;
            _controller.Hud.StarRevealed += _ => revealed++;
            _controller.Hud.SetLevel(0, 3, "Test");
            _controller.Hud.ShowGameOver(true, 1000, 3, false);
            Assert.AreEqual(3, _controller.Hud.ShownStars, "the result is known at once; only the visuals animate");

            float deadline = Time.realtimeSinceStartup + 5f;
            while (revealed < 3 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(3, revealed);
            _controller.Hud.HideGameOver();
        }

        [UnityTest]
        public IEnumerator LandscapeLayout_MovesTheHudToASideColumn()
        {
            var layout = Object.FindAnyObjectByType<ResponsiveLayout>();
            var fitter = Object.FindAnyObjectByType<CameraFitter>();
            Assert.IsNotNull(layout);

            layout.ApplyLayout(landscape: true);
            yield return null;
            yield return null;
            Assert.IsTrue(layout.IsLandscape);
            Assert.Greater(fitter.Insets.Left, 0f, "the HUD reserves a column on the left");
            Assert.AreEqual(0f, fitter.Insets.Top, 1e-4f);

            layout.ApplyLayout(landscape: false);
            yield return null;
            yield return null;
            Assert.Greater(fitter.Insets.Top, 0f, "portrait bars are back at the top");
            Assert.AreEqual(0f, fitter.Insets.Left, 1e-4f);
        }

        [UnityTest]
        public IEnumerator PortraitLayout_NeverMakesTheCanvasNarrowerThanItsReference()
        {
            var layout = Object.FindAnyObjectByType<ResponsiveLayout>();
            var scaler = layout.GetComponent<UnityEngine.UI.CanvasScaler>();

            // Tall phones (20:9) otherwise lose width and clip the three-column level grid.
            layout.ApplyLayout(landscape: false);
            yield return null;
            Assert.AreEqual(UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand, scaler.screenMatchMode);

            layout.ApplyLayout(landscape: true);
            yield return null;
            Assert.AreEqual(UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, scaler.screenMatchMode);
        }

        private IEnumerator WaitForPlayback()
        {
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (_controller.IsPlayingBack && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(_controller.IsPlayingBack, "playback did not finish in time");
        }
    }
}
