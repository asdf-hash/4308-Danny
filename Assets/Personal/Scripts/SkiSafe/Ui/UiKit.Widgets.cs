using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>Casual-game widgets on top of the glossy sprites: cards with a title tab, round icon buttons, pills, stars.</summary>
    public static partial class UiKit
    {
        /// <summary>
        /// Turns <paramref name="rt"/> into a card panel: soft drop shadow + framed light body, both ignored by layout
        /// groups and drawn under whatever is added to <paramref name="rt"/> afterwards. Returns the body image.
        /// </summary>
        public static Image Panel(RectTransform rt, Color? frame = null, Color? fill = null)
        {
            var shadow = Fill(rt, "Shadow");
            float pad = UiTheme.ShadowBlur;
            shadow.offsetMin = new Vector2(-pad, -pad) + UiTheme.ShadowOffset;
            shadow.offsetMax = new Vector2(pad, pad) + UiTheme.ShadowOffset;
            var si = shadow.gameObject.AddComponent<Image>();
            si.sprite = UiSprites.Shadow;
            si.type = UnityEngine.UI.Image.Type.Sliced;
            si.color = new Color(0, 0, 0, UiTheme.ShadowAlpha);
            si.raycastTarget = false;
            shadow.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            var body = Fill(rt, "Body");
            var bi = body.gameObject.AddComponent<Image>();
            bi.sprite = UiSprites.Card(frame ?? UiTheme.Sky, fill ?? UiTheme.Paper);
            bi.type = UnityEngine.UI.Image.Type.Sliced;
            bi.raycastTarget = true;       // cards eat taps meant for what's behind
            body.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return bi;
        }

        /// <summary>Recolours a card made by <see cref="Panel"/> (e.g. a tile's right/wrong state).</summary>
        public static void RecolorPanel(RectTransform rt, Color frame, Color? fill = null)
        {
            var body = rt.Find("Body");
            var bi = body != null ? body.GetComponent<Image>() : null;
            if (bi != null) bi.sprite = UiSprites.Card(frame, fill ?? UiTheme.Paper);
        }

        /// <summary>Glossy title ribbon at the card's top, fully inside it (cards are pinned to the screen, an overhang clips).</summary>
        public static TMP_Text TitleTab(RectTransform card, string text, Color color, float width = 560, float height = 110)
        {
            var tab = Rect(card, "Title Tab", new Vector2(0.5f, 1), new Vector2(0.5f, 1));
            tab.pivot = new Vector2(0.5f, 0.5f);
            tab.anchoredPosition = new Vector2(0, -(height * 0.5f + 14));   // inside the card: UiFit pins cards to the screen, an overhang would clip
            tab.sizeDelta = new Vector2(width, height);
            tab.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var img = tab.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            UiGloss.Apply(img, UiGlossKind.Button, color);
            var t = Text(tab, text, (int)(height * 0.52f), Color.white);
            t.name = "Label";
            t.rectTransform.offsetMin = new Vector2(28, UiTheme.Lip + 6);
            t.rectTransform.offsetMax = new Vector2(-28, -6);
            UiText.Style(t, UiTextStyle.Title);
            return t;
        }

        /// <summary>Round glossy icon button (close, settings, add...).</summary>
        public static Button IconButton(RectTransform rt, Color color, UiIcon icon, Action onClick)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = true;
            UiGloss.Apply(img, UiGlossKind.Disc, color);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.pressedColor = new Color(0.9f, 0.9f, 0.9f);
            cb.disabledColor = new Color(0.78f, 0.78f, 0.8f, 0.55f);
            b.colors = cb;
            UiPress.Add(rt.gameObject);
            if (onClick != null) b.onClick.AddListener(() => onClick());
            UiButtonContent.Attach(rt, null, icon, UiTheme.LabelOn(color), true);
            return b;
        }

        /// <summary>Swaps a glossy button's colour (keeps its shape); falls back to tinting other graphics.</summary>
        public static void Recolor(Selectable b, Color c)
        {
            if (b == null) return;
            var g = b.GetComponent<UiGloss>();
            if (g != null) g.Set(c);
            else if (b.targetGraphic != null) b.targetGraphic.color = c;
        }

        /// <summary>Rounded counter pill: icon on the left, bold number/text (e.g. total stars on the map).</summary>
        public static TMP_Text CounterPill(RectTransform rt, Sprite icon, string text, Color? fill = null)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = UiSprites.Card(UiTheme.Darken(fill ?? UiTheme.Purple, 0.85f), fill ?? UiTheme.Purple);
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.raycastTarget = false;
            var ic = Rect(rt, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f));
            ic.pivot = new Vector2(0.5f, 0.5f);
            ic.sizeDelta = new Vector2(rt.sizeDelta.y * 1.05f, rt.sizeDelta.y * 1.05f);
            ic.anchoredPosition = new Vector2(rt.sizeDelta.y * 0.35f, 2);
            var ii = ic.gameObject.AddComponent<Image>();
            ii.sprite = icon;
            ii.preserveAspect = true;
            ii.raycastTarget = false;
            var t = Text(rt, text, (int)(rt.sizeDelta.y * 0.6f), Color.white);
            t.rectTransform.offsetMin = new Vector2(rt.sizeDelta.y * 0.95f, 4);
            t.rectTransform.offsetMax = new Vector2(-20, -4);
            UiText.Style(t, UiTextStyle.Title);
            return t;
        }

        /// <summary>Applies the theme's text preset and returns the text (chainable).</summary>
        public static TMP_Text Styled(TMP_Text t, UiTextStyle style) => UiText.Style(t, style);
    }
}
