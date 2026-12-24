using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SkiSafe.Tests
{
    /// <summary>The main menu's Settings card: the music switch saves on the active player; without a player it is not shown.</summary>
    public class BootSettingsTests
    {
        string folder;
        static readonly FieldInfo StoreField = typeof(ProfileStore).GetField("defaultStore", BindingFlags.NonPublic | BindingFlags.Static);

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "skisafe-settings-" + System.Guid.NewGuid().ToString("N"));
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

        static IEnumerator OpenSettings()
        {
            SceneManager.LoadScene(SceneFlow.Boot);
            for (int i = 0; i < 5; i++) yield return null;
            var boot = Object.FindAnyObjectByType<BootScreen>();
            var panels = (BootPanels)typeof(BootScreen).GetField("panels", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(boot);
            panels.Show(BootPanels.Card.Settings);
            yield return null;
        }

        static void Click(string name)
        {
            var go = GameObject.Find(name);
            Assert.IsNotNull(go, name);
            go.GetComponentInChildren<Button>().onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator MusicSwitch_SavesOnThePlayer()
        {
            ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Fox, 2), AgeTier.Little);
            yield return OpenSettings();
            Assert.IsTrue(ActiveProfile.MusicOn, "on by default");
            Click("Music Off");
            yield return null;
            Assert.IsFalse(ActiveProfile.MusicOn, "switched off");
            var again = new ProfileStore(folder);
            again.Load();
            Assert.IsTrue(again.Active.musicOff, "saved");
            string shots = Path.Combine(Path.GetTempPath(), "skisafe-tests");
            Directory.CreateDirectory(shots);
            ScreenCapture.CaptureScreenshot(Path.Combine(shots, "settings-card.png"));   // for a look by eye
            for (int i = 0; i < 3; i++) yield return null;
            Click("Music On");
            yield return null;
            Assert.IsTrue(ActiveProfile.MusicOn, "back on");
        }

        [UnityTest]
        public IEnumerator NoPlayer_NoMusicSwitch()
        {
            yield return OpenSettings();
            Assert.IsNull(GameObject.Find("Music On"));
            Assert.IsNotNull(GameObject.Find("Switch"));
        }
    }
}
