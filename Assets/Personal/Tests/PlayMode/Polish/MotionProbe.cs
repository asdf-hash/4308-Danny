using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>
    /// Samples every tracked thing once a frame after everything has moved and solved (LateUpdate, order 10000: after
    /// both rigs, LiftPoles and the camera): character roots and bones (world and in the character's own frame), the
    /// kid's chair + bar, Pip, the camera; and the per-frame clip measurements. <see cref="Analyze"/> turns it into
    /// <see cref="PolishEvent"/>s.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class MotionProbe : MonoBehaviour
    {
        public readonly List<BodyModel> bodies = new List<BodyModel>();
        public PhaseLabel phase;
        public ClipChecks clip;
        public Camera cam;
        public LiftChairs lift;
        public MonoBehaviour lesson;
        public Transform pip;
        /// <summary>Range-of-motion checks (kid, coach; Pip is added when he shows up): measured every frame in LateUpdate.</summary>
        public readonly List<JointChecks> joints = new List<JointChecks>();
        JointChecks pipJoints;
        public bool recording = true;
        public int skipUntil;   // frames before this (probe frame count) are not judged (scene load, title shot)

        public readonly List<string> labels = new List<string>();
        public readonly List<bool> valid = new List<bool>();
        public readonly List<float> dts = new List<float>();
        readonly List<bool> pipValid = new List<bool>(), camValid = new List<bool>();
        bool pipWasOn;
        readonly Dictionary<string, List<Vector3>> pos = new Dictionary<string, List<Vector3>>();
        readonly Dictionary<string, List<Quaternion>> rot = new Dictionary<string, List<Quaternion>>();
        readonly Dictionary<string, (string kind, float limit, List<float> v, List<string> what)> clips = new Dictionary<string, (string, float, List<float>, List<string>)>();
        readonly HashSet<string> limbTracks = new HashSet<string>(), rootTracks = new HashSet<string>(), camTracks = new HashSet<string>();
        int frames;
        FieldInfo chairField;
        public float worstDtError;

        void Start()
        {
            if (lesson != null) chairField = lesson.GetType().GetField("chair", BindingFlags.NonPublic | BindingFlags.Instance);
        }

        void P(string k, Vector3 v, HashSet<string> kind) { if (!pos.TryGetValue(k, out var l)) { pos[k] = l = Pad(new List<Vector3>()); kind.Add(k); } l.Add(v); }
        void R(string k, Quaternion q, HashSet<string> kind) { if (!rot.TryGetValue(k, out var l)) { rot[k] = l = PadQ(new List<Quaternion>()); kind.Add(k); } l.Add(q); }
        void C(string k, string kind, float limit, float v, string what)
        {
            if (!clips.TryGetValue(k, out var c)) { c = (kind, limit, new List<float>(), new List<string>()); for (int i = 0; i < frames; i++) { c.v.Add(0); c.what.Add(null); } clips[k] = c; }
            c.v.Add(v); c.what.Add(what);
        }
        List<Vector3> Pad(List<Vector3> l) { for (int i = 0; i < frames; i++) l.Add(Vector3.zero); return l; }
        List<Quaternion> PadQ(List<Quaternion> l) { for (int i = 0; i < frames; i++) l.Add(Quaternion.identity); return l; }

        void LateUpdate()
        {
            if (!recording) return;
            worstDtError = Mathf.Max(worstDtError, Mathf.Abs(GameClock.DeltaTime - PolishTolerances.Dt));
            string label = phase != null ? phase.Now() : "";
            bool title = phase != null && phase.Phase() == "Title";
            labels.Add(label);
            bool ok = frames >= skipUntil && !title;
            valid.Add(ok);
            dts.Add(GameClock.DeltaTime);
            camValid.Add(ok && LessonBase.CameraCutFrame != Time.frameCount);   // a deliberate cut is not a jump
            bool pipOn = pip != null && pip.gameObject.activeInHierarchy;
            pipValid.Add(ok && pipOn && pipWasOn && LessonBase.PipPlacedFrame != Time.frameCount);   // appearing / placed is not motion
            pipWasOn = pipOn;
            foreach (var b in bodies)
            {
                // a hidden character (Gear Up's kid at the results) can't jitter: nobody sees it
                if (b.root == null || !b.root.gameObject.activeInHierarchy) continue;
                P(b.who + " root", b.root.position, rootTracks);
                R(b.who + " root", b.root.rotation, rootTracks);
                foreach (var (n, t) in b.bones)
                    if (t != null) P(b.who + " " + n + " (local)", b.root.InverseTransformPoint(t.position) , limbTracks);
                Clips(b);
            }
            foreach (var jc in joints) jc.Measure(JointSink);
            MeasurePip();
            if (bodies.Count == 2 && bodies[0].root != null && bodies[1].root != null)
            {
                float o = ClipChecks.Riders(bodies[0], bodies[1], out var w);
                C("kid vs coach", "rider", PolishTolerances.RiderClip, o, w);
            }
            if (cam != null)
            {
                P("camera", cam.transform.position, camTracks);
                R("camera", cam.transform.rotation, camTracks);
                P("camera fov", new Vector3(cam.fieldOfView * 0.01f, 0, 0), camTracks);   // 1 unit = 100°: same floors as metres
                if (clip != null) C("camera", "cam-inside", 0f, clip.Camera(cam.transform.position, bodies, out var w), w);
            }
            if (lift != null && lift.chairs.Length > 0)
            {
                int i = chairField != null ? Mathf.Clamp((int)chairField.GetValue(lesson), 0, lift.chairs.Length - 1) : 0;
                P("chair", lift.chairs[i].position, rootTracks);
                R("chair", lift.chairs[i].rotation, rootTracks);
                if (i < lift.bars.Length && lift.bars[i] != null) R("bar", lift.bars[i].localRotation, rootTracks);
            }
            if (pip != null && pip.gameObject.activeInHierarchy) P("pip", pip.position, rootTracks);
            frames++;
            foreach (var l in pos.Values) while (l.Count < frames) l.Add(l.Count > 0 ? l[l.Count - 1] : Vector3.zero);
            foreach (var l in rot.Values) while (l.Count < frames) l.Add(l.Count > 0 ? l[l.Count - 1] : Quaternion.identity);
            foreach (var c in clips.Values) while (c.v.Count < frames) { c.v.Add(0); c.what.Add(null); }
        }

        void JointSink(string track, float limit, float value, string detail) => C(track, "joint", limit, value, detail);

        /// <summary>Pip's joints, once he exists (lessons build him late): his bind pose is read from his prefab, so when he is found does not matter.</summary>
        void MeasurePip()
        {
            if (pipJoints == null || pipJoints.root == null)
            {
                if (frames % 15 != 0) return;
                var m = FindAnyObjectByType<PipMascot>();
                if (m == null || !m.gameObject.activeInHierarchy) return;
                pipJoints = new JointChecks("pip", m.transform, BindPose.Pip(), JointLimits.Pip, JointLimits.PipSides);
            }
            if (pipJoints.root.gameObject.activeInHierarchy) pipJoints.Measure(JointSink);
        }

        void Clips(BodyModel b)
        {
            if (clip == null) return;
            Transform chair = lift != null && b.root.parent != null && System.Array.IndexOf(lift.chairs, b.root.parent) >= 0 ? b.root.parent : null;
            // skis vs the ground: sink always; float only when off the chair
            float sink = 0, flt = 0; string sw = null, fw = null;
            if (b.SkisVisible) b.UpdateSkis();
            // a ski floats only when even its lowest point is off the ground (a tip reaching out over an edge is fine)
            var skiAir = new Dictionary<string, (float gap, string what)>();
            foreach (var s in b.SkisVisible ? b.skiPoints : new List<BodyModel.SkiPoint>())
            {
                if (!b.Shown(s)) continue;   // a ski that came off (no triangles left)
                float g = clip.GroundGap(s.World, out var what);
                if (float.IsNaN(g)) continue;
                if (g > sink) { sink = g; sw = s.name + " into " + what; }
                string ski = s.name.Split(' ')[0];
                if (!skiAir.TryGetValue(ski, out var cur) || -g < cur.gap) skiAir[ski] = (-g, s.name + " over " + what);
            }
            if (chair == null) foreach (var kv in skiAir) if (kv.Value.gap > flt) { flt = kv.Value.gap; fw = kv.Value.what; }
            C(b.who + " skis", "ground-sink", PolishTolerances.SinkLimit(b.root.lossyScale.y), sink, sw);
            C(b.who + " skis air", "ground-float", PolishTolerances.GroundFloat, flt, fw);
            if (b.who == "kid")
            {
                // gripping the bar: the wrist must sit in line with the forearm (not bent back / hanging off it)
                var rig = b.root.GetComponent<SkierPoseRig>();
                bool gripping = rig != null && rig.Current.grip > 0.95f;
                string wristW = null;
                float bend = gripping ? ClipChecks.WristBend(rig, out wristW) : 0f;
                C("kid hands", "wrist", PolishTolerances.WristBend, bend, wristW);
            }
            C(b.who + " legs", "leg", PolishTolerances.LegReach * b.root.lossyScale.y, ClipChecks.LegGap(b, out var legW), legW);
            C(b.who + " arms", "self", PolishTolerances.SelfClip, ClipChecks.Self(b, out var selfW), selfW);
            if (frames % 5 == 0)
            {
                C(b.who + " props", "prop", PolishTolerances.PropClip, clip.Props(b, out var pw), pw);
                if (chair != null)
                {
                    bool kid = b.who == "kid";
                    // lesson 4 mirrors lesson 3's seating (LiftTopGeo.MirrorSeat: kid inner left, instructor outer right)
                    bool mirrored = chair.InverseTransformPoint(b.root.position).x * (kid ? -1f : 1f) > 0f;
                    Vector2 span = kid ? (mirrored ? LiftTopGeo.KidSeatSpan : LiftChairGeo.KidSeatSpan)
                                       : (mirrored ? LiftTopGeo.CoachSeatSpan : LiftChairGeo.CoachSeatSpan);
                    float sv = LiftSeatClipCheck.Violation(chair, b.root, span, out var sw2);
                    C(b.who + " seat", "seat", 0f, sv, sw2);
                }
            }
            else
            {
                Hold(b.who + " props"); Hold(b.who + " seat");
            }
        }

        /// <summary>Every-5th-frame checks keep their last value in between (so a run of frames reads as one event).</summary>
        void Hold(string k) { if (clips.TryGetValue(k, out var c) && c.v.Count > 0) { c.v.Add(c.v[c.v.Count - 1]); c.what.Add(c.what[c.what.Count - 1]); } }

        public List<PolishEvent> Analyze()
        {
            var found = new List<PolishEvent>();
            string L(int i) => i >= 0 && i < labels.Count ? labels[i] : "";
            foreach (var kv in pos)
            {
                bool limb = limbTracks.Contains(kv.Key), cam = camTracks.Contains(kv.Key);
                JitterDetector.Analyze(kv.Key, JitterDetector.Moves(kv.Value), dts, Mask(kv.Key),
                    limb ? PolishTolerances.JumpFloorLimb : cam ? PolishTolerances.JumpFloorCam : PolishTolerances.JumpFloorRoot,
                    limb ? PolishTolerances.SnapLimb : cam ? PolishTolerances.SnapCam : PolishTolerances.SnapRoot, "m", L, found);
            }
            foreach (var kv in rot)
                JitterDetector.Analyze(kv.Key + " rot", JitterDetector.Turns(kv.Value), dts, Mask(kv.Key), PolishTolerances.JumpFloorDeg, PolishTolerances.SnapDeg, "°", L, found);
            foreach (var kv in clips)
            {
                var (kind, limit, v, what) = kv.Value;
                int start = -1, peakAt = 0; float peak = 0;
                for (int i = 0; i <= v.Count; i++)
                {
                    bool on = i < v.Count && valid[i] && v[i] > limit;
                    if (on)
                    {
                        if (start < 0) { start = i; peak = v[i]; peakAt = i; }
                        else if (v[i] > peak) { peak = v[i]; peakAt = i; }
                    }
                    else if (start >= 0)
                    {
                        found.Add(new PolishEvent { kind = kind, track = kv.Key, unit = kind == "wrist" || kind == "joint" ? "°" : "m", limit = Mathf.Max(limit, 0.005f), peak = peak,
                                                    frame = peakAt, frames = i - start, label = L(peakAt), detail = what[peakAt] });
                        start = -1;
                    }
                }
            }
            found.Sort((a, b) => b.Score.CompareTo(a.Score));
            return found;
        }

        List<bool> Mask(string track) => track == "pip" ? pipValid : track.StartsWith("camera") ? camValid : valid;

        /// <summary>Worst value of each clip track (for the report, also when under the limit).</summary>
        public IEnumerable<string> ClipSummary()
        {
            foreach (var kv in clips)
            {
                var (kind, limit, v, what) = kv.Value;
                int at = -1; float worst = 0;
                for (int i = 0; i < v.Count; i++) if (valid[i] && v[i] > worst) { worst = v[i]; at = i; }
                yield return $"{kv.Key} ({kind}): worst {worst:F3} {(kind == "joint" || kind == "wrist" ? "°" : "m")} (limit {limit:F3})" + (at >= 0 ? $" {what[at]} [{labels[at]}]" : "");
            }
        }

        public int Frames => frames;

        /// <summary>The track's values around an event (for the report): frame, value, move, frame time.</summary>
        public string Window(PolishEvent e, int half = 6)
        {
            string key = e.track.EndsWith(" rot") ? e.track.Substring(0, e.track.Length - 4) : e.track;
            var sb = new System.Text.StringBuilder();
            for (int i = Mathf.Max(1, e.frame - half); i <= Mathf.Min(frames - 1, e.frame + half); i++)
            {
                sb.Append("    ").Append(i).Append(i == e.frame ? "*" : " ");
                if (!e.track.EndsWith(" rot") && pos.TryGetValue(key, out var l))
                    sb.Append(l[i].ToString("F3")).Append(" move ").Append((l[i] - l[i - 1]).magnitude.ToString("F4"));
                else if (rot.TryGetValue(key, out var q))
                    sb.Append(q[i].eulerAngles.ToString("F1")).Append(" turn ").Append(Quaternion.Angle(q[i], q[i - 1]).ToString("F2"));
                else if (clips.TryGetValue(key, out var c))
                    sb.Append(c.v[i].ToString("F3")).Append(' ').Append(c.what[i]);
                sb.Append(" dt ").Append((dts[i] * 1000f).ToString("F1")).Append('\n');
            }
            if (clips.ContainsKey(key))
                foreach (var k in new[] { "kid root", "coach root", "chair" })
                    if (pos.TryGetValue(k, out var l) && e.frame < l.Count)
                        sb.Append("    ").Append(k).Append(" @").Append(e.frame).Append(' ').Append(l[e.frame].ToString("F3"))
                          .Append(rot.TryGetValue(k, out var q) ? " rot " + q[e.frame].eulerAngles.ToString("F1") : "").Append('\n');
            return sb.ToString();
        }
    }
}
