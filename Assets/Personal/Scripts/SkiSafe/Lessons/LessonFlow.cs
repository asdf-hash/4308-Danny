using System;

namespace SkiSafe
{
    /// <summary>Phases every lesson goes through: title card, play, a short finale, results, then exit to the map.</summary>
    public enum LessonPhase { None, Title, Play, Finale, Results, Exit }

    /// <summary>
    /// Pure lesson state machine (no Unity objects, so it is unit-tested). Allowed moves:
    /// None→Title; Title→Play|Exit; Play→Finale|Results|Title|Exit; Finale→Results|Play|Exit; Results→Play|Title|Exit.
    /// (Exit from Play/Finale = the kid tapped MAP mid-lesson.)
    /// Every accepted change is logged with <see cref="Log.State"/>; a refused change logs a warning and returns false.
    /// </summary>
    public class LessonFlow
    {
        public readonly string Lesson;
        public LessonPhase Phase { get; private set; } = LessonPhase.None;
        public event Action<LessonPhase, LessonPhase> Changed;
        /// <summary>How many times Play was entered (1 = first try).</summary>
        public int Attempts { get; private set; }

        public LessonFlow(string lesson) { Lesson = lesson; }

        public static bool Allowed(LessonPhase from, LessonPhase to)
        {
            switch (from)
            {
                case LessonPhase.None: return to == LessonPhase.Title;
                case LessonPhase.Title: return to == LessonPhase.Play || to == LessonPhase.Exit;
                case LessonPhase.Play: return to == LessonPhase.Finale || to == LessonPhase.Results || to == LessonPhase.Title || to == LessonPhase.Exit;
                case LessonPhase.Finale: return to == LessonPhase.Results || to == LessonPhase.Play || to == LessonPhase.Exit;
                case LessonPhase.Results: return to == LessonPhase.Play || to == LessonPhase.Title || to == LessonPhase.Exit;
                default: return false;
            }
        }

        public bool Go(LessonPhase to)
        {
            if (!Allowed(Phase, to))
            {
                Log.Warn("lesson." + Lesson, "refused " + Phase + " -> " + to);
                return false;
            }
            var from = Phase;
            Phase = to;
            if (to == LessonPhase.Play) Attempts++;
            Log.State("lesson." + Lesson, from, to);
            DebugInfo.Set("lesson", Lesson + " / " + to);
            Changed?.Invoke(from, to);
            return true;
        }

        public bool Is(LessonPhase p) => Phase == p;
    }
}
