namespace SkiSafe
{
    /// <summary>No voice at all (editor, desktop players): every line falls back to the subtitle.</summary>
    public class SubtitleSpeech : ISpeech
    {
        public string Name => "subtitle-only";
        public bool IsReady => true;
        public bool IsSpeaking => false;
        public bool HasVoice(Lang lang) => false;
        public bool Speak(string text, Lang lang, float rate) => false;
        public void Stop() { }
    }
}
