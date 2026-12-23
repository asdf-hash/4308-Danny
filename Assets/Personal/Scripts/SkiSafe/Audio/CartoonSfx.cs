using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Cartoon sound effects (user: "turn off all the tactile sound effects, replace them with boops and blops").
    /// Synthesized by <c>Tools/sfx/make_cartoon_sfx.py</c> into <c>Resources/SkiSafe/Sfx/</c>. Each lesson swaps them in
    /// for its builder-assigned foley clips when it builds its audio, and drops the foley loops (glide, lift hum, motor)
    /// and rattles; only the wind loop, the music and the pop/wrong answer sounds are kept.
    /// </summary>
    public static class CartoonSfx
    {
        public const string Dir = "SkiSafe/Sfx/";
        public const string Boop = "boop", Blop = "blop", Pip = "pip", Boing = "boing", Whee = "whee", Bonk = "bonk";
        public static readonly string[] All = { Boop, Blop, Pip, Boing, Whee, Bonk };

        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        public static AudioClip Get(string name)
        {
            if (cache.TryGetValue(name, out var c) && c != null) return c;
            c = Resources.Load<AudioClip>(Dir + name);
            if (c == null) Log.Warn("sfx", "missing Resources/" + Dir + name);
            cache[name] = c;
            return c;
        }
    }
}
