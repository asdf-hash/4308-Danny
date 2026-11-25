using System.Collections.Generic;

namespace SkiSafe
{
    /// <summary>
    /// Key/value lines shown in the debug overlay (scene, lesson state, step, tier, choices...).
    /// Lessons call <c>DebugInfo.Set("lesson.step", "3/12")</c>; <see cref="Log.State"/> does it automatically.
    /// </summary>
    public static class DebugInfo
    {
        static readonly List<string> order = new List<string>();
        static readonly Dictionary<string, string> values = new Dictionary<string, string>();

        public static void Set(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (!values.ContainsKey(key)) order.Add(key);
            values[key] = value;
        }

        public static void Remove(string key)
        {
            if (values.Remove(key)) order.Remove(key);
        }

        public static void Clear() { order.Clear(); values.Clear(); }

        public static IReadOnlyList<string> Keys => order;

        public static string Get(string key) => values.TryGetValue(key, out var v) ? v : null;
    }
}
