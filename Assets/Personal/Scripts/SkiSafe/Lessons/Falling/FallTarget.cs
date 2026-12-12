using System;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// A big tap target lying on the snow in lesson 2: a disc (a spot to sit, hands, a place to move to) or a pair of
    /// ghost skis (where the skis could go), with a bobbing ball above so small kids see it. Right targets and decoys
    /// look the same; the instructor's <see cref="Instructor.Cue(Transform)"/> glow tells them apart when helping.
    /// Tapping is judged by screen distance (<see cref="ScreenDistance"/>), so no colliders are needed.
    /// </summary>
    public class FallTarget : MonoBehaviour
    {
        public static readonly Color Colour = new Color(0.35f, 0.85f, 1f);

        /// <summary>Tap id (a loose ski gets the id of the step that steps into it).</summary>
        public string Id { get; set; }
        /// <summary>Survives a step change (a loose ski lying in the snow); the lesson removes it itself.</summary>
        public bool Keep { get; set; }
        bool still;   // no pulsing (a ski lying in the snow)
        /// <summary>Rough world radius, for the tap tolerance.</summary>
        public float Radius { get; private set; }
        Transform ball;
        float phase;

        /// <summary>Ski lengths around the binding (boot) point: the Winter Runner kid's ski (1.438 m ahead, 0.679 m behind).</summary>
        public const float SkiAhead = 1.438f, SkiBehind = 0.679f;

        /// <summary>
        /// PLACEHOLDER loose ski lying in the snow (named "Loose Ski … (placeholder)"; swap for a real single-ski model):
        /// origin = the binding point on the snow, the ski along its forward (z), red like the kid's skis, a dark
        /// binding block. No ball, no pulse: the instructor's cue glows it when it's the thing to step into.
        /// </summary>
        public static FallTarget Ski(string name, Func<Color, Material> mat)
        {
            var t = Make("", Vector3.zero, Quaternion.identity, 0.35f);
            t.gameObject.name = "Loose Ski " + name + " (placeholder)";
            t.Keep = true;
            t.still = true;
            var red = mat(new Color(0.86f, 0.12f, 0.12f));
            float len = SkiAhead + SkiBehind, mid = (SkiAhead - SkiBehind) * 0.5f;
            Part(PrimitiveType.Cube, "Ski", t.transform, new Vector3(0, 0.0125f, mid - 0.06f), Quaternion.identity, new Vector3(0.09f, 0.025f, len - 0.12f), red);
            Part(PrimitiveType.Cube, "Tip", t.transform, new Vector3(0, 0.035f, SkiAhead - 0.06f), Quaternion.Euler(-25f, 0, 0), new Vector3(0.09f, 0.022f, 0.14f), red);
            Part(PrimitiveType.Cube, "Binding", t.transform, new Vector3(0, 0.05f, 0.02f), Quaternion.identity, new Vector3(0.085f, 0.05f, 0.3f), mat(new Color(0.18f, 0.18f, 0.2f)));
            return t;
        }

        public static FallTarget Disc(string id, Vector3 pos, Quaternion rot, float diameter, Func<Color, Material> mat)
        {
            var t = Make(id, pos, rot, diameter * 0.5f);
            Part(PrimitiveType.Cylinder, "Disc", t.transform, new Vector3(0, 0.02f, 0), Quaternion.identity, new Vector3(diameter, 0.012f, diameter), mat(Colour));
            Part(PrimitiveType.Cylinder, "Rim", t.transform, new Vector3(0, 0.012f, 0), Quaternion.identity, new Vector3(diameter * 1.15f, 0.008f, diameter * 1.15f), mat(Color.white));
            t.AddBall(mat);
            return t;
        }

        /// <summary>Two ghost skis lying along the target's forward (z), tips slightly up.</summary>
        public static FallTarget GhostSkis(string id, Vector3 pos, Quaternion rot, Func<Color, Material> mat)
        {
            var t = Make(id, pos, rot, 0.65f);
            var m = mat(Colour);
            foreach (float x in new[] { -0.13f, 0.13f })
            {
                Part(PrimitiveType.Cube, "Ski", t.transform, new Vector3(x, 0.025f, 0), Quaternion.identity, new Vector3(0.1f, 0.03f, 1.15f), m);
                Part(PrimitiveType.Cube, "Tip", t.transform, new Vector3(x, 0.06f, 0.62f), Quaternion.Euler(-30, 0, 0), new Vector3(0.1f, 0.03f, 0.16f), m);
            }
            Part(PrimitiveType.Cylinder, "Shadow", t.transform, new Vector3(0, 0.01f, 0), Quaternion.identity, new Vector3(0.75f, 0.006f, 1.35f), mat(Color.white));
            t.AddBall(mat);
            return t;
        }

        static FallTarget Make(string id, Vector3 pos, Quaternion rot, float radius)
        {
            var go = new GameObject("Target " + id);
            go.transform.SetPositionAndRotation(pos, rot);
            var t = go.AddComponent<FallTarget>();
            t.Id = id;
            t.Radius = radius;
            t.phase = (id.GetHashCode() & 255) / 40f;
            return t;
        }

        void AddBall(Func<Color, Material> mat)
        {
            ball = Part(PrimitiveType.Sphere, "Ball", transform, new Vector3(0, 0.75f, 0), Quaternion.identity, Vector3.one * 0.16f, mat(Colour)).transform;
        }

        static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Pixels from a screen point to the target, minus its on-screen radius (≤ 0 = on it).</summary>
        public float ScreenDistance(Camera cam, Vector2 screen)
        {
            Vector3 c = cam.WorldToScreenPoint(transform.position);
            if (c.z <= 0) return float.MaxValue;
            Vector3 edge = cam.WorldToScreenPoint(transform.position + cam.transform.right * Radius);
            float r = Vector2.Distance(c, edge);
            return Vector2.Distance(screen, c) - r;
        }

        void Update()
        {
            if (still) return;
            float t = Time.unscaledTime + phase;
            if (ball != null) ball.localPosition = new Vector3(0, 0.7f + Mathf.Sin(t * 3f) * 0.08f, 0);
            float s = 1f + Mathf.Sin(t * 2.2f) * 0.04f;
            transform.localScale = new Vector3(s, 1, s);
        }
    }
}
