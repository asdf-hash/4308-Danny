using System.Text;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Pre-recorded lines made by <c>Tools/voice/generate.py</c> (Kokoro en/fr, Qwen3-TTS zh-Hans):
    /// <c>Resources/SkiSafe/Voice/&lt;lang&gt;/&lt;id&gt;.ogg</c>, id = FNV-1a 32 of the UTF-8 text (must match the script).
    /// Lines with no clip (placeholders, grown-up UI, new text not generated yet) fall back to device TTS.
    /// </summary>
    public static class VoiceClips
    {
        public const string Folder = "SkiSafe/Voice/";

        public static string Id(string text)
        {
            uint h = 2166136261;
            foreach (byte b in Encoding.UTF8.GetBytes(text ?? "")) { h ^= b; h *= 16777619; }
            return h.ToString("x8");
        }

        public static string Path(string text, Lang lang) => Folder + LangInfo.Code(lang) + "/" + Id(text);

        /// <summary>Clip for this text in <paramref name="lang"/>; else the en clip (fr/zh fell back to en text).</summary>
        public static AudioClip Find(string text, Lang lang)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var clip = Resources.Load<AudioClip>(Path(text, lang));
            if (clip == null && lang != Lang.En) clip = Resources.Load<AudioClip>(Path(text, Lang.En));
            return clip;
        }
    }
}
