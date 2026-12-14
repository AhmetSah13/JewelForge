using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Scales a backdrop sprite (a child of the camera) so it always covers the whole view, cropping instead of stretching.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class BackgroundFitter : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [Tooltip("Extra scale so camera shake never reveals an edge.")]
        [SerializeField, Min(1f)] private float overscan = 1.06f;

        private SpriteRenderer _renderer;

        private void Awake() => _renderer = GetComponent<SpriteRenderer>();

        private void LateUpdate()
        {
            if (targetCamera == null || _renderer.sprite == null) return;

            Vector2 spriteSize = _renderer.sprite.bounds.size;
            if (spriteSize.x <= 0f || spriteSize.y <= 0f) return;

            float viewHeight = targetCamera.orthographicSize * 2f;
            float viewWidth = viewHeight * targetCamera.aspect;
            float scale = Mathf.Max(viewWidth / spriteSize.x, viewHeight / spriteSize.y) * overscan;
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
