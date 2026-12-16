using NUnit.Framework;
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
    }
}
