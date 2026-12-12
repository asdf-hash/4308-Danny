using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace SkiSafe
{
    /// <summary>
    /// Last-resort guard for a runtime-built Animation Rigging graph. Normally it never acts: script-moved bones that
    /// the IK depends on are marked with <see cref="RigTransform"/> (InstructorPosture: hips and spine), so the rig
    /// re-solves every frame, re-parenting included. It rebuilds only on a true stall: a reachable Two Bone IK tip
    /// more than <see cref="StallMiss"/> × scale off its target for <see cref="StallFrames"/> frames in a row (at most
    /// every <see cref="MinInterval"/> s), and warns, because every rebuild resets the graph for a frame (a visible pop).
    /// <see cref="Rebuilds"/> counts them (tests expect 0). Runs after the rig has solved (LateUpdate, late order).
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.Watchdog)]
    public class RigWatchdog : MonoBehaviour
    {
        const string Area = "rig.watchdog";
        /// <summary>Tip-to-target miss that counts as stalled, × the character's scale.</summary>
        public float StallMiss = 0.15f;
        public int StallFrames = 30;
        public float MinInterval = 2f;

        /// <summary>Rebuilds since the scene loaded, all watchdogs (tests expect 0 in a normal run).</summary>
        public static int Rebuilds { get; private set; }

        RigBuilder builder;
        readonly List<TwoBoneIKConstraint> limbs = new List<TwoBoneIKConstraint>();
        int bad;
        float lastRebuild = -99f;

        /// <summary>Adds (or returns) the watchdog on the character root. Null when there is no RigBuilder.</summary>
        public static RigWatchdog Attach(Transform character)
        {
            if (character == null) return null;
            var w = character.GetComponent<RigWatchdog>();
            if (w != null) return w;
            if (character.GetComponentInChildren<RigBuilder>() == null) return null;
            return character.gameObject.AddComponent<RigWatchdog>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCount() => Rebuilds = 0;

        /// <summary>Tests: start counting from zero.</summary>
        public static void ResetRebuilds() => Rebuilds = 0;

        void Awake()
        {
            builder = GetComponentInChildren<RigBuilder>();
            GetComponentsInChildren(true, limbs);
        }

        void LateUpdate()
        {
            if (builder == null) return;
            float miss = WorstMiss();
            bad = miss > StallMiss * transform.lossyScale.y ? bad + 1 : 0;
            if (bad < StallFrames || Time.unscaledTime - lastRebuild < MinInterval) return;
            bad = 0;
            lastRebuild = Time.unscaledTime;
            Rebuilds++;
            bool ok = builder.Build();
            Log.Warn(Area, name + ": IK stalled (tip " + miss.ToString("F2") + " m off its target for " + StallFrames + " frames): rig rebuilt " + ok);
        }

        /// <summary>Largest tip-to-target distance among active, reachable limbs (world metres).</summary>
        float WorstMiss()
        {
            float worst = 0f;
            foreach (var c in limbs)
            {
                if (c == null || !c.isActiveAndEnabled || c.weight < 0.99f || c.data.targetPositionWeight < 0.99f) continue;
                var d = c.data;
                if (d.root == null || d.mid == null || d.tip == null || d.target == null) continue;
                var rig = c.GetComponentInParent<Rig>();
                if (rig != null && rig.weight < 0.99f) continue;
                float reach = Vector3.Distance(d.root.position, d.mid.position) + Vector3.Distance(d.mid.position, d.tip.position);
                if (Vector3.Distance(d.root.position, d.target.position) > reach * 0.98f) continue;   // out of reach: a miss is expected
                worst = Mathf.Max(worst, Vector3.Distance(d.tip.position, d.target.position));
            }
            return worst;
        }
    }
}
