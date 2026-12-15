using NUnit.Framework;
using SkiSafe.EditorTools;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>The rigged penguin prefab (PipModelBuilder): bones, weights, size, toon material.</summary>
    public class PipModelTests
    {
        static GameObject Prefab()
        {
            var p = Resources.Load<GameObject>(PipBuilder.PrefabResource);
            Assert.IsNotNull(p, "Resources/" + PipBuilder.PrefabResource + " missing: run Ski Safe > Rebuild Pip Model");
            return p;
        }

        static SkinnedMeshRenderer Smr() => Prefab().GetComponentInChildren<SkinnedMeshRenderer>();

        [Test]
        public void Prefab_HasTheBonesPipRigDrives()
        {
            var smr = Smr();
            Assert.IsNotNull(smr);
            Assert.IsNotNull(smr.sharedMesh);
            foreach (var name in PipModelBuilder.Required)
                Assert.IsNotNull(InstructorArmIK.FindDeep(Prefab().transform, name), "bone " + name);
            Assert.AreEqual(smr.bones.Length, smr.sharedMesh.bindposes.Length);
            foreach (var b in smr.bones) Assert.IsNotNull(b);
            Assert.IsNull(Prefab().GetComponentInChildren<Animator>(true), "no Animator: PipRig poses the bones");
        }

        [Test]
        public void Flippers_AreOnTheirOwnSides()
        {
            var t = Prefab().transform;
            float l = InstructorArmIK.FindDeep(t, "LeftShoulder").position.x, r = InstructorArmIK.FindDeep(t, "RightShoulder").position.x;
            Assert.Less(l, 0f, "Pip's left (−X, facing +Z)");
            Assert.Greater(r, 0f);
            Assert.Greater(InstructorArmIK.FindDeep(t, "Jaw").position.z, InstructorArmIK.FindDeep(t, "Head").position.z - 0.001f, "faces +Z");
        }

        [Test]
        public void Weights_SumToOne_AndEveryDrivenBoneHasVertices()
        {
            var smr = Smr();
            var w = smr.sharedMesh.GetAllBoneWeights();
            var per = smr.sharedMesh.GetBonesPerVertex();
            Assert.AreEqual(smr.sharedMesh.vertexCount, per.Length);
            var sum = new float[per.Length];
            var heavy = new int[smr.bones.Length];
            int k = 0;
            for (int v = 0; v < per.Length; v++)
            {
                float best = 0; int bestBone = 0;
                for (int j = 0; j < per[v]; j++, k++)
                {
                    sum[v] += w[k].weight;
                    if (w[k].weight > best) { best = w[k].weight; bestBone = w[k].boneIndex; }
                }
                Assert.That(sum[v], Is.EqualTo(1f).Within(2e-3f), "vertex " + v);
                if (best > 0.5f) heavy[bestBone]++;
            }
            foreach (var name in new[] { "Head", "LeftShoulder", "LeftForeArm", "RightShoulder", "RightForeArm", "LeftHindFoot", "RightHindFoot" })
            {
                int idx = System.Array.FindIndex(smr.bones, b => b.name == name);
                Assert.GreaterOrEqual(idx, 0, name);
                Assert.Greater(heavy[idx] + CountAbove(w, per, idx, 0.2f), 5, name + " drives too few vertices");
            }
        }

        static int CountAbove(Unity.Collections.NativeArray<BoneWeight1> w, Unity.Collections.NativeArray<byte> per, int bone, float min)
        {
            int n = 0, k = 0;
            for (int v = 0; v < per.Length; v++)
                for (int j = 0; j < per[v]; j++, k++) if (w[k].boneIndex == bone && w[k].weight >= min) { n++; break; }
            return n;
        }

        [Test]
        public void Size_MatchesOldPip()
        {
            var smr = Smr();
            var m = new Mesh();
            smr.BakeMesh(m, false);
            var l2w = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            var b = new Bounds(l2w.MultiplyPoint3x4(m.vertices[0]), Vector3.zero);
            foreach (var p in m.vertices) b.Encapsulate(l2w.MultiplyPoint3x4(p));
            Object.DestroyImmediate(m);
            Assert.That(b.size.y, Is.EqualTo(PipBuilder.ModelHeight).Within(0.05f));
            Assert.That(b.min.y, Is.EqualTo(0f).Within(0.03f));
            Assert.That(Mathf.Abs(b.center.x), Is.LessThan(0.15f));
        }

        [Test]
        public void Material_IsToon()
        {
            var mat = Smr().sharedMaterial;
            Assert.IsNotNull(mat);
            Assert.AreEqual("SkiSafe/Pip Toon", mat.shader.name);
            Assert.IsNotNull(mat.GetTexture("_BaseMap"));
        }

        [Test]
        public void Beak_IsOnTheFront_PlusZ()
        {
            // the orange beak (texture) must stick out toward +Z: the camera-facing code assumes the model faces +Z
            var smr = Smr();
            var m = new Mesh();
            smr.BakeMesh(m, false);
            var tex = new Texture2D(2, 2);
            tex.LoadImage(System.IO.File.ReadAllBytes("Assets/Imported/Models/Penguin/pip_diffuse.png"));
            var l2w = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            var v = m.vertices; var uv = m.uv;
            float sum = 0; int n = 0;
            for (int i = 0; i < v.Length; i++)
            {
                var p = l2w.MultiplyPoint3x4(v[i]);
                if (p.y < 0.7f) continue;                          // feet are orange too
                var c = tex.GetPixelBilinear(uv[i].x, uv[i].y);
                if (c.r > 0.7f && c.g > 0.3f && c.g < 0.75f && c.b < 0.35f) { sum += p.z; n++; }
            }
            Object.DestroyImmediate(m); Object.DestroyImmediate(tex);
            Assert.Greater(n, 10, "beak vertices found");
            Assert.Greater(sum / n, 0.15f, "beak is ahead of the body (+Z)");
        }

        [Test]
        public void Build_GivesPipWithMascotAndRig()
        {
            var pip = PipBuilder.Build(null);
            try
            {
                Assert.IsNotNull(pip.GetComponent<PipMascot>());
                var rig = pip.GetComponent<PipRig>();
                Assert.IsNotNull(rig);
                rig.Init();                                   // edit mode: no Awake
                Assert.IsTrue(rig.IsModel);
                Assert.IsTrue(rig.Has("flippers") && rig.Has("head") && rig.Has("feet"));
            }
            finally { Object.DestroyImmediate(pip.gameObject); }
        }
    }
}
