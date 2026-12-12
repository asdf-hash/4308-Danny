using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 3's pole tiles (Big's "how do you hold your poles?"): the kid (<see cref="PoseSnapshots"/>) with the
    /// placeholder <see cref="LiftPoles"/> in each way: both in the right hand (right), wrist straps on (one pole per
    /// hand, tips planted out to the sides, strap bands showing), dragging behind, held up in the air. Shot on empty
    /// snow right of the loading area (beyond the trees, out of every lesson camera), seen from the front-right.
    /// </summary>
    public static class LiftPoleShots
    {
        /// <summary>Empty snow beyond the right-hand trees (x ≤ ~19) on the flat loading-area snow (x ±60, z −34…10).</summary>
        public static readonly Vector3 Spot = new Vector3(40f, 0f, -24f);
        /// <summary>The kid faces −X (back toward the lift); its right is +Z.</summary>
        public static readonly Quaternion Facing = Quaternion.Euler(0, -90f, 0);

        /// <summary>How each tile holds the poles: holder hands, tip direction (body space), outward tilt, straps.</summary>
        public struct Hold
        {
            public bool bothRight, straps;
            public Vector3 tip;
            public float tipOut;
        }

        public static Hold HoldFor(string id)
        {
            switch (id)
            {
                case LiftRules.StrapsOn: return new Hold { straps = true, tip = new Vector3(0, -1f, -0.1f), tipOut = 0.35f };
                case LiftRules.DragPoles: return new Hold { bothRight = true, tip = new Vector3(0, -0.75f, -1f), tipOut = 0.05f };
                case LiftRules.PolesUp: return new Hold { bothRight = true, tip = new Vector3(0.1f, 1f, 0.15f), tipOut = 0f };
                default: return new Hold { bothRight = true, tip = new Vector3(0, -1f, -0.1f), tipOut = 0.18f };    // one hand, held clear of the leg
            }
        }

        public static SkierPose PoseFor(string id)
        {
            var p = LiftPoses.Stand;
            switch (id)
            {
                case LiftRules.DragPoles:   // right hand low and back, poles trailing on the snow
                    p.handR = new Vector3(0.22f, 0.58f, -0.2f); p.handRWeight = 1f;
                    break;
                case LiftRules.PolesUp:     // right hand up over the head
                    p.handR = new Vector3(0.2f, 1.28f, 0.06f); p.handRWeight = 1f;
                    p.head = new Vector3(-12f, 10f, 0);
                    break;
                case LiftRules.OneHand:     // right hand a little out from the leg, so both poles show
                    p.handR = new Vector3(0.3f, 0.64f, 0.06f); p.handRWeight = 1f;
                    break;
                case LiftRules.StrapsOn:    // arms a little out to the sides
                    p.handL = new Vector3(-0.3f, 0.62f, 0.04f); p.handLWeight = 1f;
                    p.handR = new Vector3(0.3f, 0.62f, 0.04f); p.handRWeight = 1f;
                    break;
            }
            return p;
        }

        /// <summary>From the kid toward the camera: front-right and a little up (side-on for the dragging poles).</summary>
        public static Vector3 ViewDir(string id)
        {
            Vector3 fwd = Facing * Vector3.forward, right = Facing * Vector3.right;
            if (id == LiftRules.DragPoles) return right * 3f + fwd * 1f + Vector3.up * 1.1f;      // side-on: poles trailing behind
            if (id == LiftRules.StrapsOn) return right * 0.8f + fwd * 3f + Vector3.up * 1.1f;     // from the front: a pole on each side
            if (id == LiftRules.OneHand) return right * 3f + fwd * 1.6f + Vector3.up * 1.1f;      // from the right: the poles in that hand
            return right * 2.2f + fwd * 2.4f + Vector3.up * 1.1f;
        }

        public static PoseSnapshots.Shot Shot(string id) => new PoseSnapshots.Shot
        {
            pose = PoseFor(id), position = Spot, rotation = Facing, viewDir = ViewDir(id), margin = 0.88f,
        };

        /// <summary>The tile set: placeholder poles (and strap material) following the snapshot kid's hands.</summary>
        public static PoseSnapshots Create(GameObject skierPrefab, float scale, Material shaft, Material dark, Material strap)
        {
            LiftPoles poles = null;
            Transform handL = null, handR = null, body = null;
            return PoseSnapshots.Create("Lift Pole Snapshots", skierPrefab, scale, LiftRules.PoleOptions, Shot,
                setup: s =>
                {
                    body = s.Kid;
                    SkiStance.Straighten(s.Kid);   // parallel skis, like the lesson kid
                    handL = InstructorArmIK.FindDeep(s.Kid, "fingers.L");
                    handR = InstructorArmIK.FindDeep(s.Kid, "fingers.R");
                    poles = LiftPoles.Create(shaft, dark);
                    poles.transform.SetParent(s.transform, false);
                },
                beforeShot: id =>
                {
                    if (poles == null) return;
                    var h = HoldFor(id);
                    poles.TipDir = h.tip;
                    poles.TipOut = h.tipOut;
                    poles.SnapTips();
                    poles.ShowStraps(strap, h.straps);
                    poles.MoveTo(h.bothRight ? handR : handL, handR, body, 0f);
                });
        }
    }
}
