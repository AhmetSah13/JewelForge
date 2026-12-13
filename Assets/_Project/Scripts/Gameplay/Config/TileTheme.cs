using System;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Visuals per gem type. Index i is used for domain tile type i.</summary>
    [CreateAssetMenu(menuName = "JewelForge/Tile Theme", fileName = "TileTheme")]
    public sealed class TileTheme : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string displayName;
            public Sprite sprite;
            [Tooltip("Accent colour for effects tied to this gem.")]
            public Color accent;
        }

        [SerializeField] private Entry[] entries = Array.Empty<Entry>();

        public int Count => entries.Length;

        public Sprite GetSprite(int type) => GetEntry(type).sprite;

        public Color GetAccent(int type) => GetEntry(type).accent;

        private Entry GetEntry(int type)
        {
            if (type < 0 || type >= entries.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(type), type, $"Theme '{name}' defines {entries.Length} tile types.");
            }

            return entries[type];
        }
    }
}
