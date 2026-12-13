using System.Collections.Generic;

namespace JewelForge.Core
{
    public enum MatchOrientation
    {
        Horizontal,
        Vertical
    }

    /// <summary>A straight run of three or more same-type tiles.</summary>
    public sealed class Match
    {
        private readonly GridPosition[] _positions;

        public Match(int type, MatchOrientation orientation, GridPosition start, int length)
        {
            Type = type;
            Orientation = orientation;
            Start = start;
            Length = length;

            GridPosition step = orientation == MatchOrientation.Horizontal ? GridPosition.Right : GridPosition.Up;
            _positions = new GridPosition[length];
            GridPosition current = start;
            for (int i = 0; i < length; i++)
            {
                _positions[i] = current;
                current += step;
            }
        }

        public int Type { get; }
        public MatchOrientation Orientation { get; }
        public GridPosition Start { get; }
        public int Length { get; }
        public IReadOnlyList<GridPosition> Positions => _positions;

        public override string ToString() => $"{Orientation} x{Length} T{Type} from {Start}";
    }
}
