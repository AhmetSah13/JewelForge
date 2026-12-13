using JewelForge.Core;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Visual for one domain <see cref="Tile"/>. Pooled and re-bound by <see cref="BoardView"/>.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class TileView : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private float _baseScale = 1f;

        public int TileId { get; private set; } = -1;
        public int TileType { get; private set; } = -1;
        public SpriteRenderer Renderer => _renderer;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
        }

        public void Bind(Tile tile, Sprite sprite, float baseScale)
        {
            TileId = tile.Id;
            TileType = tile.Type;
            _baseScale = baseScale;
            _renderer.sprite = sprite;
            _renderer.color = Color.white;
            transform.localScale = Vector3.one * baseScale;
#if UNITY_EDITOR
            name = $"Tile {tile.Id} (T{tile.Type})";
#endif
        }

        public void SetScaleFactor(float factor)
        {
            transform.localScale = Vector3.one * (_baseScale * factor);
        }

        public void SetAlpha(float alpha)
        {
            Color color = _renderer.color;
            color.a = alpha;
            _renderer.color = color;
        }
    }
}
