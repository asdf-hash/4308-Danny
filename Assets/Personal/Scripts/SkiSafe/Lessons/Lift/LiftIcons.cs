using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Procedural placeholder icons for lesson 3's action buttons (flag for real art): sit, "bar coming down" speech
    /// bubble. Choice tiles are snapshots of the kid (LiftPoleShots, LiftWarnShots).
    /// Drawn with discs and bars on a transparent or soft background; cached per id.
    /// </summary>
    public static class LiftIcons
    {
        const int N = 192;
        public const string SitIcon = "icon_sit", WarnIcon = "icon_warn";
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static readonly Color Bg = new Color(0.9f, 0.96f, 1f);
        static readonly Color Dark = new Color(0.12f, 0.2f, 0.45f);
        static readonly Color White = Color.white;

        public static Sprite For(string id)
        {
            if (cache.TryGetValue(id, out var s) && s != null) return s;
            bool button = id == SitIcon || id == WarnIcon;
            var px = new Color[N * N];
            for (int i = 0; i < px.Length; i++) px[i] = button ? Color.clear : Bg;
            switch (id)
            {
                case SitIcon: Chair(px); break;
                case WarnIcon: Bubble(px); break;
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Lift icon " + id, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            s.name = tex.name;
            cache[id] = s;
            return s;
        }

        /// <summary>Side-view stick skier facing right; one arm to <paramref name="hand"/>, poles from the hand to each tip.</summary>
        static void Chair(Color[] px) => Chair(px, White, true);

        static void Chair(Color[] px, Color col, bool arrow = true)
        {
            var White = col;
            Bar(px, new Vector2(60, 70), new Vector2(140, 70), 9, White);     // seat
            Bar(px, new Vector2(56, 70), new Vector2(50, 150), 9, White);     // back
            Bar(px, new Vector2(50, 150), new Vector2(70, 186), 5, White);    // hanger
            Bar(px, new Vector2(100, 70), new Vector2(110, 22), 5, White);    // legs hint
            if (!arrow) return;
            Bar(px, new Vector2(150, 110), new Vector2(150, 40), 7, White);   // down arrow
            Bar(px, new Vector2(150, 40), new Vector2(134, 60), 7, White);
            Bar(px, new Vector2(150, 40), new Vector2(166, 60), 7, White);
        }

        static void Bubble(Color[] px) => Bubble(px, White);

        static void Bubble(Color[] px, Color col)
        {
            var White = col;
            Vector2 c = new Vector2(96, 110);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x - c.x) / 84f, dy = (y - c.y) / 62f;
                    if (dx * dx + dy * dy <= 1f) px[y * N + x] = White;
                }
            Bar(px, new Vector2(60, 60), new Vector2(36, 18), 12, White);     // tail
            Bar(px, new Vector2(96, 150), new Vector2(96, 100), 9, Dark);     // "!"
            Disc(px, new Vector2(96, 78), 10, Dark);
        }

        static void Bar(Color[] px, Vector2 a, Vector2 b, float r, Color c)
        {
            Vector2 ab = b - a;
            float len2 = Mathf.Max(1e-4f, ab.sqrMagnitude);
            int x0 = Mathf.Max(0, (int)(Mathf.Min(a.x, b.x) - r)), x1 = Mathf.Min(N - 1, (int)(Mathf.Max(a.x, b.x) + r) + 1);
            int y0 = Mathf.Max(0, (int)(Mathf.Min(a.y, b.y) - r)), y1 = Mathf.Min(N - 1, (int)(Mathf.Max(a.y, b.y) + r) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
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
