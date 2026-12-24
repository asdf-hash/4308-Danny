using System.Collections.Generic;
using System.IO;
using SkiSafe;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Real lift models for the lift scene builders, baked once per build into mesh assets in chair / wheel space
/// (Assets/Personal/Generated/Lift) so 30 chairs share two meshes and nothing depends on the import transforms:
///   • the user's "assembled chairlift" prefab (chairlift.fbx + "pivot" + safetybar.obj): the chair body in chair space
///     (origin = cable grip, +Z = riding direction) scaled by <see cref="ChairScale"/>, its thin hanger lengthened so the
///     seat sits <see cref="LiftChairGeo.SeatTopY"/> under the grip (the model's hanger is only ~1.05 m); our own safety
///     bar (safety_bar.fbx, the chair's chamfered beams + seat-red pads) in "Safety Bar" pivot space with its arm along +Z, so <see cref="LiftChairs.SetBar"/> (rotation about X) drives it;
///   • bullwheel.obj split into the spinning wheel (rim centred on the origin, rim radius = the cable loop's) and its
///     static support arm.
/// Measured model numbers (native units, after the import rotation): see the constants below.
/// </summary>
public static class LiftModels
{
    const string Models = "Assets/Imported/Models/";
    const string ChairPrefab = Models + "assembled chairlift.prefab";
    const string BarModel = "Assets/Personal/Models/Lift/safety_bar.fbx";   // Tools/lift/make_safety_bar.py
    const string WheelObj = Models + "bullwheel.obj";
    const string OutDir = "Assets/Personal/Generated/Lift";

    /// <summary>Chair model → world scale: 1.88 m wide model → 2.35 m (a real quad chair, four 0.375 m seats).</summary>
    public const float ChairScale = LiftChairGeo.ModelScale;
    // chair model, native (prefab root at the origin): top of the hanger clamp, seat surface, where the hanger gets lengthened
    static readonly Vector3 GripNative = new Vector3(0f, 1.20f, 0.04f);
    const float SeatTopNative = 0.15f, StretchAboveY = 0.97f;
    /// <summary>Extra hanger length (chair space) so the seat sits at LiftChairGeo.SeatTopY under the grip.</summary>
    public static float HangerStretch => -LiftChairGeo.SeatTopY - (GripNative.y - SeatTopNative) * ChairScale;

    // bull wheel model, native: the wheel ring + hub is everything above this height (the support arm is below)
    const float WheelSplitY = 0.92f;

    public class Chair { public Mesh body, bar; public Material[] bodyMats, barMats; public Vector3 pivot; public float arm; }
    public class Wheel { public Mesh wheel, support; public Material mat; public float scale; public Bounds supportBounds; }

    static Chair chair;
    static Wheel wheel;

    /// <summary>Forget the baked meshes (each scene build re-bakes from the current models).</summary>
    public static void Reset() { chair = null; wheel = null; }

    public static Chair GetChair()
    {
        if (chair != null && chair.body != null) return chair;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChairPrefab);
        if (prefab == null) throw new System.Exception(ChairPrefab + " not found");
        var go = (GameObject)Object.Instantiate(prefab);
        try
        {
            go.transform.position = Vector3.zero;
            var bodyMf = go.GetComponent<MeshFilter>();
            if (bodyMf == null) throw new System.Exception("assembled chairlift: needs a mesh on the root");
            float stretch = HangerStretch;
            Vector3 ToChair(Vector3 w) { var c = (w - GripNative) * ChairScale; if (w.y <= StretchAboveY) c.y -= stretch; return c; }

            var c = new Chair();
            c.body = Bake(bodyMf, w => ToChair(w), "Chair Body", null, ChairPart, 2);
            // the prefab's own safety bar is not used (its low pivot swung the crossbar through the riders and a longer
            // copy floated off the frame): safety_bar.fbx is made to measure, clamped onto the side frames
            c.pivot = new Vector3(0, LiftChairGeo.BarPivotY, LiftChairGeo.BarPivotZ);
            c.bar = BakeBar();
            c.arm = c.bar.GetSubMesh(1).bounds.center.z;   // the pads sit on the crossbar
            c.bodyMats = new[]
            {
                LiftPropsBuilder.Mat("Lift Chair Seat", SeatColour, 0.3f),                 // submesh 0: cushions + backrest
                LiftPropsBuilder.Mat("Lift Chair Frame", FrameColour, 0.5f, 0.6f),         // submesh 1: frame, armrests, hanger, grip
            };
            c.barMats = new[] { c.bodyMats[1], c.bodyMats[0] };   // the chair's own materials: beams = frame, pads = seats
            Check("bar pivot y", c.pivot.y, LiftChairGeo.BarPivotY);
            Check("bar pivot z", c.pivot.z, LiftChairGeo.BarPivotZ);
            Check("bar arm", c.arm, LiftChairGeo.BarArm);
            Debug.Log($"LIFT_MODELS chair: scale {ChairScale}, hanger +{stretch:F2} m, bar hinge {c.pivot:F3} (x ±{LiftChairGeo.BarHalfWidth:F3}), arm {c.arm:F3}");
            chair = c;
            return c;
        }
        finally { Object.DestroyImmediate(go); }
    }

    public static Wheel GetWheel(float rimRadius)
    {
        if (wheel != null && wheel.wheel != null && Mathf.Approximately(wheel.scale * NativeRim, rimRadius)) return wheel;
        var obj = AssetDatabase.LoadAssetAtPath<GameObject>(WheelObj);
        if (obj == null) throw new System.Exception(WheelObj + " not found");
        var mf = obj.GetComponentInChildren<MeshFilter>();
        var m = mf.sharedMesh;
        var v = m.vertices;
        // wheel part bounds (x across, z along) → rim centre and radius
        Vector3 mn = Vector3.one * 1e9f, mx = -mn;
        foreach (var p in v) if (p.y > WheelSplitY) { mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p); }
        NativeRim = (mx.x - mn.x) * 0.5f;
        var centre = new Vector3((mn.x + mx.x) * 0.5f, (mn.y + mx.y) * 0.5f, (mn.z + mx.z) * 0.5f);
        var w = new Wheel { scale = rimRadius / NativeRim };
        float s = w.scale;
        System.Func<Vector3, Vector3> local = p => (p - centre) * s;
        w.wheel = Bake(mf, local, "Bull Wheel", tri => tri.y > WheelSplitY);
        w.support = Bake(mf, local, "Bull Wheel Support", tri => tri.y <= WheelSplitY);
        w.supportBounds = w.support.bounds;
        w.mat = PbrMaterial("Lift Bull Wheel", Models + "bullwheel_texture_");
        Debug.Log($"LIFT_MODELS wheel: native rim r {NativeRim:F3} at {centre:F3}, scale {s:F2}, support bounds {w.supportBounds.min:F2}..{w.supportBounds.max:F2}");
        wheel = w;
        return w;
    }
    static float NativeRim = 1f;

    /// <summary>Seat cushions, backrest and safety bar pads: chairlift red (like the terminal housings).</summary>
    public static readonly Color SeatColour = new Color(0.78f, 0.16f, 0.14f);
    /// <summary>Frame, armrests, hanger, grip and safety bar: light galvanised steel.</summary>
    public static readonly Color FrameColour = new Color(0.68f, 0.7f, 0.72f);
    /// <summary>Wheel pedestal and housing post: charcoal metal next to the grey bull wheel.</summary>
    public static readonly Color PedestalColour = new Color(0.22f, 0.23f, 0.26f);

    /// <summary>
    /// Chair regions per hard-edged face patch (whole patches, so no face is split; native chair space, metres):
    /// 0 = upholstery: seat cushions, backrests and the seat pans under them (below the top of the backrests, y 0.5,
    /// inside the outer side frames); 1 = metal: outer side frames, the top frame bar, hanger and grip.
    /// </summary>
    static int ChairPart(Bounds patch)
    {
        if (Mathf.Abs(patch.center.x) > 0.8f) return 1;                 // outer side frames / armrest posts
        if (patch.max.y > 0.5f) return 1;                                // top frame bar, hanger, grip
        return 0;                                                        // cushions, backrests and the seat pans under them
    }

    static void Check(string what, float baked, float geo)
    {
        if (Mathf.Abs(baked - geo) > 0.02f)
            Debug.LogWarning($"LIFT_MODELS {what}: model {baked:F3} vs LiftChairGeo {geo:F3}; update LiftChairGeo to the model");
    }


    /// <summary>
    /// Copies a mesh through a point map (from the filter's world space) into a mesh asset, keeping uvs; normals
    /// follow the inverse-transpose of the import transform (the bar has a non-uniform scale); optional triangle filter
    /// on the triangle's native centroid.
    /// </summary>
    static Mesh Bake(MeshFilter mf, System.Func<Vector3, Vector3> map, string name, System.Func<Vector3, bool> keep = null,
                     System.Func<Bounds, int> part = null, int parts = 1)
    {
        var src = mf.sharedMesh;
        var tr = mf.transform;
        var nm = tr.localToWorldMatrix.inverse.transpose;
        var v = src.vertices; var n = src.normals; var uv = src.uv; var tris = src.triangles;
        // face patches: triangles joined by shared (unwelded) vertices, i.e. split at hard edges; each patch gets one part
        int[] patchPart = null;
        if (part != null)
        {
            var par = new int[v.Length];
            for (int i = 0; i < par.Length; i++) par[i] = i;
            int Find(int x) { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; }
            for (int i = 0; i < tris.Length; i += 3) { int a = Find(tris[i]); par[Find(tris[i + 1])] = a; par[Find(tris[i + 2])] = a; }
            var bounds = new Dictionary<int, Bounds>();
            for (int i = 0; i < tris.Length; i++)
            {
                int root = Find(tris[i]);
                var w = tr.TransformPoint(v[tris[i]]);
                if (bounds.TryGetValue(root, out var b)) { b.Encapsulate(w); bounds[root] = b; } else bounds[root] = new Bounds(w, Vector3.zero);
            }
            var rootPart = new Dictionary<int, int>();
            var perPart = new int[parts];
            foreach (var kv in bounds) { int pp = Mathf.Clamp(part(kv.Value), 0, parts - 1); rootPart[kv.Key] = pp; perPart[pp]++; }
            patchPart = new int[v.Length];
            for (int i = 0; i < v.Length; i++) patchPart[i] = rootPart.TryGetValue(Find(i), out var q) ? q : 0;
            Debug.Log("LIFT_MODELS " + name + " face patches per part: " + string.Join(" / ", perPart));
        }
        var remap = new Dictionary<int, int>();
        var ov = new List<Vector3>(); var on = new List<Vector3>(); var ouv = new List<Vector2>();
        var ot = new List<int>[parts]; for (int k = 0; k < parts; k++) ot[k] = new List<int>();
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector3 centroid = tr.TransformPoint((v[tris[i]] + v[tris[i + 1]] + v[tris[i + 2]]) / 3f);   // native (import-fixed) space
            if (keep != null && !keep(centroid)) continue;
            int sub = patchPart != null ? patchPart[tris[i]] : 0;   // all three vertices are in one patch
            for (int k = 0; k < 3; k++)
            {
                int vi = tris[i + k];
                if (!remap.TryGetValue(vi, out int o))
                {
                    o = ov.Count; remap[vi] = o;
                    ov.Add(map(tr.TransformPoint(v[vi])));
                    if (n.Length > 0) on.Add(nm.MultiplyVector(n[vi]).normalized);
                    if (uv.Length > 0) ouv.Add(uv[vi]);
                }
                ot[sub].Add(o);
            }
        }
        var m = new Mesh { name = name };
        m.indexFormat = ov.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        m.SetVertices(ov);
        if (on.Count == ov.Count) m.SetNormals(on); else m.RecalculateNormals();
        if (ouv.Count == ov.Count) m.SetUVs(0, ouv);
        m.subMeshCount = parts;
        for (int k = 0; k < parts; k++) m.SetTriangles(ot[k], k);
        if (parts > 1) Debug.Log("LIFT_MODELS " + name + " triangles per part: " + string.Join(" / ", System.Array.ConvertAll(ot, l => (l.Count / 3).ToString())));
        m.RecalculateBounds();
        if (ouv.Count == ov.Count) m.RecalculateTangents();
        return SaveMesh(m, OutDir + "/" + name + ".asset");
    }

    static Mesh SaveMesh(Mesh m, string path)
    {
        EnsureDir();
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null) { AssetDatabase.CreateAsset(m, path); return m; }
        // refill through the Mesh API: CopySerialized keeps the old vertex buffer on the GPU, so a changed model draws
        // as torn pieces of the previous one until the editor restarts
        existing.Clear();
        existing.indexFormat = m.indexFormat;
        existing.SetVertices(m.vertices);
        existing.SetNormals(m.normals);
        existing.SetTangents(m.tangents);
        existing.SetUVs(0, m.uv);
        existing.subMeshCount = m.subMeshCount;
        for (int k = 0; k < m.subMeshCount; k++) existing.SetTriangles(m.GetTriangles(k), k);
        existing.RecalculateBounds();
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(m);
        return existing;
    }

    static void EnsureDir()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Personal/Generated")) AssetDatabase.CreateFolder("Assets/Personal", "Generated");
        if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder("Assets/Personal/Generated", "Lift");
    }

    /// <summary>
    /// URP Lit from a PBR texture set (prefix + diffuse / normal / metallic / roughness .png): diffuse → base map,
    /// normal → normal map (import type set to Normal map), metallic (R) + 1 − roughness (A) packed into a generated
    /// metallic-smoothness map.
    /// </summary>
    static Material PbrMaterial(string name, string prefix)
    {
        const string matDir = "Assets/Personal/Materials";
        if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder("Assets/Personal", "Materials");
        string path = matDir + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }

        var normalPath = prefix + "normal.png";
        if (AssetImporter.GetAtPath(normalPath) is TextureImporter ni && ni.textureType != TextureImporterType.NormalMap)
        { ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport(); }
        var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "diffuse.png");
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
        var ms = MetallicSmoothness(prefix + "metallic.png", prefix + "roughness.png", OutDir + "/" + name + " MetallicSmoothness.png");

        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_BaseMap", baseMap);
        if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.SetFloat("_BumpScale", 1f); mat.EnableKeyword("_NORMALMAP"); }
        if (ms != null)
        {
            mat.SetTexture("_MetallicGlossMap", ms);
            mat.SetFloat("_Smoothness", 1f);            // × map alpha
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        if (baseMap == null) Debug.LogWarning("LIFT_MODELS " + name + ": no diffuse texture at " + prefix + "diffuse.png");
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Packs metallic (R) and smoothness = 1 − roughness (A) at up to 1024 px; reads the PNG files directly (no GPU in batchmode).</summary>
    static Texture2D MetallicSmoothness(string metallicPath, string roughnessPath, string outPath)
    {
        if (!File.Exists(metallicPath) || !File.Exists(roughnessPath)) return null;
        if (!File.Exists(outPath) || File.GetLastWriteTimeUtc(outPath) < File.GetLastWriteTimeUtc(metallicPath) || File.GetLastWriteTimeUtc(outPath) < File.GetLastWriteTimeUtc(roughnessPath))
        {
            var metal = new Texture2D(2, 2); metal.LoadImage(File.ReadAllBytes(metallicPath));
            var rough = new Texture2D(2, 2); rough.LoadImage(File.ReadAllBytes(roughnessPath));
            int size = Mathf.Min(1024, Mathf.Max(metal.width, rough.width));
            var o = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float m = metal.GetPixelBilinear(u, v).r, s = 1f - rough.GetPixelBilinear(u, v).r;
                    px[y * size + x] = new Color(m, m, m, s);
                }
            o.SetPixels(px);
            EnsureDir();
            File.WriteAllBytes(outPath, o.EncodeToPNG());
            Object.DestroyImmediate(metal); Object.DestroyImmediate(rough); Object.DestroyImmediate(o);
            AssetDatabase.ImportAsset(outPath);
            if (AssetImporter.GetAtPath(outPath) is TextureImporter ti)
            {
                ti.sRGBTexture = false;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
                ti.SaveAndReimport();
            }
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
    }

    /// <summary>A chair: body + "Safety Bar" pivot (rotated about X by SetBar) with the bar mesh; local origin = cable grip.</summary>
    public static Transform BuildChair(Transform parent, string name, out Transform barPivot)
    {
        var c = GetChair();
        var ch = new GameObject(name).transform;
        ch.SetParent(parent, false);
        Part("Chair Body", ch, c.body, c.bodyMats);
        barPivot = new GameObject("Safety Bar").transform;
        barPivot.SetParent(ch, false);
        barPivot.localPosition = c.pivot;
        barPivot.localRotation = Quaternion.Euler(LiftChairGeo.BarUpDeg, 0, 0);
        Part("Safety Bar Model", barPivot, c.bar, c.barMats);
        return ch;
    }

    /// <summary>
    /// The bull wheel at <paramref name="centre"/> (cable height): a spinning "Bull Wheel" (returned, rotated by
    /// LiftChairs about Y) and a static "Bull Wheel Support" arm on a "Wheel Pedestal" from <paramref name="groundY"/>.
    /// The support arm points +Z, between the lines toward the lift.
    /// </summary>
    public static Transform BuildWheel(Transform parent, Vector3 centre, float rimRadius, float groundY)
    {
        var pedestalMat = PedestalMaterial;
        var w = GetWheel(rimRadius);
        var spin = new GameObject("Bull Wheel").transform;
        spin.SetParent(parent, false);
        spin.localPosition = centre;
        Part("Bull Wheel Model", spin, w.wheel, new[] { w.mat });
        var support = Part("Bull Wheel Support", parent, w.support, new[] { w.mat }).transform;
        support.localPosition = centre;
        var b = w.supportBounds;
        float baseY = centre.y + b.min.y;
        if (baseY - groundY > 0.02f)
            LiftPropsBuilder.Prim(PrimitiveType.Cube, "Wheel Pedestal", parent,
                new Vector3(centre.x + b.center.x, (groundY + baseY) * 0.5f, centre.z + b.center.z),
                new Vector3(Mathf.Min(b.size.x, 0.6f), baseY - groundY, b.size.z), pedestalMat);   // narrower than the base plate: passing chairs clear it by ~1.5 cm only
        return spin;
    }

    /// <summary>Shared charcoal metal for the wheel pedestal and the housing posts.</summary>
    public static Material PedestalMaterial => LiftPropsBuilder.Mat("Lift Wheel Pedestal", PedestalColour, 0.4f, 0.5f);

    /// <summary>After a new safety_bar.fbx: refills the shared bar mesh in place, so scenes and lightmaps stay as they are. Batch: -executeMethod LiftModels.RebakeBar.</summary>
    [MenuItem("Ski Safe/Rebake Safety Bar Mesh")]
    public static void RebakeBar()
    {
        AssetDatabase.ImportAsset(BarModel, ImportAssetOptions.ForceUpdate);
        var m = BakeBar();
        AssetDatabase.SaveAssets();
        Debug.Log("LIFT_MODELS ok: safety bar mesh rebaked, " + m.vertexCount + " vertices");
    }

    /// <summary>
    /// The safety bar in hinge space (+Z = along the arm), submeshes 0 = steel, 1 = pads: a readable copy without the
    /// import transform (the clipping checks read its vertices).
    /// </summary>
    static Mesh BakeBar()
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(BarModel);
        if (fbx == null) throw new System.Exception(BarModel + " not found");
        var mf = fbx.GetComponentInChildren<MeshFilter>();
        var src = mf.sharedMesh;
        if (src.subMeshCount != 2) throw new System.Exception(BarModel + ": needs 2 material slots (steel, pads), has " + src.subMeshCount);
        var tr = mf.transform.localToWorldMatrix;
        var m = new Mesh { name = "Safety Bar" };
        m.SetVertices(System.Array.ConvertAll(src.vertices, v => tr.MultiplyPoint3x4(v)));
        m.SetNormals(System.Array.ConvertAll(src.normals, n => tr.MultiplyVector(n).normalized));
        m.subMeshCount = 2;
        for (int k = 0; k < 2; k++) m.SetTriangles(src.GetTriangles(k), k);
        m.RecalculateBounds();
        Check("bar half width", m.GetSubMesh(0).bounds.extents.x, LiftChairGeo.BarHalfWidth + 0.15f + 0.033f);   // + FLARE in make_safety_bar.py, half a beam
        return SaveMesh(m, OutDir + "/Safety Bar.asset");
    }

    static GameObject Part(string name, Transform parent, Mesh mesh, Material[] mats)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        return go;
    }
}
