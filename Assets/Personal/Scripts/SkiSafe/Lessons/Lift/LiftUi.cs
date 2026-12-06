using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 3 UI, code-built with <see cref="UiKit"/>: title card (title, three tips, hint, START), results card
    /// (heading, stars, "remember" line, TRY AGAIN / MAP), both fixed-size cards at the bottom scaled to fit
    /// (<see cref="UiFit"/>), and one big action button at the bottom right (SIT!, or Big's "BAR COMING
    /// DOWN!" speech bubble) with an icon, its label hidden when text is off, pulsing while cued.
    /// </summary>
    public class LiftUi
    {
        public enum Action { None, Warn }

        public System.Action OnStart, OnRetry, OnMap;
        public System.Action<Action> OnAction;

        readonly RectTransform titleCard, resultCard, actionBox, actionButton;
        readonly TMP_Text title, hint, resultHead, remember, startLabel, retryLabel, mapLabel, rememberHead, actionLabel;
        readonly TMP_Text[] tips = new TMP_Text[3];
        readonly StarsDisplay stars;
        readonly Image actionIcon, actionBg;
        Action shown;
        bool pulse;

        public Action Shown => shown;

        public LiftUi()
        {
            var canvas = UiKit.Canvas("Lift UI", 20);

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

            // action button: bottom right inside the safe area, 520 × 210 design units, scaled down to fit
            var safe = UiKit.SafeRoot(canvas.transform);
            actionBox = UiKit.Box(safe, "Action Button", new Vector2(1f, 0f), Vector2.zero, new Vector2(520, 210));
            actionBox.pivot = new Vector2(1f, 0f);
            // above the subtitle bar (bottom 2–13% of the screen), so it never covers the instructor's lines
            actionBox.anchorMin = actionBox.anchorMax = new Vector2(1f, 0.14f);
            actionBox.anchoredPosition = new Vector2(-30, 10);
            UiKit.Fit(actionBox, 16f, 0.3f).UseSafeArea = false;   // already inside the safe root
            // the button is a child so its pulse scale doesn't fight UiFit's scale on the box
            actionButton = UiKit.Fill(actionBox, "Button");
            UiKit.Button(actionButton, UiKit.Blue, null, 0, () => { var a = shown; if (a != Action.None) OnAction?.Invoke(a); });
            actionBg = actionButton.GetComponent<Image>();
            var iconRt = UiKit.Rect(actionButton, "Icon", new Vector2(0.03f, 0.08f), new Vector2(0.36f, 0.92f));
            actionIcon = UiKit.Image(iconRt, Color.white);
            actionIcon.preserveAspect = true;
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
            ShowAction(Action.None);
        }

        /// <summary>Shows one action button (None hides it). Pulse = the instructor is pointing it out.</summary>
        public void ShowAction(Action a, bool pulsing = false)
        {
            shown = a;
            pulse = pulsing;
            actionBox.gameObject.SetActive(a != Action.None);
            actionButton.localScale = Vector3.one;
            if (a == Action.None) return;
            RefreshAction();
        }

        public void SetPulse(bool on) { pulse = on; if (!on) actionButton.localScale = Vector3.one; }

        void RefreshAction()
        {
            string key = "lift_on.btn.warn";
            string icon = LiftIcons.WarnIcon;
            actionBg.color = new Color(0.94f, 0.48f, 0.16f);
            actionIcon.sprite = LiftIcons.For(icon);
            bool text = ActiveProfile.TextOn;
            actionLabel.gameObject.SetActive(text);
            actionLabel.text = Loc.Get(key);
            // text off: the icon fills the button
            var irt = actionIcon.rectTransform;
            irt.anchorMin = text ? new Vector2(0.03f, 0.08f) : new Vector2(0.2f, 0.06f);
            irt.anchorMax = text ? new Vector2(0.36f, 0.92f) : new Vector2(0.8f, 0.94f);
        }

        public void Tick()
        {
            if (!pulse || shown == Action.None) return;
            float s = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.06f;
            actionButton.localScale = new Vector3(s, s, 1f);
        }

        public void ShowTitle()
        {
            HideAll();
            bool little = ActiveProfile.Tier == AgeTier.Little;
            title.text = Loc.Get("lift_on.title");
            for (int i = 0; i < tips.Length; i++) tips[i].text = "• " + Loc.Get("lift_on.tip." + (i + 1) + (i == 0 ? (little ? ".little" : ".big") : ""));
            hint.text = Loc.Get(little ? "lift_on.hint.little" : "lift_on.hint");
            startLabel.text = Loc.Get("ui.start");
            titleCard.gameObject.SetActive(true);
        }

        /// <summary>Re-applies texts after a language change (action label too).</summary>
        public void RefreshLanguage()
        {
            if (shown != Action.None) RefreshAction();
            if (titleCard.gameObject.activeSelf) ShowTitle();
        }

        public void ShowResults(int starCount, string rememberText, bool animate)
        {
            HideAll();
            resultHead.text = Loc.Get("lift_on.result." + starCount);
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
