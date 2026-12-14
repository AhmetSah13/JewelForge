namespace JewelForge.Gameplay
{
    /// <summary>Easing curves over t in [0, 1]. Kept dependency-free instead of pulling in a tween library.</summary>
    public static class Easing
    {
        public static float Linear(float t) => t;

        public static float InQuad(float t) => t * t;

        public static float OutQuad(float t) => 1f - (1f - t) * (1f - t);

        public static float OutCubic(float t) => 1f - Pow3(1f - t);

        public static float InOutCubic(float t)
        {
            return t < 0.5f ? 4f * t * t * t : 1f - Pow3(-2f * t + 2f) * 0.5f;
        }

        /// <summary>Overshoots slightly before settling; gives landing gems a little weight.</summary>
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private static float Pow3(float x) => x * x * x;
    }
}
