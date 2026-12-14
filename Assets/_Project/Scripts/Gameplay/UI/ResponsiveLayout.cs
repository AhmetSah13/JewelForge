using System;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>
    /// Switches HUD rectangles between a portrait arrangement (bars above and below the board) and a
    /// landscape one (a side column), whenever the screen's orientation changes. The presets are
    /// data written by the content builder, so both layouts are reproducible and reviewable.
    /// In portrait the canvas expands instead of averaging width and height, so screens taller than
    /// the reference resolution keep its full width.
    /// </summary>
    public sealed class ResponsiveLayout : MonoBehaviour
    {
        [Serializable]
        public struct RectPreset
        {
            public Vector2 anchorMin;
            public Vector2 anchorMax;
            public Vector2 pivot;
            public Vector2 anchoredPosition;
            public Vector2 sizeDelta;

            public void ApplyTo(RectTransform rect)
            {
                rect.anchorMin = anchorMin;
                rect.anchorMax = anchorMax;
                rect.pivot = pivot;
                rect.anchoredPosition = anchoredPosition;
                rect.sizeDelta = sizeDelta;
            }

            public static RectPreset From(RectTransform rect)
            {
                return new RectPreset
                {
                    anchorMin = rect.anchorMin, anchorMax = rect.anchorMax, pivot = rect.pivot,
                    anchoredPosition = rect.anchoredPosition, sizeDelta = rect.sizeDelta
                };
            }
        }

        [Serializable]
        public struct Entry
        {
            public RectTransform target;
            public RectPreset portrait;
            public RectPreset landscape;
        }

        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        [Tooltip("Level grid whose column count follows the orientation.")]
        [SerializeField] private UnityEngine.UI.GridLayoutGroup levelGrid;
        [SerializeField, Min(1)] private int portraitColumns = 3;
        [SerializeField, Min(1)] private int landscapeColumns = 5;

        private Vector2Int _screenSize;
        private bool _applied;

        public bool IsLandscape { get; private set; }

        /// <summary>Landscape when the screen is wider than it is tall.</summary>
        public static bool IsLandscapeScreen(int width, int height) => width > height;

        private void Awake() => Refresh(force: true);

        private void Update() => Refresh(force: false);

        /// <summary>Applies one arrangement now (also used by tests and tools to check both layouts).</summary>
        public void ApplyLayout(bool landscape)
        {
            IsLandscape = landscape;
            _applied = true;
            if (TryGetComponent(out UnityEngine.UI.CanvasScaler scaler))
            {
                scaler.screenMatchMode = landscape
                    ? UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight
                    : UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
            }

            foreach (Entry entry in entries)
            {
                if (entry.target == null) continue;
                (landscape ? entry.landscape : entry.portrait).ApplyTo(entry.target);
            }

            if (levelGrid != null) levelGrid.constraintCount = landscape ? landscapeColumns : portraitColumns;
        }

        private void Refresh(bool force)
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (!force && _applied && size == _screenSize) return;

            _screenSize = size;
            bool landscape = IsLandscapeScreen(size.x, size.y);
            if (force || !_applied || landscape != IsLandscape) ApplyLayout(landscape);
        }
    }
}
