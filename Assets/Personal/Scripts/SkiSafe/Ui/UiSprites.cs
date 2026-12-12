using UnityEngine;

namespace SkiSafe
{
    /// <summary>Procedural UI sprites (rounded panel, circle, star), made once and cached. No art assets needed.</summary>
    public static partial class UiSprites
    {
        static Sprite rounded, circle, star;

        /// <summary>9-sliced rounded rectangle (white; tint with Image.color).</summary>
        public static Sprite Rounded => rounded != null ? rounded : rounded = MakeRounded(64, 22);
        public static Sprite Circle => circle != null ? circle : circle = Make(96, (x, y, n) => Disc(x, y, n, n * 0.5f - 1));
        public static Sprite Star => star != null ? star : star = Make(128, StarAlpha);

        delegate float AlphaFn(float x, float y, int n);

        static Sprite Make(int n, AlphaFn fn, Vector4 border = default)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SkiSafeUi" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(fn(x + 0.5f, y + 0.5f, n)) * 255));
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);
        }

        static float Disc(float x, float y, int n, float r)
        {
            float c = n * 0.5f;
            float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
            return r - d + 0.5f;
        }

        static Sprite MakeRounded(int n, int r)
        {
            return Make(n, (x, y, size) =>
            {
                float cx = Mathf.Clamp(x, r, size - r), cy = Mathf.Clamp(y, r, size - r);
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                return r - d + 0.5f;
            }, new Vector4(r, r, r, r));
        }

        // five-point star: inside test in polar coordinates, anti-aliased by supersampling
        static float StarAlpha(float x, float y, int n)
        {
            float sum = 0;
            for (int sy = 0; sy < 3; sy++)
                for (int sx = 0; sx < 3; sx++)
                    sum += InStar((x - 0.33f + sx * 0.33f) / n * 2 - 1, (y - 0.33f + sy * 0.33f) / n * 2 - 1) ? 1 : 0;
            return sum / 9f;
        }

        static bool InStar(float x, float y)
        {
            const float outer = 0.96f, inner = 0.42f;
            float a = Mathf.Atan2(x, y);                       // 0 = straight up
            float r = Mathf.Sqrt(x * x + y * y);
            float seg = Mathf.PI * 2 / 5;
            float t = Mathf.Repeat(a, seg) / seg;              // 0..1 across one point
            float k = Mathf.Abs(t - 0.5f) * 2;                 // 1 at the tip, 0 at the notch
            // straight edges between tip and notch: interpolate in 1/r for a true straight line approximation
            float edge = 1f / Mathf.Lerp(1f / inner, 1f / outer, k);
            return r <= edge;
        }
    }
}
