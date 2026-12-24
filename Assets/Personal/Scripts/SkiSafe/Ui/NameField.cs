using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>One-line name box (TMP, so accented letters show in the UI font). See <see cref="ProfileName"/>.</summary>
    public static class NameField
    {
        public static TMP_InputField Make(RectTransform rt, string hint)
        {
            rt.gameObject.SetActive(false);   // the input field wants its text parts before it enables
            var back = UiKit.Image(rt, Color.white, UiSprites.Card(UiKit.Grey, Color.white), true);
            back.type = Image.Type.Sliced;
            var area = UiKit.Fill(rt, "Text Area");
            area.offsetMin = new Vector2(20, 6);
            area.offsetMax = new Vector2(-20, -6);
            area.gameObject.AddComponent<RectMask2D>();
            var placeholder = Line(area, "Hint", hint, new Color(UiKit.Ink.r, UiKit.Ink.g, UiKit.Ink.b, 0.5f));
            var text = Line(area, "Text", "", UiKit.Ink);
            var field = rt.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = back;
            field.textViewport = area;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.fontAsset = text.font;
            field.pointSize = text.fontSize;
            field.richText = false;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.characterLimit = ProfileName.MaxLength;
            field.onValidateInput = (_, __, c) => ProfileName.Allowed(c) ? c : '\0';
            rt.gameObject.SetActive(true);
            return field;
        }

        static TextMeshProUGUI Line(RectTransform area, string name, string content, Color color)
        {
            var t = UiKit.Fill(area, name).gameObject.AddComponent<TextMeshProUGUI>();
            t.font = UiText.Font;
            t.fontSize = 44;
            t.color = color;
            t.text = content;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.richText = false;
            t.raycastTarget = false;
            return t;
        }
    }
}
