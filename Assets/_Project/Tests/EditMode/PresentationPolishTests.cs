using System.Collections.Generic;
using System.IO;
using JewelForge.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace JewelForge.Gameplay.Tests
{
    /// <summary>Phase 4 presentation helpers: board framing, orientation, settings persistence, combo words and generated audio.</summary>
    public class PresentationPolishTests
    {
        private static readonly Vector2 Portrait = new Vector2(1080f, 1920f);
        private static readonly Vector2 Landscape = new Vector2(1920f, 1080f);

        [Test]
        public void Classify_PortraitBars_ReserveTopAndBottom()
        {
            var panels = new List<Rect>
            {
                Rect.MinMaxRect(24f, 1506f, 1056f, 1896f), // top bar
                Rect.MinMaxRect(24f, 24f, 1056f, 174f),    // bottom bar
            };

            ScreenInsets insets = BoardFraming.Classify(panels, Portrait);

            Assert.AreEqual((1920f - 1506f) / 1920f, insets.Top, 1e-4f);
            Assert.AreEqual(174f / 1920f, insets.Bottom, 1e-4f);
            Assert.AreEqual(0f, insets.Left);
            Assert.AreEqual(0f, insets.Right);
        }

        [Test]
        public void Classify_LandscapeColumn_ReservesTheLeftSide()
        {
            var panels = new List<Rect>
            {
                Rect.MinMaxRect(24f, 396f, 664f, 1056f), // stats panel
                Rect.MinMaxRect(24f, 24f, 664f, 174f),   // buttons
            };

            ScreenInsets insets = BoardFraming.Classify(panels, Landscape);

            Assert.AreEqual(664f / 1920f, insets.Left, 1e-4f);
            Assert.AreEqual(0f, insets.Top);
            Assert.AreEqual(0f, insets.Bottom);
        }

        [Test]
        public void Fit_WithoutInsets_CentresTheBoard()
        {
            BoardFraming.Fit(new Vector2(8f, 8f), 0.5f, 9f / 16f, default, 0.3f, out float size, out Vector2 offset);

            Assert.AreEqual(9f / (2f * 9f / 16f), size, 1e-4f, "a narrow screen is limited by width");
            Assert.AreEqual(Vector2.zero, offset);
        }

        [Test]
        public void Fit_WithALeftColumn_ShowsTheWholeBoardInTheFreeArea()
        {
            const float aspect = 16f / 9f;
            var insets = new ScreenInsets(0.35f, 0f, 0f, 0f);
            BoardFraming.Fit(new Vector2(8f, 8f), 0.35f, aspect, insets, 0.3f, out float size, out Vector2 offset);

            float viewWidth = size * 2f * aspect;
            float freeLeft = offset.x - viewWidth * 0.5f + viewWidth * 0.35f; // world x of the free area's left edge, board centred at 0
            Assert.LessOrEqual(freeLeft, -4.35f + 1e-3f, "the board's left edge (with padding) is not under the column");
            Assert.Less(offset.x, 0f, "the camera moves left so the board sits right of the column");
            Assert.GreaterOrEqual(size * 2f, 8.7f - 1e-3f, "the board's height fits");
        }

        [TestCase(1080, 1920, false)]
        [TestCase(1920, 1080, true)]
        [TestCase(1000, 1000, false)]
        public void Orientation_IsLandscapeOnlyWhenWider(int width, int height, bool expected)
        {
            Assert.AreEqual(expected, ResponsiveLayout.IsLandscapeScreen(width, height));
        }

        [TestCase(0, "")]
        [TestCase(1, "Nice!")]
        [TestCase(3, "Amazing!")]
        [TestCase(9, "Incredible!")]
        public void ComboWord_GrowsWithTheCascade(int cascade, string expected)
        {
            Assert.AreEqual(expected, BoardFeedback.ComboWord(cascade));
        }

        [Test]
        public void Settings_RoundTrip_MissingAndDamagedFiles()
        {
            string directory = Path.Combine(Path.GetTempPath(), "JewelForgeTests", System.Guid.NewGuid().ToString("N"));
            string path = Path.Combine(directory, JsonSettingsStore.DefaultFileName);
            try
            {
                var store = new JsonSettingsStore(path);
                GameSettings defaults = store.Load();
                Assert.IsTrue(defaults.musicEnabled && defaults.soundEnabled, "a missing file means everything on");

                Assert.IsTrue(store.Save(new GameSettings { musicEnabled = false, soundEnabled = true }));
                GameSettings loaded = new JsonSettingsStore(path).Load();
                Assert.IsFalse(loaded.musicEnabled);
                Assert.IsTrue(loaded.soundEnabled);
                Assert.IsFalse(File.Exists(path + ".tmp"));

                File.WriteAllText(path, "{ not json");
                LogAssertExpectDamaged();
                GameSettings recovered = store.Load();
                Assert.IsTrue(recovered.musicEnabled && recovered.soundEnabled, "a damaged file falls back to the defaults");
            }
            finally
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
            }
        }

        [Test]
        public void AudioLibrary_HasAClipForEverySound_AndMusic()
        {
            var library = AssetDatabase.LoadAssetAtPath<AudioLibrary>("Assets/_Project/Config/AudioLibrary.asset");
            Assert.IsNotNull(library, "run the content builder");
            foreach (SoundId id in System.Enum.GetValues(typeof(SoundId)))
            {
                Assert.IsTrue(library.TryGet(id, out AudioClip clip, out float volume), $"{id} has no clip");
                Assert.Greater(clip.length, 0f, $"{id} is empty");
                Assert.Greater(volume, 0f, $"{id} is silent");
            }

            Assert.IsNotNull(library.Music);
            Assert.Greater(library.Music.length, 10f, "the music loop is several bars long");
        }

        private static void LogAssertExpectDamaged()
        {
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("could not be read"));
        }
    }
}
