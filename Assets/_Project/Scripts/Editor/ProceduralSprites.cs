using System;
using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace JewelForge.Editor
{
    /// <summary>
    /// Generates the placeholder art (gems, cell, selection ring, UI panel) from signed distance
    /// functions, so the prototype ships original, resolution-clean art with no external assets.
    /// Each gem has a distinct silhouette as well as a distinct colour, which keeps the board
    /// readable for colour-blind players.
    /// </summary>
    internal static class ProceduralSprites
    {
        public const int GemSize = 128;
        private const int PanelSize = 64;
        private const int PanelBorder = 24;

        public enum GemShape
        {
            Circle,
            Diamond,
            RoundedSquare,
            Triangle,
            Hexagon,
            Star
        }

        public readonly struct GemDefinition
        {
            public readonly string Name;
            public readonly GemShape Shape;
            public readonly Color Color;

            public GemDefinition(string name, GemShape shape, string hex)
            {
                Name = name;
                Shape = shape;
                Color = ColorFromHex(hex);
            }
        }

        // Constant table: must survive Play Mode entry without domain reload, so opt out of auto cleanup.
        [NoAutoStaticsCleanup]
        public static readonly GemDefinition[] Gems =
        {
            new GemDefinition("Ember", GemShape.Circle, "#E63946"),
            new GemDefinition("Amber", GemShape.Diamond, "#FFB703"),
            new GemDefinition("Leaf", GemShape.RoundedSquare, "#2DC653"),
            new GemDefinition("Tide", GemShape.Triangle, "#3A86FF"),
            new GemDefinition("Orchid", GemShape.Hexagon, "#9D4EDD"),
            new GemDefinition("Frost", GemShape.Star, "#8EECF5"),
        };

        public static Color ColorFromHex(string hex)
        {
            if (!ColorUtility.TryParseHtmlString(hex, out Color color))
            {
                throw new ArgumentException($"Invalid colour '{hex}'.", nameof(hex));
            }

            return color;
        }

        /// <summary>Writes a gem PNG and imports it as a 1-world-unit sprite.</summary>
        public static Sprite CreateGem(string assetPath, GemDefinition gem)
        {
            Texture2D texture = Render(GemSize, (x, y) => ShadeGem(x, y, gem));
            return SaveSprite(assetPath, texture, GemSize, Vector4.zero);
        }

        /// <summary>White rounded square used for board cells; tinted per cell at runtime.</summary>
        public static Sprite CreateCell(string assetPath)
        {
            Texture2D texture = Render(GemSize, (x, y) =>
            {
                float d = RoundedBox(x, y, 0.9f, 0.2f);
                return new Color(1f, 1f, 1f, Coverage(d, GemSize));
            });
            return SaveSprite(assetPath, texture, GemSize, Vector4.zero);
        }

        /// <summary>White rounded ring with a soft outer glow, drawn behind the selected gem.</summary>
        public static Sprite CreateSelectionRing(string assetPath)
        {
            Texture2D texture = Render(GemSize, (x, y) =>
            {
                float d = RoundedBox(x, y, 0.88f, 0.24f);
                float ring = Coverage(Mathf.Abs(d) - 0.06f, GemSize);
                float glow = Mathf.Clamp01(1f - Mathf.Abs(d) / 0.14f) * 0.45f;
                return new Color(1f, 1f, 1f, Mathf.Max(ring, glow));
            });
            return SaveSprite(assetPath, texture, GemSize, Vector4.zero);
        }

        /// <summary>White 9-sliced rounded panel for UI images and the board frame.</summary>
        public static Sprite CreatePanel(string assetPath)
        {
            float radius = (float)PanelBorder / PanelSize * 2f * 0.85f;
            Texture2D texture = Render(PanelSize, (x, y) =>
            {
                float d = RoundedBox(x, y, 1f, radius);
                return new Color(1f, 1f, 1f, Coverage(d, PanelSize));
            });
            return SaveSprite(assetPath, texture, PanelSize, new Vector4(PanelBorder, PanelBorder, PanelBorder, PanelBorder));
        }

        private static Color ShadeGem(float x, float y, GemDefinition gem)
        {
            float d = GemDistance(gem.Shape, x, y);
            float alpha = Coverage(d, GemSize);
            if (alpha <= 0f) return Color.clear;

            const float outlineWidth = 0.09f;
            Color dark = Color.Lerp(gem.Color, Color.black, 0.45f);
            Color bottom = Color.Lerp(gem.Color, Color.black, 0.15f);
            Color top = Color.Lerp(gem.Color, Color.white, 0.35f);

            // Vertical gradient for volume, darkened towards the rim for a bevelled look.
            Color body = Color.Lerp(bottom, top, Mathf.Clamp01((y + 1f) * 0.5f));
            float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.3f, -outlineWidth, d));
            body = Color.Lerp(body, dark, rim * 0.35f);

            // Glossy highlight in the upper left.
            float hx = (x + 0.28f) / 0.3f;
            float hy = (y - 0.38f) / 0.16f;
            float highlight = Mathf.Clamp01(1f - (hx * hx + hy * hy));
            if (d < -outlineWidth - 0.04f) body = Color.Lerp(body, Color.white, highlight * 0.6f);

            float outlineBlend = Mathf.Clamp01((d + outlineWidth) / (2f / GemSize) + 0.5f);
            Color color = Color.Lerp(body, dark, outlineBlend);
            color.a = alpha;
            return color;
        }

        private static float GemDistance(GemShape shape, float x, float y)
        {
            switch (shape)
            {
                case GemShape.Circle: return Mathf.Sqrt(x * x + y * y) - 0.82f;
                case GemShape.Diamond: return Rhombus(x, y, 0.8f, 0.94f);
                case GemShape.RoundedSquare: return RoundedBox(x, y, 0.76f, 0.24f);
                case GemShape.Triangle: return EquilateralTriangle(x, y + 0.14f, 0.8f) - 0.08f;
                case GemShape.Hexagon: return Hexagon(x, y, 0.76f) - 0.04f;
                case GemShape.Star: return Star5(x, y + 0.04f, 0.92f, 0.5f) - 0.05f;
                default: throw new ArgumentOutOfRangeException(nameof(shape), shape, null);
            }
        }

        // --- Signed distance functions (negative inside), adapted from Inigo Quilez's 2D SDF catalogue.

        private static float RoundedBox(float x, float y, float halfSize, float radius)
        {
            float qx = Mathf.Abs(x) - (halfSize - radius);
            float qy = Mathf.Abs(y) - (halfSize - radius);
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

        /// <summary>Anti-aliased coverage of a pixel at signed distance d (in -1..1 space).</summary>
        private static float Coverage(float d, int size)
        {
            float pixel = 2f / size;
            return Mathf.Clamp01(0.5f - d / pixel);
        }

        private static Texture2D Render(int size, Func<float, float, Color> shade)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    // Pixel centres mapped to [-1, 1], y up.
                    float x = (px + 0.5f) / size * 2f - 1f;
                    float y = (py + 0.5f) / size * 2f - 1f;
                    pixels[py * size + px] = shade(x, y);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static Sprite SaveSprite(string assetPath, Texture2D texture, int pixelsPerUnit, Vector4 border)
        {
            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath) ?? throw new InvalidOperationException(assetPath));
            File.WriteAllBytes(fullPath, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.spriteBorder = border;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            // 9-sliced sprites (non-zero border) need a full-rect mesh to tile correctly.
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = border == Vector4.zero ? SpriteMeshType.Tight : SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }
    }
}
