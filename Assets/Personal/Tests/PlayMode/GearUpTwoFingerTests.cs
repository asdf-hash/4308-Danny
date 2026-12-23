using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SkiSafe.Tests
{
    /// <summary>Gear Up with two fingers: only the first finger drags (a second one used to duplicate an item and make
    /// the other jump between both fingers). SlopeUI lives in Assembly-CSharp, so it is driven by reflection.</summary>
    public class GearUpTwoFingerTests
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo StoreField = typeof(ProfileStore).GetField("defaultStore", BindingFlags.NonPublic | BindingFlags.Static);
        string folder;
        object ui;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "skisafe-fingers-" + System.Guid.NewGuid().ToString("N"));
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

        [UnityTest]
        public IEnumerator SecondFinger_IsIgnored_WhileFirstDrags()
        {
            ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Fox, 0), AgeTier.Big);
            SceneManager.LoadScene(SceneFlow.GearUp);
            for (int i = 0; i < 10; i++) yield return null;
            var lesson = Object.FindObjectsByType<LessonBase>(FindObjectsInactive.Exclude).First();
            ((LessonFlow)typeof(LessonBase).GetProperty("Flow", Any).GetValue(lesson)).Go(LessonPhase.Play);
            yield return null;
            ui = lesson.GetType().GetField("ui", Any).GetValue(lesson);

            // two different cards
            var one = Finger(1, 0, 0);
            var two = Finger(2, 900, 0);
            Send("WorldBeginDrag", 0, one);
            var start = Ghost().position;
            Send("WorldBeginDrag", 1, two);
            Send("WorldDrag", 1, two);
            Send("WorldBeginDrag", 0, two);   // two fingers on the same card
            Send("WorldDrag", 0, two);
            Assert.AreEqual(start, Ghost().position, "the second finger does not move the item");
            Send("WorldEndDrag", 1, two);
            Assert.AreEqual(start, Ghost().position, "lifting the second finger does not drop the item");
            one.position = new Vector2(5, 0);
            Send("WorldDrag", 0, one);
            Assert.AreEqual(start.x + 5f, Ghost().position.x, 0.01f, "the first finger still drags");
            Send("WorldEndDrag", 0, one);
            yield return null;
            Assert.AreEqual(0, GhostCount(), "nothing left on screen");

            // the other finger can drag afterwards, and a cancelled drag does not block the next one
            Send("WorldBeginDrag", 1, two);
            Assert.AreEqual(1, GhostCount());
            ui.GetType().GetMethod("CancelDrag", Any).Invoke(ui, null);
            Send("WorldEndDrag", 1, two);
            yield return null;
            Assert.AreEqual(0, GhostCount());
            Send("WorldBeginDrag", 0, one);
            Assert.AreEqual(1, GhostCount(), "drag works again after a cancel");
            Send("WorldEndDrag", 0, one);
        }

        static PointerEventData Finger(int id, float x, float y) =>
            new PointerEventData(EventSystem.current) { pointerId = id, position = new Vector2(x, y) };

        void Send(string method, int card, PointerEventData e) => ui.GetType().GetMethod(method, Any).Invoke(ui, new object[] { card, e });

        static RectTransform[] Ghosts() =>
            Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include).Where(t => t.name == "DragGhost").ToArray();
        static int GhostCount() => Ghosts().Length;

        static Transform Ghost()
        {
            var g = Ghosts();
            Assert.AreEqual(1, g.Length, "exactly one dragged item");
            return g[0];
        }
    }
}
