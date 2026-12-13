using System;
using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>
    /// Parses a readable blocker layout: one string per row, top row first, one character per
    /// cell: '.' for no blocker, '1'-'3' for a blocker with that many layers. An empty layout means
    /// no blockers. Rows are written top first so the data looks like the board on screen.
    /// </summary>
    public static class BlockerLayout
    {
        public const char EmptyCell = '.';

        public static List<BlockerPlacement> Parse(IReadOnlyList<string> rowsTopFirst, int width, int height)
        {
            var blockers = new List<BlockerPlacement>();
            if (rowsTopFirst == null || rowsTopFirst.Count == 0) return blockers;

            if (rowsTopFirst.Count != height)
            {
                throw new FormatException($"Blocker layout has {rowsTopFirst.Count} rows but the board is {height} rows high.");
            }

            for (int row = 0; row < height; row++)
            {
                string line = rowsTopFirst[row] ?? string.Empty;
                if (line.Length != width)
                {
                    throw new FormatException($"Blocker layout row {row} has {line.Length} cells but the board is {width} wide.");
                }

                int y = height - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    char c = line[x];
                    if (c == EmptyCell) continue;

                    int layers = c - '0';
                    if (layers < 1 || layers > GameSessionSettings.MaxBlockerLayers)
                    {
                        throw new FormatException(
                            $"Blocker layout cell ({x}, {y}) is '{c}'; use '{EmptyCell}' or 1-{GameSessionSettings.MaxBlockerLayers}.");
                    }

                    blockers.Add(new BlockerPlacement(new GridPosition(x, y), layers));
                }
            }

            return blockers;
        }
    }
}
