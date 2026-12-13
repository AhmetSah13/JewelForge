using System.Linq;
using JewelForge.Core;
using NUnit.Framework;

namespace JewelForge.Core.Tests
{
    public class MatchFinderTests
    {
        [Test]
        public void FindAll_DetectsHorizontalRunOfThree()
        {
            Board board = BoardTestUtility.FromRows(
                "1234",
                "2341",
                "0002");

            var matches = MatchFinder.FindAll(board);

            Assert.AreEqual(1, matches.Count);
            Assert.AreEqual(MatchOrientation.Horizontal, matches[0].Orientation);
            Assert.AreEqual(0, matches[0].Type);
            Assert.AreEqual(3, matches[0].Length);
            Assert.AreEqual(new GridPosition(0, 0), matches[0].Start);
        }

        [Test]
        public void FindAll_DetectsVerticalRunOfThree()
        {
            Board board = BoardTestUtility.FromRows(
                "1534",
                "1341",
                "1202");

            var matches = MatchFinder.FindAll(board);

            Assert.AreEqual(1, matches.Count);
            Assert.AreEqual(MatchOrientation.Vertical, matches[0].Orientation);
            CollectionAssert.AreEqual(
                new[] { new GridPosition(0, 0), new GridPosition(0, 1), new GridPosition(0, 2) },
                matches[0].Positions.ToArray());
        }

        [Test]
        public void FindAll_ReportsLongRunAsSingleMatch()
        {
            Board board = BoardTestUtility.FromRows(
                "123412",
                "333332");

            var matches = MatchFinder.FindAll(board);

            Assert.AreEqual(1, matches.Count);
            Assert.AreEqual(5, matches[0].Length);
        }

        [Test]
        public void FindAll_ReportsBothRunsOfAnLShape()
        {
            Board board = BoardTestUtility.FromRows(
                "4123",
                "4231",
                "4440");

            var matches = MatchFinder.FindAll(board);

            Assert.AreEqual(2, matches.Count);
            Assert.IsTrue(matches.Any(m => m.Orientation == MatchOrientation.Horizontal && m.Length == 3));
            Assert.IsTrue(matches.Any(m => m.Orientation == MatchOrientation.Vertical && m.Length == 3));
        }

        [Test]
        public void FindAll_ReturnsNothingForTwoInARow()
        {
            Board board = BoardTestUtility.FromRows(
                "1123",
                "2231",
                "3312");

            Assert.IsEmpty(MatchFinder.FindAll(board));
            Assert.IsFalse(MatchFinder.HasAnyMatch(board));
        }

        [Test]
        public void FindAll_EmptyCellBreaksRun()
        {
            Board board = BoardTestUtility.FromRows(
                "11.11",
                "23423");

            Assert.IsEmpty(MatchFinder.FindAll(board));
        }

        [Test]
        public void HasMatchAt_IsTrueOnlyForTilesInsideARun()
        {
            Board board = BoardTestUtility.FromRows(
                "1234",
                "5550");

            Assert.IsTrue(MatchFinder.HasMatchAt(board, new GridPosition(1, 0)));
            Assert.IsFalse(MatchFinder.HasMatchAt(board, new GridPosition(3, 0)));
            Assert.IsFalse(MatchFinder.HasMatchAt(board, new GridPosition(0, 1)));
        }
    }
}
