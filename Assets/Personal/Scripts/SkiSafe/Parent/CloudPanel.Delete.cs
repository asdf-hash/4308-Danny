using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Deleting the account, confirmed twice: a warning that says what goes, then the password and DELETE FOREVER (Firebase
    /// needs a fresh sign-in to delete anyway). Players on this device stay; the grown-ups' lock goes back to the PIN.
    /// </summary>
    public partial class CloudPanel
    {
        enum DeleteStep { None, Warn, Password }

        DeleteStep deleteStep;

        void SetDeleteStep(DeleteStep s)
        {
            if (busy) return;
            Log.State(Area + ".delete", deleteStep.ToString(), s.ToString());
            deleteStep = s;
            confirmRestore = false;
            showPassword = false;
            Refresh();
            Status("", false);
        }

        void BuildDelete(string address)
        {
            bool last = deleteStep == DeleteStep.Password;
            UiKit.Text(UiKit.Rect(content, "Title", new Vector2(0, 0.84f), Vector2.one),
                Loc.Get(last ? "cloud.delete_sure" : "cloud.delete_ask"), 48, UiKit.Red);
            UiKit.Text(UiKit.Rect(content, "Help", new Vector2(0, last ? 0.62f : 0.4f), new Vector2(1, 0.82f)),
                last ? Loc.Format("cloud.delete_password", address) : Loc.Get("cloud.delete_help"), 38, UiKit.Ink);
            if (last)
            {
                var row = UiKit.Rect(content, "Password", new Vector2(0, 0.46f), new Vector2(1, 0.59f));
                password = Field(row, Loc.Get("cloud.password"), InputField.ContentType.Password, 0.2f, false);   // Enter never deletes
                var show = UiKit.Button(UiKit.Rect(row, "Show", new Vector2(0.82f, 0), Vector2.one), UiKit.Neutral, Loc.Get("cloud.show"), 32, ToggleShow);
                showLabel = show.GetComponentInChildren<TMP_Text>();
            }
            Put(status.rectTransform.parent as RectTransform, UiKit.Rect(content, "Status slot", new Vector2(0, 0.28f), new Vector2(1, 0.4f)));
            var buttons = UiKit.Rect(content, "Buttons", new Vector2(0, 0.05f), new Vector2(1, 0.24f));
            UiKit.Button(UiKit.Cell(buttons, 0, 2), UiKit.Green, Loc.Get("cloud.delete_keep"), 44, () => SetDeleteStep(DeleteStep.None), UiIcon.Back);
            if (last) UiKit.Button(UiKit.Cell(buttons, 1, 2), UiKit.Red, Loc.Get("cloud.delete_forever"), 44, DeleteForever, UiIcon.Trash);
            else UiKit.Button(UiKit.Cell(buttons, 1, 2), UiKit.Red, Loc.Get("cloud.delete_continue"), 44, () => SetDeleteStep(DeleteStep.Password), UiIcon.Next);
        }

        void DeleteForever()
        {
            if (busy || deleteStep != DeleteStep.Password) return;
            if (string.IsNullOrEmpty(password.text)) { Status(Loc.Get("cloud.delete_need_password"), true); return; }
            busy = true;
            Status(Loc.Get("cloud.working"), false);
            CloudAccount.Current.DeleteAccount(password.text, (ok, msg) =>
            {
                busy = false;
                if (ok)
                {
                    // also when the card was closed meanwhile: the old password must not keep guarding the settings
                    ParentLock.EnterGuestMode(ProfileStore.Default.Data);
                    ProfileStore.Default.Save();
                }
                if (this == null) return;
                if (!ok)
                {
                    if (!CloudAccount.Current.IsSignedIn) Refresh();
                    string key = CloudErrors.Key(msg);
                    Status(Loc.Get(key == "cloud.err.wrong" ? "cloud.delete_wrong" : key), true);
                    return;
                }
                deleteStep = DeleteStep.None;
                mode = Mode.SignIn;
                typedEmail = "";
                Refresh();
                Status(Loc.Get("cloud.deleted"), false);
            });
        }
    }
}
