using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Keeps a canvas the same size relative to the screen's SHORT side in both orientations: portrait = 1080 units
    /// wide (height grows: 1920 on a 9:16 phone, 1440 on an iPad), landscape = 1080 units tall (width grows).
    /// So text stays readable on a landscape phone, and anything laid out in a 1080 × 1080 centre square always fits;
    /// taller fixed cards add <see cref="UiFit"/>. Added by <see cref="UiKit.Canvas"/> (and SlopeUI).
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    public class UiScreenScaler : MonoBehaviour
    {
        public const float Short = 1080f, Long = 1920f;
        CanvasScaler scaler;
        int w, h;

        public static bool Portrait => Screen.height >= Screen.width;

        public static UiScreenScaler Attach(CanvasScaler s)
        {
            var u = s.GetComponent<UiScreenScaler>() ?? s.gameObject.AddComponent<UiScreenScaler>();
            u.scaler = s;
            u.Apply();
            return u;
        }

        void Awake() { if (scaler == null) scaler = GetComponent<CanvasScaler>(); }

        void Update()
        {
            if (Screen.width != w || Screen.height != h) Apply();
        }

        void Apply()
        {
            w = Screen.width; h = Screen.height;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            if (Portrait) { scaler.referenceResolution = new Vector2(Short, Long); scaler.matchWidthOrHeight = 0f; }
            else { scaler.referenceResolution = new Vector2(Long, Short); scaler.matchWidthOrHeight = 1f; }
        }
    }
}
