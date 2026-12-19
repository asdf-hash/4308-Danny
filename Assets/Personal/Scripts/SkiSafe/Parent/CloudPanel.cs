using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Grown-ups' cloud save card (opened from settings, already behind the parent PIN): email + password,
    /// sign in / create account / sign out, back up now, restore (tap twice, replaces every player on this device).
    /// </summary>
    public class CloudPanel : MonoBehaviour
    {
        const string Area = "cloud";

        InputField email, password;
        TMP_Text status;
        RectTransform content;
        System.Action onClosed, onLinked;
        bool confirmRestore, busy;

        /// <param name="onLinked">Set when this is account setup: called (panel closed) after a successful sign-in / create.</param>
        public static CloudPanel Open(System.Action onClosed = null, System.Action onLinked = null)
        {
            var canvas = UiKit.Canvas("[SkiSafe Cloud]", 60);
            var p = canvas.gameObject.AddComponent<CloudPanel>();
            p.onClosed = onClosed;
            p.onLinked = onLinked;
            p.Build();
            return p;
        }

        void Build()
        {
            UiKit.Blocker(transform);
            var card = UiKit.Box(transform, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960, 1200));
            UiKit.Fit(card);
            UiKit.Panel(card, UiTheme.Purple);
            UiKit.TitleTab(card, Loc.Get("settings.cloud"), UiTheme.Purple, 600, 116);
            content = UiKit.Rect(card, "Content", new Vector2(0.06f, 0.14f), new Vector2(0.94f, 0.86f));
            var st = UiKit.Rect(card, "Status", new Vector2(0.06f, 0.115f), new Vector2(0.94f, 0.2f));
            st.SetSiblingIndex(card.childCount - 1);
            status = UiKit.Text(st, "", 36, UiKit.Blue);
            var close = UiKit.Rect(card, "Close", new Vector2(0.3f, 0.02f), new Vector2(0.7f, 0.11f));
            UiKit.Button(close, UiKit.Neutral, Loc.Get("ui.close"), 48, Close, UiIcon.Close);
            Refresh();
        }

        void Refresh()
        {
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var c = content.GetChild(i).gameObject;
                c.SetActive(false);
                c.transform.SetParent(null, false);
                Destroy(c);
            }
            var acct = CloudAccount.Current;
            if (acct.IsSignedIn)
            {
                UiKit.Text(UiKit.Rect(content, "Who", new Vector2(0, 0.76f), new Vector2(1, 1)),
                    Loc.Format("cloud.signed_in", acct.Email), 42, UiKit.Ink);
                UiKit.Text(UiKit.Rect(content, "Help", new Vector2(0, 0.5f), new Vector2(1, 0.76f)),
                    Loc.Get("cloud.help"), 36, UiKit.Ink);
                var row = UiKit.Rect(content, "Row1", new Vector2(0, 0.27f), new Vector2(1, 0.47f));
                UiKit.Button(UiKit.Cell(row, 0, 2), UiKit.Blue, Loc.Get("cloud.backup"), 46, Backup, UiIcon.Export);
                UiKit.Button(UiKit.Cell(row, 1, 2), UiKit.Green, Loc.Get(confirmRestore ? "cloud.restore_again" : "cloud.restore"), 46, Restore, UiIcon.Import);
                var out_ = UiKit.Rect(content, "Out", new Vector2(0.2f, 0.04f), new Vector2(0.8f, 0.22f));
                UiKit.Button(out_, UiKit.Red, Loc.Get("cloud.sign_out"), 46, SignOut, UiIcon.Lock);
                return;
            }
            UiKit.Text(UiKit.Rect(content, "Help", new Vector2(0, 0.78f), new Vector2(1, 1)), Loc.Get("cloud.signin_help"), 36, UiKit.Ink);
            email = Field(UiKit.Rect(content, "Email", new Vector2(0, 0.6f), new Vector2(1, 0.76f)), InputField.ContentType.EmailAddress);
            password = Field(UiKit.Rect(content, "Password", new Vector2(0, 0.4f), new Vector2(1, 0.56f)), InputField.ContentType.Password);
            var r = UiKit.Rect(content, "Row", new Vector2(0, 0.12f), new Vector2(1, 0.34f));
            UiKit.Button(UiKit.Cell(r, 0, 2), UiKit.Blue, Loc.Get("cloud.sign_in"), 46, () => Auth(false), UiIcon.Check);
            UiKit.Button(UiKit.Cell(r, 1, 2), UiKit.Green, Loc.Get("cloud.create"), 46, () => Auth(true), UiIcon.Plus);
        }

        static InputField Field(RectTransform rt, InputField.ContentType type)
        {
            var img = UiKit.Image(rt, Color.white, UiSprites.Card(UiKit.Grey, Color.white), true);
            img.type = Image.Type.Sliced;
            var txt = UiKit.LegacyText(rt, "", 36, Color.black, TextAnchor.MiddleLeft);
            txt.rectTransform.offsetMin = new Vector2(20, 8);
            txt.rectTransform.offsetMax = new Vector2(-20, -8);
            var f = rt.gameObject.AddComponent<InputField>();
            f.textComponent = txt;
            f.contentType = type;
            f.lineType = InputField.LineType.SingleLine;
            return f;
        }

        void Auth(bool create)
        {
            if (busy) return;
            string e = email.text.Trim(), p = password.text;
            if (e.Length == 0 || p.Length == 0) { Status(Loc.Get("cloud.fill_in"), true); return; }
            if (!ParentPassword.IsValid(p)) { Status(Loc.Format("cloud.password_short", ParentPassword.MinLength), true); return; }
            busy = true;
            Status(Loc.Get("cloud.working"), false);
            var acct = CloudAccount.Current;
            void Done(bool ok, string msg)
            {
                busy = false;
                if (this == null) return;
                if (ok)
                {
                    // the account password now also opens the grown-ups gate, offline (only its hash is kept)
                    ParentLock.EnterAccountMode(ProfileStore.Default.Data, e, p);
                    ProfileStore.Default.Save();
                }
                AfterAuth(ok, msg);
            }
            if (create) acct.CreateAccount(e, p, Done); else acct.SignIn(e, p, Done);
        }

        void AfterAuth(bool ok, string msg)
        {
            if (!ok) { Status(Loc.Get("cloud.failed") + " (" + msg + ")", true); return; }
            confirmRestore = false;
            if (onLinked != null) { Destroy(gameObject); onLinked(); return; }
            Refresh();
            Status("", false);
        }

        void Backup()
        {
            if (busy) return;
            busy = true;
            confirmRestore = false;
            Status(Loc.Get("cloud.working"), false);
            CloudAccount.Current.Upload(ProfileStore.Default.ExportCloudCode(), (ok, msg) =>
            {
                busy = false;
                if (this == null) return;
                Status(ok ? Loc.Get("cloud.backed_up") : Loc.Get("cloud.failed") + " (" + msg + ")", !ok);
            });
        }

        void Restore()
        {
            if (busy) return;
            if (!confirmRestore)
            {
                confirmRestore = true;
                Refresh();
                Status(Loc.Get("cloud.restore_confirm"), true);
                return;
            }
            confirmRestore = false;
            busy = true;
            Status(Loc.Get("cloud.working"), false);
            CloudAccount.Current.Download((ok, codeOrErr) =>
            {
                busy = false;
                if (this == null) return;
                Refresh();
                if (!ok) { Status(codeOrErr == "none" ? Loc.Get("cloud.none") : Loc.Get("cloud.failed") + " (" + codeOrErr + ")", true); return; }
                if (ProfileStore.Default.ImportCode(codeOrErr, out string error, true))
                {
                    var p = ProfileStore.Default.Active;
                    if (p != null) Loc.Current = p.Lang;
                    Status(Loc.Get("cloud.restored"), false);
                }
                else Status(Loc.Get("settings.savecode.bad") + " (" + error + ")", true);
            });
        }

        void SignOut()
        {
            CloudAccount.Current.SignOut();
            confirmRestore = false;
            Refresh();
            Status("", false);
        }

        void Status(string s, bool bad)
        {
            status.color = bad ? UiKit.Red : UiKit.Green;
            status.text = s;
        }

        void Close()
        {
            Log.Info(Area, "panel closed");
            Destroy(gameObject);
            onClosed?.Invoke();
        }
    }
}
