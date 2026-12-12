using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Glossy, full-colour UI sprites baked in code from <see cref="UiTheme"/> and cached per colour (Image tint
    /// stays white): chunky buttons (dark outline, darker 3D lip, light-to-dark face, white gloss band), round
    /// buttons, cards with a coloured frame, a soft drop shadow, and outlined stars. Anti-aliased from signed
    /// distances. 9-sliced sprites keep their corners at 1 sprite pixel = 1 canvas unit.
    /// </summary>
    public static partial class UiSprites
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static string Key(string kind, Color a, Color b = default) =>
            kind + ColorUtility.ToHtmlStringRGBA(a) + ColorUtility.ToHtmlStringRGBA(b);

        /// <summary>Chunky 9-sliced button face in colour <paramref name="c"/> (bottom border holds the lip).</summary>
        public static Sprite Button(Color c)
        {
            string k = Key("btn", c);
            if (cache.TryGetValue(k, out var s) && s != null) return s;
            int r = UiTheme.ButtonRadius, o = UiTheme.Outline, lip = UiTheme.Lip;
            int w = 2 * r + 8, h = 2 * r + lip + 8;
            var px = new Color[w * h];
            Color dark = UiTheme.Darken(c), lipC = UiTheme.Darken(c, 0.74f);
            Color top = UiTheme.Lighten(c, 0.18f), bottom = UiTheme.Darken(c, 0.92f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float outer = RoundRect(fx, fy, 0, 0, w, h, r);
                    if (outer > 1) { px[y * w + x] = Clear(dark); continue; }
                    // lip: the shape's lower part shows the darker body under the face
                    float faceD = RoundRect(fx, fy, o, lip + o, w - o, h - o, r - o);
                    float lipD = RoundRect(fx, fy, o, o, w - o, h - lip - o, r - o);
                    Color col = Color.Lerp(lipC, dark, Cover(lipD));          // outline ring outside the lip shape
                    float t = Mathf.InverseLerp(lip + o, h - o, fy);
                    Color face = Color.Lerp(bottom, top, t);
                    // gloss: soft white band hugging the face's top edge
                    float glossD = RoundRect(fx, fy, o + 7, h - o - r * 0.72f, w - o - 7, h - o - 5, r * 0.55f);
                    float g = (1 - Cover(glossD)) * UiTheme.GlossAlpha * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(h - o - r * 0.72f, h - o - r * 0.35f, fy));
                    face = Color.Lerp(face, Color.white, g);
                    col = Color.Lerp(face, col, Cover(faceD));
                    col.a = 1 - Cover(outer);
                    px[y * w + x] = col;
                }
            int b = r + 2;
            return cache[k] = Bake(px, w, h, new Vector4(b, b + lip, b, b));
        }

        /// <summary>Round glossy button (Simple sprite, preserve aspect).</summary>
        public static Sprite Disc(Color c)
        {
            string k = Key("disc", c);
            if (cache.TryGetValue(k, out var s) && s != null) return s;
            const int n = 160;
            float o = UiTheme.Outline * 1.2f, lip = UiTheme.Lip * 1.2f, R = n * 0.5f;
            var px = new Color[n * n];
            Color dark = UiTheme.Darken(c), lipC = UiTheme.Darken(c, 0.74f);
            Color top = UiTheme.Lighten(c, 0.2f), bottom = UiTheme.Darken(c, 0.9f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float outer = CircleD(fx, fy, R, R, R - 0.5f);
                    if (outer > 1) { px[y * n + x] = Clear(dark); continue; }
                    float faceR = R - o - lip * 0.5f;
                    float faceD = CircleD(fx, fy, R, R + lip * 0.5f, faceR);
                    float lipD = CircleD(fx, fy, R, R - lip * 0.5f, faceR);
                    Color col = Color.Lerp(lipC, dark, Cover(lipD));
                    float t = Mathf.InverseLerp(R + lip * 0.5f - faceR, R + lip * 0.5f + faceR, fy);
                    Color face = Color.Lerp(bottom, top, t);
                    // gloss: ellipse in the upper face
                    float ex = (fx - R) / (faceR * 0.72f), ey = (fy - (R + lip * 0.5f + faceR * 0.52f)) / (faceR * 0.36f);
                    float g = Mathf.Clamp01((1 - Mathf.Sqrt(ex * ex + ey * ey)) * 3f) * UiTheme.GlossAlpha;
                    face = Color.Lerp(face, Color.white, g);
                    col = Color.Lerp(face, col, Cover(faceD));
                    col.a = 1 - Cover(outer);
                    px[y * n + x] = col;
                }
            return cache[k] = Bake(px, n, n, Vector4.zero);
        }

        /// <summary>9-sliced card: coloured frame (with a darker rim) round a light fill.</summary>
        public static Sprite Card(Color frame, Color fill)
        {
            string k = Key("card", frame, fill);
            if (cache.TryGetValue(k, out var s) && s != null) return s;
            int r = UiTheme.CardRadius, f = UiTheme.CardFrame, n = 2 * r + 8;
            var px = new Color[n * n];
            Color rim = UiTheme.Darken(frame, 0.7f), hi = UiTheme.Lighten(frame, 0.3f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float outer = RoundRect(fx, fy, 0, 0, n, n, r);
                    float band = RoundRect(fx, fy, 3, 3, n - 3, n - 3, r - 3);
                    float inner = RoundRect(fx, fy, f, f, n - f, n - f, r - f);
                    Color frameC = Color.Lerp(frame, hi, Mathf.Clamp01((fy - (n - f)) / f) * 0.6f);
                    Color col = Color.Lerp(frameC, rim, Cover(band));
                    col = Color.Lerp(fill, col, Cover(inner));
                    col.a = 1 - Cover(outer);
                    px[y * n + x] = col;
                }
            int b = r + 2;
            return cache[k] = Bake(px, n, n, new Vector4(b, b, b, b));
        }

        /// <summary>Soft rounded drop shadow (black; tint alpha via Image.color). Place it under a card, padded by <see cref="UiTheme.ShadowBlur"/>.</summary>
        public static Sprite Shadow
        {
            get
            {
                const string k = "shadow";
                if (cache.TryGetValue(k, out var s) && s != null) return s;
                int r = UiTheme.CardRadius, bl = UiTheme.ShadowBlur, n = 2 * (r + bl) + 8;
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = RoundRect(x + 0.5f, y + 0.5f, bl, bl, n - bl, n - bl, r);
                        float a = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-bl * 0.6f, bl, d));
                        px[y * n + x] = new Color(0, 0, 0, a);
                    }
                int b = r + bl + 2;
                return cache[k] = Bake(px, n, n, new Vector4(b, b, b, b));
            }
        }

        /// <summary>Five-point star with a dark outline and a highlight (filled = gold, else a pale slot).</summary>
        public static Sprite StarIcon(bool filled)
        {
            string k = filled ? "starF" : "starE";
            if (cache.TryGetValue(k, out var s) && s != null) return s;
            const int n = 160;
            Color fill = filled ? UiTheme.Gold : UiTheme.StarEmpty;
            Color line = filled ? new Color(0.78f, 0.45f, 0.05f) : new Color(0.62f, 0.67f, 0.80f);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float a = 0, inner = 0;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                        {
                            float u = (x + 0.17f + sx * 0.33f) / n * 2 - 1, v = (y + 0.17f + sy * 0.33f) / n * 2 - 1;
                            if (InStar(u, v + 0.04f)) a++;
                            if (InStar(u / 0.80f, (v + 0.02f) / 0.80f + 0.04f)) inner++;
                        }
                    a /= 9f; inner /= 9f;
                    float fy = (float)y / n;
                    Color face = Color.Lerp(UiTheme.Darken(fill, 0.9f), UiTheme.Lighten(fill, 0.25f), fy);
                    // highlight streak on the upper left
                    float hx = (x - n * 0.42f) / (n * 0.16f), hy = (y - n * 0.66f) / (n * 0.07f);
                    face = Color.Lerp(face, Color.white, Mathf.Clamp01(1 - Mathf.Sqrt(hx * hx + hy * hy)) * (filled ? 0.7f : 0.4f));
                    Color col = Color.Lerp(line, face, inner);
                    col.a = a;
                    px[y * n + x] = col;
                }
            return cache[k] = Bake(px, n, n, Vector4.zero);
        }

        // ---- helpers ----

        /// <summary>Signed distance to a rounded rectangle (negative inside).</summary>
        static float RoundRect(float x, float y, float x0, float y0, float x1, float y1, float r)
        {
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
            float hx = (x1 - x0) * 0.5f - r, hy = (y1 - y0) * 0.5f - r;
            float qx = Mathf.Abs(x - cx) - hx, qy = Mathf.Abs(y - cy) - hy;
            float ox = Mathf.Max(qx, 0), oy = Mathf.Max(qy, 0);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }

        static float CircleD(float x, float y, float cx, float cy, float r) =>
            Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

        /// <summary>0 inside, 1 outside, anti-aliased over one pixel.</summary>
        static float Cover(float d) => Mathf.Clamp01(d + 0.5f);

        static Color Clear(Color c) => new Color(c.r, c.g, c.b, 0);

        static Sprite Bake(Color[] px, int w, int h, Vector4 border)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SkiSafeUiGloss" };
            tex.SetPixels(px);
            tex.Apply(false, false);   // stays readable (tiny; tests sample it)
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);
        }

        /// <summary>
        /// Sprite from hard-edged procedural pixels (n × n), anti-aliased by averaging 2 × 2 blocks (colour weighted
        /// by alpha), so placeholder icons have smooth edges on the glossy buttons.
        /// </summary>
        public static Sprite Downsampled(Color[] px, int n, string name)
        {
            int m = n / 2;
            var outPx = new Color[m * m];
            for (int y = 0; y < m; y++)
                for (int x = 0; x < m; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        var c = px[(y * 2 + k / 2) * n + x * 2 + k % 2];
                        r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                    }
                    outPx[y * m + x] = a > 0 ? new Color(r / a, g / a, b / a, a / 4f) : Color.clear;
                }
            var tex = new Texture2D(m, m, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(outPx);
            tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, m, m), new Vector2(0.5f, 0.5f), 100f);
            s.name = name;
            return s;
        }

        /// <summary>Drops every baked sprite (tests).</summary>
        public static void ClearCache() => cache.Clear();
        public static int CachedCount => cache.Count;
    }
}
