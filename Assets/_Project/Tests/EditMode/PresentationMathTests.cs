using JewelForge.Core;
using JewelForge.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace JewelForge.Core.Tests
{
    /// <summary>Engine-free helpers of the presentation layer: swipe direction and grid/world mapping.</summary>
    public class PresentationMathTests
    {
        [TestCase(1f, 0.1f, 1, 0)]
        [TestCase(-0.8f, 0.3f, -1, 0)]
        [TestCase(0.2f, 0.9f, 0, 1)]
        [TestCase(-0.1f, -0.6f, 0, -1)]
        [TestCase(0.5f, 0.5f, 1, 0)] // ties resolve horizontally
        public void Swipe_UsesDominantAxis(float dx, float dy, int expectedX, int expectedY)
        {
            Assert.IsTrue(SwipeResolver.TryGetDirection(new Vector2(dx, dy), 0.35f, out GridPosition direction));
            Assert.AreEqual(new GridPosition(expectedX, expectedY), direction);
        }

        [Test]
        public void Swipe_BelowThreshold_IsIgnored()
        {
            Assert.IsFalse(SwipeResolver.TryGetDirection(new Vector2(0.2f, 0.2f), 0.35f, out _));
        }

        [Test]
        public void Layout_RoundTripsEveryCell()
        {
            var layout = new BoardLayout(8, 6, 1.25f);

            for (int y = 0; y < 6; y++)
            {
                for (int x = 0; x < 8; x++)
                {
                    var cell = new GridPosition(x, y);
                    Vector3 centre = layout.ToLocal(cell);
                    Assert.IsTrue(layout.TryToGrid(centre, out GridPosition back));
                    Assert.AreEqual(cell, back);

                    // Points near the cell edge still map to the same cell.
                    Assert.IsTrue(layout.TryToGrid(centre + new Vector3(0.6f, -0.6f), out back));
                    Assert.AreEqual(cell, back);
                }
            }
        }

        [Test]
        public void Layout_IsCentredOnOrigin_AndRejectsOutsidePoints()
        {
            var layout = new BoardLayout(8, 8, 1f);

            Assert.AreEqual(-layout.ToLocal(new GridPosition(0, 0)), layout.ToLocal(new GridPosition(7, 7)));
            Assert.IsFalse(layout.TryToGrid(new Vector2(4.01f, 0f), out _));
            Assert.IsFalse(layout.TryToGrid(new Vector2(0f, -4.01f), out _));
        }
    }
}
