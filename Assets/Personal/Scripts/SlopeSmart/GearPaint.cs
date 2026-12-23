using UnityEngine;

namespace SlopeSmart
{
    /// <summary>
    /// One worn thing (goggles, skis) recoloured to its card's colour while stripes and black parts keep their own.
    /// Paint map (Tools/gear/make_gear.py): R = shade, G = keeps its own grey, B = how far the colour is lightened (lens).
    /// </summary>
    public class GearPaint
    {
        public Material Mat { get; }
        public Color Tint { get; private set; }

        readonly Color32[] map;
        readonly Texture2D painted;

        public GearPaint(Material mat, Texture2D paint)
        {
            Mat = mat;
            if (paint == null || !paint.isReadable) { SetTint(Color.white); return; }
            map = paint.GetPixels32();
            painted = new Texture2D(paint.width, paint.height, TextureFormat.RGBA32, paint.height > 64)
                { name = paint.name + " tinted", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", painted);
            mat.mainTexture = painted;
            SetTint(Color.white);
        }

        public void SetTint(Color c)
        {
            Tint = c;
            if (map == null) { SetBase(c); return; }
            SetBase(Color.white);
            var px = new Color32[map.Length];
            for (int i = 0; i < px.Length; i++) px[i] = Mix(map[i], c);
            painted.SetPixels32(px);
            painted.Apply(true);
        }

        public static Color Mix(Color map, Color tint)
        {
            var c = Color.Lerp(Color.Lerp(tint, Color.white, map.b), Color.white, map.g) * map.r;
            c.a = 1f;
            return c;
        }

        void SetBase(Color c)
        {
            if (Mat.HasProperty("_BaseColor")) Mat.SetColor("_BaseColor", c);
            Mat.color = c;
        }

        public void Dispose()
        {
            if (painted != null) Object.Destroy(painted);
        }
    }
}
