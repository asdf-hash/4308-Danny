using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// New player (opened by a grown-up after the parent gate): pick an animal, a colour and an age group,
    /// and optionally type a name. Avatars already used on this device can't be picked again.
    /// </summary>
    public class AvatarCreator : MonoBehaviour
    {
        const string Area = "avatar.create";

        Action<ProfileData> done;
        AvatarAnimal animal = AvatarAnimal.Fox;
        int color;
        AgeTier tier = AgeTier.Little;
        int character = 1; // 1 = first skier, 2 = second (never named on screen)
        readonly List<(int id, Image ring)> skierButtons = new List<(int, Image)>();
        readonly List<(AvatarAnimal a, Image ring)> animalButtons = new List<(AvatarAnimal, Image)>();
        readonly List<(int c, Image ring, Button b)> colorButtons = new List<(int, Image, Button)>();
        Button littleButton, bigButton;
        RectTransform preview;
        Button create;
        TMP_InputField nameField;

        public static AvatarCreator Open(Action<ProfileData> onDone)
        {
            var canvas = UiKit.Canvas("[SkiSafe New Player]", 50);
            var c = canvas.gameObject.AddComponent<AvatarCreator>();
            c.done = onDone;
            c.Build();
            return c;
        }

        void Build()
        {
            Log.State(Area, "closed", "open");
            UiKit.Blocker(transform);
            var card = UiKit.Box(transform, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 1260));
            UiKit.Fit(card);
            UiKit.Panel(card);
            UiKit.TitleTab(card, Loc.Get("boot.new_player"), UiKit.Blue, 600, 116);

            // animals: 4 x 2 portraits, gold ring on the chosen one
            var animals = AvatarBadge.Pickable;
            for (int i = 0; i < animals.Length; i++)
            {
                var a = animals[i];
                var cell = UiKit.Box(card, "Animal " + a, new Vector2(0.5f, 1), new Vector2(-345 + (i % 4) * 230, -215 - (i / 4) * 150), new Vector2(130, 130));
                var ringRt = UiKit.Fill(cell, "Ring");
                ringRt.offsetMin = new Vector2(-10, -10);
                ringRt.offsetMax = new Vector2(10, 10);
                var ring = UiKit.Image(ringRt, Color.white, UiSprites.Disc(UiTheme.Gold));
                var disc = UiKit.Image(UiKit.Fill(cell, "Disc"), Color.white, UiSprites.Disc(UiTheme.Cream), true);
                if (AvatarBadge.AddPicture(cell, a, 7) == null)
                    UiKit.Text(cell, Loc.Get(AvatarBadge.NameKey(a)), 30, UiTheme.Ink);
                var b = cell.gameObject.AddComponent<Button>();
                b.targetGraphic = disc;
                UiPress.Add(cell.gameObject);
                b.onClick.AddListener(() => { animal = a; Refresh(); });
                animalButtons.Add((a, ring));
            }

            // colours
            for (int c = 0; c < AvatarPalette.Count; c++)
            {
                int ci = c;
                float x = (c - (AvatarPalette.Count - 1) * 0.5f) * 110f;
                var cell = UiKit.Box(card, "Colour " + c, new Vector2(0.5f, 1), new Vector2(x, -520), new Vector2(90, 90));
                var ringRt = UiKit.Fill(cell, "Ring");
                ringRt.offsetMin = new Vector2(-14, -14);
                ringRt.offsetMax = new Vector2(14, 14);
                var ring = UiKit.Image(ringRt, Color.white, UiSprites.Disc(UiTheme.Gold));
                // the disc is a sibling drawn after (above) the ring, so the ring shows as an outline around it
                var disc = UiKit.Image(UiKit.Fill(cell, "Disc"), Color.white, UiSprites.Disc(AvatarPalette.Get(c)), true);
                var b = cell.gameObject.AddComponent<Button>();
                b.targetGraphic = disc;
                UiPress.Add(cell.gameObject);
                b.onClick.AddListener(() => { color = ci; Refresh(); });
                colorButtons.Add((c, ring, b));
            }

            // age group
            littleButton = TierButton(card, -230, AgeTier.Little, "settings.tier.little");
            bigButton = TierButton(card, 230, AgeTier.Big, "settings.tier.big");

            // skier: two pictures, no words
            for (int k = 1; k <= 2; k++)
            {
                int id = k;
                var cell = UiKit.Box(card, "Skier " + id, new Vector2(0.5f, 1), new Vector2(id == 1 ? -130 : 130, -880), new Vector2(190, 190));
                var ringRt = UiKit.Fill(cell, "Ring");
                ringRt.offsetMin = new Vector2(-10, -10);
                ringRt.offsetMax = new Vector2(10, 10);
                var ring = UiKit.Image(ringRt, Color.white, UiSprites.Disc(UiTheme.Gold));
                var disc = UiKit.Image(UiKit.Fill(cell, "Disc"), Color.white, UiSprites.Disc(id == 1 ? UiTheme.Cream : UiTheme.Cream), true);
                var pic = Resources.Load<Sprite>("SkiSafe/Menu/" + (id == 1 ? "skier_girl" : "skier_boy"));   // faces cut from the character sheets
                if (pic != null)
                {
                    var face = UiKit.Fill(cell, "Portrait");   // inside the disc's rim and lip
                    face.offsetMin = new Vector2(14, 18);
                    face.offsetMax = new Vector2(-14, -10);
                    UiKit.Image(face, Color.white, pic);
                }
                var b = cell.gameObject.AddComponent<Button>();
                b.targetGraphic = disc;
                UiPress.Add(cell.gameObject);
                b.onClick.AddListener(() => { character = id; Refresh(); });
                skierButtons.Add((id, ring));
            }

            var nameBox = UiKit.Box(card, "Name", new Vector2(0.5f, 1), new Vector2(0, -1028), new Vector2(620, 84));
            nameField = NameField.Make(nameBox, Loc.Get("boot.name_hint"));

            preview = UiKit.Box(card, "Preview", new Vector2(0.5f, 0), new Vector2(-330, 120), new Vector2(160, 160));
            var cancel = UiKit.Box(card, "Cancel", new Vector2(0.5f, 0), new Vector2(-20, 120), new Vector2(260, 120));
            UiKit.Button(cancel, UiKit.Neutral, Loc.Get("ui.cancel"), 44, () => Close(null), UiIcon.Close);
            var ok = UiKit.Box(card, "Create", new Vector2(0.5f, 0), new Vector2(290, 120), new Vector2(320, 120));
            create = UiKit.Button(ok, UiKit.Green, Loc.Get("boot.create"), 48, Create, UiIcon.Check);

            // first free avatar as the starting choice
            var store = ProfileStore.Default;
            for (int c = 0; c < AvatarPalette.Count && store.IsAvatarTaken(new ProfileAvatar(animal, color)); c++) color = c;
            Refresh();
        }

        Button TierButton(RectTransform card, float x, AgeTier t, string key)
        {
            var cell = UiKit.Box(card, "Tier " + t, new Vector2(0.5f, 1), new Vector2(x, -680), new Vector2(420, 120));
            return UiKit.Button(cell, UiKit.Neutral, Loc.Get(key), 44, () => { tier = t; Refresh(); });
        }

        void Refresh()
        {
            var store = ProfileStore.Default;
            foreach (var (a, ring) in animalButtons) ring.enabled = a == animal;
            foreach (var (c, ring, b) in colorButtons)
            {
                bool taken = store.IsAvatarTaken(new ProfileAvatar(animal, c));
                b.interactable = !taken;
                ring.enabled = c == color;
            }
            foreach (var (id, ring) in skierButtons) ring.enabled = id == character;
            UiKit.Recolor(littleButton, tier == AgeTier.Little ? UiKit.Green : UiKit.Neutral);
            UiKit.Recolor(bigButton, tier == AgeTier.Big ? UiKit.Blue : UiKit.Neutral);
            for (int i = preview.childCount - 1; i >= 0; i--) Destroy(preview.GetChild(i).gameObject);
            AvatarBadge.Create(preview, new ProfileAvatar(animal, color), 160, null, out _);
            create.interactable = !store.IsAvatarTaken(new ProfileAvatar(animal, color)) && !store.IsFull;
        }

        void Create()
        {
            var p = ProfileStore.Default.Create(new ProfileAvatar(animal, color), tier, Loc.Current);
            if (p == null) { Refresh(); return; }
            p.character = character;
            p.name = ProfileName.Clean(nameField.text);
            ProfileStore.Default.Save();
            Close(p);
        }

        void Close(ProfileData p)
        {
            Log.State(Area, "open", p != null ? "created " + p.id : "cancelled");
            done?.Invoke(p);
            Destroy(gameObject);
        }
    }
}
