using System.Linq;
using NUnit.Framework;

namespace SkiSafe.Tests
{
    public class CartoonSfxTests
    {
        [Test]
        public void EverySound_LoadsFromResources()
        {
            foreach (var n in CartoonSfx.All)
            {
                var c = CartoonSfx.Get(n);
                Assert.IsNotNull(c, n);
                Assert.Greater(c.length, 0.03f, n);
            }
        }

        /// <summary>Web builds ship AAC, and Firefox on Android can't decode a clip of a few frames: pad short sounds with silence.</summary>
        [Test]
        public void NoSound_IsTooShortForFirefoxAndroid()
        {
            foreach (var n in CartoonSfx.All) Assert.Greater(CartoonSfx.Get(n).length, 0.55f, n);
            Assert.Greater(UnityEngine.Resources.Load<UnityEngine.AudioClip>(UiTheme.ResourceFolder + "/click").length, 0.55f, "click");
            foreach (var path in FallSounds.All.Concat(LiftSounds.All).Concat(LiftOffSounds.All).Distinct())
                Assert.Greater(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AudioClip>(path).length, 0.55f, path);
        }
    }
}
