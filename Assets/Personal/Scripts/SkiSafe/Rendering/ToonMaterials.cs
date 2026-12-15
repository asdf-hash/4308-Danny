using UnityEngine;

namespace SkiSafe
{
    /// <summary>Makes and recognises materials of the cartoony world look (SkiSafe/World Toon[ Outlined]).</summary>
    public static class ToonMaterials
    {
        public const string ShaderName = "SkiSafe/World Toon";
        public const string OutlinedShaderName = "SkiSafe/World Toon Outlined";
        public const string SkyShaderName = "SkiSafe/Sky Gradient";

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public static Shader Toon(bool outlined)
        {
            var s = ToonLook.Settings;
            var sh = s != null ? (outlined ? s.worldToonOutlined : s.worldToon) : null;
            return sh != null ? sh : Shader.Find(outlined ? OutlinedShaderName : ShaderName);
        }

        public static bool IsToon(Material m) => m != null && m.shader != null && m.shader.name.StartsWith("SkiSafe/World Toon");

        /// <summary>A plain coloured toon material. <paramref name="gradient"/>: 0 = flat colour, 1 = darker base to lighter top.</summary>
        public static Material Flat(Color c, bool outlined = false, float gradient = 0f)
        {
            var sh = Toon(outlined);
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(sh) { name = "Toon " + ColorUtility.ToHtmlStringRGB(c) };
            if (m.HasProperty(BaseColor)) m.SetColor(BaseColor, c);
            m.color = c;
            if (m.HasProperty("_Gradient")) m.SetFloat("_Gradient", gradient);
            return m;
        }
    }
}
