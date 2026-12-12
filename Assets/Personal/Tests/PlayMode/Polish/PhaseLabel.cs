using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>
    /// Per-frame phase label for the polish reports, read from the lesson by reflection:
    /// <c>lesson/tier/Flow.Phase/run.Step/extras</c>, where extras are the lesson's state flags that are set (awaitingTap,
    /// seated, pastSign, skisTouched, chairAtLegs, …) and enum modes (camMode, drive), plus the last <c>Log.State</c>
    /// line and the seconds since the step changed.
    /// </summary>
    public class PhaseLabel
    {
        static readonly string[] Flags = { "awaitingTap", "seated", "pastSign", "skisTouched", "chairAtLegs", "prevPassed", "pastTower" };
        static readonly string[] Modes = { "camMode", "drive", "pairIndex" };
        const BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

        readonly string prefix;
        readonly MonoBehaviour lesson;
        readonly PropertyInfo flowProp;
        readonly FieldInfo runField;
        readonly List<FieldInfo> flags = new List<FieldInfo>(), modes = new List<FieldInfo>();
        string lastStep;
        float stepStart;
        public string lastState = "";

        public PhaseLabel(string lessonName, string tier, MonoBehaviour lesson)
        {
            prefix = lessonName + "/" + tier;
            this.lesson = lesson;
            if (lesson == null) return;
            flowProp = typeof(LessonBase).IsAssignableFrom(lesson.GetType()) ? typeof(LessonBase).GetProperty("Flow", Inst) : null;
            for (var t = lesson.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
            {
                runField = runField ?? t.GetField("run", Inst | BindingFlags.DeclaredOnly);
                foreach (var n in Flags) { var f = t.GetField(n, Inst | BindingFlags.DeclaredOnly); if (f != null && f.FieldType == typeof(bool)) flags.Add(f); }
                foreach (var n in Modes) { var f = t.GetField(n, Inst | BindingFlags.DeclaredOnly); if (f != null) modes.Add(f); }
            }
            Application.logMessageReceived += OnLog;
        }

        public void Dispose() => Application.logMessageReceived -= OnLog;

        void OnLog(string msg, string stack, LogType type)
        {
            // Log.State lines: "[SkiSafe] area: from -> to" (keep the latest, short)
            if (msg.StartsWith("[SkiSafe]") && (msg.Contains("->") || msg.Contains("→"))) lastState = msg.Length > 90 ? msg.Substring(10, 80) : msg.Substring(10);
        }

        /// <summary>Phase as a short string (Title, Play…).</summary>
        public string Phase()
        {
            if (lesson == null || flowProp == null) return "?";
            var flow = flowProp.GetValue(lesson) as LessonFlow;
            return flow != null ? flow.Phase.ToString() : "?";
        }

        public string Now()
        {
            var sb = new StringBuilder(prefix).Append('/').Append(Phase());
            if (lesson == null) return sb.ToString();
            string step = "";
            if (runField != null)
            {
                var run = runField.GetValue(lesson);
                var sp = run?.GetType().GetProperty("Step");
                if (sp != null) step = sp.GetValue(run)?.ToString() ?? "";
            }
            if (step != lastStep) { lastStep = step; stepStart = Time.unscaledTime; }
            sb.Append('/').Append(step);
            foreach (var f in flags) if ((bool)f.GetValue(lesson)) sb.Append(' ').Append(f.Name);
            foreach (var f in modes) sb.Append(' ').Append(f.Name).Append('=').Append(f.GetValue(lesson));
            sb.Append(" t=").Append((Time.unscaledTime - stepStart).ToString("F2"));
            if (lastState.Length > 0) sb.Append(" | ").Append(lastState);
            return sb.ToString();
        }
    }
}
