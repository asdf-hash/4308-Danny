using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>
    /// Jitter + clipping watch over a whole lesson run (see CLAUDE.md "Polish checks"). Call <see cref="Begin"/> right
    /// after the scene loads and <see cref="Finish"/> at the end of the run. Fixes the frame time to 1/60 s so every
    /// threshold is a per-frame number, records every frame (<see cref="MotionProbe"/>), then writes a ranked report to
    /// <c>$TMPDIR/skisafe-tests/polish/&lt;name&gt;.md</c> + <c>[SkiSafe] polish</c> log lines and, when
    /// <see cref="PolishTolerances.Enforce"/>, fails on any event above <see cref="PolishTolerances.Allowed"/>.
    /// </summary>
    public class PolishWatch
    {
        static PolishWatch current;
        readonly string name;
        readonly MotionProbe probe;

        PolishWatch(string name, MotionProbe probe) { this.name = name; this.probe = probe; }

        public static PolishWatch Begin(string lesson, string tier, int skipFrames = 10)
        {
            Cleanup();
            RigWatchdog.ResetRebuilds();
            Time.captureDeltaTime = PolishTolerances.Dt;
            var l = Object.FindAnyObjectByType<LessonBase>();
            var go = new GameObject("Polish Probe");
            var p = go.AddComponent<MotionProbe>();
            p.lesson = l;
            p.skipUntil = skipFrames;
            var kid = Kid(l);
            var coach = Instructor.Current != null ? Instructor.Current.transform : null;
            var roots = new List<Transform>();
            if (kid != null) { p.bodies.Add(new BodyModel("kid", kid)); roots.Add(kid); }
            if (coach != null) { p.bodies.Add(new BodyModel("coach", coach)); roots.Add(coach); }
            var skierBind = BindPose.Skier();
            foreach (var b in p.bodies) p.joints.Add(new JointChecks(b.who, b.root, skierBind, JointLimits.Skier, JointLimits.SkierSides));
            p.cam = Camera.main;
            p.lift = Object.FindAnyObjectByType<LiftChairs>();
            var pip = Object.FindAnyObjectByType<PipMascot>();
            p.pip = pip != null ? pip.transform : null;
            p.phase = new PhaseLabel(lesson, tier, l);
            p.clip = new ClipChecks(roots);
            foreach (var b in p.bodies)
                Debug.Log("[SkiSafe] polish: " + lesson + "/" + tier + " " + b.who + " bones " + b.bones.Count + ", capsules " +
                          string.Join(" ", b.capsules.Select(c => c.name + "=" + c.r.ToString("F3"))) + ", ski points " + b.skiPoints.Count);
            foreach (var jc in p.joints)
                Debug.Log("[SkiSafe] polish: " + lesson + "/" + tier + " " + jc.who + " joints " + jc.JointCount + (jc.Skipped.Count > 0 ? ", skipped " + string.Join(", ", jc.Skipped) : "") + ", start " + jc.StartOffset.ToString("F0") + "° from bind");
            Debug.Log("[SkiSafe] polish: ground " + string.Join(", ", p.clip.groundNames.Distinct()) + "; props " + p.clip.props.Count);
            current = new PolishWatch(lesson + "-" + tier, p);
            return current;
        }

        static Transform Kid(LessonBase l)
        {
            if (l != null)
            {
                for (var t = l.GetType(); t != null && t != typeof(LessonBase); t = t.BaseType)
                {
                    var f = t.GetField("kid", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                    if (f != null && f.GetValue(l) is Transform k) return k;
                    var o = t.GetField("outfit", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                    if (o != null && o.GetValue(l) is Component c) return c.transform;
                }
            }
            var rig = Object.FindAnyObjectByType<SkierPoseRig>();
            return rig != null ? rig.transform : null;
        }

        /// <summary>Not judged from now until <paramref name="frames"/> frames later (a deliberate reset/teleport the test causes).</summary>
        public void Skip(int frames) => probe.skipUntil = Mathf.Max(probe.skipUntil, probe.Frames + frames);

        public List<PolishEvent> Finish()
        {
            probe.recording = false;
            var events = probe.Analyze();
            Write(events);
            Cleanup();
            if (PolishTolerances.Enforce)
            {
                Assert.AreEqual(0, RigWatchdog.Rebuilds, name + ": the instructor's IK rig had to be rebuilt (each rebuild is a visible pop)");
                var over = events.Where(e => e.peak > PolishTolerances.Allowed(e)).ToList();
                Assert.IsEmpty(over, name + ": " + over.Count + " polish events over the allowed residuals (PolishTolerances):\n" + string.Join("\n", over.Take(15)));
            }
            return events;
        }

        void Write(List<PolishEvent> events)
        {
            string dir = Path.Combine(Path.GetTempPath(), "skisafe-tests", "polish");
            Directory.CreateDirectory(dir);
            var sb = new StringBuilder();
            sb.AppendLine("# " + name).AppendLine();
            sb.AppendLine($"frames {probe.Frames}, judged {probe.valid.Count(v => v)}, worst dt error {probe.worstDtError * 1000f:F2} ms, rig rebuilds {RigWatchdog.Rebuilds}, events {events.Count}").AppendLine();
            sb.AppendLine("## Clip worst values");
            foreach (var s in probe.ClipSummary()) sb.AppendLine("- " + s);
            sb.AppendLine().AppendLine("## Events (ranked)");
            foreach (var e in events) sb.AppendLine("- " + e);
            sb.AppendLine().AppendLine("## Top events, frame by frame");
            foreach (var e in events.Take(15)) sb.AppendLine("- " + e).Append(probe.Window(e));
            File.WriteAllText(Path.Combine(dir, name + ".md"), sb.ToString());
            var csv = new StringBuilder("kind,track,severity,peak,limit,unit,frames,frame,label,detail\n");
            foreach (var e in events)
                csv.Append($"{e.kind},{e.track},{e.Severity:F2},{e.peak:F4},{e.limit:F4},{e.unit},{e.frames},{e.frame},\"{e.label.Replace("\"", "'")}\",\"{(e.detail ?? "").Replace("\"", "'")}\"\n");
            File.WriteAllText(Path.Combine(dir, name + ".csv"), csv.ToString());
            Debug.Log($"[SkiSafe] polish: {name} frames {probe.Frames}, events {events.Count}, dt error {probe.worstDtError * 1000f:F2} ms, rebuilds {RigWatchdog.Rebuilds} -> {dir}/{name}.md");
            foreach (var s in probe.ClipSummary().Where(x => !x.Contains("(joint)"))) Debug.Log("[SkiSafe] polish: " + name + " clip " + s);   // joint tracks: in the .md only
            foreach (var e in events.Take(30)) Debug.Log("[SkiSafe] polish: " + name + " " + e);
        }

        /// <summary>Stops any watch and gives the frame time back (call from TearDown too, in case a run failed half-way).</summary>
        public static void Cleanup()
        {
            Time.captureDeltaTime = 0f;
            if (current == null) return;
            if (current.probe != null)
            {
                current.probe.phase?.Dispose();
                current.probe.clip?.Dispose();
                Object.Destroy(current.probe.gameObject);
            }
            current = null;
        }
    }
}
