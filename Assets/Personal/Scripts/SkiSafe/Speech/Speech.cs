using System;

namespace SkiSafe
{
    /// <summary>
    /// Speech facade. <c>Speech.Say(text)</c> speaks in <see cref="Loc.Current"/> and raises <see cref="Subtitle"/>
    /// with <c>voiced</c> = whether a voice was used. The subtitle UI (1b, Instructor) shows the line when text
    /// is on, and always when <c>voiced</c> is false.
    /// Pre-recorded clips (<see cref="ClipSpeech"/>) play first; device TTS covers lines without one.
    /// Backends: WebGL = browser speechSynthesis, Android = TextToSpeech, editor/other = subtitle only.
    /// iOS Safari only speaks after a user tap: the WebGL bridge unlocks speech on the first touch/click.
    /// </summary>
    public static class Speech
    {
        const string Area = "speech";
        public const float KidRate = 0.9f;

        static ISpeech backend;

        /// <summary>text, voiced</summary>
        public static event Action<string, bool> Subtitle;

        public static ISpeech Backend
        {
            get
            {
                if (backend == null)
                {
                    backend = new ClipSpeech(CreateDefault());
                    Log.Info(Area, "backend " + backend.Name);
                }
                return backend;
            }
            set { backend = value; Log.Info(Area, "backend set to " + (value == null ? "default" : value.Name)); }
        }

        public static string BackendName => backend == null ? "(not started)" : backend.Name;

        public static bool IsSpeaking => backend != null && backend.IsSpeaking;

        /// <summary>The mouth shape that fits what is heard right now; null when unknown (device TTS).</summary>
        public static InstructorMouth.Shape? Mouth => (backend as ClipSpeech)?.Mouth;

        static ISpeech CreateDefault()
        {
#if UNITY_EDITOR
            return new SubtitleSpeech();
#elif UNITY_WEBGL
            return new WebGLSpeech();
#elif UNITY_ANDROID
            return new AndroidSpeech();
#else
            return new SubtitleSpeech();
#endif
        }

        /// <summary>Starts the backend early (call from the start button so the voice list is loading).</summary>
        public static void Warmup() { var _ = Backend; }

        public static bool Say(string text) => Say(text, Loc.Current);

        public static bool Say(string text, Lang lang)
        {
            if (string.IsNullOrEmpty(text)) return false;
            // Read aloud = Off: nothing is spoken, the line still shows (as an unvoiced subtitle)
            bool voiced = ActiveProfile.ReadAloud != ReadAloudMode.Off && Backend.Speak(text, lang, KidRate);
            Log.Info(Area, (voiced ? "say " : "subtitle ") + LangInfo.Code(lang) + ": " + text);
            Subtitle?.Invoke(text, voiced);
            return voiced;
        }

        /// <summary>Raises <see cref="Subtitle"/> without speaking (e.g. a pre-recorded clip is playing: voiced = true).</summary>
        public static void ShowSubtitle(string text, bool voiced)
        {
            if (!string.IsNullOrEmpty(text)) Subtitle?.Invoke(text, voiced);
        }

        /// <summary>
        /// Reads out something the kid tapped (an item name, ...) only when Read aloud is Everything. No subtitle:
        /// the text is already on screen. Replaces the last tapped name, but never cuts the instructor off.
        /// </summary>
        public static bool ReadTapped(string text)
        {
            if (string.IsNullOrEmpty(text) || ActiveProfile.ReadAloud != ReadAloudMode.Everything) return false;
            if (Instructor.Current != null && Instructor.Current.IsTalking) return false;
            Backend.Stop();
            bool voiced = Backend.Speak(text, Loc.Current, KidRate);
            Log.Info(Area, "read tapped " + LangInfo.Code(Loc.Current) + ": " + text + (voiced ? "" : " (no voice)"));
            return voiced;
        }

        /// <summary>Speaks a string-table line in the current language.</summary>
        public static bool SayKey(string key) => Say(Loc.Get(key));

        public static void Stop()
        {
            if (backend != null) backend.Stop();
        }
    }
}
