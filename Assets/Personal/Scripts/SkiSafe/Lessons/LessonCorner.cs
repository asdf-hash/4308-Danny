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
            var map = UiKit.Box(safe, "Map", new Vector2(0, 1), new Vector2(130, -70), new Vector2(220, 100));
            LocLabel.Bind(UiKit.Button(map, UiKit.Blue, Loc.Get("ui.map"), 40, () => toMap?.Invoke()).GetComponentInChildren<TMP_Text>(), "ui.map");
            var grown = UiKit.Box(safe, "GrownUps", new Vector2(0, 1), new Vector2(130, -180), new Vector2(220, 80));
            LocLabel.Bind(UiKit.Button(grown, UiKit.Grey, Loc.Get("ui.grownups"), 28, SettingsPanel.OpenWithGate).GetComponentInChildren<TMP_Text>(), "ui.grownups");
            return c;
        }
    }
}
