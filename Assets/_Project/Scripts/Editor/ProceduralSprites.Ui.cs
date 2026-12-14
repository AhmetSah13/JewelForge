using System;
using UnityEngine;

namespace JewelForge.Editor
{
    /// <summary>Backdrop, UI panels, buttons, icons and particle sprites. Icons are white and tinted at runtime.</summary>
    internal static partial class ProceduralSprites
    {
        private const int IconSize = 128;
        private const int ButtonSize = 128;
        private const int ButtonBorder = 46;
        private const int ParticleSize = 64;
        private const int BackdropWidth = 720;
        private const int BackdropHeight = 1280;

        public enum Icon
        {
            Gear,
            Lock,
            Music,
            Speaker,
            Restart,
            Levels,
            Close,
            Check
        }

        public enum ParticleShape
        {
            SoftDot,
            Sparkle,
            Shard,
            Ring
        }

        /// <summary>
        /// Full-screen backdrop: a violet-to-indigo gradient with a glow behind the board, a faint
        /// diamond lattice, scattered sparkles and a vignette ("a gem forge at night").
        /// </summary>
        public static Sprite CreateBackdrop(string assetPath, Color top, Color middle, Color bottom, Color glow)
        {
            const float aspect = (float)BackdropWidth / BackdropHeight;
            Texture2D texture = RenderRect(BackdropWidth, BackdropHeight, (u, v) =>
            {
                Color color = v > 0.5f ? Color.Lerp(middle, top, Mathf.SmoothStep(0f, 1f, (v - 0.5f) * 2f))
                    : Color.Lerp(bottom, middle, Mathf.SmoothStep(0f, 1f, v * 2f));

                // Glow behind the board.
                float gx = (u - 0.5f) * aspect;
                float gy = v - 0.52f;
                float glowAmount = Mathf.Exp(-(gx * gx + gy * gy) / 0.09f);
                color = Color.Lerp(color, glow, glowAmount * 0.45f);

                // Diamond lattice, fading out towards the edges.
                const float cells = 9f;
                float a = (u * aspect + v) * cells;
                float b = (u * aspect - v) * cells;
                float line = Mathf.Min(Mathf.Abs(Fraction(a) - 0.5f), Mathf.Abs(Fraction(b) - 0.5f));
                float lattice = Mathf.Clamp01(1f - (0.5f - line) / 0.012f);
                color = Color.Lerp(color, glow, lattice * 0.12f * (0.4f + glowAmount));

                // Sparkles on a jittered grid.
                color = Color.Lerp(color, Color.white, SparkleField(u * aspect, v) * 0.55f);

                // Vignette.
                float vx = (u - 0.5f) * 2f;
                float vy = (v - 0.5f) * 2f;
                float vignette = Mathf.Clamp01((vx * vx * 0.6f + vy * vy * 0.35f) - 0.15f);
                color = Color.Lerp(color, bottom * 0.6f, vignette * 0.6f);
                color.a = 1f;
                return color;
            });
            return SaveSprite(assetPath, texture, BackdropHeight / 10, Vector4.zero, compressed: true);
        }

        /// <summary>White 9-sliced button: glossy top, darker lip at the bottom and a thin outline; tinted at runtime.</summary>
        public static Sprite CreateButton(string assetPath)
        {
            const float radius = 0.62f;
            float pixel = 2f / ButtonSize;
            Texture2D texture = Render(ButtonSize, (x, y) =>
            {
                float outer = RoundedBox(x, y, 0.98f, radius);
                float alpha = Coverage(outer, ButtonSize);
                if (alpha <= 0f) return Color.clear;

                // The face sits slightly higher than the lip below it.
                float face = RoundedRect(x, y - 0.07f, 0.98f, 0.91f, radius);
                float onFace = Mathf.Clamp01(0.5f - face / pixel);
                float value = Mathf.Lerp(0.6f, 0.86f, onFace);
                float gloss = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.25f, 0.45f, y)) * onFace;
                value += gloss * 0.14f;
                float topLine = Mathf.Clamp01(1f - Mathf.Abs(-face - 0.05f) / 0.025f) * Mathf.Clamp01(y);
                value = Mathf.Min(1f, value + topLine * 0.12f);
                float outline = Mathf.Clamp01((outer + 0.03f) / pixel + 0.5f);
                value = Mathf.Lerp(value, 0.38f, outline);
                return new Color(value, value, value, alpha);
            });
            return SaveSprite(assetPath, texture, ButtonSize, new Vector4(ButtonBorder, ButtonBorder, ButtonBorder, ButtonBorder));
        }

        /// <summary>White 9-sliced panel with a subtle vertical gradient and an inner top highlight; tinted at runtime.</summary>
        public static Sprite CreateShadedPanel(string assetPath)
        {
            float radius = (float)PanelBorder / PanelSize * 2f * 0.85f;
            Texture2D texture = Render(PanelSize, (x, y) =>
            {
                float d = RoundedBox(x, y, 1f, radius);
                float alpha = Coverage(d, PanelSize);
                if (alpha <= 0f) return Color.clear;

                float value = 0.86f + 0.08f * y;
                float highlight = Mathf.Clamp01(1f - Mathf.Abs(-d - 0.09f) / 0.05f) * Mathf.Clamp01(y * 2f);
                value = Mathf.Min(1f, value + highlight * 0.1f);
                return new Color(value, value, value, alpha);
            });
            return SaveSprite(assetPath, texture, PanelSize, new Vector4(PanelBorder, PanelBorder, PanelBorder, PanelBorder));
        }

        /// <summary>White 9-sliced outline with the panel's corner radius, for gold frames around key panels.</summary>
        public static Sprite CreatePanelRim(string assetPath)
        {
            float radius = (float)PanelBorder / PanelSize * 2f * 0.85f;
            Texture2D texture = Render(PanelSize, (x, y) =>
            {
                float d = RoundedBox(x, y, 1f, radius);
                float ring = Coverage(Mathf.Abs(d + 0.07f) - 0.045f, PanelSize);
                return new Color(1f, 1f, 1f, ring);
            });
            return SaveSprite(assetPath, texture, PanelSize, new Vector4(PanelBorder, PanelBorder, PanelBorder, PanelBorder));
        }

        /// <summary>Soft radial glow, white, for halos behind stars, titles and effects.</summary>
        public static Sprite CreateGlow(string assetPath)
        {
            Texture2D texture = Render(IconSize, (x, y) =>
            {
                float r2 = x * x + y * y;
                float alpha = Mathf.Exp(-r2 / 0.18f) * Mathf.Clamp01((1f - Mathf.Sqrt(r2)) / 0.15f);
                return new Color(1f, 1f, 1f, alpha);
            });
            return SaveSprite(assetPath, texture, IconSize, Vector4.zero);
        }

        public static Sprite CreateIcon(string assetPath, Icon icon)
        {
            Texture2D texture = Render(IconSize, (x, y) =>
            {
                float d = IconDistance(icon, new Vector2(x, y));
                return new Color(1f, 1f, 1f, Coverage(d, IconSize));
            });
            return SaveSprite(assetPath, texture, IconSize, Vector4.zero);
        }

        public static Sprite CreateParticle(string assetPath, ParticleShape shape)
        {
            Texture2D texture = Render(ParticleSize, (x, y) => ShadeParticle(shape, x, y));
            return SaveSprite(assetPath, texture, ParticleSize, Vector4.zero);
        }

        private static Color ShadeParticle(ParticleShape shape, float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            switch (shape)
            {
                case ParticleShape.SoftDot:
                    return new Color(1f, 1f, 1f, Mathf.Exp(-r * r / 0.22f) * Mathf.Clamp01((1f - r) / 0.1f));
                case ParticleShape.Sparkle:
                {
                    float core = Mathf.Exp(-r * r / 0.03f);
                    float rays = Mathf.Exp(-(x * x) / 0.5f - (y * y) / 0.004f) + Mathf.Exp(-(y * y) / 0.5f - (x * x) / 0.004f);
                    float alpha = Mathf.Clamp01(core + rays) * Mathf.Clamp01((1f - r) / 0.1f);
                    return new Color(1f, 1f, 1f, alpha);
                }
                case ParticleShape.Shard:
                {
                    float d = Rhombus(x, y, 0.5f, 0.9f);
                    float alpha = Coverage(d, ParticleSize);
                    float value = x < 0f ? 1f : 0.72f; // two facets, lit from the left
                    return new Color(value, value, value, alpha);
                }
                case ParticleShape.Ring:
                {
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.78f) / 0.09f, 2f));
                    return new Color(1f, 1f, 1f, ring * Mathf.Clamp01((1f - r) / 0.06f));
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(shape), shape, null);
            }
        }

        private static float IconDistance(Icon icon, Vector2 p)
        {
            switch (icon)
            {
                case Icon.Gear:
                {
                    float r = p.magnitude;
                    float angle = Mathf.Atan2(p.y, p.x);
                    float teeth = Mathf.Clamp(Mathf.Cos(angle * 8f) * 2.5f, -1f, 1f) * 0.5f + 0.5f;
                    float outer = r - (0.6f + 0.2f * teeth);
                    return Mathf.Max(outer, 0.25f - r);
                }
                case Icon.Lock:
                {
                    float body = RoundedRect(p.x, p.y + 0.3f, 0.6f, 0.44f, 0.12f);
                    float shackle = Arc(p - new Vector2(0f, 0.2f), 0.34f, 0.09f, Mathf.PI * 0.5f, 0f);
                    float legs = Mathf.Min(Capsule(p, new Vector2(-0.34f, 0.2f), new Vector2(-0.34f, -0.1f), 0.09f),
                        Capsule(p, new Vector2(0.34f, 0.2f), new Vector2(0.34f, -0.1f), 0.09f));
                    float keyhole = Mathf.Min(Circle(p, new Vector2(0f, -0.22f), 0.11f),
                        Capsule(p, new Vector2(0f, -0.22f), new Vector2(0f, -0.48f), 0.045f));
                    return Mathf.Max(Mathf.Min(body, Mathf.Min(shackle, legs)), -keyhole);
                }
                case Icon.Music:
                {
                    float headA = Ellipse(Rotate(p - new Vector2(-0.4f, -0.5f), 0.4f), 0.22f, 0.16f);
                    float headB = Ellipse(Rotate(p - new Vector2(0.42f, -0.36f), 0.4f), 0.22f, 0.16f);
                    float stemA = Capsule(p, new Vector2(-0.2f, -0.46f), new Vector2(-0.2f, 0.56f), 0.055f);
                    float stemB = Capsule(p, new Vector2(0.62f, -0.32f), new Vector2(0.62f, 0.72f), 0.055f);
                    float beam = Capsule(p, new Vector2(-0.2f, 0.56f), new Vector2(0.62f, 0.72f), 0.1f);
                    return Mathf.Min(Mathf.Min(headA, headB), Mathf.Min(Mathf.Min(stemA, stemB), beam));
                }
                case Icon.Speaker:
                {
                    float box = RoundedRect(p.x + 0.52f, p.y, 0.14f, 0.22f, 0.04f);
                    float cone = Mathf.Min(Triangle(p, new Vector2(-0.42f, 0.22f), new Vector2(-0.02f, 0.58f), new Vector2(-0.02f, -0.58f)),
                        Triangle(p, new Vector2(-0.42f, 0.22f), new Vector2(-0.42f, -0.22f), new Vector2(-0.02f, -0.58f)));
                    float waveA = Arc(p - new Vector2(0.02f, 0f), 0.3f, 0.065f, 0.8f, -Mathf.PI * 0.5f);
                    float waveB = Arc(p - new Vector2(0.02f, 0f), 0.58f, 0.065f, 0.8f, -Mathf.PI * 0.5f);
                    return Mathf.Min(Mathf.Min(box, cone), Mathf.Min(waveA, waveB));
                }
                case Icon.Restart:
                {
                    float arc = Arc(p, 0.52f, 0.1f, 2.35f, 2.356f);
                    var tip = new Vector2(0.52f, 0.36f);
                    float head = Triangle(p, new Vector2(0.27f, -0.02f), new Vector2(0.77f, -0.02f), tip);
                    return Mathf.Min(arc, head);
                }
                case Icon.Levels:
                {
                    float best = float.MaxValue;
                    for (int i = 0; i < 4; i++)
                    {
                        var centre = new Vector2(i % 2 == 0 ? -0.33f : 0.33f, i < 2 ? -0.33f : 0.33f);
                        best = Mathf.Min(best, RoundedRect(p.x - centre.x, p.y - centre.y, 0.25f, 0.25f, 0.08f));
                    }

                    return best;
                }
                case Icon.Close:
                    return Mathf.Min(Capsule(p, new Vector2(-0.45f, -0.45f), new Vector2(0.45f, 0.45f), 0.11f),
                        Capsule(p, new Vector2(-0.45f, 0.45f), new Vector2(0.45f, -0.45f), 0.11f));
                case Icon.Check:
                    return Mathf.Min(Capsule(p, new Vector2(-0.5f, 0f), new Vector2(-0.14f, -0.38f), 0.12f),
                        Capsule(p, new Vector2(-0.14f, -0.38f), new Vector2(0.52f, 0.42f), 0.12f));
                default:
                    throw new ArgumentOutOfRangeException(nameof(icon), icon, null);
            }
        }

        /// <summary>Approximate ellipse distance (exact on the axes), good enough for anti-aliased icons.</summary>
        private static float Ellipse(Vector2 p, float radiusX, float radiusY)
        {
            float k = new Vector2(p.x / radiusX, p.y / radiusY).magnitude;
            return (k - 1f) * Mathf.Min(radiusX, radiusY);
        }

        private static float Fraction(float value) => value - Mathf.Floor(value);

        /// <summary>Deterministic scattered sparkles: one candidate per grid cell, most cells left empty.</summary>
        private static float SparkleField(float x, float y)
        {
            const float cell = 0.07f;
            float best = 0f;
            int cx = Mathf.FloorToInt(x / cell);
            int cy = Mathf.FloorToInt(y / cell);
            for (int oy = -1; oy <= 1; oy++)
            {
                for (int ox = -1; ox <= 1; ox++)
                {
                    int gx = cx + ox;
                    int gy = cy + oy;
                    float h = Hash(gx, gy);
                    if (h > 0.22f) continue;

                    float px = (gx + Hash(gx + 17, gy * 3)) * cell;
                    float py = (gy + Hash(gx * 5, gy + 29)) * cell;
                    float size = 0.0015f + Hash(gx + 3, gy + 7) * 0.004f;
                    float dx = x - px;
                    float dy = y - py;
                    float brightness = Mathf.Exp(-(dx * dx + dy * dy) / (size * size * 2f)) * (0.35f + h * 3f);
                    best = Mathf.Max(best, brightness);
                }
            }

            return Mathf.Clamp01(best);
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
