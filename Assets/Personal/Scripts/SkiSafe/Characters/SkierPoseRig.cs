using System;
using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Poses the kid skier (skier_1; same bones as skier_2) in code, with no animation clip and no ragdoll.
    /// Every LateUpdate it resets the hips (Bone.002), spine (Body), legs and arms to the bind pose (nothing else
    /// resets them, so they would drift), then applies the current <see cref="SkierPose"/>: hip offset and tilt,
    /// spine tilt, legs solved with <see cref="TwoBoneIK"/> onto the feet (foot.X hang off ik.X under the root, so
    /// the skis stay planted) and hands reaching their targets. <see cref="Play"/> runs a key sequence as one eased motion
    /// (unscaled time, so it also runs during a freeze).
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.KidPose)]
    public class SkierPoseRig : MonoBehaviour
    {
        const string Area = "skier.pose";

        class Bone { public Transform t; public Vector3 pos; public Quaternion rot; public void Reset() { t.localPosition = pos; t.localRotation = rot; } }

        class Limb
        {
            public Bone root, mid, tip;
            public Transform goal;          // legs: the foot bone (ankle)
            public Vector3 bendDir;         // bind-pose knee/elbow direction, character space
            public float side;              // -1 left, +1 right
            public float length;            // upper + lower bone length, character space (scale 1)
            public Vector3 alongLocal, palmLocal;   // hand (tip) axes in its own frame: toward the fingers, palm side
        }

        Transform body;
        Bone hips, spine, head;
        // the poses were authored on a model whose mesh is hunched into a ski crouch; our characters stand upright, so
        // that hunch is added back (and taken off the head, which stays level)
        Vector3 hipsLean, spineLean, headLean;
        BodyShape shape;                          // null = the old skier: hands go where they are told
        Quaternion spineRest, headRest;           // spine / head rotation at rest, character space
        Bone footL, footR;   // ik.X: carry the feet and skis (under the root, not the legs)
        Limb legL, legR, armL, armR;
        readonly List<Bone> all = new List<Bone>();

        SkierPose current;
        // one timeline per Play: poses[0] = where it started, then the keys; ends[i] = time share where key i is reached
        readonly List<SkierPose> poses = new List<SkierPose>();
        readonly List<float> ends = new List<float>();
        float total, timeT;
        bool tweening;
        Action done;

        public SkierPose Current => current;
        public bool Busy => tweening;
        /// <summary>Hips (Bone.002) position in the bind pose, character space (scale 1): poses that put the hips somewhere exact (a chair seat) offset from it.</summary>
        public Vector3 HipsBind { get; private set; }

        /// <summary>Adds the rig to a skier_1 instance. Null (logged) when the bones aren't there.</summary>
        public static SkierPoseRig Build(Transform character)
        {
            var hips = InstructorArmIK.FindDeep(character, "Bone.002");
            var spine = InstructorArmIK.FindDeep(character, "Body");
            if (hips == null || spine == null) { Log.Warn(Area, "no hips/spine bones under " + character.name + ": poses off"); return null; }
            var r = character.gameObject.AddComponent<SkierPoseRig>();
            r.body = character;
            if (character.GetComponent<KidLife>() != null)
            {
                r.hipsLean = new Vector3(6f, 0, 0);
                r.spineLean = new Vector3(11f, 0, 0);
                r.headLean = new Vector3(-12f, 0, 0);
                r.shape = BodyShape.Kid;
            }
            r.spineRest = Quaternion.Inverse(character.rotation) * spine.rotation;
            r.hips = r.Keep(hips);
            r.spine = r.Keep(spine);
            r.HipsBind = character.InverseTransformPoint(hips.position);
            var head = InstructorArmIK.FindDeep(character, "head");
            if (head != null) { r.head = r.Keep(head); r.headRest = Quaternion.Inverse(character.rotation) * head.rotation; }
            var ikL = InstructorArmIK.FindDeep(character, "ik.L");
            var ikR = InstructorArmIK.FindDeep(character, "ik.R");
            if (ikL != null) r.footL = r.Keep(ikL);
            if (ikR != null) r.footR = r.Keep(ikR);
            r.legL = r.MakeLimb("leg.L", "shin.L", "shin.L_end", "foot.L", -1);
            r.legR = r.MakeLimb("leg.R", "shin.R", "shin.R_end", "foot.R", 1);
            r.armL = r.MakeLimb("hand.L", "hand_2.L", "fingers.L", null, -1);
            r.armR = r.MakeLimb("hand.R", "hand_2.R", "fingers.R", null, 1);
            Log.Info(Area, "built legs=" + (r.legL != null) + "/" + (r.legR != null) + " arms=" + (r.armL != null) + "/" + (r.armR != null) + " head=" + (r.head != null) + " hipsBind=" + r.HipsBind.ToString("F2"));
            return r;
        }

        Bone Keep(Transform t)
        {
            var b = new Bone { t = t, pos = t.localPosition, rot = t.localRotation };
            all.Add(b);
            return b;
        }

        Limb MakeLimb(string r, string m, string t, string goal, float side)
        {
            var rt = InstructorArmIK.FindDeep(body, r);
            var mt = InstructorArmIK.FindDeep(body, m);
            var tt = InstructorArmIK.FindDeep(body, t);
            if (rt == null || mt == null || tt == null || mt.parent != rt || tt.parent != mt) return null;
            var l = new Limb { root = Keep(rt), mid = Keep(mt), tip = Keep(tt), side = side };
            if (goal != null) l.goal = InstructorArmIK.FindDeep(body, goal);
            // which way the joint bends at rest: the mid joint's offset from the root→tip line
            Vector3 a = rt.position, b = mt.position, c = tt.position;
            Vector3 line = (c - a).normalized;
            Vector3 off = (b - a) - line * Vector3.Dot(b - a, line);
            l.length = (Vector3.Distance(a, b) + Vector3.Distance(b, c)) / Mathf.Max(1e-4f, body.lossyScale.y);
            l.bendDir = off.sqrMagnitude > 1e-10f ? body.InverseTransformDirection(off.normalized) : Vector3.forward;
            if (goal == null)
            {
                // hand axes: along = toward the finger end bone; palm = toward the body's middle in the bind pose
                // (the hands grip poles there, palms facing in)
                Vector3 alongW = tt.childCount > 0 ? tt.GetChild(0).position - tt.position : tt.position - mt.position;
                Vector3 palmW = Vector3.ProjectOnPlane(-body.right * side, alongW.normalized);
                if (palmW.sqrMagnitude < 1e-8f) palmW = Vector3.ProjectOnPlane(-body.up, alongW.normalized);
                l.alongLocal = tt.InverseTransformDirection(alongW.normalized);
                l.palmLocal = tt.InverseTransformDirection(palmW.normalized);
            }
            return l;
        }

        /// <summary>Jumps to a pose (stops any sequence).</summary>
        public void Set(SkierPose p)
        {
            tweening = false;
            done = null;
            current = p;
        }

        /// <summary>
        /// Moves from the current pose through the keys as ONE motion: a single ease-in/ease-out over the whole
        /// sequence (key seconds only set how much of the time each part gets), passing through the in-between
        /// poses without stopping, then calls <paramref name="onDone"/>.
        /// </summary>
        public void Play(IList<SkierPose.Key> sequence, Action onDone = null)
        {
            poses.Clear(); ends.Clear();
            poses.Add(current);
            total = 0;
            foreach (var k in sequence) { total += Mathf.Max(0.01f, k.seconds); poses.Add(k.pose); ends.Add(total); }
            for (int i = 0; i < ends.Count; i++) ends[i] /= total;
            done = onDone;
            // always eases in from rest (an ease-out "carry on at speed" start kicked held hands to full speed in one frame)
            timeT = 0;
            tweening = sequence.Count > 0;
            if (!tweening) Finish();
        }

        /// <summary>Pose along a timeline at eased progress e (0..1): straight blends between keys (pure, tested).</summary>
        public static SkierPose Sample(IList<SkierPose> poses, IList<float> ends, float e)
        {
            float start = 0;
            for (int i = 0; i < ends.Count; i++)
            {
                if (e <= ends[i] || i == ends.Count - 1)
                {
                    float u = ends[i] > start ? (e - start) / (ends[i] - start) : 1f;
                    return SkierPose.Lerp(poses[i], poses[i + 1], u);
                }
                start = ends[i];
            }
            return poses[poses.Count - 1];
        }

        void Finish()
        {
            tweening = false;
            var d = done; done = null;
            d?.Invoke();
        }

        void LateUpdate()
        {
            // a script recompile during Play drops the (non-serialized) bone refs: stop quietly instead of throwing every frame
            if (hips == null || body == null) { enabled = false; return; }
            if (tweening)
            {
                timeT += GameClock.DeltaTime / total;
                float u = Mathf.Clamp01(timeT);
                current = Sample(poses, ends, Mathf.SmoothStep(0, 1, u));
                if (timeT >= 1f) { current = poses[poses.Count - 1]; Finish(); }
            }
            Apply(current);
        }

        Quaternion World(Vector3 euler) => body.rotation * Quaternion.Euler(euler) * Quaternion.Inverse(body.rotation);

        void Apply(SkierPose p)
        {
            foreach (var b in all) b.Reset();
            hips.t.position += body.TransformVector(p.hips);
            hips.t.rotation = World(p.hipsTilt + hipsLean) * hips.t.rotation;
            // our kids breathe while they stand or sit: a degree or so at the spine
            float breath = headLean != Vector3.zero ? Mathf.Sin(GameClock.Time * 2.1f) * 0.9f : 0f;
            spine.t.rotation = World(p.spineTilt + spineLean + new Vector3(breath, 0, 0)) * spine.t.rotation;
            if (head != null) head.t.rotation = World(p.head + headLean) * head.t.rotation;
            // a foot stepping (ankle moves; the leg IK below follows it)
            if (footL != null && p.footL != Vector3.zero) footL.t.position += body.TransformVector(p.footL);
            if (footR != null && p.footR != Vector3.zero) footR.t.position += body.TransformVector(p.footR);
            if (p.feetCross != 0f)
            {
                // toes inward around each ankle (the ankle stays put, so the leg IK is unaffected)
                if (footL != null) footL.t.rotation = World(new Vector3(0, p.feetCross, 0)) * footL.t.rotation;
                if (footR != null) footR.t.rotation = World(new Vector3(0, -p.feetCross, 0)) * footR.t.rotation;
            }
            if (p.toesUp != 0f)
            {
                var tip = World(new Vector3(-p.toesUp, 0, 0));
                if (footL != null) footL.t.rotation = tip * footL.t.rotation;
                if (footR != null) footR.t.rotation = tip * footR.t.rotation;
            }
            Leg(legL, p.kneeUp);
            Leg(legR, p.kneeUp);
            Arm(armL, p.handL, p.handLWeight, p.grip);
            Arm(armR, p.handR, p.handRWeight, p.grip);
        }

        void Leg(Limb l, float kneeUp)
        {
            if (l == null || l.goal == null) return;
            Vector3 hip = l.root.t.position, ankle = l.goal.position;
            Vector3 up = new Vector3(0.35f * l.side, 1f, 0.45f).normalized;
            Vector3 line = (ankle - hip).normalized;
            Vector3 dir = Vector3.ProjectOnPlane(body.TransformDirection(Vector3.Slerp(l.bendDir, up, Mathf.Clamp01(kneeUp))), line);
            if (dir.sqrMagnitude < 0.04f) dir = Vector3.ProjectOnPlane(body.forward, line);   // knee hint never on the leg line
            dir.Normalize();
            float len = Vector3.Distance(hip, ankle);
            TwoBoneIK.Solve(l.root.t, l.mid.t, l.tip.t, ankle, Vector3.Lerp(hip, ankle, 0.5f) + dir * Mathf.Max(0.2f, len));
        }

        /// <summary>
        /// Slides a hand target outward along the snow (same height, same direction from the shoulder) when it is
        /// closer than <see cref="PropReach"/> of the arm length, so the elbow only bends a little. Never pulls in.
        /// The push follows the target's side of the shoulder: a pose change must not move a hand target across under
        /// the shoulder (the push flips from front to back and the hand sweeps round the side in a few frames).
        /// </summary>
        Vector3 PropTarget(Limb l, Vector3 target)
        {
            Vector3 s = body.InverseTransformPoint(l.root.t.position);
            float reach = l.length * PropReach;
            float dy = target.y - s.y;
            Vector3 flat = new Vector3(target.x - s.x, 0, target.z - s.z);
            float have = flat.magnitude;
            // only ever push the hand OUT (never pull it in): continuous in every case. The old version moved the
            // hand right under the shoulder as the shoulder neared arm's length above the snow, then back to the
            // far target past that point: a half-metre jump in one frame mid-move.
            // only hands planted low (on the snow) are props: higher targets (reaching back for the chair, on the
            // thighs, the bar) are placed as asked; pushed out to arm's length they went through the armrests
            float plant = 1f - Mathf.InverseLerp(0.15f, 0.35f, target.y);
            if (plant <= 0f) return target;
            float need = Mathf.Sqrt(Mathf.Max(0f, reach * reach - dy * dy));
            if (have >= need) return target;
            Vector3 dir = have > 1e-3f ? flat / have : new Vector3(l.side, 0, -1f).normalized;
            flat = dir * need;
            return Vector3.Lerp(target, new Vector3(s.x + flat.x, target.y, s.z + flat.z), plant);
        }

        /// <summary>Degrees a gripping hand's fingers tip down from the forearm line: the mitt hooks over the bar and hangs down in front of it (20° lay flat on top, 75° went stubby).</summary>
        public float GripPitch = 28f;
        const float MaxWristTwist = 85f, MaxUpperArmTwist = 90f;

        /// <summary>Share of the arm length a planted hand sits from the shoulder (1 = locked straight).</summary>
        public float PropReach = 0.92f;

        /// <summary>
        /// Wrist bend (degrees): the angle between the forearm (elbow → wrist) and the hand's own finger axis. A hand
        /// that is gripping or resting should read well under 60°; the bind-pose pole grip and the hanging hand differ more.
        /// </summary>
        public float WristBend(bool left)
        {
            var l = left ? armL : armR;
            if (l == null || l.alongLocal == Vector3.zero) return 0f;
            Vector3 fore = l.tip.t.position - l.mid.t.position;
            return Vector3.Angle(fore, l.tip.t.TransformDirection(l.alongLocal));
        }

        /// <summary>A wrist goal (world) moved out of the own thighs, torso and head, wherever the spine and head are turned now.</summary>
        Vector3 Clear(Vector3 goal, Vector3 fingers)
        {
            if (shape == null) return goal;
            float s = body.lossyScale.y;
            for (int i = 0; i < 2; i++)
            {
                var leg = i == 0 ? legL : legR;
                if (leg == null) continue;
                Vector3 hip = body.InverseTransformPoint(leg.root.t.position), knee = body.InverseTransformPoint(leg.mid.t.position);
                Vector3 wrist = shape.OffThigh(body.InverseTransformPoint(goal), hip, knee), middle = wrist + fingers * MittMiddle;
                goal = body.TransformPoint(wrist + shape.OffThigh(middle, hip, knee) - middle);
            }
            goal = BodyShape.Out(goal, spine.t, spineRest, s, shape.OutOfTorso);
            return head != null ? BodyShape.Out(goal, head.t, headRest, s, shape.OutOfHead) : goal;
        }

        /// <summary>Where a free hand's fingers point (character space): flat on the snow when low, hanging when high.</summary>
        static Vector3 HandAlong(Limb l, float y) =>
            Vector3.Slerp(new Vector3(0.8f * l.side, 0, 0.45f).normalized, new Vector3(0, -1f, 0.15f).normalized, Mathf.InverseLerp(0.15f, 0.35f, y));

        /// <summary>Wrist to the middle of the mitt (character space).</summary>
        const float MittMiddle = 0.09f;

        void Arm(Limb l, Vector3 target, float w, float grip = 0f)
        {
            if (l == null || w <= 0.001f) return;
            Vector3 shoulder = l.root.t.position;
            Vector3 goal = body.TransformPoint(PropTarget(l, target));
            // where the short arm really ends up on its way there, then out of the body: a far target (the snow under a
            // half-raised kid) is outside, the hand stretched toward it need not be
            if (shape != null) goal = Clear(shoulder + Vector3.ClampMagnitude(goal - shoulder, l.length * 0.98f * body.lossyScale.y), HandAlong(l, target.y));
            // planted arm = a nearly straight prop, soft elbow out to the side and a bit back. The hint is made
            // perpendicular to the shoulder→hand line: a hint pointing back lay almost ON that line for hands behind
            // the hips, so the elbow flipped from frame to frame (snapping, broken-looking elbow).
            // aim from the arm's actual (weight-blended) line; the twist toward the hint is weighted inside the solver
            Vector3 line = (Vector3.Lerp(l.tip.t.position, goal, w) - shoulder).normalized;
            // elbow direction: hanging arms point the elbow BACK (natural soft bend, forearm a little forward); hands
            // down on the snow point it out to the side (back would lie along the arm for hands behind the hips)
            float hangArm = Mathf.InverseLerp(0.15f, 0.35f, target.y);
            Vector3 wantLocal = Vector3.Slerp(new Vector3(l.side, 0f, -0.4f).normalized, new Vector3((shape != null ? 0.8f : 0.2f) * l.side, 0f, -1f).normalized, hangArm);
            // hands up by or above the shoulder (holding the raised bar): elbows out to the side and down; "back" lies
            // along the arm line there and the elbow flipped up/down in a frame or two
            float sy = body.InverseTransformPoint(shoulder).y;
            wantLocal = Vector3.Slerp(wantLocal, new Vector3(l.side, -0.3f, -0.3f).normalized, Mathf.InverseLerp(sy - 0.15f, sy + 0.1f, target.y));
            Vector3 want = body.TransformDirection(wantLocal);
            // when the wanted elbow side lies near the arm line, fade (not switch) to "out to the side": a hard switch
            // threw the elbow 5–15 cm in one frame as a raised hand passed that point
            Vector3 dir = Vector3.ProjectOnPlane(want, line);
            Vector3 side = Vector3.ProjectOnPlane(body.right * l.side, line).normalized;
            float keep = Mathf.InverseLerp(0.15f, 0.45f, dir.magnitude);
            dir = Vector3.Lerp(side, dir.sqrMagnitude > 1e-8f ? dir.normalized : side, keep);
            if (dir.sqrMagnitude < 1e-6f) dir = side;
            dir.Normalize();
            float len = Vector3.Distance(shoulder, goal);
            TwoBoneIK.Solve(l.root.t, l.mid.t, l.tip.t, goal, Vector3.Lerp(shoulder, goal, 0.5f) + dir * Mathf.Max(0.2f, len), w);
            // roll the upper arm back about its own length where the solver wrung it (elbow and hand stay put)
            var restArm = l.root.t.parent.rotation * l.root.rot;
            var fore0 = l.mid.t.rotation;
            l.root.t.rotation = TwistLimit.Clamp(l.root.t.rotation, restArm, restArm * l.mid.pos, MaxUpperArmTwist);
            l.mid.t.rotation = fore0;
            // the IK only places the wrist; orient the hand too instead of keeping the bind-pose pole grip (which bent
            // the wrist backwards): low targets = flat on the snow (palm down, fingers out and a little forward),
            // high targets = hanging (fingers down, palm toward the thigh), blended by the target height
            float hang = Mathf.InverseLerp(0.15f, 0.35f, target.y);
            Vector3 fingers = body.TransformDirection(HandAlong(l, target.y));
            Vector3 palmWorld = body.TransformDirection(Vector3.Slerp(Vector3.down, new Vector3(-l.side, 0, 0), hang));
            if (grip > 0.001f)
            {
                // gripping a bar: the wrist stays in line with the forearm (tipped a little down over the bar), palm down
                Vector3 fore = (l.tip.t.position - l.mid.t.position).normalized;
                Vector3 over = Quaternion.AngleAxis(GripPitch, body.right) * fore;
                fingers = Vector3.Slerp(fingers, over, Mathf.Clamp01(grip)).normalized;
                palmWorld = Vector3.Slerp(palmWorld, -body.up, Mathf.Clamp01(grip));
            }
            // never bend the hand more than MaxHandBend off the forearm's line (grip ↔ rest blends bent it ~90° for a few
            // frames; the joint probe's wrist limit is 85°)
            fingers = HandLimits.Bend((l.tip.t.position - l.mid.t.position).normalized, fingers, grip > 0.001f && hang < 0.5f);   // push-up hands too (flat they were 105° off the forearm; the fingertips dip a few cm into the snow instead); low bar-gripping hands keep their pose (limiting them twisted the upper arms past 100°)
            Vector3 palm = Vector3.ProjectOnPlane(palmWorld, fingers).normalized;
            Quaternion flat = Quaternion.LookRotation(fingers, palm) * Quaternion.Inverse(Quaternion.LookRotation(l.alongLocal, l.palmLocal));
            l.tip.t.rotation = Quaternion.Slerp(l.tip.t.rotation, flat, w);
            // the wrist's roll from the forearm (measured with the hand laid straight along it) stays inside what skin can do
            Vector3 along = l.tip.t.position - l.mid.t.position;
            var rest = l.mid.t.rotation * l.tip.rot;
            var straight = Quaternion.FromToRotation(rest * l.alongLocal, along) * rest;
            l.tip.t.rotation = TwistLimit.Clamp(l.tip.t.rotation, straight, along, MaxWristTwist);
        }
    }
}
