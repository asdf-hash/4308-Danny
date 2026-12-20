using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// The main menu's mountain picture. A camera-space canvas far behind Pip (an overlay canvas would cover the 3D
    /// mascot). The picture always fills the screen; on tall screens it keeps the mountain, on wide ones the fence.
    /// </summary>
    public static class BootBackdrop
    {
        public const string Picture = "SkiSafe/Menu/menu_bg";
        const float Distance = 40f;

        public static void Build(Camera cam)
        {
            var rt = Build(cam, Picture, "Boot Backdrop");
            if (rt != null) Focus(rt);
        }

        /// <summary>A picture filling the screen behind the 3D scene (cropped, never stretched); null if it is missing. Set its pivot to choose the crop.</summary>
        public static RectTransform Build(Camera cam, string picture, string name)
        {
            var tex = Resources.Load<Texture2D>(picture);
            if (cam == null || tex == null) { Log.Warn("ui", "no backdrop picture (Resources/" + picture + ")"); return null; }
            var canvas = new GameObject(name, typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = Distance;
            canvas.sortingOrder = -100;
            var rt = UiKit.Fill(canvas.transform, "Picture");
            var image = rt.gameObject.AddComponent<RawImage>();
            image.texture = tex;
            image.raycastTarget = false;
            var fit = rt.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = (float)tex.width / tex.height;
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            return rt;
        }

        /// <summary>Which part survives the crop: the pivot is the point of the picture that stays put.</summary>
        public static void Focus(RectTransform picture) =>
            picture.pivot = new Vector2(UiScreenScaler.Portrait ? 0.58f : 0.35f, 0.6f);
    }
}
