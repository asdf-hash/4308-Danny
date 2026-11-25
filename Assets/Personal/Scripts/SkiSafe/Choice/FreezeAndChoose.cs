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
            if (highlights != null) foreach (var h in highlights) Glow.On(h);
            Build(questionKey);
            Log.State(Area, "off", "open " + round.Options.Count + " options, right=" + round.Right.id);
            DebugInfo.Set(Area + ".choices", string.Join(",", round.Options.ConvertAll(o => o.id)));

            if (!string.IsNullOrEmpty(questionKey))
            {
                if (Instructor.Current != null) Instructor.Current.Say(questionKey);
                else Speech.SayKey(questionKey);
            }
        }

        void Build(string questionKey)
        {
            bool textOn = ActiveProfile.TextOn;
            int n = round.Options.Count;
            var card = UiKit.Rect(transform, "Question", new Vector2(0.05f, 0.80f), new Vector2(0.95f, 0.94f));
            UiKit.Image(card, UiKit.Card);
            var q = UiKit.Text(card, questionKey != null ? Loc.Get(questionKey) : "", 60, UiKit.Blue);
            q.rectTransform.offsetMin = new Vector2(30, 10);
            q.rectTransform.offsetMax = new Vector2(-30, -10);
            card.gameObject.SetActive(textOn && questionKey != null);

            // 2 options: one row; 4 options: 2×2. Big squares in the lower half so the world stays visible.
            int cols = 2, rows = (n + 1) / 2;
            float size = rows == 1 ? 420 : 360, gap = 40;
            for (int i = 0; i < n; i++)
            {
                var o = round.Options[i];
                int cx = i % cols, cy = i / cols;
                float x = (cx - (cols - 1) * 0.5f) * (size + gap);
                float y = 560 + ((rows - 1) * 0.5f - cy) * (size + gap) * (rows == 1 ? 0 : 1);
                var rt = UiKit.Box(transform, "Option " + o.id, new Vector2(0.5f, 0f), new Vector2(x, y), new Vector2(size, size));
                var b = UiKit.Button(rt, Color.white, null, 0, () => OnPick(o));
                var icon = UiKit.Rect(rt, "Icon", new Vector2(0.1f, textOn ? 0.24f : 0.1f), new Vector2(0.9f, 0.9f));
                if (o.icon != null) UiKit.Image(icon, Color.white, o.icon);
                else UiKit.Text(icon, o.id, 60, UiKit.Blue);
                if (textOn && o.labelKey != null)
                {
                    var lab = UiKit.Rect(rt, "Label", new Vector2(0.05f, 0.03f), new Vector2(0.95f, 0.24f));
                    UiKit.Text(lab, Loc.Get(o.labelKey), 44, UiKit.Blue);
                }
                buttons[o.id] = b;
            }
        }

        void OnPick(ChoiceOption o)
        {
            if (busy) return;
            var res = round.Pick(o.id);
            if (res == ChoiceResult.Ignored) return;
            Log.Info(Area, "pick " + o.id + " -> " + res);
            Picked?.Invoke(o, res);
            if (res == ChoiceResult.Right) StartCoroutine(RightThenClose(buttons[o.id]));
            else StartCoroutine(Wrong(o, buttons[o.id]));
        }

        IEnumerator RightThenClose(Button b)
        {
            busy = true;
            ((Image)b.targetGraphic).color = UiKit.Green;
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
            ((Image)b.targetGraphic).color = UiKit.Red;
            Vector3 home = b.transform.localPosition;
            for (float t = 0; t < 0.45f; t += Time.unscaledDeltaTime)
            {
                b.transform.localPosition = home + Vector3.right * Mathf.Sin(t * 50f) * 18f * (1 - t / 0.45f);
                yield return null;
            }
            b.transform.localPosition = home;
            b.interactable = false;
            ((Image)b.targetGraphic).color = UiKit.Grey;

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
            busy = false;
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
