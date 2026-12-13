namespace JewelForge.Core
{
    /// <summary>
    /// Picks the move to suggest to an idle player: a swap that sets off specials directly beats one that
    /// matches an existing special or creates a new one, which beats a plain match. Ties keep <see cref="MoveFinder"/>'s scan order,
    /// so the hint is deterministic. The board is unchanged when a call returns.
    /// </summary>
    public static class HintFinder
    {
        private const int PlainMatchValue = 1;
        private const int CreatesSpecialValue = 2;
        private const int ActivatesSpecialValue = 3;

        public static bool TryFindHint(Board board, out SwapMove hint)
        {
            hint = default;
            int bestValue = 0;
            foreach (SwapMove move in MoveFinder.FindAll(board))
            {
                int value = Evaluate(board, move);
                if (value > bestValue)
                {
                    bestValue = value;
                    hint = move;
                }
            }

            return bestValue > 0;
        }

        private static int Evaluate(Board board, SwapMove move)
        {
            if (SpecialEffects.IsActivatingSwap(board[move.From], board[move.To])) return ActivatesSpecialValue;
            if (board[move.From].IsSpecial || board[move.To].IsSpecial) return CreatesSpecialValue;

            board.Swap(move.From, move.To);
            bool createsSpecial = false;
            foreach (MatchGroup group in MatchGroup.FromMatches(MatchFinder.FindAll(board)))
            {
                bool touchesMove = group.Contains(move.From) || group.Contains(move.To);
                if (touchesMove && group.ResultingSpecial != SpecialKind.None)
                {
                    createsSpecial = true;
                    break;
                }
            }

            board.Swap(move.From, move.To);
            return createsSpecial ? CreatesSpecialValue : PlainMatchValue;
        }
    }
}
