using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    public class BackgroundMusicTests
    {
        [Test]
        public void Track_LoadsFromResources()
        {
            var clip = Resources.Load<AudioClip>(BackgroundMusic.TrackPath);
            Assert.IsNotNull(clip, "missing Resources/" + BackgroundMusic.TrackPath);
            Assert.Greater(clip.length, 30f);
        }
    }
}
