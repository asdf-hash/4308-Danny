using TMPro;
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// "Grown-ups only" gate before the settings, on a big keypad (works on touch, no keyboard).
    /// First use: the parent creates a PIN (typed twice). After that: enter the PIN.
    /// "Forgot PIN?" asks a two-digit multiplication (<see cref="GateProblem"/>), then lets the parent set a new PIN.
    /// </summary>
    public class ParentGate : MonoBehaviour
    {
        const string Area = "parentgate";

        enum Mode { Enter, Create, Confirm, Recover }

        Action onPass, onCancel;
        Mode mode;
        GateProblem problem;
        readonly System.Random rng = new System.Random();
        string typed = "", firstPin = "";
        TMP_Text prompt, display, note;
        RectTransform displayBox;
        GameObject forgot;

        SaveFile Save => ProfileStore.Default.Data;

        /// <summary>Asks for the PIN (or has the parent create one if none is set yet).</summary>
        public static void Ask(Action onPass, Action onCancel = null)
        {
            var save = ProfileStore.Default.Data;
            if (ParentLock.UsesPassword(save)) PasswordGate.Ask(onPass, onCancel);
            else if (ParentLock.NeedsChoice(save)) ParentSetupChoice.Open(onPass, onCancel);
            else AskPin(onPass, onCancel);
        }

        /// <summary>The PIN keypad (guest mode).</summary>
        public static ParentGate AskPin(Action onPass, Action onCancel = null) => Open(onPass, onCancel, false);

        /// <summary>From the settings (already past the gate): type a new PIN twice.</summary>
        public static ParentGate ChangePin(Action onDone) => Open(onDone, onDone, true);

        static ParentGate Open(Action onPass, Action onCancel, bool create)
        {
            var canvas = UiKit.Canvas("[SkiSafe Parent Gate]", 60);
            var g = canvas.gameObject.AddComponent<ParentGate>();
            g.onPass = onPass;
            g.onCancel = onCancel;
            g.Build();
            g.SetMode(create || !ParentPin.IsSet(g.Save) ? Mode.Create : Mode.Enter);
            return g;
        }

        void Build()
        {
            UiKit.Blocker(transform);
            var card = UiKit.Box(transform, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 1500));
            UiKit.Fit(card);
            UiKit.Panel(card, UiTheme.Purple);

            UiKit.TitleTab(card, Loc.Get("parent.gate.title"), UiTheme.Purple, 600, 120);
            var close = UiKit.Box(card, "Close", new Vector2(1, 1), new Vector2(-30, -30), new Vector2(120, 120));
            UiKit.IconButton(close, UiKit.Red, UiIcon.Close, Cancel);

            var q = UiKit.Rect(card, "Prompt", new Vector2(0.05f, 0.76f), new Vector2(0.95f, 0.87f));
            prompt = UiKit.Text(q, "", 60, UiKit.Ink);

            displayBox = UiKit.Rect(card, "Answer", new Vector2(0.2f, 0.65f), new Vector2(0.8f, 0.75f));
            UiKit.Image(displayBox, Color.white, UiSprites.Card(UiKit.Grey, Color.white)).type = Image.Type.Sliced;
            display = UiKit.Text(displayBox, "", 80, UiKit.Ink);

            var n = UiKit.Rect(card, "Note", new Vector2(0.05f, 0.6f), new Vector2(0.95f, 0.65f));
            note = UiKit.Text(n, "", 40, UiKit.Red);

            // keypad 1-9, ⌫ 0 OK
            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "<", "0", "OK" };
            for (int i = 0; i < keys.Length; i++)
            {
                int c = i % 3, r = i / 3;
                var rt = UiKit.Rect(card, "Key " + keys[i],
                    new Vector2(0.08f + c * 0.28f, 0.45f - r * 0.12f), new Vector2(0.34f + c * 0.28f, 0.555f - r * 0.12f));
                string k = keys[i];
                var col = k == "OK" ? UiKit.Green : k == "<" ? UiKit.Neutral : UiKit.Blue;
                UiKit.Button(rt, col, k == "OK" ? Loc.Get("ui.ok") : k == "<" ? null : k, 64, () => Key(k),
                    k == "OK" ? UiIcon.Check : k == "<" ? UiIcon.Back : UiIcon.None);
            }

            var f = UiKit.Rect(card, "Forgot", new Vector2(0.25f, 0.02f), new Vector2(0.75f, 0.08f));
            UiKit.Button(f, UiKit.Neutral, Loc.Get("parent.pin.forgot"), 38, () => SetMode(Mode.Recover), UiIcon.Question);
            forgot = f.gameObject;
        }

        void SetMode(Mode m)
        {
            Log.State(Area, mode, m);
            mode = m;
            typed = "";
            display.text = "";
            forgot.SetActive(m == Mode.Enter);
            switch (m)
            {
                case Mode.Enter: prompt.text = Loc.Get("parent.pin.enter"); break;
                case Mode.Create: prompt.text = Loc.Format("parent.pin.create", ParentPin.MinLength, ParentPin.MaxLength); break;
                case Mode.Confirm: prompt.text = Loc.Get("parent.pin.confirm"); break;
                case Mode.Recover:
                    problem = GateProblem.Next(rng);
                    prompt.text = Loc.Format("parent.gate.question", problem.a, problem.b);
                    break;
            }
        }

        int MaxDigits => mode == Mode.Recover ? 4 : ParentPin.MaxLength;

        void Key(string k)
        {
            if (k == "OK") { Submit(); return; }
            note.text = "";
            if (k == "<") { if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1); }
            else if (typed.Length < MaxDigits) typed += k;
            display.text = mode == Mode.Recover ? typed : new string('•', typed.Length);
        }

        void Submit()
        {
            switch (mode)
            {
                case Mode.Enter:
                    if (ParentPin.Check(Save, typed)) { Pass(); return; }
                    Wrong("parent.pin.wrong");
                    break;
                case Mode.Create:
                    if (!ParentPin.IsValid(typed)) { Wrong("parent.pin.length"); return; }
                    firstPin = typed;
                    SetMode(Mode.Confirm);
                    break;
                case Mode.Confirm:
                    if (typed != firstPin) { SetMode(Mode.Create); Wrong("parent.pin.mismatch"); return; }
                    ParentPin.Set(Save, typed);
                    ProfileStore.Default.Save();
                    Pass();
                    break;
                case Mode.Recover:
                    if (problem.Check(typed)) { SetMode(Mode.Create); return; }
                    SetMode(Mode.Recover);
                    Wrong("parent.gate.wrong");
                    break;
            }
        }

        void Wrong(string key)
        {
            Log.Info(Area, "rejected (" + mode + ")");
            typed = "";
            display.text = "";
            note.text = Loc.Format(key, ParentPin.MinLength, ParentPin.MaxLength);
            StartCoroutine(Shake());
        }

        void Pass()
        {
            Log.State(Area, mode, "passed");
            Destroy(gameObject);
            onPass?.Invoke();
        }

        IEnumerator Shake()
        {
            for (float t = 0; t < 0.4f; t += Time.unscaledDeltaTime)
            {
                displayBox.anchoredPosition = Vector2.right * Mathf.Sin(t * 50f) * 16f * (1 - t / 0.4f);
                yield return null;
            }
            displayBox.anchoredPosition = Vector2.zero;
        }

        void Cancel()
        {
            Log.State(Area, mode, "cancelled");
            Destroy(gameObject);
            onCancel?.Invoke();
        }
    }
}
