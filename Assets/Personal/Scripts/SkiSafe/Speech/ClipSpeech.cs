using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Plays a pre-recorded clip (<see cref="VoiceClips"/>) when one exists for the line, else hands the line to
    /// the device TTS backend. Wraps the default backend in <see cref="Speech.Backend"/>.
    /// </summary>
    public class ClipSpeech : ISpeech
    {
        readonly ISpeech inner;
        AudioSource source;
        MouthTrack mouth;

        public ClipSpeech(ISpeech inner) { this.inner = inner; }

        public ISpeech Inner => inner;
        public string Name => "clips+" + inner.Name;
        public bool IsReady => true;
        public bool IsSpeaking => (source != null && source.isPlaying) || inner.IsSpeaking;
        public bool HasVoice(Lang lang) => true;
        /// <summary>The mouth shape for the clip's sound right now; null when no clip with a mouth track is playing.</summary>
        public InstructorMouth.Shape? Mouth => mouth != null && source != null && source.isPlaying ? mouth.At(source.time) : (InstructorMouth.Shape?)null;

        public bool Speak(string text, Lang lang, float rate)
        {
            var from = lang;
            var clip = Application.isPlaying ? VoiceClips.Find(text, lang, out from) : null;
            mouth = clip != null ? MouthTrack.Find(clip.name, from) : null;
            if (clip != null && Source() != null)
            {
                inner.Stop();
                source.Stop();
                source.clip = clip;
                source.Play();
                DebugInfo.Set("voice", "clip " + clip.name);
                return true;
            }
            DebugInfo.Set("voice", "tts (no clip " + VoiceClips.Id(text) + ")");
            return inner.Speak(text, lang, rate);
        }

        public void Stop()
        {
            if (source != null) source.Stop();
            inner.Stop();
        }

        AudioSource Source()
        {
            if (source != null) return source;
            var go = new GameObject("Voice Clips");
            Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            return source;
        }
    }
}
