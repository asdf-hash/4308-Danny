using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Procedural placeholder icons for lesson 3 (flag for real art): the Big poles question (a side-view stick
    /// skier holding the poles four ways) and the action buttons (sit, "bar coming down" speech bubble).
    /// Drawn with discs and bars on a transparent or soft background; cached per id.
    /// </summary>
    public static class LiftIcons
    {
        const int N = 192;
        public const string SitIcon = "icon_sit", WarnIcon = "icon_warn";
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static readonly Color Bg = new Color(0.9f, 0.96f, 1f);
        static readonly Color Kid = new Color(1f, 0.55f, 0.15f);
        static readonly Color Dark = new Color(0.12f, 0.2f, 0.45f);
        static readonly Color Pole = new Color(0.35f, 0.38f, 0.45f);
        static readonly Color White = Color.white;

        public static Sprite For(string id)
        {
            if (cache.TryGetValue(id, out var s) && s != null) return s;
            bool button = id == SitIcon || id == WarnIcon;
            var px = new Color[N * N];
            for (int i = 0; i < px.Length; i++) px[i] = button ? Color.clear : Bg;
            switch (id)
            {
                case LiftRules.OneHand: Skier(px, new Vector2(122, 98), new[] { new Vector2(130, 30), new Vector2(118, 30) }, false); break;
                case LiftRules.StrapsOn:
                    Skier(px, new Vector2(122, 98), new[] { new Vector2(134, 30) }, false);
                    Skier(px, new Vector2(70, 98), new[] { new Vector2(60, 30) }, true);
                    Ring(px, new Vector2(122, 98), 10, 3, Dark); Ring(px, new Vector2(70, 98), 10, 3, Dark);
                    break;
                case LiftRules.DragPoles: Skier(px, new Vector2(72, 92), new[] { new Vector2(10, 44), new Vector2(14, 36) }, false); break;
                case LiftRules.PolesUp: Skier(px, new Vector2(124, 150), new[] { new Vector2(150, 186), new Vector2(160, 178) }, false); break;
                case SitIcon: Chair(px); break;
                case WarnIcon: Bubble(px); break;
                // Big "bar coming down" question
                case LiftRules.Warn: Bubble(px, Kid); break;
                case LiftRules.BarEarly: Chair(px, Dark); break;                       // pulled straight down
                case LiftRules.LeanReach:
                    Chair(px, Dark, false);
                    Bar(px, new Vector2(80, 80), new Vector2(132, 112), 9, Kid);       // body leaning far forward
                    Disc(px, new Vector2(146, 124), 15, Kid);
                    Bar(px, new Vector2(124, 108), new Vector2(172, 150), 5, Kid);     // reaching
                    break;
                case LiftRules.StandReach:
                    Chair(px, Dark, false);
                    Bar(px, new Vector2(96, 76), new Vector2(96, 134), 9, Kid);        // standing on the seat
                    Disc(px, new Vector2(96, 156), 15, Kid);
                    Bar(px, new Vector2(96, 126), new Vector2(132, 176), 5, Kid);      // reaching up
                    break;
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
        static void Skier(Color[] px, Vector2 hand, Vector2[] tips, bool armOnly)
        {
            Vector2 shoulder = new Vector2(96, 122), hip = new Vector2(96, 82);
            if (!armOnly)
            {
                Bar(px, new Vector2(40, 30), new Vector2(156, 30), 5, Dark);          // skis
                Bar(px, hip, new Vector2(86, 34), 7, Kid); Bar(px, hip, new Vector2(108, 34), 7, Kid);
                Bar(px, shoulder, hip, 10, Kid);
                Disc(px, new Vector2(98, 146), 16, Kid);
            }
            foreach (var t in tips) Bar(px, hand, t, 3, Pole);
            Bar(px, shoulder, hand, 6, Kid);
        }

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

        static void Ring(Color[] px, Vector2 c, float r, float w, Color col)
        {
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = (new Vector2(x, y) - c).magnitude;
                    if (d <= r && d >= r - w) px[y * N + x] = col;
                }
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
