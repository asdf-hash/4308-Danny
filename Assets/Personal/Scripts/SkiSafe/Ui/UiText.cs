using TMPro;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// TextMesh Pro text for all game UI and 3D labels. Uses the rounded theme font (<see cref="UiTheme.Font"/>,
    /// Fredoka, baked by LatinFontBaker), or TMP's default (LiberationSans SDF) when it is missing; Chinese comes from the Noto Sans SC subset, which the editor registers in TMP Settings'
    /// global fallback list (CjkFontSubsetter), so every TMP text picks it up, in the editor and on WebGL.
    /// Outlines use TMP's material outline (uGUI Outline components don't work on TMP meshes).
    /// </summary>
    public static class UiText
    {
        public static TMP_FontAsset Font => UiTheme.Font != null ? UiTheme.Font : TMP_Settings.defaultFontAsset;

        /// <summary>Applies a shared text preset (drop shadow, outline) when the theme font is in use.</summary>
        public static T Style<T>(T t, UiTextStyle style) where T : TMP_Text
        {
            if (t == null) return t;
            var m = UiTheme.Preset(style);
            if (m != null && t.font == UiTheme.Font) t.fontSharedMaterial = m;
            return t;
        }

        public static TextAlignmentOptions Align(TextAnchor a)
        {
            switch (a)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
                default: return TextAlignmentOptions.Center;
            }
        }

        /// <summary>
        /// Bold, wrapping, auto-sized UI text that fills its RectTransform (shrinks down to a third of
        /// <paramref name="size"/> when the line is long, e.g. French).
        /// </summary>
        public static TextMeshProUGUI Make(GameObject go, string content, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var t = go.AddComponent<TextMeshProUGUI>();
            if (Font != null) t.font = Font;
            t.fontStyle = FontStyles.Bold;
            t.text = content;
            t.color = color;
            t.alignment = Align(align);
            t.fontSize = size;
            t.enableAutoSizing = true;
            t.fontSizeMin = Mathf.Max(12, size / 3);
            t.fontSizeMax = size;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Truncate;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Outline around the letters (instanced material). Width is a share of the glyph (0–1).</summary>
        public static void Outline(TMP_Text t, Color color, float width = 0.2f)
        {
            if (t == null) return;
            t.outlineColor = color;
            t.outlineWidth = width;
        }

        /// <summary>
        /// World-space label (replaces TextMesh): centred, bold, no wrapping; <paramref name="height"/> is the
        /// cap height in the parent's local units.
        /// </summary>
        public static TextMeshPro World(Transform parent, string content, float height, Color color, Vector2 pivot)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshPro>();
            if (Font != null) t.font = Font;
            t.text = content;
            t.color = color;
            t.fontStyle = FontStyles.Bold;
            t.alignment = pivot.y > 0.75f ? TextAlignmentOptions.Top : TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = false;
            // TMP world text: fontSize 10 ≈ 1 unit em; a cap is ~0.7 em
            t.fontSize = height * 10f / 0.7f;
            t.rectTransform.pivot = pivot;
            t.rectTransform.sizeDelta = new Vector2(height * 12f, height * 1.6f);
            return t;
        }
    }
}
