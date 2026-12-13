using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>
    /// Finds valid swaps (see <see cref="IsValidSwap"/>). Used for deadlock detection and hints.
    /// Each candidate swap is applied, checked locally and reverted, so the
    /// board is unchanged when a call returns.
    /// </summary>
    public static class MoveFinder
    {
        public static bool HasValidMove(Board board) => TryFindMove(board, out _);

        public static bool TryFindMove(Board board, out SwapMove move)
        {
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    var from = new GridPosition(x, y);
                    if (TryCandidate(board, from, from + GridPosition.Right, out move)) return true;
                    if (TryCandidate(board, from, from + GridPosition.Up, out move)) return true;
                }
            }

            move = default;
            return false;
        }

        public static List<SwapMove> FindAll(Board board)
        {
            var moves = new List<SwapMove>();
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    var from = new GridPosition(x, y);
                    if (TryCandidate(board, from, from + GridPosition.Right, out SwapMove right)) moves.Add(right);
                    if (TryCandidate(board, from, from + GridPosition.Up, out SwapMove up)) moves.Add(up);
                }
            }

            return moves;
        }

        /// <summary>True when swapping the two cells would produce a match at either of them.</summary>
        public static bool IsMatchingSwap(Board board, GridPosition a, GridPosition b)
        {
            if (!board.Contains(a) || !board.Contains(b) || !a.IsAdjacentTo(b)) return false;

            Tile tileA = board[a];
            Tile tileB = board[b];
            if (tileA == null || tileB == null || tileA.Type == tileB.Type) return false;

            board.Swap(a, b);
            bool matches = MatchFinder.HasMatchAt(board, a) || MatchFinder.HasMatchAt(board, b);
            board.Swap(a, b);
            return matches;
        }

        /// <summary>
        /// True when the engine would accept the swap: it creates a match, or it sets off specials
        /// directly (a colour bomb with anything, or two rockets/bombs together).
        /// </summary>
        public static bool IsValidSwap(Board board, GridPosition a, GridPosition b)
        {
            if (!board.Contains(a) || !board.Contains(b) || !a.IsAdjacentTo(b)) return false;
            return SpecialEffects.IsActivatingSwap(board[a], board[b]) || IsMatchingSwap(board, a, b);
        }

        private static bool TryCandidate(Board board, GridPosition a, GridPosition b, out SwapMove move)
        {
            if (IsValidSwap(board, a, b))
            {
                move = new SwapMove(a, b);
                return true;
            }

            move = default;
            return false;
        }
    }
}
