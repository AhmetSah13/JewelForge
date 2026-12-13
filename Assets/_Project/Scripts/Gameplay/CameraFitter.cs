using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>
    /// Sizes and positions an orthographic camera so the board fits the screen area left free by
    /// the HUD bars, for any aspect ratio (portrait phones, landscape desktops, browser windows).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraFitter : MonoBehaviour
    {
        private const float MinFreeScreenFraction = 0.3f;

        [Tooltip("HUD area at the top of the screen that the board must not overlap.")]
        [SerializeField] private RectTransform topReservedArea;
        [Tooltip("HUD area at the bottom of the screen that the board must not overlap.")]
        [SerializeField] private RectTransform bottomReservedArea;
        [Tooltip("Empty space around the board, in world units.")]
        [SerializeField, Min(0f)] private float padding = 0.35f;

        private readonly Vector3[] _corners = new Vector3[4];
        private Camera _camera;
        private Bounds _target;
        private bool _hasTarget;
        private Vector2Int _lastScreenSize;
        private float _lastTopFraction = -1f;
        private float _lastBottomFraction = -1f;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _camera.orthographic = true;
        }

        public void Fit(Bounds worldBounds)
        {
            _target = worldBounds;
            _hasTarget = true;
            Canvas.ForceUpdateCanvases();
            Apply();
        }

        private void LateUpdate()
        {
            if (!_hasTarget) return;

            float top = ScreenFraction(topReservedArea, fromTop: true);
            float bottom = ScreenFraction(bottomReservedArea, fromTop: false);
            var screenSize = new Vector2Int(Screen.width, Screen.height);
            if (screenSize != _lastScreenSize || !Mathf.Approximately(top, _lastTopFraction) || !Mathf.Approximately(bottom, _lastBottomFraction))
            {
                Apply();
            }
        }

        private void Apply()
        {
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            _lastTopFraction = ScreenFraction(topReservedArea, fromTop: true);
            _lastBottomFraction = ScreenFraction(bottomReservedArea, fromTop: false);

            float freeFraction = Mathf.Max(MinFreeScreenFraction, 1f - _lastTopFraction - _lastBottomFraction);
            float requiredHeight = _target.size.y + padding * 2f;
            float requiredWidth = _target.size.x + padding * 2f;

            float sizeForHeight = requiredHeight / (2f * freeFraction);
            float sizeForWidth = requiredWidth / (2f * Mathf.Max(0.01f, _camera.aspect));
            float orthographicSize = Mathf.Max(sizeForHeight, sizeForWidth);
            _camera.orthographicSize = orthographicSize;

            // Centre the board in the free band between the HUD bars rather than in the full screen.
            float freeCentreViewport = _lastBottomFraction + freeFraction * 0.5f;
            float verticalOffset = (freeCentreViewport - 0.5f) * orthographicSize * 2f;
            Vector3 position = transform.position;
            transform.position = new Vector3(_target.center.x, _target.center.y - verticalOffset, position.z);
        }

        /// <summary>
        /// Screen fraction covered from the rect's far edge to the matching screen edge, so notch
        /// insets outside the safe area count as reserved too. Expects a Screen Space Overlay canvas,
        /// where world corners are screen pixels.
        /// </summary>
        private float ScreenFraction(RectTransform rect, bool fromTop)
        {
            if (rect == null || !rect.gameObject.activeInHierarchy || Screen.height <= 0) return 0f;

            rect.GetWorldCorners(_corners); // 0 = bottom-left, 1 = top-left
            float covered = fromTop ? Screen.height - _corners[0].y : _corners[1].y;
            return Mathf.Clamp01(covered / Screen.height);
        }
    }
}
