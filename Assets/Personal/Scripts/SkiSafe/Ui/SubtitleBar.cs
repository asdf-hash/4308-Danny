using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Subtitle line at the bottom of the screen, fed by <see cref="Speech.Subtitle"/>. Shown when the active
    /// profile has text on, and always when the line was not voiced (no voice for the language).
    /// Created once by the instructor (<see cref="Ensure"/>), survives scene loads.
    /// </summary>
    public class SubtitleBar : MonoBehaviour
    {
        const float MinSeconds = 2.2f;
        const float SecondsPerChar = 0.07f;

        public static SubtitleBar Instance { get; private set; }

        RectTransform box;
        TMP_Text text;
        CanvasGroup group;
        float hideAt;

        public static SubtitleBar Ensure()
        {
            if (Instance != null) return Instance;
            var canvas = UiKit.Canvas("[SkiSafe Subtitles]", 5);   // below every lesson UI (10+), so buttons and cards draw over it
            DontDestroyOnLoad(canvas.gameObject);
            return canvas.gameObject.AddComponent<SubtitleBar>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            box = UiKit.Rect(transform, "Subtitle", new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.13f));
            UiKit.Panel(box, UiTheme.Blue, UiTheme.Paper).raycastTarget = false;
            text = UiKit.Text(box, "", 54, UiTheme.Ink);
            text.rectTransform.offsetMin = new Vector2(30, 14);
            text.rectTransform.offsetMax = new Vector2(-30, -14);
            group = box.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.alpha = 0;
            Speech.Subtitle += OnSubtitle;
        }

        void OnDestroy()
        {
            Speech.Subtitle -= OnSubtitle;
            if (Instance == this) Instance = null;
        }

        void OnSubtitle(string line, bool voiced)
        {
            if (!ShouldShow(ActiveProfile.TextOn, voiced)) return;
            text.text = line;
            hideAt = GameClock.Time + Mathf.Max(MinSeconds, line.Length * SecondsPerChar);
        }

        /// <summary>The subtitle contract from 1a: text on, or no voice was used.</summary>
        public static bool ShouldShow(bool textOn, bool voiced) => textOn || !voiced;

        public void Hide() => hideAt = 0;

        void Update()
        {
            bool show = GameClock.Time < hideAt || (group.alpha > 0 && Speech.IsSpeaking && hideAt > 0);
            // no captions over a menu (they come back if the line is still going when it closes)
            group.alpha = MenuUp.Any ? 0 : Mathf.MoveTowards(group.alpha, show ? 1 : 0, GameClock.DeltaTime * 5f);
        }
    }
}
