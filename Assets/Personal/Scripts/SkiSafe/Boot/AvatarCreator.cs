using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// New player (opened by a grown-up after the parent gate): pick an animal, a colour and an age group.
    /// No typing. Avatars already used on this device can't be picked again.
    /// </summary>
    public class AvatarCreator : MonoBehaviour
    {
        const string Area = "avatar.create";

        Action<ProfileData> done;
        AvatarAnimal animal = AvatarAnimal.Fox;
        int color;
        AgeTier tier = AgeTier.Little;
        readonly List<(AvatarAnimal a, Image ring)> animalRings = new List<(AvatarAnimal, Image)>();
        readonly List<(int c, Image ring, Button b)> colorButtons = new List<(int, Image, Button)>();
        Image littleRing, bigRing;
        RectTransform preview;
        Button create;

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
            var card = UiKit.Box(transform, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 1040));
            UiKit.Fit(card);
            UiKit.Image(card, UiKit.Card);
            UiKit.Text(UiKit.Box(card, "Title", new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(900, 90)), Loc.Get("boot.new_player"), 56, UiKit.Blue);

            // animals: 4 x 2
            var animals = (AvatarAnimal[])Enum.GetValues(typeof(AvatarAnimal));
            for (int i = 0; i < animals.Length; i++)
            {
                var a = animals[i];
                var cell = UiKit.Box(card, "Animal " + a, new Vector2(0.5f, 1), new Vector2(-345 + (i % 4) * 230, -200 - (i / 4) * 150), new Vector2(210, 130));
                var b = UiKit.Button(cell, UiKit.Sky, Loc.Get(AvatarBadge.NameKey(a)), 36, () => { animal = a; Refresh(); });
                var ring = UiKit.Image(UiKit.Rect(cell, "Ring", new Vector2(0, 0), new Vector2(1, 0), new Vector2(10, -10), new Vector2(-10, 0)), UiKit.Gold);
                animalRings.Add((a, ring));
            }

            // colours
            for (int c = 0; c < AvatarPalette.Count; c++)
            {
                int ci = c;
                float x = (c - (AvatarPalette.Count - 1) * 0.5f) * 110f;
                var cell = UiKit.Box(card, "Colour " + c, new Vector2(0.5f, 1), new Vector2(x, -520), new Vector2(90, 90));
                var ringRt = UiKit.Fill(cell, "Ring");
                ringRt.offsetMin = new Vector2(-9, -9);
                ringRt.offsetMax = new Vector2(9, 9);
                var ring = UiKit.Image(ringRt, UiKit.Blue, UiSprites.Circle);
                // the disc is a sibling drawn after (above) the ring, so the ring shows as an outline around it
                var disc = UiKit.Image(UiKit.Fill(cell, "Disc"), AvatarPalette.Get(c), UiSprites.Circle, true);
                var b = cell.gameObject.AddComponent<Button>();
                b.targetGraphic = disc;
                b.onClick.AddListener(() => { color = ci; Refresh(); });
                colorButtons.Add((c, ring, b));
            }

            // age group
            littleRing = TierButton(card, -230, AgeTier.Little, "settings.tier.little");
            bigRing = TierButton(card, 230, AgeTier.Big, "settings.tier.big");

            preview = UiKit.Box(card, "Preview", new Vector2(0.5f, 0), new Vector2(-330, 120), new Vector2(160, 160));
            var cancel = UiKit.Box(card, "Cancel", new Vector2(0.5f, 0), new Vector2(-20, 120), new Vector2(260, 120));
            UiKit.Button(cancel, UiKit.Grey, Loc.Get("ui.cancel"), 44, () => Close(null));
            var ok = UiKit.Box(card, "Create", new Vector2(0.5f, 0), new Vector2(290, 120), new Vector2(320, 120));
            create = UiKit.Button(ok, UiKit.Green, Loc.Get("boot.create"), 48, Create);

            // first free avatar as the starting choice
            var store = ProfileStore.Default;
            for (int c = 0; c < AvatarPalette.Count && store.IsAvatarTaken(new ProfileAvatar(animal, color)); c++) color = c;
            Refresh();
        }

        Image TierButton(RectTransform card, float x, AgeTier t, string key)
        {
            var cell = UiKit.Box(card, "Tier " + t, new Vector2(0.5f, 1), new Vector2(x, -680), new Vector2(420, 120));
            UiKit.Button(cell, t == AgeTier.Little ? UiKit.Green : UiKit.Blue, Loc.Get(key), 44, () => { tier = t; Refresh(); });
            return UiKit.Image(UiKit.Rect(cell, "Ring", new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, -14), new Vector2(-14, -4)), UiKit.Gold);
        }

        void Refresh()
        {
            var store = ProfileStore.Default;
            foreach (var (a, ring) in animalRings) ring.enabled = a == animal;
            foreach (var (c, ring, b) in colorButtons)
            {
                bool taken = store.IsAvatarTaken(new ProfileAvatar(animal, c));
                b.interactable = !taken;
                ring.enabled = c == color;
            }
            littleRing.enabled = tier == AgeTier.Little;
            bigRing.enabled = tier == AgeTier.Big;
            for (int i = preview.childCount - 1; i >= 0; i--) Destroy(preview.GetChild(i).gameObject);
            AvatarBadge.Create(preview, new ProfileAvatar(animal, color), 160, null, out _);
            create.interactable = !store.IsAvatarTaken(new ProfileAvatar(animal, color)) && !store.IsFull;
        }

        void Create()
        {
            var p = ProfileStore.Default.Create(new ProfileAvatar(animal, color), tier, Loc.Current);
            if (p == null) { Refresh(); return; }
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
