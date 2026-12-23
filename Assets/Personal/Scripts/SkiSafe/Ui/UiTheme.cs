using TMPro;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>Text looks: shared TMP material presets baked next to the UI font (no per-text instanced materials).</summary>
    public enum UiTextStyle { Body, Button, Title }

    /// <summary>
    /// The one place the game's look lives: chunky, glossy, kid-friendly casual-game UI. Palette, shape sizes, press
    /// feel, font and text presets. <see cref="UiSprites"/> bakes the glossy sprites from these values and every
    /// screen builds through <see cref="UiKit"/>, so changing a value here restyles the whole game.
    /// Roles: primary/go = <see cref="Green"/>, navigation = <see cref="Blue"/>, danger = <see cref="Red"/>,
    /// neutral = <see cref="Cream"/> (ink label), lesson actions = <see cref="Orange"/>, highlight = <see cref="Yellow"/>.
    /// </summary>
    public static class UiTheme
    {
        // palette (saturated, bright; outlines and lips are derived with Darken)
        public static readonly Color Green = new Color(0.36f, 0.78f, 0.22f);
        public static readonly Color Yellow = new Color(1f, 0.80f, 0.16f);
        public static readonly Color Blue = new Color(0.20f, 0.58f, 0.95f);
        public static readonly Color Sky = new Color(0.45f, 0.76f, 1f);
        public static readonly Color Red = new Color(0.93f, 0.27f, 0.36f);
        public static readonly Color Orange = new Color(1f, 0.55f, 0.14f);
        public static readonly Color Purple = new Color(0.56f, 0.42f, 0.92f);
        public static readonly Color Pink = new Color(1f, 0.56f, 0.70f);
        public static readonly Color Cream = new Color(1f, 0.96f, 0.86f);
        public static readonly Color Paper = new Color(1f, 0.985f, 0.95f);
        public static readonly Color Ink = new Color(0.20f, 0.22f, 0.40f);
        public static readonly Color InkSoft = new Color(0.40f, 0.44f, 0.60f);
        public static readonly Color Grey = new Color(0.70f, 0.73f, 0.80f);
        public static readonly Color Dim = new Color(0.12f, 0.10f, 0.30f, 0.62f);
        public static readonly Color Gold = new Color(1f, 0.80f, 0.12f);
        // 3D stars: face, side (edge + shaded facets), outline
        public static readonly Color StarFace = new Color(1f, 0.88f, 0.08f);
        public static readonly Color StarSide = new Color(0.93f, 0.62f, 0.02f);
        public static readonly Color StarLine = new Color(0.62f, 0.38f, 0.02f);
        public static readonly Color StarEmpty = new Color(0.86f, 0.89f, 0.95f);
        public static readonly Color StarEmptySide = new Color(0.66f, 0.71f, 0.83f);
        public static readonly Color StarEmptyLine = new Color(0.50f, 0.55f, 0.70f);

        // shapes, in canvas units (1 sprite pixel = 1 unit at the 1080 short side)
        public const int ButtonRadius = 40;
        public const int CardRadius = 52;
        public const int Outline = 5;          // dark ring round buttons
        public const int Lip = 10;             // darker 3D edge under a button's face
        public const int CardFrame = 12;       // coloured card border
        public const int ShadowBlur = 18;
        public static readonly Vector2 ShadowOffset = new Vector2(0, -14);
        public const float ShadowAlpha = 0.28f;
        public const float GlossAlpha = 0.12f;   // soft on purpose (0.38 was too shiny)
        public const float FaceLighten = 0.10f;  // button face: top edge towards white
        public const float FaceDarken = 0.95f;   // button face: bottom edge shade

        // press feel
        public const float PressScale = 0.9f;
        public const float PressSpring = 260f;     // stiffness (1/s²)
        public const float PressDamping = 13f;     // < 2·√stiffness: a little bounce on release
        public const float ClickVolume = 0.45f;

        /// <summary>Outline / lip shade of a colour.</summary>
        public static Color Darken(Color c, float k = 0.62f) => new Color(c.r * k, c.g * k, c.b * k, c.a);
        public static Color Lighten(Color c, float k) => Color.Lerp(c, Color.white, k);

        /// <summary>Perceived brightness; light faces (cream, yellow) get ink labels instead of white.</summary>
        public static float Luma(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
        public static Color LabelOn(Color face) => Luma(face) > 0.78f ? Ink : Color.white;

        // font + presets (Resources), baked by SkiSafe.EditorTools.LatinFontBaker
        public const string ResourceFolder = "SkiSafe/Ui";
        public const string FontName = "Fredoka SDF";
        public static string PresetName(UiTextStyle s) => FontName + " " + s;

        static TMP_FontAsset font;
        static bool fontTried;
        static readonly Material[] presets = new Material[3];

        /// <summary>The rounded UI font (Fredoka), or null when it has not been baked (then TMP's default is used).</summary>
        public static TMP_FontAsset Font
        {
            get
            {
                if (!fontTried || (font == null && !Application.isPlaying))
                {
                    fontTried = true;
                    font = Resources.Load<TMP_FontAsset>(ResourceFolder + "/" + FontName);
                }
                return font;
            }
        }

        public static Material Preset(UiTextStyle s)
        {
            int i = (int)s;
            if (presets[i] == null && Font != null) presets[i] = Resources.Load<Material>(ResourceFolder + "/" + PresetName(s));
            return presets[i];
        }

        /// <summary>Material settings of each preset (the editor writes these into the preset assets).</summary>
        public static void ApplyPreset(Material m, UiTextStyle s)
        {
            m.DisableKeyword(ShaderUtilities.Keyword_Outline);
            m.DisableKeyword(ShaderUtilities.Keyword_Underlay);
            m.SetFloat(ShaderUtilities.ID_FaceDilate, 0f);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, 0f);
            if (s == UiTextStyle.Body) return;
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.05f, 0.05f, 0.2f, s == UiTextStyle.Title ? 0.55f : 0.35f));
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, s == UiTextStyle.Title ? -0.9f : -0.65f);
            m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.15f);
            m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.1f);
            if (s == UiTextStyle.Title)
            {
                m.EnableKeyword(ShaderUtilities.Keyword_Outline);
                m.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.13f, 0.14f, 0.32f, 1f));
                m.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.18f);
                m.SetFloat(ShaderUtilities.ID_FaceDilate, 0.12f);
            }
        }
    }
}
