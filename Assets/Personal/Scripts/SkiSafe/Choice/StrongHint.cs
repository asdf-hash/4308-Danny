using System;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// The "hint really hard after 2 wrong" rule (user, every lesson, both tiers): after the 2nd wrong answer on a
    /// step the instructor points at and glows the right thing and says a hint line. Earlier helps (e.g. Little's
    /// cue after one wrong answer) stay as they are; this comes on top, once per step.
    /// <list type="bullet">
    /// <item>Picture tiles: built into <see cref="FreezeAndChoose"/> (the right tile glows and pulses, the hint line is
    /// said, and the instructor points at <see cref="FreezeAndChoose.HintTarget"/> when the lesson gives one).</item>
    /// <item>World taps: keep one <see cref="StrongHint"/> per step; call <see cref="Reset"/> when the step starts and
    /// <see cref="RecordWrong"/> on each wrong tap; when it returns true, call <see cref="Give"/> with the right target
    /// (after the wrong answer's explanation, so the lines don't cut each other).</item>
    /// </list>
    /// </summary>
    public class StrongHint
    {
        const string Area = "hint";
        /// <summary>Wrong answers on one step before the strong hint.</summary>
        public const int AfterWrong = 2;
        /// <summary>Default hint line (CSV): "here's a big clue: it's this one".</summary>
        public const string LineKey = "hint.strong";

        /// <summary>Raised whenever a strong hint is given (the right option's id or target name), e.g. for tests.</summary>
        public static event Action<string> Given;

        public int WrongCount { get; private set; }
        public bool Hinted { get; private set; }

        public void Reset() { WrongCount = 0; Hinted = false; }

        /// <summary>Counts a wrong answer; true exactly once, on the 2nd wrong answer of the step.</summary>
        public bool RecordWrong()
        {
            WrongCount++;
            if (Hinted || WrongCount < AfterWrong) return false;
            Hinted = true;
            return true;
        }

        /// <summary>
        /// World target: the instructor turns to it, points, it glows (<see cref="Instructor.Cue(Transform, string)"/>)
        /// and the hint line is said. Without an instructor: glow + spoken line.
        /// </summary>
        public static void Give(Transform target, string lineKey = LineKey)
        {
            if (target == null) return;
            Log.Info(Area, "strong hint: " + target.name);
            if (Instructor.Current != null) Instructor.Current.Cue(target, lineKey);
            else { Glow.On(target); Speech.SayKey(lineKey); }
            Given?.Invoke(target.name);
        }

        /// <summary>For hints given without a world target (tiles): raises <see cref="Given"/> and logs.</summary>
        internal static void Raise(string what)
        {
            Log.Info(Area, "strong hint: " + what);
            Given?.Invoke(what);
        }
    }
}
