using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>
    /// Which cells each special gem and each special + special combination clears. Pure geometry
    /// over the board; the order of the returned cells is deterministic (bottom-to-top, left-to-right).
    /// </summary>
    public static class SpecialEffects
    {
        /// <summary>A bomb clears the square of this radius around itself (3x3).</summary>
        public const int BombRadius = 1;

        /// <summary>Bomb + bomb clears the square of this radius (5x5).</summary>
        public const int DoubleBombRadius = 2;

        /// <summary>Rocket + bomb clears this many rows and columns centred on the swap (3 + 3).</summary>
        public const int RocketBombBandWidth = 3;

        /// <summary>True when swapping these two tiles activates them without needing a match.</summary>
        public static bool IsActivatingSwap(Tile a, Tile b)
        {
            if (a == null || b == null) return false;
            if (a.Special == SpecialKind.ColorBomb || b.Special == SpecialKind.ColorBomb) return true;
            return a.IsSpecial && b.IsSpecial;
        }

        /// <summary>Cells cleared when a single special at <paramref name="origin"/> is set off by a match or another special.</summary>
        public static List<GridPosition> AreaOf(Board board, SpecialKind special, GridPosition origin)
        {
            switch (special)
            {
                case SpecialKind.RocketHorizontal: return Rows(board, origin.Y, 1);
                case SpecialKind.RocketVertical: return Columns(board, origin.X, 1);
                case SpecialKind.Bomb: return Square(board, origin, BombRadius);
                case SpecialKind.ColorBomb: return CellsOfType(board, MostCommonType(board));
                default: return new List<GridPosition> { origin };
            }
        }

        /// <summary>Cells cleared by swapping two rockets/bombs together at <paramref name="origin"/>.</summary>
        public static List<GridPosition> ComboArea(Board board, SpecialKind a, SpecialKind b, GridPosition origin)
        {
            bool aBomb = a == SpecialKind.Bomb;
            bool bBomb = b == SpecialKind.Bomb;

            if (aBomb && bBomb) return Square(board, origin, DoubleBombRadius);

            int band = aBomb || bBomb ? RocketBombBandWidth : 1;
            List<GridPosition> area = Rows(board, origin.Y, band);
            foreach (GridPosition position in Columns(board, origin.X, band))
            {
                if (position.Y < origin.Y - band / 2 || position.Y > origin.Y + band / 2) area.Add(position);
            }

            return area;
        }

        /// <summary>Every tile of <paramref name="type"/> on the board.</summary>
        public static List<GridPosition> CellsOfType(Board board, int type)
        {
            var cells = new List<GridPosition>();
            if (type == Tile.NoType) return cells;

            foreach (GridPosition position in board.AllPositions())
            {
                Tile tile = board[position];
                if (tile != null && tile.Type == type) cells.Add(position);
            }

            return cells;
        }

        public static List<GridPosition> AllCells(Board board) => new List<GridPosition>(board.AllPositions());

        /// <summary>
        /// Colour a colour bomb targets when it is set off without a partner: the most common
        /// colour on the board, lowest type on ties, so the choice is deterministic.
        /// </summary>
        public static int MostCommonType(Board board)
        {
            var counts = new Dictionary<int, int>();
            int best = Tile.NoType;
            int bestCount = 0;
            foreach (GridPosition position in board.AllPositions())
            {
                Tile tile = board[position];
                if (tile == null || !tile.IsMatchable) continue;

                counts.TryGetValue(tile.Type, out int count);
                counts[tile.Type] = ++count;
                if (count > bestCount || (count == bestCount && tile.Type < best))
                {
                    best = tile.Type;
                    bestCount = count;
                }
            }

            return best;
        }

        private static List<GridPosition> Rows(Board board, int centreY, int band)
        {
            var cells = new List<GridPosition>();
            for (int y = centreY - band / 2; y <= centreY + band / 2; y++)
            {
                if (y < 0 || y >= board.Height) continue;
                for (int x = 0; x < board.Width; x++) cells.Add(new GridPosition(x, y));
            }

            return cells;
        }

        private static List<GridPosition> Columns(Board board, int centreX, int band)
        {
            var cells = new List<GridPosition>();
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = centreX - band / 2; x <= centreX + band / 2; x++)
                {
                    if (x >= 0 && x < board.Width) cells.Add(new GridPosition(x, y));
                }
            }

            return cells;
        }

        private static List<GridPosition> Square(Board board, GridPosition centre, int radius)
        {
            var cells = new List<GridPosition>();
            for (int y = centre.Y - radius; y <= centre.Y + radius; y++)
            {
                for (int x = centre.X - radius; x <= centre.X + radius; x++)
                {
                    if (board.Contains(x, y)) cells.Add(new GridPosition(x, y));
                }
            }

            return cells;
        }
    }
}
