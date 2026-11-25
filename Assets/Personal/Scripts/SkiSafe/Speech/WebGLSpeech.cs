#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;

namespace SkiSafe
{
    /// <summary>Browser speechSynthesis through Plugins/WebGL/SkiSafeSpeech.jslib.</summary>
    public class WebGLSpeech : ISpeech
    {
        [DllImport("__Internal")] static extern int SkiSafe_SpeechInit();
        [DllImport("__Internal")] static extern int SkiSafe_SpeechReady();
        [DllImport("__Internal")] static extern int SkiSafe_SpeechHasVoice(string prefsCsv);
        [DllImport("__Internal")] static extern int SkiSafe_SpeechSpeak(string text, string prefsCsv, float rate);
        [DllImport("__Internal")] static extern int SkiSafe_SpeechIsSpeaking();
        [DllImport("__Internal")] static extern void SkiSafe_SpeechStop();

        readonly bool available;

        public WebGLSpeech()
        {
            available = SkiSafe_SpeechInit() != 0;
            if (!available) Log.Warn("speech", "browser has no speechSynthesis: subtitles only");
        }

        public string Name => available ? "webgl" : "webgl (no speechSynthesis)";
        public bool IsReady => available && SkiSafe_SpeechReady() != 0;
        public bool IsSpeaking => available && SkiSafe_SpeechIsSpeaking() != 0;

        static string Prefs(Lang l) => string.Join(",", LangInfo.VoicePrefs(l));

        public bool HasVoice(Lang lang) => available && SkiSafe_SpeechHasVoice(Prefs(lang)) != 0;

        public bool Speak(string text, Lang lang, float rate) => available && SkiSafe_SpeechSpeak(text, Prefs(lang), rate) != 0;

        public void Stop() { if (available) SkiSafe_SpeechStop(); }
    }
}
#endif
