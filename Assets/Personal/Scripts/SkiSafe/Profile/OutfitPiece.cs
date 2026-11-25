using System;

namespace SkiSafe
{
    /// <summary>One customization choice: a slot (jacket, helmet, skis...) with an item, colour and pattern.</summary>
    [Serializable]
    public class OutfitPiece
    {
        public string slot;
        public string item;
        public int color;
        public int pattern;
    }
}
