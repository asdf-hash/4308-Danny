using System;
using System.Collections;
using System.Collections.Generic;
using SkiSafe;
using UnityEngine;

namespace SlopeSmart
{
    /// <summary>
    /// Makes gearing up visible on the kid (Resources/SkiSafe/Kids). The kid starts in a plain base layer and each
    /// correct item changes it: clothing recolours that garment's materials, gear (helmet, goggles, neck warmer,
    /// poles, carried skis) appears on the bone it belongs to. Also drives the drag highlight, fly-in + sparkle,
    /// head-shake and finale. The kid stands in its idle clip (<see cref="KidLife"/>); measuring is in SkierOutfit.Kid.cs.
    /// </summary>
    public partial class SkierOutfit : MonoBehaviour
    {
        enum Region { Jacket, Trim, Face, Shins, Hat, Pants, Gloves, Boots, Other }
        enum Part { Head, Neck, Chest, Hips, HandL, HandR, Feet, Carry }

        // plain base layer
        static readonly Color Thermal = new Color(0.84f, 0.86f, 0.9f);
        static readonly Color Leggings = new Color(0.6f, 0.63f, 0.7f);
        static readonly Color Sock = new Color(0.72f, 0.72f, 0.74f);
        static readonly Color Glow = new Color(1f, 0.85f, 0.35f);

        Func<Color, Material> makeMat;
        Material sparkleMat;
        bool ready;

        Renderer skis;
        readonly Dictionary<Part, Vector3> anchor = new Dictionary<Part, Vector3>(); // local to anchorBone[part]
        Bounds hatB, faceB, neckB;   // root-local
        Vector3 neckPoint, neckAxis = Vector3.up;   // root-local: centre of the neck and its direction toward the head
        Color skin = new Color(0.95f, 0.72f, 0.58f);

        GameObject helmet, goggles, neckWarmer, poles, carriedSkis;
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

        GameObject gogglesModel, skisModel;
        Texture2D gogglesPaint, skisPaint;
        GearPaint goggleColour, skiColour;
        GameObject strapHelmet, strapBare;

        /// <summary>Tools/gear models: made to measure for skier_1 and the helmet model, coloured like their cards.</summary>
        public void SetGoggles(GameObject model, Texture2D paint) { gogglesModel = model; gogglesPaint = paint; }
        public void SetSkis(GameObject model, Texture2D paint) { skisModel = model; skisPaint = paint; }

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
            if (!gameObject.activeInHierarchy || !Measure()) return false;
            BuildPieces();
            AttachPieces();
            BuildFx();
            ready = true;
            return true;
        }

        /// <summary>Each piece rides on its bone, so it follows the idle.</summary>
        void AttachPieces()
        {
            helmet.transform.SetParent(headBone, true);
            goggles.transform.SetParent(headBone, true);
            neckWarmer.transform.SetParent(chestBone, true);
            carryRoot.SetParent(chestBone, true);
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
            float baseY = faceB.max.y - 0.02f;                                   // front edge sits on the brow, above the eyes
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
                hel.localPosition = Vector3.zero;
                KidGear.FitHelmet(model.transform, hatB, transform);
                helmet = hel.gameObject;
                BuildTuckedHair(LocalBounds(model.transform, transform));

                goggles = BuildGoggles(dark, lens, hatB.center, rx, rz);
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

            goggles = BuildGoggles(dark, lens, hel.localPosition + Vector3.up * (ry * 0.28f), rx, rz);
            BuildNeckAndPoles(dark, metal);
        }

        /// <summary>Over the eyes, with one strap for over the helmet and one for the bare head. No model = a plain band and lens.</summary>
        GameObject BuildGoggles(Material dark, Material lens, Vector3 at, float rx, float rz)
        {
            var g = Piece("Goggles");
            if (gogglesModel != null)
            {
                goggleColour = new GearPaint(makeMat(Color.white), gogglesPaint);
                var m = Dress(gogglesModel, g, "Goggles Model", goggleColour.Mat);
                if (!WearAsBuilt(m, 1)) KidGear.FitGoggles(m, hatB, faceB, transform);
                strapHelmet = m.Find("Strap Helmet")?.gameObject;
                strapBare = m.Find("Strap Bare")?.gameObject;
                return g.gameObject;
            }
            g.localPosition = at;
            MeshObj(g, "Strap", Band(10, new Vector3(rx * 1.08f, 0, rz * 1.08f), -0.025f, 0.025f), dark);
            Prim(PrimitiveType.Sphere, g, new Vector3(0, -0.005f, rz * 1.06f), new Vector3(rx * 1.35f, 0.085f, 0.07f), lens);
            Prim(PrimitiveType.Cube, g, new Vector3(0, -0.005f, rz * 1.02f), new Vector3(rx * 1.45f, 0.1f, 0.03f), dark);
            return g.gameObject;
        }

        /// <summary>
        /// Puts <paramref name="m"/> where the built-on gear (<see cref="KidLife.worn"/>) sits on the head bone. That was
        /// fitted on the straight head; fitting again here, on the idle's turned head, left the goggles over one eye.
        /// </summary>
        bool WearAsBuilt(Transform m, int worn)
        {
            if (life == null || life.worn == null || worn >= life.worn.Length || life.worn[worn] == null) return false;
            var built = life.worn[worn].transform;
            var home = m.parent;
            m.SetParent(built.parent, false);
            m.localPosition = built.localPosition;
            m.localRotation = built.localRotation;
            m.localScale = built.localScale;
            m.SetParent(home, true);
            return true;
        }

        /// <summary>The strap goes over the helmet when there is one, else straight round the head.</summary>
        void FitStrap()
        {
            if (strapHelmet == null || strapBare == null) return;
            strapHelmet.SetActive(helmet.activeSelf);
            strapBare.SetActive(!helmet.activeSelf);
        }

        static Transform Dress(GameObject model, Transform parent, string name, Material mat)
        {
            var m = Instantiate(model, parent).transform;
            m.name = name;
            m.localPosition = Vector3.zero;
            m.localRotation = Quaternion.identity;
            foreach (var r in m.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
            return m;
        }

        void OnDestroy()
        {
            goggleColour?.Dispose();
            skiColour?.Dispose();
        }

        void BuildNeckAndPoles(Material dark, Material metal)
        {
            // neck warmer: tube under the face
            var nw = Piece("Neck Warmer");
            // thick tube wrapped around the measured neck, reaching up to the chin
            const float th = 0.03f;
            float nrx = neckB.extents.x - th, nrz = neckB.extents.z - th;
            // follows the neck: starts at the neck centre and tilts with the skier's forward lean
            nw.localPosition = neckPoint + neckAxis * -0.04f;
            nw.localRotation = Quaternion.FromToRotation(Vector3.up, neckAxis);
            float h0 = 0f, h1 = 0.11f;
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
                float sy = Mathf.Min(s, h1 / Mathf.Max(0.01f, mb.size.y));   // at most 11 cm tall: stays under the mouth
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

            // poles (indoors): both in the left hand (the right stays free to wave), hanging straight down to the floor.
            // Built around the grip; LateUpdate keeps that origin in the hand without turning them with the wrist.
            var po = Piece("Poles");
            po.localPosition = transform.InverseTransformPoint(WorldAnchor(Part.HandL));
            float floor = -po.localPosition.y;
            for (int k = 0; k < 2; k++)
            {
                var grip = new Vector3(0, 0, (k - 0.5f) * 0.045f);
                var tip = new Vector3(0, floor, grip.z);
                Prim(PrimitiveType.Cylinder, po, (grip + tip) * 0.5f, new Vector3(0.022f, -floor * 0.5f, 0.022f), metal);
                Prim(PrimitiveType.Cylinder, po, grip + Vector3.up * 0.02f, new Vector3(0.04f, 0.07f, 0.04f), poleGripMat);
                Prim(PrimitiveType.Cylinder, po, tip + Vector3.up * 0.1f, new Vector3(0.1f, 0.006f, 0.1f), dark);
            }
            poles = po.gameObject;
            BuildCarriedSkis(dark);
        }

        [Header("Carried skis (under the left arm; tweak live in Play mode)")]
        [Tooltip("Sideways position as a share of the arm's x there (1 = in the arm, smaller = toward the body).")]
        public float carryInward = 1.1f;
        [Tooltip("How far the left arm is held out from the body over the skis (degrees).")]
        public float carryArmOut = 24f;
        [Tooltip("How far down the upper arm the skis are clamped (0 = shoulder, 1 = elbow).")]
        [Range(0f, 1.2f)] public float carryDown = 0.9f;
        [Tooltip("How far below the arm's bone the skis sit (m): under the sleeve, not through it.")]
        public float carryBelow = 0.13f;
        [Tooltip("Forward (+) / back (-) from the arm.")]
        public float carryZ = 0f;
        [Tooltip("Tips down (degrees).")]
        public float carryPitch = 9f;
        [Tooltip("Tips outward to the left (degrees).")]
        public float carryYaw = 14f;
        [Tooltip("Roll about the skis' length (degrees): 0 = on edge.")]
        public float carryRoll = 0f;
        [Tooltip("Share of the ski length in front of the armpit (the rest sticks out behind).")]
        [Range(0.1f, 0.9f)] public float carryFront = 0.5f;

        Transform carryRoot, carryPlanks;
        float carryLen;

        /// <summary>
        /// Indoors you don't wear skis: the pair (base to base, on edge) is tucked under the left arm in the armpit,
        /// between the upper arm and the body, nearly level, tips forward, most of the length behind.
        /// Tools/gear skis (plain planks without the model); the feet skis (skis_1) stay hidden. Placement: carry* fields.
        /// </summary>
        void BuildCarriedSkis(Material dark)
        {
            carryRoot = Piece("Carried Skis");
            carryPlanks = new GameObject("Planks").transform;
            carryPlanks.SetParent(carryRoot, false);
            float floorY = 0f;
            float headTop = Mathf.Max(hatB.max.y, faceB.max.y);
            const float w = 0.075f, th = 0.022f;
            carryLen = Mathf.Clamp((headTop - floorY) * 0.9f, 0.7f, 1.2f);
            float half = carryLen * 0.5f;
            if (skisModel != null)
            {
                skiColour = new GearPaint(makeMat(Color.white), skisPaint);
                Dress(skisModel, carryPlanks, "Skis Model", skiColour.Mat).localScale *= carryLen / 1.2f;   // modelled 1.2 m long
            }
            else BuildPlanks(half, w, th, dark);
            PlaceCarriedSkis();
            carriedSkis = carryRoot.gameObject;
            carriedSkis.SetActive(false);
            Debug.Log("SKIER_OUTFIT carried skis (armpit): len=" + carryLen.ToString("0.00") + " hand=" + anchor[Part.HandL] + " chest=" + anchor[Part.Chest]);
        }

        void BuildPlanks(float half, float w, float th, Material dark)
        {
            var mat = skis != null && skis.sharedMaterial != null ? skis.sharedMaterial : makeMat(new Color(0.9f, 0.2f, 0.25f));
            for (int k = 0; k < 2; k++)
            {
                float x = (k - 0.5f) * (th + 0.004f);
                Prim(PrimitiveType.Cube, carryPlanks, new Vector3(x, 0, 0), new Vector3(th, w, half * 2f), mat);
                float bend = k == 0 ? -25f : 25f;   // tip curls bend away from each other
                Prim(PrimitiveType.Cube, carryPlanks, new Vector3(x + (k == 0 ? -0.012f : 0.012f), 0, half + 0.03f), new Vector3(th, w * 0.9f, 0.08f), mat, Quaternion.Euler(0, bend, 0));
            }
            Prim(PrimitiveType.Cube, carryPlanks, new Vector3(0, 0, -0.05f), new Vector3(th * 2f + 0.03f, w * 1.1f, 0.18f), dark);   // bindings
            Prim(PrimitiveType.Cube, carryPlanks, new Vector3(0, 0, half * 0.5f), new Vector3(th * 2f + 0.02f, w * 1.15f, 0.03f), dark); // strap
        }

        /// <summary>Applies the carry* fields (called every frame while the skis are shown, so Inspector edits show live).</summary>
        void PlaceCarriedSkis()
        {
            if (carryRoot == null) return;
            // clamped between the upper arm and the body, under the armpit
            var shoulder = transform.InverseTransformPoint(armL.position);
            var elbow = transform.InverseTransformPoint(forearmL.position);
            var on = Vector3.LerpUnclamped(shoulder, elbow, carryDown);
            var at = new Vector3(on.x * carryInward, on.y - carryBelow, on.z + carryZ);
            carryRoot.position = transform.TransformPoint(at);
            carryRoot.rotation = transform.rotation * Quaternion.Euler(carryPitch, -carryYaw, carryRoll);
            carryPlanks.localPosition = new Vector3(0, 0, (carryFront - 0.5f) * carryLen);
            anchorBone[Part.Carry] = carryRoot;
            anchor[Part.Carry] = Vector3.zero;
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

            // glow marker (where to drop an item)
            glowMat = new Material(sparkleMat);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Part Glow";
            q.transform.SetParent(transform, false);
            q.GetComponent<Renderer>().sharedMaterial = glowMat;
            glowQuad = q.transform;
            q.SetActive(false);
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

        /// <summary>Back to the plain base layer: no skis, bare hands, no gear.</summary>
        public void ResetPlain()
        {
            if (!EnsureReady()) return;
            Tint(Region.Jacket, Thermal);
            Tint(Region.Pants, Leggings);
            Tint(Region.Trim, Thermal);
            Tint(Region.Gloves, skin);
            Tint(Region.Boots, Sock);
            bootsOn = false;
            Tint(Region.Hat, hairColor);
            TuckHair(false);
            life.Express(KidLife.Face.Neutral, 0);
            if (skis != null) skis.enabled = false;   // never on the feet indoors
            if (carriedSkis != null) carriedSkis.SetActive(false);
            helmet.SetActive(false);
            goggles.SetActive(false);
            neckWarmer.SetActive(false);
            poles.SetActive(false);
            Highlight(null);
            transform.localScale = baseScale;
            YawOffset = Hop = PushAmount = 0;
            StopAllCoroutines();
        }

        /// <summary>A hello as the dressing starts.</summary>
        public void Wave()
        {
            if (EnsureReady()) life.Play("Wave");
        }

        /// <summary>Show a correct item on the skier.</summary>
        public void Equip(GearItem it)
        {
            if (!EnsureReady()) return;
            Color c = it.tint;
            switch (it.label)
            {
                case "Jacket": Tint(Region.Jacket, c); Tint(Region.Trim, Color.white); break;
                case "Snow Pants": Tint(Region.Pants, c); break;
                case "Ski Gloves": Tint(Region.Gloves, c); break;
                case "Ski Boots": bootsOn = true; Tint(Region.Boots, c); break;
                case "Ski Socks": if (!bootsOn) Tint(Region.Boots, c); break;
                case "Skis": skiColour?.SetTint(c); if (carriedSkis != null) carriedSkis.SetActive(true); break;   // carried, not worn
                case "Helmet": SetColor(helmetMat, c); helmet.SetActive(true); TuckHair(true); FitStrap(); break;
                case "Goggles": goggleColour?.SetTint(c); goggles.SetActive(true); FitStrap(); break;
                case "Neck Warmer": SetColor(neckMat, c); neckWarmer.SetActive(true); break;
                case "Poles": SetColor(poleGripMat, c); poles.SetActive(true); break;
                // "Hand Warmers" go inside the gloves: nothing to show
            }
        }

        /// <summary>Take an item back off the skier (it went back into the wardrobe).</summary>
        public void Unequip(GearItem it)
        {
            if (!EnsureReady()) return;
            switch (it.label)
            {
                case "Jacket": Tint(Region.Jacket, Thermal); Tint(Region.Trim, Thermal); break;
                case "Snow Pants": Tint(Region.Pants, Leggings); break;
                case "Ski Gloves": Tint(Region.Gloves, skin); break;
                case "Ski Boots": bootsOn = false; Tint(Region.Boots, Sock); break;
                case "Ski Socks": if (!bootsOn) Tint(Region.Boots, Sock); break;
                case "Skis": if (carriedSkis != null) carriedSkis.SetActive(false); break;
                case "Helmet": helmet.SetActive(false); TuckHair(false); FitStrap(); break;
                case "Goggles": goggles.SetActive(false); break;
                case "Neck Warmer": neckWarmer.SetActive(false); break;
                case "Poles": poles.SetActive(false); break;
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
                case "Ski Gloves": case "Knit Mittens": case "Hand Warmers": return Part.HandR;
                case "Poles": return Part.HandL;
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

        Vector3 WorldAnchor(Part p) => anchorBone[p].TransformPoint(anchor[p]);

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
                for (float t = 0; t < 1f; t += GameClock.DeltaTime / 0.35f)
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
            life.Express(KidLife.Face.Happy, 1.1f);
            StartCoroutine(Squash());
            StartCoroutine(Push());
            onArrive?.Invoke();
        }

        IEnumerator Squash()
        {
            for (float t = 0; t < 1f; t += GameClock.DeltaTime / 0.3f)
            {
                float k = Mathf.Sin(t * Mathf.PI) * (1f - t);
                transform.localScale = new Vector3(baseScale.x * (1f - 0.06f * k), baseScale.y * (1f + 0.1f * k), baseScale.z * (1f - 0.06f * k));
                yield return null;
            }
            transform.localScale = baseScale;
        }

        IEnumerator Push()
        {
            for (float t = 0; t < 1f; t += GameClock.DeltaTime / 0.5f)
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
            life.Express(KidLife.Face.Surprised, 0.9f);
            StartCoroutine(ShakeRoutine());
        }

        IEnumerator ShakeRoutine()
        {
            for (float t = 0; t < 0.6f; t += GameClock.DeltaTime)
            {
                // "no" wiggle inside a sine envelope: starts and ends at rest (no full-speed kick on the first frame)
                YawOffset = Mathf.Sin(t * 16f) * 9f * Mathf.Sin(Mathf.PI * t / 0.6f);
                yield return null;
            }
            YawOffset = 0;
        }

        /// <summary>All done: wave and confetti, then call back (results screen). No hop, spin or two-armed cheer:
        /// they flung the poles about and dropped the skis.</summary>
        public void Finale(Action done)
        {
            if (!EnsureReady()) { done?.Invoke(); return; }
            Highlight(null);
            life.Express(KidLife.Face.Happy, 3f);
            life.Play("Wave");
            StartCoroutine(FinaleRoutine(done));
        }

        IEnumerator FinaleRoutine(Action done)
        {
            Burst(confetti, WorldAnchor(Part.Head) + Vector3.up * 0.4f, 90);
            yield return GameClock.Wait(1.4f);
            Burst(sparkle, WorldAnchor(Part.Chest), 40);
            yield return GameClock.Wait(0.35f);
            done?.Invoke();
        }

        /// <summary>The arm lifts out over the skis in this long (in one frame it popped).</summary>
        const float ArmOutSeconds = 0.45f;
        float armEase;

        /// <summary>After the clip has posed the arm: hold it out over the skis, put them under it, hang the poles.</summary>
        void LateUpdate()
        {
            if (!ready) return;
            bool carrying = carriedSkis != null && carriedSkis.activeSelf;
            armEase = Mathf.MoveTowards(armEase, carrying ? 1f : 0f, GameClock.DeltaTime / ArmOutSeconds);
            if (armEase > 0f)
            {
                float side = Mathf.Sign(transform.InverseTransformPoint(armL.position).x);
                armL.rotation = Quaternion.AngleAxis(side * carryArmOut * Mathf.SmoothStep(0f, 1f, armEase), transform.forward) * armL.rotation;
            }
            if (carrying) PlaceCarriedSkis();
            if (poles != null && poles.activeSelf) poles.transform.position = WorldAnchor(Part.HandL);
        }

        void Update()
        {
            if (!ready) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(GameClock.Time * 7f);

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
                redFlash -= GameClock.DeltaTime;
                if (flashRegion.HasValue)
                    SetEmission(flashRegion.Value, redFlash > 0 ? new Color(1f, 0.1f, 0.1f) * (redFlash / 0.6f) : Color.black);
            }
        }
    }
}
