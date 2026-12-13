using System;
using System.Collections.Generic;

namespace JewelForge.Core
{
    public enum SwapOutcome
    {
        /// <summary>The swap created a match and the board was resolved.</summary>
        Success,
        /// <summary>A position is outside the board.</summary>
        OutOfBounds,
        /// <summary>The cells do not share an edge.</summary>
        NotAdjacent,
        /// <summary>A cell is empty; only possible mid-resolution.</summary>
        EmptyCell,
        /// <summary>The swap would not create a match; the board is unchanged.</summary>
        NoMatch,
        /// <summary>The session is not accepting moves (resolving or game over).</summary>
        InputLocked
    }

    /// <summary>
    /// Complete, already-applied outcome of a swap request. The domain resolves everything
    /// synchronously; the presentation layer replays the steps as animations.
    /// </summary>
    public sealed class SwapResult
    {
        private SwapResult(SwapOutcome outcome, SwapMove move, IReadOnlyList<CascadeStep> cascades,
            ShuffleResult shuffle, int scoreGained)
        {
            Outcome = outcome;
            Move = move;
            Cascades = cascades;
            Shuffle = shuffle;
            ScoreGained = scoreGained;
        }

        public SwapOutcome Outcome { get; }
        public SwapMove Move { get; }
        public IReadOnlyList<CascadeStep> Cascades { get; }

        /// <summary>Set when the board deadlocked after resolution and had to be reshuffled; otherwise null.</summary>
        public ShuffleResult Shuffle { get; }

        public int ScoreGained { get; }

        public bool IsSuccess => Outcome == SwapOutcome.Success;

        /// <summary>True when the presentation has something to animate (a resolved or a rejected-but-attempted swap).</summary>
        public bool RequiresPlayback => Outcome == SwapOutcome.Success || Outcome == SwapOutcome.NoMatch;

        public static SwapResult Succeeded(SwapMove move, IReadOnlyList<CascadeStep> cascades, ShuffleResult shuffle, int scoreGained)
        {
            return new SwapResult(SwapOutcome.Success, move, cascades, shuffle, scoreGained);
        }

        public static SwapResult Rejected(SwapOutcome outcome, SwapMove move)
        {
            if (outcome == SwapOutcome.Success)
            {
                throw new ArgumentException("A rejected swap cannot have a success outcome.", nameof(outcome));
            }

            return new SwapResult(outcome, move, Array.Empty<CascadeStep>(), null, 0);
        }
    }
}
