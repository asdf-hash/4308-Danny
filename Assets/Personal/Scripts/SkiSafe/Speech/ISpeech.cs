namespace SkiSafe
{
    /// <summary>
    /// Text-to-speech backend. <see cref="Speak"/> returns false when no voice exists for the language
    /// (or speech isn't available): the caller must then show the subtitle even if text is off.
    /// Use the <see cref="Speech"/> facade rather than a backend directly.
    /// </summary>
    public interface ISpeech
    {
        string Name { get; }
        /// <summary>Voice list loaded (WebGL waits for <c>voiceschanged</c>; Android waits for TTS init).</summary>
        bool IsReady { get; }
        bool IsSpeaking { get; }
        bool HasVoice(Lang lang);
        bool Speak(string text, Lang lang, float rate);
        void Stop();
    }
}
