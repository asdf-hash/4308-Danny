using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SkiSafe.Tests
{
    /// <summary>Pip's body faces the camera on Boot and Map (portrait and landscape): forward within 15° of the direction to the camera.</summary>
    public class PipFacingTests
    {
        string folder;
        static readonly FieldInfo StoreField = typeof(ProfileStore).GetField("defaultStore", BindingFlags.NonPublic | BindingFlags.Static);

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "skisafe-face-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var store = new ProfileStore(folder);
            store.Load();
            StoreField.SetValue(null, store);
        }

        [TearDown]
        public void TearDown()
        {
            StoreField.SetValue(null, null);
            try { Directory.Delete(folder, true); } catch { }
        }

        static void AssertFacing(string where)
        {
            var pip = Object.FindAnyObjectByType<PipMascot>();
            var cam = Camera.main;
            Assert.IsNotNull(pip, where + ": Pip");
            Assert.IsNotNull(cam, where + ": camera");
            Vector3 f = pip.transform.forward, d = cam.transform.position - pip.transform.position;
            f.y = 0; d.y = 0;
            float angle = Vector3.Angle(f, d);
            Assert.Less(angle, 15f, where + ": Pip faces " + angle.ToString("F1") + "° off the camera");
        }

        static IEnumerator Load(string scene)
        {
            SceneManager.LoadScene(scene);
            for (int i = 0; i < 40; i++) yield return null;       // includes an idle head glance window
        }

        [UnityTest]
        public IEnumerator Pip_FacesCamera_OnBootAndMap()
        {
            ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Owl, 2), AgeTier.Little);
            foreach (var (w, h, name) in new[] { (1920, 1080, "landscape"), (1080, 1920, "portrait") })
            {
                yield return Load(SceneFlow.Boot);
                var cam = Camera.main;
                cam.aspect = w / (float)h;
                yield return null; yield return null;
                AssertFacing("Boot " + name);
                yield return Load(SceneFlow.Map);
                cam = Camera.main;
                cam.aspect = w / (float)h;
                yield return null; yield return null;
                AssertFacing("Map " + name);
            }
        }

        [UnityTest]
        public IEnumerator Pip_PopsOutClearOfTheNumberBadge()
        {
            ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Owl, 2), AgeTier.Little);
            SceneManager.LoadScene(SceneFlow.Map);
            for (int i = 0; i < 20; i++) yield return null;
            int tested = 0;
            var names = new System.Collections.Generic.List<string>();
            foreach (var b in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude))
                if (b.name.StartsWith("Spot ") && b.interactable) names.Add(b.name);
            Assert.Greater(names.Count, 0, "playable spots");
            foreach (var name in names)
            {
                SceneManager.LoadScene(SceneFlow.Map);
                for (int i = 0; i < 20; i++) yield return null;
                var spot = GameObject.Find(name);
                var badge = spot.transform.Find("Number").GetComponent<RectTransform>();
                var corners = new Vector3[4];
                badge.GetWorldCorners(corners);
                var corners2 = new Vector3[4];
                spot.GetComponent<RectTransform>().GetWorldCorners(corners2);
                Vector2 badgeC = (corners[0] + corners[2]) * 0.5f;
                float badgeW = corners[2].x - corners[0].x;
                spot.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.95f);          // popped, before the scene loads
                var pip = Object.FindAnyObjectByType<PipMascot>();
                var cam = Camera.main;
                Assert.IsNotNull(pip, name);
                var feet = (Vector2)cam.WorldToScreenPoint(pip.transform.position);
                
                // he stands behind the disc (UI draws over him): feet inside the disc, head clear above it and off the badge
                var discC = (Vector2)((corners2[0] + corners2[2]) * 0.5f);
                float discH = corners2[1].y - corners2[0].y;
                Assert.IsTrue(PipPop.FeetBehindDisc(feet, discC, discH), name + ": feet hidden behind the disc");
                float pipPx = discH * PipPop.HeightShare;
                var head = feet + Vector2.up * pipPx * 0.7f;
                Assert.GreaterOrEqual(Vector2.Distance(head, badgeC), badgeW, name + ": his head is a badge width from the badge");
                Assert.Greater(head.y, discC.y + discH * 0.3f, name + ": head above the disc's middle");
                Assert.GreaterOrEqual(feet.x, Screen.safeArea.xMin); Assert.LessOrEqual(feet.x, Screen.safeArea.xMax);
                tested++;
            }
            Assert.AreEqual(names.Count, tested);
        }
    }
}
