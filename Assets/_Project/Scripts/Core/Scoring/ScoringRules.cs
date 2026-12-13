using System;

namespace JewelForge.Core
{
    /// <summary>
    /// Points for one resolution step: (cleared tiles x points per tile + blocker layers broken x
    /// points per layer + specials created x points per special) x cascade multiplier, where the
    /// multiplier grows linearly with each cascade (1x, 2x, 3x, ...).
    /// </summary>
    public sealed class ScoringRules
    {
        public ScoringRules(int pointsPerTile, int pointsPerBlockerLayer = 0, int pointsPerSpecialCreated = 0)
        {
            if (pointsPerTile < 0) throw new ArgumentOutOfRangeException(nameof(pointsPerTile), pointsPerTile, "Points cannot be negative.");
            if (pointsPerBlockerLayer < 0) throw new ArgumentOutOfRangeException(nameof(pointsPerBlockerLayer), pointsPerBlockerLayer, "Points cannot be negative.");
            if (pointsPerSpecialCreated < 0) throw new ArgumentOutOfRangeException(nameof(pointsPerSpecialCreated), pointsPerSpecialCreated, "Points cannot be negative.");

            PointsPerTile = pointsPerTile;
            PointsPerBlockerLayer = pointsPerBlockerLayer;
            PointsPerSpecialCreated = pointsPerSpecialCreated;
        }

        public int PointsPerTile { get; }
        public int PointsPerBlockerLayer { get; }
        public int PointsPerSpecialCreated { get; }

        public int ScoreFor(int clearedTileCount, int cascadeIndex) => ScoreFor(clearedTileCount, 0, 0, cascadeIndex);

        public int ScoreFor(int clearedTileCount, int blockerLayersBroken, int specialsCreated, int cascadeIndex)
        {
            if (clearedTileCount < 0) throw new ArgumentOutOfRangeException(nameof(clearedTileCount));
            if (blockerLayersBroken < 0) throw new ArgumentOutOfRangeException(nameof(blockerLayersBroken));
            if (specialsCreated < 0) throw new ArgumentOutOfRangeException(nameof(specialsCreated));
            if (cascadeIndex < 0) throw new ArgumentOutOfRangeException(nameof(cascadeIndex));

            int basePoints = clearedTileCount * PointsPerTile
                             + blockerLayersBroken * PointsPerBlockerLayer
                             + specialsCreated * PointsPerSpecialCreated;
            return basePoints * (cascadeIndex + 1);
        }
    }
}
