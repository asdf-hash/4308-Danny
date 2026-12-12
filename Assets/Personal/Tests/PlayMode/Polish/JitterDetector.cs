using System;
using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>One problem found by the polish checks: a run of consecutive frames of one kind on one track.</summary>
    public class PolishEvent
    {
        public string kind;     // jump, snap, flip, ground-sink, ground-float, self, prop, rider, seat, cam-inside
        public string track;    // e.g. "kid fingers.L (local)", "camera", "coach root"
        public string label;    // phase label at the peak frame
        public string detail;   // what it touched etc.
        public int frame, frames;
        public float peak, limit;
        public string unit;
        public float Severity => limit > 0 ? peak / limit : peak;
        public float Score => Severity * Mathf.Sqrt(Mathf.Max(1, frames));
        public override string ToString() =>
            $"{kind,-12} x{Severity:F1} {track} peak {peak:F3}{unit} (limit {limit:F3}) {frames}f @{frame} [{label}]" + (string.IsNullOrEmpty(detail) ? "" : " " + detail);
    }

    /// <summary>
    /// Pure jitter analysis of one sampled track at a fixed frame time. Input = per-frame velocity (move this frame:
    /// metres, or an axis × degrees rotation) and which frames count. Finds:
    /// jump (a frame's move far above its neighbours' median and over a floor), snap (acceleration over a limit:
    /// motion that starts/stops at full speed) and flip (the move reverses several frames in a row: fighting IK).
    /// </summary>
    public static class JitterDetector
    {
        /// <param name="moves">per-frame move (metres, or axis × degrees)</param>
        /// <param name="dts">each frame's real frame time (null = all <see cref="PolishTolerances.Dt"/>): moves become
        /// velocities, so a long frame that moves further is not a jump; values are reported as the move per 1/60 s frame</param>
        public static void Analyze(string track, IList<Vector3> moves, IList<float> dts, IList<bool> valid, float jumpFloor, float snapLimit, string unit,
                                   Func<int, string> label, List<PolishEvent> found)
        {
            int n = moves.Count;
            float Dt(int i) => dts == null ? PolishTolerances.Dt : Mathf.Clamp(dts[i], 0.004f, 0.05f);
            var vel = new Vector3[n];
            var mag = new float[n];
            for (int i = 0; i < n; i++) { vel[i] = moves[i] / Dt(i) * PolishTolerances.Dt; mag[i] = vel[i].magnitude; }   // per-60fps-frame units
            var near = new List<float>(2 * PolishTolerances.Window);
            Open jump = new Open("jump", track, unit, jumpFloor), snap = new Open("snap", track, unit == "m" ? "m/s²" : "°/s²", snapLimit),
                 flip = new Open("flip", track, unit, PolishTolerances.FlipMin);
            int flipRun = 0;
            for (int i = 0; i < n; i++)
            {
                if (!valid[i]) { jump.Close(found, label); snap.Close(found, label); flip.Close(found, label); flipRun = 0; continue; }
                // jump: this frame's move vs the median of its neighbours
                near.Clear();
                for (int j = Math.Max(0, i - PolishTolerances.Window); j <= Math.Min(n - 1, i + PolishTolerances.Window); j++)
                    if (j != i && valid[j]) near.Add(mag[j]);
                float med = Median(near);
                bool isJump = near.Count >= 4 && mag[i] > jumpFloor && mag[i] > PolishTolerances.JumpK * med;
                jump.Step(i, isJump, mag[i], found, label);
                // snap: change of velocity between this frame and the last, as an acceleration
                float acc = i > 0 && valid[i - 1] ? (vel[i] - vel[i - 1]).magnitude / PolishTolerances.Dt / (0.5f * (Dt(i) + Dt(i - 1))) : 0f;
                snap.Step(i, acc > snapLimit, acc, found, label);
                // flip-flop: the move reverses frame after frame
                bool rev = i > 0 && valid[i - 1] && mag[i] > PolishTolerances.FlipMin && mag[i - 1] > PolishTolerances.FlipMin &&
                           Vector3.Dot(vel[i], vel[i - 1]) < 0f;
                flipRun = rev ? flipRun + 1 : 0;
                flip.Step(i, flipRun >= PolishTolerances.FlipFrames, mag[i], found, label);
            }
            jump.Close(found, label); snap.Close(found, label); flip.Close(found, label);
        }

        public static float Median(List<float> xs)
        {
            if (xs.Count == 0) return 0f;
            xs.Sort();
            int m = xs.Count / 2;
            return xs.Count % 2 == 1 ? xs[m] : 0.5f * (xs[m - 1] + xs[m]);
        }

        /// <summary>Per-frame move of a position track (frame 0 = zero).</summary>
        public static List<Vector3> Moves(IList<Vector3> p)
        {
            var v = new List<Vector3>(p.Count);
            for (int i = 0; i < p.Count; i++) v.Add(i == 0 ? Vector3.zero : p[i] - p[i - 1]);
            return v;
        }

        /// <summary>Per-frame turn of a rotation track as axis × degrees (frame 0 = zero).</summary>
        public static List<Vector3> Turns(IList<Quaternion> q)
        {
            var v = new List<Vector3>(q.Count);
            for (int i = 0; i < q.Count; i++)
            {
                if (i == 0) { v.Add(Vector3.zero); continue; }
                (q[i] * Quaternion.Inverse(q[i - 1])).ToAngleAxis(out float a, out Vector3 ax);
                if (a > 180f) a -= 360f;
                v.Add(float.IsNaN(ax.x) || Mathf.Abs(a) < 1e-5f ? Vector3.zero : ax.normalized * a);
            }
            return v;
        }

        /// <summary>A run of flagged frames being collected into one event.</summary>
        class Open
        {
            readonly string kind, track, unit; readonly float limit;
            int start = -1, peakAt; float peak;
            public Open(string k, string t, string u, float l) { kind = k; track = t; unit = u; limit = l; }
            public void Step(int i, bool on, float v, List<PolishEvent> found, Func<int, string> label)
            {
                if (!on) { Close(found, label); return; }
                if (start < 0) { start = i; peak = v; peakAt = i; }
                else if (v > peak) { peak = v; peakAt = i; }
                last = i;
            }
            int last;
            public void Close(List<PolishEvent> found, Func<int, string> label)
            {
                if (start < 0) return;
                found.Add(new PolishEvent { kind = kind, track = track, unit = unit, limit = limit, peak = peak, frame = peakAt,
                                            frames = last - start + 1, label = label != null ? label(peakAt) : "" });
                start = -1;
            }
        }
    }
}
