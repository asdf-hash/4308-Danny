using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Logging helper. Every line starts with "[SkiSafe] area:" so Editor.log / Player.log can be grepped.
    /// Use <see cref="State"/> for every state change (lesson state, step, profile, language...).
    /// </summary>
    public static class Log
    {
        public const string Prefix = "[SkiSafe]";

        public static string Format(string area, string msg) => Prefix + " " + area + ": " + msg;

        public static void Info(string area, string msg) => Debug.Log(Format(area, msg));
        public static void Warn(string area, string msg) => Debug.LogWarning(Format(area, msg));
        public static void Error(string area, string msg) => Debug.LogError(Format(area, msg));

        /// <summary>Logs "area: from -> to" and mirrors the new value into the debug overlay.</summary>
        public static void State(string area, object from, object to)
        {
            Info(area, (from ?? "null") + " -> " + (to ?? "null"));
            DebugInfo.Set(area, to == null ? "null" : to.ToString());
        }
    }
}
