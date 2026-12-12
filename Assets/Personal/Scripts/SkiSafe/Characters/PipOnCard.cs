using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Results screens: keeps Pip standing on the top edge of the results card (a screen-space UI rect), so the 3 star
    /// celebration happens "on top of the menu". Pip is a 3D object, so every frame (after the camera moved) it is put
    /// at the card's top centre, a fixed distance in front of the camera, sized to the space above the card, facing the
    /// camera. Finds the card by name once it is active ("Results Card", or "Card" under "Results" in Gear Up).
    /// <see cref="Release"/> (LessonBase.PlacePip) hands Pip back to the lesson.
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.Camera + 50)]
    public class PipOnCard : MonoBehaviour
    {
        const float Distance = 4f;
        public Camera cam;
        RectTransform card;
        readonly Vector3[] corners = new Vector3[4];

        public static PipOnCard Attach(Transform pip, Camera cam)
        {
            var c = pip.GetComponent<PipOnCard>();
            if (c == null) c = pip.gameObject.AddComponent<PipOnCard>();
            c.cam = cam;
            c.card = null;
            c.enabled = true;
            return c;
        }

        public void Release() { card = null; enabled = false; }

        static RectTransform FindCard()
        {
            var go = GameObject.Find("Results Card");
            if (go != null) return go.GetComponent<RectTransform>();
            var r = GameObject.Find("Results");
            var c = r != null ? r.transform.Find("Stack/Card") ?? r.transform.Find("Card") : null;
            if (c == null && r != null) foreach (var rt in r.GetComponentsInChildren<RectTransform>()) if (rt.name == "Card") { c = rt; break; }
            return c != null ? c as RectTransform : null;
        }

        void LateUpdate()
        {
            if (cam == null) return;
            if (card == null || !card.gameObject.activeInHierarchy)
            {
                card = FindCard();
                if (card == null) return;
                LessonBase.PipPlacedFrame = Time.frameCount;       // arriving on the card is not motion
            }
            card.GetWorldCorners(corners);                    // overlay canvas: world = screen pixels
            float top = Mathf.Max(corners[1].y, corners[2].y), cx = (corners[0].x + corners[2].x) * 0.5f;
            float space = Screen.height - top;
            float px = Mathf.Clamp(space / 1.75f, 90f, Screen.height * 0.3f);   // room for the hops
            float wpp = cam.orthographic ? 2f * cam.orthographicSize / Screen.height
                                         : 2f * Distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
            var feet = cam.ScreenToWorldPoint(new Vector3(cx, top + 4f, Distance));
            Vector3 face = -cam.transform.forward; face.y = 0;
            transform.SetPositionAndRotation(feet, Quaternion.LookRotation(face.sqrMagnitude > 0.001f ? face : Vector3.back));
            transform.localScale = Vector3.one * (px * wpp / PipBuilder.ModelHeight);
            var idle = GetComponent<PipIdle>();
            if (idle != null) idle.Rebase();
        }
    }
}
