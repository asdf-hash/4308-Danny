using UnityEngine;

namespace SkiSafe
{
    /// <summary>Pip's idle bob and gentle flipper flap; pauses while a PipMascot reaction runs (so Cheer/Sad poses are not overwritten).</summary>
    public class PipIdle : MonoBehaviour
    {
        public float baseY;
        PipMascot mascot;
        Transform flipL, flipR;

        void Start()
        {
            mascot = GetComponent<PipMascot>();
            flipL = InstructorArmIK.FindDeep(transform, "FlipperL");
            flipR = InstructorArmIK.FindDeep(transform, "FlipperR");
        }

        /// <summary>Call after moving Pip so the bob starts from the new ground height.</summary>
        public void Rebase() => baseY = transform.position.y;

        void Update()
        {
            if (mascot != null && mascot.Current != PipMascot.Mood.Idle) return;
            float t = Time.time;
            var p = transform.position;
            transform.position = new Vector3(p.x, baseY + Mathf.Abs(Mathf.Sin(t * 3f)) * 0.08f * transform.localScale.y, p.z);
            // both flippers down at the sides with a small, gentle flap (no raised-arm pose)
            float flap = 14f + Mathf.Sin(t * 4f) * 6f;
            if (flipR != null) flipR.localRotation = Quaternion.Euler(0, 0, flap);
            if (flipL != null) flipL.localRotation = Quaternion.Euler(0, 0, -flap);
        }
    }
}
