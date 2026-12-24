using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Fits the helmet and goggles to a kid's head. Used by the character builder (the gear every lesson after Gear Up
    /// wears) and by Gear Up's dressing, so the two fit alike. All bounds are in <c>space</c> = the character's root.
    /// </summary>
    public static class KidGear
    {
        public static Bounds LocalBounds(Transform t, Transform space)
        {
            bool ok = false; var b = new Bounds();
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = new Vector3((i & 1) == 0 ? mb.min.x : mb.max.x, (i & 2) == 0 ? mb.min.y : mb.max.y, (i & 4) == 0 ? mb.min.z : mb.max.z);
                    var p = space.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!ok) { b = new Bounds(p, Vector3.zero); ok = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        /// <summary>Bounds of one of the character's skinned parts as posed now; false when it has none of that name.</summary>
        public static bool PartBounds(Transform root, string name, out Bounds b)
        {
            bool ok = false; b = new Bounds();
            var baked = new Mesh();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.name != name) continue;
                smr.BakeMesh(baked, true);
                foreach (var v in baked.vertices)
                {
                    var p = root.InverseTransformPoint(smr.transform.TransformPoint(v));
                    if (!ok) { b = new Bounds(p, Vector3.zero); ok = true; } else b.Encapsulate(p);
                }
            }
            Free(baked);
            return ok;
        }

        /// <summary>A little wider than the head, its top just clear of it (the helmet model faces +z).</summary>
        public static void FitHelmet(Transform model, Bounds head, Transform space)
        {
            model.localScale *= (head.size.x + 0.08f) / Mathf.Max(0.01f, LocalBounds(model, space).size.x);
            var mb = LocalBounds(model, space);
            var to = new Vector3(head.center.x - mb.center.x, head.max.y + 0.05f - mb.max.y, head.center.z - mb.center.z - 0.01f);
            model.position += space.TransformVector(to);
        }

        /// <summary>Goggles drawn this much bigger than the face is wide (cartoon look).</summary>
        public const float GoggleSize = 1.2f;

        /// <summary>As wide as the face, over the eyes, the lens just in front of it.</summary>
        public static void FitGoggles(Transform model, Bounds head, Bounds face, Transform space)
        {
            model.localScale *= head.size.x * 1.02f * GoggleSize / Mathf.Max(0.01f, LocalBounds(model, space).size.x);
            var gb = LocalBounds(model, space);
            var to = new Vector3(-gb.center.x, face.center.y + face.size.y * 0.12f - gb.center.y, face.max.z + 0.048f - gb.max.z);   // clear of the fringe
            model.position += space.TransformVector(to);
            // the straps were made to measure round the head and helmet: left the old size, or they float behind
            foreach (Transform part in model)
                if (part.name.StartsWith("Strap")) part.localScale /= GoggleSize;
        }

        /// <summary>A copy of a hair mesh with everything inside the helmet pulled in, so none of it pokes through.</summary>
        public static Mesh Tuck(SkinnedMeshRenderer smr, Bounds shell, Transform root)
        {
            var mesh = smr.sharedMesh;
            var tucked = Object.Instantiate(mesh);
            tucked.name = mesh.name + " tucked";
            var v = tucked.vertices;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var posed = baked.vertices;
            Vector3 c = new Vector3(shell.center.x, shell.min.y + shell.size.y * 0.3f, shell.center.z);
            Vector3 r = new Vector3(shell.extents.x * 0.9f, (shell.max.y - c.y) * 0.9f, shell.extents.z * 0.9f);
            // the hair rides on the head bone alone, so one matrix takes a world point back into the mesh
            int bone = mesh.boneWeights[0].boneIndex0;
            var toMesh = (smr.bones[bone].localToWorldMatrix * mesh.bindposes[bone]).inverse;
            for (int i = 0; i < v.Length; i++)
            {
                var p = root.InverseTransformPoint(smr.transform.TransformPoint(posed[i]));
                if (p.y < c.y - 0.04f) continue;   // below the helmet's edge it hangs free
                Vector3 d = p - c;
                float k = new Vector3(d.x / r.x, Mathf.Max(0, d.y) / r.y, d.z / r.z).magnitude;
                if (k > 1f) v[i] = toMesh.MultiplyPoint3x4(root.TransformPoint(c + d / k));
            }
            tucked.vertices = v;
            tucked.RecalculateBounds();
            Free(baked);
            return tucked;
        }

        static void Free(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
