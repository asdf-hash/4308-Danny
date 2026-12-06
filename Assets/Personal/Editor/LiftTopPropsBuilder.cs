using System.Collections.Generic;
using SkiSafe;
using UnityEngine;

/// <summary>
/// Placeholder top-station props for LiftOffSceneBuilder, all Unity primitives in clearly named GameObjects so real
/// models can replace them: "Top Terminal" (column, "Drive Housing", "Bull Wheel"), cable, towers, chairs (lesson 3's
/// <see cref="LiftPropsBuilder.BuildChair"/>, with their "Safety Bar" pivots), the "Unload Ramp" (deck, lip, slope,
/// edge markers, "Unload Line"), the "Raise Bar Sign" and "Unload Sign" (localized labels) and the "Operator Hut".
/// Layout from <see cref="LiftTopGeo"/>.
/// </summary>
public static class LiftTopPropsBuilder
{
    static Material Mat(string n, Color c, float s = 0.15f, float m = 0f) => LiftPropsBuilder.Mat(n, c, s, m);
    static GameObject Prim(PrimitiveType t, string n, Transform p, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null, bool shadows = true) =>
        LiftPropsBuilder.Prim(t, n, p, pos, scale, mat, rot, shadows);
    static Transform Group(string n, Transform p) => LiftPropsBuilder.Group(n, p);

    /// <summary>The whole lift for the top station: terminal, cable, towers down the hill, chairs (driven by the returned LiftChairs).</summary>
    public static LiftChairs BuildLift(Transform root, LiftPath path, int chairCount)
    {
        var metal = Mat("Lift Metal", new Color(0.42f, 0.45f, 0.5f), 0.35f, 0.4f);
        var dark = Mat("Lift Dark", new Color(0.16f, 0.17f, 0.2f), 0.2f);
        var seat = Mat("Lift Seat", new Color(0.18f, 0.36f, 0.72f), 0.25f);
        var bar = Mat("Lift Bar", new Color(0.98f, 0.72f, 0.12f), 0.3f);
        var housing = Mat("Lift Housing", new Color(0.85f, 0.2f, 0.18f), 0.2f);

        var liftRoot = Group("Chairlift", root);
        var lift = liftRoot.gameObject.AddComponent<LiftChairs>();
        lift.Path = path;

        // top terminal: column from the yard, a bigger red drive housing over the bull wheel
        var terminal = Group("Top Terminal", liftRoot);
        Vector3 c = path.WheelCentre;
        float baseY = LiftTopGeo.YardY, r = path.WheelRadius;
        float colTop = c.y + 0.7f;
        Prim(PrimitiveType.Cylinder, "Terminal Column", terminal, new Vector3(c.x, (baseY + colTop) * 0.5f, c.z), new Vector3(0.6f, (colTop - baseY) * 0.5f, 0.6f), metal);
        Prim(PrimitiveType.Cube, "Drive Housing", terminal, new Vector3(c.x, c.y + 0.9f, c.z - 0.6f), new Vector3(r * 2f + 1.6f, 1.1f, r * 2f + 2.4f), housing);
        var wheel = Group("Bull Wheel", terminal);
        wheel.localPosition = c;
        Prim(PrimitiveType.Cylinder, "Wheel Disc", wheel, Vector3.zero, new Vector3(r * 2f, 0.06f, r * 2f), dark);
        Prim(PrimitiveType.Cube, "Wheel Spoke", wheel, new Vector3(0, 0.07f, 0), new Vector3(r * 2f - 0.1f, 0.04f, 0.18f), metal);
        Prim(PrimitiveType.Cube, "Wheel Spoke 2", wheel, new Vector3(0, 0.07f, 0), new Vector3(0.18f, 0.04f, r * 2f - 0.1f), metal);
        lift.bullWheel = wheel;

        BuildCable(liftRoot, path, dark);
        BuildTowers(liftRoot, path, metal, dark);

        var chairsRoot = Group("Chairs", liftRoot);
        var chairs = new List<Transform>();
        var bars = new List<Transform>();
        for (int i = 0; i < chairCount; i++)
        {
            chairs.Add(LiftPropsBuilder.BuildChair(chairsRoot, "Chair " + i.ToString("00"), metal, seat, bar, dark, out var pivot));
            bars.Add(pivot);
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
            LiftPropsBuilder.Rod("Cable Segment", cable, p.Point(ss[i]), p.Point(ss[i + 1] - (i + 2 == ss.Count ? 0.0001f : 0f)), 0.035f, m);
    }

    static void BuildTowers(Transform parent, LiftPath p, Material metal, Material dark)
    {
        var towers = Group("Towers", parent);
        float midX = (p.upX + p.downX) * 0.5f;
        float halfSpan = Mathf.Abs(p.upX - p.downX) * 0.5f + 0.5f;
        int n = 0;
        foreach (float z in new[] { 17f, 36f, 58f, 82f, 108f, 134f })
        {
            var t = Group("Tower " + (++n), towers);
            float cableY = p.CableHeightAt(z);
            float baseY = LiftTopGeo.HillY(z) - 0.2f;
            float top = cableY + 0.45f;
            Prim(PrimitiveType.Cylinder, "Tower Pole", t, new Vector3(midX, (baseY + top) * 0.5f, z), new Vector3(0.45f, (top - baseY) * 0.5f, 0.45f), metal);
            Prim(PrimitiveType.Cube, "Tower Crossarm", t, new Vector3(midX, top, z), new Vector3(halfSpan * 2f, 0.22f, 0.3f), metal);
            foreach (float x in new[] { p.upX, p.downX })
                Prim(PrimitiveType.Cube, "Sheave Train", t, new Vector3(x, cableY + 0.12f, z), new Vector3(0.25f, 0.2f, 1.6f), dark);
        }
    }

    /// <summary>Unload ramp under the arriving line, its two signs and the operator hut. Returns the sign roots (raise bar, unload).</summary>
    public static (Transform raiseBar, Transform unload) BuildStation(Transform root, LiftPath p, Vector3 camPos)
    {
        var area = Group("Top Station", root);
        var snow = Mat("Lift Ramp Snow", new Color(0.93f, 0.96f, 1f), 0.2f);
        var edge = Mat("Lift Rope", new Color(1f, 0.55f, 0.12f), 0.1f);
        var red = Mat("Lift Load Line", new Color(0.9f, 0.22f, 0.2f), 0.1f);
        var wood = Mat("Lift Wood", new Color(0.55f, 0.38f, 0.22f), 0.1f);
        var board = Mat("Lift Sign Board", new Color(0.97f, 0.97f, 0.95f), 0.1f);
        var yellow = Mat("Lift Bar", new Color(0.98f, 0.72f, 0.12f), 0.3f);

        // ── unload ramp: deck (top at DeckY) from the ramp top to the hill edge, a lip following the cable down,
        //    and the slope down to the yard (a tilted box whose bottom hides under the yard)
        var ramp = Group("Unload Ramp", area);
        float x = p.downX, w = LiftTopGeo.RampWidth, h = LiftTopGeo.DeckY - LiftTopGeo.YardY;
        float deckLen = LiftTopGeo.FlatEndZ - LiftTopGeo.RampTopZ;
        Prim(PrimitiveType.Cube, "Ramp Deck", ramp, new Vector3(x, LiftTopGeo.YardY + h * 0.5f, LiftTopGeo.RampTopZ + deckLen * 0.5f), new Vector3(w, h, deckLen), snow);
        float lipDrop = LiftTopGeo.LipLength * Mathf.Tan(-LiftTopGeo.ClimbDeg * Mathf.Deg2Rad);
        Slope("Ramp Lip", ramp, x, w, new Vector3(0, LiftTopGeo.DeckY, LiftTopGeo.FlatEndZ), new Vector3(0, LiftTopGeo.DeckY - lipDrop, LiftTopGeo.FlatEndZ + LiftTopGeo.LipLength), snow);
        Slope("Ramp Slope", ramp, x, w, new Vector3(0, LiftTopGeo.YardY, LiftTopGeo.RampBottomZ), new Vector3(0, LiftTopGeo.DeckY, LiftTopGeo.RampTopZ + 0.05f), snow);
        Prim(PrimitiveType.Cube, "Unload Line", ramp, new Vector3(x, LiftTopGeo.DeckY + 0.006f, LiftTopGeo.UnloadZ - 0.4f), new Vector3(w, 0.012f, 0.14f), red, null, false);
        for (float z = LiftTopGeo.RampBottomZ; z <= LiftTopGeo.FlatEndZ + 0.01f; z += 1.5f)
            foreach (float s in new[] { -1f, 1f })
            {
                float gy = LiftTopGeo.GroundY(z);
                Prim(PrimitiveType.Cylinder, "Ramp Edge Marker", ramp, new Vector3(x + s * (w * 0.5f - 0.08f), gy + 0.3f, z), new Vector3(0.07f, 0.3f, 0.07f), edge);
            }

        // ── signs: "raise the bar" beside the arriving line on the climb (faces the riders), "unload here" by the deck (faces the arriving riders)
        float signZ = LiftTopGeo.SignZ;
        float signBaseY = LiftTopGeo.HillY(signZ) - 0.1f;
        float seatY = p.CableHeightAt(signZ) + LiftChairGeo.SeatTopY;
        var raise = Sign(area, "Raise Bar Sign", new Vector3(LiftTopGeo.KidX - 1.4f, signBaseY, signZ), seatY + 0.9f - signBaseY,
                         "lift_off.sign.raise_bar", "RAISE THE BAR", yellow, wood, board, new Vector3(LiftTopGeo.KidX, seatY + 0.8f, signZ + 10f));
        var unload = Sign(area, "Unload Sign", new Vector3(x - w * 0.5f - 0.7f, LiftTopGeo.YardY, LiftTopGeo.UnloadZ), h + 1.3f,
                          "lift_off.sign.unload", "UNLOAD HERE", red, wood, board,
                          new Vector3(LiftTopGeo.KidX, 1f, LiftTopGeo.UnloadZ + 12f));   // faces the arriving riders (the follow camera)

        // ── operator hut across the lines from the ramp, window facing the unload area
        var hutMat = Mat("Lift Hut", new Color(0.62f, 0.3f, 0.2f), 0.1f);
        var roof = Mat("Lift Hut Roof", new Color(0.25f, 0.27f, 0.32f), 0.2f);
        var glass = Mat("Lift Hut Window", new Color(0.35f, 0.6f, 0.85f), 0.8f);
        var hut = Group("Operator Hut", area);
        hut.localPosition = new Vector3(p.upX + 3.2f, LiftTopGeo.YardY, -1.5f);
        hut.localRotation = Quaternion.Euler(0, -90f, 0);   // window and door face the ramp
        Prim(PrimitiveType.Cube, "Hut Walls", hut, new Vector3(0, 1.1f, 0), new Vector3(2f, 2.2f, 1.8f), hutMat);
        Prim(PrimitiveType.Cube, "Hut Roof", hut, new Vector3(0, 2.32f, 0), new Vector3(2.4f, 0.24f, 2.2f), roof);
        Prim(PrimitiveType.Cube, "Hut Window", hut, new Vector3(0, 1.4f, 0.91f), new Vector3(1.3f, 0.7f, 0.02f), glass, null, false);
        Prim(PrimitiveType.Cube, "Hut Door", hut, new Vector3(-0.98f, 0.9f, 0.3f), new Vector3(0.6f, 1.7f, 0.06f), roof, Quaternion.Euler(0, 90, 0), false);
        return (raise, unload);
    }

    /// <summary>A box whose top face runs from top-edge point a to b (yz; x = centre), 1 m thick below that face.</summary>
    static void Slope(string name, Transform parent, float x, float width, Vector3 a, Vector3 b, Material m)
    {
        const float thick = 1f;
        Vector3 d = b - a;
        var rot = Quaternion.LookRotation(d.normalized, Vector3.up);
        Vector3 normal = rot * Vector3.up;
        Vector3 centre = (a + b) * 0.5f - normal * thick * 0.5f;
        centre.x = x;
        Prim(PrimitiveType.Cube, name, parent, centre, new Vector3(width, thick, d.magnitude), m, rot);
    }

    /// <summary>Sign on a post of <paramref name="postHeight"/>; board faces <paramref name="viewer"/> (TMP reads from the board's −Z side).</summary>
    static Transform Sign(Transform parent, string name, Vector3 pos, float postHeight, string key, string english, Material stripe, Material post, Material board, Vector3 viewer)
    {
        var s = Group(name, parent);
        s.localPosition = pos;
        Vector3 away = pos - viewer; away.y = 0;
        s.localRotation = Quaternion.LookRotation(away.normalized);
        Prim(PrimitiveType.Cylinder, "Sign Post", s, new Vector3(0, postHeight * 0.5f, 0.02f), new Vector3(0.07f, postHeight * 0.5f, 0.07f), post);
        Prim(PrimitiveType.Cube, "Sign Board", s, new Vector3(0, postHeight, 0), new Vector3(1.1f, 0.46f, 0.04f), board);
        Prim(PrimitiveType.Cube, "Sign Stripe", s, new Vector3(0, postHeight - 0.19f, -0.022f), new Vector3(1.1f, 0.07f, 0.01f), stripe, null, false);
        var label = UiText.World(s, english, 0.12f, new Color(0.12f, 0.15f, 0.25f), new Vector2(0.5f, 0.5f));
        label.name = "Sign Label";
        label.transform.localPosition = new Vector3(0, postHeight + 0.03f, -0.025f);
        label.rectTransform.sizeDelta = new Vector2(1.04f, 0.32f);
        label.enableAutoSizing = true;
        label.fontSizeMin = 0.5f;
        label.fontSizeMax = label.fontSize;
        label.gameObject.AddComponent<LocLabel>().key = key;
        return s;
    }
}
