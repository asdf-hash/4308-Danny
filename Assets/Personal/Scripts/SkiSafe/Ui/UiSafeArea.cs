using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Stretches a full-screen rect to <see cref="Screen.safeArea"/> (notch, rounded corners, home bar), so corner
    /// buttons parented under it stay tappable. Use <see cref="UiKit.SafeRoot"/>.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class UiSafeArea : MonoBehaviour
    {
        Rect last;
        int w, h;

        void LateUpdate()
        {
            if (Screen.safeArea == last && Screen.width == w && Screen.height == h) return;
            last = Screen.safeArea; w = Screen.width; h = Screen.height;
            if (w <= 0 || h <= 0) return;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(last.xMin / w, last.yMin / h);
            rt.anchorMax = new Vector2(last.xMax / w, last.yMax / h);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
