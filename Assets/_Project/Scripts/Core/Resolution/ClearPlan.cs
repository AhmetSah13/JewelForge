using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>
    /// Collects the cells one resolution step clears, sets off every special gem caught in them
    /// (chain reactions within the step), then removes the tiles and hits the blockers beneath.
    /// </summary>
    internal sealed class ClearPlan
    {
        private readonly Board _board;
        private readonly List<GridPosition> _cells = new List<GridPosition>();
        private readonly HashSet<GridPosition> _cellSet = new HashSet<GridPosition>();
        private readonly HashSet<int> _handledSpecials = new HashSet<int>();
        private readonly List<SpecialActivation> _activations = new List<SpecialActivation>();

        public ClearPlan(Board board)
        {
            _board = board;
        }

        public IReadOnlyList<SpecialActivation> Activations => _activations;

        public void Add(GridPosition position)
        {
            if (_board.Contains(position) && _cellSet.Add(position)) _cells.Add(position);
        }

        public void AddRange(IEnumerable<GridPosition> positions)
        {
            foreach (GridPosition position in positions) Add(position);
        }

        /// <summary>Records an activation whose effect is already decided (a swapped combination).</summary>
        public void AddActivation(Tile source, Tile partner, GridPosition origin, IReadOnlyList<GridPosition> area)
        {
            MarkHandled(source);
            if (partner != null) MarkHandled(partner);
            _activations.Add(new SpecialActivation(source, partner, origin, area));
            Add(origin);
            AddRange(area);
        }

        /// <summary>Consumes a special without its own effect (its effect was replaced by a combination).</summary>
        public void MarkHandled(Tile tile)
        {
            if (tile != null && tile.IsSpecial) _handledSpecials.Add(tile.Id);
        }

        /// <summary>
        /// Sets off every unhandled special inside the plan. Newly added cells are visited too, so a
        /// rocket that hits a bomb triggers the bomb, which may trigger another special, and so on.
        /// </summary>
        public void TriggerChain()
        {
            for (int i = 0; i < _cells.Count; i++)
            {
                GridPosition position = _cells[i];
                Tile tile = _board[position];
                if (tile == null || !tile.IsSpecial || !_handledSpecials.Add(tile.Id)) continue;

                List<GridPosition> area = SpecialEffects.AreaOf(_board, tile.Special, position);
                _activations.Add(new SpecialActivation(tile, null, position, area));
                AddRange(area);
            }
        }

        /// <summary>Removes the planned tiles and removes one blocker layer under each cleared cell.</summary>
        public void Apply(List<TilePlacement> cleared, List<BlockerHit> blockerHits)
        {
            foreach (GridPosition position in _cells)
            {
                Tile tile = _board[position];
                if (tile == null) continue;

                cleared.Add(new TilePlacement(tile, position));
                _board[position] = null;

                int layers = _board.GetBlockerLayers(position);
                if (layers > 0)
                {
                    _board.SetBlockerLayers(position, layers - 1);
                    blockerHits.Add(new BlockerHit(position, layers - 1));
                }
            }
        }
    }
}
