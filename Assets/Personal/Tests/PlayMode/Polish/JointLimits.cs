using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe.Tests
{
    public enum JointKind { Hinge, Euler, Ball }

    /// <summary>
    /// One joint's range of motion, measured from the bind pose in the parent bone's frame (see <see cref="JointChecks"/>).
    /// <c>{0}</c> in a bone name is replaced by each entry of the rig's side tokens (L / R, or Left / Right for Pip).
    /// Hinge (knee, elbow): upper bone = <see cref="bone"/>, then <see cref="lower"/> and <see cref="tip"/>; bends one way only,
    /// <see cref="flexMax"/> degrees of flexion and <see cref="hyperMax"/> of hyper-extension (the bind-pose bend direction is "forward").
    /// Euler (head, spine, Pip): the bone's rotation since bind, in the parent's anatomical axes (pitch about right,
    /// + = forward / nod, yaw about up, + = turn right, roll about forward), each between <see cref="min"/> and <see cref="max"/>.
    /// Ball (wrist, shoulder, hip): swing (angle the bone's axis moves) up to <see cref="swing"/>, twist about its axis up to ± <see cref="twist"/>.
    /// </summary>
    public class JointSpec
    {
        public string name, bone, parent, lower, tip, axisTo, upFrom, upTo;
        public JointKind kind;
        public float flexMax, hyperMax, swing, twist;
        public Vector3 min, max;
        public bool mirror, unbend;

        public static JointSpec Hinge(string name, string upper, string lower, string tip, float flexMax, float hyperMax) =>
            new JointSpec { kind = JointKind.Hinge, name = name, bone = upper, lower = lower, tip = tip, flexMax = flexMax, hyperMax = hyperMax };

        public static JointSpec Euler(string name, string bone, string parent, Vector3 min, Vector3 max, string upFrom = null, string upTo = null, bool mirror = false) =>
            new JointSpec { kind = JointKind.Euler, name = name, bone = bone, parent = parent, min = min, max = max, upFrom = upFrom, upTo = upTo, mirror = mirror };

        /// <param name="unbend">measure from a straight joint (the bone's axis along its parent's) instead of from the bind pose: for a joint whose bind pose is itself bent (the pole-grip wrist), so swing = the real bend and twist = the roll about the parent's axis</param>
        public static JointSpec Ball(string name, string bone, string parent, string axisTo, float swing, float twist, bool unbend = false) =>
            new JointSpec { kind = JointKind.Ball, name = name, bone = bone, parent = parent, axisTo = axisTo, swing = swing, twist = twist, unbend = unbend };
    }

    /// <summary>
    /// The per-rig range-of-motion table for the polish probe (<see cref="JointChecks"/>). One commented line per limit.
    /// Angles are degrees from the bind pose, not from an anatomical neutral: the skiers' bind pose is a ski crouch
    /// (spine ~30° forward, knees and elbows bent, pole grip), so a range reaches further one way than the other.
    /// </summary>
    public static class JointLimits
    {
        public static readonly string[] SkierSides = { "L", "R" };
        public static readonly string[] PipSides = { "Left", "Right" };

        /// <summary>skier_1 (kid, posed by SkierPoseRig + TwoBoneIK) and skier_2 (instructor, Animation Rigging + InstructorPosture): same skeleton, same human limits.</summary>
        public static readonly List<JointSpec> Skier = new List<JointSpec>
        {
            // knee: flexes one way only (the bind crouch's forward bend); a child's knee flexes to ~140°, hyper-extends a few degrees
            JointSpec.Hinge("knee.{0}", "leg.{0}", "shin.{0}", "shin.{0}_end", 145f, 5f),
            // elbow: one way only; active flexion ~145°, 160° passive (soft tissue closing on a child's arm), a few degrees of hyper-extension
            JointSpec.Hinge("elbow.{0}", "hand.{0}", "hand_2.{0}", "fingers.{0}", 160f, 5f),
            // wrist (hand against the forearm), from a straight wrist (the bind pole grip is bent 47°): ~80° flexion / 70° extension plus deviation = 85° bend; the hand rolls ±90° about the forearm (the model has no separate hand bone: forearm roll is part of it)
            JointSpec.Ball("wrist.{0}", "fingers.{0}", "hand_2.{0}", "fingers.{0}_end", 85f, 90f, unbend: true),
            // shoulder girdle (H.X against the chest, Body_2): shrug ~40° up, protraction ~25°; little roll
            JointSpec.Ball("shoulder.{0}", "H.{0}", "Body_2", "hand.{0}", 40f, 30f),
            // upper arm (hand.X against the girdle): flexion / abduction up to ~170° from the pole-grip bind, humeral roll about ±100°
            JointSpec.Ball("arm.{0}", "hand.{0}", "H.{0}", "hand_2.{0}", 170f, 100f),
            // hip (leg.X against the hips): flexion to ~135° with abduction, thigh roll about ±80° (chibi legs)
            JointSpec.Ball("hip.{0}", "leg.{0}", "Bone.002", "shin.{0}", 135f, 80f),   // from an upright bind: sitting on the snow folds the thigh right up
            // head against the chest (Body_2, torso axis): nod down 50° / look up 55°, turn 75° each way, tilt 35°
            JointSpec.Euler("head", "head", "Body_2", new Vector3(-55f, -75f, -35f), new Vector3(50f, 75f, 35f), "Body", "head"),
            // spine (Body against the hips, one bone for the whole torso): bend back 45° / forward 50° from the crouch bind, twist 50° each way, side bend 35°
            JointSpec.Euler("spine", "Body", "Bone.002", new Vector3(-45f, -50f, -35f), new Vector3(50f, 50f, 35f), "Bone.002", "head"),
        };

        /// <summary>Pip (penguin, 33-bone quadruped rig, posed by PipRig). Angles are mirror-normalised (right-hand side): roll + = flipper up, yaw + = tip back.</summary>
        public static readonly List<JointSpec> Pip = new List<JointSpec>
        {
            // flipper at the shoulder: hangs 100° down to 70° above the T-pose it binds in; swings 45° either way; rolls about its own axis ±40°
            JointSpec.Euler("flipper.{0}", "{0}Shoulder", null, new Vector3(-40f, -45f, -100f), new Vector3(40f, 45f, 70f), mirror: true),
            // forearm part of the flipper: bends up to 100° (waving), almost no other motion
            JointSpec.Euler("fore.{0}", "{0}ForeArm", null, new Vector3(-30f, -30f, -20f), new Vector3(30f, 30f, 100f), mirror: true),
            // head on the neck: nods ±45°, turns 60° each way, tilts 35°
            JointSpec.Euler("head", "Head", null, new Vector3(-45f, -60f, -35f), new Vector3(45f, 60f, 35f)),
            // body lean at Spine1: back 25° / forward 35°, twist 30°, side lean 25°
            JointSpec.Euler("spine", "Spine1", null, new Vector3(-25f, -30f, -25f), new Vector3(35f, 30f, 25f)),
            // hind foot: toes up 50° (pitch −) / down 30°, little sideways
            JointSpec.Euler("foot.{0}", "{0}HindFoot", null, new Vector3(-50f, -25f, -20f), new Vector3(30f, 25f, 20f), mirror: true),
            // tail root: wags 45° each way, lifts / drops 30°
            JointSpec.Euler("tail", "Tail1", null, new Vector3(-30f, -45f, -20f), new Vector3(30f, 45f, 20f)),
        };
    }
}
