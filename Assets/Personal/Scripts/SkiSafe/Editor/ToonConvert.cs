using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SkiSafe.EditorTools
{
    /// <summary>
    /// Moves the world's URP/Lit materials onto the cartoony shaders (<c>SkiSafe/World Toon[ Outlined]</c>) in place:
    /// property names match, so colours and textures stay; every scene, prefab and builder keeps its references.
    /// Per-material extras (height gradient, snow patches, outline) come from the role found by name/prefab below, so
    /// they are re-applied on every run. Not touched: Pip, UI, particles, sky, transparent / cut-out materials.
    /// Menu: Ski Safe > Toon > Convert Materials / Restore Lit.
    /// </summary>
    [InitializeOnLoad]
    public static class ToonConvert
    {
        public const string Version = "convert-3";
        const string VersionKey = "SkiSafe.ToonConvert.Version";
        const string Lit = "Universal Render Pipeline/Lit";
        const string Ski = "Assets/Imported/Ski - Props for Winter Runner/models/";

        static readonly string[] Roots =
        {
            "Assets/Imported/Ski - Props for Winter Runner", "Assets/Imported/VNB - Home Set", "Assets/Imported/LowPolyInteriorsFree",
            "Assets/Personal/Materials", "Assets/Personal/Generated/Lift",
        };

        enum Role { Prop, Character, Tree, Snow, SnowPatchy, Lodge, Peak }

        static ToonConvert()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (EditorPrefs.GetString(VersionKey, "") != Version) All();
            };
        }

        [MenuItem("Ski Safe/Toon/Convert Materials")]
        public static void Menu() => All();

        /// <summary>Converts every eligible material under <see cref="Roots"/>; returns how many changed.</summary>
        public static int All()
        {
            ToonLookAssets.Ensure();
            var plain = AssetDatabase.LoadAssetAtPath<Shader>(ToonLookAssets.WorldShader);
            var outlined = AssetDatabase.LoadAssetAtPath<Shader>(ToonLookAssets.OutlinedShader);
            if (plain == null || outlined == null) { Debug.LogError("[SkiSafe] toon: world shaders not found"); return 0; }

            var chars = Deps(Ski + "prefab/skier_1.prefab", Ski + "prefab/skier_2.prefab");
            var trees = Deps(Ski + "prefab/tree.prefab", Ski + "prefab/trees.prefab");
            int changed = 0;
            var roots = Roots.Where(AssetDatabase.IsValidFolder).ToArray();
            foreach (var guid in AssetDatabase.FindAssets("t:Material", roots))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".mat")) continue;   // materials embedded in models can't be saved
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader == null || m.name.StartsWith("Pip") || m.name == "Sky") continue;
                string sn = m.shader.name;
                bool toon = ToonMaterials.IsToon(m);
                if (!toon && (sn != Lit || !m.HasProperty("_BaseColor") || m.GetFloat("_Surface") > 0.5f || m.GetFloat("_AlphaClip") > 0.5f)) continue;
                var role = RoleOf(path, m.name, chars, trees);
                bool ink = Outlined(role);
                var sh = ink ? outlined : plain;
                if (m.shader != sh)
                {
                    bool emissive = m.IsKeywordEnabled("_EMISSION");
                    m.shader = sh;
                    m.shaderKeywords = new string[0];
                    if (!emissive && m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);   // Lit ignored it without the keyword
                    changed++;
                }
                // each outline group has its own stencil value: a character's outline never draws over a prop, nor a prop's over a character
                if (ink && m.HasProperty("_StencilRef")) m.SetFloat("_StencilRef", role == Role.Character ? 6 : 7);
                Extras(m, role);
                WorldTextures.Apply(m);
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
            ToonMeshPostprocessor.ReimportOnce();
            EditorPrefs.SetString(VersionKey, Version);
            Debug.Log("[SkiSafe] toon: " + changed + " materials moved to World Toon");
            return changed;
        }

        [MenuItem("Ski Safe/Toon/Restore Lit Materials")]
        public static void Restore()
        {
            var lit = Shader.Find(Lit);
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", Roots.Where(AssetDatabase.IsValidFolder).ToArray()))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (!ToonMaterials.IsToon(m)) continue;
                m.shader = lit; n++;
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
            EditorPrefs.SetString(VersionKey, "restored");
            Debug.Log("[SkiSafe] toon: " + n + " materials restored to Lit (auto-convert off until Convert Materials is run)");
        }

        /// <summary>
        /// Models with embedded URP/Lit materials (the lodge FBXs) can't be converted in place: their scene instances get a
        /// toon twin asset (<c>Generated/Toon/&lt;name&gt;_&lt;hash&gt;.mat</c>: same colour, texture and emission) as a scene override.
        /// Returns how many renderers changed.
        /// </summary>
        public static int ConvertSceneRenderers(UnityEngine.SceneManagement.Scene scene)
        {
            var plain = AssetDatabase.LoadAssetAtPath<Shader>(ToonLookAssets.WorldShader);
            if (plain == null || !scene.IsValid()) return 0;
            int changed = 0;
            var renderers = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true));
            foreach (var r in renderers)
            {
                if (r is ParticleSystemRenderer || r is SpriteRenderer || r is TrailRenderer || r is LineRenderer || r.name.StartsWith("Pip")) continue;
                var mats = r.sharedMaterials;
                bool dirty = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || m.shader == null || m.shader.name != Lit || !m.HasProperty("_BaseColor") || m.GetFloat("_Surface") > 0.5f || m.GetFloat("_AlphaClip") > 0.5f) continue;
                    mats[i] = Twin(m, plain);
                    dirty = true;
                }
                if (dirty) { r.sharedMaterials = mats; changed++; }
            }
            return changed;
        }

        static Material Twin(Material lit, Shader toon)
        {
            var c = lit.GetColor("_BaseColor");
            var map = lit.HasProperty("_BaseMap") ? lit.GetTexture("_BaseMap") : null;
            var em = lit.IsKeywordEnabled("_EMISSION") && lit.HasProperty("_EmissionColor") ? lit.GetColor("_EmissionColor") : Color.black;
            string key = ColorUtility.ToHtmlStringRGBA(c) + (map != null ? AssetDatabase.GetAssetPath(map) : "") + ColorUtility.ToHtmlStringRGBA(em);
            string path = ToonLookAssets.GenDir + "/" + lit.name + "_" + Hash128.Compute(key).ToString().Substring(0, 6) + ".mat";
            var t = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (t == null) { t = new Material(toon) { name = System.IO.Path.GetFileNameWithoutExtension(path) }; AssetDatabase.CreateAsset(t, path); }
            t.shader = toon;
            t.SetColor("_BaseColor", c);
            t.SetTexture("_BaseMap", map);
            if (lit.HasProperty("_BaseMap")) { t.SetTextureScale("_BaseMap", lit.GetTextureScale("_BaseMap")); t.SetTextureOffset("_BaseMap", lit.GetTextureOffset("_BaseMap")); }
            t.SetColor("_EmissionColor", em);
            Extras(t, Role.Lodge);
            EditorUtility.SetDirty(t);
            return t;
        }

        static HashSet<string> Deps(params string[] assets)
        {
            var set = new HashSet<string>();
            foreach (var a in assets)
                if (AssetDatabase.LoadAssetAtPath<Object>(a) != null)
                    foreach (var d in AssetDatabase.GetDependencies(a, true)) if (d.EndsWith(".mat")) set.Add(d);
            return set;
        }

        static Role RoleOf(string path, string name, HashSet<string> chars, HashSet<string> trees)
        {
            string n = name.ToLowerInvariant();
            if (chars.Contains(path) && !trees.Contains(path)) return Role.Character;
            if (trees.Contains(path) || n.StartsWith("tree")) return Role.Tree;
            if (n.Contains("peak")) return Role.Peak;
            if (n == "snow") return Role.Snow;
            if (n.Contains("snow")) return Role.SnowPatchy;
            if (path.Contains("VNB - Home Set") || path.Contains("LowPolyInteriors")) return Role.Lodge;
            return Role.Prop;
        }

        /// <summary>Ink outline on characters, trees, props and the lodge; not on snow or the peaks.</summary>
        static bool Outlined(Role r) => r == Role.Character || r == Role.Tree || r == Role.Prop || r == Role.Lodge;

        static void Extras(Material m, Role r)
        {
            float gradient, height = 3.5f, noise = 0f;
            switch (r)
            {
                case Role.Character: gradient = 0.5f; height = 2.2f; break;
                case Role.Tree: gradient = 1f; height = 4f; break;
                case Role.Snow: case Role.Peak: gradient = 0f; break;
                case Role.SnowPatchy: gradient = 0f; noise = 0.6f; break;
                case Role.Lodge: gradient = 0.5f; height = 2.5f; break;
                default: gradient = 0.6f; break;
            }
            Put(m, "_Gradient", gradient); Put(m, "_GradientHeight", height); Put(m, "_Noise", noise);
            Put(m, "_NoiseScale", 0.35f); Put(m, "_ShadowTintMul", 1f);
            Put(m, "_SmoothTangent", r == Role.Character ? 1f : 0f);
        }

        static void Put(Material m, string prop, float v) { if (m.HasProperty(prop)) m.SetFloat(prop, v); }
    }
}
