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
    public static class UiKit
    {
        public static readonly Color Blue = new Color(0.13f, 0.32f, 0.62f);
        public static readonly Color Sky = new Color(0.36f, 0.68f, 0.95f);
        public static readonly Color Green = new Color(0.2f, 0.72f, 0.33f);
        public static readonly Color Red = new Color(0.9f, 0.3f, 0.3f);
        public static readonly Color Gold = new Color(1f, 0.8f, 0.15f);
        public static readonly Color Grey = new Color(0.62f, 0.66f, 0.72f);
        public static readonly Color Card = new Color(1f, 1f, 1f, 0.96f);
        public static readonly Color Dim = new Color(0.05f, 0.08f, 0.15f, 0.6f);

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

        /// <summary>Rounded button with a text label (label may be null for icon buttons).</summary>
        public static Button Button(RectTransform rt, Color color, string label, int fontSize, Action onClick)
        {
            var img = Image(rt, color, null, true);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            cb.disabledColor = new Color(1f, 1f, 1f, 0.35f);
            b.colors = cb;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            if (label != null)
            {
                var t = Text(rt, label, fontSize, Color.white);
                t.rectTransform.offsetMin = new Vector2(16, 8);
                t.rectTransform.offsetMax = new Vector2(-16, -8);
            }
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
