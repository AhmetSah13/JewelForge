using JewelForge.Core;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Turns a drag vector into one of the four grid directions.</summary>
    public static class SwipeResolver
    {
        /// <summary>
        /// Returns false while the drag is shorter than <paramref name="threshold"/>; otherwise the
        /// dominant axis decides the direction (ties resolve horizontally).
        /// </summary>
        public static bool TryGetDirection(Vector2 delta, float threshold, out GridPosition direction)
        {
            if (delta.sqrMagnitude < threshold * threshold)
            {
                direction = default;
                return false;
            }

            if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
            {
                direction = delta.x > 0f ? GridPosition.Right : GridPosition.Left;
            }
            else
            {
                direction = delta.y > 0f ? GridPosition.Up : GridPosition.Down;
            }

            return true;
        }
    }
}
