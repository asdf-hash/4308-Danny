using TMPro;
using System;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>Small top-left buttons in every lesson: back to the map, and grown-ups settings (behind the parent gate).</summary>
    public class LessonCorner : MonoBehaviour
    {
        public static LessonCorner Create(Action toMap)
        {
            var canvas = UiKit.Canvas("Lesson Corner", 40);
            var c = canvas.gameObject.AddComponent<LessonCorner>();
            var safe = UiKit.SafeRoot(canvas.transform);
            var map = UiKit.Box(safe, "Map", new Vector2(0, 1), new Vector2(136, -72), new Vector2(232, 104));
            LocLabel.Bind(UiKit.Button(map, UiKit.Blue, Loc.Get("ui.map"), 40, () => toMap?.Invoke(), UiIcon.Home).GetComponentInChildren<TMP_Text>(), "ui.map");
            var grown = UiKit.Box(safe, "GrownUps", new Vector2(0, 1), new Vector2(136, -186), new Vector2(232, 88));   // label shrinks to fit (single line)
            LocLabel.Bind(UiKit.Button(grown, UiKit.Neutral, Loc.Get("ui.grownups"), 28, SettingsPanel.OpenWithGate, UiIcon.Gear).GetComponentInChildren<TMP_Text>(), "ui.grownups");
            grown.GetComponentInChildren<TMP_Text>().textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            return c;
        }
    }
}
