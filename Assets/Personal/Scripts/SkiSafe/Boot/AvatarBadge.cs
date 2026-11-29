using System;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// A profile avatar drawn as a coloured disc with the animal's name (placeholder until real animal art).
    /// Used by the boot picker, the avatar creator and the map.
    /// </summary>
    public static class AvatarBadge
    {
        public static string NameKey(AvatarAnimal a) => "avatar." + a.ToString().ToLowerInvariant();

        /// <summary>Disc button of an avatar; <paramref name="ring"/> = selection ring image (enable to highlight).</summary>
        public static Button Create(RectTransform parent, ProfileAvatar avatar, float size, Action onClick, out Image ring)
        {
            var root = UiKit.Box(parent, "Avatar " + avatar, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            var ringRt = UiKit.Fill(root, "Ring");
            ringRt.offsetMin = new Vector2(-12, -12);
            ringRt.offsetMax = new Vector2(12, 12);
            ring = UiKit.Image(ringRt, UiKit.Gold, UiSprites.Circle);
            ring.enabled = false;
            var disc = UiKit.Image(UiKit.Fill(root, "Disc"), AvatarPalette.Get(avatar.color), UiSprites.Circle, true);   // above the ring
            var b = root.gameObject.AddComponent<Button>();
            b.targetGraphic = disc;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            var t = UiKit.Text(root, Loc.Get(NameKey(avatar.animal)), Mathf.RoundToInt(size * 0.2f), Color.white);
            t.rectTransform.offsetMin = new Vector2(10, 10);
            t.rectTransform.offsetMax = new Vector2(-10, -10);
            UiText.Outline(t, new Color(0, 0, 0, 0.45f));
            return b;
        }
    }
}
