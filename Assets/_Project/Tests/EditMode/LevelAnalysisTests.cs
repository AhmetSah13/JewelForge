using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace JewelForge.Core.Tests
{
    /// <summary>Headless level simulation and level validation.</summary>
    public class LevelAnalysisTests
    {
        private static GameSessionSettings Level(int moves, params LevelGoal[] goals) =>
            new GameSessionSettings(8, 8, 6, moves, goals, new ScoringRules(10, 20, 30));

        [Test]
        public void Simulation_IsDeterministic()
        {
            GameSessionSettings settings = Level(15, LevelGoal.Score(1000));
            SimulationReport first = LevelSimulator.Run(settings, SimulationPolicy.RandomMove, 20);
            SimulationReport second = LevelSimulator.Run(settings, SimulationPolicy.RandomMove, 20);

            Assert.AreEqual(20, first.GamesPlayed);
            Assert.AreEqual(first.Wins, second.Wins);
            Assert.AreEqual(first.MedianScore, second.MedianScore);
            Assert.AreEqual(first.AverageMovesLeftOnWin, second.AverageMovesLeftOnWin);
        }

        [Test]
        public void Simulation_RanksAnEasyLevelAboveAHardOne()
        {
            SimulationReport easy = LevelSimulator.Run(Level(40, LevelGoal.Score(600)), SimulationPolicy.Hint, 30);
            SimulationReport hard = LevelSimulator.Run(Level(8, LevelGoal.Score(3000)), SimulationPolicy.Hint, 30);

            Assert.Greater(easy.WinRate, hard.WinRate);
            Assert.AreEqual(LevelDifficulty.Easy, LevelSimulator.Classify(easy.WinRate));
            Assert.AreEqual(LevelDifficulty.VeryHard, LevelSimulator.Classify(hard.WinRate));
            Assert.AreEqual(easy.Wins, easy.GoalCompletions[0], "a single-goal level is won exactly when its goal completes");
        }

        [Test]
        public void Simulation_CanBeCancelled()
        {
            SimulationReport report = LevelSimulator.Run(Level(10, LevelGoal.Score(500)), SimulationPolicy.RandomMove, 50,
                onGameFinished: done => done < 5);

            Assert.IsTrue(report.Cancelled);
            Assert.AreEqual(5, report.GamesPlayed);
        }

        [Test]
        public void Simulation_WithAFixedSeed_PlaysTheSameHintGameEveryTime()
        {
            SimulationReport report = LevelSimulator.Run(Level(12, LevelGoal.Score(1500)), SimulationPolicy.Hint, 10, fixedSeed: 77);
            Assert.That(report.Wins, Is.EqualTo(0).Or.EqualTo(10));
        }

        [Test]
        public void StarSuggestion_IsOrderedAndRounded_AndNeedsWins()
        {
            SimulationReport report = LevelSimulator.Run(Level(25, LevelGoal.Score(800)), SimulationPolicy.Hint, 40);
            Assert.IsTrue(LevelSimulator.TrySuggestStars(report, out StarThresholds stars));
            Assert.LessOrEqual(stars.TwoStars, stars.ThreeStars);
            Assert.AreEqual(0, stars.TwoStars % 50);
            Assert.GreaterOrEqual(stars.TwoStars, report.WinningScorePercentile(0.5));

            SimulationReport none = LevelSimulator.Run(Level(3, LevelGoal.Score(100000)), SimulationPolicy.Hint, 5);
            Assert.IsFalse(LevelSimulator.TrySuggestStars(none, out _));
        }

        [Test]
        public void Validator_AcceptsAReasonableLevel()
        {
            var settings = new GameSessionSettings(8, 8, 6, 25, new[] { LevelGoal.Score(1200) }, new ScoringRules(10, 20, 30),
                stars: new StarThresholds(2000, 2600));
            List<ValidationIssue> issues = LevelValidator.Validate(settings, null, 20);
            Assert.IsEmpty(issues, string.Join("\n", issues));
        }

        [Test]
        public void Validator_FlagsAGoalThatIsNeverReached_AsAStatisticalWarning()
        {
            List<ValidationIssue> issues = LevelValidator.Validate(Level(5, LevelGoal.CollectTiles(2, 400)), null, 10);

            ValidationIssue unreachable = issues.Single(issue => issue.Message.Contains("never completed"));
            Assert.AreEqual(IssueSeverity.Warning, unreachable.Severity);
            Assert.IsTrue(unreachable.IsStatistical, "simulation cannot prove a goal unreachable");
            Assert.IsFalse(LevelValidator.HasErrors(issues));
        }

        [Test]
        public void Validator_ReportsAFixedSeedWithoutAPlayableBoard_AsAnError()
        {
            GameSessionSettings settings = UnfillableLevel();
            const int failingSeed = 7;
            Assert.IsFalse(CanStart(settings, failingSeed));

            List<ValidationIssue> issues = LevelValidator.Validate(settings, failingSeed, 5);

            ValidationIssue error = issues.Single(issue => issue.Severity == IssueSeverity.Error);
            Assert.IsFalse(error.IsStatistical, "a fixed seed is checked exactly");
            StringAssert.Contains($"fixed seed {failingSeed}", error.Message);
        }

        [Test]
        public void Validator_ReportsSampledSeedsWithoutAPlayableBoard_AsAStatisticalError()
        {
            List<ValidationIssue> issues = LevelValidator.Validate(UnfillableLevel(), null, 20);

            ValidationIssue error = issues.First(issue => issue.Severity == IssueSeverity.Error);
            Assert.IsTrue(error.IsStatistical);
            StringAssert.Contains("sampled seeds", error.Message);
        }

        [Test]
        public void Validator_WarnsAboutDuplicateGoals_AndStarThresholds()
        {
            List<ValidationIssue> unset = LevelValidator.Validate(Level(25, LevelGoal.Score(500), LevelGoal.Score(600)), null, 5);
            Assert.IsTrue(unset.Any(issue => issue.Message.Contains("more than once")));
            Assert.IsTrue(unset.Any(issue => issue.Message.Contains("not set")));

            var lowStars = new GameSessionSettings(8, 8, 6, 25, new[] { LevelGoal.Score(1000) }, new ScoringRules(10),
                stars: new StarThresholds(500, 900));
            List<ValidationIssue> issues = LevelValidator.Validate(lowStars, null, 5);
            Assert.IsTrue(issues.Any(issue => issue.Message.Contains("every win earns three stars")));
            Assert.IsFalse(LevelValidator.HasErrors(issues));
        }

        /// <summary>Three types, and starting gems that leave cell (2,2) no legal type: no seed can generate a board.</summary>
        private static GameSessionSettings UnfillableLevel()
        {
            var presets = new[]
            {
                new TilePreset(new GridPosition(0, 2), 0), new TilePreset(new GridPosition(1, 2), 0),
                new TilePreset(new GridPosition(3, 2), 1), new TilePreset(new GridPosition(4, 2), 1),
                new TilePreset(new GridPosition(2, 0), 2), new TilePreset(new GridPosition(2, 1), 2),
            };
            return new GameSessionSettings(5, 5, 3, 10, new[] { LevelGoal.Score(100) }, new ScoringRules(10), null, presets);
        }

        private static bool CanStart(GameSessionSettings settings, int seed)
        {
            try
            {
                new GameSession(settings).StartNewGame(seed);
                return true;
            }
            catch (System.InvalidOperationException)
            {
                return false;
            }
        }
    }
}
