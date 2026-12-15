using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Where Pip pops out of a tapped level icon (screen pixels). Pip is drawn under the Map's UI, so the disc, number
    /// badge, label and stars stay in front: he ends up mostly behind the disc, shifted to one side and up, so only his
    /// head and the top of his body show above its top-right (user: "just pop his head out, diagonally"). Pure, so it is testable.
    /// </summary>
    public static class PipPop
    {
        /// <summary>Pip's height as a share of the disc's.</summary>
        public const float HeightShare = 1.2f;
        /// <summary>Half Pip's width, flippers out, as a share of his height.</summary>
        public const float HalfWidthShare = 0.43f;
        /// <summary>Feet offset from the disc centre, in disc heights: sideways (toward <c>side</c>) and down (so his head clears the disc's top by ~0.4).</summary>
        public const float SideShift = 0.3f, FeetDrop = 0.3f;

        /// <summary>
        /// Feet position and side (+1 = screen-right, −1 = left, used near the right edge). The head + hop stay inside
        /// <paramref name="safe"/> and so does the outer flipper tip.
        /// </summary>
        public static Vector2 FeetTarget(Vector2 discCenter, float discHeight, float pipHeight, Rect safe, out int side)
        {
            float reach = discHeight * SideShift + pipHeight * HalfWidthShare;       // centre to the outer flipper tip
            side = discCenter.x + reach > safe.xMax ? -1 : 1;
            if (side < 0 && discCenter.x - reach < safe.xMin) side = discCenter.x < safe.center.x ? 1 : -1;
            float x = discCenter.x + side * discHeight * SideShift;
            x = Mathf.Clamp(x, safe.xMin + pipHeight * HalfWidthShare, Mathf.Max(safe.xMin + pipHeight * HalfWidthShare, safe.xMax - pipHeight * HalfWidthShare));
            float y = discCenter.y - discHeight * FeetDrop;
            y = Mathf.Min(y, safe.yMax - pipHeight * 1.2f);                             // head + spring stay on screen
            y = Mathf.Max(y, safe.yMin - pipHeight * 0.5f);
            return new Vector2(x, y);
        }

        /// <summary>True when Pip (feet at <paramref name="feet"/>) only shows above the disc's top / beside it: his feet are behind the disc.</summary>
        public static bool FeetBehindDisc(Vector2 feet, Vector2 discCenter, float discHeight) =>
            Vector2.Distance(feet, discCenter) < discHeight * 0.5f;
    }
}
