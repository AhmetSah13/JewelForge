using System;
using System.Collections.Generic;
using System.Linq;
using JewelForge.Core;
using NUnit.Framework;
using static JewelForge.Core.Tests.BoardTestUtility;

namespace JewelForge.Core.Tests
{
    /// <summary>Breakable blockers, level goals, the blocker layout format and hints.</summary>
    public class BlockerAndGoalTests
    {
        private const int Size = 6;
        private const int PointsPerTile = 10;
        private const int PointsPerLayer = 20;

        private static GridPosition P(int x, int y) => new GridPosition(x, y);

        private static Match3Engine CreateEngine(Board board)
        {
            var random = new Pcg32Random(5);
            var factory = new TileFactory(10, random);
            return new Match3Engine(board, factory, new BoardShuffler(random, new BoardGenerator(factory)),
                new ScoringRules(PointsPerTile, PointsPerLayer));
        }

        /// <summary>Row 0 gets '0 0 _ ...' with a '0' above the gap: swapping (2,1) down completes a run of three.</summary>
        private static Board CreateThreeMatchBoard()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 0, 0, 0);
            Set(board, 1, 0, 0);
            Set(board, 2, 1, 0);
            return board;
        }

        // --- Blockers

        [Test]
        public void ClearingATileOnABlocker_RemovesOneLayer_AndScoresIt()
        {
            Board board = CreateThreeMatchBoard();
            board.SetBlockerLayers(P(0, 0), 1);
            board.SetBlockerLayers(P(1, 0), 2);

            SwapResult result = CreateEngine(board).TrySwap(P(2, 1), P(2, 0));

            CascadeStep step = result.Cascades[0];
            Assert.AreEqual(2, step.BlockerHits.Count);
            BlockerHit first = step.BlockerHits.Single(h => h.Position == P(0, 0));
            BlockerHit second = step.BlockerHits.Single(h => h.Position == P(1, 0));
            Assert.IsTrue(first.IsDestroyed);
            Assert.AreEqual(1, second.RemainingLayers);
            Assert.AreEqual(3 * PointsPerTile + 2 * PointsPerLayer, step.Score);

            Assert.AreEqual(0, board.GetBlockerLayers(P(0, 0)));
            Assert.AreEqual(1, board.GetBlockerLayers(P(1, 0)), "blockers stay in their cell while tiles fall through");
            Assert.AreEqual(1, board.CountBlockers());
        }

        [Test]
        public void BlockersOutsideTheClear_AreUntouched()
        {
            Board board = CreateThreeMatchBoard();
            board.SetBlockerLayers(P(5, 5), 3);

            SwapResult result = CreateEngine(board).TrySwap(P(2, 1), P(2, 0));

            Assert.IsEmpty(result.Cascades[0].BlockerHits);
            Assert.AreEqual(3, board.GetBlockerLayers(P(5, 5)));
        }

        [Test]
        public void BoardClear_KeepsBlockers()
        {
            Board board = CreateBackground(Size, Size);
            board.SetBlockerLayers(P(1, 1), 2);

            board.Clear();

            Assert.AreEqual(2, board.GetBlockerLayers(P(1, 1)));
        }

        [Test]
        public void BlockerLayout_ParsesTopRowFirst()
        {
            List<BlockerPlacement> blockers = BlockerLayout.Parse(new[] { "2..", "...", ".1." }, 3, 3);

            Assert.AreEqual(2, blockers.Count);
            Assert.IsTrue(blockers.Any(b => b.Position == P(0, 2) && b.Layers == 2), "top-left character is the top-left cell");
            Assert.IsTrue(blockers.Any(b => b.Position == P(1, 0) && b.Layers == 1));
            Assert.IsEmpty(BlockerLayout.Parse(Array.Empty<string>(), 3, 3), "an empty layout means no blockers");
        }

        [Test]
        public void BlockerLayout_RejectsMalformedData()
        {
            Assert.Throws<FormatException>(() => BlockerLayout.Parse(new[] { "...", "..." }, 3, 3), "too few rows");
            Assert.Throws<FormatException>(() => BlockerLayout.Parse(new[] { "....", "...", "..." }, 3, 3), "row too long");
            Assert.Throws<FormatException>(() => BlockerLayout.Parse(new[] { "..x", "...", "..." }, 3, 3), "unknown character");
            Assert.Throws<FormatException>(() => BlockerLayout.Parse(new[] { "..9", "...", "..." }, 3, 3), "too many layers");
        }

        // --- Goal tracking

        private static SwapResult ResultWith(IReadOnlyList<TilePlacement> cleared, IReadOnlyList<BlockerHit> hits)
        {
            var step = new CascadeStep(0, Array.Empty<Match>(), Array.Empty<SpecialActivation>(), cleared, hits,
                Array.Empty<TilePlacement>(), new GravityResult(Array.Empty<TileMove>(), Array.Empty<TileSpawn>()), 0);
            return SwapResult.Succeeded(new SwapMove(P(0, 0), P(1, 0)), new[] { step }, null, 0);
        }

        [Test]
        public void GoalTracker_CountsCollectedColour_DestroyedBlockers_AndScore()
        {
            var tracker = new GoalTracker(new[] { LevelGoal.CollectTiles(2, 3), LevelGoal.ClearBlockers(), LevelGoal.Score(100) },
                blockerCount: 2);
            var cleared = new[]
            {
                new TilePlacement(new Tile(1, 2), P(0, 0)),
                new TilePlacement(new Tile(2, 2, SpecialKind.RocketVertical), P(1, 0)),
                new TilePlacement(new Tile(3, 4), P(2, 0)),
            };
            var hits = new[] { new BlockerHit(P(0, 0), 0), new BlockerHit(P(1, 0), 1) };

            tracker.Apply(ResultWith(cleared, hits), totalScore: 60);

            Assert.AreEqual(2, tracker.Progress[0].Current, "plain and special gems of the colour both count");
            Assert.AreEqual(1, tracker.Progress[0].Remaining);
            Assert.AreEqual(2, tracker.Progress[1].Target, "clear-blockers targets every blocker on the board");
            Assert.AreEqual(1, tracker.Progress[1].Current, "only destroyed blockers count");
            Assert.AreEqual(60, tracker.Progress[2].Current);
            Assert.IsFalse(tracker.AllComplete);

            tracker.Apply(ResultWith(new[] { new TilePlacement(new Tile(4, 2), P(3, 0)) }, new[] { new BlockerHit(P(1, 0), 0) }), 120);

            Assert.IsTrue(tracker.Progress.All(p => p.IsComplete));
            Assert.IsTrue(tracker.AllComplete);
        }

        [Test]
        public void Goals_ValidateTheirArguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => LevelGoal.Score(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => LevelGoal.CollectTiles(-1, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => LevelGoal.CollectTiles(1, 0));
            Assert.Throws<ArgumentException>(() => new GoalTracker(Array.Empty<LevelGoal>(), 0));
        }

        [Test]
        public void Settings_RejectInconsistentLevels()
        {
            var scoring = new ScoringRules(10);
            Assert.Throws<ArgumentException>(() => new GameSessionSettings(8, 8, 6, 20, new[] { LevelGoal.ClearBlockers() }, scoring),
                "clear-blockers without blockers");
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameSessionSettings(8, 8, 5, 20, new[] { LevelGoal.CollectTiles(5, 3) }, scoring),
                "collect a type that is not in play");
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameSessionSettings(8, 8, 6, 20, new[] { LevelGoal.Score(10) }, scoring,
                new[] { new BlockerPlacement(P(8, 0), 1) }), "blocker outside the board");
            Assert.Throws<ArgumentException>(() => new GameSessionSettings(8, 8, 6, 20, new[] { LevelGoal.Score(10) }, scoring,
                new[] { new BlockerPlacement(P(1, 1), 1), new BlockerPlacement(P(1, 1), 2) }), "two blockers in one cell");
        }

        // --- Session with goals

        private static GameSessionSettings MultiGoalSettings(int moveLimit, params LevelGoal[] goals)
        {
            var blockers = new[] { new BlockerPlacement(P(0, 0), 1), new BlockerPlacement(P(3, 4), 2) };
            return new GameSessionSettings(8, 8, 6, moveLimit, goals, new ScoringRules(10, 20, 30), blockers);
        }

        [Test]
        public void Session_PlacesBlockers_AndReportsGoalsOnStart()
        {
            var session = new GameSession(MultiGoalSettings(10, LevelGoal.ClearBlockers(), LevelGoal.Score(500)));
            IReadOnlyList<GoalProgress> reported = null;
            session.GoalsChanged += goals => reported = goals;

            session.StartNewGame(21);

            Assert.AreEqual(1, session.Board.GetBlockerLayers(P(0, 0)));
            Assert.AreEqual(2, session.Board.GetBlockerLayers(P(3, 4)));
            Assert.IsNotNull(reported);
            Assert.AreEqual(2, reported[0].Target);
            Assert.AreEqual(500, reported[1].Target);
        }

        [Test]
        public void Session_IsWonOnlyWhenEveryGoalIsComplete()
        {
            var session = new GameSession(MultiGoalSettings(1, LevelGoal.Score(1), LevelGoal.CollectTiles(0, 1000)));
            session.StartNewGame(4);
            int goalEvents = 0;
            session.GoalsChanged += _ => goalEvents++;

            Assert.IsTrue(MoveFinder.TryFindMove(session.Board, out SwapMove move));
            session.RequestSwap(move.From, move.To);
            session.CompleteResolution();

            Assert.AreEqual(1, goalEvents);
            Assert.IsTrue(session.Goals[0].IsComplete, "the score goal is reached by any match");
            Assert.AreEqual(GameState.Lost, session.State, "the collect goal is still open when moves run out");
        }

        [Test]
        public void StartNewGame_WithOtherSettings_SwitchesLevel()
        {
            var session = new GameSession(new GameSessionSettings(8, 8, 6, 20, 1000, 10));
            session.StartNewGame(1);
            GameSessionSettings next = MultiGoalSettings(7, LevelGoal.ClearBlockers());

            session.StartNewGame(next, 2);

            Assert.AreSame(next, session.Settings);
            Assert.AreEqual(7, session.MovesRemaining);
            Assert.AreEqual(2, session.Board.CountBlockers());
            Assert.AreEqual(GoalKind.ClearBlockers, session.Goals.Single().Goal.Kind);
        }

        // --- Hints

        [Test]
        public void Hint_PrefersSwapThatSetsOffSpecials()
        {
            Board board = CreateThreeMatchBoard();
            Set(board, 4, 4, 0, SpecialKind.Bomb);
            Set(board, 4, 5, 1, SpecialKind.RocketHorizontal);

            Assert.IsTrue(HintFinder.TryFindHint(board, out SwapMove hint));

            Assert.AreEqual(new SwapMove(P(4, 4), P(4, 5)), hint);
        }

        [Test]
        public void Hint_PrefersMatchThatCreatesASpecial_OverAPlainMatch()
        {
            Board board = CreateThreeMatchBoard(); // plain match of three near the bottom-left, found first
            Set(board, 0, 4, 1);
            Set(board, 1, 4, 1);
            Set(board, 3, 4, 1);
            Set(board, 2, 5, 1);
            string before = board.ToString();

            Assert.IsTrue(HintFinder.TryFindHint(board, out SwapMove hint));

            Assert.AreEqual(new SwapMove(P(2, 4), P(2, 5)), hint, "the swap completing four in a row");
            Assert.AreEqual(before, board.ToString(), "hint search must not change the board");
        }

        [Test]
        public void Hint_IsUnavailableWhileResolving()
        {
            var session = new GameSession(new GameSessionSettings(8, 8, 6, 20, 100000, 10));
            session.StartNewGame(3);
            Assert.IsTrue(session.TryGetHint(out SwapMove hint));
            Assert.IsTrue(MoveFinder.IsValidSwap(session.Board, hint.From, hint.To));

            session.RequestSwap(hint.From, hint.To);

            Assert.IsFalse(session.TryGetHint(out _));
        }
    }
}
