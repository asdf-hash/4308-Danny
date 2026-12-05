using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Analytic two-bone IK on plain transforms (same maths as Animation Rigging's TwoBoneIK solver), for the kid
    /// skier's pose rig, which runs in LateUpdate without an Animator graph. Bends the mid joint so the tip reaches
    /// the target, then swings the chain so the mid joint points at the hint. Keep the hint well off the limb line,
    /// or the joint can flip.
    /// </summary>
    public static class TwoBoneIK
    {
        const float Eps = 1e-8f;

        public static void Solve(Transform root, Transform mid, Transform tip, Vector3 target, Vector3 hint, float weight = 1f)
        {
            if (weight <= 0f) return;
            Vector3 a = root.position, b = mid.position, c = tip.position;
            Vector3 t = Vector3.Lerp(c, target, Mathf.Clamp01(weight));
            Vector3 ab = b - a, bc = c - b, ac = c - a, at = t - a;
            float abLen = ab.magnitude, bcLen = bc.magnitude;
            if (abLen < 1e-6f || bcLen < 1e-6f) return;

            float oldAngle = TriangleAngle(ac.magnitude, abLen, bcLen);
            float newAngle = TriangleAngle(at.magnitude, abLen, bcLen);
            Vector3 axis = Vector3.Cross(ab, bc);
            if (axis.sqrMagnitude < Eps) axis = Vector3.Cross(hint - a, bc);
            if (axis.sqrMagnitude < Eps) axis = Vector3.Cross(at, bc);
            if (axis.sqrMagnitude < Eps) axis = Vector3.up;
            axis.Normalize();
            float half = 0.5f * (oldAngle - newAngle);
            float s = Mathf.Sin(half);
            var bend = new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(half));
            mid.rotation = bend * mid.rotation;

            ac = tip.position - a;
            root.rotation = Quaternion.FromToRotation(ac, at) * root.rotation;

            // swing around the root→target line so the mid joint faces the hint
            ac = tip.position - a;
            float acSq = ac.sqrMagnitude;
            if (acSq <= 0f) return;
            Vector3 acN = ac / Mathf.Sqrt(acSq);
            ab = mid.position - a;
            Vector3 ah = hint - a;
            Vector3 abProj = ab - acN * Vector3.Dot(ab, acN);
            Vector3 ahProj = ah - acN * Vector3.Dot(ah, acN);
            float reach = abLen + bcLen;
            if (abProj.sqrMagnitude > reach * reach * 0.001f && ahProj.sqrMagnitude > 1e-10f)
            {
                // twist about the root→target line by the signed angle, scaled by the weight: FromToRotation picks an
                // arbitrary axis near 180° (the joint flipped), and an unweighted twist made the limb jump the moment
                // the weight left 0
                float angle = Vector3.SignedAngle(abProj, ahProj, acN) * Mathf.Clamp01(weight);
                root.rotation = Quaternion.AngleAxis(angle, acN) * root.rotation;
            }
        }

        /// <summary>Angle at the joint between sides b and c of a triangle with opposite side a.</summary>
        public static float TriangleAngle(float a, float b, float c)
        {
            float cos = Mathf.Clamp((b * b + c * c - a * a) / (b * c) / 2f, -1f, 1f);
            return Mathf.Acos(cos);
        }
    }
}
