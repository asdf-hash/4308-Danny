using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// The placeholder speech bubble of the "bar coming down" tile: a white oval with a red "!" that sits beside the
    /// kid's head (every LateUpdate, after the pose rig: the head bone is where the pose put it) on the side the kid
    /// turns toward, facing the snapshot camera, with two small trailing circles (the tail) leading from its edge toward
    /// the kid's head. The tail direction is worked out in the picture's own plane (<see cref="TailDirection"/>), so it
    /// reads right from any camera angle (it was built in the kid's space and pointed away from the head).
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.Poles)]
    public class LiftWarnBubble : MonoBehaviour
    {
        /// <summary>Half sizes of the oval (m at scale 1), the same as the mesh built by <see cref="Create"/>.</summary>
        public static readonly Vector2 Half = new Vector2(0.18f, 0.14f);

        public Transform head;
        /// <summary>From the kid toward the camera (world).</summary>
        public Vector3 viewDir = Vector3.back;
        /// <summary>The side of the head the bubble goes: world direction the kid turns toward (his left, toward the other riders).</summary>
        public Vector3 sideDir = Vector3.right;
        public float scale = 1f;
        Transform tailNear, tailFar;

        /// <summary>Gain of the last frame placed: how much closer to the head the tail's far end is than the bubble's centre (m). Positive = pointing at the head.</summary>
        public static float LastTailGain { get; private set; }

        /// <summary>Unit direction in the picture plane (x along <paramref name="right"/>, y along <paramref name="up"/>) from the bubble toward the head.</summary>
        public static Vector2 TailDirection(Vector3 bubble, Vector3 headPos, Vector3 right, Vector3 up)
        {
            Vector3 d = headPos - bubble;
            var v = new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, up));
            return v.sqrMagnitude < 1e-8f ? Vector2.down : v.normalized;
        }

        /// <summary>Distance from an oval's centre to its edge along the unit direction <paramref name="d"/>.</summary>
        public static float EdgeDistance(Vector2 d) => 1f / Mathf.Sqrt((d.x / Half.x) * (d.x / Half.x) + (d.y / Half.y) * (d.y / Half.y));

        public static LiftWarnBubble Create(Transform parent, Material bubbleMat, Material markMat)
        {
            var root = new GameObject("Speech Bubble");
            root.transform.SetParent(parent, false);
            var b = root.AddComponent<LiftWarnBubble>();
            Part(PrimitiveType.Sphere, "Bubble", root.transform, Vector3.zero, new Vector3(Half.x * 2f, Half.y * 2f, 0.05f), bubbleMat);
            b.tailNear = Part(PrimitiveType.Sphere, "Bubble Tail", root.transform, Vector3.zero, new Vector3(0.08f, 0.08f, 0.04f), bubbleMat);
            b.tailFar = Part(PrimitiveType.Sphere, "Bubble Tail Small", root.transform, Vector3.zero, new Vector3(0.05f, 0.05f, 0.03f), bubbleMat);
            Part(PrimitiveType.Cube, "Mark Line", root.transform, new Vector3(0, 0.03f, -0.03f), new Vector3(0.045f, 0.13f, 0.01f), markMat);
            Part(PrimitiveType.Cube, "Mark Dot", root.transform, new Vector3(0, -0.075f, -0.03f), new Vector3(0.045f, 0.04f, 0.01f), markMat);
            return b;
        }

        static Transform Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 size, Material m)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g.transform;
        }

        void LateUpdate()
        {
            if (head == null || tailNear == null) return;
            Vector3 f = -viewDir.normalized;                       // camera looks along f
            Vector3 right = Vector3.Cross(Vector3.up, f).normalized;   // screen right
            Vector3 up = Vector3.Cross(f, right);
            // beside the head, on the side the kid turns toward (as it appears in the picture), a little above it
            float screenSide = Mathf.Sign(Vector3.Dot(sideDir, right));
            if (screenSide == 0f) screenSide = 1f;
            Vector3 pos = head.position + (right * screenSide * 0.5f + up * 0.2f) * scale;
            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(f, up));
            transform.localScale = Vector3.one * scale;
            // two trailing circles from the oval's edge toward the head
            Vector2 d = TailDirection(pos, head.position, right, up);
            float edge = EdgeDistance(d);
            tailNear.localPosition = new Vector3(d.x, d.y, 0) * (edge + 0.05f);
            tailFar.localPosition = new Vector3(d.x, d.y, 0) * (edge + 0.12f);
            LastTailGain = Vector3.Distance(pos, head.position) - Vector3.Distance(tailFar.position, head.position);
        }
    }
}
