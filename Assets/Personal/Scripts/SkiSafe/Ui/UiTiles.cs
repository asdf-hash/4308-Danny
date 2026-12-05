using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Lays its children out as equal square tiles, centred, choosing the column count (1 row, 2 × 2, …) that gives
    /// the biggest tiles in the current container size, capped at <see cref="MaxSize"/>. Re-runs when the container
    /// changes size (rotation). Used by the freeze-and-choose options.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class UiTiles : MonoBehaviour
    {
        public float MaxSize = 420f;
        public float Gap = 40f;
        Vector2 last;
        int lastCount = -1;

        void LateUpdate()
        {
            var rt = (RectTransform)transform;
            Vector2 box = rt.rect.size;
            int n = 0;
            for (int i = 0; i < transform.childCount; i++) if (transform.GetChild(i).gameObject.activeSelf) n++;
            if (box == last && n == lastCount) return;
            last = box; lastCount = n;
            Layout(rt, box, n);
        }

        /// <summary>Best tile size and columns for n tiles in a box (pure, for tests).</summary>
        public static float Best(Vector2 box, int n, float maxSize, float gap, out int cols)
        {
            cols = Mathf.Max(1, n);
            float best = 0;
            for (int c = 1; c <= Mathf.Max(1, n); c++)
            {
                int rows = (n + c - 1) / c;
                float s = Mathf.Min((box.x - gap * (c - 1)) / c, (box.y - gap * (rows - 1)) / rows, maxSize);
                if (s > best + 0.5f) { best = s; cols = c; }
            }
            return Mathf.Max(0, best);
        }

        void Layout(RectTransform rt, Vector2 box, int n)
        {
            if (n == 0) return;
            float size = Best(box, n, MaxSize, Gap, out int cols);
            int rows = (n + cols - 1) / cols;
            int k = 0;
            for (int i = 0; i < transform.childCount; i++)
            {
                var c = transform.GetChild(i) as RectTransform;
                if (c == null || !c.gameObject.activeSelf) continue;
                int cx = k % cols, cy = k / cols;
                int inRow = Mathf.Min(cols, n - cy * cols);   // centre a short last row
                c.anchorMin = c.anchorMax = new Vector2(0.5f, 0.5f);
                c.pivot = new Vector2(0.5f, 0.5f);
                c.sizeDelta = new Vector2(size, size);
                c.localScale = Vector3.one;
                c.anchoredPosition = new Vector2((cx - (inRow - 1) * 0.5f) * (size + Gap), ((rows - 1) * 0.5f - cy) * (size + Gap));
                k++;
            }
        }
    }
}
