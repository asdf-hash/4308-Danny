using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Two placeholder ski poles (made in code: shaft, grip, basket; named "Kid Pole L/R" so a real model can drop in)
    /// that follow a holder's hand bone every frame, after the pose rig (late execution order): one pole per hand,
    /// both in one hand, or in the instructor's hand. <see cref="MoveTo"/> slides them to new holders over a moment.
    /// The kid model's own poles are removed (<see cref="SkiPoles.Remove"/>) because they are skinned to the arms.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class LiftPoles : MonoBehaviour
    {
        public const float Length = 0.72f;

        /// <summary>Pole tip direction in the holder's body space (x right, y up, z forward); default: hanging, tips a little back.</summary>
        public Vector3 TipDir = DefaultTip;
        /// <summary>Extra outward tilt per pole (left pole to the left, right pole to the right).</summary>
        public float TipOut = DefaultOut;
        public static readonly Vector3 DefaultTip = new Vector3(0, -1f, -0.3f);
        public const float DefaultOut = 0.12f;

        class Pole
        {
            public Transform t;
            public Transform hand, body;   // holder hand bone and its character root (for the tilt)
            public float side;             // tilt out: -1 left, +1 right
            public float spread;           // sideways offset in the hand (two poles in one hand)
            public Vector3 fromPos; public Quaternion fromRot;
        }

        readonly Pole[] poles = new Pole[2];
        float blend = 1f, blendSeconds = 0.6f;

        public Transform Centre { get; private set; }

        public static LiftPoles Create(Material shaft, Material dark)
        {
            var go = new GameObject("Kid Poles");
            var p = go.AddComponent<LiftPoles>();
            p.Centre = new GameObject("Poles Centre").transform;
            p.Centre.SetParent(go.transform, false);
            for (int i = 0; i < 2; i++)
            {
                var pole = new GameObject(i == 0 ? "Kid Pole L" : "Kid Pole R").transform;
                pole.SetParent(go.transform, false);
                Part(PrimitiveType.Cylinder, "Shaft", pole, new Vector3(0, -Length * 0.5f, 0), new Vector3(0.022f, Length * 0.5f, 0.022f), shaft);
                Part(PrimitiveType.Cylinder, "Grip", pole, new Vector3(0, -0.05f, 0), new Vector3(0.04f, 0.06f, 0.04f), dark);
                Part(PrimitiveType.Cylinder, "Basket", pole, new Vector3(0, -Length + 0.07f, 0), new Vector3(0.09f, 0.006f, 0.09f), dark);
                p.poles[i] = new Pole { t = pole, side = i == 0 ? -1 : 1 };
            }
            return p;
        }

        static void Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (m != null) go.GetComponent<Renderer>().sharedMaterial = m;
        }

        /// <summary>Wrist straps: a loop hanging from each grip (picture tiles: "straps around my wrists").</summary>
        public void ShowStraps(Material m, bool on = true)
        {
            foreach (var p in poles)
            {
                var strap = p.t.Find("Strap");
                if (strap == null && on)
                {
                    strap = new GameObject("Strap").transform;
                    strap.SetParent(p.t, false);
                    // a flat band around the wrist, just above the grip
                    Part(PrimitiveType.Cylinder, "Strap Band", strap, new Vector3(0, 0.02f, 0), new Vector3(0.15f, 0.025f, 0.15f), m);
                }
                if (strap != null) strap.gameObject.SetActive(on);
            }
        }

        /// <summary>Holders for the left and right pole (same hand twice = both poles in that hand). Seconds 0 = jump.</summary>
        public void MoveTo(Transform handL, Transform handR, Transform body, float seconds = 0.6f)
        {
            bool same = handL == handR;
            for (int i = 0; i < 2; i++)
            {
                var p = poles[i];
                p.fromPos = p.t.position; p.fromRot = p.t.rotation;
                p.hand = i == 0 ? handL : handR;
                p.body = body;
                p.spread = same ? (i == 0 ? -0.025f : 0.025f) : 0f;
            }
            blendSeconds = Mathf.Max(0.01f, seconds);
            blend = seconds <= 0f ? 1f : 0f;
        }

        public bool Moving => blend < 1f;

        void LateUpdate()
        {
            if (blend < 1f) blend = Mathf.Min(1f, blend + Time.unscaledDeltaTime / blendSeconds);
            float e = Mathf.SmoothStep(0, 1, blend);
            Vector3 sum = Vector3.zero;
            foreach (var p in poles)
            {
                if (p.hand == null || p.body == null) continue;
                // grip in the hand, shaft along TipDir (default: hanging, tips a little back and out, so they don't poke the snow)
                Vector3 down = (p.body.right * (TipDir.x + p.side * TipOut) + p.body.up * TipDir.y + p.body.forward * TipDir.z).normalized;
                Vector3 pos = p.hand.position + p.body.right * p.spread;
                Quaternion rot = Quaternion.FromToRotation(Vector3.down, down);
                p.t.SetPositionAndRotation(Vector3.Lerp(p.fromPos, pos, e), Quaternion.Slerp(p.fromRot, rot, e));
                sum += p.t.position + p.t.rotation * Vector3.down * (Length * 0.4f);
            }
            Centre.position = sum * 0.5f;
        }
    }
}
