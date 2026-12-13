using System;
using JewelForge.Core;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Visuals per gem type (index i is domain tile type i) and for special gems.</summary>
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

        [Header("Special gems")]
        [Tooltip("Drawn over the gem's own sprite.")]
        [SerializeField] private Sprite rocketHorizontalOverlay;
        [SerializeField] private Sprite rocketVerticalOverlay;
        [SerializeField] private Sprite bombOverlay;
        [Tooltip("Replaces the gem sprite: the colour bomb has no colour of its own.")]
        [SerializeField] private Sprite colorBomb;
        [SerializeField] private Color colorBombAccent = Color.white;

        public int Count => entries.Length;

        public Sprite GetSprite(int type) => GetEntry(type).sprite;

        public Color GetAccent(int type) => GetEntry(type).accent;

        /// <summary>Base sprite for a tile: its gem, or the colour bomb.</summary>
        public Sprite GetSprite(Tile tile) => tile.Special == SpecialKind.ColorBomb ? colorBomb : GetSprite(tile.Type);

        /// <summary>Accent colour for effects of a tile (the colour bomb has its own).</summary>
        public Color GetAccent(Tile tile) => tile.IsMatchable ? GetAccent(tile.Type) : colorBombAccent;

        /// <summary>Overlay drawn on top of a special gem; null for plain gems and the colour bomb.</summary>
        public Sprite GetOverlay(SpecialKind special)
        {
            switch (special)
            {
                case SpecialKind.RocketHorizontal: return rocketHorizontalOverlay;
                case SpecialKind.RocketVertical: return rocketVerticalOverlay;
                case SpecialKind.Bomb: return bombOverlay;
                default: return null;
            }
        }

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
