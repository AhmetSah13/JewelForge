using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace JewelForge.Core.Tests
{
    /// <summary>Readable layouts, starting gems (presets) in generation and their validation.</summary>
    public class LevelLayoutTests
    {
        private static GridPosition P(int x, int y) => new GridPosition(x, y);

        [Test]
        public void LayoutRows_GetAndSet_UseBottomLeftCoordinates()
        {
            string[] rows = LayoutRows.SetCell(Array.Empty<string>(), 3, 2, 0, 0, '1');
            CollectionAssert.AreEqual(new[] { "...", "1.." }, rows);
            Assert.AreEqual('1', LayoutRows.GetCell(rows, 3, 2, 0, 0));
            Assert.AreEqual(LayoutRows.EmptyCell, LayoutRows.GetCell(Array.Empty<string>(), 3, 2, 2, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => LayoutRows.SetCell(rows, 3, 2, 3, 0, '1'));
        }

        [Test]
        public void LayoutRows_Resize_KeepsCellsAtTheirCoordinates()
        {
            string[] rows = { "2..", "..1" }; // (0,1) = 2, (2,0) = 1

            string[] larger = LayoutRows.Resize(rows, 3, 2, 4, 3);
            CollectionAssert.AreEqual(new[] { "....", "2...", "..1." }, larger);

            string[] smaller = LayoutRows.Resize(rows, 3, 2, 2, 1);
            CollectionAssert.AreEqual(new[] { ".." }, smaller, "cells outside the new size are dropped");

            Assert.IsEmpty(LayoutRows.Resize(Array.Empty<string>(), 3, 2, 5, 5), "an empty layout stays empty");
        }

        [Test]
        public void LayoutRows_IsEmpty_IgnoresEmptyCells()
        {
            Assert.IsTrue(LayoutRows.IsEmpty(null));
            Assert.IsTrue(LayoutRows.IsEmpty(new[] { "...", "..." }));
            Assert.IsFalse(LayoutRows.IsEmpty(new[] { "...", ".3." }));
        }

        [Test]
        public void TileLayout_ParsesDigits_AndRejectsBadShapes()
        {
            List<TilePreset> presets = TileLayout.Parse(new[] { "0..", "..4" }, 3, 2);
            Assert.AreEqual(2, presets.Count);
            Assert.AreEqual(P(0, 1), presets[0].Position);
            Assert.AreEqual(0, presets[0].Type);
            Assert.AreEqual(P(2, 0), presets[1].Position);
            Assert.AreEqual(4, presets[1].Type);

            Assert.IsEmpty(TileLayout.Parse(Array.Empty<string>(), 3, 2));
            Assert.Throws<FormatException>(() => TileLayout.Parse(new[] { "..." }, 3, 2), "wrong row count");
            Assert.Throws<FormatException>(() => TileLayout.Parse(new[] { "....", "..." }, 3, 2), "wrong width");
            Assert.Throws<FormatException>(() => TileLayout.Parse(new[] { "x..", "..." }, 3, 2), "not a digit");
        }

        [Test]
        public void Generator_PlacesPresets_WithoutMatches_AndWithAMove([Range(1, 60)] int seed)
        {
            var presets = new List<TilePreset>
            {
                new TilePreset(P(2, 2), 0), new TilePreset(P(3, 2), 3), new TilePreset(P(2, 3), 3), new TilePreset(P(3, 3), 0),
                new TilePreset(P(0, 7), 5), new TilePreset(P(7, 0), 1),
            };

            Board board = new BoardGenerator(new TileFactory(6, new Pcg32Random(seed))).Create(8, 8, presets);

            foreach (TilePreset preset in presets) Assert.AreEqual(preset.Type, board[preset.Position].Type, $"preset at {preset.Position}");
            Assert.IsTrue(board.IsFull());
            Assert.IsFalse(MatchFinder.HasAnyMatch(board));
            Assert.IsTrue(MoveFinder.HasValidMove(board));
        }

        [Test]
        public void Generator_ExcludesTypesThatWouldCompleteARunWithPresetsAboveOrRight()
        {
            // (1,0) sits between two preset 2s and (0,0) below two preset 1s: those types must be excluded.
            var presets = new List<TilePreset>
            {
                new TilePreset(P(0, 1), 1), new TilePreset(P(0, 2), 1),
                new TilePreset(P(2, 0), 2), new TilePreset(P(1, 1), 0),
            };

            for (int seed = 1; seed <= 200; seed++)
            {
                Board board = new BoardGenerator(new TileFactory(4, new Pcg32Random(seed))).Create(4, 4, presets);
                Assert.IsFalse(MatchFinder.HasAnyMatch(board), $"seed {seed}:\n{board}");
            }
        }

        [Test]
        public void Generator_WithoutPresets_MatchesThePhase1Algorithm([Range(1, 40)] int seed)
        {
            Board current = new BoardGenerator(new TileFactory(6, new Pcg32Random(seed))).Create(8, 8);
            Board legacy = LegacyGenerate(8, 8, 6, seed);
            Assert.AreEqual(legacy.ToString(), current.ToString(), "existing seeds must keep producing the same boards");
        }

        [Test]
        public void Generator_FailsClearly_WhenPresetsLeaveNoTypeForACell()
        {
            // With three types, (2,2) has a pair of 0s on its left, 1s on its right and 2s below it.
            var presets = new List<TilePreset>
            {
                new TilePreset(P(0, 2), 0), new TilePreset(P(1, 2), 0),
                new TilePreset(P(3, 2), 1), new TilePreset(P(4, 2), 1),
                new TilePreset(P(2, 0), 2), new TilePreset(P(2, 1), 2),
            };

            var generator = new BoardGenerator(new TileFactory(3, new Pcg32Random(1)));
            Assert.Throws<InvalidOperationException>(() => generator.Create(5, 5, presets));
        }

        [Test]
        public void Settings_RejectPresetsThatMatch_OutOfRange_OrOverlap()
        {
            var goals = new[] { LevelGoal.Score(100) };
            var scoring = new ScoringRules(10);
            TilePreset[] matching = { new TilePreset(P(0, 0), 1), new TilePreset(P(1, 0), 1), new TilePreset(P(2, 0), 1) };
            Assert.Throws<ArgumentException>(() => new GameSessionSettings(8, 8, 6, 20, goals, scoring, null, matching));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new GameSessionSettings(8, 8, 5, 20, goals, scoring, null, new[] { new TilePreset(P(0, 0), 5) }));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new GameSessionSettings(8, 8, 6, 20, goals, scoring, null, new[] { new TilePreset(P(8, 0), 1) }));
            Assert.Throws<ArgumentException>(() =>
                new GameSessionSettings(8, 8, 6, 20, goals, scoring, null, new[] { new TilePreset(P(1, 1), 1), new TilePreset(P(1, 1), 2) }));
        }

        [Test]
        public void Session_StartsWithPresets_ForEverySeed()
        {
            var presets = new[] { new TilePreset(P(4, 4), 2), new TilePreset(P(5, 5), 2) };
            var settings = new GameSessionSettings(7, 9, 5, 20, new[] { LevelGoal.Score(100) }, new ScoringRules(10), null, presets);
            var session = new GameSession(settings);

            foreach (int seed in Enumerable.Range(1, 20))
            {
                session.StartNewGame(seed);
                Assert.AreEqual(7, session.Board.Width);
                Assert.AreEqual(9, session.Board.Height);
                Assert.AreEqual(2, session.Board[4, 4].Type);
                Assert.AreEqual(2, session.Board[5, 5].Type);
            }
        }

        /// <summary>The Phase 1/2 generator: each cell excludes only the two-left and two-below runs.</summary>
        private static Board LegacyGenerate(int width, int height, int types, int seed)
        {
            var factory = new TileFactory(types, new Pcg32Random(seed));
            var board = new Board(width, height);
            for (int attempt = 0; attempt < BoardGenerator.DefaultMaxAttempts; attempt++)
            {
                board.Clear();
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int left = x >= 2 && board[x - 1, y].Type == board[x - 2, y].Type ? board[x - 1, y].Type : -1;
                        int down = y >= 2 && board[x, y - 1].Type == board[x, y - 2].Type ? board[x, y - 1].Type : -1;
                        board[x, y] = factory.CreateRandomExcluding(left, down);
                    }
                }

                if (MoveFinder.HasValidMove(board)) return board;
            }

            throw new InvalidOperationException("legacy generation failed");
        }
    }
}
