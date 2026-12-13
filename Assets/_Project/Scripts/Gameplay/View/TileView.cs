using JewelForge.Core;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Visual for one domain <see cref="Tile"/>. Pooled and re-bound by <see cref="BoardView"/>.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class TileView : MonoBehaviour
    {
        [Tooltip("Child renderer for the special gem marker (rocket stripes, bomb ring).")]
        [SerializeField] private SpriteRenderer overlay;

        private SpriteRenderer _renderer;
        private float _baseScale = 1f;

        public int TileId { get; private set; } = -1;
        public int TileType { get; private set; } = -1;
        public SpecialKind Special { get; private set; }
        public SpriteRenderer Renderer => _renderer;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
        }

        public void Bind(Tile tile, Sprite sprite, Sprite overlaySprite, float baseScale)
        {
            TileId = tile.Id;
            TileType = tile.Type;
            Special = tile.Special;
            _baseScale = baseScale;
            _renderer.sprite = sprite;
            _renderer.color = Color.white;
            if (overlay != null)
            {
                overlay.sprite = overlaySprite;
                overlay.enabled = overlaySprite != null;
                overlay.color = Color.white;
            }

            transform.localScale = Vector3.one * baseScale;
#if UNITY_EDITOR
            name = tile.IsSpecial ? $"Tile {tile.Id} (T{tile.Type} {tile.Special})" : $"Tile {tile.Id} (T{tile.Type})";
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
            if (overlay != null) overlay.color = new Color(1f, 1f, 1f, alpha);
        }
    }
}
