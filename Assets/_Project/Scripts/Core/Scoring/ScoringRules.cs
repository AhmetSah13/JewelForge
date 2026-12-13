using System;

namespace JewelForge.Core
{
    /// <summary>
    /// Points for a cleared group: tiles x points per tile x cascade multiplier, where the
    /// multiplier grows linearly with each cascade (1x, 2x, 3x, ...).
    /// </summary>
    public sealed class ScoringRules
    {
        public ScoringRules(int pointsPerTile)
        {
            if (pointsPerTile < 0) throw new ArgumentOutOfRangeException(nameof(pointsPerTile), pointsPerTile, "Points cannot be negative.");
            PointsPerTile = pointsPerTile;
        }

        public int PointsPerTile { get; }

        public int ScoreFor(int clearedTileCount, int cascadeIndex)
        {
            if (clearedTileCount < 0) throw new ArgumentOutOfRangeException(nameof(clearedTileCount));
            if (cascadeIndex < 0) throw new ArgumentOutOfRangeException(nameof(cascadeIndex));
            return clearedTileCount * PointsPerTile * (cascadeIndex + 1);
        }
    }
}
