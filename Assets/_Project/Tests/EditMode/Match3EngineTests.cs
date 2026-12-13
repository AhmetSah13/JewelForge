using System.Collections.Generic;
using System.Linq;
using JewelForge.Core;
using NUnit.Framework;

namespace JewelForge.Core.Tests
{
    public class Match3EngineTests
    {
        private const int PointsPerTile = 10;

        private static Match3Engine CreateEngine(Board board, IRandomSource random, int tileTypes = 10)
        {
            var factory = new TileFactory(tileTypes, random);
            var shuffler = new BoardShuffler(random, new BoardGenerator(factory));
            return new Match3Engine(board, factory, shuffler, new ScoringRules(PointsPerTile));
        }

        /// <summary>
        /// Swapping (2,0) and (2,1) completes '111' in the bottom row. Clearing it drops '5','5'
        /// next to the existing '5' at (3,0), which cascades. The refill sequence 0..5 is chosen
        /// so it creates no further matches, and column 6 keeps one valid move so no reshuffle runs.
        /// </summary>
        private static Board CreateCascadeBoard()
        {
            return BoardTestUtility.FromRows(
                "6789690",
                "8967837",
                "3514960",
                "1155280");
        }

        [Test]
        public void NonAdjacentSwap_IsRejected_AndBoardUnchanged()
        {
            Board board = CreateCascadeBoard();
            string before = board.ToString();
            Match3Engine engine = CreateEngine(board, new Pcg32Random(1));

            SwapResult result = engine.TrySwap(new GridPosition(0, 0), new GridPosition(2, 0));

            Assert.AreEqual(SwapOutcome.NotAdjacent, result.Outcome);
            Assert.IsFalse(result.RequiresPlayback);
            Assert.AreEqual(before, board.ToString());
        }

        [Test]
        public void OutOfBoundsSwap_IsRejected()
        {
            Match3Engine engine = CreateEngine(CreateCascadeBoard(), new Pcg32Random(1));

            SwapResult result = engine.TrySwap(new GridPosition(6, 0), new GridPosition(7, 0));

            Assert.AreEqual(SwapOutcome.OutOfBounds, result.Outcome);
        }

        [Test]
        public void SwapWithoutMatch_IsRejected_AndRevertsBoard()
        {
            Board board = CreateCascadeBoard();
            Tile a = board[0, 3];
            Tile b = board[1, 3];
            Match3Engine engine = CreateEngine(board, new Pcg32Random(1));

            SwapResult result = engine.TrySwap(new GridPosition(0, 3), new GridPosition(1, 3));

            Assert.AreEqual(SwapOutcome.NoMatch, result.Outcome);
            Assert.IsTrue(result.RequiresPlayback, "an invalid swap is still animated (swap and swap back)");
            Assert.AreSame(a, board[0, 3]);
            Assert.AreSame(b, board[1, 3]);
            Assert.IsEmpty(result.Cascades);
            Assert.AreEqual(0, result.ScoreGained);
        }

        [Test]
        public void ValidSwap_ClearsMatch_AndResolvesCascade()
        {
            Board board = CreateCascadeBoard();
            Match3Engine engine = CreateEngine(board, new BoardTestUtility.SequenceRandom(0, 1, 2, 3, 4, 5));

            SwapResult result = engine.TrySwap(new GridPosition(2, 0), new GridPosition(2, 1));

            Assert.AreEqual(SwapOutcome.Success, result.Outcome);
            Assert.AreEqual(2, result.Cascades.Count, "player match + one cascade");

            CascadeStep first = result.Cascades[0];
            Assert.AreEqual(1, first.Matches.Count);
            Assert.AreEqual(1, first.Matches[0].Type);
            Assert.AreEqual(3, first.Cleared.Count);
            Assert.AreEqual(3 * PointsPerTile, first.Score);

            CascadeStep cascade = result.Cascades[1];
            Assert.AreEqual(1, cascade.Index);
            Assert.AreEqual(5, cascade.Matches[0].Type);
            Assert.AreEqual(new GridPosition(1, 0), cascade.Matches[0].Start);
            Assert.AreEqual(3 * PointsPerTile * 2, cascade.Score, "cascade multiplier doubles the second step");

            Assert.AreEqual(first.Score + cascade.Score, result.ScoreGained);
            Assert.IsNull(result.Shuffle);
            AssertStable(board);
        }

        [Test]
        public void ClearedTiles_AreRemovedOnlyOnce_ForOverlappingRuns()
        {
            // Swapping (1,1) and (1,0) lifts a '0' into the centre of a T: a horizontal run in row 1
            // and a vertical run in column 1 that share (1,1).
            Board board = BoardTestUtility.FromRows(
                "40562",
                "30456",
                "03024",
                "50741");
            Match3Engine engine = CreateEngine(board, new Pcg32Random(3), tileTypes: 5);

            SwapResult result = engine.TrySwap(new GridPosition(1, 1), new GridPosition(1, 0));

            Assert.IsTrue(result.IsSuccess);
            CascadeStep first = result.Cascades[0];
            Assert.AreEqual(2, first.Matches.Count);
            Assert.AreEqual(5, first.Cleared.Count, "3 + 3 tiles minus the shared centre");
            Assert.AreEqual(first.Cleared.Count, first.Cleared.Select(c => c.Tile.Id).Distinct().Count());
        }

        [Test]
        public void DeadlockedBoard_IsReshuffled_IntoPlayableBoard_WithSameTiles()
        {
            Board board = BoardTestUtility.CreateDeadlockedBoard(8, 8);
            var idsBefore = new HashSet<int>(board.AllPositions().Select(p => board[p].Id));
            Match3Engine engine = CreateEngine(board, new Pcg32Random(11), tileTypes: 6);

            ShuffleResult shuffle = engine.EnsurePlayable();

            Assert.IsNotNull(shuffle);
            Assert.IsFalse(shuffle.Regenerated, "an 8x8 board with 6 types should shuffle successfully");
            Assert.AreEqual(64, shuffle.Placements.Count);
            CollectionAssert.AreEquivalent(idsBefore, board.AllPositions().Select(p => board[p].Id));
            AssertStable(board);
        }

        [Test]
        public void PlayableBoard_IsNotReshuffled()
        {
            var factory = new TileFactory(6, new Pcg32Random(5));
            Board board = new BoardGenerator(factory).Create(8, 8);
            string before = board.ToString();
            Match3Engine engine = CreateEngine(board, new Pcg32Random(5), tileTypes: 6);

            Assert.IsNull(engine.EnsurePlayable());
            Assert.AreEqual(before, board.ToString());
        }

        [Test]
        public void ShuffleThatCannotSucceed_FallsBackToRegeneration()
        {
            // Only one tile type on the board: no arrangement is match-free, so shuffling must regenerate.
            Board board = BoardTestUtility.FromRows(
                "000",
                "000",
                "000");
            var random = new Pcg32Random(8);
            var factory = new TileFactory(3, random);
            var shuffler = new BoardShuffler(random, new BoardGenerator(factory), maxAttempts: 5);

            ShuffleResult result = shuffler.Shuffle(board);

            Assert.IsTrue(result.Regenerated);
            AssertStable(board);
        }

        [Test]
        public void RandomPlaythroughs_AlwaysLeaveAStablePlayableBoard()
        {
            for (int seed = 1; seed <= 25; seed++)
            {
                var random = new Pcg32Random(seed);
                var factory = new TileFactory(6, random);
                var generator = new BoardGenerator(factory);
                var engine = new Match3Engine(generator.Create(8, 8), factory, new BoardShuffler(random, generator),
                    new ScoringRules(PointsPerTile));
                var picker = new Pcg32Random(seed * 31);

                for (int turn = 0; turn < 40; turn++)
                {
                    List<SwapMove> moves = MoveFinder.FindAll(engine.Board);
                    SwapMove move = moves[picker.NextInt(moves.Count)];

                    SwapResult result = engine.TrySwap(move.From, move.To);

                    Assert.IsTrue(result.IsSuccess, $"seed {seed} turn {turn}: a found move must succeed");
                    Assert.Greater(result.ScoreGained, 0);
                    AssertStable(engine.Board, $"seed {seed} turn {turn}");
                }
            }
        }

        private static void AssertStable(Board board, string context = "")
        {
            Assert.IsTrue(board.IsFull(), $"{context}: board has empty cells\n{board}");
            Assert.IsFalse(MatchFinder.HasAnyMatch(board), $"{context}: unresolved match left\n{board}");
            Assert.IsTrue(MoveFinder.HasValidMove(board), $"{context}: board is deadlocked\n{board}");
        }
    }
}
