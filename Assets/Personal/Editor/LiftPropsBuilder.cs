using System.Collections.Generic;
using SkiSafe;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Chairlift props for LiftSceneBuilder in clearly named GameObjects: the real chair and bull wheel models
/// (<see cref="LiftModels"/>: chairs with a separate "Safety Bar" pivot, a spinning "Bull Wheel") and primitive
/// placeholders for the rest: terminal housing, cable, towers, "Load Line" / "Wait Line" paint, "Load Sign" /
/// "Wait Sign" boards (localized labels), "Operator Hut" and a lane fence. Chair sizes come from <see cref="LiftChairGeo"/>.
/// </summary>
public static class LiftPropsBuilder
{
    const string MatDir = "Assets/Personal/Materials";

    public static Material Mat(string name, Color c, float smooth = 0.15f, float metal = 0f)
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Personal", "Materials");
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        EditorUtility.SetDirty(m);
        return m;
    }

    public static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, Quaternion? rot = null, bool shadows = true)
    {
        var go = GameObject.CreatePrimitive(t);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot ?? Quaternion.identity;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    /// <summary>A rod (cylinder) from a to b in the parent's space.</summary>
    public static GameObject Rod(string name, Transform parent, Vector3 a, Vector3 b, float thickness, Material m)
    {
        Vector3 d = b - a;
        return Prim(PrimitiveType.Cylinder, name, parent, (a + b) * 0.5f, new Vector3(thickness, d.magnitude * 0.5f, thickness), m,
                    Quaternion.FromToRotation(Vector3.up, d.normalized));
    }

    public static Transform Group(string name, Transform parent)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    /// <summary>The whole lift: terminal, cable, towers, chairs (driven by the returned LiftChairs).</summary>
    public static LiftChairs BuildLift(Transform root, LiftPath path, System.Func<float, float> groundAt, int chairCount)
    {
        var metal = Mat("Lift Metal", new Color(0.42f, 0.45f, 0.5f), 0.35f, 0.4f);
        var dark = Mat("Lift Dark", new Color(0.16f, 0.17f, 0.2f), 0.2f);
        var housing = Mat("Lift Housing", new Color(0.85f, 0.2f, 0.18f), 0.2f);

        var liftRoot = Group("Chairlift", root);
        var lift = liftRoot.gameObject.AddComponent<LiftChairs>();
        lift.Path = path;

        // bottom terminal: the bull wheel model (spinning wheel, static support arm on a pedestal), red housing over it
        LiftModels.Reset();
        var terminal = Group("Bottom Terminal", liftRoot);
        Vector3 c = path.WheelCentre;
        float r = path.WheelRadius;
        lift.bullWheel = LiftModels.BuildWheel(terminal, c, r, groundAt(c.z));
        Prim(PrimitiveType.Cylinder, "Housing Post", terminal, new Vector3(c.x, c.y + 0.3f, c.z), new Vector3(0.3f, 0.2f, 0.3f), LiftModels.PedestalMaterial);
        Prim(PrimitiveType.Cube, "Terminal Housing", terminal, new Vector3(c.x, c.y + 0.75f, c.z - 0.2f), new Vector3(r * 2f + 1.2f, 0.8f, r * 2f + 1.4f), housing);

        BuildCable(liftRoot, path, dark);
        BuildTowers(liftRoot, path, groundAt, metal, dark);

        var chairsRoot = Group("Chairs", liftRoot);
        var chairs = new List<Transform>();
        var bars = new List<Transform>();
        for (int i = 0; i < chairCount; i++)
        {
            var ch = LiftModels.BuildChair(chairsRoot, "Chair " + i.ToString("00"), out var barPivot);
            chairs.Add(ch);
            bars.Add(barPivot);
        }
        lift.chairs = chairs.ToArray();
        lift.bars = bars.ToArray();
        lift.Pose();
        return lift;
    }

    static void BuildCable(Transform parent, LiftPath p, Material m)
    {
        var cable = Group("Cable", parent);
        float flat = p.flatEndZ - p.wheelZ, across = Mathf.Abs(p.upX - p.downX);
        var ss = new List<float> { 0, flat, flat + p.climbLength, flat + p.climbLength + across, flat + 2 * p.climbLength + across, 2 * flat + 2 * p.climbLength + across };
        const int arcSegments = 16;
        float arcStart = ss[ss.Count - 1], arc = p.Length - arcStart;
        for (int k = 1; k <= arcSegments; k++) ss.Add(arcStart + arc * k / arcSegments);
        for (int i = 0; i + 1 < ss.Count; i++)
            Rod("Cable Segment", cable, p.Point(ss[i]), p.Point(ss[i + 1] - (i + 2 == ss.Count ? 0.0001f : 0f)), 0.035f, m);
    }

    static void BuildTowers(Transform parent, LiftPath p, System.Func<float, float> groundAt, Material metal, Material dark)
    {
        var towers = Group("Towers", parent);
        float midX = (p.upX + p.downX) * 0.5f;
        float halfSpan = Mathf.Abs(p.upX - p.downX) * 0.5f + 0.5f;
        int n = 0;
        foreach (float z in new[] { LiftChairGeo.FirstTowerZ, 30f, 50f, 72f, 96f, 122f })
        {
            var t = Group("Tower " + (++n), towers);
            float cableY = p.CableHeightAt(z);
            float baseY = groundAt(z) - 0.2f;
            float top = cableY + 0.45f;
            Prim(PrimitiveType.Cylinder, "Tower Pole", t, new Vector3(midX, (baseY + top) * 0.5f, z), new Vector3(0.45f, (top - baseY) * 0.5f, 0.45f), metal);
            Prim(PrimitiveType.Cube, "Tower Crossarm", t, new Vector3(midX, top, z), new Vector3(halfSpan * 2f, 0.22f, 0.3f), metal);
            foreach (float x in new[] { p.upX, p.downX })
                Prim(PrimitiveType.Cube, "Sheave Train", t, new Vector3(x, cableY + 0.12f, z), new Vector3(0.25f, 0.2f, 1.6f), dark);
        }
    }

    /// <summary>
    /// Loading area: the red load line across the lane, the blue wait line beside it (right side, along the riding
    /// direction, out of the chairs' path: skiers wait behind it facing the lane, let the chair in front pass, then
    /// slide in and turn onto the red line), signs (localized via LocLabel), the operator hut and a lane fence.
    /// </summary>
    /// <summary>Blue wait line: x beside the up line (right side) and its z range (ends just behind the red load line at z 0.08).</summary>
    public const float WaitLineX = 1.4f, WaitLineZ0 = -2.8f, WaitLineZ1 = -0.4f;

    public static void BuildLoadingArea(Transform root, LiftPath p, Vector3 camPos)
    {
        var area = Group("Loading Area", root);
        var red = Mat("Lift Load Line", new Color(0.9f, 0.22f, 0.2f), 0.1f);
        var blue = Mat("Lift Wait Line", new Color(0.2f, 0.45f, 0.9f), 0.1f);
        var wood = Mat("Lift Wood", new Color(0.55f, 0.38f, 0.22f), 0.1f);
        var board = Mat("Lift Sign Board", new Color(0.97f, 0.97f, 0.95f), 0.1f);
        var hutMat = Mat("Lift Hut", new Color(0.62f, 0.3f, 0.2f), 0.1f);
        var roof = Mat("Lift Hut Roof", new Color(0.25f, 0.27f, 0.32f), 0.2f);
        var glass = Mat("Lift Hut Window", new Color(0.35f, 0.6f, 0.85f), 0.8f);
        var rope = Mat("Lift Rope", new Color(1f, 0.55f, 0.12f), 0.1f);

        float lane = LiftChairGeo.Width * 0.5f + 0.15f;
        Prim(PrimitiveType.Cube, "Load Line", area, new Vector3(p.upX, 0.006f, 0.08f), new Vector3(lane * 2f, 0.012f, 0.14f), red, null, false);
        // wait line: beside the lane on the right (+X), running along Z from WaitLineZ0 to just behind the red line
        float waitZ0 = WaitLineZ0, waitZ1 = WaitLineZ1;
        Prim(PrimitiveType.Cube, "Wait Line", area, new Vector3(p.upX + WaitLineX, 0.006f, (waitZ0 + waitZ1) * 0.5f), new Vector3(0.14f, 0.012f, waitZ1 - waitZ0), blue, null, false);
        // Signs stand off the lane like roadside signs, never between a camera and the kid / instructor / chair
        // (checked by projecting into the main, look-back and ride shots, portrait and landscape):
        // LOAD on the far (left) side just ahead of the load line, in the gap before the returning chairs (x -3.2);
        // the cameras look across it, so it sits behind the action. WAIT just past the back end of the wait line,
        // between the lane fence and the operator hut, behind the waiting kid and instructor in every shot (also
        // the wait camera's).
        Sign(area, "Load Sign", new Vector3(p.upX - 1.9f, 0, 1.0f), "lift_on.sign.load", "LOAD HERE", red, wood, board, camPos);
        Sign(area, "Wait Sign", new Vector3(p.upX + 2.2f, 0, -3.3f), "lift_on.sign.wait", "WAIT HERE", blue, wood, board, camPos);

        var hut = Group("Operator Hut", area);
        hut.localPosition = new Vector3(3.6f, 0, -4.6f);
        hut.localRotation = Quaternion.Euler(0, -90f, 0);   // window and door face the lane
        Prim(PrimitiveType.Cube, "Hut Walls", hut, new Vector3(0, 1.1f, 0), new Vector3(2f, 2.2f, 1.8f), hutMat);
        Prim(PrimitiveType.Cube, "Hut Roof", hut, new Vector3(0, 2.32f, 0), new Vector3(2.4f, 0.24f, 2.2f), roof);
        Prim(PrimitiveType.Cube, "Hut Window", hut, new Vector3(0, 1.4f, 0.91f), new Vector3(1.3f, 0.7f, 0.02f), glass, null, false);
        Prim(PrimitiveType.Cube, "Hut Door", hut, new Vector3(-0.98f, 0.9f, 0.3f), new Vector3(0.6f, 1.7f, 0.06f), Mat("Lift Hut Door", Color.white, 0.2f), Quaternion.Euler(0, 90, 0), false);

        var fence = Group("Lane Fence", area);
        float fx = p.upX + lane + 0.35f;
        for (float z = -7.5f; z <= -3.5f; z += 2f)
            Prim(PrimitiveType.Cylinder, "Fence Post", fence, new Vector3(fx, 0.5f, z), new Vector3(0.06f, 0.5f, 0.06f), rope);
        Rod("Fence Rope", fence, new Vector3(fx, 0.9f, -7.5f), new Vector3(fx, 0.9f, -3.5f), 0.025f, rope);
    }

    static void Sign(Transform parent, string name, Vector3 pos, string key, string english, Material stripe, Material post, Material board, Vector3 camPos)
    {
        var s = Group(name, parent);
        s.localPosition = pos;
        Vector3 away = pos - camPos; away.y = 0;
        s.localRotation = Quaternion.LookRotation(away.normalized);   // TMP text reads from its back (−Z) side: face away from the camera
        // small, low roadside board: 0.8 × 0.34 m, centre 1 m up (top 1.17 m)
        const float w = 0.8f, h = 0.34f, y = 1.0f;
        Prim(PrimitiveType.Cylinder, "Sign Post", s, new Vector3(0, y * 0.5f, 0.02f), new Vector3(0.06f, y * 0.5f, 0.06f), post);
        Prim(PrimitiveType.Cube, "Sign Board", s, new Vector3(0, y, 0), new Vector3(w, h, 0.04f), board);
        Prim(PrimitiveType.Cube, "Sign Stripe", s, new Vector3(0, y - h * 0.5f + 0.03f, -0.022f), new Vector3(w, 0.06f, 0.01f), stripe, null, false);
        var label = UiText.World(s, english, 0.1f, new Color(0.12f, 0.15f, 0.25f), new Vector2(0.5f, 0.5f));
        label.name = "Sign Label";
        label.transform.localPosition = new Vector3(0, y + 0.03f, -0.025f);
        label.rectTransform.sizeDelta = new Vector2(w - 0.06f, h - 0.1f);
        label.enableAutoSizing = true;
        label.fontSizeMin = 0.5f;
        label.fontSizeMax = label.fontSize;
        label.gameObject.AddComponent<LocLabel>().key = key;
    }
}
