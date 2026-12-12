using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// One frame of Pip's body language, in degrees, relative to <see cref="Relaxed"/>. Flipper "raise" lifts the flipper
    /// out and up at the shoulder (both sides positive = up), "fore" bends the forearm up (waving), "swing" brings it
    /// forward. Head: pitch + = nod down, yaw + = turn to Pip's right, roll + = tilt. Body (Spine1) leans the same way.
    /// Foot pitch + = toes up. Tail yaw = wag.
    /// </summary>
    public struct PipPose
    {
        public float flipL, flipR, foreL, foreR, swingL, swingR;
        public float headPitch, headYaw, headRoll, bodyPitch, bodyRoll;
        public float footL, footR, tail;

        public static PipPose Relaxed => default;
    }

    /// <summary>
    /// Drives Pip's bones from a <see cref="PipPose"/> (no animation clips). Writers (PipIdle, PipMascot moves) set
    /// <see cref="Pose"/> in Update / coroutines; LateUpdate applies it from the rest pose and resets it to Relaxed, so a
    /// frame nobody writes is the relaxed stance and nothing drifts. Each delta is a rotation about a Pip-space axis
    /// at the bone's own pivot (works whatever the imported bone axes are), carried along by parent bones.
    /// Bones by name: the rigged model (LeftShoulder / LeftForeArm / Head / Spine1 / LeftHindFoot / Tail1, "Left" =
    /// Pip's left = −X) or the primitive Pip (FlipperL / FlipperR / Head).
    /// </summary>
    public class PipRig : MonoBehaviour
    {
        /// <summary>Shoulder raise (degrees from the bind pose) for the relaxed stance: the model's bind flippers stick out.</summary>
        public float relaxedFlipper;

        public PipPose Pose;

        class Bone
        {
            public Transform t;
            public Quaternion restLocal, restRoot;     // rest rotation: local, and relative to Pip's root
            public float side;                         // −1 = Pip's left (−X), +1 = right
            public void Apply(Quaternion rootDelta) =>
                t.localRotation = restLocal * (Quaternion.Inverse(restRoot) * rootDelta * restRoot);
            public void Reset() => t.localRotation = restLocal;
        }

        Bone shoulderL, shoulderR, foreL, foreR, head, spine, footL, footR, tail;
        bool ready;

        public bool IsModel { get; private set; }

        void Awake() => Init();

        public void Init()
        {
            if (ready) return;
            ready = true;
            IsModel = InstructorArmIK.FindDeep(transform, "LeftShoulder") != null;
            shoulderL = Find(IsModel ? "LeftShoulder" : "FlipperL");
            shoulderR = Find(IsModel ? "RightShoulder" : "FlipperR");
            foreL = Find("LeftForeArm");
            foreR = Find("RightForeArm");
            head = Find("Head");
            spine = Find("Spine1");
            footL = Find("LeftHindFoot");
            footR = Find("RightHindFoot");
            tail = Find("Tail1");
            Pose = PipPose.Relaxed;
        }

        Bone Find(string name)
        {
            var t = InstructorArmIK.FindDeep(transform, name);
            if (t == null) return null;
            var local = transform.InverseTransformPoint(t.position);
            return new Bone
            {
                t = t, restLocal = t.localRotation,
                restRoot = Quaternion.Inverse(transform.rotation) * t.rotation,
                side = local.x < 0 ? -1f : 1f,
            };
        }

        /// <summary>True if the named part exists (tests, and moves that only make sense on the model).</summary>
        public bool Has(string part) => part switch
        {
            "flippers" => shoulderL != null && shoulderR != null,
            "head" => head != null,
            "feet" => footL != null && footR != null,
            _ => false,
        };

        void LateUpdate()
        {
            var p = Pose;
            Flipper(shoulderL, relaxedFlipper + p.flipL, p.swingL);
            Flipper(shoulderR, relaxedFlipper + p.flipR, p.swingR);
            Flipper(foreL, p.foreL, 0);
            Flipper(foreR, p.foreR, 0);
            head?.Apply(Quaternion.Euler(p.headPitch, p.headYaw, -p.headRoll));
            spine?.Apply(Quaternion.Euler(p.bodyPitch, 0, -p.bodyRoll));
            footL?.Apply(Quaternion.Euler(-p.footL, 0, 0));
            footR?.Apply(Quaternion.Euler(-p.footR, 0, 0));
            tail?.Apply(Quaternion.Euler(0, p.tail, 0));
            Pose = PipPose.Relaxed;
        }

        // raise = about Pip's forward axis, outward-up on either side; swing = about up, tip forward
        static void Flipper(Bone b, float raise, float swing)
        {
            if (b == null) return;
            b.Apply(Quaternion.AngleAxis(-b.side * swing, Vector3.up) * Quaternion.AngleAxis(b.side * raise, Vector3.forward));
        }

        /// <summary>Back to the rest pose (bones only).</summary>
        public void ResetBones()
        {
            foreach (var b in new[] { shoulderL, shoulderR, foreL, foreR, head, spine, footL, footR, tail }) b?.Reset();
        }
    }
}
