using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Where and how Pip pops out of a tapped level icon (screen pixels). Pip is drawn under the Map's UI, so the disc, number
    /// badge, label and stars stay in front. His body is tilted <see cref="TiltDegrees"/>° clockwise on screen (feet → head
    /// points up-right at 45°; counter-clockwise, up-left, near the right edge) and he springs out along that same axis from
    /// behind the disc, so his head, flippers and upper body show (user: "turn the penguin sideways, 45° clockwise, pop out
    /// at the same 45°"). Pure, so it is testable.
    /// </summary>
    public static class PipPop
    {
        /// <summary>Pip's height as a share of the disc's.</summary>
        public const float HeightShare = 1.2f;
        /// <summary>Half Pip's width, flippers out, as a share of his height.</summary>
        public const float HalfWidthShare = 0.43f;
        /// <summary>Clockwise tilt on screen (the body axis points this many degrees right of straight up).</summary>
        public const float TiltDegrees = 45f;
        /// <summary>How far his head top ends beyond the disc centre along the axis, in disc heights (the disc's radius is 0.5), plus the spring's overshoot.
        /// 1.2 = his feet at the disc centre, so the whole head and the flung-out flippers clear the disc (user: "head fully visible").</summary>
        public const float ReachShare = 1.2f, OvershootShare = 0.2f;
        /// <summary>His chin, as a share of his height from the feet (the head is the top ~35 %).</summary>
        public const float ChinShare = 0.62f;
        /// <summary>Half the head's width as a share of Pip's height.</summary>
        const float HeadHalfWidth = 0.2f;

        public struct Plan
        {
            public Vector2 feet;      // screen px
            public Vector2 axis;      // unit vector feet → head on screen
            public int side;          // +1 = up-right (clockwise tilt), −1 = up-left
            public float roll;        // degrees about Pip's forward axis: + = clockwise on screen
            public float reach;       // head top beyond the disc centre along the axis, px
        }

        /// <summary>
        /// The pop plan: feet behind the disc on the axis through its centre, head top <see cref="ReachShare"/> beyond it.
        /// Near the right edge it mirrors to up-left; the head (incl. the spring's overshoot) stays inside <paramref name="safe"/>.
        /// </summary>
        public static Plan For(Vector2 discCenter, float discHeight, float pipHeight, Rect safe)
        {
            float reach = discHeight * ReachShare, over = discHeight * OvershootShare;
            float rad = TiltDegrees * Mathf.Deg2Rad;
            Vector2 axisR = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
            float tipDx = axisR.x * (reach + over) + pipHeight * HeadHalfWidth;
            int side = discCenter.x + tipDx > safe.xMax ? -1 : 1;
            if (side < 0 && discCenter.x - tipDx < safe.xMin) side = discCenter.x < safe.center.x ? 1 : -1;
            var axis = new Vector2(axisR.x * side, axisR.y);
            // keep the head on screen: show a little less of him if the top would be cut off
            float shown = reach;
            float topY = discCenter.y + axis.y * (shown + over) + pipHeight * HeadHalfWidth;
            if (topY > safe.yMax) shown = Mathf.Max(discHeight * 0.5f + pipHeight * (1f - ChinShare), (safe.yMax - pipHeight * HeadHalfWidth - discCenter.y) / axis.y - over);
            return new Plan
            {
                axis = axis, side = side, roll = TiltDegrees * side, reach = shown,
                feet = discCenter + axis * (shown - pipHeight),      // head top = feet + axis × pipHeight = centre + axis × shown
            };
        }

        /// <summary>True when Pip's feet are hidden behind the disc.</summary>
        public static bool FeetBehindDisc(Vector2 feet, Vector2 discCenter, float discHeight) =>
            Vector2.Distance(feet, discCenter) < discHeight * 0.5f;
    }
}
