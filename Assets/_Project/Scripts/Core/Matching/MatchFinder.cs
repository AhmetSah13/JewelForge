using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>Detects horizontal and vertical runs of matching tiles.</summary>
    public static class MatchFinder
    {
        public const int MinMatchLength = 3;

        /// <summary>
        /// Returns every maximal horizontal and vertical run of at least <see cref="MinMatchLength"/>.
        /// Overlapping runs (L/T/+ shapes) are reported separately; callers merge their positions.
        /// </summary>
        public static List<Match> FindAll(Board board)
        {
            var matches = new List<Match>();

            for (int y = 0; y < board.Height; y++)
            {
                ScanLine(board, new GridPosition(0, y), GridPosition.Right, board.Width, MatchOrientation.Horizontal, matches);
            }

            for (int x = 0; x < board.Width; x++)
            {
                ScanLine(board, new GridPosition(x, 0), GridPosition.Up, board.Height, MatchOrientation.Vertical, matches);
            }

            return matches;
        }

        public static bool HasAnyMatch(Board board)
        {
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (HasMatchAt(board, new GridPosition(x, y))) return true;
                }
            }

            return false;
        }

        /// <summary>True when the tile at <paramref name="position"/> is part of a horizontal or vertical run.</summary>
        public static bool HasMatchAt(Board board, GridPosition position)
        {
            Tile tile = board[position];
            if (tile == null || !tile.IsMatchable) return false;

            int horizontal = 1 + CountSameType(board, position, GridPosition.Left, tile.Type)
                               + CountSameType(board, position, GridPosition.Right, tile.Type);
            if (horizontal >= MinMatchLength) return true;

            int vertical = 1 + CountSameType(board, position, GridPosition.Down, tile.Type)
                             + CountSameType(board, position, GridPosition.Up, tile.Type);
            return vertical >= MinMatchLength;
        }

        private static int CountSameType(Board board, GridPosition origin, GridPosition step, int type)
        {
            int count = 0;
            GridPosition current = origin + step;
            while (board.Contains(current))
            {
                Tile tile = board[current];
                if (tile == null || tile.Type != type) break;
                count++;
                current += step;
            }

            return count;
        }

        private static void ScanLine(Board board, GridPosition start, GridPosition step, int length,
            MatchOrientation orientation, List<Match> results)
        {
            int runStartIndex = 0;
            int runType = -1;
            GridPosition runStart = start;
            GridPosition current = start;

            // Iterate one past the end so the final run is flushed by the same code path.
            for (int i = 0; i <= length; i++)
            {
                int type = -1;
                if (i < length)
                {
                    Tile tile = board[current];
                    type = tile?.Type ?? -1;
                }

                if (type != runType || type == -1)
                {
                    int runLength = i - runStartIndex;
                    if (runType != -1 && runLength >= MinMatchLength)
                    {
                        results.Add(new Match(runType, orientation, runStart, runLength));
                    }

                    runType = type;
                    runStartIndex = i;
                    runStart = current;
                }

                current += step;
            }
        }
    }
}
