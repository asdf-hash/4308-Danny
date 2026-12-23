using TMPro;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Account-mode "Grown-ups only" gate: the account password in a text field (checked offline against the saved hash;
    /// if that fails and we are online, tried against the account, so a reset password still works). "Forgot password?" =
    /// email a reset link, or answer the maths question (<see cref="GateProblem"/>) to get in offline.
    /// </summary>
    public class PasswordGate : MonoBehaviour
    {
        const string Area = "passwordgate";

        Action onPass, onCancel;
        InputField field;
        TMP_Text prompt, note;
        GameObject forgot, reset;
        bool recover, busy;
        GateProblem problem;
        readonly System.Random rng = new System.Random();

        public static PasswordGate Ask(Action onPass, Action onCancel = null)
        {
            var canvas = UiKit.Canvas("[SkiSafe Password Gate]", 60);
            var g = canvas.gameObject.AddComponent<PasswordGate>();
            g.onPass = onPass;
            g.onCancel = onCancel;
            g.Build();
            return g;
        }

        void Build()
        {
            UiKit.Blocker(transform);
            var card = UiKit.Box(transform, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 1000));
            UiKit.Fit(card);
            UiKit.Panel(card, UiTheme.Purple);
            UiKit.TitleTab(card, Loc.Get("parent.gate.title"), UiTheme.Purple, 600, 120);
            var close = UiKit.Box(card, "Close", new Vector2(1, 1), new Vector2(-30, -30), new Vector2(120, 120));
            UiKit.IconButton(close, UiKit.Red, UiIcon.Close, Cancel);

            prompt = UiKit.Text(UiKit.Rect(card, "Prompt", new Vector2(0.05f, 0.68f), new Vector2(0.95f, 0.84f)), "", 50, UiKit.Ink);
            var fr = UiKit.Rect(card, "Field", new Vector2(0.08f, 0.54f), new Vector2(0.92f, 0.66f));
            UiKit.Image(fr, Color.white, UiSprites.Card(UiKit.Grey, Color.white), true).type = Image.Type.Sliced;
            var txt = UiKit.LegacyText(fr, "", 40, Color.black, TextAnchor.MiddleLeft);
            txt.rectTransform.offsetMin = new Vector2(20, 8);
            txt.rectTransform.offsetMax = new Vector2(-20, -8);
            field = fr.gameObject.AddComponent<InputField>();
            field.textComponent = txt;
            field.lineType = InputField.LineType.SingleLine;
            field.onSubmit.AddListener(_ => Submit());   // Enter key
            note = UiKit.Text(UiKit.Rect(card, "Note", new Vector2(0.05f, 0.44f), new Vector2(0.95f, 0.53f)), "", 36, UiKit.Red);
            UiKit.Button(UiKit.Rect(card, "OK", new Vector2(0.25f, 0.30f), new Vector2(0.75f, 0.42f)), UiKit.Green, Loc.Get("ui.ok"), 52, Submit, UiIcon.Check);
            var f = UiKit.Rect(card, "Forgot", new Vector2(0.15f, 0.15f), new Vector2(0.85f, 0.26f));
            UiKit.Button(f, UiKit.Neutral, Loc.Get("parent.pw.forgot"), 40, Recover, UiIcon.Question);
            forgot = f.gameObject;
            var r = UiKit.Rect(card, "Reset", new Vector2(0.1f, 0.03f), new Vector2(0.9f, 0.13f));
            UiKit.Button(r, UiKit.Blue, Loc.Get("parent.pw.reset"), 38, SendReset, UiIcon.Export);
            reset = r.gameObject;
            reset.SetActive(false);
            SetRecover(false);
        }

        void SetRecover(bool on)
        {
            recover = on;
            field.text = "";
            note.text = "";
            field.contentType = on ? InputField.ContentType.IntegerNumber : InputField.ContentType.Password;
            forgot.SetActive(!on);
            reset.SetActive(on);
            if (on)
            {
                problem = GateProblem.Next(rng);
                prompt.text = Loc.Format("parent.gate.question_pw", problem.a, problem.b);
            }
            else prompt.text = Loc.Get("parent.pw.enter");
        }

        void Recover() { Log.State(Area, "enter", "recover"); SetRecover(true); }

        void Submit()
        {
            if (busy) return;
            string typed = field.text;
            var save = ProfileStore.Default.Data;
            if (recover)
            {
                if (problem.Check(typed.Trim())) { Pass(); return; }
                SetRecover(true);
                Wrong("parent.gate.wrong");
                return;
            }
            if (ParentPassword.Check(save, typed)) { Pass(); return; }
            var acct = CloudAccount.Current;
            if (acct.IsAvailable && !string.IsNullOrEmpty(save.parentEmail) && !string.IsNullOrEmpty(typed))
            {
                busy = true;
                note.color = UiKit.Ink;
                note.text = Loc.Get("parent.pw.checking");
                acct.SignIn(save.parentEmail, typed, (ok, _) =>
                {
                    busy = false;
                    if (this == null) return;
                    if (ok) { ParentPassword.Set(save, save.parentEmail, typed); ProfileStore.Default.Save(); Pass(); }
                    else Wrong("parent.pw.wrong");
                });
                return;
            }
            Wrong("parent.pw.wrong");
        }

        void SendReset()
        {
            var email = ProfileStore.Default.Data.parentEmail;
            if (busy || string.IsNullOrEmpty(email)) return;
            busy = true;
            CloudAccount.Current.SendPasswordReset(email, (ok, _) =>
            {
                busy = false;
                if (this == null) return;
                note.color = ok ? UiKit.Green : UiKit.Red;
                note.text = Loc.Get(ok ? "parent.pw.reset_sent" : "parent.pw.reset_failed");
            });
        }

        void Wrong(string key)
        {
            Log.Info(Area, "rejected");
            field.text = "";
            note.color = UiKit.Red;
            note.text = Loc.Get(key);
        }

        void Pass()
        {
            Log.State(Area, recover ? "recover" : "enter", "passed");
            Destroy(gameObject);
            onPass?.Invoke();
        }

        void Cancel()
        {
            Log.State(Area, "open", "cancelled");
            Destroy(gameObject);
            onCancel?.Invoke();
        }
    }
}
