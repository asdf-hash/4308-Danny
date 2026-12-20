using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// The level selector's art (pure, no Unity objects): the painted mountain (<c>Resources/SkiSafe/Menu/map_bg</c>,
    /// 1672 × 941, cut by <c>Tools/menu/slice_map.py</c>) and one round icon per lesson (<c>map_icon_&lt;id&gt;</c>).
    /// Spots sit on the painted trail: <see cref="TrailPoints"/> are picture coordinates (0..1, origin bottom left),
    /// from the bottom of the trail up to the lodge, one per <see cref="LessonCatalog.Spots"/> entry.
    /// </summary>
    public static class MapArt
    {
        public const string Picture = "SkiSafe/Menu/map_bg";
        public const string IconPrefix = "SkiSafe/Menu/map_icon_";
        /// <summary>"Ski Map" title badge (top left), cut by <c>Tools/menu/cut_white.py</c>; missing = text title tab.</summary>
        public const string TitleBadge = "SkiSafe/Menu/map_title";
        public const float PictureAspect = 1672f / 941f;

        /// <summary>The point of the picture that stays put when it is cropped to fill the screen (kept: the trail).</summary>
        public static readonly Vector2 Focus = new Vector2(0.55f, 0.45f);

        /// <summary>Trail spots in the painted picture (pixels from its top left / 1672 × 941), bottom of the trail first.</summary>
        static readonly Vector2[] TrailPixels =
        {
            new Vector2(1045, 836),   // the bottom of the trail
            new Vector2(688, 688),    // first bend, left
            new Vector2(1158, 514),   // right
            new Vector2(723, 396),    // left
            new Vector2(1097, 287),   // right
            new Vector2(923, 187),    // the top, just below the lodge
        };

        public static Vector2 TrailPoint(int i)
        {
            var p = TrailPixels[Mathf.Clamp(i, 0, TrailPixels.Length - 1)];
            return new Vector2(p.x / 1672f, 1f - p.y / 941f);
        }

        public static int TrailCount => TrailPixels.Length;

        /// <summary>
        /// Where picture point <paramref name="uv"/> lands on a screen of <paramref name="screenAspect"/> (width / height),
        /// as screen fractions (0..1), when the picture fills the screen (cropping the overflow) with
        /// <paramref name="focus"/> pinned to the same screen fraction (how <c>AspectRatioFitter.EnvelopeParent</c> with
        /// that pivot places it).
        /// </summary>
        public static Vector2 ToScreen(Vector2 uv, float screenAspect, Vector2 focus)
        {
            // picture size in screen fractions: covers the screen in both directions
            Vector2 size = screenAspect >= PictureAspect
                ? new Vector2(1f, screenAspect / PictureAspect)
                : new Vector2(PictureAspect / screenAspect, 1f);
            return focus + Vector2.Scale(uv - focus, size);
        }
    }
}
