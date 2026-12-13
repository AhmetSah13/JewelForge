using System;
using JewelForge.Core;

namespace JewelForge.Core.Tests
{
    /// <summary>Helpers that build boards from readable layouts for deterministic tests.</summary>
    internal static class BoardTestUtility
    {
        /// <summary>
        /// Builds a board from rows written top row first, one digit per tile type ('.' = empty),
        /// so the layout in the test source looks like the board on screen.
        /// </summary>
        public static Board FromRows(params string[] rowsTopFirst)
        {
            int height = rowsTopFirst.Length;
            int width = rowsTopFirst[0].Length;
            var board = new Board(width, height);
            int nextId = 0;

            for (int row = 0; row < height; row++)
            {
                string line = rowsTopFirst[row];
                if (line.Length != width) throw new ArgumentException("All rows must have the same length.");

                int y = height - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    char c = line[x];
                    board[x, y] = c == '.' ? null : new Tile(nextId++, c - '0');
                }
            }

            return board;
        }

        /// <summary>
        /// Board with no match and no valid move: type(x, y) = (x + 2y) mod 6. Same types are at
        /// least three cells apart along any row or column, so no single swap can line up three.
        /// </summary>
        public static Board CreateDeadlockedBoard(int width, int height)
        {
            var board = new Board(width, height);
            int id = 0;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    board[x, y] = new Tile(id++, (x + 2 * y) % 6);
                }
            }

            return board;
        }

        /// <summary>First id used by <see cref="Set"/>, well above the ids of generated backgrounds.</summary>
        private const int PlacedTileIdBase = 100000;

        /// <summary>
        /// Match-free, move-free background using types 4..9 only: type(x, y) = 4 + (x + 2y) mod 6.
        /// Tests place types 0..3 and special gems on top with <see cref="Set"/>, so the only
        /// interactions on the board are the ones the test sets up.
        /// </summary>
        public static Board CreateBackground(int width, int height)
        {
            var board = new Board(width, height);
            int id = 0;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    board[x, y] = new Tile(id++, 4 + (x + 2 * y) % 6);
                }
            }

            return board;
        }

        /// <summary>Places a new tile (optionally special) at a cell and returns it.</summary>
        public static Tile Set(Board board, int x, int y, int type, SpecialKind special = SpecialKind.None)
        {
            var tile = new Tile(PlacedTileIdBase + y * board.Width + x, type, special);
            board[x, y] = tile;
            return tile;
        }

        /// <summary>Random source that replays a fixed sequence (wrapping), for scripted refills.</summary>
        public sealed class SequenceRandom : IRandomSource
        {
            private readonly int[] _values;
            private int _index;

            public SequenceRandom(params int[] values)
            {
                _values = values;
            }

            public int NextInt(int maxExclusive)
            {
                int value = _values[_index % _values.Length] % maxExclusive;
                _index++;
                return value;
            }
        }
    }
}
