using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// When the mouth shows which shape during a voice clip. Made from the clips by <c>Tools/voice/mouth_tracks.py</c>:
    /// <c>Resources/SkiSafe/Voice/mouth-&lt;lang&gt;.txt</c>, per line a clip id, then shape digit + length in 1/50 s.
    /// </summary>
    public class MouthTrack
    {
        const float StepSeconds = 1f / 50f;
        static readonly Dictionary<Lang, Dictionary<string, MouthTrack>> tables = new Dictionary<Lang, Dictionary<string, MouthTrack>>();

        readonly InstructorMouth.Shape[] shapes;
        readonly float[] ends;

        MouthTrack(string[] parts)
        {
            shapes = new InstructorMouth.Shape[parts.Length - 1];
            ends = new float[shapes.Length];
            int steps = 0;
            for (int i = 0; i < shapes.Length; i++)
            {
                shapes[i] = (InstructorMouth.Shape)(parts[i + 1][0] - '0');
                steps += int.Parse(parts[i + 1].Substring(1), CultureInfo.InvariantCulture);
                ends[i] = steps * StepSeconds;
            }
        }

        public float Length => ends.Length > 0 ? ends[ends.Length - 1] : 0f;
        /// <summary>Shape changes in the clip.</summary>
        public int Changes => shapes.Length - 1;

        /// <summary>The shape at a time in the clip (closed after its end).</summary>
        public InstructorMouth.Shape At(float seconds)
        {
            for (int i = 0; i < ends.Length; i++) if (seconds < ends[i]) return shapes[i];
            return InstructorMouth.Shape.Closed;
        }

        public static MouthTrack Parse(string line)
        {
            var parts = line.Trim().Split(' ');
            return parts.Length > 1 ? new MouthTrack(parts) : null;
        }

        /// <summary>The track of a clip (its id = the clip's name) in a language's folder; null when it has none.</summary>
        public static MouthTrack Find(string id, Lang lang)
        {
            if (!tables.TryGetValue(lang, out var table))
            {
                table = tables[lang] = new Dictionary<string, MouthTrack>();
                var text = Resources.Load<TextAsset>(VoiceClips.Folder + "mouth-" + LangInfo.Code(lang));
                if (text == null) Log.Warn("speech", "no mouth tracks for " + LangInfo.Code(lang) + " (run Tools/voice/mouth_tracks.py)");
                else
                    foreach (var line in text.text.Split('\n'))
                    {
                        var t = Parse(line);
                        if (t != null) table[line.Substring(0, line.IndexOf(' '))] = t;
                    }
            }
            return table.TryGetValue(id, out var track) ? track : null;
        }
    }
}
