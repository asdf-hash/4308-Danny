using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace SkiSafe
{
    /// <summary>
    /// Arms for the rigged skier_2 model, built at runtime with Animation Rigging: one Rig with a TwoBone IK
    /// constraint per arm (upper arm hand.X → forearm hand_2.X → hand fingers.X; shoulder is H.X).
    /// <see cref="PointAt"/> points the arm on the target's side; <see cref="Drive"/> places a hand freely (gestures).
    ///
    /// No snapping: every arm's goal (hand position, elbow hint, hand rotation) is eased from where the hand
    /// actually is when the arm engages, so the IK never jumps to a far target or flips the elbow mid-blend.
    /// Hand orientation: the hand bone's "along" axis (toward its end bone) and its rest "facing" axis (the body's
    /// forward in the bind pose) are measured once, so a gesture can say "fingers up, back of hand forward".
    /// </summary>
    public class InstructorArmIK : MonoBehaviour
    {
        const string Area = "instructor.ik";
        // skier_2 rig bone names (from the prefab), then common fallbacks
        static readonly string[][] ArmNames =
        {
            new[] { "hand.{0}", "hand_2.{0}", "fingers.{0}" },
            new[] { "upper_arm.{0}", "forearm.{0}", "hand.{0}" },
            new[] { "UpperArm_{0}", "LowerArm_{0}", "Hand_{0}" },
        };

        class Arm
        {
            public TwoBoneIKConstraint ik;
            public Transform root, mid, tip, target, hint;
            public float length, lengthScale = 1;
            public Vector3 alongLocal, faceLocal;          // hand bone axes in its own local frame
            public Quaternion restRoot, restMid, restTip;   // bind pose, restored every frame
            public Vector3 restRootPos, restMidPos, restTipPos;
            public bool driven, orient;
            public Vector3 goalPos, goalHint, goalAlong, goalFace;
            public Vector3 curPos, curHint;
            public Quaternion curRot;
            public float rotWeight;
            public float weight, want;
            public bool engaged;                            // false = goals start from the live pose next time
        }

        Arm left, right;
        Arm active;
        Vector3 pointAt;
        RigBuilder builder;

        public bool IsValid => left != null || right != null;
        public float BlendSpeed = 2.5f;
        /// <summary>How fast the hand goal follows a moving target (1/s); lower = softer.</summary>
        public float FollowSpeed = 9f;
        /// <summary>How far the arm reaches toward a pointed target, as a share of the arm length (1 = straight).</summary>
        public float Reach = 0.95f;
        /// <summary>
        /// Hold resting arms in a relaxed standing pose (hanging at the sides, elbows soft) instead of the model's
        /// bind pose, which is a ski crouch gripping poles and looks broken without them.
        /// </summary>
        public bool IdlePose = true;
        /// <summary>Seated rest: while the posture sits (<see cref="InstructorPosture.SeatedBlend"/>), idle hands blend onto the thighs.</summary>
        public InstructorPosture Posture;

        /// <summary>Adds the IK rig under the character's Animator (adds one if missing). Null if no arm bones found.</summary>
        public static InstructorArmIK Build(Transform character)
        {
            var anim = character.GetComponentInChildren<Animator>();
            if (anim == null) anim = character.gameObject.AddComponent<Animator>();
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var go = anim.gameObject;

            var rigGo = new GameObject("Point Rig");
            rigGo.transform.SetParent(go.transform, false);
            var rig = rigGo.AddComponent<Rig>();
            rig.weight = 1;

            var ik = go.AddComponent<InstructorArmIK>();
            ik.right = ik.MakeArm(go.transform, rigGo.transform, "R", character);
            ik.left = ik.MakeArm(go.transform, rigGo.transform, "L", character);
            if (!ik.IsValid)
            {
                Log.Warn(Area, "no arm bones found under " + character.name + ": pointing disabled");
                Destroy(rigGo);
                Destroy(ik);
                return null;
            }
            ik.builder = go.GetComponent<RigBuilder>() ?? go.AddComponent<RigBuilder>();
            ik.builder.layers.Add(new RigLayer(rig, true));
            bool ok = ik.builder.Build();
            Log.Info(Area, "rig built=" + ok + " left=" + (ik.left != null) + " right=" + (ik.right != null) +
                           (ik.right != null ? " bones " + ik.right.root.name + "/" + ik.right.mid.name + "/" + ik.right.tip.name : ""));
            return ik;
        }

        Arm MakeArm(Transform search, Transform rigRoot, string side, Transform body)
        {
            foreach (var names in ArmNames)
            {
                var r = FindDeep(search, string.Format(names[0], side));
                var m = FindDeep(search, string.Format(names[1], side));
                var t = FindDeep(search, string.Format(names[2], side));
                if (r == null || m == null || t == null || m.parent != r || t.parent != m) continue;

                var a = new Arm { root = r, mid = m, tip = t,
                    restRoot = r.localRotation, restMid = m.localRotation, restTip = t.localRotation,
                    restRootPos = r.localPosition, restMidPos = m.localPosition, restTipPos = t.localPosition };
                a.length = Vector3.Distance(r.position, m.position) + Vector3.Distance(m.position, t.position);
                a.lengthScale = Mathf.Max(0.0001f, search.lossyScale.y);

                // hand axes: along = toward the end bone (or the forearm direction), facing = body forward at rest
                Vector3 alongW = t.childCount > 0 ? t.GetChild(0).position - t.position : t.position - m.position;
                if (alongW.sqrMagnitude < 1e-8f) alongW = t.position - m.position;
                a.alongLocal = t.InverseTransformDirection(alongW).normalized;
                Vector3 faceW = Vector3.ProjectOnPlane(body.forward, alongW.normalized);
                if (faceW.sqrMagnitude < 1e-6f) faceW = Vector3.ProjectOnPlane(Vector3.up, alongW.normalized);
                a.faceLocal = t.InverseTransformDirection(faceW).normalized;

                var c = new GameObject("Point IK " + side);
                c.transform.SetParent(rigRoot, false);
                a.target = new GameObject("Point Target " + side).transform;
                a.target.SetParent(c.transform, false);
                a.target.SetPositionAndRotation(t.position, t.rotation);
                a.hint = new GameObject("Point Hint " + side).transform;
                a.hint.SetParent(c.transform, false);
                a.hint.position = m.position;
                a.ik = c.AddComponent<TwoBoneIKConstraint>();
                a.ik.data.root = r;
                a.ik.data.mid = m;
                a.ik.data.tip = t;
                a.ik.data.target = a.target;
                a.ik.data.hint = a.hint;
                a.ik.data.targetPositionWeight = 1;
                a.ik.data.targetRotationWeight = 0;
                a.ik.data.hintWeight = 1;
                a.ik.weight = 0;
                return a;
            }
            return null;
        }

        public static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var f = FindDeep(t.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        // ── pointing ──

        /// <summary>Points with the arm on the target's side (relative to the character's facing).</summary>
        /// <param name="side">1 = right arm, -1 = left arm, 0 = pick from the target's side of the body.</param>
        public void PointAt(Vector3 worldPoint, int side = 0)
        {
            pointAt = worldPoint;
            var body = transform;
            Vector3 to = worldPoint - body.position; to.y = 0;
            float across = to.sqrMagnitude > 1e-6f ? Vector3.Dot(to.normalized, body.right) : 0;
            // hysteresis: keep the arm already pointing unless the target is clearly on the other side,
            // so the arms don't swap back and forth while the body turns
            Arm want;
            if (side != 0) want = side > 0 ? (right ?? left) : (left ?? right);
            else if (active != null && Mathf.Abs(across) < 0.35f) want = active;
            else want = across >= 0 ? (right ?? left) : (left ?? right);
            if (active != null && active != want) active.want = 0;
            active = want;
            if (active != null) { active.driven = false; active.want = 1; }
        }

        /// <summary>Limits a pointing direction to within maxYaw of the body's facing (keeps its height).</summary>
        Vector3 ClampToFront(Vector3 dir, float maxYaw)
        {
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up);
            if (flat.sqrMagnitude < 1e-6f || fwd.sqrMagnitude < 1e-6f) return dir;
            float yaw = Vector3.SignedAngle(fwd, flat, Vector3.up);
            if (Mathf.Abs(yaw) <= maxYaw) return dir;
            float h = flat.magnitude;
            Vector3 clamped = Quaternion.AngleAxis(Mathf.Sign(yaw) * maxYaw, Vector3.up) * fwd * h;
            return (clamped + Vector3.up * dir.y).normalized;
        }

        public void Release()
        {
            if (active != null) active.want = 0;
            active = null;
        }

        public bool IsPointing => active != null && active.weight > 0.5f;

        // ── free drive (gestures) ──

        Arm Side(bool rightArm) => rightArm ? (right ?? left) : (left ?? right);

        /// <summary>Shoulder (upper-arm root) position of an arm, for building gesture targets.</summary>
        public Vector3 Shoulder(bool rightArm) { var a = Side(rightArm); return a != null ? a.root.position : transform.position; }

        /// <summary>Upper arm + forearm length of an arm (world units).</summary>
        public float ArmLength(bool rightArm) { var a = Side(rightArm); return a != null ? a.length * transform.lossyScale.y / Mathf.Max(0.0001f, a.lengthScale) : 0; }

        /// <summary>
        /// Drive one arm's hand toward a world point with the elbow toward a hint; overrides pointing on that arm.
        /// Optional hand orientation: fingers along <paramref name="handAlong"/>, back of the hand toward
        /// <paramref name="handFace"/> (world directions). Call every frame; the arm eases to it.
        /// </summary>
        public void Drive(bool rightArm, Vector3 handTarget, Vector3 elbowHint, Vector3? handAlong = null, Vector3? handFace = null)
        {
            var a = Side(rightArm);
            if (a == null) return;
            if (a == active) active = null;
            a.driven = true;
            a.goalPos = handTarget;
            a.goalHint = elbowHint;
            a.orient = handAlong.HasValue && handFace.HasValue;
            if (a.orient) { a.goalAlong = handAlong.Value; a.goalFace = handFace.Value; }
            a.want = 1;
        }

        /// <summary>Stop driving an arm; it blends back to the rest pose.</summary>
        public void Relax(bool rightArm)
        {
            var a = Side(rightArm);
            if (a == null || !a.driven) return;
            a.driven = false;
            a.want = 0;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            // the model has no animation clip, so the rig reads last frame's IK result as its input pose and the
            // arms drift further every solve ("breaking one at a time"); put the arm bones back to the bind pose
            // before the rig evaluates, so each frame's IK starts from rest
            ResetPose(right);
            ResetPose(left);
            Step(right, dt);
            Step(left, dt);
        }

        static void ResetPose(Arm a)
        {
            if (a == null) return;
            a.root.localPosition = a.restRootPos; a.root.localRotation = a.restRoot;
            a.mid.localPosition = a.restMidPos; a.mid.localRotation = a.restMid;
            a.tip.localPosition = a.restTipPos; a.tip.localRotation = a.restTip;
        }

        void Step(Arm a, float dt)
        {
            if (a == null) return;

            // goals for this frame
            bool idle = IdlePose && !a.driven && a != active;
            if (idle)
            {
                // relaxed: hand hanging just in front of the hip, fingers down, elbow slightly back and in
                Vector3 sh = a.root.position;
                float L = a.length * transform.lossyScale.y / a.lengthScale;
                Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                Vector3 o = Vector3.ProjectOnPlane(sh - transform.position, Vector3.up);
                o = (o - Vector3.Project(o, fwd)).normalized;
                a.goalPos = sh + o * (0.14f * L) - Vector3.up * (0.88f * L) + fwd * (0.14f * L);
                a.goalHint = sh + o * (0.06f * L) - Vector3.up * (0.45f * L) - fwd * (0.3f * L);
                a.orient = true;
                a.goalAlong = (-Vector3.up + fwd * 0.15f).normalized;
                a.goalFace = fwd;
                a.want = 1;
                float seat = Posture != null ? Posture.SeatedBlend : 0f;
                if (seat > 0f && Posture.SeatedHandGoal(a == right, sh, L, out var hand, out var elbow, out var along, out var face))
                {
                    a.goalPos = Vector3.Lerp(a.goalPos, hand, seat);
                    a.goalHint = Vector3.Lerp(a.goalHint, elbow, seat);
                    a.goalAlong = Vector3.Slerp(a.goalAlong, along, seat);
                    a.goalFace = Vector3.Slerp(a.goalFace, face, seat);
                }
            }
            bool live = a.driven || a == active || idle;
            if (a == active && !a.driven)
            {
                // point: reach along the shoulder→target line, elbow out and down
                Vector3 sh = a.root.position;
                Vector3 dir = ClampToFront((pointAt - sh).normalized, 75f);
                float L = a.length * transform.lossyScale.y / a.lengthScale;
                a.goalPos = sh + dir * L * Reach;
                Vector3 o = Vector3.ProjectOnPlane(a.root.position - transform.position, Vector3.up).normalized;
                // elbow down and in (toward the body), slightly back along the pointing line
                Vector3 back = Vector3.ProjectOnPlane(dir, Vector3.up);
                a.goalHint = sh + dir * (0.4f * L) + (o * 0.05f - Vector3.up * 0.75f - back * 0.2f) * L;
                // fingers along the line, back of the hand up (the arm on the target's side never crosses the body)
                a.orient = true;
                a.goalAlong = dir;
                a.goalFace = Vector3.ProjectOnPlane(Vector3.up, dir);
            }

            // start from the live pose whenever the arm engages from rest, so nothing jumps
            if (live && !a.engaged)
            {
                a.engaged = true;
                a.curPos = a.tip.position;
                a.curHint = a.mid.position;
                a.curRot = a.tip.rotation;
                a.rotWeight = 0;
            }

            a.weight = Mathf.MoveTowards(a.weight, a.want, dt * BlendSpeed);
            a.ik.weight = Mathf.SmoothStep(0, 1, a.weight);
            if (!live)
            {
                // relaxing: hold the last goals while the weight fades, then re-arm for the next engage
                a.rotWeight = Mathf.MoveTowards(a.rotWeight, 0, dt * BlendSpeed);
                a.ik.data.targetRotationWeight = a.rotWeight;
                if (a.weight <= 0f) a.engaged = false;
                return;
            }

            float k = 1 - Mathf.Exp(-FollowSpeed * dt);
            a.curPos = Vector3.Lerp(a.curPos, a.goalPos, k);
            a.curHint = Vector3.Lerp(a.curHint, a.goalHint, k);
            if (a.orient && a.goalAlong.sqrMagnitude > 1e-6f && a.goalFace.sqrMagnitude > 1e-6f)
            {
                // world rotation that maps the hand's measured axes onto the wanted ones
                var rest = Quaternion.LookRotation(a.alongLocal, a.faceLocal);
                var want = Quaternion.LookRotation(a.goalAlong.normalized, a.goalFace.normalized);
                a.curRot = Quaternion.Slerp(a.curRot, want * Quaternion.Inverse(rest), k);
                a.rotWeight = Mathf.MoveTowards(a.rotWeight, 1, dt * BlendSpeed);
            }
            else a.rotWeight = Mathf.MoveTowards(a.rotWeight, 0, dt * BlendSpeed);

            a.target.SetPositionAndRotation(a.curPos, a.curRot);
            a.hint.position = a.curHint;
            a.ik.data.targetRotationWeight = a.rotWeight;
        }

        // diagnostics: once a second while an arm is engaged, log where the IK put the hand vs where it was asked
        /// <summary>Log arm positions once a second while an arm is engaged (off by default; for tuning poses).</summary>
        public bool Diagnostics;
        float nextDiag;
        void LateUpdate()
        {
            if (!Diagnostics || Time.unscaledTime < nextDiag) return;
            nextDiag = Time.unscaledTime + 1f;
            foreach (var (a, n) in new[] { (right, "R"), (left, "L") })
            {
                if (a == null || a.weight < 0.95f) continue;
                Transform body = transform;
                Vector3 Lp(Vector3 w) => body.InverseTransformPoint(w);
                Vector3 Ld(Vector3 w) => body.InverseTransformDirection(w);
                Log.Info(Area, "diag " + n + (a.driven ? " drive" : " point") +
                               " shoulder=" + V(Lp(a.root.position)) + " elbow=" + V(Lp(a.mid.position)) +
                               " hand=" + V(Lp(a.tip.position)) + " goal=" + V(Lp(a.goalPos)) +
                               " hint=" + V(Lp(a.curHint)) +
                               " err=" + Vector3.Distance(a.tip.position, a.target.position).ToString("F3") +
                               " handAlong=" + V(Ld(a.tip.TransformDirection(a.alongLocal))) +
                               " handFace=" + V(Ld(a.tip.TransformDirection(a.faceLocal))) +
                               " rotW=" + a.rotWeight.ToString("F2"));
            }
        }

        static string V(Vector3 v) => "(" + v.x.ToString("F2") + "," + v.y.ToString("F2") + "," + v.z.ToString("F2") + ")";
    }
}
