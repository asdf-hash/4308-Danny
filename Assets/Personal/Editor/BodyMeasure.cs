using System.Collections.Generic;
using System.Linq;
using System.Text;
using SkiSafe;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Prints the characters' measurements (character space, scale 1, rest pose): joints and how thick each part is. Batch: -executeMethod BodyMeasure.Batch</summary>
public static class BodyMeasure
{
    public static void Batch()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        foreach (var path in new[] { KidModels.Boy, KidModels.Girl, KidModels.Coach })
        {
            var go = Object.Instantiate(Resources.Load<GameObject>(path));
            var root = go.transform;
            Vector3 L(Vector3 w) => root.InverseTransformPoint(w);
            var sb = new StringBuilder("[SkiSafe] measure " + path + "\n");
            foreach (var n in new[] { "Bone.002", "Body", "Body_2", "neck", "head", "H.R", "hand.R", "hand_2.R", "fingers.R", "leg.R", "shin.R", "shin.R_end", "foot.R", "ik.R" })
            {
                var t = InstructorArmIK.FindDeep(root, n);
                if (t != null) sb.AppendLine("  " + n + " " + L(t.position).ToString("F3") + (t.childCount > 0 ? " child " + L(t.GetChild(0).position).ToString("F3") : "") + " parent " + t.parent.name);
            }
            var pts = new Dictionary<string, List<Vector3>>();
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var m = new Mesh(); smr.BakeMesh(m, true);
                var v = m.vertices; var w = smr.sharedMesh.boneWeights; var b = smr.bones;
                sb.AppendLine("  mesh " + smr.name + " verts " + v.Length + " readable " + smr.sharedMesh.isReadable);
                for (int i = 0; i < v.Length; i++)
                {
                    string key = b[w[i].boneIndex0].name;
                    if (!pts.TryGetValue(key, out var l)) pts[key] = l = new List<Vector3>();
                    l.Add(L(smr.transform.localToWorldMatrix.MultiplyPoint3x4(v[i])));
                }
            }
            foreach (var kv in pts.OrderBy(k => k.Key))
            {
                var p = kv.Value;
                sb.AppendLine("  part " + kv.Key + " n=" + p.Count + " min " + new Vector3(p.Min(q => q.x), p.Min(q => q.y), p.Min(q => q.z)).ToString("F3") + " max " + new Vector3(p.Max(q => q.x), p.Max(q => q.y), p.Max(q => q.z)).ToString("F3"));
            }
            var torso = pts.Where(k => !k.Key.StartsWith("hand") && !k.Key.StartsWith("fing") && !k.Key.StartsWith("leg") && !k.Key.StartsWith("shin") && !k.Key.StartsWith("foot") && !k.Key.StartsWith("ik") && !k.Key.StartsWith("head")).SelectMany(k => k.Value).ToList();
            for (float y = 0.4f; y < 1.3f; y += 0.05f)
            {
                var s = torso.Where(q => Mathf.Abs(q.y - y) < 0.03f).ToList();
                if (s.Count > 0) sb.AppendLine($"  torso y {y:F2} halfW {s.Max(q => Mathf.Abs(q.x)):F3} z {s.Min(q => q.z):F3}..{s.Max(q => q.z):F3}");
            }
            foreach (var (part, a, b2) in new[] { ("hand.R", "hand.R", "hand_2.R"), ("hand_2.R", "hand_2.R", "fingers.R"), ("leg.R", "leg.R", "shin.R"), ("shin.R", "shin.R", "shin.R_end") })
            {
                Vector3 A = L(InstructorArmIK.FindDeep(root, a).position), B = L(InstructorArmIK.FindDeep(root, b2).position), d = B - A;
                if (!pts.TryGetValue(part, out var ps)) continue;
                sb.Append("  radius " + part + " len " + d.magnitude.ToString("F3") + ":");
                for (int k = -1; k < 6; k++)
                {
                    var s = ps.Where(q => { float t = Vector3.Dot(q - A, d) / d.sqrMagnitude; return t >= k * 0.2f && t < (k + 1) * 0.2f; }).Select(q => Vector3.Cross(q - A, d.normalized).magnitude).ToList();
                    sb.Append(s.Count > 0 ? " " + s.Average().ToString("F3") + "/" + s.Max().ToString("F3") : " -");
                }
                sb.AppendLine();
            }
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) sb.AppendLine("  worn " + r.name + " " + L(r.bounds.min).ToString("F3") + " .. " + L(r.bounds.max).ToString("F3"));
            Debug.Log(sb.ToString());
            Object.DestroyImmediate(go);
        }
    }
}
