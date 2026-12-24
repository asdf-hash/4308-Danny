using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    public class MouthTrackTests
    {
        [Test]
        public void Track_GivesTheShapeAtATime()
        {
            var t = MouthTrack.Parse("abcd1234 010 325 07");
            Assert.AreEqual(InstructorMouth.Shape.Closed, t.At(0.1f));
            Assert.AreEqual(InstructorMouth.Shape.Wide, t.At(0.3f));
            Assert.AreEqual(InstructorMouth.Shape.Closed, t.At(5f), "closed after the end");
            Assert.AreEqual(0.84f, t.Length, 0.001f);
            Assert.IsNull(MouthTrack.Parse(""));
        }

        /// <summary>A clip without a track, or with one of another length, was made after the tracks: rerun Tools/voice/mouth_tracks.py.</summary>
        [Test]
        public void EveryClip_HasItsTrack([Values(Lang.En, Lang.Fr, Lang.ZhHans)] Lang lang)
        {
            var bad = new List<string>();
            int n = 0;
            foreach (var clip in Resources.LoadAll<AudioClip>(VoiceClips.Folder + LangInfo.Code(lang)))
            {
                n++;
                var t = MouthTrack.Find(clip.name, lang);
                if (t == null || Mathf.Abs(t.Length - clip.length) > 0.1f) bad.Add(clip.name);
                else if (t.Changes / clip.length > 7f) bad.Add(clip.name + " (too fast)");
            }
            Assert.Greater(n, 100);
            Assert.IsEmpty(bad);
        }
    }
}
