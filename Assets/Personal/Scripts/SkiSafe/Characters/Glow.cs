using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Makes an object pulse with a warm glow on instanced copies of its materials (originals restored on
    /// <see cref="Off"/>): emission, plus the base colour pulsing toward the glow colour. The tint works in every
    /// player: a build keeps only the shader variants its materials use, so an emission keyword turned on at run time
    /// can do nothing there (WebGL). Uses unscaled time so it keeps pulsing during a freeze.
    /// </summary>
    public class Glow : MonoBehaviour
    {
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseId = Shader.PropertyToID("_BaseColor");
        /// <summary>How far the base colour moves toward the glow colour at the pulse's peak.</summary>
        const float TintPeak = 0.6f;
        public static readonly Color DefaultColor = new Color(1f, 0.85f, 0.3f);

        public Color color = DefaultColor;
        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<Material[]> originals = new List<Material[]>();
        readonly List<Material> copies = new List<Material>();
        readonly List<Color> bases = new List<Color>();

        public static Glow On(Transform t) => On(t, DefaultColor);

        public static Glow On(Transform t, Color c)
        {
            if (t == null) return null;
            var g = t.GetComponent<Glow>() ?? t.gameObject.AddComponent<Glow>();
            g.color = c;
            return g;
        }

        public static void Off(Transform t)
        {
            if (t == null) return;
            var g = t.GetComponent<Glow>();
            if (g == null) return;
            g.enabled = false;   // restore the materials now: a Glow switched on next (e.g. on a child) must copy the originals
            Destroy(g);
        }

        void OnEnable()
        {
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                var shared = r.sharedMaterials;
                var inst = new Material[shared.Length];
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    inst[i] = new Material(shared[i]) { name = shared[i].name + " (glow)" };
                    inst[i].EnableKeyword("_EMISSION");
                    inst[i].globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    copies.Add(inst[i]);
                    bases.Add(inst[i].HasProperty(BaseId) ? inst[i].GetColor(BaseId) : Color.white);
                }
                renderers.Add(r);
                originals.Add(shared);
                r.sharedMaterials = inst;
            }
        }

        void Update()
        {
            float k = 0.35f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));
            var c = color * k;
            Color tint = color.maxColorComponent > 1f ? color / color.maxColorComponent : color;
            tint.a = 1f;
            for (int i = 0; i < copies.Count; i++)
            {
                var m = copies[i];
                if (m == null) continue;
                if (m.HasProperty(EmissionId)) m.SetColor(EmissionId, c);
                if (m.HasProperty(BaseId)) { var b = Color.Lerp(bases[i], tint, k / 0.7f * TintPeak); b.a = bases[i].a; m.SetColor(BaseId, b); }
            }
        }

        void OnDisable()
        {
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] != null) renderers[i].sharedMaterials = originals[i];
            foreach (var m in copies) if (m != null) Destroy(m);
            renderers.Clear();
            originals.Clear();
            copies.Clear();
            bases.Clear();
        }
    }
}
