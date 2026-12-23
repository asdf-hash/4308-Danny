using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>Every lesson scene ships with its lightmaps and probes, and nothing that moves is baked in.</summary>
    public class LightBakeTests
    {
        [Test]
        public void LiveShadows_OnlyForMovingThings()
        {
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                int was = QualitySettings.GetQualityLevel();
                QualitySettings.SetQualityLevel(i, false);
                var mode = QualitySettings.shadowmaskMode;
                QualitySettings.SetQualityLevel(was, false);
                Assert.AreEqual(ShadowmaskMode.Shadowmask, mode, QualitySettings.names[i] + ": still scenery would be drawn into the live shadow map again");
            }
        }

        [TestCase("Gear Up"), TestCase("Falling"), TestCase("Lift"), TestCase("Lift Off")]
        public void LessonScene_IsBaked(string name)
        {
            string path = "Assets/Personal/Scenes/" + name + ".unity";
            Assert.IsTrue(File.Exists(path), path);
            EditorSceneManager.OpenScene(path);
            Assert.Greater(LightmapSettings.lightmaps.Length, 0, name + " has no lightmaps: Ski Safe > Bake Lightmaps");
            foreach (var l in LightmapSettings.lightmaps) Assert.IsNotNull(l.shadowMask, name + ": a lightmap has no baked shadows");
            Assert.IsNotNull(LightmapSettings.lightProbes, name + " has no light probes");
            Assert.Greater(LightmapSettings.lightProbes.count, 0);
            var look = Object.FindAnyObjectByType<ToonLook>();
            Assert.IsTrue(look.baked);

            int mapped = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            {
                var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                Assert.AreEqual(0, (int)(flags & StaticEditorFlags.BatchingStatic), r.name + ": static batching breaks the box mapping");
                if (r.lightmapIndex >= 0 && r.lightmapIndex < LightmapSettings.lightmaps.Length) mapped++;
                if (r.GetComponentInParent<LiftChairs>(true) == null) continue;
                for (var t = r.transform; t != null; t = t.parent)
                    if (t.name == "Chairs" || t.name == "Bull Wheel")
                        Assert.AreEqual(0, (int)flags, r.name + " moves, so it must not be baked");
            }
            Assert.Greater(mapped, 5, name + ": lightmapped renderers");
        }
    }
}
