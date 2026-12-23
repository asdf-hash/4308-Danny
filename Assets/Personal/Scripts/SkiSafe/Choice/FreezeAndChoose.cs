using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// A freeze-and-choose moment: slows time (tier scale), glows the relevant world items, asks the question
    /// (instructor or speech), and shows 2 or 4 big icon options from a <see cref="ChoiceRound"/>. A wrong pick
    /// greys that option and the instructor explains, then the kid tries again; the right pick closes the panel,
    /// restores time and calls back with the finished round (feed it to a <see cref="StarTally"/>).
    /// </summary>
    public class FreezeAndChoose : MonoBehaviour
    {
        const string Area = "freeze";

        public static FreezeAndChoose Active { get; private set; }

        /// <summary>Raised for every judged pick (right or wrong), e.g. for Pip's cheer/sad.</summary>
        public static event Action<ChoiceOption, ChoiceResult> Picked;

        ChoiceRound round;
        Action<ChoiceRound> onDone;
        Transform[] highlights;
        float prevTimeScale = 1;
        readonly Dictionary<string, Button> buttons = new Dictionary<string, Button>();
        bool busy;
        readonly StrongHint hint = new StrongHint();

        /// <summary>Optional world thing the instructor points at with the strong hint (after 2 wrong picks).</summary>
        public Transform HintTarget { get; set; }

        public ChoiceRound Round => round;

        public static FreezeAndChoose Show(ChoiceRound round, string questionKey, Transform[] highlights, Action<ChoiceRound> onDone)
        {
            if (Active != null) Active.Close(false);
            var canvas = UiKit.Canvas("[SkiSafe Freeze]", 30);
            var f = canvas.gameObject.AddComponent<FreezeAndChoose>();
            f.Open(round, questionKey, highlights, onDone);
            return f;
        }

        void Open(ChoiceRound r, string questionKey, Transform[] hl, Action<ChoiceRound> done)
        {
            Active = this;
            round = r;
            onDone = done;
            highlights = hl;
            prevTimeScale = Time.timeScale;
            Time.timeScale = AgeTierRules.FreezeTimeScale(ActiveProfile.Tier);
            Build(questionKey);
            Log.State(Area, "off", "open " + round.Options.Count + " options, right=" + round.Right.id);
            DebugInfo.Set(Area + ".choices", string.Join(",", round.Options.ConvertAll(o => o.id)));

            if (!string.IsNullOrEmpty(questionKey))
            {
                if (Instructor.Current != null) Instructor.Current.Say(questionKey);
                else Speech.SayKey(questionKey);
            }
            StartCoroutine(OfferAfterTalk());
        }

        /// <summary>The options appear (and take picks) only once the instructor has finished talking.</summary>
        IEnumerator OfferAfterTalk()
        {
            busy = true;
            options.alpha = 0f;
            options.blocksRaycasts = false;
            for (float t = 0; t < MaxTalkWait && (Instructor.Current != null ? Instructor.Current.IsTalking : Speech.IsSpeaking); t += Time.unscaledDeltaTime) yield return null;
            if (highlights != null) foreach (var h in highlights) Glow.On(h);
            options.blocksRaycasts = true;
            busy = false;
            Log.Info(Area, "options shown");
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.2f) { options.alpha = t; yield return null; }
            options.alpha = 1f;
        }

        const float MaxTalkWait = 30f;
        CanvasGroup options;

        /// <summary>The options are on screen and can be picked (not waiting for the instructor).</summary>
        public bool Ready => !busy;

        void Build(string questionKey)
        {
            bool textOn = ActiveProfile.TextOn;
            int n = round.Options.Count;
            // question across the top, clear of the MAP / Grown-ups corner (top-left, 240 units wide) and the notch
            var safe = UiKit.SafeRoot(transform);
            var card = UiKit.Rect(safe, "Question", new Vector2(0f, 0.82f), new Vector2(1f, 1f), new Vector2(270, 0), new Vector2(-30, -20));
            UiKit.Panel(card, UiTheme.Orange, new Color(1f, 0.94f, 0.70f));   // yellow speech card
            var q = UiKit.Text(card, questionKey != null ? Loc.Get(questionKey) : "", 60, UiKit.Ink);
            q.rectTransform.offsetMin = new Vector2(30, 10);
            q.rectTransform.offsetMax = new Vector2(-30, -10);
            card.gameObject.SetActive(textOn && questionKey != null);

            // big square options between the subtitle bar and the question; UiTiles picks one row or 2×2 by space
            var area = UiKit.Rect(safe, "Options", new Vector2(0.03f, 0.15f), new Vector2(0.97f, 0.8f));
            options = area.gameObject.AddComponent<CanvasGroup>();
            var tiles = area.gameObject.AddComponent<UiTiles>();
            tiles.MaxSize = n <= 2 ? 420 : 380;
            for (int i = 0; i < n; i++)
            {
                var o = round.Options[i];
                var rt = UiKit.Box(area, "Option " + o.id, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360, 360));
                var b = UiKit.Button(rt, UiKit.Neutral, null, 0, () => OnPick(o));
                b.GetComponent<UiPress>().Squash = false;   // tiles have their own cue/right/wrong motion
                var icon = UiKit.Rect(rt, "Icon", new Vector2(0.1f, textOn ? 0.24f : 0.1f), new Vector2(0.9f, 0.9f));
                if (o.icon != null) UiKit.Image(icon, Color.white, o.icon);
                else UiKit.Text(icon, o.id, 60, UiKit.Ink);
                if (textOn && o.labelKey != null)
                {
                    var lab = UiKit.Rect(rt, "Label", new Vector2(0.05f, 0.03f), new Vector2(0.95f, 0.24f));
                    UiKit.Text(lab, Loc.Get(o.labelKey), 36, UiKit.Ink);   // capped so one-line and two-line labels look alike
                }
                buttons[o.id] = b;
            }
        }

        /// <summary>Picks an option by id, as if tapped (tests, keyboard). False if unknown or busy.</summary>
        public bool Pick(string id)
        {
            var o = round.Options.Find(x => x.id == id);
            if (o == null || busy) return false;
            OnPick(o);
            return true;
        }

        /// <summary>Helping glow on one option (e.g. the right one after a wrong pick): gold tint + gentle pulse.</summary>
        public void Cue(string id)
        {
            if (!buttons.TryGetValue(id, out var b) || cued == b) return;
            cued = b;
            UiKit.Recolor(b, UiTheme.Yellow);
            StartCoroutine(Pulse(b));
            Log.Info(Area, "cue " + id);
        }

        Button cued;

        IEnumerator Pulse(Button b)
        {
            for (float t = 0; cued == b && b != null; t += Time.unscaledDeltaTime)
            {
                if (!busy) b.transform.localScale = Vector3.one * (1 + Mathf.Sin(t * 5f) * 0.05f);
                yield return null;
            }
        }

        void OnPick(ChoiceOption o)
        {
            if (busy) return;
            var res = round.Pick(o.id);
            if (res == ChoiceResult.Ignored) return;
            Log.Info(Area, "pick " + o.id + " -> " + res);
            Picked?.Invoke(o, res);
            if (buttons[o.id] == cued) cued = null;   // stop the helping pulse on the picked tile
            if (res == ChoiceResult.Right) StartCoroutine(RightThenClose(buttons[o.id]));
            else StartCoroutine(Wrong(o, buttons[o.id]));
        }

        IEnumerator RightThenClose(Button b)
        {
            busy = true;
            UiKit.Recolor(b, UiKit.Green);
            for (float t = 0; t < 0.9f; t += Time.unscaledDeltaTime)
            {
                b.transform.localScale = Vector3.one * (1 + Mathf.Sin(t / 0.9f * Mathf.PI) * 0.15f);
                yield return null;
            }
            Close(true);
        }

        IEnumerator Wrong(ChoiceOption o, Button b)
        {
            busy = true;
            UiKit.Recolor(b, UiKit.Red);
            Vector3 home = b.transform.localPosition;
            for (float t = 0; t < 0.45f; t += Time.unscaledDeltaTime)
            {
                b.transform.localPosition = home + Vector3.right * Mathf.Sin(t * 50f) * 18f * (1 - t / 0.45f);
                yield return null;
            }
            b.transform.localPosition = home;
            b.interactable = false;
            UiKit.Recolor(b, UiKit.Grey);

            bool waiting = true;
            if (Instructor.Current != null && o.explainKey != null)
                Instructor.Current.Explain(o.explainKey, () => waiting = false);
            else
            {
                if (o.explainKey != null) Speech.SayKey(o.explainKey);
                yield return new WaitForSecondsRealtime(0.6f);
                waiting = false;
            }
            while (waiting) yield return null;
            // 2nd wrong pick: hint really hard at the right one (shared rule, StrongHint)
            if (hint.RecordWrong()) GiveStrongHint();
            busy = false;
        }

        /// <summary>The right tile glows and pulses, the instructor says the hint line (and points at <see cref="HintTarget"/>).</summary>
        void GiveStrongHint()
        {
            Cue(round.Right.id);
            if (HintTarget != null) StrongHint.Give(HintTarget);
            else
            {
                if (Instructor.Current != null) Instructor.Current.Say(StrongHint.LineKey);
                else Speech.SayKey(StrongHint.LineKey);
                StrongHint.Raise(round.Right.id);
            }
        }

        /// <summary>Closes the panel and restores time. completed = the round was answered.</summary>
        public void Close(bool completed)
        {
            if (Active == this) Active = null;
            Time.timeScale = prevTimeScale;
            if (highlights != null) foreach (var h in highlights) Glow.Off(h);
            Log.State(Area, "open", completed ? "done (" + (round.RightFirstTry ? "first try" : round.WrongPicks + " wrong") + ")" : "cancelled");
            Destroy(gameObject);
            if (completed) onDone?.Invoke(round);
        }
    }
}
