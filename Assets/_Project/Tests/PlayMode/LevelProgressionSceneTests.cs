using System.Collections;
using System.IO;
using JewelForge.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace JewelForge.Gameplay.Tests
{
    /// <summary>
    /// Level selection, sequential unlocks, stars and saved progress in the real Game scene. Progress
    /// goes to a temporary JSON file (never the player's save), injected before the controller's Start().
    /// </summary>
    public class LevelProgressionSceneTests
    {
        private const string SceneName = "Game";
        private const float TestTimeScale = 8f;
        private const float PlaybackTimeoutSeconds = 20f;
        private const int MaxSeedsToSearch = 60;

        private GameController _controller;
        private string _savePath;
        private float _previousTimeScale;

        [SetUp]
        public void SetUp()
        {
            _previousTimeScale = Time.timeScale;
            Time.timeScale = TestTimeScale;
            _savePath = Path.Combine(Application.temporaryCachePath, $"progress-test-{System.Guid.NewGuid():N}.json");
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _previousTimeScale;
            foreach (string path in new[] { _savePath, _savePath + JsonProgressStore.CorruptSuffix })
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [UnityTest]
        public IEnumerator Boot_ShowsLevelSelection_WithOnlyTheFirstLevelUnlocked()
        {
            yield return LoadScene();

            Assert.IsTrue(_controller.IsLevelSelectVisible);
            Assert.AreEqual(GameState.None, _controller.Session.State, "no level runs until one is chosen");
            Assert.IsTrue(Object.FindAnyObjectByType<BoardInputHandler>().IsLocked, "the board ignores input behind the selection screen");
            Assert.GreaterOrEqual(_controller.Config.LevelCount, 15, "Phase 3 ships fifteen levels");

            var buttons = _controller.LevelSelect.Buttons;
            Assert.AreEqual(_controller.Config.LevelCount, buttons.Count);
            Assert.IsTrue(buttons[0].IsUnlocked);
            for (int i = 1; i < buttons.Count; i++)
            {
                Assert.IsFalse(buttons[i].IsUnlocked, $"level {i + 1} must start locked");
                Assert.IsFalse(buttons[i].Button.interactable);
            }
        }

        [UnityTest]
        public IEnumerator LockedLevel_CannotBeStarted_AndUnlockedLevelStartsFromItsButton()
        {
            yield return LoadScene();

            Assert.IsFalse(_controller.PlayLevel(1));
            _controller.LevelSelect.Buttons[1].Button.onClick.Invoke();
            Assert.IsTrue(_controller.IsLevelSelectVisible, "a locked button does nothing");
            Assert.AreEqual(GameState.None, _controller.Session.State);

            _controller.LevelSelect.Buttons[0].Button.onClick.Invoke();
            Assert.IsFalse(_controller.IsLevelSelectVisible);
            Assert.AreEqual(0, _controller.LevelIndex);
            Assert.AreEqual(GameState.Idle, _controller.Session.State);
            Assert.IsFalse(Object.FindAnyObjectByType<BoardInputHandler>().IsLocked);
        }

        [UnityTest]
        public IEnumerator LevelsButton_ReturnsToSelection_AndLocksTheBoard()
        {
            yield return LoadScene();
            Assert.IsTrue(_controller.PlayLevel(0));

            _controller.Hud.LevelsButton.onClick.Invoke();

            Assert.IsTrue(_controller.IsLevelSelectVisible);
            Assert.IsTrue(Object.FindAnyObjectByType<BoardInputHandler>().IsLocked);
            Assert.IsTrue(_controller.PlayLevel(0));
            Assert.IsFalse(_controller.IsLevelSelectVisible);
        }

        [UnityTest]
        public IEnumerator WinningALevel_SavesStars_UnlocksTheNext_AndSurvivesASceneReload()
        {
            yield return LoadScene();
            GameSessionSettings settings = _controller.Config.CreateSessionSettings(0);
            int seed = FindSeedWonByHints(settings);

            Assert.IsTrue(_controller.LoadLevel(0, seed));
            yield return PlayHintsUntilGameOver();

            GameSession session = _controller.Session;
            Assert.AreEqual(GameState.Won, session.State, $"seed {seed} was won headlessly with the same moves");
            int stars = session.Stars;
            int score = session.Score;
            Assert.That(stars, Is.InRange(1, 3));
            Assert.AreEqual(stars, _controller.Hud.ShownStars);
            Assert.IsTrue(_controller.Hud.IsNewBestShown, "the first win is a new best");
            Assert.IsTrue(_controller.Hud.IsNextLevelOfferedOnGameOver);
            Assert.IsTrue(_controller.IsLevelUnlocked(1));
            Assert.IsTrue(File.Exists(_savePath), "the win is saved immediately");

            string firstId = _controller.Config.GetLevel(0).LevelId;
            Assert.AreEqual(stars, _controller.Progress.GetStars(firstId));
            Assert.AreEqual(session.Score, _controller.Progress.GetRecord(firstId).BestScore);

            _controller.Hud.GameOverNextButton.onClick.Invoke();
            Assert.AreEqual(1, _controller.LevelIndex);
            Assert.AreEqual(GameState.Idle, _controller.Session.State);
            Assert.IsFalse(_controller.Hud.IsGameOverVisible);

            // Restart the game: a fresh scene reads the same save file.
            yield return LoadScene();
            var buttons = _controller.LevelSelect.Buttons;
            Assert.IsTrue(buttons[1].IsUnlocked, "level 2 stays unlocked after a restart");
            Assert.IsFalse(buttons[2].IsUnlocked);
            Assert.AreEqual(stars, buttons[0].ShownStars);
            Assert.AreEqual(score, _controller.Progress.GetRecord(firstId).BestScore);
        }

        [UnityTest]
        public IEnumerator CorruptSaveFile_IsSetAside_AndTheGameStartsFresh()
        {
            File.WriteAllText(_savePath, "{ this is not json");

            yield return LoadScene();

            Assert.IsTrue(_controller.IsLevelSelectVisible);
            Assert.AreEqual(0, _controller.Progress.RecordCount);
            Assert.IsTrue(_controller.LevelSelect.Buttons[0].IsUnlocked);
            Assert.IsFalse(_controller.LevelSelect.Buttons[1].IsUnlocked);
            Assert.IsTrue(File.Exists(_savePath + JsonProgressStore.CorruptSuffix), "the damaged file is kept for inspection");
            Assert.IsFalse(File.Exists(_savePath));
        }

        private IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            _controller = Object.FindAnyObjectByType<GameController>();
            Assert.IsNotNull(_controller, "Game scene must contain a GameController.");
            _controller.SetProgressStore(new JsonProgressStore(_savePath)); // before Start()
            _controller.SetSettingsStore(new MemorySettingsStore());
            yield return null;
        }

        /// <summary>The game is deterministic, so a seed the hint policy wins headlessly is won the same way in the scene.</summary>
        private static int FindSeedWonByHints(GameSessionSettings settings)
        {
            for (int seed = 1; seed <= MaxSeedsToSearch; seed++)
            {
                SimulationReport report = LevelSimulator.Run(settings, SimulationPolicy.Hint, 1, fixedSeed: seed);
                if (report.Wins == 1) return seed;
            }

            Assert.Fail($"The hint policy won none of {MaxSeedsToSearch} seeds of level 1.");
            return -1;
        }

        private IEnumerator PlayHintsUntilGameOver()
        {
            GameSession session = _controller.Session;
            int guard = session.Settings.MoveLimit + 1;
            while (!session.IsGameOver && guard-- > 0)
            {
                Assert.IsTrue(session.TryGetHint(out SwapMove move));
                _controller.RequestSwap(move.From, move.To);

                float deadline = Time.realtimeSinceStartup + PlaybackTimeoutSeconds;
                while (_controller.IsPlayingBack)
                {
                    if (Time.realtimeSinceStartup > deadline) Assert.Fail("Swap playback did not finish in time.");
                    yield return null;
                }
            }

            Assert.IsTrue(session.IsGameOver);
        }
    }
}
