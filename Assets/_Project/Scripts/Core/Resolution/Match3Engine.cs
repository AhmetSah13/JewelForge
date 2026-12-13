using System;
using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>
    /// Match-3 rules: validates a swap, then clears matches (setting off special gems and creating
    /// new ones from match shapes), applies gravity and refill, and repeats for cascades until the
    /// board is stable. A deadlocked result is reshuffled.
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

            bool activatingSwap = SpecialEffects.IsActivatingSwap(Board[from], Board[to]);
            if (!activatingSwap && !MoveFinder.IsMatchingSwap(Board, from, to)) return SwapResult.Rejected(SwapOutcome.NoMatch, move);

            Board.Swap(from, to);

            var steps = new List<CascadeStep>();
            int totalScore = 0;
            if (activatingSwap)
            {
                ClearPlan plan = PlanActivatingSwap(from, to);
                totalScore += CompleteStep(steps, Array.Empty<Match>(), plan, null);
            }

            // The moved gem's cells are preferred spots for a special created by the player's own match.
            totalScore += ResolveCascades(steps, activatingSwap ? null : new[] { to, from });

            ShuffleResult shuffle = MoveFinder.HasValidMove(Board) ? null : _shuffler.Shuffle(Board);
            return SwapResult.Succeeded(move, steps, shuffle, totalScore);
        }

        /// <summary>Reshuffles if the current board has no valid move; returns null when no shuffle was needed.</summary>
        public ShuffleResult EnsurePlayable()
        {
            return MoveFinder.HasValidMove(Board) ? null : _shuffler.Shuffle(Board);
        }

        /// <summary>
        /// Effect of swapping a colour bomb with anything, or two rockets/bombs together. The swap
        /// has already been applied: the gem that moved from <paramref name="from"/> is now at <paramref name="to"/>.
        /// </summary>
        private ClearPlan PlanActivatingSwap(GridPosition from, GridPosition to)
        {
            var plan = new ClearPlan(Board);
            Tile moved = Board[to];
            Tile other = Board[from];
            plan.Add(from);
            plan.Add(to);

            if (moved.Special == SpecialKind.ColorBomb && other.Special == SpecialKind.ColorBomb)
            {
                plan.AddActivation(moved, other, to, SpecialEffects.AllCells(Board));
            }
            else if (moved.Special == SpecialKind.ColorBomb || other.Special == SpecialKind.ColorBomb)
            {
                bool movedIsBomb = moved.Special == SpecialKind.ColorBomb;
                Tile colorBomb = movedIsBomb ? moved : other;
                Tile partner = movedIsBomb ? other : moved;
                GridPosition origin = movedIsBomb ? to : from;
                PlanColorBombSwap(plan, colorBomb, partner, origin);
            }
            else
            {
                plan.AddActivation(moved, other, to, SpecialEffects.ComboArea(Board, moved.Special, other.Special, to));
            }

            plan.TriggerChain();
            return plan;
        }

        /// <summary>
        /// Colour bomb + plain gem clears that colour. Colour bomb + rocket/bomb turns every gem of
        /// the partner's colour into that special and sets them all off (rockets alternate direction).
        /// </summary>
        private void PlanColorBombSwap(ClearPlan plan, Tile colorBomb, Tile partner, GridPosition origin)
        {
            List<GridPosition> colorCells = SpecialEffects.CellsOfType(Board, partner.Type);
            plan.AddActivation(colorBomb, partner, origin, colorCells);
            if (!partner.IsSpecial) return;

            for (int i = 0; i < colorCells.Count; i++)
            {
                GridPosition cell = colorCells[i];
                SpecialKind effect = partner.Special;
                if (effect == SpecialKind.RocketHorizontal || effect == SpecialKind.RocketVertical)
                {
                    effect = i % 2 == 0 ? SpecialKind.RocketHorizontal : SpecialKind.RocketVertical;
                }

                // The gem's own power (if any) is replaced by the converted effect.
                Tile tile = Board[cell];
                plan.AddActivation(tile, null, cell, SpecialEffects.AreaOf(Board, effect, cell));
            }
        }

        private int ResolveCascades(List<CascadeStep> steps, IReadOnlyList<GridPosition> preferredCells)
        {
            int totalScore = 0;
            List<Match> matches = MatchFinder.FindAll(Board);
            while (matches.Count > 0)
            {
                if (steps.Count >= MaxCascadeSteps)
                {
                    throw new InvalidOperationException($"Cascade resolution exceeded {MaxCascadeSteps} steps.");
                }

                List<MatchGroup> groups = MatchGroup.FromMatches(matches);
                var plan = new ClearPlan(Board);
                foreach (MatchGroup group in groups) plan.AddRange(group.Positions);
                plan.TriggerChain();

                totalScore += CompleteStep(steps, matches, plan, PlanCreations(groups, preferredCells));
                preferredCells = null; // only the player's own match uses the swapped cells

                matches = MatchFinder.FindAll(Board);
            }

            return totalScore;
        }

        private static List<(GridPosition cell, int type, SpecialKind special)> PlanCreations(
            List<MatchGroup> groups, IReadOnlyList<GridPosition> preferredCells)
        {
            var creations = new List<(GridPosition, int, SpecialKind)>();
            foreach (MatchGroup group in groups)
            {
                SpecialKind special = group.ResultingSpecial;
                if (special != SpecialKind.None)
                {
                    creations.Add((group.ChooseSpecialCell(preferredCells), group.Type, special));
                }
            }

            return creations;
        }

        /// <summary>Clears the plan, places created specials, applies gravity and records the step. Returns its score.</summary>
        private int CompleteStep(List<CascadeStep> steps, IReadOnlyList<Match> matches, ClearPlan plan,
            List<(GridPosition cell, int type, SpecialKind special)> creations)
        {
            var cleared = new List<TilePlacement>();
            var blockerHits = new List<BlockerHit>();
            plan.Apply(cleared, blockerHits);

            var created = new List<TilePlacement>();
            if (creations != null)
            {
                foreach ((GridPosition cell, int type, SpecialKind special) in creations)
                {
                    Tile tile = _factory.CreateSpecial(type, special);
                    Board[cell] = tile;
                    created.Add(new TilePlacement(tile, cell));
                }
            }

            GravityResult gravity = GravityResolver.Apply(Board, _factory);
            int score = _scoring.ScoreFor(cleared.Count, blockerHits.Count, created.Count, steps.Count);
            steps.Add(new CascadeStep(steps.Count, matches, plan.Activations, cleared, blockerHits, created, gravity, score));
            return score;
        }
    }
}
