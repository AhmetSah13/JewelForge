using System;
using System.Collections.Generic;
using System.Text;

namespace JewelForge.Core
{
    /// <summary>
    /// Rectangular grid of tiles. A null cell is empty (only transient, during resolution).
    /// The board holds state only; rules live in the finder/resolver classes.
    /// Each cell also has a blocker layer count (0 = no blocker): blockers belong to the cell,
    /// not to the tile, so they stay put while tiles fall or shuffle through them.
    /// </summary>
    public sealed class Board
    {
        private readonly Tile[] _cells;
        private readonly int[] _blockers;

        public Board(int width, int height)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width), width, "Width must be positive.");
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be positive.");

            Width = width;
            Height = height;
            _cells = new Tile[width * height];
            _blockers = new int[width * height];
        }

        public int Width { get; }
        public int Height { get; }

        public Tile this[GridPosition position]
        {
            get => _cells[IndexOf(position.X, position.Y)];
            set => _cells[IndexOf(position.X, position.Y)] = value;
        }

        public Tile this[int x, int y]
        {
            get => _cells[IndexOf(x, y)];
            set => _cells[IndexOf(x, y)] = value;
        }

        public bool Contains(GridPosition position) => Contains(position.X, position.Y);

        public bool Contains(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

        public void Swap(GridPosition a, GridPosition b)
        {
            int ia = IndexOf(a.X, a.Y);
            int ib = IndexOf(b.X, b.Y);
            (_cells[ia], _cells[ib]) = (_cells[ib], _cells[ia]);
        }

        /// <summary>Removes every tile. Blockers are part of the level layout and are kept.</summary>
        public void Clear()
        {
            Array.Clear(_cells, 0, _cells.Length);
        }

        /// <summary>Remaining blocker layers at a cell; 0 when the cell has no blocker.</summary>
        public int GetBlockerLayers(GridPosition position) => _blockers[IndexOf(position.X, position.Y)];

        public void SetBlockerLayers(GridPosition position, int layers)
        {
            if (layers < 0) throw new ArgumentOutOfRangeException(nameof(layers), layers, "Blocker layers cannot be negative.");
            _blockers[IndexOf(position.X, position.Y)] = layers;
        }

        /// <summary>Number of cells that still hold a blocker.</summary>
        public int CountBlockers()
        {
            int count = 0;
            for (int i = 0; i < _blockers.Length; i++)
            {
                if (_blockers[i] > 0) count++;
            }

            return count;
        }

        /// <summary>True when every cell holds a tile.</summary>
        public bool IsFull()
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                if (_cells[i] == null) return false;
            }

            return true;
        }

        /// <summary>Enumerates positions row by row, bottom to top, left to right.</summary>
        public IEnumerable<GridPosition> AllPositions()
        {
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    yield return new GridPosition(x, y);
                }
            }
        }

        /// <summary>
        /// Gem types as a [x, y] array; -1 marks an empty cell. Useful for comparisons in tests and tools.
        /// </summary>
        public int[,] ToTypeGrid()
        {
            var grid = new int[Width, Height];
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    grid[x, y] = this[x, y]?.Type ?? -1;
                }
            }

            return grid;
        }

        /// <summary>Human readable dump, top row first ('.' = empty, '*' = colour bomb).</summary>
        public override string ToString()
        {
            var builder = new StringBuilder();
            for (int y = Height - 1; y >= 0; y--)
            {
                for (int x = 0; x < Width; x++)
                {
                    Tile tile = this[x, y];
                    builder.Append(tile == null ? "." : tile.IsMatchable ? tile.Type.ToString() : "*");
                }

                if (y > 0) builder.Append('\n');
            }

            return builder.ToString();
        }

        private int IndexOf(int x, int y)
        {
            if (!Contains(x, y))
            {
                throw new ArgumentOutOfRangeException(nameof(x), $"Position ({x}, {y}) is outside a {Width}x{Height} board.");
            }

            return y * Width + x;
        }
    }
}
