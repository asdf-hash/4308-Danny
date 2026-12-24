using System;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// The chairlift cable loop as a pure path (unit-tested). Seen from above: the up line runs along +Z at
    /// <see cref="upX"/>, the down line comes back at <see cref="downX"/>, joined behind the loading area by a
    /// half circle around the bull wheel (centre between the lines, at <see cref="wheelZ"/>). The cable is flat at
    /// <see cref="cableY"/> through the loading area up to <see cref="flatEndZ"/>, then climbs at
    /// <see cref="climbDeg"/> for <see cref="climbLength"/> m; a straight piece crosses over at the top (far away,
    /// in the fog). Distance s = 0 where the up line leaves the wheel; it grows in the riding direction.
    /// </summary>
    [Serializable]
    public class LiftPath
    {
        public float upX = 0f;
        public float downX = -4.2f;   // 4.2 m apart: the ×1.5 chairs clear the tower poles and the bull wheel support
        public float wheelZ = -9f;
        public float flatEndZ = 4f;
        public float cableY = 3.06f;
        public float climbDeg = 18f;
        public float climbLength = 140f;

        public float WheelRadius => Mathf.Abs(upX - downX) * 0.5f;
        public Vector3 WheelCentre => new Vector3((upX + downX) * 0.5f, cableY, wheelZ);
        float Flat => flatEndZ - wheelZ;
        float Across => Mathf.Abs(upX - downX);
        float Arc => Mathf.PI * WheelRadius;
        Vector3 ClimbDir => new Vector3(0, Mathf.Sin(climbDeg * Mathf.Deg2Rad), Mathf.Cos(climbDeg * Mathf.Deg2Rad));

        public float Length => 2f * Flat + 2f * climbLength + Across + Arc;

        /// <summary>Cable height above the up line at world z (flat, then climbing).</summary>
        public float CableHeightAt(float z) => z <= flatEndZ ? cableY : cableY + (z - flatEndZ) * Mathf.Tan(climbDeg * Mathf.Deg2Rad);

        /// <summary>Distance along the up line where the cable is above world z (loading area only).</summary>
        public float SAtUpZ(float z) => z - wheelZ;

        /// <summary>Distance s along the up line where the cable is above world z (flat loading area, then the climb).</summary>
        public float SAtZ(float z) => z <= flatEndZ ? z - wheelZ : Flat + (z - flatEndZ) / Mathf.Cos(climbDeg * Mathf.Deg2Rad);

        public float Wrap(float s)
        {
            float l = Length;
            s %= l;
            return s < 0 ? s + l : s;
        }

        /// <summary>Point on the cable at distance s (wrapped).</summary>
        public Vector3 Point(float s)
        {
            s = Wrap(s);
            Vector3 upStart = new Vector3(upX, cableY, wheelZ), upFlatEnd = new Vector3(upX, cableY, flatEndZ);
            Vector3 upTop = upFlatEnd + ClimbDir * climbLength;
            Vector3 downTop = new Vector3(downX, upTop.y, upTop.z), downFlatEnd = new Vector3(downX, cableY, flatEndZ);
            if (s < Flat) return upStart + Vector3.forward * s;
            s -= Flat;
            if (s < climbLength) return upFlatEnd + ClimbDir * s;
            s -= climbLength;
            if (s < Across) return Vector3.Lerp(upTop, downTop, s / Across);
            s -= Across;
            if (s < climbLength) return downTop - ClimbDir * s;
            s -= climbLength;
            if (s < Flat) return downFlatEnd + Vector3.back * s;
            s -= Flat;
            // half circle behind the wheel, from the down line round to the up line
            float a = s / WheelRadius;   // 0..π
            float side = Mathf.Sign(upX - downX);
            float ang = Mathf.PI + a;
            Vector3 c = WheelCentre;
            return new Vector3(c.x + Mathf.Cos(ang) * WheelRadius * side, cableY, c.z + Mathf.Sin(ang) * WheelRadius);
        }

        /// <summary>Riding direction at distance s (unit, from a small step along the path).</summary>
        public Vector3 Tangent(float s)
        {
            Vector3 d = Point(s + 0.05f) - Point(s - 0.05f);
            return d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.forward;
        }

        /// <summary>Facing of a chair at s: yaw of the horizontal riding direction (the chair hangs level).</summary>
        public float Yaw(float s)
        {
            Vector3 t = Tangent(s);
            t.y = 0;
            return t.sqrMagnitude > 1e-8f ? Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg : 0f;
        }
    }
}
