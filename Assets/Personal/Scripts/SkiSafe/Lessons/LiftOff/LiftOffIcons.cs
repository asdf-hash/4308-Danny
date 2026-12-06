using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Procedural placeholder icons for lesson 4 (flag for real art): the STAND button (a kid rising, up arrow) and
    /// the Big "where now?" options as top-down maps of the unload ramp (chairs come down the page, the bull wheel
    /// at the bottom right): ski away to the side, stop at the bottom, wait on the ramp, follow the chair. Cached per id.
    /// </summary>
    public static class LiftOffIcons
    {
        const int N = 192;
        public const string StandIcon = "icon_stand";
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static readonly Color Bg = new Color(0.9f, 0.96f, 1f);
        static readonly Color Ramp = new Color(0.78f, 0.84f, 0.92f);
        static readonly Color Kid = new Color(1f, 0.55f, 0.15f);
        static readonly Color Friend = new Color(0.55f, 0.3f, 0.85f);
        static readonly Color Dark = new Color(0.12f, 0.2f, 0.45f);
        static readonly Color White = Color.white;

        public static Sprite For(string id)
        {
            if (cache.TryGetValue(id, out var s) && s != null) return s;
            bool button = id == StandIcon;
            var px = new Color[N * N];
            for (int i = 0; i < px.Length; i++) px[i] = button ? Color.clear : Bg;
            if (!button) Map(px);
            switch (id)
            {
                case StandIcon: Rising(px); break;
                case LiftOffRules.MoveClear:
                    Arrow(px, new Vector2(84, 80), new Vector2(34, 60));
                    Disc(px, new Vector2(30, 58), 13, Kid);
                    break;
                case LiftOffRules.StopBottom:
                    Disc(px, new Vector2(96, 80), 13, Kid);
                    Chair(px, new Vector2(96, 130));
                    break;
                case LiftOffRules.WaitRamp:
                    Disc(px, new Vector2(88, 120), 12, Kid);
                    Disc(px, new Vector2(108, 150), 12, Friend);
                    break;
                case LiftOffRules.FollowChair:
                    Chair(px, new Vector2(124, 40));
                    Arrow(px, new Vector2(96, 76), new Vector2(110, 44));
                    Disc(px, new Vector2(96, 82), 12, Kid);
                    break;
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Lift off icon " + id, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            s.name = tex.name;
            cache[id] = s;
            return s;
        }

        /// <summary>Top-down ramp (pale strip), the arriving chair line down its middle, the bull wheel at the bottom right.</summary>
        static void Map(Color[] px)
        {
            Rect(px, 68, 96, 124, 190, Ramp);
            for (int y = 190; y > 30; y -= 22) Bar(px, new Vector2(96, y), new Vector2(96, y - 11), 2, Dark);
            Ring(px, new Vector2(126, 30), 30, 4, Dark);
        }

        static void Chair(Color[] px, Vector2 c)
        {
            Rect(px, (int)c.x - 20, (int)c.y - 7, (int)c.x + 20, (int)c.y + 7, Dark);
            Rect(px, (int)c.x - 20, (int)c.y + 7, (int)c.x + 20, (int)c.y + 12, new Color(0.18f, 0.36f, 0.72f));
        }

        static void Rising(Color[] px)
        {
            Vector2 hip = new Vector2(92, 82), shoulder = new Vector2(100, 128);
            Bar(px, new Vector2(40, 26), new Vector2(150, 26), 6, White);    // skis
            Bar(px, hip, new Vector2(112, 58), 8, White); Bar(px, new Vector2(112, 58), new Vector2(98, 30), 8, White);
            Bar(px, shoulder, hip, 11, White);
            Disc(px, new Vector2(104, 152), 17, White);
            Bar(px, shoulder, new Vector2(126, 100), 6, White);
            Bar(px, new Vector2(158, 80), new Vector2(158, 160), 8, White);   // up arrow
            Bar(px, new Vector2(158, 160), new Vector2(140, 140), 8, White);
            Bar(px, new Vector2(158, 160), new Vector2(176, 140), 8, White);
        }

        static void Arrow(Color[] px, Vector2 from, Vector2 to)
        {
            Bar(px, from, to, 5, Dark);
            Vector2 d = (to - from).normalized, n = new Vector2(-d.y, d.x);
            Bar(px, to, to - d * 16 + n * 11, 5, Dark);
            Bar(px, to, to - d * 16 - n * 11, 5, Dark);
        }

        static void Rect(Color[] px, int x0, int y0, int x1, int y1, Color c)
        {
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(N, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(N, x1); x++) px[y * N + x] = c;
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
