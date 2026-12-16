using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>
    /// A stand-alone range-of-motion watch for tests that are not a full polish run (Pip's moves): measures one rig every
    /// frame in LateUpdate (order 10000, after every rig has solved) and keeps the worst value of each limit.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class JointWatch : MonoBehaviour
    {
        public JointChecks checks;
        public string label = "";
        public int frames;
        public readonly Dictionary<string, (float worst, float limit, string detail, string label)> worst = new Dictionary<string, (float, float, string, string)>();

        public static JointWatch Pip(PipMascot pip)
        {
            var w = new GameObject("Joint Watch").AddComponent<JointWatch>();
            w.checks = new JointChecks("pip", pip.transform, BindPose.Pip(), JointLimits.Pip, JointLimits.PipSides);
            return w;
        }

        void LateUpdate()
        {
            if (checks == null || checks.root == null) return;
            frames++;
            checks.Measure((track, limit, v, detail) =>
            {
                if (!worst.TryGetValue(track, out var w) || v > w.worst) worst[track] = (v, limit, detail ?? w.detail, label);
            });
        }

        /// <summary>Limits that were exceeded, worst first.</summary>
        public List<string> Breaches() => worst.Where(kv => kv.Value.worst > kv.Value.limit)
            .OrderByDescending(kv => kv.Value.worst / kv.Value.limit)
            .Select(kv => kv.Key + " " + kv.Value.worst.ToString("F0") + "° (limit " + kv.Value.limit.ToString("F0") + "°) [" + kv.Value.label + "]").ToList();

        public string Summary() => string.Join("; ", worst.OrderByDescending(kv => kv.Value.worst / kv.Value.limit).Take(6)
            .Select(kv => kv.Key + " " + kv.Value.worst.ToString("F0") + "/" + kv.Value.limit.ToString("F0")));
    }
}
