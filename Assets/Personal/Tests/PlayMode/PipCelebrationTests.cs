using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SkiSafe.Tests
{
    /// <summary>
    /// A 3-star celebration is drawn by Pip's own overlay camera: the lesson camera must not move because of it, Pip must be
    /// on the overlay layer (not drawn by the lesson camera) and visible on the overlay camera.
    /// </summary>
    public class PipCelebrationTests
    {
        string folder;
        static readonly FieldInfo StoreField = typeof(ProfileStore).GetField("defaultStore", BindingFlags.NonPublic | BindingFlags.Static);

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "skisafe-celebrate-" + System.Guid.NewGuid().ToString("N"));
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

        static LessonFlow Flow(LessonBase l) =>
            (LessonFlow)typeof(LessonBase).GetProperty("Flow", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(l);

        IEnumerator Celebrate(string scene, AgeTier tier, int stars = 3, bool allMoves = false)
        {
            ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Fox, 1), tier);
            SceneManager.LoadScene(scene);
            for (int i = 0; i < 10; i++) yield return null;
            var lesson = Object.FindObjectsByType<LessonBase>(FindObjectsInactive.Exclude).FirstOrDefault();
            Assert.IsNotNull(lesson, scene + ": lesson");
            var flow = Flow(lesson);
            flow.Go(LessonPhase.Play);
            yield return null;
            flow.Go(LessonPhase.Results);                       // nothing answered = 1 star: Pip is sad on the world spot
            for (int i = 0; i < 5; i++) yield return null;      // the phase change is handled in the lesson's Update
            typeof(LessonBase).GetMethod("AwardStars", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(lesson, new object[] { stars });   // the ending under test
            var pip = Object.FindAnyObjectByType<PipMascot>();
            Assert.IsNotNull(pip, scene + ": Pip");
            var joints = JointWatch.Pip(pip);       // range-of-motion watch on Pip's bones for the whole move
            joints.label = scene + "/" + tier + "/" + stars + "*";
            var card = pip.GetComponent<PipOnCard>();
            var cam = Camera.main;
            Assert.IsNotNull(card, scene + ": 3 stars put Pip on the card");
            Assert.AreEqual(stars >= 3 ? PipMascot.Mood.Celebrate : stars == 2 ? PipMascot.Mood.Cheer : PipMascot.Mood.Sad, pip.Current, scene);

            yield return new WaitForSecondsRealtime(stars >= 3 ? 2.2f : 0.5f);      // the results shot settles (sad / cheer are short)
            var overlay = card.OverlayCamera;
            Assert.IsNotNull(overlay, scene + ": overlay camera");
            Assert.AreEqual(PipOnCard.Layer, pip.GetComponentInChildren<Renderer>().gameObject.layer, scene + ": Pip on the stage layer");
            Assert.AreEqual(0, cam.cullingMask & (1 << PipOnCard.Layer), scene + ": lesson camera does not draw the stage layer");
            Assert.AreEqual(1 << PipOnCard.Layer, overlay.cullingMask);
            Assert.AreEqual(CameraRenderType.Overlay, overlay.GetUniversalAdditionalCameraData().renderType);
            Assert.IsTrue(cam.GetUniversalAdditionalCameraData().cameraStack.Contains(overlay), scene + ": overlay in the stack");

            Vector3 p0 = cam.transform.position; Quaternion r0 = cam.transform.rotation; float fov0 = cam.fieldOfView;
            float maxMove = 0, maxTurn = 0, maxFov = 0;
            int seen = 0, frames = 0;
            float until = Time.realtimeSinceStartup + 10f;
            var smr = pip.GetComponentInChildren<SkinnedMeshRenderer>();
            int outside = 0;
            while (pip.Current != PipMascot.Mood.Idle && Time.realtimeSinceStartup < until)
            {
                maxMove = Mathf.Max(maxMove, Vector3.Distance(cam.transform.position, p0));
                maxTurn = Mathf.Max(maxTurn, Quaternion.Angle(cam.transform.rotation, r0));
                maxFov = Mathf.Max(maxFov, Mathf.Abs(cam.fieldOfView - fov0));
                // on the overlay camera's screen: the head is inside the viewport
                var head = overlay.WorldToViewportPoint(pip.transform.position + Vector3.up * pip.transform.localScale.y * PipBuilder.ModelHeight * 0.5f);
                if (head.z > 0 && head.x > 0 && head.x < 1 && head.y > 0 && head.y < 1) seen++;
                // his whole body (renderer bounds, hops and all) stays inside the overlay camera's view
                var bb = smr.bounds;
                bool inside = true;
                for (int c = 0; c < 8; c++)
                {
                    var vp = overlay.WorldToViewportPoint(bb.center + Vector3.Scale(bb.extents, new Vector3((c & 1) * 2 - 1, ((c >> 1) & 1) * 2 - 1, ((c >> 2) & 1) * 2 - 1)));
                    if (vp.x < -0.005f || vp.x > 1.005f || vp.y < -0.005f || vp.y > 1.005f) inside = false;
                }
                if (!inside) outside++;
                frames++;
                yield return null;
            }
            if (allMoves)
            {
                // every other move once, with Pip back on the world spot: his joints must stay in range through all of them
                foreach (var move in new System.Action[] { pip.Wave, () => pip.PopUp(), pip.Cheer, pip.Sad, pip.Celebrate })
                {
                    move();
                    joints.label = scene + "/" + tier + "/" + pip.Current;
                    float stop = Time.realtimeSinceStartup + 8f;
                    while (pip.Current != PipMascot.Mood.Idle && Time.realtimeSinceStartup < stop) yield return null;
                }
                for (int i = 0; i < 60; i++) yield return null;   // idle
            }
            var breaches = joints.Breaches();
            Debug.Log("[SkiSafe] polish: pip joints " + joints.label + " frames " + joints.frames + " breaches " + breaches.Count + "; top " + joints.Summary());
            Object.Destroy(joints.gameObject);
            if (PolishTolerances.Enforce) Assert.IsEmpty(breaches, scene + ": Pip's joints went out of range:\n" + string.Join("\n", breaches));
            Assert.Greater(frames, 5, scene + ": the move was still running after the shot settled");
            Assert.AreEqual(0, outside, scene + ": Pip left the screen in " + outside + " of " + frames + " frames (stars " + stars + ")");
            Assert.Less(maxMove, 0.02f, scene + ": lesson camera moved " + maxMove.ToString("F3") + " m during the celebration");
            Assert.Less(maxTurn, 0.5f, scene + ": lesson camera turned " + maxTurn.ToString("F2") + "°");
            Assert.Less(maxFov, 0.5f, scene + ": lesson camera zoomed");
            Assert.Greater(seen, frames * 0.9f, scene + ": Pip visible on the overlay (" + seen + "/" + frames + " frames)");
            Assert.Less(Mathf.Abs(pip.transform.position.y - overlay.transform.position.y), 50f, scene + ": Pip on the stage");
        }

        [UnityTest] public IEnumerator Falling_Big() => Celebrate(SceneFlow.Falling, AgeTier.Big, 3, true);
        [UnityTest] public IEnumerator Falling_Big_TwoStars() => Celebrate(SceneFlow.Falling, AgeTier.Big, 2);
        [UnityTest] public IEnumerator Lift_Little_OneStar() => Celebrate(SceneFlow.Lift, AgeTier.Little, 1);
        [UnityTest] public IEnumerator Lift_Big_TwoStars() => Celebrate(SceneFlow.Lift, AgeTier.Big, 2);
        [UnityTest] public IEnumerator GearUp_Big() => Celebrate(SceneFlow.GearUp, AgeTier.Big);
        [UnityTest] public IEnumerator GearUp_Little_TwoStars() => Celebrate(SceneFlow.GearUp, AgeTier.Little, 2, true);
        [UnityTest] public IEnumerator Falling_Little() => Celebrate(SceneFlow.Falling, AgeTier.Little);
        [UnityTest] public IEnumerator Lift_Big() => Celebrate(SceneFlow.Lift, AgeTier.Big);
        [UnityTest] public IEnumerator LiftOff_Big() => Celebrate(SceneFlow.LiftOff, AgeTier.Big);
    }
}
