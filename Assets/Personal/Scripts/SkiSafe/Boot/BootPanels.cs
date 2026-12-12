using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// The cards that open over the main menu: who is skiing (avatar picker, no typing), settings (language, switch
    /// player) and about. One at a time; rebuilt on a language or profile change.
    /// </summary>
    public class BootPanels
    {
        public enum Card { None, Players, Settings, About }

        readonly Action play;
        Canvas canvas;
        public Card Open { get; private set; }

        public BootPanels(Action play) => this.play = play;

        public void Show(Card card)
        {
            if (canvas != null) UnityEngine.Object.Destroy(canvas.gameObject);
            canvas = null;
            if (card != Open) Log.State("boot.card", Open.ToString(), card.ToString());
            Open = card;
            if (card == Card.None) return;
            canvas = UiKit.Canvas("Boot Card", 12);
            UiKit.Blocker(canvas.transform);
            if (card == Card.Players) Players();
            else if (card == Card.Settings) Settings();
            else About();
        }

        /// <summary>Redraws the open card (language or players changed).</summary>
        public void Refresh() => Show(Open);

        RectTransform Frame(string titleKey, float height)
        {
            var card = UiKit.Box(canvas.transform, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, height));
            UiKit.Fit(card);
            UiKit.Panel(card);
            UiKit.TitleTab(card, Loc.Get(titleKey), UiKit.Blue, 640, 120);
            var close = UiKit.Box(card, "Close", new Vector2(1, 1), new Vector2(-84, -84), new Vector2(100, 100));
            UiKit.IconButton(close, UiKit.Red, UiIcon.Close, () => Show(Card.None));
            return card;
        }

        static RectTransform Line(RectTransform card, string name, float fromTop, float width, float height) =>
            UiKit.Box(card, name, new Vector2(0.5f, 1), new Vector2(0, -fromTop), new Vector2(width, height));

        void Players()
        {
            var card = Frame("boot.who", 900);
            var grid = Line(card, "Players", 440, 940, 420);
            var store = ProfileStore.Default;
            var active = store.Active;
            int n = store.Profiles.Count + (store.IsFull ? 0 : 1), k = 0;
            const int perRow = 4;
            Vector2 Cell(int i)
            {
                int row = i / perRow, rowCount = Mathf.Min(perRow, n - row * perRow);
                return new Vector2((i % perRow - (rowCount - 1) * 0.5f) * 230f, row == 0 ? 95f : -115f);
            }
            foreach (var p in new List<ProfileData>(store.Profiles))
            {
                string id = p.id;
                var slot = UiKit.Box(grid, "Slot " + k, new Vector2(0.5f, 0.5f), Cell(k++), new Vector2(190, 190));
                AvatarBadge.Create(slot, p.avatar, 180, () => Pick(id), out var ring);
                ring.enabled = active != null && active.id == id;
            }
            if (!store.IsFull)
            {
                var slot = UiKit.Box(grid, "Add", new Vector2(0.5f, 0.5f), Cell(k), new Vector2(180, 180));
                UiKit.IconButton(slot, UiKit.Green, UiIcon.Plus, AddPlayer);
                if (store.Profiles.Count == 0)
                    UiKit.Text(UiKit.Box(grid, "FirstTime", new Vector2(0.5f, 0.5f), new Vector2(0, -130), new Vector2(900, 90)), Loc.Get("boot.first_time"), 36, UiKit.Ink);
            }
            var start = UiKit.Button(Line(card, "Start", 780, 620, 150), UiKit.Green, Loc.Get("boot.start"), 72, play, UiIcon.Play);
            start.interactable = active != null;
        }

        void Settings()
        {
            var card = Frame("menu.settings", 620);
            for (int i = 0; i < LangInfo.All.Length; i++)
            {
                var l = LangInfo.All[i];
                var cell = UiKit.Box(card, "Lang " + LangInfo.Code(l), new Vector2(0.5f, 1), new Vector2(-310 + i * 310, -250), new Vector2(290, 110));
                // each language in its own script, no flags; the current one is the blue pill
                UiKit.Button(cell, l == Loc.Current ? UiKit.Blue : UiKit.Neutral, LangInfo.NativeName(l), 44, () => ActiveProfile.SetLanguage(l));
            }
            UiKit.Button(Line(card, "Switch", 440, 620, 120), UiKit.Neutral, Loc.Get("map.switch_player"), 48, () => Show(Card.Players), UiIcon.Players);
        }

        void About()
        {
            var card = Frame("menu.about", 620);
            UiKit.Text(Line(card, "Body", 290, 860, 200), Loc.Get("menu.about.body"), 46, UiKit.Ink);
            UiKit.Text(Line(card, "Credits", 480, 860, 110), Loc.Get("menu.about.credits"), 32, UiKit.Ink);
        }

        void Pick(string id)
        {
            var store = ProfileStore.Default;
            store.SetActive(id);
            var p = store.Active;
            if (p != null && p.Lang != Loc.Current) Loc.Current = p.Lang;   // rebuilds the screen
            else Refresh();
        }

        void AddPlayer()
        {
            ParentGate.Ask(() => AvatarCreator.Open(p =>
            {
                if (p != null && p.Lang != Loc.Current) Loc.Current = p.Lang;
                Refresh();
            }));
        }
    }
}
