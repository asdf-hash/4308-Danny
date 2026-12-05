using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Procedural icons for the "which way should your skis point?" choice: a top-down view of the hill
    /// (uphill at the top, downhill at the bottom, shown by down-pointing chevrons), the sitting kid as an orange
    /// dot, and the skis as two dark bars with rounded tips. Placeholder art (flag for real art).
    /// </summary>
    public static class FallIcons
    {
        const int N = 192;
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static readonly Color Snow = new Color(0.93f, 0.97f, 1f);
        static readonly Color SnowLow = new Color(0.78f, 0.88f, 0.98f);
        static readonly Color Chevron = new Color(0.55f, 0.7f, 0.88f);
        static readonly Color Kid = new Color(1f, 0.55f, 0.15f);
        static readonly Color SkiCol = new Color(0.12f, 0.2f, 0.45f);

        public static Sprite For(string id)
        {
            if (cache.TryGetValue(id, out var s) && s != null) return s;
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    Color c = Color.Lerp(SnowLow, Snow, y / (float)N);
                    if (OnChevron(x, y)) c = Chevron;
                    px[y * N + x] = c;
                }
            Vector2 kid = new Vector2(N * 0.5f, N * 0.5f);
            // skis: (centre, direction toward the tips); y grows upward in texture space (top = uphill)
            switch (id)
            {
                case FallRules.AcrossBelow: Skis(px, kid + new Vector2(0, -44), Vector2.right); break;
                case FallRules.AcrossAbove: Skis(px, kid + new Vector2(0, 44), Vector2.right); break;
                case FallRules.Downhill: Skis(px, kid + new Vector2(40, -10), Vector2.down); break;
                case FallRules.Uphill: Skis(px, kid + new Vector2(40, 10), Vector2.up); break;
            }
            Disc(px, kid, 20, Kid);
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Fall icon " + id, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            s.name = tex.name;
            cache[id] = s;
            return s;
        }

        // down-pointing chevrons in a column at the left edge
        static bool OnChevron(int x, int y)
        {
            const float cx = 22f;
            for (int k = 0; k < 4; k++)
            {
                float cy = 40 + k * 40;
                float dx = Mathf.Abs(x - cx);
                if (dx > 14) continue;
                float lineY = cy - 10 + dx * 0.9f;   // a "v": lowest point in the middle
                if (Mathf.Abs(y - lineY) < 3f) return true;
            }
            return false;
        }

        static void Skis(Color[] px, Vector2 centre, Vector2 tipDir)
        {
            Vector2 side = new Vector2(-tipDir.y, tipDir.x) * 11f;
            foreach (var o in new[] { side, -side })
            {
                Vector2 a = centre + o - tipDir * 56f, b = centre + o + tipDir * 56f;
                Bar(px, a, b, 5f, SkiCol);
                Disc(px, b + tipDir * 2f, 7f, SkiCol);   // tip
            }
        }

        static void Bar(Color[] px, Vector2 a, Vector2 b, float r, Color c)
        {
            Vector2 ab = b - a;
            float len2 = Mathf.Max(1e-4f, ab.sqrMagnitude);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2(x, y);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                    if ((a + ab * t - p).sqrMagnitude <= r * r) px[y * N + x] = c;
                }
        }

        static void Disc(Color[] px, Vector2 c, float r, Color col)
        {
            for (int y = Mathf.Max(0, (int)(c.y - r)); y < Mathf.Min(N, (int)(c.y + r) + 1); y++)
                for (int x = Mathf.Max(0, (int)(c.x - r)); x < Mathf.Min(N, (int)(c.x + r) + 1); x++)
                    if ((new Vector2(x, y) - c).sqrMagnitude <= r * r) px[y * N + x] = col;
        }
    }
}
