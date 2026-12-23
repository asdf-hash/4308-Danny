using System.IO;
using NUnit.Framework;
using UnityEngine;
using SkiSafe;

namespace SkiSafe.Tests
{
    public class VoiceClipsTests
    {
        class FakeSpeech : ISpeech
        {
            public int spoken;
            public string Name => "fake";
            public bool IsReady => true;
            public bool IsSpeaking => false;
            public bool HasVoice(Lang lang) => true;
            public bool Speak(string text, Lang lang, float rate) { spoken++; return true; }
            public void Stop() { }
        }

        [Test]
        public void VoiceClips_IdMatchesScript()
        {
            // Tools/voice/generate.py fnv1a(): "Great choice!" -> 7fbf8dd8
            Assert.AreEqual("7fbf8dd8", VoiceClips.Id("Great choice!"));
            Assert.AreEqual("SkiSafe/Voice/fr/" + VoiceClips.Id("x"), VoiceClips.Path("x", Lang.Fr));
        }

        [Test]
        public void ClipSpeech_FallsBackToInner()
        {
            var inner = new FakeSpeech();
            var s = new ClipSpeech(inner);
            Assert.IsTrue(s.Speak("no clip for this line", Lang.En, 1f));
            Assert.AreEqual(1, inner.spoken);
            Assert.AreEqual("clips+fake", s.Name);
        }
    

        /// <summary>Every line the voice script made a clip for (Tools/voice/manifest-*.csv) finds that clip from the game's
        /// own text, so the game plays the recording and not device TTS.</summary>
        [TestCase(Lang.En, "en"), TestCase(Lang.Fr, "fr"), TestCase(Lang.ZhHans, "zh-Hans")]
        public void EveryVoicedLine_FindsItsClip(Lang lang, string code)
        {
            var manifest = Path.Combine(Application.dataPath, "..", "Tools", "voice", "manifest-" + code + ".csv");
            if (!File.Exists(manifest)) Assert.Ignore("no voice manifest");
            int n = 0;
            var missing = new System.Collections.Generic.List<string>();
            foreach (var line in File.ReadAllLines(manifest))
            {
                var c = line.Split(',');
                if (c.Length < 2 || c[0] == "id") continue;
                var key = c[1];
                if (!Loc.Has(key)) { missing.Add(key + " (not in table)"); continue; }
                var clip = Resources.Load<AudioClip>(VoiceClips.Path(Loc.Get(key, lang), lang));
                if (clip == null) missing.Add(key);
                n++;
            }
            Assert.Greater(n, 100);
            Assert.IsEmpty(missing, code + ": no clip for " + string.Join(", ", missing));
        }
    }
}
