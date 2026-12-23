using System.Linq;
using NUnit.Framework;
using SkiSafe.EditorTools;
using UnityEditor;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>The cartoony world look: shaders, settings asset, looks, material conversion, outline normals.</summary>
    public class ToonLookTests
    {
        [OneTimeSetUp]
        public void Setup() => ToonLookAssets.Ensure();

        [Test]
        public void Shaders_AreFoundAndSupported()
        {
            foreach (var n in new[] { ToonMaterials.ShaderName, ToonMaterials.OutlinedShaderName, ToonMaterials.SkyShaderName, "SkiSafe/Sky Mountains" })
            {
                var sh = Shader.Find(n);
                Assert.IsNotNull(sh, n + " not found");
                Assert.IsTrue(sh.isSupported, n + " not supported (compile error? see Editor.log)");
            }
        }

        [Test]
        public void SettingsAsset_ReferencesTheShadersAndHasThreeLooks()
        {
            var s = Resources.Load<ToonLookSettings>(ToonLookSettings.ResourcePath);
            Assert.IsNotNull(s, "Resources/" + ToonLookSettings.ResourcePath + " missing: Ski Safe > Toon > Reset Looks To Defaults");
            Assert.IsNotNull(s.worldToon);
            Assert.IsNotNull(s.worldToonOutlined);
            Assert.IsNotNull(s.skyGradient);
            Assert.IsNotNull(s.skyMaterial);
            Assert.AreEqual(3, s.presets.Length);
        }

        [Test]
        public void Looks_HaveSaneNumbers()
        {
            foreach (var p in ToonPresets.Defaults())
            {
                Assert.IsNotEmpty(p.name);
                Assert.Less(p.shadowStep, p.midStep, p.name);
                Assert.That(p.midLevel, Is.InRange(0.05f, 0.95f), p.name);
                Assert.That(p.bandSoftness, Is.InRange(0.001f, 0.3f), p.name);
                Assert.That(p.sunIntensity, Is.InRange(0.3f, 2f), p.name);
                Assert.GreaterOrEqual(p.outlineScreen, 0f, p.name);
                Assert.Less(p.fogStart, p.fogEnd, p.name);
            }
        }

        [Test]
        public void Flat_IsToonAndKeepsTheGlowAndOutfitProperties()
        {
            var plain = ToonMaterials.Flat(Color.red);
            var inked = ToonMaterials.Flat(Color.blue, true, 0.5f);
            Assert.IsTrue(ToonMaterials.IsToon(plain));
            Assert.AreEqual(ToonMaterials.OutlinedShaderName, inked.shader.name);
            foreach (var m in new[] { plain, inked })
                foreach (var prop in new[] { "_BaseColor", "_BaseMap", "_EmissionColor" })
                    Assert.IsTrue(m.HasProperty(prop), m.shader.name + " lacks " + prop + " (Glow and SkierOutfit use it)");
            Assert.AreEqual(Color.red, plain.GetColor("_BaseColor"));
            Assert.AreEqual(0.5f, inked.GetFloat("_Gradient"), 1e-4f);
            Object.DestroyImmediate(plain); Object.DestroyImmediate(inked);
        }

        [Test]
        public void SettingLook_PushesTheShaderGlobals()
        {
            int before = ToonLook.Index;
            try
            {
                ToonLook.SetPreset(1);
                var p = ToonLook.Presets[1];
                Assert.AreEqual(p.midLevel, Shader.GetGlobalVector("_ToonBands").z, 1e-4f);
                if (ToonLook.OutlineOn) Assert.AreEqual(p.outlineScreen, Shader.GetGlobalVector("_ToonOutline").x, 1e-4f);
                var zenith = QualitySettings.activeColorSpace == ColorSpace.Linear ? p.skyZenith.linear : p.skyZenith;   // globals are handed over linear
                Assert.AreEqual(zenith.b, Shader.GetGlobalColor("_ToonSkyZenith").b, 1e-3f);
            }
            finally { ToonLook.SetPreset(before); }
        }

        [Test]
        public void PersonalMaterials_AreToonExceptTransparentOnes()
        {
            ToonConvert.All();
            var bad = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Personal/Materials" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>)
                .Where(m => m != null && m.shader.name == "Universal Render Pipeline/Lit" && m.GetFloat("_Surface") < 0.5f && m.GetFloat("_AlphaClip") < 0.5f && !m.name.StartsWith("Pip"))
                .Select(m => m.name).ToArray();
            Assert.IsEmpty(bad, "opaque Lit materials left (Ski Safe > Toon > Convert Materials): " + string.Join(", ", bad));
        }

        [Test]
        public void SkierModels_CarrySmoothOutlineNormalsInTheTangents()
        {
            foreach (var n in new[] { "skier_1", "skier_2" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Imported/Ski - Props for Winter Runner/models/prefab/" + n + ".prefab");
                Assert.IsNotNull(prefab, n);
                var mesh = prefab.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(r => r.sharedMesh.vertexCount).First().sharedMesh;
                var nrm = mesh.normals; var tan = mesh.tangents;
                Assert.AreEqual(nrm.Length, tan.Length, n);
                float dot = 0;
                for (int i = 0; i < nrm.Length; i++) dot += Vector3.Dot(nrm[i], new Vector3(tan[i].x, tan[i].y, tan[i].z));
                Assert.Greater(dot / nrm.Length, 0.5f, n + ": tangents are not the baked smooth normals (re-import the model)");
            }
        }

        [Test]
        public void OutlineShader_MarksStencilAndDrawsOnlyOutsideIt()
        {
            string src = System.IO.File.ReadAllText("Assets/Personal/Shaders/WorldToonOutlined.shader");
            StringAssert.Contains("Comp Always Pass Replace", src, "body must write the stencil mark");
            StringAssert.Contains("Comp NotEqual", src, "outline must draw only where there is no mark");
            StringAssert.Contains("\"LightMode\" = \"ToonOutline\"", src, "outline is drawn by the Render Objects feature after all opaques");
        }

        [Test]
        public void OutlineFeature_IsInstalledInBothRenderers()
        {
            foreach (var path in ToonOutlineFeature.Renderers)
                Assert.IsTrue(ToonOutlineFeature.Installed(path), path + ": no ToonOutline Render Objects feature (Ski Safe > Toon > Install Outline Feature)");
        }

        [Test]
        public void SmoothTangents_AverageTheNormalsOfWeldedVertices()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mesh = Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            ToonMeshPostprocessor.SmoothTangents(mesh);
            var v = mesh.vertices; var t = mesh.tangents;
            for (int i = 0; i < v.Length; i++)
            {
                var expect = new Vector3(Mathf.Sign(v[i].x), Mathf.Sign(v[i].y), Mathf.Sign(v[i].z)).normalized;
                Assert.Less(Vector3.Distance(expect, new Vector3(t[i].x, t[i].y, t[i].z)), 1e-3f, "vertex " + i);
            }
            Object.DestroyImmediate(mesh); Object.DestroyImmediate(go);
        }
    }
}
