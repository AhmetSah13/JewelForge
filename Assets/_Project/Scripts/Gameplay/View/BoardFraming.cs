using System.Collections.Generic;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Screen fractions covered by HUD panels along each edge (0 = nothing reserved).</summary>
    public readonly struct ScreenInsets
    {
        public readonly float Left;
        public readonly float Right;
        public readonly float Bottom;
        public readonly float Top;

        public ScreenInsets(float left, float right, float bottom, float top)
        {
            Left = left;
            Right = right;
            Bottom = bottom;
            Top = top;
        }

        public bool Approximately(ScreenInsets other)
        {
            return Mathf.Approximately(Left, other.Left) && Mathf.Approximately(Right, other.Right)
                   && Mathf.Approximately(Bottom, other.Bottom) && Mathf.Approximately(Top, other.Top);
        }
    }

    /// <summary>
    /// Engine-light math for fitting the board into the part of the screen the HUD leaves free, in
    /// portrait (bars at the top and bottom) and landscape (a side column) alike.
    /// </summary>
    public static class BoardFraming
    {
        /// <summary>A panel at least this share of the screen width is a horizontal bar; narrower ones are side columns.</summary>
        public const float BarWidthShare = 0.6f;

        /// <summary>
        /// Turns HUD panel rectangles (in screen pixels) into edge insets. A wide panel reserves the
        /// band from its far edge to the top or bottom of the screen; a narrow one reserves a column
        /// to the left or right edge, whichever side its centre is on.
        /// </summary>
        public static ScreenInsets Classify(IEnumerable<Rect> panels, Vector2 screen)
        {
            float left = 0f, right = 0f, bottom = 0f, top = 0f;
            if (screen.x <= 0f || screen.y <= 0f) return default;

            foreach (Rect panel in panels)
            {
                if (panel.width >= screen.x * BarWidthShare)
                {
                    if (panel.center.y >= screen.y * 0.5f) top = Mathf.Max(top, (screen.y - panel.yMin) / screen.y);
                    else bottom = Mathf.Max(bottom, panel.yMax / screen.y);
                }
                else if (panel.center.x <= screen.x * 0.5f)
                {
                    left = Mathf.Max(left, panel.xMax / screen.x);
                }
                else
                {
                    right = Mathf.Max(right, (screen.x - panel.xMin) / screen.x);
                }
            }

            return new ScreenInsets(Mathf.Clamp01(left), Mathf.Clamp01(right), Mathf.Clamp01(bottom), Mathf.Clamp01(top));
        }

        /// <summary>
        /// Orthographic size and camera offset (from the target's centre, in world units) that show
        /// <paramref name="target"/> plus padding, centred in the free part of the screen.
        /// </summary>
        public static void Fit(Vector2 target, float padding, float aspect, ScreenInsets insets, float minFreeFraction,
            out float orthographicSize, out Vector2 cameraOffset)
        {
            aspect = Mathf.Max(0.01f, aspect);
            float freeX = Mathf.Max(minFreeFraction, 1f - insets.Left - insets.Right);
            float freeY = Mathf.Max(minFreeFraction, 1f - insets.Bottom - insets.Top);
            float sizeForHeight = (target.y + padding * 2f) / (2f * freeY);
            float sizeForWidth = (target.x + padding * 2f) / (2f * aspect * freeX);
            orthographicSize = Mathf.Max(sizeForHeight, sizeForWidth);

            float centreX = insets.Left + freeX * 0.5f;
            float centreY = insets.Bottom + freeY * 0.5f;
            cameraOffset = new Vector2(-(centreX - 0.5f) * orthographicSize * 2f * aspect, -(centreY - 0.5f) * orthographicSize * 2f);
        }
    }
}
