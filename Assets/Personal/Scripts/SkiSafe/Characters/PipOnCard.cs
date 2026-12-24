using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SkiSafe
{
    /// <summary>
    /// Results screens (3 stars): Pip celebrates standing on the top edge of the results card (a screen-space UI rect),
    /// drawn by a camera of his own so the lesson world never sees him and no lesson camera can chase him:
    /// Pip moves to a far-away "stage" on layer <see cref="Layer"/> and an URP **overlay camera** (added to the lesson
    /// camera's stack, culling only that layer) draws him on top of the lesson shot. The lesson camera keeps its normal
    /// results view (its culling mask just drops the layer). The stage camera copies the lesson camera's rotation and
    /// field of view every frame, so Pip is lit from the same direction as the scene and sized by the same lens.
    /// Pip stands at the card's top centre, sized by <see cref="Fit"/> to the room above the card (portrait and landscape): the whole body incl. the highest jump stays on screen.
    /// Finds the card by name once it is active ("Results Card", or "Card" under "Results" in Gear Up). Title screens use it too
    /// (<see cref="LessonBase"/>.PipOnTitle: "Title Card"; not Gear Up, whose tall tips card leaves no room), so Pip fits above the card on any screen shape.
    /// <see cref="Release"/> (LessonBase.PlacePip) hands Pip back to the world. Cost: one more camera pass of ~2000 triangles.
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.Camera + 50)]
    public class PipOnCard : MonoBehaviour
    {
        /// <summary>Highest point of any move above Pip's feet, in Pip heights (star jump 1.1 model units + 10 % stretch + head, with slack).</summary>
        public const float TopReach = 1.75f;
        /// <summary>Widest reach from his centre line, in Pip heights (flippers out + the side hops).</summary>
        public const float SideReach = 0.72f;
        /// <summary>Title screens: Pip only idles (bob, glances), so he needs room for his height plus a little.</summary>
        public const float TitleReach = 1.2f;

        /// <summary>
        /// Pip's size (height in screen px) and feet height so that his whole body, with the highest jump, stays on screen:
        /// as large as <paramref name="cardTop"/> and the screen's top (<paramref name="top"/>, the safe area's) leave room for,
        /// at most 30 % of the screen, narrow enough to stay clear of the top corner buttons. With little room he shrinks
        /// (and stands a little into the card's top edge) rather than being cut off. Pure.
        /// </summary>
        public static void Fit(float screenW, float screenH, float top, float cx, float cardTop, out float px, out float feetY, float reach = TopReach)
        {
            float margin = 0.02f * screenH;
            float corner = 0.21f * Mathf.Min(screenW, screenH);                // MAP / Grown-ups corner buttons
            float byWidth = (Mathf.Min(cx, screenW - cx) - corner) / SideReach;
            float sink = reach > 1.5f ? 0.2f : 0.05f;                           // jumps: may stand up to 0.2 of him into the card
            float byHeight = (top - margin - cardTop) / (reach - sink);
            px = Mathf.Max(8f, Mathf.Min(Mathf.Min(0.3f * screenH, byWidth), byHeight));
            feetY = Mathf.Min(cardTop + 4f, top - margin - reach * px);
        }

        /// <summary>Unity layer of the celebration stage (unnamed user layer; nothing else uses it).</summary>
        public const int Layer = 30;
        const float Distance = 4f;
        static readonly Vector3 Stage = new Vector3(0, -2000f, 0);

        public Camera cam;                       // the lesson camera
        public float reach = TopReach;           // headroom above his feet, in Pip heights (TitleReach on title screens)
        public bool beside;                      // stand to the right of the card instead of on it
        RectTransform card;
        Camera overlay;
        int[] layers;                            // Pip's renderers' layers before the stage
        Transform[] nodes;
        bool staged;
        Vector3 worldPos; float worldYaw, worldScale;   // where Pip stood in the world before the stage
        readonly Vector3[] corners = new Vector3[4];

        public static PipOnCard Attach(Transform pip, Camera cam, float reach = TopReach, bool beside = false)
        {
            var c = pip.GetComponent<PipOnCard>();
            if (c == null) c = pip.gameObject.AddComponent<PipOnCard>();
            c.cam = cam;
            c.reach = reach;
            c.beside = beside;
            c.card = null;
            c.enabled = true;
            return c;
        }

        /// <summary>Where Pip stood in the world (feet at the idle base height, yaw, scale) before moving to the stage; lesson cameras frame this.</summary>
        public bool TryGetWorldStand(out Vector3 pos, out float yaw, out float scale)
        {
            pos = worldPos; yaw = worldYaw; scale = worldScale;
            return staged;
        }

        /// <summary>The camera drawing Pip while he is on the card (tests), else null.</summary>
        public Camera OverlayCamera => staged ? overlay : null;

        public void Release()
        {
            card = null;
            Unstage();
            enabled = false;
        }

        void OnDisable() => Unstage();

        /// <summary>The active results card, else the active title card ("Title Card"); Gear Up results: "Card" under "Results".</summary>
        static RectTransform FindCard()
        {
            foreach (var name in new[] { "Results Card", "Title Card" })
            {
                var go = GameObject.Find(name);
                if (go != null) return go.GetComponent<RectTransform>();
            }
            foreach (var root in new[] { "Results" })
            {
                var r = GameObject.Find(root);
                if (r == null) continue;
                var c = r.transform.Find("Stack/Card") ?? r.transform.Find("Card");
                if (c == null) foreach (var rt in r.GetComponentsInChildren<RectTransform>()) if (rt.name == "Card") { c = rt; break; }
                if (c != null) return c as RectTransform;
            }
            return null;
        }

        void Stageup()
        {
            if (staged || cam == null) return;
            if (overlay == null)
            {
                var go = new GameObject("Pip Overlay Camera");
                overlay = go.AddComponent<Camera>();
                overlay.cullingMask = 1 << Layer;
                overlay.nearClipPlane = 0.3f;
                overlay.farClipPlane = 40f;
                overlay.allowHDR = cam.allowHDR;
                overlay.allowMSAA = cam.allowMSAA;
            }
            var data = overlay.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Overlay;
            var baseData = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = baseData.renderPostProcessing;   // the stack's post effects run once, on the last camera
            cam.cullingMask &= ~(1 << Layer);
            if (!baseData.cameraStack.Contains(overlay)) baseData.cameraStack.Add(overlay);
            overlay.enabled = true;

            var idle0 = GetComponent<PipIdle>();
            worldPos = new Vector3(transform.position.x, idle0 != null ? idle0.baseY : transform.position.y, transform.position.z);
            worldYaw = transform.eulerAngles.y;
            worldScale = transform.localScale.y;
            var rs = GetComponentsInChildren<Renderer>(true);
            layers = new int[rs.Length];
            nodes = new Transform[rs.Length];
            for (int i = 0; i < rs.Length; i++) { nodes[i] = rs[i].transform; layers[i] = rs[i].gameObject.layer; rs[i].gameObject.layer = Layer; }
            var face = GetComponent<PipFaceCamera>();
            if (face != null) face.target = overlay;
            staged = true;
            LessonBase.PipPlacedFrame = Time.frameCount;       // arriving on the stage is not motion
        }

        void Unstage()
        {
            if (!staged) return;
            staged = false;
            if (nodes != null)
                for (int i = 0; i < nodes.Length; i++) if (nodes[i] != null) nodes[i].gameObject.layer = layers[i];
            var face = GetComponent<PipFaceCamera>();
            if (face != null) face.target = null;
            if (overlay != null)
            {
                if (cam != null) cam.GetUniversalAdditionalCameraData().cameraStack.Remove(overlay);
                overlay.enabled = false;
            }
        }

        void BackToWorld()
        {
            if (!staged) return;
            Unstage();
            transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0, worldYaw, 0));
            transform.localScale = Vector3.one * worldScale;
            var idle = GetComponent<PipIdle>();
            if (idle != null) idle.Rebase();
            LessonBase.PipPlacedFrame = Time.frameCount;
        }

        /// <summary><paramref name="c"/>'s perspective lens, shifted (no turn, no skew) so that <paramref name="world"/> appears at <paramref name="viewport"/> (0..1).</summary>
        public static Matrix4x4 ShiftedLens(Camera c, Vector3 world, Vector2 viewport)
        {
            var m = Matrix4x4.Perspective(c.fieldOfView, (float)Screen.width / Screen.height, c.nearClipPlane, c.farClipPlane);
            Vector3 v = Quaternion.Inverse(c.transform.rotation) * (world - c.transform.position);
            m.m02 = m.m00 * v.x / v.z - (viewport.x * 2f - 1f);
            m.m12 = m.m11 * v.y / v.z - (viewport.y * 2f - 1f);
            return m;
        }

        void OnDestroy()
        {
            if (overlay != null) Destroy(overlay.gameObject);
        }

        void LateUpdate()
        {
            if (cam == null) return;
            if (card == null || !card.gameObject.activeInHierarchy)
            {
                card = FindCard();
                if (card == null) { BackToWorld(); return; }   // the card closed (title → play): Pip goes back where he stood
            }
            Stageup();
            if (overlay == null) return;
            // the stage camera copies the lesson camera's look (rotation, lens), far from the world
            overlay.transform.SetPositionAndRotation(Stage, cam.transform.rotation);
            overlay.fieldOfView = cam.fieldOfView;
            overlay.orthographic = cam.orthographic;
            overlay.orthographicSize = cam.orthographicSize;

            card.GetWorldCorners(corners);                    // overlay canvas: world = screen pixels
            float top = Mathf.Max(corners[1].y, corners[2].y), cx = (corners[0].x + corners[2].x) * 0.5f;
            var title = card.parent != null ? card.parent.Find("Title") as RectTransform : null;   // Gear Up: the heading sits above its card
            if (title != null && title.gameObject.activeInHierarchy) { title.GetWorldCorners(corners); top = Mathf.Max(top, corners[1].y, corners[2].y); }
            Fit(Screen.width, Screen.height, Screen.safeArea.yMax, cx, top, out float px, out float feetY, reach);
            if (beside)
            {
                card.GetWorldCorners(corners);
                float right = corners[2].x, room = Screen.width - right;
                px = Mathf.Max(8f, Mathf.Min(0.3f * Screen.height, room * 0.45f / SideReach));   // a little air on both sides
                cx = right + room * 0.5f;
                feetY = (corners[0].y + corners[1].y - px) * 0.5f;   // level with the middle of the card
            }
            float wpp = overlay.orthographic ? 2f * overlay.orthographicSize / Screen.height
                                             : 2f * Distance * Mathf.Tan(overlay.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
            float height = px * wpp;
            Vector3 feet;
            if (overlay.orthographic)
            {
                overlay.ResetProjectionMatrix();
                feet = overlay.ScreenToWorldPoint(new Vector3(cx, feetY, Distance));
            }
            else
            {
                // Pip stands in the middle of the lens and the picture is shifted to the card: placed off centre, the wide
                // lens skews him and he looks turned away whatever his yaw (user: "facing straight at the camera")
                feet = Stage + overlay.transform.forward * Distance + Vector3.down * (height * 0.5f);
                overlay.projectionMatrix = ShiftedLens(overlay, feet, new Vector2(cx / Screen.width, feetY / Screen.height));
            }
            transform.SetPositionAndRotation(feet, PipFaceCamera.Facing(feet, overlay, transform.rotation));
            transform.localScale = Vector3.one * (height / PipBuilder.ModelHeight);
            var idle = GetComponent<PipIdle>();
            if (idle != null) idle.Rebase();
        }
    }
}
