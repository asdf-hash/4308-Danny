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
    /// <summary>The lesson scenes wear the cartoony world look: no plain URP/Lit left (Pip, particles aside), a ToonLook in the scene, outdoor sky, outlined characters.</summary>
    public class ToonLookSmokeTests
    {
        string folder;
        static readonly FieldInfo StoreField = typeof(ProfileStore).GetField("defaultStore", BindingFlags.NonPublic | BindingFlags.Static);

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "skisafe-toon-" + System.Guid.NewGuid().ToString("N"));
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

        [UnityTest]
        public IEnumerator LessonScenes_WearTheToonLook(
            [ValueSource(nameof(Scenes))] string scene)
        {
            SceneManager.LoadScene(scene);
            for (int i = 0; i < 20; i++) yield return null;

            var look = Object.FindAnyObjectByType<ToonLook>();
            Assert.IsNotNull(look, scene + ": ToonLook missing (rebuild scenes)");
            bool outdoor = scene != SceneFlow.GearUp;
            Assert.AreEqual(outdoor ? ToonScene.Outdoor : ToonScene.Indoor, look.kind);
            if (outdoor)
            {
                Assert.IsNotNull(RenderSettings.skybox, scene + ": no sky");
                Assert.AreEqual(CameraClearFlags.Skybox, Camera.main.clearFlags);
            }

            var lit = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include)
                .Where(r => !(r is ParticleSystemRenderer) && !(r is SpriteRenderer) && !(r is TrailRenderer) && !(r is LineRenderer))
                .Where(r => !r.transform.root.name.StartsWith("Pip") && r.GetComponentInParent<PipRig>() == null)
                .SelectMany(r => r.sharedMaterials.Where(m => m != null && m.shader.name == "Universal Render Pipeline/Lit").Select(m => r.name + "/" + m.name))
                .Distinct().ToArray();
            Assert.IsEmpty(lit, scene + ": plain URP/Lit still in use: " + string.Join(", ", lit));

            if (scene != SceneFlow.GearUp)
            {
                var inked = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include)
                    .Any(r => r.sharedMaterials.Any(m => m != null && m.shader.name == ToonMaterials.OutlinedShaderName));
                Assert.IsTrue(inked, scene + ": no outlined character material");
            }
        }

        static string[] Scenes = { SceneFlow.GearUp, SceneFlow.Falling, SceneFlow.Lift, SceneFlow.LiftOff };
    }
}
