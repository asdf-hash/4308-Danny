using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace SkiSafe
{
    /// <summary>
    /// Pointing arms for the rigged skier_2 model, built at runtime with Animation Rigging: one Rig with a
    /// TwoBone IK constraint per arm (upper arm hand.X → forearm hand_2.X → fingers.X; shoulder is H.X).
    /// <see cref="PointAt"/> blends the arm on the target's side up toward it; <see cref="Release"/> lowers it.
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
            public float length;
            public float weight, want;
        }

        Arm left, right;
        Arm active;
        Vector3 pointAt;
        RigBuilder builder;

        public bool IsValid => left != null || right != null;
        public float BlendSpeed = 3f;
        /// <summary>How far the arm reaches toward the target, as a share of the arm length (1 = straight).</summary>
        public float Reach = 0.97f;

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
            ik.right = ik.MakeArm(go.transform, rigGo.transform, "R");
            ik.left = ik.MakeArm(go.transform, rigGo.transform, "L");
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

        Arm MakeArm(Transform search, Transform rigRoot, string side)
        {
            foreach (var names in ArmNames)
            {
                var r = FindDeep(search, string.Format(names[0], side));
                var m = FindDeep(search, string.Format(names[1], side));
                var t = FindDeep(search, string.Format(names[2], side));
                if (r == null || m == null || t == null || m.parent != r || t.parent != m) continue;

                var a = new Arm { root = r, mid = m, tip = t };
                a.length = Vector3.Distance(r.position, m.position) + Vector3.Distance(m.position, t.position);
                var c = new GameObject("Point IK " + side);
                c.transform.SetParent(rigRoot, false);
                a.target = new GameObject("Point Target " + side).transform;
                a.target.SetParent(c.transform, false);
                a.target.position = t.position;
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

        /// <summary>Points with the arm on the target's side (relative to the character's facing).</summary>
        public void PointAt(Vector3 worldPoint)
        {
            pointAt = worldPoint;
            var body = transform;
            bool useRight = Vector3.Dot(worldPoint - body.position, body.right) >= 0;
            var want = useRight ? (right ?? left) : (left ?? right);
            if (active != null && active != want) active.want = 0;
            active = want;
            if (active != null) active.want = 1;
        }

        public void Release()
        {
            if (active != null) active.want = 0;
            active = null;
        }

        public bool IsPointing => active != null && active.weight > 0.5f;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            Step(right, dt);
            Step(left, dt);
        }

        void Step(Arm a, float dt)
        {
            if (a == null) return;
            a.weight = Mathf.MoveTowards(a.weight, a.want, dt * BlendSpeed);
            a.ik.weight = Mathf.SmoothStep(0, 1, a.weight);
            if (a != active) return;
            // reach toward the point along the shoulder→target line; elbow hint out to the side and down
            Vector3 sh = a.root.position;
            Vector3 dir = (pointAt - sh).normalized;
            a.target.position = sh + dir * a.length * Reach;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            if (Vector3.Dot(side, a.root.position - transform.position) < 0) side = -side;
            a.hint.position = sh + dir * a.length * 0.5f + (side * 0.6f - Vector3.up * 0.4f) * a.length * 0.5f;
        }
    }
}
