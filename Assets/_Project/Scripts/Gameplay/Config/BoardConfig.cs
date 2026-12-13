using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Board dimensions, gem variety and seeding. Shared by every level that uses this layout.</summary>
    [CreateAssetMenu(menuName = "JewelForge/Board Config", fileName = "BoardConfig")]
    public sealed class BoardConfig : ScriptableObject
    {
        [SerializeField, Range(3, 12)] private int width = 8;
        [SerializeField, Range(3, 12)] private int height = 8;

        [Tooltip("Number of distinct gem types in play. Must not exceed the tile theme's entries.")]
        [SerializeField, Range(3, 6)] private int tileTypeCount = 6;

        [Tooltip("Use the fixed seed below for reproducible boards (debugging, demos). Otherwise a new seed is drawn per game.")]
        [SerializeField] private bool useFixedSeed;
        [SerializeField] private int fixedSeed = 12345;

        public int Width => width;
        public int Height => height;
        public int TileTypeCount => tileTypeCount;
        public bool UseFixedSeed => useFixedSeed;
        public int FixedSeed => fixedSeed;
    }
}
