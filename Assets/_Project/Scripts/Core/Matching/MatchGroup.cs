using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>
    /// Connected same-type runs that clear together (a straight line, or an L/T/+ where a
    /// horizontal and a vertical run share a cell). The shape decides which special gem it creates.
    /// </summary>
    public sealed class MatchGroup
    {
        private readonly List<Match> _runs = new List<Match>();
        private readonly List<GridPosition> _positions = new List<GridPosition>();
        private readonly HashSet<GridPosition> _positionSet = new HashSet<GridPosition>();

        internal MatchGroup(int type)
        {
            Type = type;
        }

        public int Type { get; }
        public IReadOnlyList<Match> Runs => _runs;

        /// <summary>Distinct cells of the group, in the order the runs list them.</summary>
        public IReadOnlyList<GridPosition> Positions => _positions;

        /// <summary>Special gem created by this shape: 5 in a row beats a crossing shape, which beats 4 in a row.</summary>
        public SpecialKind ResultingSpecial
        {
            get
            {
                Match longest = LongestRun();
                if (longest.Length >= 5) return SpecialKind.ColorBomb;
                if (HasCrossing()) return SpecialKind.Bomb;
                if (longest.Length == 4)
                {
                    return longest.Orientation == MatchOrientation.Horizontal
                        ? SpecialKind.RocketHorizontal
                        : SpecialKind.RocketVertical;
                }

                return SpecialKind.None;
            }
        }

        public bool Contains(GridPosition position) => _positionSet.Contains(position);

        /// <summary>
        /// Cell that receives the created special: the first preferred cell inside the group (the
        /// player's swapped cells), otherwise the crossing cell of an L/T, otherwise the middle of the longest run.
        /// </summary>
        public GridPosition ChooseSpecialCell(IReadOnlyList<GridPosition> preferredCells)
        {
            if (preferredCells != null)
            {
                foreach (GridPosition preferred in preferredCells)
                {
                    if (Contains(preferred)) return preferred;
                }
            }

            if (TryFindCrossing(out GridPosition crossing)) return crossing;

            Match longest = LongestRun();
            return longest.Positions[(longest.Length - 1) / 2];
        }

        internal void Add(Match run)
        {
            _runs.Add(run);
            foreach (GridPosition position in run.Positions)
            {
                if (_positionSet.Add(position)) _positions.Add(position);
            }
        }

        internal bool Overlaps(Match run)
        {
            if (run.Type != Type) return false;
            foreach (GridPosition position in run.Positions)
            {
                if (_positionSet.Contains(position)) return true;
            }

            return false;
        }

        internal void Absorb(MatchGroup other)
        {
            foreach (Match run in other._runs) Add(run);
        }

        private Match LongestRun()
        {
            Match longest = _runs[0];
            foreach (Match run in _runs)
            {
                if (run.Length > longest.Length) longest = run;
            }

            return longest;
        }

        private bool HasCrossing() => TryFindCrossing(out _);

        private bool TryFindCrossing(out GridPosition crossing)
        {
            foreach (Match horizontal in _runs)
            {
                if (horizontal.Orientation != MatchOrientation.Horizontal) continue;
                foreach (Match vertical in _runs)
                {
                    if (vertical.Orientation != MatchOrientation.Vertical) continue;
                    foreach (GridPosition position in horizontal.Positions)
                    {
                        if (position.X == vertical.Start.X && position.Y >= vertical.Start.Y
                                                           && position.Y < vertical.Start.Y + vertical.Length)
                        {
                            crossing = position;
                            return true;
                        }
                    }
                }
            }

            crossing = default;
            return false;
        }

        /// <summary>Merges runs of the same type that share at least one cell into groups.</summary>
        public static List<MatchGroup> FromMatches(IReadOnlyList<Match> matches)
        {
            var groups = new List<MatchGroup>();
            foreach (Match run in matches)
            {
                MatchGroup target = null;
                for (int i = groups.Count - 1; i >= 0; i--)
                {
                    if (!groups[i].Overlaps(run)) continue;

                    if (target == null)
                    {
                        target = groups[i];
                        target.Add(run);
                    }
                    else
                    {
                        // The run bridges two groups (e.g. a vertical run joining two horizontal ones).
                        target.Absorb(groups[i]);
                        groups.RemoveAt(i);
                    }
                }

                if (target == null)
                {
                    var group = new MatchGroup(run.Type);
                    group.Add(run);
                    groups.Add(group);
                }
            }

            return groups;
        }
    }
}
