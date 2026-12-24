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
    [DefaultExecutionOrder(ExecOrder.ArmIK)]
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
            public Quaternion liveMidBody;                  // forearm rotation in character space after last frame's solve
            public Vector3 liveForeBody;                    // forearm direction (elbow → wrist) after last frame's solve, character space
            public bool haveLive;
            public Quaternion restRoot, restMid, restTip;   // bind pose, restored every frame
            public Vector3 restRootPos, restMidPos, restTipPos;
            public bool driven, orient;
            public Vector3 goalPos, goalHint, goalAlong, goalFace;
            // eased goals in the CHARACTER's space: a moving or teleported root carries the hands along (world-space
            // easing left them trailing 12-16 cm behind a moving chair and stretched after every teleport)
            public Vector3 curPos, curHint;
            public Vector3 posVel, hintVel;                 // spring velocities (character space)
            public Quaternion curRot;
            public Vector3 bendDir;                         // last elbow side (character space), keeps the elbow from flipping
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
            // from the chest (the spine twists with lockFeet / seated), with a soft edge: no kink as a target crosses it
            float twist = Posture != null ? Posture.Twist : 0f;
            Vector3 fwd = Quaternion.AngleAxis(twist, Vector3.up) * Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up);
            if (flat.sqrMagnitude < 1e-6f || fwd.sqrMagnitude < 1e-6f) return dir;
            float yaw = Vector3.SignedAngle(fwd, flat, Vector3.up);
            float knee = maxYaw - 20f, a = Mathf.Abs(yaw);
            if (a <= knee) return dir;
            float soft = knee + 20f * (1f - Mathf.Exp(-(a - knee) / 20f));
            float h = flat.magnitude;
            Vector3 clamped = Quaternion.AngleAxis(Mathf.Sign(yaw) * soft, Vector3.up) * fwd * h;
            return (clamped + Vector3.up * dir.y).normalized;
        }

        public void Release()
        {
            if (active != null) active.want = 0;
            active = null;
        }

        /// <summary>That arm is the one pointing at a cue.</summary>
        public bool Pointing(bool rightArm) => active != null && active == Side(rightArm);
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
            float dt = GameClock.DeltaTime;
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
                a.goalPos = sh + o * (0.4f * L) - Vector3.up * (0.82f * L) + fwd * (0.16f * L);   // beside the jacket, not in it
                a.goalHint = sh + o * (0.4f * L) - Vector3.up * (0.45f * L) - fwd * (0.3f * L);
                a.orient = true;
                a.goalAlong = (-Vector3.up + fwd * 0.15f).normalized;
                a.goalFace = fwd;
                a.want = 1;
                float seat = Posture != null ? Posture.SeatedBlend : 0f;
                if (seat > 0f && Posture.SeatedHandGoal(a == right, sh, L, out var hand, out var elbow, out var along, out var face))
                {
                    // hands lead the hips: on the thighs within the first 40% of the sit (a hand hanging by the hip
                    // went through the armrest as the hips came down between them), off them last when standing
                    seat = Mathf.SmoothStep(0f, 1f, seat * 2.5f);
                    a.goalPos = Vector3.Lerp(a.goalPos, hand, seat);
                    a.goalHint = Vector3.Lerp(a.goalHint, elbow, seat);
                    a.goalAlong = Vector3.Slerp(a.goalAlong, along, seat);
                    a.goalFace = Vector3.Slerp(a.goalFace, face, seat);
                    // from the lap to the side round the jacket, not through its corner
                    Vector3 round = o * (4f * Posture.SeatedBlend * (1f - Posture.SeatedBlend) * 0.4f * L);
                    a.goalPos += round;
                    a.goalHint += round;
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
                // elbow down beside the body, slightly back along the pointing line
                Vector3 back = Vector3.ProjectOnPlane(dir, Vector3.up);
                a.goalHint = sh + dir * (0.4f * L) + (o * 0.35f - Vector3.up * 0.75f - back * 0.1f) * L;   // tucked in further, the elbow went into the jacket
                // fingers along the line, back of the hand up (the arm on the target's side never crosses the body)
                a.orient = true;
                a.goalAlong = dir;
                a.goalFace = Vector3.ProjectOnPlane(Vector3.up, dir);
            }

            // start from the live pose whenever the arm engages from rest, so nothing jumps
            var body = transform;
            if (live && !a.engaged)
            {
                a.engaged = true;
                a.curPos = body.InverseTransformPoint(a.tip.position);
                a.curHint = body.InverseTransformPoint(a.mid.position);
                a.curRot = Quaternion.Inverse(body.rotation) * a.tip.rotation;
                a.bendDir = Vector3.zero;
                a.posVel = a.hintVel = Vector3.zero;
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

            // critically damped spring (velocity carries over): a new goal starts the hand from its current speed,
            // never at full speed (an exponential chase jumps ~10 cm on the first frame of a gesture)
            float k = 1 - Mathf.Exp(-FollowSpeed * dt), tau = 2f / FollowSpeed;
            if (dt > 0f)
            {
                a.curPos = Vector3.SmoothDamp(a.curPos, body.InverseTransformPoint(a.goalPos), ref a.posVel, tau, Mathf.Infinity, dt);
                a.curHint = Vector3.SmoothDamp(a.curHint, body.InverseTransformPoint(a.goalHint), ref a.hintVel, tau, Mathf.Infinity, dt);
            }
            if (a.orient && a.goalAlong.sqrMagnitude > 1e-6f && a.goalFace.sqrMagnitude > 1e-6f)
            {
                // world rotation that maps the hand's measured axes onto the wanted ones
                var rest = Quaternion.LookRotation(a.alongLocal, a.faceLocal);
                Vector3 along = a.goalAlong.normalized;
                along = LimitBend(a, body, along);
                var want = Quaternion.LookRotation(along, LimitRoll(a, body, along, a.goalFace.normalized));
                a.curRot = Quaternion.Slerp(a.curRot, Quaternion.Inverse(body.rotation) * want * Quaternion.Inverse(rest), k);
                // the eased hand lags the forearm when a gesture starts (the wrist rolled 127° for a few frames): limit it too
                Vector3 curAlong = body.rotation * a.curRot * a.alongLocal, curFace = body.rotation * a.curRot * a.faceLocal;
                curAlong = LimitBend(a, body, curAlong.normalized);
                a.curRot = Quaternion.Inverse(body.rotation) * Quaternion.LookRotation(curAlong, LimitRoll(a, body, curAlong, curFace)) * Quaternion.Inverse(rest);
                a.rotWeight = Mathf.MoveTowards(a.rotWeight, 1, dt * BlendSpeed);
            }
            else a.rotWeight = Mathf.MoveTowards(a.rotWeight, 0, dt * BlendSpeed);

            Vector3 handW = body.TransformPoint(a.curPos);
            // never through the own body, also on the way between two gestures
            if (Posture != null)
            {
                float reach = 0.98f * a.length * body.lossyScale.y / a.lengthScale;
                handW = Posture.ClearOfBody(a.root.position + Vector3.ClampMagnitude(handW - a.root.position, reach), body.rotation * a.curRot * a.alongLocal);
            }
            a.target.SetPositionAndRotation(handW, body.rotation * a.curRot);
            a.hint.position = HintOffLine(a, a.root.position, handW, body.TransformPoint(a.curHint));
            a.ik.data.targetRotationWeight = a.rotWeight;
        }

        /// <summary>
        /// Keeps the elbow hint well off the shoulder→hand line (a hint on or near the line lets the solver flip the
        /// elbow from frame to frame; easing between two goals passes right through it) and on the side it was last
        /// on, turning to a new side gradually.
        /// </summary>
        Vector3 HintOffLine(Arm a, Vector3 shoulder, Vector3 hand, Vector3 hint)
        {
            var body = transform;
            float L = a.length * body.lossyScale.y / a.lengthScale;
            Vector3 line = hand - shoulder;
            if (line.sqrMagnitude < 1e-8f) return hint;
            Vector3 n = line.normalized;
            Vector3 rel = hint - shoulder;
            Vector3 along = Vector3.Project(rel, n);
            Vector3 off = rel - along;
            Vector3 lastW = a.bendDir.sqrMagnitude > 0.5f ? Vector3.ProjectOnPlane(body.TransformDirection(a.bendDir), n) : Vector3.zero;
            Vector3 dir = off.sqrMagnitude > 1e-8f ? off.normalized : (lastW.sqrMagnitude > 1e-6f ? lastW.normalized : Vector3.ProjectOnPlane(-Vector3.up, n).normalized);
            // near the arm line the wanted side is noise: keep swinging round from the last side (never jump across
            // the line). Clearly off the line, follow the (spring-smoothed) hint: swinging round from a stale side
            // carried the seated elbow through the chest when the chest twisted.
            float clear = Mathf.InverseLerp(0.05f * L, 0.2f * L, off.magnitude);
            if (lastW.sqrMagnitude > 1e-6f && Vector3.Dot(dir, lastW.normalized) < 0.5f)
                dir = Vector3.Slerp(Vector3.Slerp(lastW.normalized, dir, 0.15f).normalized, dir, clear).normalized;
            float min = 0.3f * L;
            float have = Vector3.Dot(off, dir);
            a.bendDir = body.InverseTransformDirection(dir);
            return shoulder + along + dir * Mathf.Max(min, have);
        }

        // diagnostics: once a second while an arm is engaged, log where the IK put the hand vs where it was asked
        /// <summary>Log arm positions once a second while an arm is engaged (off by default; for tuning poses).</summary>
        public bool Diagnostics;
        float nextDiag;
        Vector3 LimitBend(Arm a, Transform body, Vector3 along) =>
            a.haveLive ? HandLimits.Bend(body.TransformDirection(a.liveForeBody).normalized, along, false) : along;

        /// <summary>Hand roll limited around its natural roll: the bind hand (carried by last frame's forearm) swung the
        /// shortest way onto <paramref name="along"/>, the same reference the joint probe measures twist from.</summary>
        Vector3 LimitRoll(Arm a, Transform body, Vector3 along, Vector3 face)
        {
            if (!a.haveLive) return face;
            Quaternion handBind = body.rotation * a.liveMidBody * a.restTip;
            Vector3 bindAlong = handBind * a.alongLocal, bindFace = handBind * a.faceLocal;
            return HandLimits.Roll(Quaternion.FromToRotation(bindAlong, along) * bindFace, along, face);
        }

        const float MaxUpperArmTwist = 90f;

        /// <summary>
        /// The solver rolls the upper arm up to 175° to put the elbow where the hint is. Rolling it back about its own
        /// length moves neither elbow nor hand (the forearm keeps its world rotation): the elbow skin takes the rest.
        /// </summary>
        static void Unwring(Arm a)
        {
            if (a == null) return;
            var rest = a.root.parent.rotation * a.restRoot;
            var fore = a.mid.rotation;
            a.root.rotation = TwistLimit.Clamp(a.root.rotation, rest, rest * a.mid.localPosition, MaxUpperArmTwist);
            a.mid.rotation = fore;
        }

        void LateUpdate()
        {
            // the rig has solved by now: unwring the upper arms, then remember each forearm's rotation for next frame's hand-roll limit
            Unwring(right);
            Unwring(left);
            foreach (var arm in new[] { right, left })
                if (arm != null)
                {
                    arm.liveMidBody = Quaternion.Inverse(transform.rotation) * arm.mid.rotation;
                    arm.liveForeBody = transform.InverseTransformDirection(arm.tip.position - arm.mid.position);
                    arm.haveLive = true;
                }
            if (!Diagnostics || GameClock.Time < nextDiag) return;
            nextDiag = GameClock.Time + 1f;
            foreach (var (a, n) in new[] { (right, "R"), (left, "L") })
            {
                if (a == null || a.weight < 0.95f) continue;
                Transform body = transform;
                Vector3 Lp(Vector3 w) => body.InverseTransformPoint(w);
                Vector3 Ld(Vector3 w) => body.InverseTransformDirection(w);
                Log.Info(Area, "diag " + n + (a.driven ? " drive" : " point") +
                               " shoulder=" + V(Lp(a.root.position)) + " elbow=" + V(Lp(a.mid.position)) +
                               " hand=" + V(Lp(a.tip.position)) + " goal=" + V(Lp(a.goalPos)) +
                               " hint=" + V(a.curHint) +
                               " err=" + Vector3.Distance(a.tip.position, a.target.position).ToString("F3") +
                               " handAlong=" + V(Ld(a.tip.TransformDirection(a.alongLocal))) +
                               " handFace=" + V(Ld(a.tip.TransformDirection(a.faceLocal))) +
                               " rotW=" + a.rotWeight.ToString("F2"));
            }
        }

        static string V(Vector3 v) => "(" + v.x.ToString("F2") + "," + v.y.ToString("F2") + "," + v.z.ToString("F2") + ")";
    }
}
