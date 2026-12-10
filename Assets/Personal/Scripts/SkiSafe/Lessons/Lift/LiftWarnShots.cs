using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 3's "bar coming down" tiles (Big): the kid (<see cref="PoseSnapshots"/>) seated on a copy of a real chair
    /// from the scene (its own safety bar), posed per option: <b>warn</b> (right: sitting back, bar still up, head
    /// turned to the other riders, a speech bubble with "!"), <b>bar_early</b> (pulling the bar down
    /// already, hands on the crossbar), <b>lean_reach</b> (leaning forward, arms up for the raised bar),
    /// <b>stand_reach</b> (standing up off the seat, arm up for the bar). Shot on empty snow right of the loading area,
    /// away from the pole tiles' camera, framed on the kid and its seat.
    /// </summary>
    public static class LiftWarnShots
    {
        /// <summary>Empty flat snow right of the loading area (the pole tiles' camera looks away from here).</summary>
        public static readonly Vector3 Spot = new Vector3(50f, 0f, -8f);
        /// <summary>The kid (and chair) face −X; the kid's right is +Z.</summary>
        public static readonly Quaternion Facing = Quaternion.Euler(0, -90f, 0);
        /// <summary>Bar position per tile (0 = up, 1 = closed).</summary>
        public static float BarDown(string id) => id == LiftRules.BarEarly ? 0.55f : 0f;

        /// <summary>Seated kid's root (skis) in chair space: like the riding kid in lessons 3 / 4.</summary>
        static Vector3 RootLocal(float scale) =>
            new Vector3(LiftChairGeo.KidSeatX, LiftChairGeo.SeatTopY - 0.45f * scale, LiftChairGeo.SeatFrontZ - LiftChairGeo.KidLegBackZ * scale);

        /// <summary>A chair-space point in the kid's character space.</summary>
        static Vector3 Char(Vector3 chairLocal, float scale) => (chairLocal - RootLocal(scale)) / scale;

        public static SkierPose PoseFor(string id, Vector3 hipsBind, float scale)
        {
            float seatTop = Char(new Vector3(LiftChairGeo.KidSeatX, LiftChairGeo.SeatTopY, 0), scale).y;
            Vector3 hips = LiftPoses.HipsOnSeat(Char(LiftChairGeo.KidSeatLocal, scale), hipsBind);
            Vector3 bar = Char(new Vector3(LiftChairGeo.KidSeatX, 0, 0) + LiftChairGeo.BarEnd(LiftChairGeo.BarAngle(BarDown(id))), scale);
            SkierPose p;
            switch (id)
            {
                case LiftRules.BarEarly:     // already pulling the bar down
                    p = LiftPoses.HoldBar(hips, seatTop, bar);
                    p.head = new Vector3(12f, 0, 0);
                    return p;
                case LiftRules.LeanReach:    // tipping forward off the seat, both arms up and forward
                    p = LiftPoses.Seated(hips + new Vector3(0, 0, 0.08f), seatTop);
                    p.hipsTilt = new Vector3(8f, 0, 0);
                    p.spineTilt = new Vector3(28f, 0, 0);
                    p.handL = new Vector3(-0.16f, 0.9f, 0.42f); p.handLWeight = 1f;   // arms stretched out ahead
                    p.handR = new Vector3(0.16f, 0.9f, 0.42f); p.handRWeight = 1f;
                    p.head = new Vector3(-28f, 0, 0);                                  // looking ahead, not down
                    return p;
                case LiftRules.StandReach:   // stood up in front of the seat, right arm up for the bar
                    p = LiftPoses.Stand;
                    p.handR = new Vector3(0.14f, 1.32f, -0.05f); p.handRWeight = 1f;
                    p.head = new Vector3(-25f, 0, 0);
                    return p;
                default:                     // warn: sitting back against the backrest, hands on the thighs, bar still up (the bubble says it)
                    p = LiftPoses.Seated(hips + new Vector3(0, 0, -0.1f), seatTop);
                    p.hipsTilt = new Vector3(-18f, 0, 0);
                    p.spineTilt = new Vector3(-12f, 0, 0);
                    p.head = new Vector3(-4f, -20f, 0);
                    return p;
            }
        }

        /// <summary>From the kid toward the camera: front-right, a little up (side-on for the standing kid).</summary>
        /// <remarks>Arms: lean_reach (both out ahead), stand_reach (right up), bar_early (on the crossbar), warn (on the thighs, sitting back).</remarks>
        public static Vector3 ViewDir(string id)
        {
            Vector3 fwd = Facing * Vector3.forward, right = Facing * Vector3.right;
            if (id == LiftRules.StandReach || id == LiftRules.LeanReach) return right * 2.6f + fwd * 2.2f + Vector3.up * 0.6f;
            return right * 1.4f + fwd * 3f + Vector3.up * 0.9f;
        }

        /// <summary>The tile set; <paramref name="chairSource"/> = a chair of the scene's lift (copied, with its bar).</summary>
        public static PoseSnapshots Create(GameObject skierPrefab, float scale, Transform chairSource, Material bubbleMat, Material markMat)
        {
            PoseSnapshots shots = null;
            Transform chair = null, bar = null, bubble = null;
            Vector3 lastView = Vector3.back;

            Bounds FrameOn()
            {
                var b = new Bounds(shots.Kid.position, Vector3.zero);
                foreach (var r in shots.Kid.GetComponentsInChildren<Renderer>()) if (r.enabled) b.Encapsulate(r.bounds);
                if (chair != null)
                {
                    var span = LiftChairGeo.KidSeatSpan;
                    foreach (var c in new[] {
                        new Vector3(span.x - 0.1f, LiftChairGeo.SeatTopY - 0.15f, LiftChairGeo.BackZ),
                        new Vector3(span.y + 0.1f, LiftChairGeo.SeatTopY + 0.6f, LiftChairGeo.SeatFrontZ) })
                        b.Encapsulate(chair.TransformPoint(c));
                }
                if (bubble != null && bubble.gameObject.activeSelf) b.Encapsulate(bubble.position + Vector3.up * 0.15f);
                return b;
            }

            PoseSnapshots.Shot Shot(string id)
            {
                lastView = ViewDir(id);
                var hipsBind = shots != null && shots.Rig != null ? shots.Rig.HipsBind : new Vector3(0, LiftChairGeo.SkierHipsY, 0);
                return new PoseSnapshots.Shot
                {
                    pose = PoseFor(id, hipsBind, scale), position = Spot, rotation = Facing, viewDir = lastView, margin = 0.9f, frame = FrameOn,
                };
            }

            return PoseSnapshots.Create("Lift Warn Snapshots", skierPrefab, scale, LiftRules.WarnOptions, Shot,
                setup: s =>
                {
                    shots = s;
                    SkiStance.Straighten(s.Kid);
                    if (chairSource != null)
                    {
                        var copy = Object.Instantiate(chairSource.gameObject, s.transform);
                        copy.name = "Snapshot Chair";
                        foreach (var c in copy.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                        foreach (var g in copy.GetComponentsInChildren<Glow>()) Object.Destroy(g);
                        chair = copy.transform;
                        chair.rotation = Facing;
                        chair.position = Spot - Facing * RootLocal(scale);
                        bar = chair.Find("Safety Bar");
                    }
                    bubble = MakeBubble(s.transform, bubbleMat, markMat);
                },
                beforeShot: id =>
                {
                    if (bar != null) bar.localRotation = Quaternion.Euler(LiftChairGeo.BarAngle(BarDown(id)), 0, 0);
                    if (bubble == null) return;
                    bool warn = id == LiftRules.Warn;
                    bubble.gameObject.SetActive(warn);
                    if (!warn) return;
                    // up and to the kid's left (toward the other seats), facing the camera
                    Vector3 head = Spot + Facing * new Vector3(-0.35f, 1.3f, -0.1f) * scale;
                    bubble.SetPositionAndRotation(head, Quaternion.LookRotation(-lastView.normalized));
                    bubble.localScale = Vector3.one * scale;
                });
        }

        /// <summary>Placeholder speech bubble: a white oval with a small tail and a red "!" on the camera side.</summary>
        static Transform MakeBubble(Transform parent, Material bubbleMat, Material markMat)
        {
            var root = new GameObject("Speech Bubble").transform;
            root.SetParent(parent, false);
            Part(PrimitiveType.Sphere, "Bubble", root, Vector3.zero, new Vector3(0.36f, 0.28f, 0.05f), bubbleMat);
            Part(PrimitiveType.Sphere, "Bubble Tail", root, new Vector3(0.1f, -0.15f, 0), new Vector3(0.08f, 0.08f, 0.04f), bubbleMat);
            Part(PrimitiveType.Cube, "Mark Line", root, new Vector3(0, 0.03f, -0.03f), new Vector3(0.045f, 0.13f, 0.01f), markMat);
            Part(PrimitiveType.Cube, "Mark Dot", root, new Vector3(0, -0.075f, -0.03f), new Vector3(0.045f, 0.04f, 0.01f), markMat);
            return root;
        }

        static void Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 size, Material m)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
        }
    }
}
