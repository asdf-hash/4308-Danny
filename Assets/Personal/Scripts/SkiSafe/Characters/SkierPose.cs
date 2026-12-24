using System;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// A pose for the kid skier (skier_1), as changes from the model's bind pose (a ski crouch), all in the
    /// character's own space (x right, y up, z forward; metres at scale 1). Applied by <see cref="SkierPoseRig"/>.
    /// Tilts: x = lean forward (+) / back (−), z = lean left (+) / right (−).
    /// A hand with weight 0 keeps its bind-pose pole grip; with weight 1 it reaches its target (e.g. the snow).
    /// </summary>
    [Serializable]
    public struct SkierPose
    {
        public Vector3 hips;
        public Vector3 hipsTilt;
        public Vector3 spineTilt;
        public Vector3 handL, handR;
        public float handLWeight, handRWeight;
        /// <summary>0 = knees bend the bind-pose way (forward), 1 = knees up and a little out (sitting).</summary>
        public float kneeUp;
        /// <summary>1 = both hands grip a bar: wrist in line with the forearm, palm down, fingers over it (0 = by the target's height: flat on the snow, or hanging).</summary>
        public float grip;
        /// <summary>Head turn on top of the spine (character-space euler; y = look right (+) / left (−)).</summary>
        public Vector3 head;
        /// <summary>Degrees each foot (and its ski) turns its toes inward: &gt; ~15 crosses the ski tips.</summary>
        public float feetCross;
        /// <summary>Moves a foot (boot + its ski) from where it stands, character space (m): lift / step a boot.</summary>
        public Vector3 footL, footR;
        /// <summary>Degrees both boots (and skis) tip toes up around the ankle: legs hanging off a chair.</summary>
        public float toesUp;

        public static SkierPose Lerp(SkierPose a, SkierPose b, float t)
        {
            t = Mathf.Clamp01(t);
            return new SkierPose
            {
                hips = Vector3.Lerp(a.hips, b.hips, t),
                hipsTilt = Vector3.Lerp(a.hipsTilt, b.hipsTilt, t),
                spineTilt = Vector3.Lerp(a.spineTilt, b.spineTilt, t),
                // a hand that isn't reaching has no meaningful target: blend from/to the other pose's target
                handL = Vector3.Lerp(a.handLWeight > 0 ? a.handL : b.handL, b.handLWeight > 0 ? b.handL : a.handL, t),
                handR = Vector3.Lerp(a.handRWeight > 0 ? a.handR : b.handR, b.handRWeight > 0 ? b.handR : a.handR, t),
                handLWeight = Mathf.Lerp(a.handLWeight, b.handLWeight, t),
                handRWeight = Mathf.Lerp(a.handRWeight, b.handRWeight, t),
                kneeUp = Mathf.Lerp(a.kneeUp, b.kneeUp, t),
                grip = Mathf.Lerp(a.grip, b.grip, t),
                head = Vector3.Lerp(a.head, b.head, t),
                feetCross = Mathf.Lerp(a.feetCross, b.feetCross, t),
                footL = Vector3.Lerp(a.footL, b.footL, t),
                footR = Vector3.Lerp(a.footR, b.footR, t),
                toesUp = Mathf.Lerp(a.toesUp, b.toesUp, t),
            };
        }

        /// <summary>One key of a pose sequence: reach <see cref="pose"/> in <see cref="seconds"/> (eased).</summary>
        [Serializable]
        public struct Key
        {
            public SkierPose pose;
            public float seconds;
            public Key(SkierPose pose, float seconds) { this.pose = pose; this.seconds = seconds; }
        }

        public override string ToString() =>
            "hips " + hips.ToString("F2") + " tilt " + hipsTilt.ToString("F0") + " spine " + spineTilt.ToString("F0") +
            " hands " + handLWeight.ToString("F1") + "/" + handRWeight.ToString("F1") + " knee " + kneeUp.ToString("F1") + " head " + head.ToString("F0");
    }
}
