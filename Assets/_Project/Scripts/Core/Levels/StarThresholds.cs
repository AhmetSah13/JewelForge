using System;

namespace JewelForge.Core
{
    /// <summary>
    /// Score thresholds for a level's star rating. A win always earns one star; reaching
    /// <see cref="TwoStars"/> and <see cref="ThreeStars"/> earns the second and third.
    /// </summary>
    public readonly struct StarThresholds : IEquatable<StarThresholds>
    {
        public const int MaxStars = 3;

        /// <summary>No thresholds configured: a win earns a single star.</summary>
        public static readonly StarThresholds None = default;

        public StarThresholds(int twoStars, int threeStars)
        {
            if (twoStars < 1) throw new ArgumentOutOfRangeException(nameof(twoStars), twoStars, "The two-star score must be positive.");
            if (threeStars < twoStars)
            {
                throw new ArgumentOutOfRangeException(nameof(threeStars), threeStars, $"The three-star score must be at least the two-star score ({twoStars}).");
            }

            TwoStars = twoStars;
            ThreeStars = threeStars;
        }

        public int TwoStars { get; }
        public int ThreeStars { get; }
        public bool IsConfigured => TwoStars > 0;

        /// <summary>
        /// Builds thresholds from level data, where 0 for both means "not configured".
        /// Throws <see cref="ArgumentOutOfRangeException"/> for inconsistent values.
        /// </summary>
        public static StarThresholds FromLevelData(int twoStars, int threeStars)
        {
            return twoStars == 0 && threeStars == 0 ? None : new StarThresholds(twoStars, threeStars);
        }

        /// <summary>Stars earned by a finished game: 0 for a loss, 1-3 for a win.</summary>
        public int Rate(bool won, int score)
        {
            if (!won) return 0;
            if (!IsConfigured) return 1;
            return score >= ThreeStars ? 3 : score >= TwoStars ? 2 : 1;
        }

        public bool Equals(StarThresholds other) => TwoStars == other.TwoStars && ThreeStars == other.ThreeStars;
        public override bool Equals(object obj) => obj is StarThresholds other && Equals(other);
        public override int GetHashCode() => (TwoStars * 397) ^ ThreeStars;
        public override string ToString() => IsConfigured ? $"2 stars at {TwoStars}, 3 stars at {ThreeStars}" : "not configured";
    }
}
