using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>
    /// Range-of-motion check for one rig (skier_1, skier_2 or Pip) against a <see cref="JointLimits"/> table. Call
    /// <see cref="Measure"/> once a frame in LateUpdate after every rig has solved (MotionProbe, order 10000). Each limit is
    /// a track whose value is the angle on the limit's side (≥ 0), so a value over the limit = a breach. Angles are measured
    /// from the bind pose (<see cref="BindPose"/>) in the parent bone's frame: the bone's rotation since bind, with the
    /// parent's own motion removed, expressed in the character's axes at bind.
    /// </summary>
    public class JointChecks
    {
        /// <summary>track, limit (°), value (° on that side, ≥ 0), detail (only built when the value is near the limit).</summary>
        public delegate void Sink(string track, float limit, float value, string detail);

        class Joint
        {
            public JointSpec spec;
            public string label;                          // "knee.L"
            public Transform bone, parent, lower, tip;
            public Quaternion localBind, bindParent, axes;   // child-in-parent at bind; parent's bind rotation; anatomical axes (frame space)
            public Quaternion unbend = Quaternion.identity;
            public Vector3 axis;                          // ball: twist axis (frame space); hinge: bind hinge axis in the upper bone's frame
            public bool directParent;
            public float mirror = 1f;
        }

        public readonly string who;
        public readonly Transform root;
        readonly BindPose bind;
        readonly List<Joint> joints = new List<Joint>();
        public int JointCount => joints.Count;
        /// <summary>Largest angle (°) a measured bone was away from its bind pose when this was built (info only: the rigs are posed from the first frame).</summary>
        public float StartOffset { get; private set; }
        /// <summary>Joints of the table that could not be set up (bone missing or not skinned), for the log.</summary>
        public readonly List<string> Skipped = new List<string>();
        /// <summary>Each rotation joint's angle from its bind pose when this was built (for diagnostics).</summary>
        public readonly List<string> Offsets = new List<string>();

        public JointChecks(string who, Transform root, BindPose bind, IList<JointSpec> specs, string[] sides)
        {
            this.who = who;
            this.root = root;
            this.bind = bind;
            if (bind == null) return;
            foreach (var s in specs)
            {
                bool sided = s.name.Contains("{0}");
                foreach (var side in sided ? sides : new[] { "" })
                    Add(s, side);
            }
        }

        static string N(string n, string side) => n == null ? null : n.Replace("{0}", side);

        Transform Find(string n, string side) { var t = n == null ? null : InstructorArmIK.FindDeep(root, N(n, side)); return t; }

        void Add(JointSpec s, string side)
        {
            var j = new Joint { spec = s, label = N(s.name, side), bone = Find(s.bone, side) };
            if (j.bone == null || !bind.Has(j.bone)) { Skipped.Add(j.label + " (bone " + N(s.bone, side) + ")"); return; }
            if (s.kind == JointKind.Hinge)
            {
                j.lower = Find(s.lower, side); j.tip = Find(s.tip, side);
                if (j.lower == null || !bind.Has(j.lower) || j.tip == null) { Skipped.Add(j.label + " (lower / tip)"); return; }
                Vector3 up = bind.Pos(j.lower) - bind.Pos(j.bone), lo = BindDir(j.lower, j.tip);
                Vector3 ax = Vector3.Cross(up, lo);
                j.axis = Vector3.Angle(up, lo) > 5f ? Quaternion.Inverse(bind.Rot(j.bone)) * ax.normalized : Vector3.zero;   // a straight bind pose has no bend side
                joints.Add(j);
                return;
            }
            j.parent = s.parent != null ? Find(s.parent, side) : j.bone.parent;
            if (j.parent == null || !bind.Has(j.parent)) { Skipped.Add(j.label + " (parent)"); return; }
            j.directParent = j.bone.parent == j.parent;
            j.bindParent = bind.Rot(j.parent);
            j.localBind = Quaternion.Inverse(j.bindParent) * bind.Rot(j.bone);
            float off = Quaternion.Angle(j.localBind, Local(j));
            StartOffset = Mathf.Max(StartOffset, off);
            Offsets.Add(j.label + " " + off.ToString("F0") + "°");
            j.axes = Quaternion.identity;
            if (s.kind == JointKind.Ball)
            {
                var to = Find(s.axisTo, side);
                if (to == null) { Skipped.Add(j.label + " (axis bone)"); return; }
                j.axis = BindDir(j.bone, to).normalized;
                if (s.unbend)
                {
                    // straight reference: the hand's bind axis turned (shortest way) onto the forearm's axis, keeping its roll
                    Vector3 fore = (bind.Pos(j.bone) - bind.Pos(j.parent)).normalized;
                    j.unbend = Quaternion.FromToRotation(j.axis, fore);
                    j.axis = fore;
                }
            }
            else
            {
                if (s.mirror) j.mirror = bind.Pos(j.bone).x < 0f ? -1f : 1f;   // Pip's left side: yaw and roll flip
                var f = Find(s.upFrom, side); var t = Find(s.upTo, side);
                if (f != null && t != null && bind.Has(f) && bind.Has(t))
                {
                    Vector3 up = (bind.Pos(t) - bind.Pos(f)).normalized;
                    Vector3 fwd = Vector3.ProjectOnPlane(Vector3.forward, up);
                    if (fwd.sqrMagnitude > 1e-4f) j.axes = Quaternion.LookRotation(fwd, up);
                }
            }
            joints.Add(j);
        }

        /// <summary>Direction from a skinned bone toward another at bind (frame space). An end bone has no skin weights, so it has no bind pose: it is a child of <paramref name="from"/>, and its local offset is the direction in <paramref name="from"/>'s own bind frame.</summary>
        Vector3 BindDir(Transform from, Transform to)
        {
            if (bind.Has(to)) return bind.Pos(to) - bind.Pos(from);
            return bind.Rot(from) * to.localPosition.normalized;
        }

        static Quaternion Local(Joint j) => j.directParent ? j.bone.localRotation : Quaternion.Inverse(j.parent.rotation) * j.bone.rotation;

        /// <summary>Rotation of the bone since bind with the parent's motion removed, in the character's axes at bind.</summary>
        static Quaternion Since(Joint j) => j.bindParent * (Local(j) * Quaternion.Inverse(j.localBind)) * Quaternion.Inverse(j.bindParent);

        public void Measure(Sink sink)
        {
            foreach (var j in joints)
            {
                switch (j.spec.kind)
                {
                    case JointKind.Hinge: Hinge(j, sink); break;
                    case JointKind.Euler: EulerJoint(j, sink); break;
                    default: BallJoint(j, sink); break;
                }
            }
        }

        string Track(Joint j, string metric) => who + " " + j.label + " " + metric;

        static string Detail(string label, string metric, float angle, float limit) =>
            label + " " + metric + " " + angle.ToString("F0") + "° (limit " + limit.ToString("F0") + "°)";

        void Emit(Sink sink, Joint j, string metric, float limit, float value, float shown)
        {
            sink(Track(j, metric), limit, Mathf.Max(0f, value), value > limit * 0.6f ? Detail(j.label, metric, shown, limit) : null);
        }

        void Hinge(Joint j, Sink sink)
        {
            Vector3 u = j.lower.position - j.bone.position, l = j.tip.position - j.lower.position;
            Vector3 bindAxis = j.axis == Vector3.zero ? Vector3.zero : j.bone.rotation * j.axis;
            float flex = JointMath.SignedFlex(u, l, bindAxis);
            Emit(sink, j, "flex", j.spec.flexMax, flex, flex);
            Emit(sink, j, "hyper", j.spec.hyperMax, -flex, -flex);
        }

        void EulerJoint(Joint j, Sink sink)
        {
            Quaternion x = Quaternion.Inverse(j.axes) * Since(j) * j.axes;
            Vector3 e = JointMath.Euler(x);
            e.y *= j.mirror; e.z *= j.mirror;
            Axis(sink, j, "pitch", e.x, j.spec.min.x, j.spec.max.x);
            Axis(sink, j, "yaw", e.y, j.spec.min.y, j.spec.max.y);
            Axis(sink, j, "roll", e.z, j.spec.min.z, j.spec.max.z);
        }

        void Axis(Sink sink, Joint j, string name, float angle, float min, float max)
        {
            Emit(sink, j, name + "+", max, angle, angle);
            Emit(sink, j, name + "-", -min, -angle, angle);
        }

        void BallJoint(Joint j, Sink sink)
        {
            JointMath.SwingTwist(Since(j) * Quaternion.Inverse(j.unbend), j.axis, out float swing, out float twist);
            Emit(sink, j, "swing", j.spec.swing, swing, swing);
            Emit(sink, j, "twist", j.spec.twist, Mathf.Abs(twist), twist);
        }
    }
}
