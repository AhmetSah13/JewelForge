using System;

namespace JewelForge.Core
{
    /// <summary>A swap between two adjacent cells.</summary>
    public readonly struct SwapMove : IEquatable<SwapMove>
    {
        public readonly GridPosition From;
        public readonly GridPosition To;

        public SwapMove(GridPosition from, GridPosition to)
        {
            From = from;
            To = to;
        }

        public bool Equals(SwapMove other) => From == other.From && To == other.To;
        public override bool Equals(object obj) => obj is SwapMove other && Equals(other);
        public override int GetHashCode() => unchecked((From.GetHashCode() * 397) ^ To.GetHashCode());
        public override string ToString() => $"{From} <-> {To}";
    }
}
