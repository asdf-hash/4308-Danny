using UnityEngine;

namespace SkiSafe
{
    /// <summary>Avatar background colours. Index is stored in the save: only append.</summary>
    public static class AvatarPalette
    {
        public static readonly Color32[] Colors =
        {
            new Color32(0xe6, 0x39, 0x46, 255), // red
            new Color32(0xf0, 0x7a, 0x2a, 255), // orange
            new Color32(0xf0, 0xb0, 0x20, 255), // yellow
            new Color32(0x2f, 0xb8, 0x4f, 255), // green
            new Color32(0x2f, 0x8f, 0xf0, 255), // blue
            new Color32(0x8e, 0x5a, 0xd8, 255), // purple
        };

        public static int Count => Colors.Length;

        public static Color32 Get(int index) => Colors[((index % Count) + Count) % Count];
    }
}
