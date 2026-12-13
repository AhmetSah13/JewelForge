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
    /// A special gem going off. <see cref="Partner"/> is the other special of a swapped combination
    /// (or the gem swapped with a colour bomb); it is null for a single activation.
    /// </summary>
    public sealed class SpecialActivation
    {
        public SpecialActivation(Tile source, Tile partner, GridPosition origin, IReadOnlyList<GridPosition> area)
        {
            Source = source;
            Partner = partner;
            Origin = origin;
            Area = area;
        }

        public Tile Source { get; }
        public Tile Partner { get; }
        public GridPosition Origin { get; }

        /// <summary>Cells the activation clears, before de-duplication with other clears in the same step.</summary>
        public IReadOnlyList<GridPosition> Area { get; }

        public bool IsCombo => Partner != null;
    }

    /// <summary>A blocker that lost one layer; <see cref="RemainingLayers"/> 0 means it is gone.</summary>
    public readonly struct BlockerHit
    {
        public readonly GridPosition Position;
        public readonly int RemainingLayers;

        public BlockerHit(GridPosition position, int remainingLayers)
        {
            Position = position;
            RemainingLayers = remainingLayers;
        }

        public bool IsDestroyed => RemainingLayers == 0;
    }

    /// <summary>
    /// One clear-fall-refill pass. Index 0 is the player's own move; higher indices are cascades.
    /// Order of events: activations and <see cref="Cleared"/> tiles leave the board, blockers under
    /// cleared cells are hit, <see cref="Created"/> specials appear, then <see cref="Gravity"/> runs.
    /// </summary>
    public sealed class CascadeStep
    {
        public CascadeStep(int index, IReadOnlyList<Match> matches, IReadOnlyList<SpecialActivation> activations,
            IReadOnlyList<TilePlacement> cleared, IReadOnlyList<BlockerHit> blockerHits, IReadOnlyList<TilePlacement> created,
            GravityResult gravity, int score)
        {
            Index = index;
            Matches = matches;
            Activations = activations;
            Cleared = cleared;
            BlockerHits = blockerHits;
            Created = created;
            Gravity = gravity;
            Score = score;
        }

        public int Index { get; }

        /// <summary>Runs found on the board; empty for a step started by swapping specials together.</summary>
        public IReadOnlyList<Match> Matches { get; }

        public IReadOnlyList<SpecialActivation> Activations { get; }
        public IReadOnlyList<TilePlacement> Cleared { get; }
        public IReadOnlyList<BlockerHit> BlockerHits { get; }

        /// <summary>Special gems created from match shapes, placed in cells this step cleared.</summary>
        public IReadOnlyList<TilePlacement> Created { get; }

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
