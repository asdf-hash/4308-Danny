using System;
using TMPro;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 2 cards, code-built with <see cref="UiKit"/>: the title card (title, three tips, hint, START) and the
    /// results card (heading, stars without numbers, a "remember" line, TRY AGAIN / MAP). Both are fixed-size cards at the
    /// bottom, scaled to fit any screen (<see cref="UiFit"/>), so Pip stays visible above. Texts are set on every Show, so a language change just re-shows.
    /// </summary>
    public class FallingUi
    {
        public Action OnStart, OnRetry, OnMap;

        readonly RectTransform titleCard, resultCard;
        readonly TMP_Text title, hint, resultHead, remember, startLabel, retryLabel, mapLabel, rememberHead;
        readonly TMP_Text[] tips = new TMP_Text[3];
        readonly StarsDisplay stars;

        public FallingUi()
        {
            var canvas = UiKit.Canvas("Falling UI", 20);

            titleCard = Card(canvas.transform, "Title Card");
            UiKit.Image(titleCard, UiKit.Card);
            title = Label(titleCard, new Vector2(0.05f, 0.82f), new Vector2(0.95f, 0.97f), 76, UiKit.Blue);
            for (int i = 0; i < tips.Length; i++)
            {
                float top = 0.80f - i * 0.135f;
                tips[i] = Label(titleCard, new Vector2(0.07f, top - 0.13f), new Vector2(0.93f, top), 44, new Color(0.15f, 0.2f, 0.3f), TextAnchor.MiddleLeft);
            }
            hint = Label(titleCard, new Vector2(0.07f, 0.24f), new Vector2(0.93f, 0.39f), 38, new Color(0.35f, 0.42f, 0.55f));
            var start = UiKit.Rect(titleCard, "Start", new Vector2(0.25f, 0.04f), new Vector2(0.75f, 0.21f));
            UiKit.Button(start, UiKit.Green, "", 60, () => OnStart?.Invoke());
            startLabel = start.GetComponentInChildren<TMP_Text>();

            resultCard = Card(canvas.transform, "Results Card");
            UiKit.Image(resultCard, UiKit.Card);
            resultHead = Label(resultCard, new Vector2(0.05f, 0.83f), new Vector2(0.95f, 0.97f), 72, UiKit.Green);
            var starRow = UiKit.Rect(resultCard, "Stars", new Vector2(0.22f, 0.60f), new Vector2(0.78f, 0.82f));
            stars = StarsDisplay.Create(starRow);
            rememberHead = Label(resultCard, new Vector2(0.07f, 0.50f), new Vector2(0.93f, 0.59f), 36, new Color(0.35f, 0.42f, 0.55f));
            remember = Label(resultCard, new Vector2(0.07f, 0.24f), new Vector2(0.93f, 0.50f), 42, new Color(0.15f, 0.2f, 0.3f));
            var retry = UiKit.Rect(resultCard, "Retry", new Vector2(0.06f, 0.04f), new Vector2(0.48f, 0.20f));
            UiKit.Button(retry, UiKit.Blue, "", 48, () => OnRetry?.Invoke());
            retryLabel = retry.GetComponentInChildren<TMP_Text>();
            var map = UiKit.Rect(resultCard, "Map", new Vector2(0.52f, 0.04f), new Vector2(0.94f, 0.20f));
            UiKit.Button(map, UiKit.Green, "", 48, () => OnMap?.Invoke());
            mapLabel = map.GetComponentInChildren<TMP_Text>();
            HideAll();
        }

        /// <summary>Fixed 1000 × 840 card at the bottom centre, scaled down to fit (at most 62% of the height, so Pip shows above).</summary>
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
            title.text = Loc.Get("falling.title");
            for (int i = 0; i < tips.Length; i++) tips[i].text = "• " + Loc.Get("falling.tip." + (i + 1));
            hint.text = Loc.Get(little ? "falling.hint.little" : "falling.hint");
            startLabel.text = Loc.Get("ui.start");
            titleCard.gameObject.SetActive(true);
        }

        public void ShowResults(int starCount, string rememberText, bool animate)
        {
            HideAll();
            resultHead.text = Loc.Get("falling.result." + starCount);
            resultHead.color = starCount == 3 ? UiKit.Green : starCount == 2 ? UiKit.Sky : new Color(0.94f, 0.48f, 0.16f);
            rememberHead.text = Loc.Get("ui.remember");
            remember.text = rememberText;
            retryLabel.text = Loc.Get("ui.try_again");
            mapLabel.text = Loc.Get("ui.map");
            resultCard.gameObject.SetActive(true);
            stars.Show(starCount, animate);
        }
    }
}
