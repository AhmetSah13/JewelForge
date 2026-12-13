using System;
using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>Live progress of one <see cref="LevelGoal"/>.</summary>
    public sealed class GoalProgress
    {
        internal GoalProgress(LevelGoal goal, int target)
        {
            Goal = goal;
            Target = target;
        }

        public LevelGoal Goal { get; }
        public int Target { get; }
        public int Current { get; internal set; }
        public int Remaining => Math.Max(0, Target - Current);
        public bool IsComplete => Current >= Target;
    }

    /// <summary>
    /// Updates goal progress from resolved swaps. It reads only the <see cref="SwapResult"/> log,
    /// so goals stay independent of how the engine resolves a move.
    /// </summary>
    public sealed class GoalTracker
    {
        private readonly List<GoalProgress> _progress = new List<GoalProgress>();

        /// <param name="goals">At least one goal.</param>
        /// <param name="blockerCount">Blocker cells on the board at the start; the target of a clear-blockers goal.</param>
        public GoalTracker(IReadOnlyList<LevelGoal> goals, int blockerCount)
        {
            if (goals == null || goals.Count == 0) throw new ArgumentException("A level needs at least one goal.", nameof(goals));

            foreach (LevelGoal goal in goals)
            {
                int target = goal.Kind == GoalKind.ClearBlockers ? blockerCount : goal.Amount;
                _progress.Add(new GoalProgress(goal, target));
            }
        }

        public IReadOnlyList<GoalProgress> Progress => _progress;

        public bool AllComplete
        {
            get
            {
                foreach (GoalProgress progress in _progress)
                {
                    if (!progress.IsComplete) return false;
                }

                return true;
            }
        }

        /// <summary>Adds the effects of a resolved swap. <paramref name="totalScore"/> is the session score after it.</summary>
        public void Apply(SwapResult result, int totalScore)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));

            foreach (GoalProgress progress in _progress)
            {
                switch (progress.Goal.Kind)
                {
                    case GoalKind.Score:
                        progress.Current = totalScore;
                        break;
                    case GoalKind.CollectTiles:
                        progress.Current += CountCleared(result, progress.Goal.TileType);
                        break;
                    case GoalKind.ClearBlockers:
                        progress.Current += CountDestroyedBlockers(result);
                        break;
                }
            }
        }

        private static int CountCleared(SwapResult result, int tileType)
        {
            int count = 0;
            foreach (CascadeStep step in result.Cascades)
            {
                foreach (TilePlacement cleared in step.Cleared)
                {
                    if (cleared.Tile.Type == tileType) count++;
                }
            }

            return count;
        }

        private static int CountDestroyedBlockers(SwapResult result)
        {
            int count = 0;
            foreach (CascadeStep step in result.Cascades)
            {
                foreach (BlockerHit hit in step.BlockerHits)
                {
                    if (hit.IsDestroyed) count++;
                }
            }

            return count;
        }
    }
}
