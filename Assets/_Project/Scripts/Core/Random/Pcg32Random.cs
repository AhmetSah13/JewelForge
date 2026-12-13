using System;

namespace JewelForge.Core
{
    /// <summary>
    /// PCG32 (XSH-RR) pseudo random generator, see https://www.pcg-random.org.
    /// Implemented here instead of using System.Random because System.Random's sequence is an
    /// implementation detail of the .NET runtime; this one is identical on Mono, IL2CPP and
    /// every platform, which keeps seeded boards reproducible across builds.
    /// </summary>
    public sealed class Pcg32Random : IRandomSource
    {
        private const ulong Multiplier = 6364136223846793005UL;
        private const ulong DefaultStream = 1442695040888963407UL;

        private ulong _state;
        private readonly ulong _increment;

        public Pcg32Random(int seed) : this((ulong)(uint)seed, DefaultStream)
        {
        }

        public Pcg32Random(ulong seed, ulong stream)
        {
            _increment = (stream << 1) | 1UL;
            _state = 0UL;
            NextUInt();
            _state += seed;
            NextUInt();
        }

        public uint NextUInt()
        {
            ulong oldState = _state;
            _state = unchecked(oldState * Multiplier + _increment);
            uint xorShifted = (uint)(((oldState >> 18) ^ oldState) >> 27);
            int rotation = (int)(oldState >> 59);
            return (xorShifted >> rotation) | (xorShifted << ((-rotation) & 31));
        }

        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), maxExclusive, "Upper bound must be positive.");
            }

            // Rejection sampling removes modulo bias.
            uint bound = (uint)maxExclusive;
            uint threshold = (uint)(-(int)bound) % bound;
            while (true)
            {
                uint value = NextUInt();
                if (value >= threshold)
                {
                    return (int)(value % bound);
                }
            }
        }
    }
}
