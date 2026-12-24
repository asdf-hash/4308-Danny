using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Two placeholder ski poles (made in code: shaft, grip, basket; named "Kid Pole L/R" so a real model can drop in)
    /// that follow a holder's hand bone every frame, after the pose rig (late execution order): one pole per hand,
    /// both in one hand, or in the instructor's hand. <see cref="MoveTo"/> slides them to new holders over a moment.
    /// The kid model's own poles are removed (<see cref="SkiPoles.Remove"/>) because they are skinned to the arms.
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.Poles)]
    public class LiftPoles : MonoBehaviour
    {
        public const float Length = 0.72f;

        /// <summary>Pole tip direction in the holder's body space (x right, y up, z forward); default: hanging, tips a little back.</summary>
        public Vector3 TipDir = DefaultTip;
        /// <summary>Extra outward tilt per pole (left pole to the left, right pole to the right).</summary>
        public float TipOut = DefaultOut;
        public static readonly Vector3 DefaultTip = new Vector3(0, -1f, -0.3f);
        /// <summary>Seated on the chair: hanging straight down (user: "the sticks should hang straight down"); the leg clearance swings them just off the thighs / shins.</summary>
        public static readonly Vector3 SeatedTip = new Vector3(0, -1f, 0.02f);
        /// <summary>Holder's hand on the lowered bar: hanging straight down too, like <see cref="SeatedTip"/>.</summary>
        public static readonly Vector3 BarTip = SeatedTip;
        public const float DefaultOut = 0.12f;
        /// <summary>Gap kept between a shaft and the holder's thighs / shins (m at scale 1, from the bone line: leg radius + shaft).</summary>
        public const float LegClearance = 0.1f;
        /// <summary>How far forward a pole bulges while it is handed over (m at scale 1).</summary>
        const float HandOverArc = 0.22f;
        /// <summary>A pole changing hands goes out in front (m at scale 1, tip swung forward too), across, then back: round the legs and boots.</summary>
        const float ChangeHandOut = 0.28f, ChangeHandTip = 0.7f;

        class Pole
        {
            public Transform t;
            public Transform hand, body;   // holder hand bone and its character root (for the tilt)
            public float side;             // tilt out: -1 left, +1 right
            public float spread;           // sideways offset in the hand (two poles in one hand)
            public Vector3 fromPos; public Quaternion fromRot;
            public Transform fromBody;     // who is handing it over (null = same holder)
            public bool changesHand;       // same holder, other hand
            public float fromSide;         // side of the old holder it started on
            public Vector3 tip = DefaultTip;   // eased TipDir (changes of TipDir never snap the pole)
        }

        // legs of each holder: (hip, knee) and (knee, ankle) bone pairs, then both feet, found once per body
        readonly System.Collections.Generic.Dictionary<Transform, Transform[]> legs = new System.Collections.Generic.Dictionary<Transform, Transform[]>();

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
                p.fromBody = p.body != body ? p.body : null;
                if (p.fromBody != null) p.fromSide = Mathf.Sign(Vector3.Dot(p.fromPos - p.fromBody.position, p.fromBody.right));
                var hand = i == 0 ? handL : handR;
                p.changesHand = p.body == body && p.hand != null && p.hand != hand;
                p.hand = hand;
                p.body = body;
                p.spread = same ? (i == 0 ? -0.025f : 0.025f) : 0f;
            }
            blendSeconds = Mathf.Max(0.01f, seconds);
            blend = seconds <= 0f ? 1f : 0f;
        }

        public bool Moving => blend < 1f;

        /// <summary>Tips jump straight to <see cref="TipDir"/> (on a reset, behind the title card).</summary>
        public void SnapTips() { foreach (var p in poles) if (p != null) p.tip = TipDir; }

        void LateUpdate()
        {
            if (blend < 1f) blend = Mathf.Min(1f, blend + GameClock.DeltaTime / blendSeconds);
            float e = Mathf.SmoothStep(0, 1, blend);
            Vector3 sum = Vector3.zero;
            float k = 1f - Mathf.Exp(-6f * GameClock.DeltaTime);
            foreach (var p in poles)
            {
                if (p.hand == null || p.body == null) continue;
                // grip in the hand, shaft along TipDir (default: hanging, tips a little back and out, so they don't poke
                // the snow), then swung out just enough to pass outside the holder's legs
                p.tip = Vector3.Lerp(p.tip, TipDir, k);
                bool crossing = blend < 1f && p.changesHand;
                float ahead = crossing ? Mathf.SmoothStep(0, 1, blend / 0.35f) * Mathf.SmoothStep(0, 1, (1f - blend) / 0.35f) : 0f;
                float across = crossing ? Mathf.SmoothStep(0, 1, (blend - 0.2f) / 0.6f) : e;
                Vector3 down = (p.body.right * (p.tip.x + p.side * TipOut) + p.body.up * p.tip.y + p.body.forward * (p.tip.z + ChangeHandTip * ahead)).normalized;
                Vector3 pos = p.hand.position + p.body.right * p.spread;
                // clear of the legs from where the grip is NOW (it slides from the old holder to the new one), not from the destination
                Vector3 gripNow = Vector3.Lerp(p.fromPos, pos, across) + p.body.forward * (ChangeHandOut * p.body.lossyScale.y * ahead);
                // handed to someone else: carried round in front of the old holder, not through their middle
                if (p.fromBody != null) gripNow += p.fromBody.forward * (HandOverArc * p.fromBody.lossyScale.y * Mathf.Sin(Mathf.PI * e));
                float side = Mathf.Sign(Vector3.Dot(gripNow - p.body.position, p.body.right));
                down = ClearOfLegs(p.body, side, gripNow, down);
                var hang = Quaternion.FromToRotation(Vector3.down, down);
                Quaternion rot = crossing ? hang : Quaternion.Slerp(p.fromRot, hang, e);   // same holder: it already hangs this way
                if (blend < 1f && p.fromBody != null)   // on its way: clear of the old holder's legs too
                {
                    Vector3 now = rot * Vector3.down;
                    rot = Quaternion.FromToRotation(now, ClearOfLegs(p.fromBody, p.fromSide, gripNow, now)) * rot;
                }
                p.t.SetPositionAndRotation(gripNow, rot);
                sum += p.t.position + p.t.rotation * Vector3.down * (Length * 0.4f);
            }
            Centre.position = sum * 0.5f;
        }

        /// <summary>
        /// Swings <paramref name="dir"/> outward (away from the body's centre line, about the body's forward axis) by the
        /// smallest angle that keeps the shaft <see cref="LegClearance"/> off the holder's thigh and shin bone lines and the boots.
        /// Continuous: the angle is searched (bisection), not stepped.
        /// </summary>
        Vector3 ClearOfLegs(Transform body, float side, Vector3 grip, Vector3 dir)
        {
            var bones = LegsOf(body);
            if (bones == null) return dir;
            float scale = body.lossyScale.y, r = LegClearance * scale;
            Vector3 outward = body.right * side;
            float Gap(Vector3 d)
            {
                Vector3 a = grip + d * (0.12f * Length), b = grip + d * Length;   // the shaft below the hand
                float g = float.PositiveInfinity;
                for (int i = 0; i < 8; i += 2)
                    if (bones[i] != null && bones[i + 1] != null) g = Mathf.Min(g, SegSeg(a, b, bones[i].position, bones[i + 1].position));
                for (int i = 8; i < 10; i++)   // the boots: on the skis, which the shin's end can leave for a moment while sitting down
                    if (bones[i] != null)
                    {
                        Vector3 ankle = bones[i].position - body.up * (0.05f * scale);
                        g = Mathf.Min(g, SegSeg(a, b, ankle - body.forward * (0.07f * scale), ankle + body.forward * (0.17f * scale)));
                    }
                return g;
            }
            if (Gap(dir) >= r) return dir;
            Vector3 At(float deg) => Vector3.RotateTowards(dir, outward, deg * Mathf.Deg2Rad, 0f);
            float lo = 0f, hi = 70f;
            if (Gap(At(hi)) < r) return At(hi);
            for (int i = 0; i < 8; i++) { float m = 0.5f * (lo + hi); if (Gap(At(m)) >= r) hi = m; else lo = m; }
            return At(hi);
        }

        Transform[] LegsOf(Transform body)
        {
            if (legs.TryGetValue(body, out var b)) return b;
            Transform F(string n) => InstructorArmIK.FindDeep(body, n);
            b = new[] { F("leg.L"), F("shin.L"), F("shin.L"), F("shin.L_end"), F("leg.R"), F("shin.R"), F("shin.R"), F("shin.R_end"), F("foot.L"), F("foot.R") };
            if (b[0] == null && b[4] == null) b = null;
            legs[body] = b;
            return b;
        }

        /// <summary>Closest distance between segments ab and cd.</summary>
        static float SegSeg(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 u = b - a, v = d - c, w = a - c;
            float A = Vector3.Dot(u, u), B = Vector3.Dot(u, v), C = Vector3.Dot(v, v), D = Vector3.Dot(u, w), E = Vector3.Dot(v, w);
            float den = A * C - B * B, sN, sD = den, tN, tD = den;
            if (den < 1e-8f) { sN = 0f; sD = 1f; tN = E; tD = C; }
            else
            {
                sN = B * E - C * D; tN = A * E - B * D;
                if (sN < 0f) { sN = 0f; tN = E; tD = C; } else if (sN > sD) { sN = sD; tN = E + B; tD = C; }
            }
            if (tN < 0f) { tN = 0f; sN = Mathf.Clamp(-D, 0f, A); sD = A; }
            else if (tN > tD) { tN = tD; sN = Mathf.Clamp(B - D, 0f, A); sD = A; }
            float sc = Mathf.Abs(sN) < 1e-8f ? 0f : sN / sD, tc = Mathf.Abs(tN) < 1e-8f ? 0f : tN / tD;
            return (w + sc * u - tc * v).magnitude;
        }
    }
}
