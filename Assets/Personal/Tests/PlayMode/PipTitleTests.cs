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
    /// Lesson title screens: Pip stands on the title card (PipOnCard), sized to the room above it, so his whole body is on
    /// screen and clear of the card whatever the screen shape (user: "fix ui scaling for different screen dims"). Starting the
    /// lesson hands him back to the world.
    /// </summary>
    public class PipTitleTests
    {
        string folder;
        static readonly FieldInfo StoreField = typeof(ProfileStore).GetField("defaultStore", BindingFlags.NonPublic | BindingFlags.Static);

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "skisafe-title-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var store = new ProfileStore(folder);
            store.Load();
            StoreField.SetValue(null, store);
        }

        [TearDown]
        public void TearDown()
        {
            StoreField.SetValue(null, null);
            Time.timeScale = 1f;
            try { Directory.Delete(folder, true); } catch { }
        }

        IEnumerator Title(string scene, string cardName)
        {
            ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Fox, 1), AgeTier.Big);
            SceneManager.LoadScene(scene);
            for (int i = 0; i < 30; i++) yield return null;
            var pip = Object.FindAnyObjectByType<PipMascot>();
            Assert.IsNotNull(pip, scene + ": Pip");
            var card = pip.GetComponent<PipOnCard>();
            Assert.IsNotNull(card, scene + ": Pip on the title card");
            var overlay = card.OverlayCamera;
            Assert.IsNotNull(overlay, scene + ": staged on the overlay camera");

            var cardGo = GameObject.Find(cardName);
            Assert.IsNotNull(cardGo, scene + ": " + cardName);
            var corners = new Vector3[4];
            ((RectTransform)cardGo.transform).GetWorldCorners(corners);
            float cardTop = Mathf.Max(corners[1].y, corners[2].y);

            var bb = pip.GetComponentInChildren<SkinnedMeshRenderer>().bounds;
            float minY = float.MaxValue, maxY = float.MinValue, minX = float.MaxValue, maxX = float.MinValue;
            for (int c = 0; c < 8; c++)
            {
                var sp = overlay.WorldToScreenPoint(bb.center + Vector3.Scale(bb.extents, new Vector3((c & 1) * 2 - 1, ((c >> 1) & 1) * 2 - 1, ((c >> 2) & 1) * 2 - 1)));
                minY = Mathf.Min(minY, sp.y); maxY = Mathf.Max(maxY, sp.y); minX = Mathf.Min(minX, sp.x); maxX = Mathf.Max(maxX, sp.x);
            }
            // facing the lens head-on: he stands on its axis, and his front points back at it
            var toPip = overlay.transform.InverseTransformPoint(pip.transform.position);
            Assert.Less(Mathf.Abs(Mathf.Atan2(toPip.x, toPip.z) * Mathf.Rad2Deg), 0.5f, scene + ": Pip in the middle of his lens");
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(pip.transform.eulerAngles.y, overlay.transform.eulerAngles.y + 180f)), 0.5f, scene + ": Pip faces the camera");
            string at = scene + " (" + Screen.width + "x" + Screen.height + ")";
            Assert.LessOrEqual(maxY, Screen.height + 1f, at + ": Pip's head is on screen (top " + maxY.ToString("F0") + ")");
            Assert.GreaterOrEqual(minX, -1f, at + ": left edge"); Assert.LessOrEqual(maxX, Screen.width + 1f, at + ": right edge");
            float h = maxY - minY;
            float feet = overlay.WorldToScreenPoint(pip.transform.position).y;
            Assert.GreaterOrEqual(feet, cardTop - 0.1f * h, at + ": Pip stands on the card, not behind it (feet " + feet.ToString("F0") + ", card top " + cardTop.ToString("F0") + ")");
            Assert.Greater(h, 0.08f * Screen.height, at + ": Pip is a readable size");

            // START: the card closes, Pip leaves the stage
            var lesson = Object.FindObjectsByType<LessonBase>(FindObjectsInactive.Exclude).First();
            var flow = (LessonFlow)typeof(LessonBase).GetProperty("Flow", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(lesson);
            flow.Go(LessonPhase.Play);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsNull(card.OverlayCamera, scene + ": off the stage once the lesson starts");
        }

        [UnityTest] public IEnumerator Falling() => Title(SceneFlow.Falling, "Title Card");
        [UnityTest] public IEnumerator Lift() => Title(SceneFlow.Lift, "Title Card");
        [UnityTest] public IEnumerator LiftOff() => Title(SceneFlow.LiftOff, "Title Card");

    }
}
