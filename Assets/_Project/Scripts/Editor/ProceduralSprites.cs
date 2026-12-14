using System;
using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace JewelForge.Editor
{
    /// <summary>
    /// Generates the game's art (gems, board, backdrop, UI and particle sprites) from signed distance
    /// functions, so the project ships original, resolution-clean art with no external assets.
    /// Gems are rendered as cut stones: every facet is lit from the upper left, which gives them a
    /// faceted jewel look. Each gem keeps a distinct silhouette as well as a distinct colour, so the
    /// board stays readable for colour-blind players.
    /// </summary>
    internal static partial class ProceduralSprites
    {
        public const int GemSize = 192;
        private const int PanelSize = 64;
        private const int PanelBorder = 24;

        // Light direction for every faceted sprite: from the upper left, towards the viewer.
        private static readonly Vector3 LightDirection = new Vector3(-0.5f, 0.68f, 0.75f).normalized;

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

        /// <summary>How a shape is cut: facet quantisation and the depth of its facet rings.</summary>
        private readonly struct GemCut
        {
            /// <summary>Number of facets around the stone; 0 keeps the shape's own edge directions.</summary>
            public readonly int Sectors;
            /// <summary>Angle offset of the facet centres, in degrees.</summary>
            public readonly float SectorOffset;
            /// <summary>Distance from the rim to the flat table on top.</summary>
            public readonly float TableInset;
            /// <summary>Distance from the rim to the boundary between the outer and inner facet rings.</summary>
            public readonly float RingInset;
            /// <summary>Centre of the specular glint.</summary>
            public readonly Vector2 Glint;

            public GemCut(int sectors, float sectorOffset, float tableInset, float ringInset, Vector2 glint)
            {
                Sectors = sectors;
                SectorOffset = sectorOffset;
                TableInset = tableInset;
                RingInset = ringInset;
                Glint = glint;
            }
        }

        // Constant table: must survive Play Mode entry without domain reload, so opt out of auto cleanup.
        [NoAutoStaticsCleanup]
        public static readonly GemDefinition[] Gems =
        {
            new GemDefinition("Ember", GemShape.Circle, "#F0304F"),
            new GemDefinition("Amber", GemShape.Diamond, "#FFB21C"),
            new GemDefinition("Leaf", GemShape.RoundedSquare, "#22C55E"),
            new GemDefinition("Tide", GemShape.Triangle, "#2F7DFF"),
            new GemDefinition("Orchid", GemShape.Hexagon, "#A24DF0"),
            new GemDefinition("Frost", GemShape.Star, "#6FE3F0"),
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
            GemCut cut = CutFor(gem.Shape);
            Texture2D texture = Render(GemSize, (x, y) =>
            {
                Color body = ShadeCutStone(x, y, p => GemDistance(gem.Shape, p.x, p.y), cut, _ => gem.Color, 1f);
                return WithDropShadow(body, GemDistance(gem.Shape, x, y + 0.07f));
            });
            return SaveSprite(assetPath, texture, GemSize, Vector4.zero);
        }

        /// <summary>White recessed slot used for board cells; tinted per cell at runtime.</summary>
        public static Sprite CreateCell(string assetPath)
        {
            Texture2D texture = Render(GemSize, (x, y) =>
            {
                float d = RoundedBox(x, y, 0.92f, 0.2f);
                float alpha = Coverage(d, GemSize);
                if (alpha <= 0f) return Color.clear;

                // Recessed look: a darker lip along the top edge, a faint light lip along the bottom.
                float inset = -d;
                float lip = Mathf.Clamp01(1f - inset / 0.12f);
                float value = 0.9f - lip * Mathf.Clamp01(y + 0.2f) * 0.3f + lip * Mathf.Clamp01(-y - 0.2f) * 0.12f;
                value -= (1f - Mathf.Clamp01((y + 1f) * 0.5f)) * 0.06f;
                return new Color(value, value, value, alpha);
            });
            return SaveSprite(assetPath, texture, GemSize, Vector4.zero);
        }

        /// <summary>White rounded ring with a soft outer glow, drawn behind the selected gem.</summary>
        public static Sprite CreateSelectionRing(string assetPath)
        {
            Texture2D texture = Render(GemSize, (x, y) =>
            {
                float d = RoundedBox(x, y, 0.86f, 0.24f);
                float ring = Coverage(Mathf.Abs(d) - 0.045f, GemSize);
                float glow = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(d) / 0.16f), 2f) * 0.55f;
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

        /// <summary>
        /// Rocket marker drawn over a gem: two stripes with arrow heads pointing along the direction
        /// it clears. White with a dark rim and a soft glow so it reads on light and dark gems alike.
        /// </summary>
        public static Sprite CreateRocketOverlay(string assetPath, bool horizontal)
        {
            Texture2D texture = Render(GemSize, (x, y) =>
            {
                float along = horizontal ? x : y;
                float across = horizontal ? y : x;
                return ShadeMarker(RocketDistance(along, across));
            });
            return SaveSprite(assetPath, texture, GemSize, Vector4.zero);
        }

        /// <summary>Bomb marker drawn over a gem: a bright ring with a spark.</summary>
        public static Sprite CreateBombOverlay(string assetPath)
        {
            Texture2D texture = Render(GemSize, (x, y) =>
            {
                float ring = Mathf.Abs(Mathf.Sqrt(x * x + y * y) - 0.58f) - 0.07f;
                float spark = Star5(x - 0.5f, y - 0.5f, 0.32f, 0.45f);
                return ShadeMarker(Mathf.Min(ring, spark));
            });
            return SaveSprite(assetPath, texture, GemSize, Vector4.zero);
        }

        /// <summary>Colour bomb: a colourless prism whose facets cycle through every hue, unlike any regular gem.</summary>
        public static Sprite CreateColorBomb(string assetPath)
        {
            var cut = new GemCut(16, 0f, 0.4f, 0.17f, new Vector2(-0.3f, 0.36f));
            Texture2D texture = Render(GemSize, (x, y) =>
            {
                Color body = ShadeCutStone(x, y, p => p.magnitude - 0.84f, cut, angle =>
                {
                    float hue = (angle / (2f * Mathf.PI) + 1f) % 1f;
                    return Color.HSVToRGB(hue, 0.75f, 1f);
                }, 1f, darkTable: true);
                return WithDropShadow(body, new Vector2(x, y + 0.07f).magnitude - 0.84f);
            });
            return SaveSprite(assetPath, texture, GemSize, Vector4.zero);
        }

        /// <summary>
        /// Ice blocker drawn over a cell's gem: a white bevelled slab, tinted at runtime per remaining
        /// layer. Its flat top is mostly transparent so the gem underneath stays readable.
        /// </summary>
        public static Sprite CreateBlocker(string assetPath)
        {
            var cut = new GemCut(8, 0f, 0.16f, 0.07f, new Vector2(-0.55f, 0.6f));
            Texture2D texture = Render(GemSize, (x, y) =>
            {
                float d = RoundedBox(x, y, 0.95f, 0.2f);
                Color color = ShadeCutStone(x, y, p => RoundedBox(p.x, p.y, 0.95f, 0.2f), cut, _ => new Color(0.86f, 0.95f, 1f), 1f);
                if (color.a <= 0f) return color;

                // Frost: the bevel stays fairly opaque, the top lets the gem show through, with diagonal glints.
                float inset = -d;
                float bevel = Mathf.Clamp01(1f - (inset - cut.TableInset) / 0.04f);
                float glintA = Mathf.Clamp01(1f - Mathf.Abs(x + y - 0.62f) / 0.06f);
                float glintB = Mathf.Clamp01(1f - Mathf.Abs(x + y - 0.88f) / 0.03f);
                float glints = Mathf.Max(glintA, glintB) * Mathf.Clamp01(1f - inset / 0.7f);
                float crack = Crack(x, y);
                float alphaBody = Mathf.Lerp(0.42f, 0.92f, bevel);
                alphaBody = Mathf.Max(alphaBody, glints * 0.9f);
                alphaBody = Mathf.Max(alphaBody, crack * 0.7f);
                Color result = Color.Lerp(color, Color.white, Mathf.Max(glints, crack) * 0.8f);
                result.a = color.a * alphaBody;
                return result;
            });
            return SaveSprite(assetPath, texture, GemSize, Vector4.zero);
        }

        /// <summary>Faceted gold star used for star ratings and the score-goal icon.</summary>
        public static Sprite CreateStarIcon(string assetPath, Color color)
        {
            var cut = new GemCut(0, 0f, 0.2f, 0.09f, new Vector2(-0.2f, 0.32f));
            Texture2D texture = Render(GemSize, (x, y) =>
            {
                Color body = ShadeCutStone(x, y, p => Star5(p.x, p.y + 0.06f, 0.92f, 0.5f) - 0.05f, cut, _ => color, 1f);
                return WithDropShadow(body, Star5(x, y + 0.12f, 0.92f, 0.5f) - 0.05f);
            });
            return SaveSprite(assetPath, texture, GemSize, Vector4.zero);
        }

        // --- Faceted shading

        private static GemCut CutFor(GemShape shape)
        {
            switch (shape)
            {
                case GemShape.Circle: return new GemCut(16, 0f, 0.36f, 0.16f, new Vector2(-0.3f, 0.36f));
                case GemShape.Diamond: return new GemCut(0, 0f, 0.24f, 0.11f, new Vector2(-0.2f, 0.3f));
                case GemShape.RoundedSquare: return new GemCut(8, 0f, 0.26f, 0.12f, new Vector2(-0.3f, 0.32f));
                case GemShape.Triangle: return new GemCut(6, 30f, 0.17f, 0.08f, new Vector2(-0.12f, 0.08f));
                case GemShape.Hexagon: return new GemCut(12, 0f, 0.26f, 0.12f, new Vector2(-0.28f, 0.3f));
                case GemShape.Star: return new GemCut(0, 0f, 0.17f, 0.08f, new Vector2(-0.16f, 0.22f));
                default: throw new ArgumentOutOfRangeException(nameof(shape), shape, null);
            }
        }

        /// <summary>
        /// Shades a cut stone defined by a signed distance function: a steep outer facet ring, a
        /// shallower inner ring split into kite facets, and a flat table, all lit from the upper left,
        /// with a dark outline, a rim light and a specular glint.
        /// </summary>
        private static Color ShadeCutStone(float x, float y, Func<Vector2, float> distance, GemCut cut, Func<float, Color> baseColorAt,
            float opacity, bool darkTable = false)
        {
            var p = new Vector2(x, y);
            float d = distance(p);
            float alpha = Coverage(d, GemSize);
            if (alpha <= 0f) return Color.clear;

            const float e = 0.004f;
            var gradient = new Vector2(distance(p + new Vector2(e, 0f)) - distance(p - new Vector2(e, 0f)),
                distance(p + new Vector2(0f, e)) - distance(p - new Vector2(0f, e)));
            float angle = gradient.sqrMagnitude > 1e-12f ? Mathf.Atan2(gradient.y, gradient.x) : 0f;
            float inset = -d;
            float pixel = 2f / GemSize;

            float facetAngle = cut.Sectors > 0 ? Quantize(angle, cut.Sectors, cut.SectorOffset * Mathf.Deg2Rad) : angle;
            float brightness;
            float boundary = 1f; // 0 on a facet boundary line, 1 elsewhere
            if (inset > cut.TableInset)
            {
                // Flat table: soft diagonal gradient plus a faint reflection of the facets below.
                float reflection = Mathf.Cos(Quantize(Mathf.Atan2(y, x), 8, Mathf.PI / 8f) * 4f) * 0.06f;
                brightness = 0.58f + (y - x) * 0.14f + reflection * 1.4f;
                if (darkTable) brightness = 0.32f + (y - x) * 0.1f + reflection;
                boundary = Mathf.Clamp01((inset - cut.TableInset) / (pixel * 1.5f));
            }
            else if (inset > cut.RingInset)
            {
                // Inner ring: each facet is split in two kites, tilted to either side of its centre line.
                float twist;
                if (cut.Sectors > 0)
                {
                    float step = 2f * Mathf.PI / cut.Sectors;
                    float local = Mathf.DeltaAngle(facetAngle * Mathf.Rad2Deg, angle * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    twist = Mathf.Sign(local) * step * 0.3f;
                }
                else
                {
                    float side = p.x * gradient.y - p.y * gradient.x;
                    twist = Mathf.Sign(side) * 0.35f;
                }

                brightness = Light(facetAngle + twist, 0.55f);
                boundary = Mathf.Clamp01(Mathf.Min(inset - cut.RingInset, cut.TableInset - inset) / (pixel * 1.2f));
            }
            else
            {
                brightness = Light(facetAngle, 1.25f);
                boundary = Mathf.Clamp01((cut.RingInset - inset) / (pixel * 1.2f));
            }

            if (cut.Sectors >= 16 && inset <= cut.TableInset)
            {
                // Lines between neighbouring facets around the stone.
                float step = 2f * Mathf.PI / cut.Sectors;
                float offset = cut.SectorOffset * Mathf.Deg2Rad;
                float fromBoundary = Mathf.Abs(Mathf.Repeat(angle - offset + step * 0.5f, step) - step * 0.5f);
                float radius = p.magnitude;
                boundary = Mathf.Min(boundary, Mathf.Clamp01((step * 0.5f - fromBoundary) * radius / (pixel * 1.2f)));
            }

            Color baseColor = baseColorAt(facetAngle);
            Color shadow = Color.Lerp(baseColor * 0.28f, new Color(0.12f, 0.05f, 0.25f), 0.3f);
            Color light = Color.Lerp(baseColor, Color.white, 0.6f);
            Color body = brightness < 0.55f
                ? Color.Lerp(shadow, baseColor, brightness / 0.55f)
                : Color.Lerp(baseColor, light, (brightness - 0.55f) / 0.45f);
            body = Color.Lerp(body, Color.Lerp(body, shadow, 0.6f), (1f - boundary) * 0.45f);

            // Specular sparkle at the glint point: a bright core with four rays.
            float gx = x - cut.Glint.x;
            float gy = y - cut.Glint.y;
            float core = Mathf.Exp(-(gx * gx + gy * gy) / 0.003f);
            float rays = Mathf.Exp(-(gx * gx) / 0.02f - (gy * gy) / 0.00012f) + Mathf.Exp(-(gy * gy) / 0.02f - (gx * gx) / 0.00012f);
            float glint = Mathf.Clamp01(core + rays * 0.7f) * Mathf.Clamp01(inset / 0.06f);
            body = Color.Lerp(body, Color.white, glint);

            // Rim light on edges that face the light, then the dark outline.
            float rimLight = Mathf.Clamp01(1f - Mathf.Abs(inset - 0.05f) / 0.014f)
                             * Mathf.Clamp01(Vector2.Dot(gradient.normalized, new Vector2(-0.6f, 0.8f)));
            body = Color.Lerp(body, light, rimLight * 0.6f);
            const float outlineWidth = 0.032f;
            float outlineBlend = Mathf.Clamp01((d + outlineWidth) / pixel + 0.5f);
            body = Color.Lerp(body, baseColor * 0.22f, outlineBlend);

            body.a = alpha * opacity;
            return body;
        }

        /// <summary>Lambert brightness of a facet whose outward normal points along <paramref name="angle"/> with a given slope.</summary>
        private static float Light(float angle, float slope)
        {
            var normal = new Vector3(Mathf.Cos(angle) * slope, Mathf.Sin(angle) * slope, 1f).normalized;
            float lambert = Mathf.Clamp01(Vector3.Dot(normal, LightDirection));
            return Mathf.Clamp01(0.08f + lambert * 1.02f);
        }

        private static float Quantize(float angle, int sectors, float offset)
        {
            float step = 2f * Mathf.PI / sectors;
            return Mathf.Round((angle - offset) / step) * step + offset;
        }

        /// <summary>Composites a shaded body over a soft drop shadow whose shape is given by <paramref name="shadowDistance"/>.</summary>
        private static Color WithDropShadow(Color body, float shadowDistance)
        {
            float shadowAlpha = 0.42f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.04f, 0.09f, shadowDistance)));
            var shadow = new Color(0.03f, 0.02f, 0.1f, shadowAlpha);
            return Over(body, shadow);
        }

        private static Color Over(Color top, Color bottom)
        {
            float alpha = top.a + bottom.a * (1f - top.a);
            if (alpha <= 0f) return Color.clear;

            Color rgb = (top * top.a + bottom * bottom.a * (1f - top.a)) / alpha;
            rgb.a = alpha;
            return rgb;
        }

        /// <summary>Thin crack lines across the ice, as a 0..1 mask.</summary>
        private static float Crack(float x, float y)
        {
            float a = SegmentDistance(new Vector2(x, y), new Vector2(0.15f, -0.2f), new Vector2(0.55f, -0.45f));
            float b = SegmentDistance(new Vector2(x, y), new Vector2(0.15f, -0.2f), new Vector2(0.32f, 0.12f));
            float c = SegmentDistance(new Vector2(x, y), new Vector2(0.15f, -0.2f), new Vector2(-0.12f, -0.52f));
            float distance = Mathf.Min(a, Mathf.Min(b, c));
            return Mathf.Clamp01(1f - distance / 0.012f) * 0.8f;
        }

        /// <summary>White shape with a soft dark rim and an outer glow, for markers drawn over gems.</summary>
        private static Color ShadeMarker(float d)
        {
            const float rimWidth = 0.06f;
            float inside = Coverage(d, GemSize);
            float rim = Coverage(d - rimWidth, GemSize);
            float glow = Mathf.Pow(Mathf.Clamp01(1f - (d - rimWidth) / 0.12f), 2f) * 0.35f;
            if (rim <= 0f && glow <= 0f) return Color.clear;

            var dark = new Color(0.08f, 0.06f, 0.18f, 1f);
            Color color = Color.Lerp(dark, Color.white, inside);
            float alpha = Mathf.Max(inside, rim * 0.75f);
            if (alpha < glow) return new Color(1f, 0.96f, 0.85f, glow);
            color.a = alpha;
            return color;
        }

        /// <summary>Two parallel stripes along the axis, each ending in arrow heads at both ends.</summary>
        private static float RocketDistance(float along, float across)
        {
            const float stripeOffset = 0.2f;
            const float stripeHalfWidth = 0.065f;
            const float stripeHalfLength = 0.5f;
            const float tip = 0.88f;
            const float headBase = 0.54f;
            const float headHalfWidth = 0.34f;

            float a = Mathf.Abs(along);
            float stripe = Mathf.Max(a - stripeHalfLength, Mathf.Abs(Mathf.Abs(across) - stripeOffset) - stripeHalfWidth);

            // Arrow head: a triangle from (headBase, +-headHalfWidth) to the tip, as the max of its edge distances.
            float slope = headHalfWidth / (tip - headBase);
            float edge = (Mathf.Abs(across) - (tip - a) * slope) / Mathf.Sqrt(1f + slope * slope);
            float head = Mathf.Max(headBase - a, edge);
            return Mathf.Min(stripe, head);
        }

        private static float GemDistance(GemShape shape, float x, float y)
        {
            switch (shape)
            {
                case GemShape.Circle: return Mathf.Sqrt(x * x + y * y) - 0.82f;
                case GemShape.Diamond: return Rhombus(x, y, 0.78f, 0.92f);
                case GemShape.RoundedSquare: return RoundedBox(x, y, 0.76f, 0.2f);
                case GemShape.Triangle: return EquilateralTriangle(x, y + 0.14f, 0.8f) - 0.08f;
                case GemShape.Hexagon: return Hexagon(x, y, 0.76f) - 0.04f;
                case GemShape.Star: return Star5(x, y + 0.04f, 0.92f, 0.5f) - 0.05f;
                default: throw new ArgumentOutOfRangeException(nameof(shape), shape, null);
            }
        }

        // --- Rendering and import

        /// <summary>Anti-aliased coverage of a pixel at signed distance d (in -1..1 space).</summary>
        private static float Coverage(float d, int size)
        {
            float pixel = 2f / size;
            return Mathf.Clamp01(0.5f - d / pixel);
        }

        /// <summary>Renders a square texture; the shader receives pixel centres mapped to [-1, 1], y up.</summary>
        private static Texture2D Render(int size, Func<float, float, Color> shade)
        {
            return RenderRect(size, size, (u, v) => shade(u * 2f - 1f, v * 2f - 1f));
        }

        /// <summary>Renders a texture; the shader receives pixel centres mapped to [0, 1] on both axes, y up.</summary>
        private static Texture2D RenderRect(int width, int height, Func<float, float, Color> shade)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color[width * height];
            for (int py = 0; py < height; py++)
            {
                for (int px = 0; px < width; px++)
                {
                    float u = (px + 0.5f) / width;
                    float v = (py + 0.5f) / height;
                    pixels[py * width + px] = shade(u, v);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static Sprite SaveSprite(string assetPath, Texture2D texture, int pixelsPerUnit, Vector4 border, bool compressed = false)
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
            importer.textureCompression = compressed ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;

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
