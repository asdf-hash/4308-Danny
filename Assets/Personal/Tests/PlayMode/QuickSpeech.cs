using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>
    /// Stands in for the voice in the long runs: every line counts as spoken but lasts <see cref="Seconds"/>, so a run waits
    /// for the lesson's own moves instead of the recordings (the lines, their order and their callbacks are the same).
    /// The clips themselves are checked by VoiceClipsTests.
    /// </summary>
    public class QuickSpeech : ISpeech
    {
        const float Seconds = 0.4f;
        float until;

        public static void Use() => Speech.Backend = new QuickSpeech();
        public static void Reset() => Speech.Backend = null;   // back to the default backend

        public string Name => "quick (tests)";
        public bool IsReady => true;
        public bool IsSpeaking => Time.realtimeSinceStartup < until;
        public bool HasVoice(Lang lang) => true;
        public bool Speak(string text, Lang lang, float rate) { until = Time.realtimeSinceStartup + Seconds; return true; }
        public void Stop() => until = 0f;
    }
}
