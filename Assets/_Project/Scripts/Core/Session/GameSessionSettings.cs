using System;
using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>A blocker placed on the level layout, with its number of layers (hits to destroy).</summary>
    public readonly struct BlockerPlacement
    {
        public readonly GridPosition Position;
        public readonly int Layers;

        public BlockerPlacement(GridPosition position, int layers)
        {
            Position = position;
            Layers = layers;
        }
    }

    /// <summary>Validated, engine-independent rules for one level. Built from ScriptableObject config at runtime.</summary>
    public sealed class GameSessionSettings
    {
        public const int MinBoardSize = 3;
        public const int MinTileTypes = 3;
        public const int MaxBlockerLayers = 3;

        /// <summary>Single score goal and no blockers: the Phase 1 rule set.</summary>
        public GameSessionSettings(int width, int height, int tileTypeCount, int moveLimit, int targetScore, int pointsPerTile)
            : this(width, height, tileTypeCount, moveLimit, new[] { LevelGoal.Score(targetScore) }, new ScoringRules(pointsPerTile))
        {
        }

        public GameSessionSettings(int width, int height, int tileTypeCount, int moveLimit, IReadOnlyList<LevelGoal> goals,
            ScoringRules scoring, IReadOnlyList<BlockerPlacement> blockers = null)
        {
            if (width < MinBoardSize) throw new ArgumentOutOfRangeException(nameof(width), width, $"Width must be at least {MinBoardSize}.");
            if (height < MinBoardSize) throw new ArgumentOutOfRangeException(nameof(height), height, $"Height must be at least {MinBoardSize}.");
            if (tileTypeCount < MinTileTypes) throw new ArgumentOutOfRangeException(nameof(tileTypeCount), tileTypeCount, $"At least {MinTileTypes} tile types are required.");
            if (moveLimit < 1) throw new ArgumentOutOfRangeException(nameof(moveLimit), moveLimit, "Move limit must be positive.");
            if (goals == null || goals.Count == 0) throw new ArgumentException("At least one goal is required.", nameof(goals));

            blockers ??= Array.Empty<BlockerPlacement>();
            var occupied = new HashSet<GridPosition>();
            foreach (BlockerPlacement blocker in blockers)
            {
                GridPosition p = blocker.Position;
                if (p.X < 0 || p.X >= width || p.Y < 0 || p.Y >= height)
                {
                    throw new ArgumentOutOfRangeException(nameof(blockers), $"Blocker at {p} is outside the {width}x{height} board.");
                }

                if (blocker.Layers < 1 || blocker.Layers > MaxBlockerLayers)
                {
                    throw new ArgumentOutOfRangeException(nameof(blockers), $"Blocker at {p} must have 1 to {MaxBlockerLayers} layers.");
                }

                if (!occupied.Add(p)) throw new ArgumentException($"Two blockers are placed at {p}.", nameof(blockers));
            }

            foreach (LevelGoal goal in goals)
            {
                if (goal == null) throw new ArgumentException("Goals cannot contain null.", nameof(goals));
                if (goal.Kind == GoalKind.CollectTiles && goal.TileType >= tileTypeCount)
                {
                    throw new ArgumentOutOfRangeException(nameof(goals), $"Collect goal uses type {goal.TileType}, but only {tileTypeCount} types are in play.");
                }

                if (goal.Kind == GoalKind.ClearBlockers && blockers.Count == 0)
                {
                    throw new ArgumentException("A clear-blockers goal needs at least one blocker.", nameof(goals));
                }
            }

            Width = width;
            Height = height;
            TileTypeCount = tileTypeCount;
            MoveLimit = moveLimit;
            Goals = goals;
            Scoring = scoring ?? throw new ArgumentNullException(nameof(scoring));
            Blockers = blockers;
        }

        public int Width { get; }
        public int Height { get; }
        public int TileTypeCount { get; }
        public int MoveLimit { get; }
        public IReadOnlyList<LevelGoal> Goals { get; }
        public ScoringRules Scoring { get; }
        public IReadOnlyList<BlockerPlacement> Blockers { get; }
    }
}
