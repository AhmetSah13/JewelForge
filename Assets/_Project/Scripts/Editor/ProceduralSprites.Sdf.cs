using UnityEngine;

namespace JewelForge.Editor
{
    /// <summary>Signed distance functions (negative inside), adapted from Inigo Quilez's 2D SDF catalogue.</summary>
    internal static partial class ProceduralSprites
    {
        private static float RoundedBox(float x, float y, float halfSize, float radius)
        {
            return RoundedRect(x, y, halfSize, halfSize, radius);
        }

        private static float RoundedRect(float x, float y, float halfWidth, float halfHeight, float radius)
        {
            float qx = Mathf.Abs(x) - (halfWidth - radius);
            float qy = Mathf.Abs(y) - (halfHeight - radius);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        private static float Rhombus(float x, float y, float halfWidth, float halfHeight)
        {
            return (Mathf.Abs(x) * halfHeight + Mathf.Abs(y) * halfWidth - halfWidth * halfHeight)
                   / Mathf.Sqrt(halfWidth * halfWidth + halfHeight * halfHeight);
        }

        private static float EquilateralTriangle(float x, float y, float r)
        {
            float k = Mathf.Sqrt(3f);
            x = Mathf.Abs(x) - r;
            y += r / k;
            if (x + k * y > 0f)
            {
                float nx = (x - k * y) * 0.5f;
                float ny = (-k * x - y) * 0.5f;
                x = nx;
                y = ny;
            }

            x -= Mathf.Clamp(x, -2f * r, 0f);
            return -new Vector2(x, y).magnitude * Mathf.Sign(y);
        }

        private static float Hexagon(float x, float y, float r)
        {
            const float kx = -0.866025404f;
            const float ky = 0.5f;
            const float kz = 0.577350269f;
            x = Mathf.Abs(x);
            y = Mathf.Abs(y);
            float dot = 2f * Mathf.Min(kx * x + ky * y, 0f);
            x -= dot * kx;
            y -= dot * ky;
            x -= Mathf.Clamp(x, -kz * r, kz * r);
            y -= r;
            return new Vector2(x, y).magnitude * Mathf.Sign(y);
        }

        private static float Star5(float x, float y, float r, float innerRatio)
        {
            var k1 = new Vector2(0.809016994375f, -0.587785252292f);
            var k2 = new Vector2(-k1.x, k1.y);
            var p = new Vector2(Mathf.Abs(x), y);
            p -= 2f * Mathf.Max(Vector2.Dot(k1, p), 0f) * k1;
            p -= 2f * Mathf.Max(Vector2.Dot(k2, p), 0f) * k2;
            p.x = Mathf.Abs(p.x);
            p.y -= r;
            Vector2 ba = innerRatio * new Vector2(-k1.y, k1.x) - new Vector2(0f, 1f);
            float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, r);
            return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
        }

        private static float Circle(Vector2 p, Vector2 centre, float radius) => (p - centre).magnitude - radius;

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude;
        }

        /// <summary>Capsule (thick segment) from a to b.</summary>
        private static float Capsule(Vector2 p, Vector2 a, Vector2 b, float radius) => SegmentDistance(p, a, b) - radius;

        /// <summary>Ring arc centred at the origin: radius, half thickness, and the arc's half aperture around +Y, in radians.</summary>
        private static float Arc(Vector2 p, float radius, float halfThickness, float aperture, float rotation)
        {
            float c = Mathf.Cos(-rotation);
            float s = Mathf.Sin(-rotation);
            var q = new Vector2(c * p.x - s * p.y, s * p.x + c * p.y);
            q.x = Mathf.Abs(q.x);
            var sc = new Vector2(Mathf.Sin(aperture), Mathf.Cos(aperture));
            float d = sc.y * q.x > sc.x * q.y ? (q - sc * radius).magnitude : Mathf.Abs(q.magnitude - radius);
            return d - halfThickness;
        }

        /// <summary>Triangle with corners a, b, c (any winding).</summary>
        private static float Triangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
            Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            var d0 = new Vector2(pq0.sqrMagnitude, s * (v0.x * e0.y - v0.y * e0.x));
            var d1 = new Vector2(pq1.sqrMagnitude, s * (v1.x * e1.y - v1.y * e1.x));
            var d2 = new Vector2(pq2.sqrMagnitude, s * (v2.x * e2.y - v2.y * e2.x));
            Vector2 d = Vector2.Min(Vector2.Min(d0, d1), d2);
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        private static Vector2 Rotate(Vector2 p, float radians)
        {
            float c = Mathf.Cos(radians);
            float s = Mathf.Sin(radians);
            return new Vector2(c * p.x - s * p.y, s * p.x + c * p.y);
        }
    }
}
