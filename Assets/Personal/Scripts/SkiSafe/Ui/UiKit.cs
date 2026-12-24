using TMPro;
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Small uGUI factory for the shared panels (subtitles, freeze-and-choose, parent gate, settings), all built in
    /// code. Canvases scale by the screen's short side (<see cref="UiScreenScaler"/>: 1080 units in either
    /// orientation); fixed-size cards use <see cref="Fit"/> so they never clip on a landscape phone or an iPad.
    /// Text is TMP (CJK subset fallback), auto-sizes and wraps (French is longer, Chinese shorter).
    /// </summary>
    public static partial class UiKit
    {
        // role colours, all from UiTheme (kept here because every screen already uses these names)
        public static Color Blue => UiTheme.Blue;
        public static Color Sky => UiTheme.Sky;
        public static Color Green => UiTheme.Green;
        public static Color Red => UiTheme.Red;
        public static Color Gold => UiTheme.Gold;
        public static Color Grey => UiTheme.Grey;
        public static Color Dim => UiTheme.Dim;
        /// <summary>Neutral button face (cream, ink label): Cancel, Close, unselected choices.</summary>
        public static Color Neutral => UiTheme.Cream;
        public static Color Orange => UiTheme.Orange;
        public static Color Ink => UiTheme.Ink;

        static Font font;
        public static Font Font => font != null ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static Canvas Canvas(string name, int sortOrder)
        {
            EnsureEventSystem();
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = sortOrder;
            UiScreenScaler.Attach(go.GetComponent<CanvasScaler>());
            if (sortOrder == 12 || (sortOrder >= 50 && sortOrder < 1000)) MenuUp.Mark(c);   // main menu card, grown-up panels
            return c;
        }

        /// <summary>Scales a fixed-size panel down to fit the safe area (see <see cref="UiFit"/>).</summary>
        public static UiFit Fit(RectTransform rt, float margin = 24f, float maxHeightShare = 1f)
        {
            var f = rt.GetComponent<UiFit>() ?? rt.gameObject.AddComponent<UiFit>();
            f.Margin = margin;
            f.MaxHeightShare = maxHeightShare;
            return f;
        }

        /// <summary>Full-screen child that follows <see cref="Screen.safeArea"/>; parent corner buttons to it.</summary>
        public static RectTransform SafeRoot(Transform canvas)
        {
            var rt = Fill(canvas, "Safe Area");
            rt.gameObject.AddComponent<UiSafeArea>();
            return rt;
        }

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            UnityEngine.Object.DontDestroyOnLoad(es);
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin = default, Vector2 offsetMax = default)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        public static RectTransform Fill(Transform parent, string name) => Rect(parent, name, Vector2.zero, Vector2.one);

        /// <summary>Fixed-size box centred on an anchor point.</summary>
        public static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rt = Rect(parent, name, anchor, anchor);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Image(RectTransform rt, Color c, Sprite s = null, bool raycast = false)
        {
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = s ?? UiSprites.Rounded;
            im.type = s == null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            im.preserveAspect = s != null;
            im.color = c;
            im.raycastTarget = raycast;
            return im;
        }

        /// <summary>A dimmed full-screen blocker that eats clicks behind a panel.</summary>
        public static RectTransform Blocker(Transform parent)
        {
            var rt = Fill(parent, "Blocker");
            var im = rt.gameObject.AddComponent<Image>();
            im.color = Dim;
            im.raycastTarget = true;
            return rt;
        }

        /// <summary>TextMesh Pro label filling the parent (Chinese via the CJK fallback, see <see cref="UiText"/>).</summary>
        public static TMP_Text Text(Transform parent, string content, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var rt = Fill(parent, "Text");
            return UiText.Make(rt.gameObject, content, size, color, align);
        }

        /// <summary>Legacy uGUI Text, only for the legacy InputField (save code: ASCII only).</summary>
        public static Text LegacyText(Transform parent, string content, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var rt = Fill(parent, "Text");
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = content;
            t.color = color;
            t.alignment = align;
            t.fontSize = size;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>
        /// Chunky glossy button (<see cref="UiSprites.Button"/> in <paramref name="color"/>) with a label (null for
        /// icon-only) and an optional icon on the left; squashes and clicks when pressed (<see cref="UiPress"/>).
        /// White labels on dark faces, ink on light ones; <see cref="Color.white"/> asks for a plain cream face.
        /// The label is the button's first TMP_Text child (lesson UIs find it with GetComponentInChildren).
        /// </summary>
        public static Button Button(RectTransform rt, Color color, string label, int fontSize, Action onClick, UiIcon icon = UiIcon.None)
        {
            if (color == Color.white) color = Neutral;
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = true;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = Color.white;
            cb.selectedColor = Color.white;
            cb.pressedColor = new Color(0.9f, 0.9f, 0.9f);
            cb.disabledColor = new Color(0.78f, 0.78f, 0.8f, 0.55f);
            cb.fadeDuration = 0.06f;
            b.colors = cb;
            UiGloss.Apply(img, UiGlossKind.Button, color);
            UiPress.Add(rt.gameObject);
            if (onClick != null) b.onClick.AddListener(() => onClick());
            TMP_Text t = null;
            if (label != null)
            {
                t = Text(rt, label, fontSize, UiTheme.LabelOn(color));
                t.name = "Label";
                UiText.Style(t, UiTextStyle.Button);
            }
            if (icon != UiIcon.None || label != null) UiButtonContent.Attach(rt, t, icon, UiTheme.LabelOn(color), false);
            return b;
        }

        /// <summary>Vertical stack: children placed top to bottom with fixed heights.</summary>
        public static VerticalLayoutGroup Column(RectTransform rt, float spacing, int pad)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(pad, pad, pad, pad);
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public static RectTransform Row(Transform parent, string name, float height)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = height;
            return rt;
        }

        /// <summary>Splits a row horizontally into n equal cells with a gap.</summary>
        public static RectTransform Cell(RectTransform row, int index, int count, float gap = 14)
        {
            float w = 1f / count;
            return Rect(row, "Cell" + index, new Vector2(w * index, 0), new Vector2(w * (index + 1), 1),
                new Vector2(index == 0 ? 0 : gap * 0.5f, 0), new Vector2(index == count - 1 ? 0 : -gap * 0.5f, 0));
        }
    }
}
