using System;

namespace JewelForge.Core
{
    /// <summary>
    /// Creates tiles with session-unique ids and random types drawn from a seeded source,
    /// so a given seed always produces the same sequence of tiles.
    /// </summary>
    public sealed class TileFactory
    {
        private readonly IRandomSource _random;
        private readonly int[] _candidateBuffer;
        private int _nextId;

        public TileFactory(int tileTypeCount, IRandomSource random)
        {
            if (tileTypeCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(tileTypeCount), tileTypeCount, "At least one tile type is required.");
            }

            TileTypeCount = tileTypeCount;
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _candidateBuffer = new int[tileTypeCount];
        }

        public int TileTypeCount { get; }

        public Tile Create(int type)
        {
            if (type < 0 || type >= TileTypeCount)
            {
                throw new ArgumentOutOfRangeException(nameof(type), type, $"Type must be in [0, {TileTypeCount}).");
            }

            return new Tile(_nextId++, type);
        }

        /// <summary>Creates a special tile. The type is ignored for the colourless <see cref="SpecialKind.ColorBomb"/>.</summary>
        public Tile CreateSpecial(int type, SpecialKind special)
        {
            if (special == SpecialKind.ColorBomb) return new Tile(_nextId++, Tile.NoType, special);
            if (type < 0 || type >= TileTypeCount)
            {
                throw new ArgumentOutOfRangeException(nameof(type), type, $"Type must be in [0, {TileTypeCount}).");
            }

            return new Tile(_nextId++, type, special);
        }

        public Tile CreateRandom()
        {
            return Create(_random.NextInt(TileTypeCount));
        }

        /// <summary>
        /// Creates a random tile whose type differs from both excluded types (pass -1 for "none").
        /// Used by board generation to avoid placing ready-made matches.
        /// </summary>
        public Tile CreateRandomExcluding(int excludedA, int excludedB)
        {
            return CreateRandomExcludingMask(TypeBit(excludedA) | TypeBit(excludedB));
        }

        /// <summary>
        /// Creates a random tile whose type is not set in <paramref name="excludedTypes"/> (bit n = type n).
        /// Candidates are taken in ascending type order, so for the same exclusions it draws exactly
        /// like <see cref="CreateRandomExcluding(int, int)"/>.
        /// </summary>
        public Tile CreateRandomExcludingMask(long excludedTypes)
        {
            int count = 0;
            for (int type = 0; type < TileTypeCount; type++)
            {
                if ((excludedTypes & TypeBit(type)) == 0)
                {
                    _candidateBuffer[count++] = type;
                }
            }

            if (count == 0)
            {
                throw new InvalidOperationException("No tile type is left after exclusions; use at least three tile types.");
            }

            return Create(_candidateBuffer[_random.NextInt(count)]);
        }

        /// <summary>Bit of a type in an exclusion mask; 0 for "none" (negative) or out-of-range types.</summary>
        public static long TypeBit(int type) => type >= 0 && type < 64 ? 1L << type : 0L;
    }
}
