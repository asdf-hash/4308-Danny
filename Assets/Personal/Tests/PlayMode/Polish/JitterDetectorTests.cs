using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>The jitter detector on synthetic tracks (pure, no scene).</summary>
    public class JitterDetectorTests
    {
        static List<PolishEvent> Run(List<Vector3> p, float floor = 0.02f, float snap = 15f)
        {
            var found = new List<PolishEvent>();
            JitterDetector.Analyze("t", JitterDetector.Moves(p), null, Enumerable.Repeat(true, p.Count).ToList(), floor, snap, "m", null, found);
            return found;
        }

        static List<Vector3> Smooth(int n, float dist)
        {
            var p = new List<Vector3>();
            for (int i = 0; i < n; i++) p.Add(new Vector3(Mathf.SmoothStep(0, dist, i / (float)(n - 1)), 0, 0));
            return p;
        }

        [Test]
        public void SmoothEase_NoEvents() => Assert.IsEmpty(Run(Smooth(120, 1f)));   // 1 m over 2 s, eased both ends

        [Test]
        public void Teleport_IsAJump()
        {
            var p = Smooth(120, 0.2f);
            for (int i = 60; i < p.Count; i++) p[i] += Vector3.up * 0.3f;
            var e = Run(p);
            Assert.IsTrue(e.Any(x => x.kind == "jump" && x.frame == 60), string.Join("\n", e));
        }

        [Test]
        public void FullSpeedStart_IsASnap()
        {
            var p = new List<Vector3>();
            for (int i = 0; i < 120; i++) p.Add(new Vector3(i < 30 ? 0 : (i - 30) * 0.05f, 0, 0));   // 0 → 3 m/s in one frame
            var e = Run(p);
            Assert.IsTrue(e.Any(x => x.kind == "snap" && x.frame == 31), string.Join("\n", e));
            Assert.IsFalse(e.Any(x => x.kind == "jump"), "a constant speed after the start is not a jump");
        }

        [Test]
        public void Oscillation_IsAFlip()
        {
            var p = new List<Vector3>();
            for (int i = 0; i < 60; i++) p.Add(new Vector3(i >= 20 && i < 30 && i % 2 == 0 ? 0.01f : 0f, 0, 0));
            var e = Run(p, 0.05f, 1e6f);
            Assert.IsTrue(e.Any(x => x.kind == "flip"), string.Join("\n", e));
        }

        [Test]
        public void ExcludedFrames_NotJudged()
        {
            var p = Smooth(60, 0.1f);
            for (int i = 30; i < p.Count; i++) p[i] += Vector3.up;
            var valid = Enumerable.Repeat(true, p.Count).ToList();
            valid[30] = false;
            var found = new List<PolishEvent>();
            JitterDetector.Analyze("t", JitterDetector.Moves(p), null, valid, 0.02f, 15f, "m", null, found);
            Assert.IsEmpty(found, string.Join("\n", found));
        }
    }
}
