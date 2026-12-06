using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 4 UI, code-built with <see cref="UiKit"/> (same layout as lesson 3's <see cref="LiftUi"/>): title card
    /// (title, three tips, hint, START), results card (heading, stars, "remember" line, TRY AGAIN / MAP), both
    /// fixed-size cards at the bottom scaled to fit (<see cref="UiFit"/>), and the big STAND! button at the bottom
    /// right (icon; label hidden when text is off; pulses while cued).
    /// </summary>
    public class LiftOffUi
    {
        public System.Action OnStart, OnRetry, OnMap, OnStand;

        readonly RectTransform titleCard, resultCard, actionBox, actionButton;
        readonly TMP_Text title, hint, resultHead, remember, startLabel, retryLabel, mapLabel, rememberHead, actionLabel;
        readonly TMP_Text[] tips = new TMP_Text[3];
        readonly StarsDisplay stars;
        readonly Image actionIcon;
        bool standShown, pulse;

        public bool StandShown => standShown;

        public LiftOffUi()
        {
            var canvas = UiKit.Canvas("Lift Off UI", 20);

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

            // STAND button: bottom right inside the safe area, 520 × 210 design units, scaled down to fit
            var safe = UiKit.SafeRoot(canvas.transform);
            actionBox = UiKit.Box(safe, "Stand Button", new Vector2(1f, 0f), Vector2.zero, new Vector2(520, 210));
            actionBox.pivot = new Vector2(1f, 0f);
            actionBox.anchoredPosition = new Vector2(-30, 30);
            UiKit.Fit(actionBox, 16f, 0.3f).UseSafeArea = false;   // already inside the safe root
            actionButton = UiKit.Fill(actionBox, "Button");        // child, so the pulse doesn't fight UiFit's scale
            UiKit.Button(actionButton, UiKit.Green, null, 0, () => { if (standShown) OnStand?.Invoke(); });
            var iconRt = UiKit.Rect(actionButton, "Icon", new Vector2(0.03f, 0.08f), new Vector2(0.36f, 0.92f));
            actionIcon = UiKit.Image(iconRt, Color.white);
            actionIcon.preserveAspect = true;
            actionIcon.sprite = LiftOffIcons.For(LiftOffIcons.StandIcon);
            var labelRt = UiKit.Rect(actionButton, "Label", new Vector2(0.38f, 0.06f), new Vector2(0.97f, 0.94f));
            actionLabel = UiKit.Text(labelRt, "", 52, Color.white);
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
            ShowStand(false);
        }

        /// <summary>Shows / hides the STAND! button. Pulse = the instructor is pointing it out.</summary>
        public void ShowStand(bool on, bool pulsing = false)
        {
            standShown = on;
            pulse = pulsing;
            actionBox.gameObject.SetActive(on);
            actionButton.localScale = Vector3.one;
            if (on) RefreshStand();
        }

        public void SetPulse(bool on) { pulse = on; if (!on) actionButton.localScale = Vector3.one; }

        void RefreshStand()
        {
            bool text = ActiveProfile.TextOn;
            actionLabel.gameObject.SetActive(text);
            actionLabel.text = Loc.Get("lift_off.btn.stand");
            var irt = actionIcon.rectTransform;   // text off: the icon fills the button
            irt.anchorMin = text ? new Vector2(0.03f, 0.08f) : new Vector2(0.2f, 0.06f);
            irt.anchorMax = text ? new Vector2(0.36f, 0.92f) : new Vector2(0.8f, 0.94f);
        }

        public void Tick()
        {
            if (!pulse || !standShown) return;
            float s = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.06f;
            actionButton.localScale = new Vector3(s, s, 1f);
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
            if (standShown) RefreshStand();
            if (titleCard.gameObject.activeSelf) ShowTitle();
        }

        public void ShowResults(int starCount, string rememberText, bool animate)
        {
            HideAll();
            resultHead.text = Loc.Get("lift_off.result." + starCount);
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
