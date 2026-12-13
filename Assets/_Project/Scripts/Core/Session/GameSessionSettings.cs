using System;

namespace JewelForge.Core
{
    /// <summary>Validated, engine-independent rules for one game. Built from ScriptableObject config at runtime.</summary>
    public sealed class GameSessionSettings
    {
        public const int MinBoardSize = 3;
        public const int MinTileTypes = 3;

        public GameSessionSettings(int width, int height, int tileTypeCount, int moveLimit, int targetScore, int pointsPerTile)
        {
            if (width < MinBoardSize) throw new ArgumentOutOfRangeException(nameof(width), width, $"Width must be at least {MinBoardSize}.");
            if (height < MinBoardSize) throw new ArgumentOutOfRangeException(nameof(height), height, $"Height must be at least {MinBoardSize}.");
            if (tileTypeCount < MinTileTypes) throw new ArgumentOutOfRangeException(nameof(tileTypeCount), tileTypeCount, $"At least {MinTileTypes} tile types are required.");
            if (moveLimit < 1) throw new ArgumentOutOfRangeException(nameof(moveLimit), moveLimit, "Move limit must be positive.");
            if (targetScore < 1) throw new ArgumentOutOfRangeException(nameof(targetScore), targetScore, "Target score must be positive.");

            Width = width;
            Height = height;
            TileTypeCount = tileTypeCount;
            MoveLimit = moveLimit;
            TargetScore = targetScore;
            Scoring = new ScoringRules(pointsPerTile);
        }

        public int Width { get; }
        public int Height { get; }
        public int TileTypeCount { get; }
        public int MoveLimit { get; }
        public int TargetScore { get; }
        public ScoringRules Scoring { get; }
    }
}
