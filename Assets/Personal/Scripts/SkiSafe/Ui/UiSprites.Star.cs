using UnityEngine;

namespace SkiSafe
{
    /// <summary>The 3D reward star: rounded, faceted face lit from the upper left, thick side edge, outline, drop shadow.</summary>
    public static partial class UiSprites
    {
        // drawn in design units, then fitted to the texture
        const int StarPixels = 160;
        const float StarView = 186f, StarLeft = 7f, StarBottom = 3f;   // the visible square
        const float StarX = 100f, StarY = 104f, StarRadius = 66f, StarInner = 0.52f, StarRound = 13f;
        const float StarDepth = 14f, StarOutline = 5f;
        const float FacetWidth = 34f, FacetHeight = 13f;

        /// <summary>Faceted 3D star (filled = yellow, else a pale grey slot of the same shape).</summary>
        public static Sprite StarIcon(bool filled)
        {
            string k = filled ? "starF" : "starE";
            if (cache.TryGetValue(k, out var s) && s != null) return s;
            Color face = filled ? UiTheme.StarFace : UiTheme.StarEmpty;
            Color side = filled ? UiTheme.StarSide : UiTheme.StarEmptySide;
            Color line = filled ? UiTheme.StarLine : UiTheme.StarEmptyLine;
            const int n = StarPixels;
            const float unit = StarView / n;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = StarPixel(StarLeft + (x + 0.5f) * unit, StarBottom + (y + 0.5f) * unit, unit, face, side, line);
            return cache[k] = Bake(px, n, n, Vector4.zero, true);   // mipmaps: the map shows stars small
        }

        static Color StarPixel(float x, float y, float unit, Color face, Color side, Color line)
        {
            float d = StarD(x, y);
            // the solid = the face swept straight down by its depth
            float body = d;
            if (d > -1f)
                for (float i = 2; i <= StarDepth; i += 2) body = Mathf.Min(body, StarD(x, y + i));

            Color c = side;
            if (d < unit)
            {
                float gx = (StarHeight(x + 1, y) - StarHeight(x - 1, y)) * 0.5f;
                float gy = (StarHeight(x, y + 1) - StarHeight(x, y - 1)) * 0.5f;
                float lit = (gx * 0.45f - gy * 0.75f + 0.62f) / Mathf.Sqrt(gx * gx + gy * gy + 1) - 0.62f;
                c = lit > 0 ? Color.Lerp(face, new Color(1f, 1f, 0.72f), lit * 0.85f) : Color.Lerp(face, side, -lit * 1.25f);
                c = Color.Lerp(c, side, Cover(d / unit));
            }
            c = Color.Lerp(c, line, Cover(body / unit));

            float a = 1 - Cover((body - StarOutline) / unit);
            float shadow = a >= 1 ? 0 : (1 - Mathf.SmoothStep(0, 1, (StarD(x, y + 24) + 9) / 22f)) * 0.32f;
            float alpha = a + shadow * (1 - a);
            var dark = new Color(0.05f, 0.08f, 0.25f);
            Color o = alpha > 0 ? Color.Lerp(dark, c, a / alpha) : dark;
            o.a = alpha;
            return o;
        }

        /// <summary>Height of the face: rises from the edge to ridges along the arms.</summary>
        static float StarHeight(float x, float y) => Mathf.Clamp01(-StarD(x, y) / FacetWidth) * FacetHeight;

        /// <summary>Signed distance to the rounded five-point star (negative inside).</summary>
        static float StarD(float x, float y)
        {
            const float a = 0.809017f, b = -0.587785f;
            x = Mathf.Abs(x - StarX);
            y -= StarY;
            float k = 2 * Mathf.Max(a * x + b * y, 0);
            x -= k * a; y -= k * b;
            k = 2 * Mathf.Max(-a * x + b * y, 0);
            x += k * a; y -= k * b;
            x = Mathf.Abs(x);
            y -= StarRadius;
            const float u = -StarInner * b, v = StarInner * a - 1;
            float h = Mathf.Clamp((x * u + y * v) / (u * u + v * v), 0, StarRadius);
            float ex = x - u * h, ey = y - v * h;
            return Mathf.Sqrt(ex * ex + ey * ey) * Mathf.Sign(y * u - x * v) - StarRound;
        }
    }
}
