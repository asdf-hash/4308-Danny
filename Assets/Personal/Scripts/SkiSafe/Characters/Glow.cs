using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Makes an object pulse with a warm glow (emission on instanced copies of its materials; originals restored
    /// on <see cref="Off"/>). Uses unscaled time so it keeps pulsing during a freeze.
    /// </summary>
    public class Glow : MonoBehaviour
    {
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        public static readonly Color DefaultColor = new Color(1f, 0.85f, 0.3f);

        public Color color = DefaultColor;
        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<Material[]> originals = new List<Material[]>();
        readonly List<Material> copies = new List<Material>();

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
            if (g != null) Destroy(g);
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
            foreach (var m in copies) if (m != null && m.HasProperty(EmissionId)) m.SetColor(EmissionId, c);
        }

        void OnDisable()
        {
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] != null) renderers[i].sharedMaterials = originals[i];
            foreach (var m in copies) if (m != null) Destroy(m);
            renderers.Clear();
            originals.Clear();
            copies.Clear();
        }
    }
}
