using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Grown-ups' account card (main menu > Account, or settings; always behind the parent gate). Signed out: sign in, create
    /// an account, forgot password (<c>CloudPanel.Auth.cs</c>). Signed in: back up now, restore (tap twice, replaces every
    /// player on this device), sign out, delete account (<c>CloudPanel.Delete.cs</c>).
    /// </summary>
    public partial class CloudPanel : MonoBehaviour
    {
        const string Area = "cloud";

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
            var card = UiKit.Box(transform, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1160, 1040));
            UiKit.Fit(card);
            UiKit.Panel(card, UiTheme.Purple);
            UiKit.TitleTab(card, Loc.Get("cloud.title"), UiTheme.Purple, 640, 116);
            content = UiKit.Rect(card, "Content", new Vector2(0.06f, 0.13f), new Vector2(0.94f, 0.87f));
            status = UiKit.Text(UiKit.Rect(card, "Status", Vector2.zero, Vector2.one), "", 36, UiKit.Blue);   // placed by Put()
            var close = UiKit.Rect(card, "Close", new Vector2(0.34f, 0.025f), new Vector2(0.66f, 0.115f));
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
            email = password = again = null;
            var acct = CloudAccount.Current;
            if (!acct.IsSignedIn) { deleteStep = DeleteStep.None; BuildAuth(); return; }
            if (deleteStep != DeleteStep.None) { BuildDelete(acct.Email); return; }
            UiKit.Text(UiKit.Rect(content, "Who", new Vector2(0, 0.8f), new Vector2(1, 1)),
                Loc.Format("cloud.signed_in", acct.Email), 42, UiKit.Ink);
            UiKit.Text(UiKit.Rect(content, "Help", new Vector2(0, 0.62f), new Vector2(1, 0.8f)),
                Loc.Get("cloud.help"), 36, UiKit.Ink);
            Put(status.rectTransform.parent as RectTransform, UiKit.Rect(content, "Status slot", new Vector2(0, 0.49f), new Vector2(1, 0.61f)));
            var row = UiKit.Rect(content, "Row1", new Vector2(0, 0.27f), new Vector2(1, 0.46f));
            UiKit.Button(UiKit.Cell(row, 0, 2), UiKit.Blue, Loc.Get("cloud.backup"), 46, Backup, UiIcon.Export);
            UiKit.Button(UiKit.Cell(row, 1, 2), UiKit.Green, Loc.Get(confirmRestore ? "cloud.restore_again" : "cloud.restore"), 46, Restore, UiIcon.Import);
            var row2 = UiKit.Rect(content, "Row2", new Vector2(0, 0.05f), new Vector2(1, 0.21f));
            UiKit.Button(UiKit.Cell(row2, 0, 2), UiKit.Neutral, Loc.Get("cloud.sign_out"), 44, SignOut, UiIcon.Lock);
            UiKit.Button(UiKit.Cell(row2, 1, 2), UiKit.Red, Loc.Get("cloud.delete"), 44, () => SetDeleteStep(DeleteStep.Warn), UiIcon.Trash);
        }

        /// <summary>Moves the status line onto a slot of the current view (it lives on the card, so it survives a refresh).</summary>
        static void Put(RectTransform line, RectTransform slot)
        {
            Canvas.ForceUpdateCanvases();
            line.anchorMin = line.anchorMax = line.pivot = new Vector2(0.5f, 0.5f);
            line.sizeDelta = slot.rect.size;
            line.position = slot.TransformPoint(slot.rect.center);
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
                if (!CloudAccount.Current.IsSignedIn) Refresh();   // the session had expired: back to the sign-in form
                Status(ok ? Loc.Get("cloud.backed_up") : Loc.Get(CloudErrors.Key(msg)), !ok);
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
                if (!ok) { Status(codeOrErr == "none" ? Loc.Get("cloud.none") : Loc.Get(CloudErrors.Key(codeOrErr)), true); return; }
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
            if (busy) return;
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
