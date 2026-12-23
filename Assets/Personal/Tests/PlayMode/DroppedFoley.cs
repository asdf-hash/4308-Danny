using System.Collections.Generic;

namespace SkiSafe.Tests
{
    /// <summary>Lesson clip fields the cartoon sounds leave empty on purpose (CartoonSfx: no glide loop, lift hum/motor or rattles).</summary>
    public static class DroppedFoley
    {
        static readonly HashSet<string> names = new HashSet<string>
            { "glideLoopClip", "liftLoopClip", "towerClatterClip", "motorLoopClip", "sheaveClip" };

        public static bool Contains(string field) => names.Contains(field);
    }
}
