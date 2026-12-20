using System;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// A profile avatar: the animal's portrait (<c>Resources/SkiSafe/Menu/avatar_&lt;animal&gt;</c>, cut by
    /// <c>Tools/menu/slice_avatars.py</c>) inside a glossy ring in the profile colour. An animal without a picture
    /// (Owl, kept for old saves) is the coloured disc with its name. Used by the boot picker, the creator and the map.
    /// </summary>
    public static class AvatarBadge
    {
        /// <summary>Portrait size inside the coloured ring, as a share of the badge.</summary>
        public const float PictureShare = 0.84f;

        /// <summary>Animals a new player can pick (the ones with a picture), in picker order.</summary>
        public static readonly AvatarAnimal[] Pickable =
        {
            AvatarAnimal.Fox, AvatarAnimal.Bear, AvatarAnimal.Rabbit, AvatarAnimal.Penguin,
            AvatarAnimal.Moose, AvatarAnimal.Beaver, AvatarAnimal.Raccoon, AvatarAnimal.Deer,
        };

        public static string NameKey(AvatarAnimal a) => "avatar." + a.ToString().ToLowerInvariant();
        public static string PicturePath(AvatarAnimal a) => "SkiSafe/Menu/avatar_" + a.ToString().ToLowerInvariant();
        public static Sprite Picture(AvatarAnimal a) => Resources.Load<Sprite>(PicturePath(a));

        /// <summary>The animal's round portrait filling <paramref name="parent"/> (inset), or null when it has none.</summary>
        public static Image AddPicture(RectTransform parent, AvatarAnimal a, float inset)
        {
            var sprite = Picture(a);
            if (sprite == null) return null;
            var rt = UiKit.Fill(parent, "Picture");
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            var img = UiKit.Image(rt, Color.white, sprite);
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Disc button of an avatar; <paramref name="ring"/> = selection ring image (enable to highlight).</summary>
        public static Button Create(RectTransform parent, ProfileAvatar avatar, float size, Action onClick, out Image ring)
        {
            var root = UiKit.Box(parent, "Avatar " + avatar, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            var ringRt = UiKit.Fill(root, "Ring");
            ringRt.offsetMin = new Vector2(-12, -12);
            ringRt.offsetMax = new Vector2(12, 12);
            ring = UiKit.Image(ringRt, Color.white, UiSprites.Disc(UiTheme.Gold));
            ring.enabled = false;
            var disc = UiKit.Image(UiKit.Fill(root, "Disc"), Color.white, UiSprites.Disc(AvatarPalette.Get(avatar.color)), true);   // above the ring
            var b = root.gameObject.AddComponent<Button>();
            b.targetGraphic = disc;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            UiPress.Add(root.gameObject);
            if (AddPicture(root, avatar.animal, size * (1 - PictureShare) * 0.5f) != null) return b;
            var t = UiKit.Text(root, Loc.Get(NameKey(avatar.animal)), Mathf.RoundToInt(size * 0.2f), Color.white);
            t.rectTransform.offsetMin = new Vector2(12, 16);
            t.rectTransform.offsetMax = new Vector2(-12, -4);
            UiText.Style(t, UiTextStyle.Title);
            return b;
        }
    }
}
