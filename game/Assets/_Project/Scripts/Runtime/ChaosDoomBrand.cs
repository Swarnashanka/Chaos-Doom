#nullable enable
using UnityEngine;

namespace ChaosDoom.Runtime
{
    /// <summary>Single-colour vector icons baked into textures for IMGUI buttons.</summary>
    public enum BrandIcon
    {
        Play,
        User,
        Crosshair,
        Gamepad,
        Sliders,
        Wifi,
        Power,
        Gear,
        ChevronLeft,
        ChevronRight,
        Clock,
        Shield,
        Star,
        Check
    }

    /// <summary>
    /// Shared visual identity for the prototype: palette, typography constants,
    /// prototype branding images and procedural textures for UI surfaces.
    ///
    /// The Chaos Doom logo and key art come from the approved prototype in
    /// <c>Prototype Images for Chaos Doom/Menu_Logo</c> and ship as Resources under
    /// <c>Resources/Branding</c>. The WebGL shell and docs/brand carry the same
    /// files. Procedural textures (glows, glass cards, grid, vignette, icon
    /// fallback) are generated at runtime so the UI stays crisp at any resolution.
    /// </summary>
    public static class ChaosDoomBrand
    {
        public const string VersionLabel = "PROTOTYPE 0.3";
        public const string Tagline = "THE WORLD ENDED. THE PARTY STARTED.";

        public static readonly Color Cream = new Color(0.965f, 0.945f, 0.910f, 1f);
        public static readonly Color Ink = new Color(0.024f, 0.032f, 0.055f, 1f);
        public static readonly Color InkLift = new Color(0.055f, 0.075f, 0.120f, 1f);
        public static readonly Color InkCard = new Color(0.040f, 0.052f, 0.080f, 1f);
        public static readonly Color Amber = new Color(1.00f, 0.430f, 0.095f, 1f);
        public static readonly Color AmberHot = new Color(1.00f, 0.780f, 0.360f, 1f);
        public static readonly Color Ember = new Color(0.850f, 0.180f, 0.085f, 1f);
        public static readonly Color Cyan = new Color(0.200f, 0.720f, 1.000f, 1f);
        public static readonly Color CyanDeep = new Color(0.040f, 0.300f, 0.560f, 1f);
        public static readonly Color CyanHot = new Color(0.840f, 0.960f, 1.000f, 1f);
        public static readonly Color Muted = new Color(0.640f, 0.705f, 0.780f, 1f);
        public static readonly Color Danger = new Color(1.00f, 0.330f, 0.300f, 1f);
        public static readonly Color Positive = new Color(0.360f, 0.920f, 0.620f, 1f);

        /// <summary>
        /// Bakes the Chaos Doom emblem: a four-gap segmented amber ring around an
        /// eight-point chaos star, with a cyan diamond core. Rendered analytically
        /// with signed-distance shapes so it stays sharp at any UI scale.
        /// </summary>
        public static Texture2D CreateEmblem(int size = 256)
        {
            var tex = NewTexture(size, size, FilterMode.Bilinear);
            var pixels = new Color[size * size];
            float pixel = 2f / size;

            var star = new Vector2[16];
            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.PI / 8f;
                float radius;
                if ((i & 1) == 1) radius = 0.25f;
                else if ((i & 3) == 0) radius = 0.6875f;
                else radius = 0.5469f;
                star[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }

            Vector2[] diamond =
            {
                new Vector2(0f, 0.2344f),
                new Vector2(0.2344f, 0f),
                new Vector2(0f, -0.2344f),
                new Vector2(-0.2344f, 0f)
            };
            Vector2[] glint =
            {
                new Vector2(0f, 0.102f),
                new Vector2(0.102f, 0f),
                new Vector2(0f, -0.102f),
                new Vector2(-0.102f, 0f)
            };

            const float ringRadius = 0.8125f;
            const float ringHalf = 0.0547f;
            const float innerRingRadius = 0.65625f;
            const float innerRingHalf = 0.0117f;
            const float coreRadius = 0.2578f;
            const float coreRimHalf = 0.0117f;
            const float gapHalfAngle = 0.122f;
            const float gapFeather = 0.018f;

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) * pixel - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) * pixel - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    Vector3 rgb = Vector3.zero;
                    float alpha = 0f;

                    // Chaos star: warm gradient from ember at the bottom-right to
                    // amber-hot at the top-left.
                    float starD = SdfPolygon(u, v, star);
                    float starA = Coverage(starD, pixel);
                    if (starA > 0f)
                    {
                        float t = Mathf.Clamp01(0.5f + (v - u) * 0.36f);
                        Color c = t < 0.5f
                            ? Color.Lerp(Ember, Amber, t * 2f)
                            : Color.Lerp(Amber, AmberHot, (t - 0.5f) * 2f);
                        c.a = 1f;
                        Blend(ref rgb, ref alpha, InLinear(c), starA);
                    }

                    // Segmented outer ring with gaps on the diagonals.
                    float ringD = Mathf.Abs(r - ringRadius) - ringHalf;
                    float ringCoverage = Coverage(ringD, pixel);
                    if (ringCoverage > 0f)
                    {
                        float angle = Mathf.Atan2(v, u);
                        float quadrant = angle % (Mathf.PI * 0.5f);
                        if (quadrant < 0f) quadrant += Mathf.PI * 0.5f;
                        float gapDistance = Mathf.Abs(quadrant - Mathf.PI * 0.25f);
                        float gapMask = Mathf.Clamp01((gapDistance - gapHalfAngle) / gapFeather);
                        float a = ringCoverage * gapMask;
                        if (a > 0f)
                        {
                            float t = Mathf.Clamp01(0.5f + (v - u) * 0.34f);
                            Color c = t < 0.5f
                                ? Color.Lerp(Ember, Amber, t * 2f)
                                : Color.Lerp(Amber, AmberHot, (t - 0.5f) * 2f);
                            c.a = 1f;
                            Blend(ref rgb, ref alpha, InLinear(c), a);
                        }
                    }

                    // Subtle inner guide ring in cyan.
                    float guideD = Mathf.Abs(r - innerRingRadius) - innerRingHalf;
                    float guideA = Coverage(guideD, pixel) * 0.24f;
                    if (guideA > 0f)
                    {
                        Blend(ref rgb, ref alpha, InLinear(Cyan), guideA);
                    }

                    // Dark core disc.
                    float coreD = r - coreRadius;
                    float coreA = Coverage(coreD, pixel);
                    if (coreA > 0f)
                    {
                        Blend(ref rgb, ref alpha, InLinear(Ink), coreA);
                    }

                    // Cyan rim around the core.
                    float rimD = Mathf.Abs(r - coreRadius) - coreRimHalf;
                    float rimA = Coverage(rimD, pixel) * 0.68f;
                    if (rimA > 0f)
                    {
                        Blend(ref rgb, ref alpha, InLinear(Cyan), rimA);
                    }

                    // Cyan diamond gem.
                    float diamondD = SdfPolygon(u, v, diamond);
                    float diamondA = Coverage(diamondD, pixel);
                    if (diamondA > 0f)
                    {
                        float t = Mathf.Clamp01(0.5f + v * 1.7f - u * 0.35f);
                        Color c = t < 0.5f
                            ? Color.Lerp(CyanDeep, Cyan, t * 2f)
                            : Color.Lerp(Cyan, CyanHot, (t - 0.5f) * 1.8f);
                        c.a = 1f;
                        Blend(ref rgb, ref alpha, InLinear(c), diamondA);
                    }

                    // Bright gem highlight.
                    float glintD = SdfPolygon(u, v, glint);
                    float glintA = Coverage(glintD, pixel) * 0.86f;
                    if (glintA > 0f)
                    {
                        Blend(ref rgb, ref alpha, InLinear(CyanHot), glintA);
                    }

                    Color outColor = alpha > 0.0001f
                        ? FromLinear(rgb / alpha, alpha)
                        : new Color(0f, 0f, 0f, 0f);
                    pixels[y * size + x] = outColor;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        public static Texture2D MakeSolid(Color color)
        {
            var tex = NewTexture(1, 1, FilterMode.Point);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        public static Texture2D MakeRounded(int size, float radius, float borderPx, Color fill, Color border)
        {
            var tex = NewTexture(size, size, FilterMode.Bilinear);
            var pixels = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - half;
                    float py = y + 0.5f - half;
                    float qx = Mathf.Abs(px) - (half - radius);
                    float qy = Mathf.Abs(py) - (half - radius);
                    float ox = Mathf.Max(qx, 0f);
                    float oy = Mathf.Max(qy, 0f);
                    float dist = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    Color color = dist > -borderPx ? border : fill;
                    color.a *= alpha;
                    pixels[y * size + x] = color;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Rounded surface with a soft vertical gradient, top sheen and bottom
        /// shade - the glossy game-button look used by the main menu tiles and CTA.
        /// </summary>
        public static Texture2D MakeGlossyRounded(int size, float radius, float borderPx, Color top, Color bottom, Color border, float sheen = 0.18f)
        {
            var tex = NewTexture(size, size, FilterMode.Bilinear);
            var pixels = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - half;
                    float py = y + 0.5f - half;
                    float qx = Mathf.Abs(px) - (half - radius);
                    float qy = Mathf.Abs(py) - (half - radius);
                    float ox = Mathf.Max(qx, 0f);
                    float oy = Mathf.Max(qy, 0f);
                    float dist = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float alpha = Mathf.Clamp01(0.5f - dist);

                    Color fill = Color.Lerp(bottom, top, ny);
                    float fillAlpha = fill.a;
                    float highlight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.50f, 1f, ny)) * sheen;
                    fill = Color.Lerp(fill, Color.white, highlight);
                    float shade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0f, ny)) * (sheen * 0.75f);
                    fill = Color.Lerp(fill, Color.black, shade);
                    fill.a = fillAlpha;

                    Color color = dist > -borderPx ? border : fill;
                    color.a *= alpha;
                    pixels[y * size + x] = color;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Horizontal colour wash that stays solid up to <paramref name="solidFraction"/>
        /// and smoothly fades to transparent at the right edge.
        /// </summary>
        public static Texture2D MakeHorizontalScrim(int width, Color color, float solidFraction)
        {
            var tex = NewTexture(width, 1, FilterMode.Bilinear);
            var pixels = new Color[width];
            for (int x = 0; x < width; x++)
            {
                float t = width <= 1 ? 0f : x / (float)(width - 1);
                float alpha = t <= solidFraction
                    ? 1f
                    : 1f - Mathf.SmoothStep(0f, 1f, (t - solidFraction) / Mathf.Max(0.0001f, 1f - solidFraction));
                pixels[x] = new Color(color.r, color.g, color.b, color.a * alpha);
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static readonly Vector2[] IconPlayShape =
        {
            new Vector2(-0.36f, 0.50f),
            new Vector2(-0.36f, -0.50f),
            new Vector2(0.52f, 0f)
        };

        private static readonly Vector2[] IconShieldShape =
        {
            new Vector2(0f, 0.58f),
            new Vector2(0.46f, 0.40f),
            new Vector2(0.44f, -0.12f),
            new Vector2(0f, -0.60f),
            new Vector2(-0.44f, -0.12f),
            new Vector2(-0.46f, 0.40f)
        };

        private static readonly Vector2[] IconStarShape = BuildStarPolygon();

        /// <summary>
        /// Bakes a crisp single-colour UI icon (white, tinted at draw time with
        /// GUI.color) using signed-distance shapes so strokes stay clean at any size.
        /// </summary>
        public static Texture2D MakeIcon(BrandIcon icon, int size = 64)
        {
            var tex = NewTexture(size, size, FilterMode.Bilinear);
            var pixels = new Color[size * size];
            float pixel = 2f / size;
            for (int y = 0; y < size; y++)
            {
                float py = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float px = ((x + 0.5f) / size) * 2f - 1f;
                    float distance = IconDistance(icon, px, py);
                    float coverage = Coverage(distance, pixel);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, coverage);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Vector2[] BuildStarPolygon()
        {
            var points = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                float radius = (i & 1) == 0 ? 0.62f : 0.27f;
                points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }

            return points;
        }

        private static float IconDistance(BrandIcon icon, float px, float py)
        {
            switch (icon)
            {
                case BrandIcon.Play:
                    return SdfPolygon(px + 0.04f, py, IconPlayShape);
                case BrandIcon.User:
                    return Union(
                        SdCircle(px, py, 0f, 0.30f, 0.25f),
                        SdBox(px, py, 0f, -0.26f, 0.44f, 0.34f, 0.26f));
                case BrandIcon.Crosshair:
                {
                    float length = Mathf.Sqrt(px * px + py * py);
                    float ring = Mathf.Abs(length - 0.40f) - 0.065f;
                    float dot = length - 0.09f;
                    float ticks = Union(
                        Union(
                            SdSegment(px, py, 0.30f, 0f, 0.66f, 0f, 0.055f),
                            SdSegment(px, py, -0.30f, 0f, -0.66f, 0f, 0.055f)),
                        Union(
                            SdSegment(px, py, 0f, 0.30f, 0f, 0.66f, 0.055f),
                            SdSegment(px, py, 0f, -0.30f, 0f, -0.66f, 0.055f)));
                    return Union(Union(ring, dot), ticks);
                }
                case BrandIcon.Gamepad:
                {
                    float body = SdBox(px, py, 0f, -0.06f, 0.62f, 0.36f, 0.28f);
                    float dpad = Union(
                        SdBox(px, py, -0.30f, 0.04f, 0.055f, 0.19f, 0.02f),
                        SdBox(px, py, -0.30f, 0.04f, 0.19f, 0.055f, 0.02f));
                    float buttons = Union(
                        SdCircle(px, py, 0.28f, 0.14f, 0.09f),
                        SdCircle(px, py, 0.42f, -0.08f, 0.09f));
                    return Subtract(body, Union(dpad, buttons));
                }
                case BrandIcon.Sliders:
                {
                    float lines = Union(
                        Union(
                            SdBox(px, py, 0f, 0.42f, 0.56f, 0.055f, 0.055f),
                            SdBox(px, py, 0f, 0f, 0.56f, 0.055f, 0.055f)),
                        SdBox(px, py, 0f, -0.42f, 0.56f, 0.055f, 0.055f));
                    float knobs = Union(
                        SdCircle(px, py, -0.22f, 0.42f, 0.16f),
                        Union(
                            SdCircle(px, py, 0.20f, 0f, 0.16f),
                            SdCircle(px, py, -0.06f, -0.42f, 0.16f)));
                    return Union(lines, knobs);
                }
                case BrandIcon.Wifi:
                {
                    float ox = px;
                    float oy = py + 0.46f;
                    float length = Mathf.Sqrt(ox * ox + oy * oy);
                    float angle = Mathf.Atan2(oy, ox);
                    float arcMask = (Mathf.Abs(angle - Mathf.PI * 0.5f) - 0.78f) * length;
                    float arcs = Mathf.Max(Mathf.Abs(length - 0.34f) - 0.065f, arcMask);
                    arcs = Union(arcs, Mathf.Max(Mathf.Abs(length - 0.58f) - 0.065f, arcMask));
                    arcs = Union(arcs, Mathf.Max(Mathf.Abs(length - 0.82f) - 0.065f, arcMask));
                    return Union(SdCircle(px, py, 0f, -0.46f, 0.115f), arcs);
                }
                case BrandIcon.Power:
                {
                    float length = Mathf.Sqrt(px * px + py * py);
                    float ring = Mathf.Abs(length - 0.48f) - 0.085f;
                    float angle = Mathf.Atan2(py, px);
                    float gap = (Mathf.Abs(angle - Mathf.PI * 0.5f) - 0.46f) * length;
                    float ringOpen = Mathf.Max(ring, -gap);
                    return Union(ringOpen, SdSegment(px, py, 0f, 0.62f, 0f, 0.02f, 0.085f));
                }
                case BrandIcon.Gear:
                {
                    float outer = SdCircle(px, py, 0f, 0f, 0.44f);
                    for (int k = 0; k < 8; k++)
                    {
                        float angle = k * Mathf.PI * 0.25f;
                        float c = Mathf.Cos(angle);
                        float s = Mathf.Sin(angle);
                        float rx = px * c + py * s;
                        float ry = -px * s + py * c;
                        outer = Union(outer, SdBox(rx, ry, 0f, 0.46f, 0.105f, 0.115f, 0.045f));
                    }

                    return Subtract(outer, SdCircle(px, py, 0f, 0f, 0.18f));
                }
                case BrandIcon.ChevronLeft:
                    return Union(
                        SdSegment(px, py, 0.15f, 0.46f, -0.22f, 0f, 0.10f),
                        SdSegment(px, py, -0.22f, 0f, 0.15f, -0.46f, 0.10f));
                case BrandIcon.ChevronRight:
                    return Union(
                        SdSegment(px, py, -0.15f, 0.46f, 0.22f, 0f, 0.10f),
                        SdSegment(px, py, 0.22f, 0f, -0.15f, -0.46f, 0.10f));
                case BrandIcon.Clock:
                {
                    float length = Mathf.Sqrt(px * px + py * py);
                    float ring = Mathf.Abs(length - 0.48f) - 0.075f;
                    return Union(
                        ring,
                        Union(
                            SdSegment(px, py, 0f, 0.05f, 0f, 0.32f, 0.06f),
                            SdSegment(px, py, 0f, 0f, 0.24f, -0.04f, 0.06f)));
                }
                case BrandIcon.Shield:
                    return SdfPolygon(px, py, IconShieldShape);
                case BrandIcon.Star:
                    return SdfPolygon(px, py, IconStarShape);
                case BrandIcon.Check:
                    return Union(
                        SdSegment(px, py, -0.46f, 0.02f, -0.14f, -0.32f, 0.10f),
                        SdSegment(px, py, -0.14f, -0.32f, 0.48f, 0.38f, 0.10f));
                default:
                    return 1f;
            }
        }

        private static float Union(float a, float b) => Mathf.Min(a, b);

        private static float Subtract(float a, float b) => Mathf.Max(a, -b);

        private static float SdCircle(float px, float py, float cx, float cy, float radius)
        {
            float dx = px - cx;
            float dy = py - cy;
            return Mathf.Sqrt(dx * dx + dy * dy) - radius;
        }

        private static float SdBox(float px, float py, float cx, float cy, float hx, float hy, float radius)
        {
            float qx = Mathf.Abs(px - cx) - (hx - radius);
            float qy = Mathf.Abs(py - cy) - (hy - radius);
            float ox = Mathf.Max(qx, 0f);
            float oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        private static float SdSegment(float px, float py, float ax, float ay, float bx, float by, float halfWidth)
        {
            float ex = bx - ax;
            float ey = by - ay;
            float wx = px - ax;
            float wy = py - ay;
            float t = Mathf.Clamp01((wx * ex + wy * ey) / (ex * ex + ey * ey));
            float dx = wx - ex * t;
            float dy = wy - ey * t;
            return Mathf.Sqrt(dx * dx + dy * dy) - halfWidth;
        }

        public static Texture2D MakeHorizontalGradient(int width, Color left, Color right)
        {
            var tex = NewTexture(width, 1, FilterMode.Bilinear);
            var pixels = new Color[width];
            for (int x = 0; x < width; x++)
            {
                float t = width <= 1 ? 0f : x / (float)(width - 1);
                pixels[x] = Color.Lerp(left, right, t);
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        public static Texture2D MakeVerticalGradient(int height, Color top, Color bottom)
        {
            var tex = NewTexture(1, height, FilterMode.Bilinear);
            var pixels = new Color[height];
            for (int y = 0; y < height; y++)
            {
                float t = height <= 1 ? 0f : y / (float)(height - 1);
                // Texture row 0 is the bottom row.
                pixels[y] = Color.Lerp(bottom, top, t);
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        public static Texture2D MakeRadialGlow(int size, Color color)
        {
            var tex = NewTexture(size, size, FilterMode.Bilinear);
            var pixels = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float falloff = Mathf.Pow(Mathf.Clamp01(1f - d), 2.4f);
                    pixels[y * size + x] = new Color(color.r, color.g, color.b, color.a * falloff);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        public static Texture2D MakeVignette(int size, float strength = 0.78f)
        {
            var tex = NewTexture(size, size, FilterMode.Bilinear);
            var pixels = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 1.3f, d)) * strength;
                    pixels[y * size + x] = new Color(Ink.r, Ink.g, Ink.b, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        public static Texture2D MakeGrid(int size = 64, float lineAlpha = 0.055f)
        {
            var tex = NewTexture(size, size, FilterMode.Point, TextureWrapMode.Repeat);
            var pixels = new Color[size * size];
            Color line = new Color(Cream.r, Cream.g, Cream.b, lineAlpha);
            Color clear = new Color(Cream.r, Cream.g, Cream.b, 0f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool onLine = x == 0 || y == 0;
                    pixels[y * size + x] = onLine ? line : clear;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        public static Texture2D MakeStripes(int size = 32, int stripe = 8, Color? color = null)
        {
            var tex = NewTexture(size, size, FilterMode.Point, TextureWrapMode.Repeat);
            var pixels = new Color[size * size];
            Color c = color ?? new Color(Amber.r, Amber.g, Amber.b, 0.85f);
            Color clear = new Color(c.r, c.g, c.b, 0f);
            int period = stripe * 2;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool on = ((x + y) % period) < stripe;
                    pixels[y * size + x] = on ? c : clear;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        public static Texture2D? TryLoadLogo()
        {
            return Resources.Load<Texture2D>("Branding/ChaosDoomLogo");
        }

        public static Texture2D? TryLoadKeyArt()
        {
            return Resources.Load<Texture2D>("Branding/ChaosDoomKeyArt");
        }

        public static Texture2D? TryLoadLoadingArt()
        {
            return Resources.Load<Texture2D>("Branding/ChaosDoomLoadingArt");
        }

        private static Texture2D NewTexture(int width, int height, FilterMode filter, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = wrap,
                filterMode = filter
            };
        }

        private static float Coverage(float sdf, float pixel)
        {
            return Mathf.Clamp01(0.5f - sdf / pixel);
        }

        private static Vector3 InLinear(Color c)
        {
            return new Vector3(c.r, c.g, c.b);
        }

        private static Color FromLinear(Vector3 rgb, float alpha)
        {
            return new Color(Mathf.Clamp01(rgb.x), Mathf.Clamp01(rgb.y), Mathf.Clamp01(rgb.z), Mathf.Clamp01(alpha));
        }

        private static void Blend(ref Vector3 accum, ref float accAlpha, Vector3 color, float alpha)
        {
            if (alpha <= 0f) return;
            alpha = Mathf.Clamp01(alpha);
            float inv = 1f - alpha;
            accum = color * alpha + accum * inv;
            accAlpha = alpha + accAlpha * inv;
        }

        /// <summary>Signed distance to a simple star-convex polygon (negative inside).</summary>
        private static float SdfPolygon(float px, float py, Vector2[] vertices)
        {
            int count = vertices.Length;
            float dx = px - vertices[0].x;
            float dy = py - vertices[0].y;
            float d = dx * dx + dy * dy;
            float s = 1f;
            for (int i = 0, j = count - 1; i < count; j = i, i++)
            {
                float ex = vertices[j].x - vertices[i].x;
                float ey = vertices[j].y - vertices[i].y;
                float wx = px - vertices[i].x;
                float wy = py - vertices[i].y;
                float t = (wx * ex + wy * ey) / (ex * ex + ey * ey);
                t = Mathf.Clamp01(t);
                float bx = wx - ex * t;
                float by = wy - ey * t;
                d = Mathf.Min(d, bx * bx + by * by);

                bool c1 = py >= vertices[i].y;
                bool c2 = py < vertices[j].y;
                bool c3 = ex * wy > ey * wx;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }

            return s * Mathf.Sqrt(d);
        }
    }
}
