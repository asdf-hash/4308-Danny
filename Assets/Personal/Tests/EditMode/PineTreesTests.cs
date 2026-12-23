using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>The five pines (Editor/PineTrees.cs, Tools/trees/make_trees.py) and their use in the outdoor lessons.</summary>
    public class PineTreesTests
    {
        static readonly string[] Names = { "Classic", "Tall", "Sapling", "Snowy", "Green" };
        const string OldTree = "Assets/Imported/Ski - Props for Winter Runner/models/prefab/tree.prefab";
        static string PathOf(string name) => "Assets/Personal/Generated/Trees/Pine " + name + ".prefab";

        [TestCaseSource(nameof(Names))]
        public void Prefab_StandsUpright_WithCheaperLods(string name)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(name));
            Assert.IsNotNull(p, "prefab missing: Ski Safe > Rebuild Pine Trees");
            var lods = p.GetComponent<LODGroup>().GetLODs();
            Assert.AreEqual(3, lods.Length);
            long last = 2500;   // triangle budget of the closest one (hundreds of trees per scene on phones)
            foreach (var lod in lods)
            {
                var r = lod.renderers[0];
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsTrue(ToonMaterials.IsToon(r.sharedMaterial));
                Assert.IsNotNull(r.sharedMaterial.GetTexture("_BaseMap"));
                Assert.AreEqual(0f, r.sharedMaterial.GetFloat("_MapMode"), "the gradient strip needs mesh UVs");
                Assert.Less(mesh.GetIndexCount(0) / 3, last);
                last = mesh.GetIndexCount(0) / 3;
                Assert.Greater(mesh.bounds.size.y, mesh.bounds.size.x, "lying down or squashed");
                Assert.That(mesh.bounds.min.y, Is.InRange(-0.3f, 0f), "pivot at the trunk's base");
            }
        }

        [TestCase("Falling"), TestCase("Lift"), TestCase("Lift Off")]
        public void Scene_UsesEveryPine_AndNoOldTree(string scene)
        {
            string text = File.ReadAllText("Assets/Personal/Scenes/" + scene + ".unity");
            foreach (var n in Names) StringAssert.Contains(AssetDatabase.AssetPathToGUID(PathOf(n)), text, n);
            StringAssert.DoesNotContain(AssetDatabase.AssetPathToGUID(OldTree), text);
        }
    }
}
