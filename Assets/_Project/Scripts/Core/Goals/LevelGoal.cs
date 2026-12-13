using System;

namespace JewelForge.Core
{
    public enum GoalKind
    {
        /// <summary>Reach a total score.</summary>
        Score,
        /// <summary>Clear a number of gems of one colour (specials of that colour count too).</summary>
        CollectTiles,
        /// <summary>Destroy every blocker placed on the board.</summary>
        ClearBlockers
    }

    /// <summary>One objective of a level. A level is won when all of its goals are complete.</summary>
    public sealed class LevelGoal
    {
        private LevelGoal(GoalKind kind, int tileType, int amount)
        {
            Kind = kind;
            TileType = tileType;
            Amount = amount;
        }

        public GoalKind Kind { get; }

        /// <summary>Gem type to collect; <see cref="Tile.NoType"/> for other goal kinds.</summary>
        public int TileType { get; }

        /// <summary>Target score or number of gems. For <see cref="GoalKind.ClearBlockers"/> it is 0: the target is every blocker on the board.</summary>
        public int Amount { get; }

        public static LevelGoal Score(int targetScore)
        {
            if (targetScore < 1) throw new ArgumentOutOfRangeException(nameof(targetScore), targetScore, "Target score must be positive.");
            return new LevelGoal(GoalKind.Score, Tile.NoType, targetScore);
        }

        public static LevelGoal CollectTiles(int tileType, int count)
        {
            if (tileType < 0) throw new ArgumentOutOfRangeException(nameof(tileType), tileType, "Tile type cannot be negative.");
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), count, "Collect count must be positive.");
            return new LevelGoal(GoalKind.CollectTiles, tileType, count);
        }

        public static LevelGoal ClearBlockers() => new LevelGoal(GoalKind.ClearBlockers, Tile.NoType, 0);

        public override string ToString() => Kind == GoalKind.CollectTiles ? $"Collect {Amount} x T{TileType}" : $"{Kind} {Amount}";
    }
}
