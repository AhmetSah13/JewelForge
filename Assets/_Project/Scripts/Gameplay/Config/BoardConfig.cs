using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>
    /// Default board size and gem variety for newly created levels (each level stores its own),
    /// plus a debug seed that, when enabled, overrides every level's seed.
    /// </summary>
    [CreateAssetMenu(menuName = "JewelForge/Board Config", fileName = "BoardConfig")]
    public sealed class BoardConfig : ScriptableObject
    {
        [SerializeField, Range(3, 12)] private int width = 8;
        [SerializeField, Range(3, 12)] private int height = 8;

        [Tooltip("Number of distinct gem types in play. Must not exceed the tile theme's entries.")]
        [SerializeField, Range(3, 6)] private int tileTypeCount = 6;

        [Tooltip("Debug: use the fixed seed below for every level (reproducible boards for demos). Otherwise each level's own seed setting applies.")]
        [SerializeField] private bool useFixedSeed;
        [SerializeField] private int fixedSeed = 12345;

        public int Width => width;
        public int Height => height;
        public int TileTypeCount => tileTypeCount;
        public bool UseFixedSeed => useFixedSeed;
        public int FixedSeed => fixedSeed;
    }
}
