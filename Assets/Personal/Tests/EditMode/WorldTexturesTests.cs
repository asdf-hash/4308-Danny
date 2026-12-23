using System.IO;
using NUnit.Framework;
using SkiSafe.EditorTools;
using UnityEditor;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>The world's cartoon textures: every table entry has its texture and its material wears it.</summary>
    public class WorldTexturesTests
    {
        [Test]
        public void EveryTexture_ExistsAndTiles()
        {
            foreach (var kv in WorldTextures.Table)
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(WorldTextures.PathOf(kv.Value.texture));
                Assert.IsNotNull(t, kv.Key + ": " + kv.Value.texture);
                Assert.AreEqual(TextureWrapMode.Repeat, t.wrapMode, t.name);
                Assert.Greater(t.mipmapCount, 1, t.name + " needs mipmaps (shimmers in the distance)");
            }
        }

        [Test]
        public void EveryMaterial_WearsItsTexture()
        {
            foreach (var kv in WorldTextures.Table)
            {
                Material found = null;
                foreach (var g in AssetDatabase.FindAssets("\"" + kv.Key + "\" t:Material"))
                {
                    string path = AssetDatabase.GUIDToAssetPath(g);
                    if (Path.GetFileNameWithoutExtension(path) == kv.Key) found = AssetDatabase.LoadAssetAtPath<Material>(path);
                }
                Assert.IsNotNull(found, "no material named " + kv.Key);
                Assert.IsTrue(ToonMaterials.IsToon(found), kv.Key);
                Assert.AreEqual(kv.Value.texture, found.GetTexture("_BaseMap") != null ? found.GetTexture("_BaseMap").name : "none", kv.Key);
                Assert.AreEqual((float)kv.Value.map, found.GetFloat("_MapMode"), kv.Key);
            }
        }
    }
}
