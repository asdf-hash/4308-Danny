using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>Three star icons, earned ones gold and popping in one by one. No numbers (plan).</summary>
    public class StarsDisplay : MonoBehaviour
    {
        readonly Image[] stars = new Image[StarRules.Max];

        /// <summary>Builds the row inside a parent rect (fills it).</summary>
        public static StarsDisplay Create(RectTransform parent)
        {
            var rt = UiKit.Fill(parent, "Stars");
            var d = rt.gameObject.AddComponent<StarsDisplay>();
            for (int i = 0; i < StarRules.Max; i++)
            {
                var cell = UiKit.Cell(rt, i, StarRules.Max, 10);
                d.stars[i] = UiKit.Image(cell, UiKit.Grey, UiSprites.Star);
            }
            return d;
        }

        public void Show(int count, bool animate = true)
        {
            StopAllCoroutines();
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].color = i < count && !animate ? UiKit.Gold : new Color(0.8f, 0.84f, 0.9f, 0.6f);
                stars[i].rectTransform.localScale = Vector3.one;
            }
            if (animate) StartCoroutine(PopIn(count));
        }

        IEnumerator PopIn(int count)
        {
            for (int i = 0; i < count && i < stars.Length; i++)
            {
                yield return new WaitForSecondsRealtime(0.35f);
                stars[i].color = UiKit.Gold;
                for (float t = 0; t < 1; t += Time.unscaledDeltaTime * 4f)
                {
                    float s = 1 + Mathf.Sin(t * Mathf.PI) * 0.45f;
                    stars[i].rectTransform.localScale = Vector3.one * s;
                    yield return null;
                }
                stars[i].rectTransform.localScale = Vector3.one;
            }
        }
    }
}
