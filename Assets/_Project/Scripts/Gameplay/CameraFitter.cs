using System.Collections.Generic;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>
    /// Sizes and positions an orthographic camera so the board fits the screen area left free by
    /// the HUD panels, for any aspect ratio (portrait phones with bars at the top and bottom,
    /// landscape desktops with a side column, browser windows). Positions are local, so a parent
    /// rig can add camera shake on top.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraFitter : MonoBehaviour
    {
        private const float MinFreeScreenFraction = 0.3f;

        [Tooltip("HUD panels the board must not overlap. Wide panels reserve the top or bottom, narrow ones a side.")]
        [SerializeField] private RectTransform[] reservedAreas = System.Array.Empty<RectTransform>();
        [Tooltip("Empty space around the board, in world units.")]
        [SerializeField, Min(0f)] private float padding = 0.35f;

        private readonly Vector3[] _corners = new Vector3[4];
        private readonly List<Rect> _panels = new List<Rect>();
        private Camera _camera;
        private Bounds _target;
        private bool _hasTarget;
        private Vector2Int _lastScreenSize;
        private ScreenInsets _lastInsets;

        /// <summary>Insets used by the latest fit (for tests and tools).</summary>
        public ScreenInsets Insets => _lastInsets;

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

            var screenSize = new Vector2Int(Screen.width, Screen.height);
            if (screenSize != _lastScreenSize || !MeasureInsets().Approximately(_lastInsets)) Apply();
        }

        private void Apply()
        {
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            _lastInsets = MeasureInsets();
            BoardFraming.Fit(_target.size, padding, _camera.aspect, _lastInsets, MinFreeScreenFraction, out float size, out Vector2 offset);
            _camera.orthographicSize = size;
            transform.localPosition = new Vector3(_target.center.x + offset.x, _target.center.y + offset.y, transform.localPosition.z);
        }

        /// <summary>Screen rectangles of the active reserved panels. Expects a Screen Space Overlay canvas, where world corners are pixels.</summary>
        private ScreenInsets MeasureInsets()
        {
            _panels.Clear();
            foreach (RectTransform area in reservedAreas)
            {
                if (area == null || !area.gameObject.activeInHierarchy) continue;

                area.GetWorldCorners(_corners); // 0 = bottom-left, 2 = top-right
                _panels.Add(Rect.MinMaxRect(_corners[0].x, _corners[0].y, _corners[2].x, _corners[2].y));
            }

            return BoardFraming.Classify(_panels, new Vector2(Screen.width, Screen.height));
        }
    }
}
