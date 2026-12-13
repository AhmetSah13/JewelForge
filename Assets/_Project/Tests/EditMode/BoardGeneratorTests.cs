using System;
using JewelForge.Core;
using NUnit.Framework;

namespace JewelForge.Core.Tests
{
    public class BoardGeneratorTests
    {
        private const int SeedsToCheck = 300;

        private static Board Generate(int seed, int width = 8, int height = 8, int types = 6)
        {
            var factory = new TileFactory(types, new Pcg32Random(seed));
            return new BoardGenerator(factory).Create(width, height);
        }

        [Test]
        public void GeneratedBoards_AreFull_HaveNoMatches_AndHaveAValidMove()
        {
            for (int seed = 0; seed < SeedsToCheck; seed++)
            {
                Board board = Generate(seed);

                Assert.IsTrue(board.IsFull(), $"seed {seed}: board has empty cells");
                Assert.IsFalse(MatchFinder.HasAnyMatch(board), $"seed {seed}: board starts with a match\n{board}");
                Assert.IsTrue(MoveFinder.HasValidMove(board), $"seed {seed}: board has no valid move\n{board}");
            }
        }

        [Test]
        public void GeneratedTiles_UseOnlyConfiguredTypes_AndUniqueIds()
        {
            Board board = Generate(99, types: 4);
            var ids = new System.Collections.Generic.HashSet<int>();

            foreach (GridPosition position in board.AllPositions())
            {
                Assert.That(board[position].Type, Is.InRange(0, 3));
                Assert.IsTrue(ids.Add(board[position].Id), "duplicate tile id");
            }
        }

        [Test]
        public void SameSeed_GeneratesIdenticalBoard()
        {
            CollectionAssert.AreEqual(Generate(2024).ToTypeGrid(), Generate(2024).ToTypeGrid());
        }

        [Test]
        public void DifferentSeeds_GenerateDifferentBoards()
        {
            Assert.AreNotEqual(Generate(1).ToString(), Generate(2).ToString());
        }

        [TestCase(5, 5, 3)]
        [TestCase(10, 7, 5)]
        [TestCase(12, 12, 6)]
        public void NonDefaultSizes_AreSupported(int width, int height, int types)
        {
            Board board = Generate(5, width, height, types);

            Assert.AreEqual(width, board.Width);
            Assert.AreEqual(height, board.Height);
            Assert.IsFalse(MatchFinder.HasAnyMatch(board));
            Assert.IsTrue(MoveFinder.HasValidMove(board));
        }

        [Test]
        public void ExcludingEveryType_Throws()
        {
            var factory = new TileFactory(2, new Pcg32Random(1));
            Assert.Throws<InvalidOperationException>(() => factory.CreateRandomExcluding(0, 1));
        }
    }
}
