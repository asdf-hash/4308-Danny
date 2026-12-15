using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SkiSafe.Tests
{
    /// <summary>
    /// The character outline is outer-edge only because every part of a character writes the stencil mark: all toon
    /// materials on the kid, the Gear Up skier (incl. its gear) and the instructor are the Outlined shader.
    /// </summary>
    public class ToonOutlineSmokeTests
    {
        string folder;
        static readonly FieldInfo StoreField = typeof(ProfileStore).GetField("defaultStore", BindingFlags.NonPublic | BindingFlags.Static);

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "skisafe-outline-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var store = new ProfileStore(folder);
            store.Load();
            StoreField.SetValue(null, store);
            store.Create(new ProfileAvatar(AvatarAnimal.Fox, 0), AgeTier.Big);
        }

        [TearDown]
        public void TearDown()
        {
            StoreField.SetValue(null, null);
            Time.timeScale = 1f;
            try { Directory.Delete(folder, true); } catch { }
        }

        static string[] Bad(Transform root, bool skinnedOnly)
        {
            return root.GetComponentsInChildren<Renderer>(true)
                .Where(r => r is SkinnedMeshRenderer || (!skinnedOnly && r is MeshRenderer))
                .SelectMany(r => r.sharedMaterials.Where(m => m != null && ToonMaterials.IsToon(m) && m.shader.name != ToonMaterials.OutlinedShaderName).Select(m => r.name + "/" + m.name))
                .Distinct().ToArray();
        }

        [UnityTest]
        public IEnumerator Characters_WriteTheStencil([ValueSource(nameof(Scenes))] string scene)
        {
            SceneManager.LoadScene(scene);
            for (int i = 0; i < 20; i++) yield return null;
            if (scene == SceneFlow.GearUp)
            {
                var lesson = Object.FindObjectsByType<LessonBase>(FindObjectsInactive.Exclude).First();
                var flow = (LessonFlow)typeof(LessonBase).GetProperty("Flow", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(lesson);
                flow.Go(LessonPhase.Play);
                for (int i = 0; i < 20; i++) yield return null;
            }
            var roots = new[] { GameObject.Find("Dress Skier"), GameObject.Find("Kid Skier"), Instructor.Current != null ? Instructor.Current.gameObject : null }
                .Where(g => g != null).ToArray();
            Assert.IsNotEmpty(roots, scene + ": no character found");
            foreach (var g in roots)
            {
                bool gearUpKid = g.name == "Dress Skier";   // its gear is built from meshes too: all of it must mark the stencil
                var bad = Bad(g.transform, !gearUpKid);
                Assert.IsEmpty(bad, scene + ": " + g.name + " has toon parts that don't write the outline stencil: " + string.Join(", ", bad));
            }
        }

        static string[] Scenes = { SceneFlow.GearUp, SceneFlow.Falling, SceneFlow.Lift, SceneFlow.LiftOff };
    }
}
