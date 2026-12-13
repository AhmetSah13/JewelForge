using System;
using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>
    /// Helpers for the readable per-cell layouts stored in level data: one string per board row,
    /// top row first, one character per cell, <see cref="EmptyCell"/> for "nothing here".
    /// An empty list stands for a layout where every cell is empty.
    /// </summary>
    public static class LayoutRows
    {
        public const char EmptyCell = '.';

        /// <summary>Character at (x, y), where y = 0 is the bottom row. Empty layouts return <see cref="EmptyCell"/>.</summary>
        public static char GetCell(IReadOnlyList<string> rowsTopFirst, int width, int height, int x, int y)
        {
            if (x < 0 || x >= width || y < 0 || y >= height) throw new ArgumentOutOfRangeException(nameof(x), $"({x}, {y}) is outside {width}x{height}.");
            if (rowsTopFirst == null || rowsTopFirst.Count == 0) return EmptyCell;

            int row = height - 1 - y;
            if (row >= rowsTopFirst.Count) return EmptyCell;
            string line = rowsTopFirst[row] ?? string.Empty;
            return x < line.Length ? line[x] : EmptyCell;
        }

        /// <summary>Returns a full-size copy of the layout with (x, y) set to <paramref name="value"/>.</summary>
        public static string[] SetCell(IReadOnlyList<string> rowsTopFirst, int width, int height, int x, int y, char value)
        {
            if (x < 0 || x >= width || y < 0 || y >= height) throw new ArgumentOutOfRangeException(nameof(x), $"({x}, {y}) is outside {width}x{height}.");

            char[][] grid = ToGrid(rowsTopFirst, width, height, width, height);
            grid[height - 1 - y][x] = value;
            return FromGrid(grid);
        }

        /// <summary>
        /// Resizes a layout to <paramref name="newWidth"/> x <paramref name="newHeight"/>, keeping the
        /// bottom-left corner in place so cell coordinates (y = 0 is the bottom row) do not move.
        /// New cells are empty; an empty layout stays empty.
        /// </summary>
        public static string[] Resize(IReadOnlyList<string> rowsTopFirst, int oldWidth, int oldHeight, int newWidth, int newHeight)
        {
            if (newWidth < 1 || newHeight < 1) throw new ArgumentOutOfRangeException(nameof(newWidth), "Layouts need at least one cell.");
            if (IsEmpty(rowsTopFirst)) return Array.Empty<string>();

            var resized = new char[newHeight][];
            for (int row = 0; row < newHeight; row++)
            {
                resized[row] = new string(EmptyCell, newWidth).ToCharArray();
                int y = newHeight - 1 - row;
                if (y >= oldHeight) continue;

                for (int x = 0; x < Math.Min(oldWidth, newWidth); x++)
                {
                    resized[row][x] = GetCell(rowsTopFirst, oldWidth, oldHeight, x, y);
                }
            }

            return FromGrid(resized);
        }

        /// <summary>True when the layout has no rows or only empty cells.</summary>
        public static bool IsEmpty(IReadOnlyList<string> rowsTopFirst)
        {
            if (rowsTopFirst == null) return true;
            foreach (string line in rowsTopFirst)
            {
                if (line == null) continue;
                foreach (char c in line)
                {
                    if (c != EmptyCell) return false;
                }
            }

            return true;
        }

        private static char[][] ToGrid(IReadOnlyList<string> rowsTopFirst, int sourceWidth, int sourceHeight, int width, int height)
        {
            var grid = new char[height][];
            for (int row = 0; row < height; row++)
            {
                grid[row] = new char[width];
                int y = height - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    grid[row][x] = x < sourceWidth && y < sourceHeight ? GetCell(rowsTopFirst, sourceWidth, sourceHeight, x, y) : EmptyCell;
                }
            }

            return grid;
        }

        private static string[] FromGrid(char[][] grid)
        {
            var rows = new string[grid.Length];
            for (int i = 0; i < grid.Length; i++) rows[i] = new string(grid[i]);
            return rows;
        }
    }

    /// <summary>A gem of a fixed type placed on the starting board by the level designer.</summary>
    public readonly struct TilePreset
    {
        public readonly GridPosition Position;
        public readonly int Type;

        public TilePreset(GridPosition position, int type)
        {
            Position = position;
            Type = type;
        }
    }

    /// <summary>
    /// Parses the starting-tile layout of a level: '.' for a random gem, '0'-'9' for a gem of that
    /// type. Whether the type is in play is checked by <see cref="GameSessionSettings"/>.
    /// </summary>
    public static class TileLayout
    {
        public static List<TilePreset> Parse(IReadOnlyList<string> rowsTopFirst, int width, int height)
        {
            var presets = new List<TilePreset>();
            if (rowsTopFirst == null || rowsTopFirst.Count == 0) return presets;

            if (rowsTopFirst.Count != height)
            {
                throw new FormatException($"Starting tile layout has {rowsTopFirst.Count} rows but the board is {height} rows high.");
            }

            for (int row = 0; row < height; row++)
            {
                string line = rowsTopFirst[row] ?? string.Empty;
                if (line.Length != width)
                {
                    throw new FormatException($"Starting tile layout row {row} has {line.Length} cells but the board is {width} wide.");
                }

                int y = height - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    char c = line[x];
                    if (c == LayoutRows.EmptyCell) continue;
                    if (c < '0' || c > '9')
                    {
                        throw new FormatException($"Starting tile layout cell ({x}, {y}) is '{c}'; use '{LayoutRows.EmptyCell}' or a gem type digit.");
                    }

                    presets.Add(new TilePreset(new GridPosition(x, y), c - '0'));
                }
            }

            return presets;
        }
    }
}
