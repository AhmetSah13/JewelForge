using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace JewelForge.Core.Tests
{
    /// <summary>Star ratings, best results and sequential unlocking.</summary>
    public class ProgressionTests
    {
        [Test]
        public void Stars_FollowScoreThresholds_AndALossEarnsNone()
        {
            var stars = new StarThresholds(2000, 3000);
            Assert.AreEqual(0, stars.Rate(false, 9999));
            Assert.AreEqual(1, stars.Rate(true, 1999));
            Assert.AreEqual(2, stars.Rate(true, 2000));
            Assert.AreEqual(2, stars.Rate(true, 2999));
            Assert.AreEqual(3, stars.Rate(true, 3000));
            Assert.AreEqual(1, StarThresholds.None.Rate(true, 99999), "without thresholds a win earns one star");
        }

        [Test]
        public void Stars_FromLevelData_TreatsZerosAsUnset_AndRejectsInconsistentValues()
        {
            Assert.IsFalse(StarThresholds.FromLevelData(0, 0).IsConfigured);
            Assert.AreEqual(new StarThresholds(100, 200), StarThresholds.FromLevelData(100, 200));
            Assert.Throws<ArgumentOutOfRangeException>(() => StarThresholds.FromLevelData(0, 200));
            Assert.Throws<ArgumentOutOfRangeException>(() => StarThresholds.FromLevelData(300, 200));
        }

        [Test]
        public void Session_ReportsStarsOnlyForAWin()
        {
            var settings = new GameSessionSettings(8, 8, 6, 30, new[] { LevelGoal.Score(10) }, new ScoringRules(10), stars: new StarThresholds(20, 100000));
            var session = new GameSession(settings);
            session.StartNewGame(3);
            Assert.AreEqual(0, session.Stars, "no stars before the game ends");

            Assert.IsTrue(session.TryGetHint(out SwapMove move));
            session.RequestSwap(move.From, move.To);
            session.CompleteResolution();

            Assert.AreEqual(GameState.Won, session.State);
            Assert.AreEqual(2, session.Stars, "a single match scores at least 30 points");
        }

        [Test]
        public void Progress_KeepsBestStarsAndScore_Independently()
        {
            var progress = new PlayerProgress();
            Assert.IsTrue(progress.RecordWin("a", 1000, 2), "the first win is an improvement");
            Assert.IsFalse(progress.RecordWin("a", 900, 1), "a worse result changes nothing");
            Assert.IsTrue(progress.RecordWin("a", 1500, 1), "a better score counts even with fewer stars");
            Assert.AreEqual(2, progress.GetStars("a"));
            Assert.AreEqual(1500, progress.GetRecord("a").BestScore);
            Assert.IsTrue(progress.RecordWin("a", 100, 3));
            Assert.AreEqual(3, progress.GetStars("a"));
            Assert.AreEqual(1500, progress.GetRecord("a").BestScore);
            Assert.AreEqual(3, progress.TotalStars);
        }

        [Test]
        public void Progress_RejectsInvalidWins()
        {
            var progress = new PlayerProgress();
            Assert.Throws<ArgumentException>(() => progress.RecordWin("", 10, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => progress.RecordWin("a", 10, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => progress.RecordWin("a", 10, 4));
            Assert.Throws<ArgumentOutOfRangeException>(() => progress.RecordWin("a", -1, 1));
        }

        [Test]
        public void Progress_FromStored_DropsAndClampsInvalidEntries()
        {
            var stored = new List<(string, int, int)>
            {
                ("ok", 2, 500), ("", 3, 100), (null, 3, 100), ("no-stars", 0, 100),
                ("too-many", 7, 100), ("negative", 1, -50), ("ok", 3, 200),
            };

            PlayerProgress progress = PlayerProgress.FromStored(stored);

            Assert.AreEqual(3, progress.RecordCount, "ok, too-many and negative remain");
            Assert.AreEqual(3, progress.GetStars("ok"), "duplicates keep their best values");
            Assert.AreEqual(500, progress.GetRecord("ok").BestScore);
            Assert.IsFalse(progress.IsCompleted("no-stars"));
            Assert.AreEqual(3, progress.GetStars("too-many"));
            Assert.AreEqual(0, progress.GetRecord("negative").BestScore);
        }

        [Test]
        public void Levels_UnlockInOrder_ByTheirIds()
        {
            var ids = new[] { "first", "second", "third" };
            var progress = new PlayerProgress();
            Assert.IsTrue(LevelProgression.IsUnlocked(ids, progress, 0));
            Assert.IsFalse(LevelProgression.IsUnlocked(ids, progress, 1));
            Assert.IsFalse(LevelProgression.IsUnlocked(ids, progress, 3), "out of range is locked");
            Assert.AreEqual(0, LevelProgression.HighestUnlocked(ids, progress));

            progress.RecordWin("first", 100, 1);
            Assert.IsTrue(LevelProgression.IsUnlocked(ids, progress, 1));
            Assert.IsFalse(LevelProgression.IsUnlocked(ids, progress, 2));
            Assert.AreEqual(1, LevelProgression.HighestUnlocked(ids, progress));

            // Reordering levels keeps progress attached to the right level.
            var reordered = new[] { "second", "first", "third" };
            Assert.IsTrue(LevelProgression.IsUnlocked(reordered, progress, 2), "'third' follows the won 'first'");
            Assert.IsFalse(LevelProgression.IsUnlocked(reordered, progress, 1), "'first' now follows the unwon 'second'");
        }
    }
}
