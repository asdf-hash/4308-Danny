using System;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// How thick a character is, so posed hands stay outside it: the torso is an upright elliptic column hanging on the
    /// spine bone, the head (with helmet and goggles) an ellipsoid on the head bone. Metres at scale 1, axes as the
    /// character stands (x right, y up, z forward), measured from the models with <c>BodyMeasure</c> (editor): a new
    /// or re-proportioned model needs new numbers. The arms are short and the jackets puffy, so a hand target taken
    /// from an old pose easily lies inside the belly. Pure.
    /// </summary>
    public class BodyShape
    {
        /// <summary>Column: half width and half depth, z of its middle, and its bottom / top, from the spine bone's pivot.</summary>
        public float width, depth, middle, bottom, top;
        /// <summary>Head: centre from the head bone's pivot, half sizes.</summary>
        public Vector3 headAt, headSize;
        /// <summary>Half thickness of a thigh in its snow pants, hip to knee (less for the instructor: his hands may rest in the cloth).</summary>
        public float thigh;
        /// <summary>Half thickness of the mitt and cuff that has to stay outside.</summary>
        public float mitt;

        public static readonly BodyShape Kid = new BodyShape
        {
            width = 0.205f, depth = 0.165f, middle = 0.03f, bottom = -0.09f, top = 0.46f,
            headAt = new Vector3(0, 0.24f, 0f), headSize = new Vector3(0.26f, 0.29f, 0.28f), mitt = 0.085f, thigh = 0.135f,
        };
        public static readonly BodyShape Coach = new BodyShape
        {
            width = 0.185f, depth = 0.125f, middle = 0.005f, bottom = -0.07f, top = 0.5f,
            headAt = new Vector3(0, 0.17f, 0f), headSize = new Vector3(0.165f, 0.18f, 0.175f), mitt = 0.08f, thigh = 0.075f,
        };

        /// <summary>
        /// Moves a wrist out of the torso column, straight away from its middle. <paramref name="p"/> is measured from
        /// the spine bone's pivot in the spine's own turned frame. Fades in over the column's ends, so a hand
        /// that comes up from below or down from above is never pushed all at once.
        /// </summary>
        public Vector3 OutOfTorso(Vector3 p)
        {
            float inside = Mathf.InverseLerp(bottom - mitt - 0.05f, bottom, p.y) * Mathf.InverseLerp(top + mitt + 0.05f, top, p.y);
            if (inside <= 0f) return p;
            float nx = p.x / (width + mitt), nz = (p.z - middle) / (depth + mitt);
            float n = Mathf.Sqrt(nx * nx + nz * nz);
            if (n >= 1f || n < 1e-4f) return p;
            float k = Mathf.Lerp(1f, 1f / n, inside);
            return new Vector3(p.x * k, p.y, middle + (p.z - middle) * k);
        }

        /// <summary>A wrist moved off a thigh (hip joint <paramref name="a"/>, knee <paramref name="b"/>; any one space, scale 1).</summary>
        public Vector3 OffThigh(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            Vector3 on = a + d * Mathf.Clamp01(Vector3.Dot(p - a, d) / Mathf.Max(1e-6f, d.sqrMagnitude));
            float r = thigh + mitt, have = Vector3.Distance(p, on);
            return have >= r || have < 1e-4f ? p : on + (p - on) * (r / have);
        }

        /// <summary>Same for the head: <paramref name="p"/> from the head bone's pivot in the head's turned frame.</summary>
        public Vector3 OutOfHead(Vector3 p)
        {
            Vector3 r = headSize + Vector3.one * mitt, d = p - headAt;
            float n = new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).magnitude;
            return n >= 1f || n < 1e-4f ? p : headAt + d / n;
        }

        /// <summary>Runs one of the pushes above on a world point, in the space of a bone as it is turned now (<paramref name="rest"/> = its rotation at rest in the character's space, <paramref name="s"/> = the character's scale).</summary>
        public static Vector3 Out(Vector3 goal, Transform bone, Quaternion rest, float s, Func<Vector3, Vector3> push)
        {
            Quaternion frame = bone.rotation * Quaternion.Inverse(rest);   // the character's axes, turned with the bone
            return bone.position + frame * (push(Quaternion.Inverse(frame) * (goal - bone.position) / s) * s);
        }
    }
}
