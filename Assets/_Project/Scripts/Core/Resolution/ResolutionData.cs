using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>A tile that moved from one cell to another (gravity or shuffle).</summary>
    public readonly struct TileMove
    {
        public readonly Tile Tile;
        public readonly GridPosition From;
        public readonly GridPosition To;

        public TileMove(Tile tile, GridPosition from, GridPosition to)
        {
            Tile = tile;
            From = from;
            To = to;
        }
    }

    /// <summary>A tile created by refill. It enters from above the board, <see cref="DropDistance"/> rows higher.</summary>
    public readonly struct TileSpawn
    {
        public readonly Tile Tile;
        public readonly GridPosition Position;
        public readonly int DropDistance;

        public TileSpawn(Tile tile, GridPosition position, int dropDistance)
        {
            Tile = tile;
            Position = position;
            DropDistance = dropDistance;
        }
    }

    /// <summary>A tile and the cell it occupies.</summary>
    public readonly struct TilePlacement
    {
        public readonly Tile Tile;
        public readonly GridPosition Position;

        public TilePlacement(Tile tile, GridPosition position)
        {
            Tile = tile;
            Position = position;
        }
    }

    /// <summary>Result of applying gravity and refill to a board.</summary>
    public sealed class GravityResult
    {
        public GravityResult(IReadOnlyList<TileMove> falls, IReadOnlyList<TileSpawn> spawns)
        {
            Falls = falls;
            Spawns = spawns;
        }

        public IReadOnlyList<TileMove> Falls { get; }
        public IReadOnlyList<TileSpawn> Spawns { get; }
    }

    /// <summary>
    /// One clear-fall-refill pass. Index 0 is the player's own match; higher indices are cascades.
    /// </summary>
    public sealed class CascadeStep
    {
        public CascadeStep(int index, IReadOnlyList<Match> matches, IReadOnlyList<TilePlacement> cleared,
            GravityResult gravity, int score)
        {
            Index = index;
            Matches = matches;
            Cleared = cleared;
            Gravity = gravity;
            Score = score;
        }

        public int Index { get; }
        public IReadOnlyList<Match> Matches { get; }
        public IReadOnlyList<TilePlacement> Cleared { get; }
        public GravityResult Gravity { get; }
        public int Score { get; }
    }

    /// <summary>Final placement of every tile after a reshuffle.</summary>
    public sealed class ShuffleResult
    {
        public ShuffleResult(IReadOnlyList<TilePlacement> placements, bool regenerated)
        {
            Placements = placements;
            Regenerated = regenerated;
        }

        public IReadOnlyList<TilePlacement> Placements { get; }

        /// <summary>True when shuffling failed and the board was refilled with new tiles instead.</summary>
        public bool Regenerated { get; }
    }
}
