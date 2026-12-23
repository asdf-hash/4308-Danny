using System;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Parent settings (always behind <see cref="ParentGate"/>): profile view and switch, age tier, text on/off,
    /// language, lost-rule variant, level skip, reset progress, delete profile, save code export/import.
    /// Rebuilds its rows after every change. Text always shows here (it is for grown-ups).
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        const string Area = "settings";
        const float RowH = 120;

        /// <summary>The running lesson listens to this to skip ahead; the button is disabled when nobody listens.</summary>
        public static event Action SkipLevelRequested;
        public static event Action Closed;

        public static SettingsPanel Current { get; private set; }

        RectTransform column;
        string armed;   // id of a destructive button waiting for its confirming second tap

        /// <summary>Shows the parent gate, then the settings.</summary>
        public static void OpenWithGate() => ParentGate.Ask(() => Open());

        public static SettingsPanel Open()
        {
            if (Current != null) return Current;
            var canvas = UiKit.Canvas("[SkiSafe Settings]", 55);
            var s = canvas.gameObject.AddComponent<SettingsPanel>();
            s.Build();
            return s;
        }

        void Build()
        {
            Current = this;
            Log.State(Area, "closed", "open");
            UiKit.Blocker(transform);
            var card = UiKit.Rect(transform, "Card", new Vector2(0.04f, 0.03f), new Vector2(0.96f, 0.94f));
            UiKit.Panel(card, UiTheme.Purple);
            UiKit.TitleTab(card, Loc.Get("settings.title"), UiTheme.Purple, 560, 116);
            var close = UiKit.Box(card, "Close", new Vector2(1, 1), new Vector2(-30, -30), new Vector2(120, 120));
            UiKit.IconButton(close, UiKit.Red, UiIcon.Close, Close);
            // rows scroll: in landscape (canvas 1080 tall) they don't all fit
            var view = UiKit.Rect(card, "Scroll", new Vector2(0, 0.01f), new Vector2(1, 1), new Vector2(UiTheme.CardFrame, UiTheme.CardFrame), new Vector2(-UiTheme.CardFrame, -140));
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(1, 1, 1, 0);   // drag anywhere in the list
            column = UiKit.Rect(view, "Rows", new Vector2(0, 1), new Vector2(1, 1));
            column.pivot = new Vector2(0.5f, 1);
            UiKit.Column(column, 14, 30);
            column.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.viewport = view;
            sr.content = column;
            sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 40f;
            Refresh();
        }

        void OnDestroy() { if (Current == this) Current = null; }

        void Refresh()
        {
            for (int i = column.childCount - 1; i >= 0; i--)
            {
                var c = column.GetChild(i).gameObject;
                c.SetActive(false);   // out of the layout now, destroyed at end of frame
                c.transform.SetParent(null, false);
                Destroy(c);
            }
            var store = ProfileStore.Default;
            var p = store.Active;

            if (p == null) Label(Loc.Get("settings.no_profile"));
            else
            {
                Label(Loc.Format("settings.profile", Loc.Get("avatar." + p.avatar.animal.ToString().ToLowerInvariant()),
                    p.TotalStars(), store.Profiles.Count), AvatarPalette.Get(p.avatar.color));
                if (store.Profiles.Count > 1) Buttons(new[] { Loc.Get("settings.switch_profile") }, -1, _ => SwitchProfile(), null, UiIcon.Players);

                Header("settings.tier");
                Buttons(new[] { Loc.Get("settings.tier.little"), Loc.Get("settings.tier.big") }, (int)p.tier,
                    i => Change("tier", () => AgeTierRules.Apply(p, (AgeTier)i)));

                Header("settings.text");
                Buttons(new[] { Loc.Get("settings.on"), Loc.Get("settings.off") }, p.textOn ? 0 : 1,
                    i => Change("textOn", () => p.textOn = i == 0));

                Header("settings.read_aloud");
                Buttons(new[] { Loc.Get("settings.read_aloud.off"), Loc.Get("settings.read_aloud.instructor"), Loc.Get("settings.read_aloud.everything") },
                    (int)AgeTierRules.ReadAloud(p) - 1,
                    i => Change("readAloud", () => p.readAloud = (ReadAloudMode)(i + 1)));

                Header("settings.music");
                Buttons(new[] { Loc.Get("settings.on"), Loc.Get("settings.off") }, p.musicOff ? 1 : 0,
                    i => Change("musicOff", () => p.musicOff = i == 1));

                Header("settings.language");
                var names = new string[LangInfo.All.Length];
                for (int i = 0; i < names.Length; i++) names[i] = LangInfo.NativeName(LangInfo.All[i]);
                Buttons(names, Array.IndexOf(LangInfo.All, p.Lang), i =>
                {
                    Log.Info(Area, "language " + LangInfo.Code(LangInfo.All[i]));
                    ActiveProfile.SetLanguage(LangInfo.All[i]);
                    Rebuild();
                });

                Header("settings.lost_rule");
                Buttons(new[] { Loc.Get(LostRules.Key(p.lostRule) + ".name") }, -1,
                    _ => Change("lostRule", () => p.lostRule = LostRules.Next(p.lostRule)));
            }

            Header("settings.more");
            var skip = Buttons(new[] { Loc.Get("settings.skip_level") }, -1, _ => SkipLevel(), null, UiIcon.Next);
            skip[0].interactable = SkipLevelRequested != null;
            if (p != null)
                Buttons(new[] { Arm("reset", "settings.reset_progress"), Arm("delete", "settings.delete_profile") }, -1, i =>
                {
                    if (i == 0) Confirm("reset", () => { p.ResetProgress(); store.Save(); Log.Info(Area, "progress reset " + p.id); });
                    else Confirm("delete", () => store.Remove(p.id));
                }, UiKit.Red, UiIcon.Retry, UiIcon.Trash);
            bool account = ParentLock.UsesPassword(store.Data);
            if (account)
                Buttons(new[] { Loc.Get("settings.cloud") }, -1, _ => CloudPanel.Open(Rebuild), null, UiIcon.Save);
            if (account)
                Buttons(new[] { Loc.Get("settings.savecode") }, -1, _ => SaveCodePanel.Open(Rebuild), null, UiIcon.Save);
            else
                Buttons(new[] { Loc.Get("settings.savecode"), Loc.Get("settings.change_pin") }, -1, i =>
                {
                    if (i == 0) SaveCodePanel.Open(Rebuild);
                    else ParentGate.ChangePin(null);
                }, null, UiIcon.Save, UiIcon.Lock);
            if (ParentLock.CloudAvailable)
            {
                Header("settings.parent_lock");
                if (account)
                    Buttons(new[] { Loc.Get("settings.use_pin") }, -1, _ => SwitchToGuest(), null, UiIcon.Lock);
                else
                    Buttons(new[] { Loc.Get("settings.use_account") }, -1, _ => CloudPanel.Open(Rebuild, Rebuild), null, UiIcon.Players);
            }
        }

        /// <summary>Full rebuild, e.g. after a language change (titles too).</summary>
        void Rebuild()
        {
            if (this == null) return;
            Destroy(gameObject);
            Current = null;
            Open();
        }

        void Change(string what, Action apply)
        {
            var p = ProfileStore.Default.Active;
            apply();
            Log.Info(Area, what + " changed for " + (p != null ? p.id : "none"));
            ProfileStore.Default.Save();
            armed = null;
            Refresh();
        }

        string Arm(string id, string key) => armed == id ? Loc.Get("settings.tap_again") : Loc.Get(key);

        void Confirm(string id, Action act)
        {
            if (armed != id) { armed = id; Refresh(); return; }
            armed = null;
            act();
            Refresh();
        }

        void SwitchProfile()
        {
            var store = ProfileStore.Default;
            int i = 0;
            for (; i < store.Profiles.Count; i++) if (store.Profiles[i].id == store.Data.activeId) break;
            var next = store.Profiles[(i + 1) % store.Profiles.Count];
            store.SetActive(next.id);
            Loc.Current = next.Lang;
            Rebuild();
        }

        /// <summary>Account -> guest: sign out, drop the password, ask for a new PIN.</summary>
        void SwitchToGuest()
        {
            CloudAccount.Current.SignOut();
            ParentLock.EnterGuestMode(ProfileStore.Default.Data);
            ProfileStore.Default.Save();
            ParentGate.ChangePin(Rebuild);
        }

        void SkipLevel()
        {
            Log.Info(Area, "skip level");
            Close();
            SkipLevelRequested?.Invoke();
        }

        void Close()
        {
            Log.State(Area, "open", "closed");
            Destroy(gameObject);
            Closed?.Invoke();
        }

        // ───────────── row helpers ─────────────

        void Header(string key)
        {
            var row = UiKit.Row(column, key, 60);
            UiKit.Text(row, Loc.Get(key), 44, UiTheme.Darken(UiTheme.Purple, 0.8f), TextAnchor.LowerLeft);
        }

        void Label(string text, Color? swatch = null)
        {
            var row = UiKit.Row(column, "Label", RowH);
            var t = UiKit.Text(row, text, 46, UiKit.Ink, TextAnchor.MiddleLeft);
            if (swatch == null) return;
            var sw = UiKit.Rect(row, "Swatch", new Vector2(0, 0.1f), new Vector2(0, 0.9f));
            sw.sizeDelta = new Vector2(RowH * 0.8f, sw.sizeDelta.y);
            sw.anchoredPosition = new Vector2(RowH * 0.4f, 0);
            UiKit.Image(sw, Color.white, UiSprites.Disc(swatch.Value));
            t.rectTransform.offsetMin = new Vector2(RowH, 0);
        }

        /// <summary>A row of buttons; the selected one is blue, others cream (actions: all blue). Optional icon per button. Returns the buttons.</summary>
        Button[] Buttons(string[] labels, int selected, Action<int> click, Color? color = null, params UiIcon[] icons)
        {
            var row = UiKit.Row(column, "Buttons", RowH);
            var bs = new Button[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                int k = i;
                Color c = color ?? (selected < 0 || i == selected ? UiKit.Blue : UiKit.Neutral);
                var icon = icons != null && i < icons.Length ? icons[i] : UiIcon.None;
                bs[i] = UiKit.Button(UiKit.Cell(row, i, labels.Length), c, labels[i], 46, () => click(k), icon);
            }
            return bs;
        }
    }
}
