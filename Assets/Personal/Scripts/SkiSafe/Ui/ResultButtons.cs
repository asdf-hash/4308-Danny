using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// The button row of a results card: TRY AGAIN, MAP and, when the next lesson is built, a green NEXT LESSON
    /// (the last lesson keeps two wide buttons, MAP green).
    /// </summary>
    public class ResultButtons
    {
        const float Bottom = 0.04f, Top = 0.20f;
        readonly RectTransform retry, map, next;

        public ResultButtons(RectTransform card, Action onRetry, Action onMap, Action onNext)
        {
            retry = Make(card, "Retry", UiKit.Blue, UiIcon.Retry, onRetry);
            map = Make(card, "Map", UiKit.Green, UiIcon.Home, onMap);
            next = Make(card, "Next Lesson", UiKit.Green, UiIcon.Next, onNext);
        }

        static RectTransform Make(RectTransform card, string name, Color c, UiIcon icon, Action click)
        {
            var rt = UiKit.Rect(card, name, new Vector2(0, Bottom), new Vector2(1, Top));
            UiKit.Button(rt, c, "", 48, () => click(), icon);
            return rt;
        }

        /// <summary>Texts in the current language and the two- or three-button layout.</summary>
        public void Show(bool hasNext)
        {
            Label(retry, "ui.try_again");
            Label(map, "ui.map");
            Label(next, "ui.next_lesson");
            next.gameObject.SetActive(hasNext);
            UiKit.Recolor(map.GetComponent<Button>(), hasNext ? UiKit.Blue : UiKit.Green);   // green = the way on
            Span(retry, hasNext ? 0.04f : 0.06f, hasNext ? 0.34f : 0.48f);
            Span(map, hasNext ? 0.36f : 0.52f, hasNext ? 0.59f : 0.94f);
            Span(next, 0.61f, 0.96f);
        }

        static void Label(RectTransform rt, string key) => rt.GetComponentInChildren<TMP_Text>(true).text = Loc.Get(key);

        static void Span(RectTransform rt, float from, float to)
        {
            rt.anchorMin = new Vector2(from, Bottom);
            rt.anchorMax = new Vector2(to, Top);
        }
    }
}
