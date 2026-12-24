using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace SkiSafe
{
    /// <summary>
    /// Stands the skier_2 model up straight. Its bind pose is a ski crouch: spine (Body) leaning ~30° forward,
    /// knees bent, hips at ~64% of the leg length. Every frame, before the rig evaluates: raise the hips
    /// (Bone.002) so the legs are nearly straight, rotate the spine back by <see cref="Straighten"/> degrees, and
    /// solve each leg (leg.X → shin.X → shin.X_end) with Two Bone IK onto the ankle, which stays planted
    /// (the feet hang off separate ik.X bones under the root). <see cref="HeadCorrection"/> lets the head keep its
    /// original tilt instead of leaning back with the spine.
    /// Seated (<see cref="Sit"/>, InstructorPosture.Seated.cs): the hips ease onto a seat point instead, the same leg IK
    /// bends the knees forward onto the planted ankles and the resting hands go to the thighs.
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.Posture)]
    public partial class InstructorPosture : MonoBehaviour
    {
        const string Area = "instructor.posture";

        /// <summary>Degrees the spine is rotated back toward upright (the model leans ~30°).</summary>
        public float Straighten = 24f;
        /// <summary>Seated: share of the way the feet move in from the standing stance to under the hips.</summary>
        public const float SeatedFeetIn = 0.9f;
        /// <summary>How straight the legs get, as a share of their full length (1 = locked knees).</summary>
        public float LegExtension = 0.96f;
        /// <summary>Degrees the upper body (spine) twists around world up, feet staying put (<see cref="Instructor.lockFeet"/>).</summary>
        public float Twist;

        Transform hips, spine, body;
        Vector3 hipsRestPos;
        Quaternion hipsRestRot, spineRestRot;
        Transform head;
        Quaternion spineFrame, headFrame;   // rest rotations in the character's space (body thickness is measured there)
        BodyShape shape;                    // our own model; null = unknown body, hands go where they are told
        float raise;
        Leg legL, legR;

        class Leg { public Transform root, mid, tip, target, hint; public Vector3 ankle; public Quaternion rr, mr; public float thigh, shin; }

        /// <summary>World rotation to apply on top of the head's pose so it doesn't tilt back with the spine.</summary>
        /// The spine was straightened about the body's right and THEN twisted, so the undo turns about the twisted right
        /// (about the plain right the head rolled sideways whenever the upper body was twisted).
        public Quaternion HeadCorrection => spine != null ? Quaternion.AngleAxis(Straighten, Quaternion.AngleAxis(Twist, body.up) * body.right) : Quaternion.identity;

        /// <summary>Adds the posture (and its leg IK layer) to an instructor. Null when the bones aren't there.</summary>
        public static InstructorPosture Build(Transform character)
        {
            var anim = character.GetComponentInChildren<Animator>();
            if (anim == null) return null;
            var root = anim.transform;
            var hips = InstructorArmIK.FindDeep(root, "Bone.002");
            var spine = InstructorArmIK.FindDeep(root, "Body");
            if (hips == null || spine == null) { Log.Warn(Area, "no hips/spine bones: posture off"); return null; }

            var p = root.gameObject.AddComponent<InstructorPosture>();
            p.body = character;
            p.hips = hips; p.spine = spine;
            p.hipsRestPos = hips.localPosition; p.hipsRestRot = hips.localRotation;
            p.spineRestRot = spine.localRotation;
            p.head = InstructorArmIK.FindDeep(root, "head");
            p.spineFrame = Quaternion.Inverse(character.rotation) * spine.rotation;
            if (p.head != null) p.headFrame = Quaternion.Inverse(character.rotation) * p.head.rotation;
            if (character.GetComponent<KidLife>() != null) p.shape = BodyShape.Coach;

            var rigGo = new GameObject("Posture Rig");
            rigGo.transform.SetParent(root, false);
            var rig = rigGo.AddComponent<Rig>();
            rig.weight = 1;
            p.legL = p.MakeLeg(root, rigGo.transform, "L");
            p.legR = p.MakeLeg(root, rigGo.transform, "R");

            // hip raise: how far up the hips can go with the legs at LegExtension of their length
            var lg = p.legL ?? p.legR;
            if (lg != null)
            {
                float len = Vector3.Distance(lg.root.position, lg.mid.position) + Vector3.Distance(lg.mid.position, lg.tip.position);
                Vector3 ankleW = lg.tip.position;            // still the bind pose here
                Vector3 d = lg.root.position - ankleW;
                float horiz = new Vector2(d.x, d.z).magnitude;
                float reach = len * p.LegExtension;
                float vertical = reach > horiz ? Mathf.Sqrt(reach * reach - horiz * horiz) : 0;
                p.raise = Mathf.Max(0, ankleW.y + vertical - lg.root.position.y);
            }

            var builder = root.GetComponent<RigBuilder>() ?? root.gameObject.AddComponent<RigBuilder>();
            builder.layers.Insert(0, new RigLayer(rig, true));   // legs first, arms after (arms see the raised shoulders)
            // the rig only syncs scene → stream for transforms a constraint references; hips and spine are moved here
            // every frame, so mark them or the Animator writes their Build-time values back (frozen legs, drifting arms)
            if (hips.GetComponent<RigTransform>() == null) hips.gameObject.AddComponent<RigTransform>();
            if (spine.GetComponent<RigTransform>() == null) spine.gameObject.AddComponent<RigTransform>();
            bool ok = builder.Build();
            Log.Info(Area, "built=" + ok + " legs=" + (p.legL != null) + "/" + (p.legR != null) + " raise=" + p.raise.ToString("F3"));
            return p;
        }

        Leg MakeLeg(Transform search, Transform rigRoot, string side)
        {
            var r = InstructorArmIK.FindDeep(search, "leg." + side);
            var m = InstructorArmIK.FindDeep(search, "shin." + side);
            var t = InstructorArmIK.FindDeep(search, "shin." + side + "_end");
            if (r == null || m == null || t == null || m.parent != r || t.parent != m) return null;
            float sc = Mathf.Max(1e-4f, body.lossyScale.y);
            var lg = new Leg { root = r, mid = m, tip = t, rr = r.localRotation, mr = m.localRotation,
                               thigh = Vector3.Distance(r.position, m.position) / sc, shin = Vector3.Distance(m.position, t.position) / sc };
            var c = new GameObject("Leg IK " + side);
            c.transform.SetParent(rigRoot, false);
            lg.target = new GameObject("Ankle " + side).transform;
            lg.target.SetParent(c.transform, false);
            lg.hint = new GameObject("Knee " + side).transform;
            lg.hint.SetParent(c.transform, false);
            var ik = c.AddComponent<TwoBoneIKConstraint>();
            ik.data.root = r; ik.data.mid = m; ik.data.tip = t;
            ik.data.target = lg.target; ik.data.hint = lg.hint;
            ik.data.targetPositionWeight = 1; ik.data.targetRotationWeight = 0; ik.data.hintWeight = 1;
            ik.weight = 1;
            // remember the ankle in the character's space, so it follows when the character turns or moves
            lg.ankle = body.InverseTransformPoint(t.position);
            return lg;
        }

        void Update()
        {
            if (hips == null) return;
            // start from the bind pose every frame (no animation clip resets it), then apply the posture
            hips.localRotation = hipsRestRot;
            hips.localPosition = hipsRestPos;
            hips.position += body.up * raise;   // along the body: on a pitched root (ramp) the hips stay over the ankles
            TickSeat();
            if (seat01 > 0f) hips.position = Vector3.Lerp(hips.position, SeatHipsWorld(), seat01);
            spine.localRotation = spineRestRot;
            spine.rotation = Quaternion.AngleAxis(-Straighten, body.right) * spine.rotation;
            if (Twist != 0f) spine.rotation = Quaternion.AngleAxis(Twist, body.up) * spine.rotation;
            Place(legL);
            Place(legR);
        }

        void Place(Leg lg)
        {
            if (lg == null) return;
            lg.root.localRotation = lg.rr;
            lg.mid.localRotation = lg.mr;
            Vector3 a = lg.ankle;
            // seated: feet drawn in toward hip width so the thighs stay parallel (fit one chair seat between the armrests)
            if (seat01 > 0f) a.x = Mathf.Lerp(a.x, body.InverseTransformPoint(lg.root.position).x, seat01 * SeatedFeetIn);
            Vector3 ankle = body.TransformPoint(a);
            lg.target.position = ankle;
            lg.hint.position = KneeHint(lg, ankle);
        }

        /// <summary>A wrist goal (world) moved out of the own thighs, torso and head; the mitt reaches on from it along <paramref name="fingers"/>.</summary>
        public Vector3 ClearOfBody(Vector3 wrist, Vector3 fingers)
        {
            if (shape == null) return wrist;
            float s = body.lossyScale.y;
            foreach (bool right in Sides)
            {
                var lg = right ? legR : legL;
                if (lg == null) continue;
                Vector3 hip = lg.root.position / s, knee = Knee(lg) / s;
                Vector3 w = shape.OffThigh(wrist / s, hip, knee), middle = w + fingers.normalized * 0.09f;
                wrist = (w + shape.OffThigh(middle, hip, knee) - middle) * s;
            }
            wrist = BodyShape.Out(wrist, spine, spineFrame, s, shape.OutOfTorso);
            return head != null ? BodyShape.Out(wrist, head, headFrame, s, shape.OutOfHead) : wrist;
        }
        static readonly bool[] Sides = { true, false };
    }
}
