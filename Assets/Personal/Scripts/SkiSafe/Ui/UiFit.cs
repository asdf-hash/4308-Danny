using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Scales a fixed-size panel (e.g. a 900 × 1500 keypad card) down, never up, so it fits inside the screen's safe
    /// area with a margin, around its pivot, and keeps its centre inside the safe area. Re-checked when the screen
    /// size changes (rotation, window resize). Use <see cref="UiKit.Fit"/>.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class UiFit : MonoBehaviour
    {
        /// <summary>Canvas units kept free around the panel.</summary>
        public float Margin = 24f;
        /// <summary>Largest share of the canvas height the panel may take (e.g. a bottom card under a 3D shot).</summary>
        public float MaxHeightShare = 1f;
        /// <summary>Off when the panel already sits inside a safe-area rect (don't inset twice).</summary>
        public bool UseSafeArea = true;

        RectTransform rt, canvasRt;
        Vector2 basePos;
        Vector2 lastCanvas;
        Rect lastSafe;

        void Awake()
        {
            rt = (RectTransform)transform;
            basePos = rt.anchoredPosition;
        }

        void LateUpdate()
        {
            if (canvasRt == null)
            {
                var c = GetComponentInParent<Canvas>();
                if (c == null) return;
                canvasRt = UseSafeArea ? (RectTransform)c.rootCanvas.transform : (RectTransform)rt.parent;
            }
            Vector2 cs = canvasRt.rect.size;
            if (cs == lastCanvas && Screen.safeArea == lastSafe) return;
            lastCanvas = cs; lastSafe = Screen.safeArea;
            if (cs.x <= 0 || cs.y <= 0 || Screen.width <= 0 || Screen.height <= 0) return;

            // safe area in canvas units
            Rect sa = UseSafeArea ? Screen.safeArea : new Rect(0, 0, Screen.width, Screen.height);
            float kx = cs.x / Screen.width, ky = cs.y / Screen.height;
            float left = sa.xMin * kx, right = (Screen.width - sa.xMax) * kx;
            float bottom = sa.yMin * ky, top = (Screen.height - sa.yMax) * ky;
            float availW = cs.x - left - right - 2 * Margin;
            float availH = Mathf.Min(cs.y - top - bottom - 2 * Margin, cs.y * MaxHeightShare);

            Vector2 size = rt.rect.size;
            float s = 1f;
            if (size.x > 0) s = Mathf.Min(s, availW / size.x);
            if (size.y > 0) s = Mathf.Min(s, availH / size.y);
            s = Mathf.Max(0.2f, s);
            rt.localScale = new Vector3(s, s, 1);
            // nudge away from notches / home bar: shift by half the inset difference (centred panels) or the inset (edge panels)
            float dx = rt.anchorMin.x <= 0.01f ? left : rt.anchorMax.x >= 0.99f ? -right : (left - right) * 0.5f;
            float dy = rt.anchorMin.y <= 0.01f ? bottom : rt.anchorMax.y >= 0.99f ? -top : (bottom - top) * 0.5f;
            rt.anchoredPosition = basePos * s + new Vector2(dx, dy);
        }
    }
}
