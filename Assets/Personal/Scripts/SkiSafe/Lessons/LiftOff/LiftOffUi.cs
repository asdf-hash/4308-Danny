using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 4 UI, code-built with <see cref="UiKit"/> (same layout as lesson 3's <see cref="LiftUi"/>): title card
    /// (title, three tips, hint, START), results card (heading, stars, "remember" line, TRY AGAIN / MAP), both
    /// fixed-size cards at the bottom scaled to fit (<see cref="UiFit"/>). No action button: standing up is a tap
    /// on the glowing kid in the world (<see cref="LiftOffLesson"/>), so nothing covers the picture or the subtitles.
    /// </summary>
    public class LiftOffUi
    {
        public System.Action OnStart, OnRetry, OnMap;

        readonly RectTransform titleCard, resultCard;
        readonly TMP_Text title, hint, resultHead, remember, startLabel, retryLabel, mapLabel, rememberHead;
        readonly TMP_Text[] tips = new TMP_Text[3];
        readonly StarsDisplay stars;

        public LiftOffUi()
        {
            var canvas = UiKit.Canvas("Lift Off UI", 20);

            titleCard = Card(canvas.transform, "Title Card");
            UiKit.Panel(titleCard);
            title = UiKit.TitleTab(titleCard, "", UiKit.Blue, 760, 124);
            for (int i = 0; i < tips.Length; i++)
            {
                float top = 0.80f - i * 0.135f;
                tips[i] = Label(titleCard, new Vector2(0.07f, top - 0.13f), new Vector2(0.93f, top), 44, UiKit.Ink, TextAnchor.MiddleLeft);
            }
            hint = Label(titleCard, new Vector2(0.07f, 0.24f), new Vector2(0.93f, 0.39f), 38, UiTheme.InkSoft);
            var start = UiKit.Rect(titleCard, "Start", new Vector2(0.25f, 0.04f), new Vector2(0.75f, 0.21f));
            UiKit.Button(start, UiKit.Green, "", 60, () => OnStart?.Invoke(), UiIcon.Play);
            startLabel = start.GetComponentInChildren<TMP_Text>();

            resultCard = Card(canvas.transform, "Results Card");
            UiKit.Panel(resultCard);
            resultHead = UiKit.TitleTab(resultCard, "", UiKit.Green, 760, 124);
            var starRow = UiKit.Rect(resultCard, "Stars", new Vector2(0.22f, 0.60f), new Vector2(0.78f, 0.82f));
            stars = StarsDisplay.Create(starRow);
            rememberHead = Label(resultCard, new Vector2(0.07f, 0.50f), new Vector2(0.93f, 0.59f), 36, UiTheme.InkSoft);
            remember = Label(resultCard, new Vector2(0.07f, 0.24f), new Vector2(0.93f, 0.50f), 42, UiKit.Ink);
            var retry = UiKit.Rect(resultCard, "Retry", new Vector2(0.06f, 0.04f), new Vector2(0.48f, 0.20f));
            UiKit.Button(retry, UiKit.Blue, "", 48, () => OnRetry?.Invoke(), UiIcon.Retry);
            retryLabel = retry.GetComponentInChildren<TMP_Text>();
            var map = UiKit.Rect(resultCard, "Map", new Vector2(0.52f, 0.04f), new Vector2(0.94f, 0.20f));
            UiKit.Button(map, UiKit.Green, "", 48, () => OnMap?.Invoke(), UiIcon.Home);
            mapLabel = map.GetComponentInChildren<TMP_Text>();

            HideAll();
        }

        static RectTransform Card(Transform parent, string name)
        {
            var rt = UiKit.Box(parent, name, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1000, 840));
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0, 24);
            UiKit.Fit(rt, 16f, 0.62f);
            return rt;
        }

        static TMP_Text Label(RectTransform parent, Vector2 min, Vector2 max, int size, Color c, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var rt = UiKit.Rect(parent, "Label", min, max);
            return UiKit.Text(rt, "", size, c, align);
        }

        public void HideAll()
        {
            titleCard.gameObject.SetActive(false);
            resultCard.gameObject.SetActive(false);
        }

        public void ShowTitle()
        {
            HideAll();
            bool little = ActiveProfile.Tier == AgeTier.Little;
            title.text = Loc.Get("lift_off.title");
            for (int i = 0; i < tips.Length; i++) tips[i].text = "• " + Loc.Get("lift_off.tip." + (i + 1) + (i == 0 ? (little ? ".little" : ".big") : ""));
            hint.text = Loc.Get(little ? "lift_off.hint.little" : "lift_off.hint");
            startLabel.text = Loc.Get("ui.start");
            titleCard.gameObject.SetActive(true);
        }

        public void RefreshLanguage()
        {
            if (titleCard.gameObject.activeSelf) ShowTitle();
        }

        public void ShowResults(int starCount, string rememberText, bool animate)
        {
            HideAll();
            resultHead.text = Loc.Get("lift_off.result." + starCount);
            resultHead.transform.parent.GetComponent<UiGloss>().Set(starCount == 3 ? UiKit.Green : starCount == 2 ? UiKit.Blue : UiKit.Orange);
            rememberHead.text = Loc.Get("ui.remember");
            remember.text = rememberText;
            retryLabel.text = Loc.Get("ui.try_again");
            mapLabel.text = Loc.Get("ui.map");
            resultCard.gameObject.SetActive(true);
            stars.Show(starCount, animate);
        }
    }
}
