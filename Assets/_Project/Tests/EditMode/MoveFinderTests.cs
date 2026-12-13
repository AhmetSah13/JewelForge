using JewelForge.Core;
using NUnit.Framework;

namespace JewelForge.Core.Tests
{
    public class MoveFinderTests
    {
        [Test]
        public void TryFindMove_FindsTheOnlyMatchingSwap()
        {
            // Swapping (2,0) with (2,1) brings the '1' down next to the two '1's in the bottom row.
            Board board = BoardTestUtility.FromRows(
                "2345",
                "3412",
                "1103");

            var moves = MoveFinder.FindAll(board);

            Assert.IsTrue(MoveFinder.TryFindMove(board, out SwapMove move));
            Assert.Contains(new SwapMove(new GridPosition(2, 0), new GridPosition(2, 1)), moves);
            Assert.IsTrue(MoveFinder.IsMatchingSwap(board, move.From, move.To));
        }

        [Test]
        public void HasValidMove_IsFalseForDeadlockedBoard()
        {
            Board board = BoardTestUtility.CreateDeadlockedBoard(8, 8);

            Assert.IsFalse(MatchFinder.HasAnyMatch(board), "Fixture must start without matches.");
            Assert.IsFalse(MoveFinder.HasValidMove(board));
            Assert.IsEmpty(MoveFinder.FindAll(board));
        }

        [Test]
        public void IsMatchingSwap_LeavesBoardUnchanged()
        {
            Board board = BoardTestUtility.FromRows(
                "2345",
                "3412",
                "1103");
            string before = board.ToString();

            MoveFinder.IsMatchingSwap(board, new GridPosition(2, 0), new GridPosition(2, 1));
            MoveFinder.FindAll(board);

            Assert.AreEqual(before, board.ToString());
        }

        [Test]
        public void IsMatchingSwap_RejectsNonAdjacentAndSameTypeSwaps()
        {
            Board board = BoardTestUtility.FromRows(
                "2345",
                "3412",
                "1103");

            Assert.IsFalse(MoveFinder.IsMatchingSwap(board, new GridPosition(0, 0), new GridPosition(2, 0)), "not adjacent");
            Assert.IsFalse(MoveFinder.IsMatchingSwap(board, new GridPosition(0, 0), new GridPosition(1, 0)), "same type");
            Assert.IsFalse(MoveFinder.IsMatchingSwap(board, new GridPosition(3, 0), new GridPosition(4, 0)), "out of bounds");
        }
    }
}
