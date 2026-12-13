using System.Linq;
using JewelForge.Core;
using NUnit.Framework;

namespace JewelForge.Core.Tests
{
    public class GravityResolverTests
    {
        [Test]
        public void Tiles_FallIntoGaps_PreservingColumnOrder()
        {
            Board board = BoardTestUtility.FromRows(
                "3",
                ".",
                "2",
                ".",
                "1");
            Tile bottom = board[0, 0];
            Tile middle = board[0, 2];
            Tile top = board[0, 4];

            var factory = new TileFactory(6, new BoardTestUtility.SequenceRandom(5));
            GravityResult result = GravityResolver.Apply(board, factory);

            Assert.AreSame(bottom, board[0, 0]);
            Assert.AreSame(middle, board[0, 1]);
            Assert.AreSame(top, board[0, 2]);
            Assert.AreEqual(2, result.Falls.Count);
            Assert.IsTrue(result.Falls.Any(f => f.Tile == middle && f.From == new GridPosition(0, 2) && f.To == new GridPosition(0, 1)));
            Assert.IsTrue(result.Falls.Any(f => f.Tile == top && f.From == new GridPosition(0, 4) && f.To == new GridPosition(0, 2)));
        }

        [Test]
        public void EmptyCells_AreRefilledFromTop_WithDropDistance()
        {
            Board board = BoardTestUtility.FromRows(
                "..",
                ".2",
                "11");

            var factory = new TileFactory(6, new BoardTestUtility.SequenceRandom(4, 5, 3));
            GravityResult result = GravityResolver.Apply(board, factory);

            Assert.IsTrue(board.IsFull());
            Assert.AreEqual(3, result.Spawns.Count);

            // Column 0 had two empty cells, column 1 had one.
            TileSpawn[] column0 = result.Spawns.Where(s => s.Position.X == 0).ToArray();
            TileSpawn[] column1 = result.Spawns.Where(s => s.Position.X == 1).ToArray();
            Assert.AreEqual(2, column0.Length);
            Assert.IsTrue(column0.All(s => s.DropDistance == 2));
            Assert.AreEqual(1, column1.Length);
            Assert.AreEqual(1, column1[0].DropDistance);

            foreach (TileSpawn spawn in result.Spawns)
            {
                Assert.AreSame(spawn.Tile, board[spawn.Position]);
            }
        }

        [Test]
        public void FullBoard_IsUnchanged()
        {
            Board board = BoardTestUtility.FromRows(
                "12",
                "21");
            string before = board.ToString();

            GravityResult result = GravityResolver.Apply(board, new TileFactory(3, new Pcg32Random(1)));

            Assert.AreEqual(before, board.ToString());
            Assert.IsEmpty(result.Falls);
            Assert.IsEmpty(result.Spawns);
        }
    }
}
