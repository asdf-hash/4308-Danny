using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>The signed-out half of the account card: sign in, create an account, or ask for a password reset email.</summary>
    public partial class CloudPanel
    {
        enum Mode { SignIn, Create, Forgot }

        Mode mode;
        InputField email, password, again;
        TMP_Text showLabel;
        bool showPassword;
        string typedEmail = "";

        void SetMode(Mode m)
        {
            if (busy) return;
            if (email != null) typedEmail = email.text.Trim();   // keep the address when switching
            Log.State(Area, mode.ToString(), m.ToString());
            mode = m;
            showPassword = false;
            Refresh();
            Status("", false);
        }

        void BuildAuth()
        {
            float y = 0;
            RectTransform Line(string name, float height, float gap = 14)
            {
                var r = UiKit.Rect(content, name, new Vector2(0, 1), new Vector2(1, 1));
                r.offsetMin = new Vector2(0, -y - height);
                r.offsetMax = new Vector2(0, -y);
                y += height + gap;
                return r;
            }

            UiKit.Text(Line("Help", 104), Loc.Get(mode == Mode.Create ? "cloud.create_help" : mode == Mode.Forgot ? "cloud.forgot_help" : "cloud.signin_help"), 34, UiKit.Ink);
            email = Field(Line("Email", 92), Loc.Get("cloud.email"), InputField.ContentType.EmailAddress, 0f);
            if (typedEmail.Length == 0) typedEmail = ProfileStore.Default.Data.parentEmail ?? "";   // the address used last time
            email.text = typedEmail;
            password = again = null;
            if (mode != Mode.Forgot)
            {
                var row = Line("Password", 92);
                password = Field(row, Loc.Get("cloud.password"), InputField.ContentType.Password, 0.2f);
                var show = UiKit.Button(UiKit.Rect(row, "Show", new Vector2(0.82f, 0), Vector2.one), UiKit.Neutral, Loc.Get("cloud.show"), 32, ToggleShow);
                showLabel = show.GetComponentInChildren<TMP_Text>();
            }
            if (mode == Mode.Create) again = Field(Line("Again", 92), Loc.Get("cloud.password_again"), InputField.ContentType.Password, 0f);
            if (mode != Mode.Create) y += 24;
            Put(status.rectTransform.parent as RectTransform, Line("Status slot", 78));

            var go = Line("Go", 124, 22);
            go.anchorMin = new Vector2(0.14f, 1); go.anchorMax = new Vector2(0.86f, 1);
            if (mode == Mode.Create) UiKit.Button(go, UiKit.Green, Loc.Get("cloud.create"), 50, Submit, UiIcon.Plus);
            else if (mode == Mode.Forgot) UiKit.Button(go, UiKit.Green, Loc.Get("cloud.send_reset"), 46, Submit, UiIcon.Export);
            else UiKit.Button(go, UiKit.Green, Loc.Get("cloud.sign_in"), 50, Submit, UiIcon.Check);

            var links = Line("Links", 92);
            if (mode == Mode.SignIn)
            {
                UiKit.Button(UiKit.Cell(links, 0, 2), UiKit.Neutral, Loc.Get("parent.pw.forgot"), 34, () => SetMode(Mode.Forgot), UiIcon.Question);
                UiKit.Button(UiKit.Cell(links, 1, 2), UiKit.Blue, Loc.Get("cloud.new_here"), 34, () => SetMode(Mode.Create), UiIcon.Plus);
            }
            else
            {
                links.anchorMin = new Vector2(0.2f, 1); links.anchorMax = new Vector2(0.8f, 1);
                UiKit.Button(links, UiKit.Neutral, Loc.Get(mode == Mode.Create ? "cloud.have_account" : "cloud.back_to_sign_in"), 34, () => SetMode(Mode.SignIn), UiIcon.Back);
            }
        }

        /// <summary>Label on the left, white text box on the right (stopping short of the right edge by <paramref name="spare"/>). Enter submits the form unless told not to.</summary>
        InputField Field(RectTransform row, string label, InputField.ContentType type, float spare, bool enterSubmits = true)
        {
            UiKit.Text(UiKit.Rect(row, "Label", Vector2.zero, new Vector2(0.27f, 1)), label, 34, UiKit.Ink, TextAnchor.MiddleLeft);
            var rt = UiKit.Rect(row, "Box", new Vector2(0.29f, 0), new Vector2(1 - spare, 1));
            var img = UiKit.Image(rt, Color.white, UiSprites.Card(UiKit.Grey, Color.white), true);
            img.type = Image.Type.Sliced;
            var txt = UiKit.LegacyText(rt, "", 36, Color.black, TextAnchor.MiddleLeft);
            txt.supportRichText = false;
            txt.rectTransform.offsetMin = new Vector2(24, 8);
            txt.rectTransform.offsetMax = new Vector2(-24, -8);
            var f = rt.gameObject.AddComponent<InputField>();
            f.targetGraphic = img;
            f.textComponent = txt;
            f.contentType = type;
            f.lineType = InputField.LineType.SingleLine;
            if (enterSubmits) f.onSubmit.AddListener(_ => Submit());   // Enter key
            return f;
        }

        void ToggleShow()
        {
            showPassword = !showPassword;
            showLabel.text = Loc.Get(showPassword ? "cloud.hide" : "cloud.show");
            foreach (var f in new[] { password, again })
            {
                if (f == null) continue;
                f.contentType = showPassword ? InputField.ContentType.Standard : InputField.ContentType.Password;
                f.ForceLabelUpdate();
            }
        }

        /// <summary>Tab walks through the boxes on a computer.</summary>
        void Update()
        {
            var kb = Keyboard.current;
            var es = EventSystem.current;
            if (email == null || kb == null || es == null || !kb.tabKey.wasPressedThisFrame) return;
            var boxes = password == null ? new[] { email } : again == null ? new[] { email, password } : new[] { email, password, again };
            int at = System.Array.FindIndex(boxes, b => b.gameObject == es.currentSelectedGameObject);
            var next = boxes[(at + (kb.shiftKey.isPressed ? boxes.Length - 1 : 1)) % boxes.Length];
            next.Select();
            next.ActivateInputField();
        }

        /// <summary>What is wrong with the form before anything is sent; null = fine.</summary>
        public static string Problem(string e, string p, string p2, bool needsPassword, bool create)
        {
            if (string.IsNullOrEmpty(e) || (needsPassword && string.IsNullOrEmpty(p))) return Loc.Get(needsPassword ? "cloud.fill_in" : "cloud.err.email");
            if (!CloudErrors.LooksLikeEmail(e)) return Loc.Get("cloud.err.email");
            if (needsPassword && !ParentPassword.IsValid(p)) return Loc.Format("cloud.password_short", ParentPassword.MinLength);
            if (create && p != p2) return Loc.Get("cloud.err.mismatch");
            return null;
        }

        void Submit()
        {
            if (busy) return;
            string e = email.text.Trim(), p = password != null ? password.text : "";
            string wrong = Problem(e, p, again != null ? again.text : "", mode != Mode.Forgot, mode == Mode.Create);
            if (wrong != null) { Status(wrong, true); return; }
            busy = true;
            Status(Loc.Get("cloud.working"), false);
            var acct = CloudAccount.Current;
            if (mode == Mode.Forgot)
            {
                acct.SendPasswordReset(e, (ok, msg) =>
                {
                    busy = false;
                    if (this == null) return;
                    // an unknown address gets the same answer, so nobody can test who has an account
                    bool sent = ok || CloudErrors.Key(msg) == "cloud.err.wrong";
                    Status(Loc.Get(sent ? "cloud.reset_sent" : CloudErrors.Key(msg)), !sent);
                });
                return;
            }
            void Done(bool ok, string msg)
            {
                busy = false;
                if (ok)
                {
                    // the account password now also opens the grown-ups gate, offline (only its hash is kept)
                    ParentLock.EnterAccountMode(ProfileStore.Default.Data, e, p);
                    ProfileStore.Default.Save();
                }
                if (this == null) return;
                if (!ok) { Status(Loc.Get(CloudErrors.Key(msg)), true); return; }
                typedEmail = "";
                mode = Mode.SignIn;
                confirmRestore = false;
                if (onLinked != null) { Destroy(gameObject); onLinked(); return; }
                Refresh();
                Status(Loc.Get("cloud.welcome"), false);
            }
            if (mode == Mode.Create) acct.CreateAccount(e, p, Done); else acct.SignIn(e, p, Done);
        }
    }
}
