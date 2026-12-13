using System.Collections.Generic;
using System.Linq;
using JewelForge.Core;
using NUnit.Framework;
using static JewelForge.Core.Tests.BoardTestUtility;

namespace JewelForge.Core.Tests
{
    /// <summary>
    /// Special gem creation from match shapes, single activations, chain reactions and
    /// special + special combinations. Boards use a match-free background of types 4..9
    /// (see <see cref="BoardTestUtility.CreateBackground"/>) with test pieces of types 0..3.
    /// Assertions target the first resolution step, which does not depend on random refills.
    /// </summary>
    public class SpecialTilesTests
    {
        private const int Size = 6;
        private const int PointsPerTile = 10;
        private const int PointsPerSpecial = 30;

        private static Match3Engine CreateEngine(Board board)
        {
            var random = new Pcg32Random(99);
            var factory = new TileFactory(10, random);
            var shuffler = new BoardShuffler(random, new BoardGenerator(factory));
            return new Match3Engine(board, factory, shuffler, new ScoringRules(PointsPerTile, 0, PointsPerSpecial));
        }

        private static CascadeStep FirstStep(Board board, GridPosition from, GridPosition to)
        {
            SwapResult result = CreateEngine(board).TrySwap(from, to);
            Assert.AreEqual(SwapOutcome.Success, result.Outcome);
            return result.Cascades[0];
        }

        private static HashSet<GridPosition> ClearedCells(CascadeStep step) => new HashSet<GridPosition>(step.Cleared.Select(c => c.Position));

        private static GridPosition P(int x, int y) => new GridPosition(x, y);

        // --- Creation from match shapes

        [Test]
        public void HorizontalMatchOfFour_CreatesHorizontalRocket_AtTheSwappedCell()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 0, 0, 0);
            Set(board, 1, 0, 0);
            Set(board, 3, 0, 0);
            Set(board, 2, 1, 0);

            CascadeStep step = FirstStep(board, P(2, 1), P(2, 0));

            Assert.AreEqual(4, step.Cleared.Count);
            Assert.AreEqual(1, step.Created.Count);
            Assert.AreEqual(SpecialKind.RocketHorizontal, step.Created[0].Tile.Special);
            Assert.AreEqual(0, step.Created[0].Tile.Type, "the rocket keeps the colour of its match");
            Assert.AreEqual(P(2, 0), step.Created[0].Position);
            Assert.AreEqual(4 * PointsPerTile + PointsPerSpecial, step.Score);
        }

        [Test]
        public void VerticalMatchOfFour_CreatesVerticalRocket()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 0, 0, 1);
            Set(board, 0, 1, 1);
            Set(board, 0, 3, 1);
            Set(board, 1, 2, 1);

            CascadeStep step = FirstStep(board, P(1, 2), P(0, 2));

            Assert.AreEqual(SpecialKind.RocketVertical, step.Created.Single().Tile.Special);
            Assert.AreEqual(P(0, 2), step.Created[0].Position);
        }

        [Test]
        public void LShapedMatch_CreatesBomb_AtTheCorner()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 0, 0, 2);
            Set(board, 1, 0, 2);
            Set(board, 2, 1, 2);
            Set(board, 2, 2, 2);
            Set(board, 3, 0, 2);

            CascadeStep step = FirstStep(board, P(3, 0), P(2, 0));

            Assert.AreEqual(2, step.Matches.Count, "a horizontal and a vertical run");
            Assert.AreEqual(5, step.Cleared.Count);
            Assert.AreEqual(SpecialKind.Bomb, step.Created.Single().Tile.Special);
            Assert.AreEqual(P(2, 0), step.Created[0].Position);
        }

        [Test]
        public void MatchOfFive_CreatesColourBomb_WithoutColour()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 0, 0, 3);
            Set(board, 1, 0, 3);
            Set(board, 3, 0, 3);
            Set(board, 4, 0, 3);
            Set(board, 2, 1, 3);

            CascadeStep step = FirstStep(board, P(2, 1), P(2, 0));

            Tile created = step.Created.Single().Tile;
            Assert.AreEqual(SpecialKind.ColorBomb, created.Special);
            Assert.AreEqual(Tile.NoType, created.Type);
            Assert.IsFalse(created.IsMatchable);
        }

        [Test]
        public void MatchOfThree_CreatesNothing()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 0, 0, 0);
            Set(board, 1, 0, 0);
            Set(board, 2, 1, 0);

            CascadeStep step = FirstStep(board, P(2, 1), P(2, 0));

            Assert.IsEmpty(step.Created);
            Assert.IsEmpty(step.Activations);
        }

        [Test]
        public void CascadeMatchOfFour_PlacesSpecialInTheMiddleOfTheRun()
        {
            var run = new Match(0, MatchOrientation.Horizontal, P(1, 3), 4);
            MatchGroup group = MatchGroup.FromMatches(new[] { run }).Single();

            Assert.AreEqual(SpecialKind.RocketHorizontal, group.ResultingSpecial);
            Assert.AreEqual(P(2, 3), group.ChooseSpecialCell(null));
        }

        [Test]
        public void RunsSharingACell_AreGroupedTogether_AndOtherRunsStaySeparate()
        {
            var horizontal = new Match(1, MatchOrientation.Horizontal, P(0, 2), 3);
            var vertical = new Match(1, MatchOrientation.Vertical, P(1, 0), 3);
            var unrelated = new Match(2, MatchOrientation.Horizontal, P(3, 5), 3);

            List<MatchGroup> groups = MatchGroup.FromMatches(new[] { horizontal, unrelated, vertical });

            Assert.AreEqual(2, groups.Count);
            MatchGroup cross = groups.Single(g => g.Type == 1);
            Assert.AreEqual(5, cross.Positions.Count);
            Assert.AreEqual(SpecialKind.Bomb, cross.ResultingSpecial);
            Assert.AreEqual(P(1, 2), cross.ChooseSpecialCell(null), "the crossing cell");
        }

        // --- Single activations

        [Test]
        public void MatchedRocket_ClearsItsWholeRow()
        {
            Board board = CreateBackground(Size, Size);
            Tile rocket = Set(board, 0, 2, 0, SpecialKind.RocketHorizontal);
            Set(board, 1, 2, 0);
            Set(board, 2, 3, 0);

            CascadeStep step = FirstStep(board, P(2, 3), P(2, 2));

            SpecialActivation activation = step.Activations.Single();
            Assert.AreSame(rocket, activation.Source);
            Assert.IsFalse(activation.IsCombo);
            CollectionAssert.AreEquivalent(Enumerable.Range(0, Size).Select(x => P(x, 2)), ClearedCells(step));
        }

        [Test]
        public void MatchedVerticalRocket_ClearsItsWholeColumn()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 0, 2, 0, SpecialKind.RocketVertical);
            Set(board, 1, 2, 0);
            Set(board, 2, 3, 0);

            CascadeStep step = FirstStep(board, P(2, 3), P(2, 2));

            HashSet<GridPosition> cleared = ClearedCells(step);
            Assert.AreEqual(Size + 2, cleared.Count, "column 0 plus the two other matched gems");
            Assert.IsTrue(Enumerable.Range(0, Size).All(y => cleared.Contains(P(0, y))));
        }

        [Test]
        public void MatchedBomb_ClearsTheSurroundingSquare()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 0, 2, 0);
            Set(board, 1, 2, 0);
            Set(board, 2, 3, 0, SpecialKind.Bomb);

            CascadeStep step = FirstStep(board, P(2, 3), P(2, 2));

            HashSet<GridPosition> cleared = ClearedCells(step);
            Assert.AreEqual(10, cleared.Count, "3x3 around (2,2) plus (0,2)");
            for (int y = 1; y <= 3; y++)
            {
                for (int x = 1; x <= 3; x++) Assert.IsTrue(cleared.Contains(P(x, y)), $"({x}, {y}) should be cleared");
            }
        }

        [Test]
        public void RocketHittingABomb_SetsTheBombOff_InTheSameStep()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 0, 2, 0, SpecialKind.RocketHorizontal);
            Set(board, 1, 2, 0);
            Set(board, 2, 3, 0);
            Tile bomb = Set(board, 5, 2, 1, SpecialKind.Bomb);

            CascadeStep step = FirstStep(board, P(2, 3), P(2, 2));

            Assert.AreEqual(2, step.Activations.Count);
            Assert.AreSame(bomb, step.Activations[1].Source);
            HashSet<GridPosition> cleared = ClearedCells(step);
            foreach (GridPosition cell in new[] { P(4, 1), P(5, 1), P(4, 3), P(5, 3) })
            {
                Assert.IsTrue(cleared.Contains(cell), $"{cell} is inside the chained bomb's blast");
            }

            Assert.AreEqual(cleared.Count, step.Cleared.Count, "every cell is cleared once");
        }

        // --- Swaps that activate specials directly

        [Test]
        public void SpecialSwappedWithPlainGem_WithoutMatch_IsRejected()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 0, 0, 0, SpecialKind.RocketHorizontal);

            SwapResult result = CreateEngine(board).TrySwap(P(0, 0), P(1, 0));

            Assert.AreEqual(SwapOutcome.NoMatch, result.Outcome);
        }

        [Test]
        public void ColourBombSwappedWithGem_ClearsEveryGemOfThatColour()
        {
            Board board = CreateBackground(Size, Size);
            Tile colorBomb = Set(board, 0, 0, Tile.NoType, SpecialKind.ColorBomb);
            int targetType = board[1, 0].Type;
            var expected = new HashSet<GridPosition>(board.AllPositions().Where(p => board[p].Type == targetType)) { P(0, 0) };

            CascadeStep step = FirstStep(board, P(0, 0), P(1, 0));

            Assert.IsEmpty(step.Matches, "no match was needed");
            SpecialActivation activation = step.Activations.Single();
            Assert.AreSame(colorBomb, activation.Source);
            Assert.AreEqual(targetType, activation.Partner.Type);
            CollectionAssert.AreEquivalent(expected, ClearedCells(step));
        }

        [Test]
        public void TwoRockets_ClearARowAndAColumn()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 2, 2, 0, SpecialKind.RocketHorizontal);
            Set(board, 3, 2, 1, SpecialKind.RocketVertical);

            CascadeStep step = FirstStep(board, P(2, 2), P(3, 2));

            Assert.IsTrue(step.Activations.Single().IsCombo);
            HashSet<GridPosition> cleared = ClearedCells(step);
            Assert.AreEqual(Size * 2 - 1, cleared.Count);
            Assert.IsTrue(cleared.All(p => p.Y == 2 || p.X == 3), "row 2 and column 3 through the swap target");
        }

        [Test]
        public void RocketAndBomb_ClearThreeRowsAndThreeColumns()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 2, 2, 0, SpecialKind.RocketHorizontal);
            Set(board, 3, 2, 1, SpecialKind.Bomb);

            CascadeStep step = FirstStep(board, P(2, 2), P(3, 2));

            HashSet<GridPosition> cleared = ClearedCells(step);
            Assert.AreEqual(3 * Size + 3 * Size - 9, cleared.Count);
            Assert.IsTrue(cleared.All(p => (p.Y >= 1 && p.Y <= 3) || (p.X >= 2 && p.X <= 4)));
        }

        [Test]
        public void TwoBombs_ClearAFiveByFiveSquare()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 2, 2, 0, SpecialKind.Bomb);
            Set(board, 3, 2, 1, SpecialKind.Bomb);

            CascadeStep step = FirstStep(board, P(2, 2), P(3, 2));

            HashSet<GridPosition> cleared = ClearedCells(step);
            Assert.AreEqual(25, cleared.Count);
            Assert.IsTrue(cleared.All(p => p.X >= 1 && p.X <= 5 && p.Y >= 0 && p.Y <= 4));
        }

        [Test]
        public void TwoColourBombs_ClearTheWholeBoard()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 2, 2, Tile.NoType, SpecialKind.ColorBomb);
            Set(board, 2, 3, Tile.NoType, SpecialKind.ColorBomb);

            CascadeStep step = FirstStep(board, P(2, 2), P(2, 3));

            Assert.AreEqual(Size * Size, step.Cleared.Count);
        }

        [Test]
        public void ColourBombAndRocket_TurnEveryGemOfThatColourIntoRockets()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 0, 0, Tile.NoType, SpecialKind.ColorBomb);
            Set(board, 1, 0, 0, SpecialKind.RocketHorizontal);
            Set(board, 5, 1, 0);
            Set(board, 4, 4, 0);

            CascadeStep step = FirstStep(board, P(0, 0), P(1, 0));

            // One colour-bomb activation, then the three gems of colour 0 in scan order (rockets alternate direction).
            Assert.AreEqual(4, step.Activations.Count);
            HashSet<GridPosition> cleared = ClearedCells(step);
            Assert.IsTrue(Enumerable.Range(0, Size).All(x => cleared.Contains(P(x, 0))), "row 0 from the first rocket");
            Assert.IsTrue(Enumerable.Range(0, Size).All(y => cleared.Contains(P(5, y))), "column 5 from the second");
            Assert.IsTrue(Enumerable.Range(0, Size).All(x => cleared.Contains(P(x, 4))), "row 4 from the third");
        }

        // --- Move detection with specials

        [Test]
        public void ColourBomb_AlwaysProvidesAValidMove()
        {
            Board board = CreateBackground(Size, Size);
            Assert.IsFalse(MoveFinder.HasValidMove(board), "background alone is deadlocked");

            Set(board, 3, 3, Tile.NoType, SpecialKind.ColorBomb);

            Assert.IsTrue(MoveFinder.HasValidMove(board));
            Assert.IsFalse(MatchFinder.HasAnyMatch(board), "a colour bomb never matches by colour");
        }

        [Test]
        public void TwoAdjacentSpecials_AreAValidMove()
        {
            Board board = CreateBackground(Size, Size);
            Set(board, 1, 1, 0, SpecialKind.Bomb);
            Set(board, 1, 2, 1, SpecialKind.RocketVertical);

            Assert.IsTrue(MoveFinder.IsValidSwap(board, P(1, 1), P(1, 2)));
            Assert.IsFalse(MoveFinder.IsMatchingSwap(board, P(1, 1), P(1, 2)));
        }

        [Test]
        public void RandomPlaythroughs_WithSpecials_KeepBoardInvariants()
        {
            int specialsCreated = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var random = new Pcg32Random(seed);
                var factory = new TileFactory(5, random);
                var generator = new BoardGenerator(factory);
                var engine = new Match3Engine(generator.Create(8, 8), factory, new BoardShuffler(random, generator),
                    new ScoringRules(PointsPerTile, 0, PointsPerSpecial));
                var picker = new Pcg32Random(seed * 13);

                for (int turn = 0; turn < 40; turn++)
                {
                    List<SwapMove> moves = MoveFinder.FindAll(engine.Board);
                    SwapMove move = moves[picker.NextInt(moves.Count)];
                    SwapResult result = engine.TrySwap(move.From, move.To);

                    Assert.IsTrue(result.IsSuccess, $"seed {seed} turn {turn}");
                    foreach (CascadeStep step in result.Cascades)
                    {
                        specialsCreated += step.Created.Count;
                        Assert.AreEqual(step.Cleared.Count, step.Cleared.Select(c => c.Tile.Id).Distinct().Count());
                    }

                    Assert.IsTrue(engine.Board.IsFull());
                    Assert.IsFalse(MatchFinder.HasAnyMatch(engine.Board));
                    Assert.IsTrue(MoveFinder.HasValidMove(engine.Board));
                    var ids = engine.Board.AllPositions().Select(p => engine.Board[p].Id).ToList();
                    Assert.AreEqual(ids.Count, ids.Distinct().Count(), "a tile is on the board twice");
                }
            }

            Assert.Greater(specialsCreated, 0, "random play should create special gems");
        }
    }
}
