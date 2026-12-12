using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SlopeSmart
{
    /// <summary>
    /// Makes gearing up visible on the fixed skier_1 model. The skier starts in a plain base layer and each
    /// correct item changes it: clothing recolours a body region, gear (helmet, goggles, neck warmer, poles,
    /// skis) appears as low-poly pieces. Also drives the drag highlight, fly-in + sparkle, head-shake and finale.
    ///
    /// skier_1 has one skinned mesh with material regions red (jacket), green (hat + pants), gray
    /// (gloves + boots), body (face), white (trim), blue_l (shins). The shared green/gray regions are split at
    /// runtime by the nearest bone (head / hands / feet) so each part can be coloured on its own.
    /// The model has no animation, so its rest pose is measured once and pieces are parented to the root.
    /// </summary>
    public class SkierOutfit : MonoBehaviour
    {
        enum Region { Jacket, Trim, Face, Shins, Hat, Pants, Gloves, Boots, Other }
        enum Part { Head, Neck, Chest, Hips, HandL, HandR, Feet, Carry }

        // plain base layer
        static readonly Color Thermal = new Color(0.84f, 0.86f, 0.9f);
        static readonly Color Leggings = new Color(0.6f, 0.63f, 0.7f);
        static readonly Color Sock = new Color(0.72f, 0.72f, 0.74f);
        static readonly Color Hair = new Color(0.36f, 0.24f, 0.15f);
        static readonly Color Glow = new Color(1f, 0.85f, 0.35f);

        Func<Color, Material> makeMat;
        Material sparkleMat;
        bool ready;

        SkinnedMeshRenderer body;
        Renderer skis;
        Mesh mesh;
        Material[] mats;
        readonly Dictionary<Region, int> sub = new Dictionary<Region, int>();
        readonly Dictionary<Region, Color> baseColor = new Dictionary<Region, Color>();
        readonly Dictionary<Part, Vector3> anchor = new Dictionary<Part, Vector3>(); // root-local
        Bounds hatB, faceB, neckB;   // root-local
        Vector3 neckPoint, neckAxis = Vector3.up;   // root-local: centre of the neck and its direction toward the head
        Color skin = new Color(0.95f, 0.72f, 0.58f);

        GameObject helmet, goggles, neckWarmer, poles, warmers, carriedSkis;
        Transform glowQuad;
        Material glowMat;
        ParticleSystem sparkle, confetti;
        Vector3 baseScale;

        // highlight state
        Region? hiRegion;
        Part? hiPart;
        float redFlash;
        Region? flashRegion;

        // values the game reads in AnimateDressSkier / UpdateCamera
        public float YawOffset { get; private set; }
        public float Hop { get; private set; }
        public Vector3 PushTarget { get; private set; }
        public float PushAmount { get; private set; }

        GameObject helmetModel, neckModel;
        Texture helmetShading, neckShading;

        public void SetNeckWarmerModel(GameObject model, Texture shading) { neckModel = model; neckShading = shading; }

        public void Setup(Func<Color, Material> materialFactory, Material sparkleMaterial, GameObject helmetModel = null, Texture helmetShading = null)
        {
            this.helmetModel = helmetModel;
            this.helmetShading = helmetShading;
            makeMat = materialFactory;
            sparkleMat = sparkleMaterial;
            baseScale = transform.localScale;
        }

        // ───────────────────────────── one-time measuring ─────────────────────────────

        bool EnsureReady()
        {
            if (ready) return true;
            if (!gameObject.activeInHierarchy) return false;
            foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (body == null || s.sharedMaterials.Length > body.sharedMaterials.Length) body = s;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.name.ToLower().Contains("ski") && r != body) skis = r;
            if (body == null || body.sharedMesh == null) return false;

            SplitRegions();
            MeasureAnchors();
            BuildPieces();
            BuildFx();
            ready = true;
            return true;
        }

        static Region RegionOf(string matName)
        {
            string n = matName.ToLower();
            if (n.StartsWith("red")) return Region.Jacket;
            if (n.StartsWith("white")) return Region.Trim;
            if (n.StartsWith("body")) return Region.Face;
            if (n.StartsWith("blue")) return Region.Shins;
            if (n.StartsWith("green")) return Region.Pants;   // split into Hat / Pants
            if (n.StartsWith("gray")) return Region.Boots;    // split into Gloves / Boots
            return Region.Other;
        }

        void SplitRegions()
        {
            mesh = Instantiate(body.sharedMesh);
            mesh.name = body.sharedMesh.name + " (outfit)";
            var verts = mesh.vertices;
            var src = body.sharedMaterials;

            // bone positions in mesh space from the bind poses
            Vector3 BonePos(string name)
            {
                var bones = body.bones;
                for (int i = 0; i < bones.Length; i++)
                    if (bones[i] != null && bones[i].name == name && i < mesh.bindposes.Length)
                        return mesh.bindposes[i].inverse.MultiplyPoint3x4(Vector3.zero);
                return new Vector3(float.NaN, 0, 0);
            }
            Vector3 head = BonePos("head"), handL = BonePos("hand.L"), handR = BonePos("hand.R");
            Vector3 footL = BonePos("foot.L"), footR = BonePos("foot.R");

            int Nearest(int[] tris, int t, params Vector3[] pts)
            {
                Vector3 c = (verts[tris[t]] + verts[tris[t + 1]] + verts[tris[t + 2]]) / 3f;
                int best = 0; float bd = float.MaxValue;
                for (int i = 0; i < pts.Length; i++)
                {
                    if (float.IsNaN(pts[i].x)) continue;
                    float d = (c - pts[i]).sqrMagnitude;
                    if (d < bd) { bd = d; best = i; }
                }
                return best;
            }

            // Height of every vertex in the skier's own space (measured rest pose, y up). Green is split by
            // height: above the bottom of the face = hat, the rest = pants.
            var baked = new Mesh();
            body.BakeMesh(baked, true);
            var bv = baked.vertices;
            var bt = body.transform;
            var h = new float[bv.Length];
            for (int i = 0; i < bv.Length; i++) h[i] = transform.InverseTransformPoint(bt.TransformPoint(bv[i])).y;
            Destroy(baked);
            float neck = float.MaxValue;
            for (int s = 0; s < mesh.subMeshCount && s < src.Length; s++)
                if (src[s].name.ToLower().StartsWith("body"))
                    foreach (int i in mesh.GetTriangles(s)) neck = Mathf.Min(neck, h[i]);
            if (neck == float.MaxValue) { neck = float.MinValue; foreach (var y in h) neck = Mathf.Max(neck, y); neck -= 0.3f; }
            bool AboveNeck(int[] tris, int t) => (h[tris[t]] + h[tris[t + 1]] + h[tris[t + 2]]) / 3f > neck;

            var tri = new List<int[]>();
            var reg = new List<Region>();
            var mat = new List<Material>();
            void Add(Region r, List<int> t, Material m) { if (t.Count == 0) return; tri.Add(t.ToArray()); reg.Add(r); mat.Add(m); }

            for (int s = 0; s < mesh.subMeshCount && s < src.Length; s++)
            {
                var t = mesh.GetTriangles(s);
                var r = RegionOf(src[s].name);
                if (src[s].name.ToLower().StartsWith("green"))
                {
                    var hat = new List<int>(); var pants = new List<int>();
                    for (int i = 0; i < t.Length; i += 3)
                        (AboveNeck(t, i) ? hat : pants).AddRange(new[] { t[i], t[i + 1], t[i + 2] });
                    Add(Region.Hat, hat, src[s]); Add(Region.Pants, pants, src[s]);
                }
                else if (src[s].name.ToLower().StartsWith("gray"))
                {
                    var gloves = new List<int>(); var boots = new List<int>();
                    for (int i = 0; i < t.Length; i += 3)
                        (Nearest(t, i, handL, handR, footL, footR) < 2 ? gloves : boots).AddRange(new[] { t[i], t[i + 1], t[i + 2] });
                    Add(Region.Gloves, gloves, src[s]); Add(Region.Boots, boots, src[s]);
                }
                else Add(r, new List<int>(t), src[s]);
            }

            mesh.subMeshCount = tri.Count;
            mats = new Material[tri.Count];
            for (int i = 0; i < tri.Count; i++)
            {
                mesh.SetTriangles(tri[i], i);
                mats[i] = new Material(mat[i]) { name = reg[i] + " (outfit)" };
                if (!sub.ContainsKey(reg[i])) sub[reg[i]] = i;
                baseColor[reg[i]] = mats[i].HasProperty("_BaseColor") ? mats[i].GetColor("_BaseColor") : mats[i].color;
            }
            body.sharedMesh = mesh;
            body.sharedMaterials = mats;
            if (baseColor.TryGetValue(Region.Face, out var fc)) skin = fc;
        }

        void MeasureAnchors()
        {
            var baked = new Mesh();
            body.BakeMesh(baked, true);
            var v = baked.vertices;
            var bt = body.transform;

            Bounds RegionBounds(Region r, out bool ok)
            {
                ok = false;
                var b = new Bounds();
                if (!sub.TryGetValue(r, out int s)) return b;
                foreach (int i in mesh.GetTriangles(s))
                {
                    var p = transform.InverseTransformPoint(bt.TransformPoint(v[i]));
                    if (!ok) { b = new Bounds(p, Vector3.zero); ok = true; } else b.Encapsulate(p);
                }
                return b;
            }

            var all = new Bounds(transform.InverseTransformPoint(bt.TransformPoint(v[0])), Vector3.zero);
            foreach (var p in v) all.Encapsulate(transform.InverseTransformPoint(bt.TransformPoint(p)));
            float h = all.size.y;

            faceB = RegionBounds(Region.Face, out bool okFace);
            if (!okFace) faceB = new Bounds(new Vector3(0, all.max.y - h * 0.12f, 0), Vector3.one * h * 0.15f);
            hatB = RegionBounds(Region.Hat, out bool okHat);
            if (!okHat) hatB = new Bounds(new Vector3(faceB.center.x, faceB.max.y, faceB.center.z), new Vector3(faceB.size.x, faceB.size.y * 0.5f, faceB.size.z));

            // neck cross-section: every vertex in a thin slice just under the face
            bool okN = false;
            foreach (var p in v)
            {
                var q = transform.InverseTransformPoint(bt.TransformPoint(p));
                if (q.y < faceB.min.y - 0.06f || q.y > faceB.min.y + 0.02f || Mathf.Abs(q.x) > faceB.extents.x * 1.6f) continue;
                if (!okN) { neckB = new Bounds(q, Vector3.zero); okN = true; } else neckB.Encapsulate(q);
            }
            // neck centre (average of a slice just under the chin) and the neck's lean toward the head
            Vector3 sum = Vector3.zero; int cnt = 0;
            foreach (var p in v)
            {
                var q = transform.InverseTransformPoint(bt.TransformPoint(p));
                if (q.y < faceB.min.y - 0.1f || q.y > faceB.min.y - 0.02f || Mathf.Abs(q.x) > faceB.extents.x * 1.2f) continue;
                sum += q; cnt++;
            }
            neckPoint = cnt > 0 ? sum / cnt : new Vector3(faceB.center.x, faceB.min.y - 0.05f, faceB.center.z - faceB.extents.z * 0.3f);
            Vector3 headC = okHat ? hatB.center : faceB.center;
            neckAxis = (headC - neckPoint).sqrMagnitude > 1e-4f ? (headC - neckPoint).normalized : Vector3.up;
            if (Vector3.Angle(Vector3.up, neckAxis) > 60f) neckAxis = Vector3.Slerp(Vector3.up, neckAxis, 60f / Vector3.Angle(Vector3.up, neckAxis));

            if (!okN || neckB.extents.x < 0.03f)
                neckB = new Bounds(new Vector3(faceB.center.x, faceB.min.y - 0.02f, faceB.center.z - faceB.extents.z * 0.4f), new Vector3(faceB.size.x * 0.8f, 0.08f, faceB.size.z * 0.8f));

            var gloves = RegionBounds(Region.Gloves, out bool okG);
            var boots = RegionBounds(Region.Boots, out bool okB);
            var pants = RegionBounds(Region.Pants, out bool okP);
            var jacket = RegionBounds(Region.Jacket, out bool okJ);

            anchor[Part.Head] = faceB.center;
            anchor[Part.Neck] = new Vector3(faceB.center.x, faceB.min.y, faceB.center.z);
            anchor[Part.Chest] = okJ ? new Vector3(0, Mathf.Lerp(jacket.min.y, jacket.max.y, 0.65f), jacket.center.z) : new Vector3(0, all.min.y + h * 0.62f, 0);
            anchor[Part.Hips] = okP ? new Vector3(0, Mathf.Lerp(pants.min.y, pants.max.y, 0.75f), pants.center.z) : new Vector3(0, all.min.y + h * 0.45f, 0);
            Vector3 hc = okG ? gloves.center : new Vector3(0, all.min.y + h * 0.5f, 0);
            float hx = okG ? Mathf.Max(0.05f, gloves.extents.x * 0.85f) : h * 0.3f;
            anchor[Part.HandL] = new Vector3(hc.x - hx, hc.y, hc.z);
            anchor[Part.HandR] = new Vector3(hc.x + hx, hc.y, hc.z);
            anchor[Part.Feet] = okB ? boots.center : new Vector3(0, all.min.y + 0.1f, 0);
            Destroy(baked);
            Debug.Log("SKIER_OUTFIT measured: all=" + all + " face=" + faceB + " hat=" + hatB + " gloves=" + gloves
                      + " neck=" + neckB + " neckPoint=" + neckPoint + " neckAxis=" + neckAxis + " boots=" + boots + " pants=" + pants + " handL=" + anchor[Part.HandL] + " feet=" + anchor[Part.Feet]);
        }

        // ───────────────────────────── low-poly pieces ─────────────────────────────

        Transform Piece(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            return t;
        }

        GameObject Prim(PrimitiveType type, Transform parent, Vector3 lp, Vector3 scale, Material m, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        static MeshRenderer MeshObj(Transform parent, string name, Mesh m, Material mat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = m;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return r;
        }

        /// <summary>Flat-shaded triangles with normals pushed away from 'inside'.</summary>
        static Mesh Flat(List<Vector3> tris, Vector3 inside, bool inward = false)
        {
            var v = new Vector3[tris.Count];
            var n = new Vector3[tris.Count];
            var idx = new int[tris.Count];
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = tris[i], b = tris[i + 1], c = tris[i + 2];
                Vector3 nn = Vector3.Cross(b - a, c - a).normalized;
                bool outward = Vector3.Dot(nn, (a + b + c) / 3f - inside) >= 0;
                if (outward == inward) { var tmp = b; b = c; c = tmp; nn = -nn; }
                v[i] = a; v[i + 1] = b; v[i + 2] = c;
                n[i] = n[i + 1] = n[i + 2] = nn;
                idx[i] = i; idx[i + 1] = i + 1; idx[i + 2] = i + 2;
            }
            var m = new Mesh { vertices = v, normals = n, triangles = idx };
            m.RecalculateBounds();
            return m;
        }

        static void Quad(List<Vector3> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d) { t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }

        static Mesh Dome(int seg, int rings, Vector3 r)
        {
            var t = new List<Vector3>();
            Vector3 P(int i, int j)
            {
                float th = i * Mathf.PI * 2f / seg, ph = j * Mathf.PI * 0.5f / rings;
                return new Vector3(Mathf.Cos(th) * Mathf.Cos(ph) * r.x, Mathf.Sin(ph) * r.y, Mathf.Sin(th) * Mathf.Cos(ph) * r.z);
            }
            for (int j = 0; j < rings; j++)
            for (int i = 0; i < seg; i++)
            {
                if (j == rings - 1) { t.Add(P(i, j)); t.Add(P(i + 1, j)); t.Add(new Vector3(0, r.y, 0)); }
                else Quad(t, P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1));
            }
            return Flat(t, new Vector3(0, r.y * 0.3f, 0));
        }

        /// <summary>
        /// Ski-helmet shell (front = +z): a dome whose lower edge stays at the brow in front and drops down over
        /// the ears and the back of the head. Low-poly, flat shaded.
        /// </summary>
        static Mesh SkiShell(int seg, int rings, Vector3 r, float drop, float scale, bool inward)
        {
            var t = new List<Vector3>();
            float BottomPhi(float th)
            {
                float front = Mathf.Max(0f, Mathf.Sin(th));                 // 1 at the face, 0 at the ears/back
                return -drop * (1f - Mathf.Pow(front, 3f));                 // edge sweeps down from the temples
            }
            Vector3 P(int i, int j)
            {
                float th = i * Mathf.PI * 2f / seg;
                float ph0 = BottomPhi(th);
                float ph = Mathf.Lerp(ph0, Mathf.PI * 0.5f, j / (float)rings);
                return new Vector3(Mathf.Cos(th) * Mathf.Cos(ph) * r.x, Mathf.Sin(ph) * r.y, Mathf.Sin(th) * Mathf.Cos(ph) * r.z) * scale;
            }
            for (int j = 0; j < rings; j++)
            for (int i = 0; i < seg; i++)
            {
                if (j == rings - 1) { t.Add(P(i, j)); t.Add(P(i + 1, j)); t.Add(new Vector3(0, r.y * scale, 0)); }
                else Quad(t, P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1));
            }
            return Flat(t, Vector3.zero, inward);
        }

        /// <summary>Point on the shell surface (theta 90 = front) and its outward normal.</summary>
        static Vector3 OnShell(Vector3 r, float thetaDeg, float phiDeg, out Vector3 normal)
        {
            float th = thetaDeg * Mathf.Deg2Rad, ph = phiDeg * Mathf.Deg2Rad;
            var p = new Vector3(Mathf.Cos(th) * Mathf.Cos(ph) * r.x, Mathf.Sin(ph) * r.y, Mathf.Sin(th) * Mathf.Cos(ph) * r.z);
            normal = new Vector3(p.x / (r.x * r.x), p.y / (r.y * r.y), p.z / (r.z * r.z)).normalized;
            return p;
        }

        GameObject Strap(Transform parent, Vector3 a, Vector3 b, float w, float th, Material m)
        {
            var go = Prim(PrimitiveType.Cube, parent, (a + b) * 0.5f, new Vector3(w, (b - a).magnitude, th), m,
                Quaternion.FromToRotation(Vector3.up, (b - a).normalized));
            return go;
        }

        static Mesh BandInward(int seg, Vector3 r, float y0, float y1)
        {
            var t = new List<Vector3>();
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * r.x, 0, Mathf.Sin(a0) * r.z), p1 = new Vector3(Mathf.Cos(a1) * r.x, 0, Mathf.Sin(a1) * r.z);
                Quad(t, p0 + Vector3.up * y0, p1 + Vector3.up * y0, p1 + Vector3.up * y1, p0 + Vector3.up * y1);
            }
            return Flat(t, new Vector3(0, (y0 + y1) * 0.5f, 0), true);
        }

        /// <summary>Flat ring (annulus) facing up at height y.</summary>
        static Mesh Ring(int seg, Vector3 rIn, Vector3 rOut, float y)
        {
            var t = new List<Vector3>();
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 i0 = new Vector3(Mathf.Cos(a0) * rIn.x, y, Mathf.Sin(a0) * rIn.z), i1 = new Vector3(Mathf.Cos(a1) * rIn.x, y, Mathf.Sin(a1) * rIn.z);
                Vector3 o0 = new Vector3(Mathf.Cos(a0) * rOut.x, y, Mathf.Sin(a0) * rOut.z), o1 = new Vector3(Mathf.Cos(a1) * rOut.x, y, Mathf.Sin(a1) * rOut.z);
                Quad(t, i0, i1, o1, o0);
            }
            return Flat(t, new Vector3(0, y - 1f, 0));
        }

        static Mesh Band(int seg, Vector3 r, float y0, float y1)
        {
            var t = new List<Vector3>();
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * r.x, 0, Mathf.Sin(a0) * r.z), p1 = new Vector3(Mathf.Cos(a1) * r.x, 0, Mathf.Sin(a1) * r.z);
                Quad(t, p0 + Vector3.up * y0, p1 + Vector3.up * y0, p1 + Vector3.up * y1, p0 + Vector3.up * y1);
            }
            return Flat(t, new Vector3(0, (y0 + y1) * 0.5f, 0));
        }

        Material helmetMat, neckMat, poleGripMat;

        void BuildPieces()
        {
            var dark = makeMat(new Color(0.12f, 0.13f, 0.16f));
            var lens = makeMat(new Color(0.15f, 0.45f, 0.85f));
            if (lens.HasProperty("_Smoothness")) lens.SetFloat("_Smoothness", 0.9f);
            var metal = makeMat(new Color(0.72f, 0.74f, 0.78f));
            helmetMat = makeMat(Color.white);
            neckMat = makeMat(Color.white);
            poleGripMat = makeMat(Color.white);

            // helmet: fitted over the hat area (front = +z)
            // snug over the hat: same centre, just a little bigger (clamped to head size as a safety net)
            // proportions tuned against the helmet icon with an offline preview of this exact shape
            float rx = Mathf.Clamp(hatB.extents.x + 0.015f, faceB.extents.x * 0.8f, faceB.extents.x * 1.6f);
            float rz = Mathf.Clamp(hatB.extents.z + 0.02f, faceB.extents.z * 0.8f, faceB.extents.z * 1.7f);
            float baseY = faceB.max.y - 0.04f;                                   // front edge sits on the brow, above the eyes
            float ry = Mathf.Clamp(hatB.max.y + 0.015f - baseY, 0.08f, 0.45f);   // top clears the head
            var hel = Piece("Helmet");
            if (helmetModel != null)
            {
                // user's helmet model (front = +z): greyscale shading texture x the helmet icon's colour,
                // scaled so it is a little wider than the head and its top just clears the head
                var model = Instantiate(helmetModel, hel);
                model.name = "Helmet Model";
                foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
                if (helmetShading != null) helmetMat.SetTexture("_BaseMap", helmetShading);
                helmetMat.mainTexture = helmetShading;
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++) arr[i] = helmetMat;
                    r.sharedMaterials = arr;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;
                var mb = LocalBounds(model.transform, hel);
                float s = (hatB.size.x + 0.06f) / Mathf.Max(0.01f, mb.size.x);
                model.transform.localScale = Vector3.one * s;
                mb = LocalBounds(model.transform, hel);
                hel.localPosition = Vector3.zero;
                model.transform.localPosition += new Vector3(hatB.center.x - mb.center.x, hatB.max.y + 0.015f - mb.max.y, hatB.center.z - mb.center.z);
                helmet = hel.gameObject;

                // goggles strapped around the helmet just above the visor: measure the helmet's real
                // cross-section at that height so the strap hugs it and the lens rests on the front
                var hb = LocalBounds(model.transform, transform);
                float gy = hb.min.y + hb.size.y * 0.8f;
                float band = hb.size.y * 0.05f;
                bool any = false;
                float x0 = 0, x1 = 0, z0 = 0, z1 = 0;
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null) continue;
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        var q = transform.InverseTransformPoint(mf.transform.TransformPoint(v));
                        if (Mathf.Abs(q.y - gy) > band) continue;
                        if (!any) { x0 = x1 = q.x; z0 = z1 = q.z; any = true; }
                        x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); z0 = Mathf.Min(z0, q.z); z1 = Mathf.Max(z1, q.z);
                    }
                }
                if (!any) { x0 = hb.min.x; x1 = hb.max.x; z0 = hb.min.z; z1 = hb.max.z; }
                float grx = (x1 - x0) * 0.5f + 0.008f, grz = (z1 - z0) * 0.5f + 0.008f;
                var g = Piece("Goggles");
                g.localPosition = new Vector3((x0 + x1) * 0.5f, gy, (z0 + z1) * 0.5f);
                MeshObj(g, "Strap", Band(14, new Vector3(grx, 0, grz), -0.02f, 0.02f), dark);
                Prim(PrimitiveType.Cube, g, new Vector3(0, 0, grz + 0.006f), new Vector3(grx * 1.25f, 0.075f, 0.025f), dark);           // frame
                Prim(PrimitiveType.Sphere, g, new Vector3(0, 0, grz + 0.018f), new Vector3(grx * 1.15f, 0.06f, 0.035f), lens);         // lens
                goggles = g.gameObject;
                BuildNeckAndPoles(dark, metal);
                return;
            }
            hel.localPosition = new Vector3(hatB.center.x, baseY, hatB.center.z);
            // shell + dark liner showing at the edge (like the icon)
            var r3 = new Vector3(rx, ry, rz);
            const float drop = 0.8f;    // how far the shell comes down over ears/back (radians)
            MeshObj(hel, "Shell", SkiShell(12, 5, r3, drop, 1f, false), helmetMat);
            MeshObj(hel, "Liner", SkiShell(12, 5, r3, drop * 1.06f, 0.95f, true), dark);

            // short curved visor over the brow
            var visor = new List<Vector3>();
            for (int i = 0; i < 6; i++)
            {
                float a0d = 55f + i * 70f / 6f, a1d = 55f + (i + 1) * 70f / 6f;
                Vector3 e0 = OnShell(r3, a0d, 0f, out _), e1 = OnShell(r3, a1d, 0f, out _);
                Vector3 o0 = e0 * 1.09f + Vector3.down * 0.035f, o1 = e1 * 1.09f + Vector3.down * 0.035f;
                Quad(visor, e0, e1, o1, o0);
            }
            MeshObj(hel, "Visor", Flat(visor, Vector3.up * 0.5f), helmetMat);
            MeshObj(hel, "Visor Top", Flat(visor, Vector3.down * 0.5f), helmetMat);   // both sides visible

            // vents: dark slots on top-front and the sides
            foreach (var (thd, phd, len) in new[] { (65f, 48f, 0.06f), (115f, 48f, 0.06f), (90f, 30f, 0.05f), (20f, 25f, 0.045f), (160f, 25f, 0.045f) })
            {
                var p = OnShell(r3, thd, phd, out var n);
                var tangent = Vector3.Cross(Vector3.up, n).normalized;
                if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.right;
                Prim(PrimitiveType.Cube, hel, p + n * 0.002f, new Vector3(len, 0.018f, 0.012f), dark, Quaternion.LookRotation(n, Vector3.Cross(n, tangent)));
            }

            // ear pads (dark, low on each side) + chin strap with buckle
            float earY = -Mathf.Sin(drop) * ry * 0.95f;   // tucked under the shell's lower edge
            float chinY = faceB.min.y - baseY + 0.02f;                               // tucked under the chin
            float chinZ = (faceB.center.z - hatB.center.z) + faceB.extents.z * 0.3f;
            var buckle = new Vector3(0, chinY, chinZ);
            float pad = ry * 0.5f;
            foreach (float sx in new[] { -1f, 1f })
            {
                var ear = new Vector3(sx * rx * 0.95f, earY, -0.01f);
                Prim(PrimitiveType.Cylinder, hel, ear, new Vector3(pad, 0.02f, pad), dark, Quaternion.Euler(0, 0, 90));
                // strap curves from under the ear pad, along the jaw, under the chin to the buckle
                Vector3 p0 = ear + Vector3.down * pad * 0.4f;
                Vector3 p1 = new Vector3(sx * faceB.extents.x * 0.95f, chinY + 0.05f, chinZ * 0.3f);   // hugs the jaw
                Vector3 p2 = buckle + new Vector3(sx * 0.018f, 0, 0);
                Vector3 prev = p0;
                for (int k = 1; k <= 6; k++)
                {
                    float u = k / 6f;
                    Vector3 q = (1 - u) * (1 - u) * p0 + 2 * (1 - u) * u * p1 + u * u * p2;
                    Strap(hel, prev, q, 0.016f, 0.008f, dark);
                    prev = q;
                }
            }
            Prim(PrimitiveType.Cube, hel, buckle, new Vector3(0.035f, 0.022f, 0.012f), dark);
            helmet = hel.gameObject;

            // goggles: strap around the helmet + lens on the front
            var gog = Piece("Goggles");
            gog.localPosition = hel.localPosition + Vector3.up * (ry * 0.28f);
            MeshObj(gog, "Strap", Band(10, new Vector3(rx * 1.08f, 0, rz * 1.08f), -0.025f, 0.025f), dark);
            Prim(PrimitiveType.Sphere, gog, new Vector3(0, -0.005f, rz * 1.06f), new Vector3(rx * 1.35f, 0.085f, 0.07f), lens);
            Prim(PrimitiveType.Cube, gog, new Vector3(0, -0.005f, rz * 1.02f), new Vector3(rx * 1.45f, 0.1f, 0.03f), dark);
            goggles = gog.gameObject;

            BuildNeckAndPoles(dark, metal);
        }

        void BuildNeckAndPoles(Material dark, Material metal)
        {
            // neck warmer: tube under the face
            var nw = Piece("Neck Warmer");
            // thick tube wrapped around the measured neck, reaching up to the chin
            // snug: sized from the face (the measured slice also catches the shoulders), tucked up under the chin
            float nrx = Mathf.Min(neckB.extents.x, faceB.extents.x * 0.72f) * 0.9f;
            float nrz = Mathf.Min(neckB.extents.z, faceB.extents.z * 0.72f) * 0.9f;
            // follows the neck: starts at the neck centre and tilts with the skier's forward lean
            nw.localPosition = neckPoint + neckAxis * 0.07f + Vector3.forward * 0.076f;
            nw.localRotation = Quaternion.FromToRotation(Vector3.up, neckAxis);
            float th = 0.025f, h0 = 0f, h1 = 0.1f;
            if (neckModel != null)
            {
                // user's neck warmer model: shading texture x the neck warmer icon's colour, same snug size
                var m = Instantiate(neckModel, nw);
                m.name = "Neck Warmer Model";
                foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
                if (neckShading != null) { neckMat.SetTexture("_BaseMap", neckShading); neckMat.mainTexture = neckShading; }
                foreach (var r in m.GetComponentsInChildren<Renderer>())
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++) arr[i] = neckMat;
                    r.sharedMaterials = arr;
                }
                m.transform.localPosition = Vector3.zero;
                m.transform.localRotation = Quaternion.identity;
                m.transform.localScale = Vector3.one;
                var mb = LocalBounds(m.transform, nw);
                float s = 2f * (nrx + th) / Mathf.Max(0.01f, mb.size.x);
                float sy = Mathf.Min(s, 0.12f / Mathf.Max(0.01f, mb.size.y));   // at most 12 cm tall: stays under the mouth
                m.transform.localScale = new Vector3(s, sy, s * (nrz + th) / (nrx + th) * mb.size.x / Mathf.Max(0.01f, mb.size.z));
                mb = LocalBounds(m.transform, nw);
                // bottom at the warmer's base, top just over the chin
                m.transform.localPosition += new Vector3(-mb.center.x, h0 - mb.min.y, -mb.center.z);
                neckWarmer = nw.gameObject;
            }
            else
            {
            MeshObj(nw, "Outer", Band(12, new Vector3(nrx + th, 0, nrz + th), h0, h1), neckMat);
            MeshObj(nw, "Inner", BandInward(12, new Vector3(nrx, 0, nrz), h0, h1), neckMat);
            MeshObj(nw, "Top Rim", Ring(12, new Vector3(nrx, 0, nrz), new Vector3(nrx + th, 0, nrz + th), h1), neckMat);
            MeshObj(nw, "Rib", Band(12, new Vector3(nrx + th * 1.25f, 0, nrz + th * 1.25f), h1 * 0.42f, h1 * 0.58f), neckMat);
            neckWarmer = nw.gameObject;
            }

            // poles (indoors): both held together in the right hand, tips on the floor just outside the right foot;
            // the left hand carries the skis (BuildCarriedSkis)
            var po = Piece("Poles");
            float floorY = anchor[Part.Feet].y - 0.1f;
            for (int k = 0; k < 2; k++)
            {
                Vector3 grip = anchor[Part.HandR] + new Vector3(0, 0, (k - 0.5f) * 0.035f);
                Vector3 tip = new Vector3(grip.x + 0.1f + k * 0.05f, floorY, grip.z - 0.12f - k * 0.08f);
                Vector3 mid = (grip + tip) * 0.5f;
                float len = (grip - tip).magnitude;
                var rot = Quaternion.FromToRotation(Vector3.up, (grip - tip).normalized);
                Prim(PrimitiveType.Cylinder, po, mid, new Vector3(0.022f, len * 0.5f, 0.022f), metal, rot);
                Prim(PrimitiveType.Cylinder, po, grip + (grip - tip).normalized * 0.02f, new Vector3(0.04f, 0.07f, 0.04f), poleGripMat, rot);
                Prim(PrimitiveType.Cylinder, po, tip + (grip - tip).normalized * 0.1f, new Vector3(0.1f, 0.006f, 0.1f), dark, rot);
            }
            poles = po.gameObject;
            BuildCarriedSkis(dark);
        }

        [Header("Carried skis (under the left arm; tweak live in Play mode)")]
        [Tooltip("Sideways position as a share of the left hand's x (1 = at the hand, smaller = closer to the body).")]
        public float carryX = 0.62f;
        [Tooltip("Height above the chest anchor (skier-local units).")]
        public float carryY = 0.04f;
        [Tooltip("Forward (+) / back (-) from the chest anchor.")]
        public float carryZ = -0.02f;
        [Tooltip("Tips down (degrees).")]
        public float carryPitch = 4f;
        [Tooltip("Tips outward to the left (degrees).")]
        public float carryYaw = 4f;
        [Tooltip("Share of the ski length in front of the armpit (the rest sticks out behind).")]
        [Range(0.1f, 0.9f)] public float carryFront = 0.35f;

        Transform carryRoot, carryPlanks;
        float carryLen;

        /// <summary>
        /// Indoors you don't wear skis: the pair (base to base, on edge) is tucked under the left arm in the armpit,
        /// between the upper arm and the body, nearly level, tips forward, most of the length behind.
        /// Built from the skis model's own material; the feet skis (skis_1) stay hidden. Placement: carry* fields.
        /// </summary>
        void BuildCarriedSkis(Material dark)
        {
            carryRoot = Piece("Carried Skis");
            carryPlanks = new GameObject("Planks").transform;
            carryPlanks.SetParent(carryRoot, false);
            float floorY = anchor[Part.Feet].y - 0.1f;
            float headTop = Mathf.Max(hatB.max.y, faceB.max.y);
            const float w = 0.075f, th = 0.022f;
            carryLen = Mathf.Clamp((headTop - floorY) * 0.9f, 0.7f, 1.2f);
            float half = carryLen * 0.5f;
            var mat = skis != null && skis.sharedMaterial != null ? skis.sharedMaterial : makeMat(new Color(0.9f, 0.2f, 0.25f));
            for (int k = 0; k < 2; k++)
            {
                float x = (k - 0.5f) * (th + 0.004f);
                Prim(PrimitiveType.Cube, carryPlanks, new Vector3(x, 0, 0), new Vector3(th, w, carryLen), mat);
                float bend = k == 0 ? -25f : 25f;   // tip curls bend away from each other
                Prim(PrimitiveType.Cube, carryPlanks, new Vector3(x + (k == 0 ? -0.012f : 0.012f), 0, half + 0.03f), new Vector3(th, w * 0.9f, 0.08f), mat, Quaternion.Euler(0, bend, 0));
            }
            Prim(PrimitiveType.Cube, carryPlanks, new Vector3(0, 0, -0.05f), new Vector3(th * 2f + 0.03f, w * 1.1f, 0.18f), dark);   // bindings
            Prim(PrimitiveType.Cube, carryPlanks, new Vector3(0, 0, half * 0.5f), new Vector3(th * 2f + 0.02f, w * 1.15f, 0.03f), dark); // strap
            PlaceCarriedSkis();
            carriedSkis = carryRoot.gameObject;
            carriedSkis.SetActive(false);
            Debug.Log("SKIER_OUTFIT carried skis (armpit): len=" + carryLen.ToString("0.00") + " hand=" + anchor[Part.HandL] + " chest=" + anchor[Part.Chest]);
        }

        /// <summary>Applies the carry* fields (called every frame while the skis are shown, so Inspector edits show live).</summary>
        void PlaceCarriedSkis()
        {
            if (carryRoot == null) return;
            var chest = anchor[Part.Chest];
            var at = new Vector3(anchor[Part.HandL].x * carryX, chest.y + carryY, chest.z + carryZ);
            carryRoot.localPosition = at;
            carryRoot.localRotation = Quaternion.Euler(carryPitch, -carryYaw, 0f);
            carryPlanks.localPosition = new Vector3(0, 0, (carryFront - 0.5f) * carryLen);
            anchor[Part.Carry] = at;
        }

        static Bounds LocalBounds(Transform t, Transform space)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            bool ok = false; var b = new Bounds();
            foreach (var r in rs)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = new Vector3((i & 1) == 0 ? mb.min.x : mb.max.x, (i & 2) == 0 ? mb.min.y : mb.max.y, (i & 4) == 0 ? mb.min.z : mb.max.z);
                    var p = space.InverseTransformPoint(r.transform.TransformPoint(c));
                    if (!ok) { b = new Bounds(p, Vector3.zero); ok = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        // ───────────────────────────── FX ─────────────────────────────

        void BuildFx()
        {
            if (sparkleMat == null) return;
            sparkle = MakeBurst("Sparkle", new Color(1f, 0.85f, 0.35f), Color.white, 0.6f, 1.2f, 2.4f, 0.04f, 0.1f, 0.35f);
            confetti = MakeBurst("Confetti", Color.white, Color.white, 1.6f, 2.5f, 4f, 0.05f, 0.09f, 1.0f);
            var g = new Gradient();
            g.SetKeys(new[]
            {
                new GradientColorKey(new Color(1f, 0.3f, 0.35f), 0f), new GradientColorKey(new Color(1f, 0.85f, 0.2f), 0.25f),
                new GradientColorKey(new Color(0.3f, 0.85f, 0.4f), 0.5f), new GradientColorKey(new Color(0.3f, 0.6f, 1f), 0.75f),
                new GradientColorKey(new Color(0.75f, 0.4f, 1f), 1f)
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            var main = confetti.main;
            main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };

            // glow marker (highlight / hand warmers)
            glowMat = new Material(sparkleMat);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Part Glow";
            q.transform.SetParent(transform, false);
            q.GetComponent<Renderer>().sharedMaterial = glowMat;
            glowQuad = q.transform;
            q.SetActive(false);

            warmers = Piece("Hand Warmer Glow").gameObject;
            foreach (var part in new[] { Part.HandL, Part.HandR })
            {
                var w = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(w.GetComponent<Collider>());
                w.transform.SetParent(warmers.transform, false);
                w.transform.localPosition = anchor[part];
                w.transform.localScale = Vector3.one * 0.22f;
                var wm = new Material(sparkleMat);
                SetColor(wm, new Color(1f, 0.5f, 0.15f, 0.8f));
                w.GetComponent<Renderer>().sharedMaterial = wm;
            }
        }

        ParticleSystem MakeBurst(string name, Color a, Color b, float life, float sp0, float sp1, float sz0, float sz1, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = life;
            main.startSpeed = new ParticleSystem.MinMaxCurve(sp0, sp1);
            main.startSize = new ParticleSystem.MinMaxCurve(sz0, sz1);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            var em = ps.emission; em.rateOverTime = 0;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.08f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = sparkleMat;
            return ps;
        }

        static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
        }

        /// <summary>
        /// Particles always come from above the skier's head and rain down, whatever the item
        /// (never from the body, e.g. the hips). 'worldPos' is ignored on purpose.
        /// </summary>
        void Burst(ParticleSystem ps, Vector3 worldPos, int count)
        {
            if (ps == null) return;
            ps.transform.position = WorldAnchor(Part.Head) + Vector3.up * 0.45f;
            ps.Emit(count);
        }

        // ───────────────────────────── outfit state ─────────────────────────────

        void Tint(Region r, Color c)
        {
            if (!sub.TryGetValue(r, out int s)) return;
            SetColor(mats[s], c);
            baseColor[r] = c;
        }

        /// <summary>Back to the plain base layer: no skis, bare hands, no gear.</summary>
        public void ResetPlain()
        {
            if (!EnsureReady()) return;
            Tint(Region.Jacket, Thermal);
            Tint(Region.Pants, Leggings);
            Tint(Region.Shins, Leggings);
            Tint(Region.Gloves, skin);
            Tint(Region.Boots, Sock);
            Tint(Region.Hat, Hair);
            if (skis != null) skis.enabled = false;   // never on the feet indoors
            if (carriedSkis != null) carriedSkis.SetActive(false);
            helmet.SetActive(false);
            goggles.SetActive(false);
            neckWarmer.SetActive(false);
            poles.SetActive(false);
            if (warmers != null) warmers.SetActive(false);
            Highlight(null);
            transform.localScale = baseScale;
            YawOffset = Hop = PushAmount = 0;
            StopAllCoroutines();
        }

        /// <summary>Show a correct item on the skier.</summary>
        public void Equip(GearItem it)
        {
            if (!EnsureReady()) return;
            Color c = it.tint;
            switch (it.label)
            {
                case "Jacket": Tint(Region.Jacket, c); break;
                case "Snow Pants": Tint(Region.Pants, c); break;
                case "Ski Gloves": Tint(Region.Gloves, c); break;
                case "Ski Boots": Tint(Region.Boots, c); break;
                case "Ski Socks": Tint(Region.Shins, c); break;
                case "Skis": if (carriedSkis != null) carriedSkis.SetActive(true); break;   // carried, not worn
                case "Helmet": SetColor(helmetMat, c); helmet.SetActive(true); break;
                case "Goggles": goggles.SetActive(true); break;
                case "Neck Warmer": SetColor(neckMat, c); neckWarmer.SetActive(true); break;
                case "Poles": SetColor(poleGripMat, c); poles.SetActive(true); break;
                case "Hand Warmers": if (warmers != null) warmers.SetActive(true); break;
            }
        }

        /// <summary>Take an item back off the skier (it went back into the wardrobe).</summary>
        public void Unequip(GearItem it)
        {
            if (!EnsureReady()) return;
            switch (it.label)
            {
                case "Jacket": Tint(Region.Jacket, Thermal); break;
                case "Snow Pants": Tint(Region.Pants, Leggings); break;
                case "Ski Gloves": Tint(Region.Gloves, skin); break;
                case "Ski Boots": Tint(Region.Boots, Sock); break;
                case "Ski Socks": Tint(Region.Shins, Leggings); break;
                case "Skis": if (carriedSkis != null) carriedSkis.SetActive(false); break;
                case "Helmet": helmet.SetActive(false); break;
                case "Goggles": goggles.SetActive(false); break;
                case "Neck Warmer": neckWarmer.SetActive(false); break;
                case "Poles": poles.SetActive(false); break;
                case "Hand Warmers": if (warmers != null) warmers.SetActive(false); break;
            }
            Burst(sparkle, WorldAnchor(PartOf(it)), 12);
        }

        static Part PartOf(GearItem it)
        {
            switch (it.label)
            {
                case "Helmet": case "Goggles": case "Wool Hat": case "Sunglasses": return Part.Head;
                case "Neck Warmer": case "Scarf": return Part.Neck;
                case "Jacket": return Part.Chest;
                case "Snow Pants": case "Jeans": return Part.Hips;
                case "Ski Gloves": case "Knit Mittens": case "Hand Warmers": case "Poles": return Part.HandR;
                case "Skis": return Part.Carry;   // the left hand / shoulder, where the skis are carried
                default: return Part.Feet;
            }
        }

        static Region? RegionFor(Part p)
        {
            switch (p)
            {
                case Part.Head: return Region.Hat;
                case Part.Chest: return Region.Jacket;
                case Part.Hips: return Region.Pants;
                case Part.HandL: case Part.HandR: return Region.Gloves;
                case Part.Feet: return Region.Boots;
                default: return null;
            }
        }

        Vector3 WorldAnchor(Part p) => transform.TransformPoint(anchor[p]);

        /// <summary>Pulse the body part an item belongs on (null = off).</summary>
        public void Highlight(GearItem it)
        {
            if (!ready) return;
            if (hiRegion.HasValue) SetEmission(hiRegion.Value, Color.black);
            hiRegion = null; hiPart = null;
            if (glowQuad != null) glowQuad.gameObject.SetActive(it != null);
            if (it == null) return;
            hiPart = PartOf(it);
            hiRegion = RegionFor(hiPart.Value);
        }

        /// <summary>
        /// Is the screen point on the glowing target of the item being dragged? Only a drop there counts;
        /// anywhere else the item just goes back to the wardrobe.
        /// </summary>
        public bool IsOverTarget(Vector2 screen, Camera cam)
        {
            if (!ready || !hiPart.HasValue || cam == null) return false;
            Vector3 c = WorldAnchor(hiPart.Value);
            float half = glowQuad != null ? glowQuad.lossyScale.x * 0.5f : 0.25f;
            half = Mathf.Max(half, 0.18f);
            var sc = cam.WorldToScreenPoint(c);
            if (sc.z < 0) return false;
            var se = cam.WorldToScreenPoint(c + cam.transform.right * half);
            float r = Mathf.Abs(se.x - sc.x);
            return Mathf.Abs(screen.x - sc.x) <= r && Mathf.Abs(screen.y - sc.y) <= r;
        }

        void SetEmission(Region r, Color c)
        {
            if (!sub.TryGetValue(r, out int s)) return;
            var m = mats[s];
            if (!m.HasProperty("_EmissionColor")) return;
            if (c.maxColorComponent > 0.001f) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c);
        }

        /// <summary>Correct drop: the item flies from the drop point onto its body part, then appears.</summary>
        public void FlyIn(GearItem it, Vector2 screenPos, Camera cam, Action onArrive = null)
        {
            if (!EnsureReady()) { Equip(it); onArrive?.Invoke(); return; }
            StartCoroutine(FlyRoutine(it, screenPos, cam, onArrive));
        }

        IEnumerator FlyRoutine(GearItem it, Vector2 screenPos, Camera cam, Action onArrive)
        {
            Part part = PartOf(it);
            Vector3 target = WorldAnchor(part);
            Vector3 start = target;
            GameObject card = null;
            if (cam != null && it.icon != null)
            {
                var ray = cam.ScreenPointToRay(screenPos);
                start = ray.GetPoint(Vector3.Distance(cam.transform.position, target));
                card = new GameObject("Flying " + it.label, typeof(SpriteRenderer));
                var sr = card.GetComponent<SpriteRenderer>();
                sr.sprite = it.icon;
                if (it.worldShade != null) sr.sharedMaterial = it.worldShade;
                sr.color = it.tint;
                float s = 0.45f / Mathf.Max(0.001f, Mathf.Max(it.icon.bounds.size.x, it.icon.bounds.size.y));
                card.transform.localScale = Vector3.one * s;
                card.transform.rotation = cam.transform.rotation;
                for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.35f)
                {
                    float e = t * t * (3f - 2f * t);
                    target = WorldAnchor(part);
                    card.transform.position = Vector3.Lerp(start, target, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.25f;
                    card.transform.localScale = Vector3.one * s * Mathf.Lerp(1f, 0.15f, e);
                    card.transform.rotation = cam.transform.rotation;
                    yield return null;
                }
                Destroy(card);
            }
            Equip(it);
            Burst(sparkle, WorldAnchor(part), 28);
            PushTarget = WorldAnchor(part);
            StartCoroutine(Squash());
            StartCoroutine(Push());
            onArrive?.Invoke();
        }

        IEnumerator Squash()
        {
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.3f)
            {
                float k = Mathf.Sin(t * Mathf.PI) * (1f - t);
                transform.localScale = new Vector3(baseScale.x * (1f - 0.06f * k), baseScale.y * (1f + 0.1f * k), baseScale.z * (1f - 0.06f * k));
                yield return null;
            }
            transform.localScale = baseScale;
        }

        IEnumerator Push()
        {
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.5f)
            {
                PushAmount = Mathf.Sin(t * Mathf.PI);
                yield return null;
            }
            PushAmount = 0;
        }

        /// <summary>Wrong drop: shake head "no" and flash the part red.</summary>
        public void Shake(GearItem it)
        {
            if (!EnsureReady()) return;
            flashRegion = RegionFor(PartOf(it));
            redFlash = 0.6f;
            StartCoroutine(ShakeRoutine());
        }

        IEnumerator ShakeRoutine()
        {
            for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                // "no" wiggle inside a sine envelope: starts and ends at rest (no full-speed kick on the first frame)
                YawOffset = Mathf.Sin(t * 16f) * 9f * Mathf.Sin(Mathf.PI * t / 0.6f);
                yield return null;
            }
            YawOffset = 0;
        }

        /// <summary>All done: hop, spin and confetti, then call back (results screen).</summary>
        public void Finale(Action done)
        {
            if (!EnsureReady()) { done?.Invoke(); return; }
            Highlight(null);
            StartCoroutine(FinaleRoutine(done));
        }

        IEnumerator FinaleRoutine(Action done)
        {
            Burst(confetti, WorldAnchor(Part.Head) + Vector3.up * 0.4f, 90);
            const float T = 1.4f;
            for (float t = 0; t < T; t += Time.unscaledDeltaTime)
            {
                float k = t / T;
                // two hops, smooth at the bottom (|sin| had a hard kink at each landing)
                float hs = Mathf.Sin(k * Mathf.PI * 2f);
                Hop = hs * hs * 0.25f;
                float u = Mathf.Clamp01((k - 0.05f) / 0.85f);
                YawOffset = 360f * u * u * u * (u * (u * 6f - 15f) + 10f);   // smootherstep: no jerk at start/end
                yield return null;
            }
            Hop = 0; YawOffset = 0;
            Burst(sparkle, WorldAnchor(Part.Chest), 40);
            yield return new WaitForSecondsRealtime(0.35f);
            done?.Invoke();
        }

        void Update()
        {
            if (!ready) return;
            if (carriedSkis != null && carriedSkis.activeSelf) PlaceCarriedSkis();
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f);

            if (hiPart.HasValue && glowQuad != null)
            {
                var cam = Camera.main;
                glowQuad.position = WorldAnchor(hiPart.Value);
                if (cam != null) glowQuad.rotation = cam.transform.rotation;
                glowQuad.localScale = Vector3.one * (0.45f + 0.15f * pulse) / Mathf.Max(0.01f, transform.lossyScale.x);
                SetColor(glowMat, new Color(Glow.r, Glow.g, Glow.b, 0.45f + 0.4f * pulse));
                if (hiRegion.HasValue) SetEmission(hiRegion.Value, Glow * (0.25f + 0.55f * pulse));
            }

            if (redFlash > 0)
            {
                redFlash -= Time.unscaledDeltaTime;
                if (flashRegion.HasValue)
                    SetEmission(flashRegion.Value, redFlash > 0 ? new Color(1f, 0.1f, 0.1f) * (redFlash / 0.6f) : Color.black);
            }

            if (warmers != null && warmers.activeSelf)
            {
                var cam = Camera.main;
                foreach (Transform w in warmers.transform)
                {
                    if (cam != null) w.rotation = cam.transform.rotation;
                    w.localScale = Vector3.one * (0.18f + 0.05f * pulse);
                }
            }
        }
    }
}
