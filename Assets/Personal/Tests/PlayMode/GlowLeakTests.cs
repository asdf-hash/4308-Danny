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
    /// Glow must leave nothing behind: at rest no Glow component and no "(glow)" material copy exists on the kids; switching
    /// Glow on a skinned character pulses its emission and Glow.Off puts back the very same materials with their colours.
    /// </summary>
    public class GlowLeakTests
    {
        string folder;
        static readonly FieldInfo StoreField = typeof(ProfileStore).GetField("defaultStore", BindingFlags.NonPublic | BindingFlags.Static);
        static readonly string[] Scenes = { SceneFlow.GearUp, SceneFlow.Falling, SceneFlow.Lift, SceneFlow.LiftOff };

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "skisafe-glow-" + System.Guid.NewGuid().ToString("N"));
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

        /// <summary>The kid's main skinned mesh (most materials among toon-shaded skinned meshes that are not the instructor's).</summary>
        static SkinnedMeshRenderer Kid() => Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include)
            .Where(r => (Instructor.Current == null || !r.transform.IsChildOf(Instructor.Current.transform)) && r.sharedMaterials.Any(ToonMaterials.IsToon) && r.GetComponentInParent<PipRig>() == null)
            .OrderByDescending(r => r.gameObject.activeInHierarchy)   // not the hidden copy the picture tiles are shot from: it never updates
            .ThenByDescending(r => r.sharedMaterials.Length).FirstOrDefault();

        [UnityTest]
        public IEnumerator Kid_HasNoGlowAtRest_AndGlowOffRestoresEverything([ValueSource(nameof(Scenes))] string scene)
        {
            SceneManager.LoadScene(scene);
            for (int i = 0; i < 20; i++) yield return null;
            if (scene == SceneFlow.GearUp)   // the skier is dressed in Play
            {
                var lesson = Object.FindObjectsByType<LessonBase>(FindObjectsInactive.Exclude).First();
                var flow = (LessonFlow)typeof(LessonBase).GetProperty("Flow", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(lesson);
                flow.Go(LessonPhase.Play);
                for (int i = 0; i < 20; i++) yield return null;
            }

            Assert.IsEmpty(Object.FindObjectsByType<Glow>(FindObjectsInactive.Include), scene + ": a Glow is on at rest");
            var kid = Kid();
            if (kid == null && scene == SceneFlow.GearUp)
            {   // the Gear Up skier is a non-skinned / replaced model: still nothing may glow or hold glow copies
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
                    foreach (var m in r.sharedMaterials)
                        Assert.IsFalse(m != null && m.name.Contains("(glow)"), scene + ": glow copy on " + r.name);
                yield break;
            }
            Assert.IsNotNull(kid, scene + ": no kid renderer; skinned meshes: " + string.Join(" | ", Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include).Select(r => r.name + "[" + string.Join(",", r.sharedMaterials.Select(m => m == null ? "null" : m.shader.name)) + "]")));
            var before = kid.sharedMaterials;
            Assert.IsFalse(before.Any(m => m.name.Contains("(glow)")), scene + ": glow copies at rest");
            foreach (var m in before) Assert.AreEqual(0f, m.GetColor("_EmissionColor").maxColorComponent, 1e-4f, scene + ": " + m.name + " already emits");
            var colours = before.Select(m => m.GetColor("_BaseColor")).ToArray();

            Glow.On(kid.transform);
            float peak = 0;
            for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                yield return null;
                foreach (var m in kid.sharedMaterials) peak = Mathf.Max(peak, m.GetColor("_EmissionColor").maxColorComponent);
            }
            Assert.Greater(peak, 0.2f, scene + ": Glow shows nothing on the toon materials");

            Glow.Off(kid.transform);
            yield return null;
            var after = kid.sharedMaterials;
            Assert.AreEqual(before.Length, after.Length);
            for (int i = 0; i < before.Length; i++)
            {
                Assert.AreSame(before[i], after[i], scene + ": material " + i + " not restored");
                Assert.AreEqual(0f, after[i].GetColor("_EmissionColor").maxColorComponent, 1e-4f, scene + ": emission left on " + after[i].name);
                Assert.AreEqual(colours[i], after[i].GetColor("_BaseColor"), scene + ": base colour changed on " + after[i].name);
            }
            Assert.IsEmpty(Object.FindObjectsByType<Glow>(FindObjectsInactive.Include), scene + ": Glow left behind");
        }
    }
}
