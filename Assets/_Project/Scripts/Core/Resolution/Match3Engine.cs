using System;
using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>
    /// Match-3 rules: validates a swap, then clears matches, applies gravity and refill, and
    /// repeats for cascades until the board is stable. A deadlocked result is reshuffled.
    /// </summary>
    public sealed class Match3Engine
    {
        /// <summary>
        /// Guard against a runaway resolution loop. Each pass needs a random refill to create a
        /// new match, so reaching this means a bug, not bad luck; failing loudly beats hanging.
        /// </summary>
        public const int MaxCascadeSteps = 1000;

        private readonly TileFactory _factory;
        private readonly BoardShuffler _shuffler;
        private readonly ScoringRules _scoring;

        public Match3Engine(Board board, TileFactory factory, BoardShuffler shuffler, ScoringRules scoring)
        {
            Board = board ?? throw new ArgumentNullException(nameof(board));
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _shuffler = shuffler ?? throw new ArgumentNullException(nameof(shuffler));
            _scoring = scoring ?? throw new ArgumentNullException(nameof(scoring));
        }

        public Board Board { get; }

        public SwapResult TrySwap(GridPosition from, GridPosition to)
        {
            var move = new SwapMove(from, to);

            if (!Board.Contains(from) || !Board.Contains(to)) return SwapResult.Rejected(SwapOutcome.OutOfBounds, move);
            if (!from.IsAdjacentTo(to)) return SwapResult.Rejected(SwapOutcome.NotAdjacent, move);
            if (Board[from] == null || Board[to] == null) return SwapResult.Rejected(SwapOutcome.EmptyCell, move);
            if (!MoveFinder.IsMatchingSwap(Board, from, to)) return SwapResult.Rejected(SwapOutcome.NoMatch, move);

            Board.Swap(from, to);
            List<CascadeStep> cascades = ResolveCascades(out int totalScore);
            ShuffleResult shuffle = MoveFinder.HasValidMove(Board) ? null : _shuffler.Shuffle(Board);
            return SwapResult.Succeeded(move, cascades, shuffle, totalScore);
        }

        /// <summary>Reshuffles if the current board has no valid move; returns null when no shuffle was needed.</summary>
        public ShuffleResult EnsurePlayable()
        {
            return MoveFinder.HasValidMove(Board) ? null : _shuffler.Shuffle(Board);
        }

        private List<CascadeStep> ResolveCascades(out int totalScore)
        {
            var steps = new List<CascadeStep>();
            totalScore = 0;

            List<Match> matches = MatchFinder.FindAll(Board);
            while (matches.Count > 0)
            {
                if (steps.Count >= MaxCascadeSteps)
                {
                    throw new InvalidOperationException($"Cascade resolution exceeded {MaxCascadeSteps} steps.");
                }

                List<TilePlacement> cleared = ClearMatchedTiles(matches);
                GravityResult gravity = GravityResolver.Apply(Board, _factory);
                int stepScore = _scoring.ScoreFor(cleared.Count, steps.Count);
                totalScore += stepScore;
                steps.Add(new CascadeStep(steps.Count, matches, cleared, gravity, stepScore));

                matches = MatchFinder.FindAll(Board);
            }

            return steps;
        }

        /// <summary>Removes every matched tile once, even where runs overlap (L/T/+ shapes).</summary>
        private List<TilePlacement> ClearMatchedTiles(List<Match> matches)
        {
            var cleared = new List<TilePlacement>();
            foreach (Match match in matches)
            {
                foreach (GridPosition position in match.Positions)
                {
                    Tile tile = Board[position];
                    if (tile == null) continue; // already cleared by an overlapping run

                    cleared.Add(new TilePlacement(tile, position));
                    Board[position] = null;
                }
            }

            return cleared;
        }
    }
}
