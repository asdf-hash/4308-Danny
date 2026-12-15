using System.Collections.Generic;
using System.IO;
using System.Linq;
using SlopeSmart;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds "Assets/Personal/Scenes/Gear Up.unity" for lesson 1: a ski-lodge lounge hall (tile floor, plaster
/// walls, timber post-and-beam ceiling, snowy windows, cafeteria tables, fireplace, trail map) using Low Poly
/// Interiors (Free) furniture, gear racks off to the side, and the Gear Up game wired to spots in the hall.
/// Runs automatically once per builder version; rebuild any time: Slope Smart > Rebuild Gear Up Scene.
/// </summary>
[InitializeOnLoad]
public static class GearUpSceneBuilder
{
    const string ScenePath = "Assets/Personal/Scenes/Gear Up.unity";
    const string Lpi = "Assets/Imported/LowPolyInteriorsFree/";
    const string MatDir = "Assets/Personal/Materials";
    const string Log = "GEARUP_BUILDER ";
    const string Version = "lodge-4";
    const string VersionKey = "SlopeSmart.GearUpScene.Version";

    static GearUpSceneBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(ScenePath) || EditorPrefs.GetString(VersionKey, "") != WorldLook.Stamp(Version)) Build();
        };
    }

    [MenuItem("Slope Smart/Rebuild Gear Up Scene")]
    static void RebuildMenu()
    {
        if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Rebuild Gear Up scene?",
                "This overwrites " + ScenePath + " (manual edits in it are lost).", "Rebuild", "Cancel"))
            return;
        Build();
    }

    // ─────────────────────────────────────────────────────────────

    static Scene scene;
    static Transform root;
    static bool reopen;

    public static void Build()
    {
        var prevActive = SceneManager.GetActiveScene();
        bool ok = false;
        reopen = false;
        try
        {
            // if the Gear Up scene is open, step out of it (only when it has no unsaved edits), rebuild, reopen it
            var open = SceneManager.GetSceneByPath(ScenePath);
            if (open.isLoaded)
            {
                if (open.isDirty) throw new System.Exception("Gear Up scene has unsaved changes: save or discard them, then use Slope Smart > Rebuild Gear Up Scene");
                reopen = true;
                EditorSceneManager.OpenScene("Assets/Personal/Scenes/Main Scene.unity", OpenSceneMode.Single);
                prevActive = SceneManager.GetActiveScene();
            }
            ConvertFireParticleMaterial();
            scene = BuildScenes.NewBuildScene();
            if (File.Exists(ScenePath)) AssetDatabase.DeleteAsset(ScenePath);   // only once the new scene exists
            root = new GameObject("Gear Up Room").transform;

            // ── ski-lodge lounge hall: plaster walls, timber posts/beams, tile floor, cafeteria tables ──
            BuildHall();
            Vector3 camPos = new Vector3(0f, 1.5f, -3.2f);
            Vector3 skierPos = new Vector3(1.1f, 0f, 0.2f);
            Vector3 toCamFromSkier = camPos - skierPos; toCamFromSkier.y = 0;
            float skierYaw = Quaternion.LookRotation(toCamFromSkier).eulerAngles.y;

            // gear racks off to the left side of the skier, facing the camera
            float skierYawFromCam = YawOf(skierPos - camPos);
            float stationYawFromCam = skierYawFromCam - 44f;
            float aimYaw = Mathf.LerpAngle(stationYawFromCam, skierYawFromCam, 0.5f);
            // Pip stands in front of the dressing camera, so the title/results shot looks into the same part of the hall
            Vector3 pipDir = Quaternion.Euler(0, skierYawFromCam - 9f, 0) * Vector3.forward; // between racks and skier
            Vector3 pipPos = camPos + pipDir * 3.2f; pipPos.y = 0;
            Vector3 toCamFromPip = camPos - pipPos; toCamFromPip.y = 0;
            float pipYaw = Quaternion.LookRotation(toCamFromPip).eulerAngles.y;
            Vector3 stationDir = Quaternion.Euler(0, stationYawFromCam, 0) * Vector3.forward;
            Vector3 station = camPos + stationDir * 2.7f; station.y = 0;
            var slots = BuildGearStation(station, stationDir);

            BuildTables();
            BuildTrailMap();
            Vector3 fire = BuildFireplace(new Vector3(5.0f, 0f, Z1));
            BuildLighting();

            // dressing shot looks between the station and the skier
            var camRot = Quaternion.Euler(8f, aimYaw, 0);
            BuildCamera(camPos, camRot);

            var spots = new GameObject("Spots").transform;
            spots.SetParent(root, false);
            var skier = new GameObject("Skier Spot").transform;
            skier.SetParent(spots, false);
            skier.SetPositionAndRotation(new Vector3(skierPos.x, 0f, skierPos.z), Quaternion.Euler(0, skierYaw, 0));
            var pip = new GameObject("Pip Spot").transform;
            pip.SetParent(spots, false);
            pip.SetPositionAndRotation(new Vector3(pipPos.x, 0f, pipPos.z), Quaternion.Euler(0, pipYaw, 0));
            // instructor: in the gap between the right rack (its edge is ~27° right of the station line) and the
            // skier (44°), a step behind the skier, facing the camera; standing straight he's taller than the racks
            Vector3 instrDir = Quaternion.Euler(0, stationYawFromCam + 35f, 0) * Vector3.forward;
            Vector3 instrPos = camPos + instrDir * 4.3f; instrPos.y = 0;
            Vector3 toCamFromInstr = camPos - instrPos; toCamFromInstr.y = 0;
            var instructor = new GameObject("Instructor Spot").transform;
            instructor.SetParent(spots, false);
            instructor.SetPositionAndRotation(instrPos, Quaternion.LookRotation(toCamFromInstr));
            var dressCam = new GameObject("Dress Camera Spot").transform;
            dressCam.SetParent(spots, false);
            dressCam.SetPositionAndRotation(camPos, camRot);
            BuildGame(skier, pip, instructor, dressCam, slots);

            WorldLook.Restyle(SkiSafe.SceneFlow.GearUp, root);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            ok = true;
            Debug.Log(Log + "ok: built " + ScenePath + " fire=" + fire + " skier=" + skierPos + " pip=" + pipPos + " instructor=" + instrPos);
        }
        catch (System.Exception e)
        {
            Debug.LogError(Log + "error: " + e);
        }
        finally
        {
            if (prevActive.IsValid() && prevActive.isLoaded) SceneManager.SetActiveScene(prevActive);
            if (scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.SaveAssets();
            if (ok) EditorPrefs.SetString(VersionKey, WorldLook.Stamp(Version));
            if (ok && reopen) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
    }

    // ───────────────────────────── helpers ─────────────────────────────

    static GameObject Place(string assetPath, Vector3 pos, float yaw, Transform parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab == null) throw new System.Exception("prefab not found: " + assetPath);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        return go;
    }

    static Transform Child(GameObject room, string prefix, bool exact = false)
    {
        foreach (var t in room.GetComponentsInChildren<Transform>(true))
            if (t != room.transform && (exact ? t.name == prefix : t.name.StartsWith(prefix))) return t;
        throw new System.Exception("room has no child " + prefix);
    }

    static Bounds BoundsOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds);
        return b;
    }

    /// <summary>
    /// Three gear racks (LPI shelving) side by side, fronts toward the camera; every item stands on a shelf,
    /// grouped by rack: head gear | clothes | boots, warmers, skis, poles (hands/neck/feet on the low shelves).
    /// Returns the slots root for WorldWardrobe (names "R{row}S{i} Stand", rows as GearItems.RowOf).
    /// </summary>
    static Transform BuildGearStation(Vector3 center, Vector3 dirFromCam)
    {
        var st = new GameObject("Gear Station").transform;
        st.SetParent(root, false);
        st.SetPositionAndRotation(center, Quaternion.LookRotation(dirFromCam)); // LPI fronts face local -z = toward camera
        Vector3 r = st.right, up = Vector3.up;

        const float shelfW = 0.88f, gap = 0.05f;
        Vector3 leftPos = center - r * (shelfW + gap), rightPos = center + r * (shelfW + gap);

        float yaw = st.eulerAngles.y;
        const string shelving = Lpi + "Prefabs/06_Storage/SM_LPI_Storage_Shelving_01.prefab";
        Place(shelving, leftPos, yaw, st).name = "Gear Rack (head)";
        Place(shelving, center, yaw, st).name = "Gear Rack (clothes)";
        Place(shelving, rightPos, yaw, st).name = "Gear Rack (boots, skis, poles)";

        var slots = new GameObject("Gear Slots").transform;
        slots.SetParent(st, false);
        void Slot(int row, int i, Vector3 pos)
        {
            var t = new GameObject("R" + row + "S" + i + " Stand").transform;
            t.SetParent(slots, false);
            t.position = pos;
        }
        // shelf top surfaces of SM_LPI_Storage_Shelving_01 (top, mid, low)
        float[] shelfY = { 1.36f, 0.94f, 0.53f };
        float[] sx = { -0.21f, 0.21f };
        Vector3 S(Vector3 unit, int col, int shelf) => unit + r * sx[col] + up * shelfY[shelf];

        // left rack: hats & eyewear (top, middle) + gloves/mittens (low)
        Slot(0, 0, S(leftPos, 0, 0)); Slot(0, 1, S(leftPos, 1, 0));
        Slot(0, 2, S(leftPos, 0, 1)); Slot(0, 3, S(leftPos, 1, 1));
        Slot(2, 0, S(leftPos, 0, 2)); Slot(2, 1, S(leftPos, 1, 2));
        // middle rack: jacket, pants, jeans, scarf (top, middle) + neck warmer/socks (low)
        Slot(1, 0, S(center, 0, 0)); Slot(1, 1, S(center, 1, 0));
        Slot(1, 2, S(center, 0, 1)); Slot(1, 3, S(center, 1, 1));
        Slot(2, 2, S(center, 0, 2)); Slot(2, 3, S(center, 1, 2));
        // right rack: boots, hand warmers, skis, poles
        Slot(3, 0, S(rightPos, 0, 0)); Slot(3, 1, S(rightPos, 1, 0));
        Slot(3, 2, S(rightPos, 0, 1)); Slot(3, 3, S(rightPos, 1, 1));
        return slots;
    }

    // hall extents (m): x X0..X1, z Z0..Z1, floor y 0
    const float X0 = -6.5f, X1 = 7.5f, Z0 = -5f, Z1 = 9f, CeilY = 3.8f, BeamY = 3.0f;
    static readonly float[] PostX = { -3.2f, 3.2f }, PostZ = { 2.8f, 6.6f }, CrossZ = { -1f, 2.8f, 6.6f };

    /// <summary>
    /// Ski-lodge lounge: tile floor, cream plaster walls with a timber dado, tall snowy windows, and an exposed
    /// post-and-beam timber ceiling with knee braces and rafters (like a base-lodge cafeteria).
    /// </summary>
    static void BuildHall()
    {
        var hall = new GameObject("Lodge Hall").transform;
        hall.SetParent(root, false);
        var plaster = MakeMat("Lodge Plaster", new Color(0.93f, 0.89f, 0.8f), Color.black);
        var timber = MakeMat("Lodge Timber", new Color(0.8f, 0.58f, 0.33f), Color.black);
        var dado = MakeMat("Lodge Dado", new Color(0.62f, 0.42f, 0.24f), Color.black);
        var ceiling = MakeMat("Lodge Ceiling", new Color(0.74f, 0.52f, 0.3f), Color.black);
        var lamp = MakeMat("Lodge Ceiling Light", new Color(1f, 0.96f, 0.88f), new Color(0.95f, 0.9f, 0.78f));
        float w = X1 - X0, d = Z1 - Z0, cx = (X0 + X1) * 0.5f, cz = (Z0 + Z1) * 0.5f;

        // floor: brown-grey tiles
        var floor = Box("Tile Floor", new Vector3(cx, -0.05f, cz), new Vector3(w, 0.1f, d), TileMaterial(w, d), hall);
        floor.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;

        // walls (outside the hall box) + timber dado and rail
        var walls = new GameObject("Walls").transform; walls.SetParent(hall, false);
        Box("Wall Back", new Vector3(cx, CeilY * 0.5f, Z1 + 0.1f), new Vector3(w + 0.4f, CeilY, 0.2f), plaster, walls);
        Box("Wall Front", new Vector3(cx, CeilY * 0.5f, Z0 - 0.1f), new Vector3(w + 0.4f, CeilY, 0.2f), plaster, walls);
        Box("Wall Left", new Vector3(X0 - 0.1f, CeilY * 0.5f, cz), new Vector3(0.2f, CeilY, d), plaster, walls);
        Box("Wall Right", new Vector3(X1 + 0.1f, CeilY * 0.5f, cz), new Vector3(0.2f, CeilY, d), plaster, walls);
        const float dadoH = 0.95f;
        Box("Dado Back", new Vector3(cx, dadoH * 0.5f, Z1 - 0.015f), new Vector3(w, dadoH, 0.03f), dado, walls);
        Box("Dado Front", new Vector3(cx, dadoH * 0.5f, Z0 + 0.015f), new Vector3(w, dadoH, 0.03f), dado, walls);
        Box("Dado Left", new Vector3(X0 + 0.015f, dadoH * 0.5f, cz), new Vector3(0.03f, dadoH, d), dado, walls);
        Box("Dado Right", new Vector3(X1 - 0.015f, dadoH * 0.5f, cz), new Vector3(0.03f, dadoH, d), dado, walls);
        Box("Rail Back", new Vector3(cx, dadoH, Z1 - 0.04f), new Vector3(w, 0.06f, 0.08f), timber, walls);
        Box("Rail Front", new Vector3(cx, dadoH, Z0 + 0.04f), new Vector3(w, 0.06f, 0.08f), timber, walls);
        Box("Rail Left", new Vector3(X0 + 0.04f, dadoH, cz), new Vector3(0.08f, 0.06f, d), timber, walls);
        Box("Rail Right", new Vector3(X1 - 0.04f, dadoH, cz), new Vector3(0.08f, 0.06f, d), timber, walls);

        // tall windows looking out on snow
        var win = new GameObject("Windows").transform; win.SetParent(hall, false);
        foreach (float z in new[] { -2.2f, 1.6f, 5.4f })
        {
            Window(win, new Vector3(X0, 1.95f, z), Vector3.right, timber);
            Window(win, new Vector3(X1, 1.95f, z), Vector3.left, timber);
        }
        foreach (float x in new[] { -4.4f, 1.8f }) Window(win, new Vector3(x, 1.95f, Z1), Vector3.back, timber);
        foreach (float x in new[] { -3f, 3f }) Window(win, new Vector3(x, 1.95f, Z0), Vector3.forward, timber);

        // timber frame: posts, girders, knee braces, rafters, plank ceiling
        var frame = new GameObject("Timber Frame").transform; frame.SetParent(hall, false);
        const float post = 0.3f, girderH = 0.4f, girderW = 0.28f;
        foreach (float px in PostX)
        foreach (float pz in PostZ)
        {
            Box("Post", new Vector3(px, BeamY * 0.5f, pz), new Vector3(post, BeamY, post), timber, frame);
            foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                var brace = Box("Knee Brace", new Vector3(px, BeamY - 0.3f, pz) + dir * (post * 0.5f + 0.3f),
                    new Vector3(0.14f, 0.14f, 0.85f), timber, frame);
                brace.transform.rotation = Quaternion.LookRotation(dir + Vector3.up);
            }
        }
        foreach (float px in PostX)
            Box("Girder (long)", new Vector3(px, BeamY + girderH * 0.5f, cz), new Vector3(girderW, girderH, d), timber, frame);
        foreach (float z in CrossZ)
            Box("Girder (cross)", new Vector3(cx, BeamY + girderH * 0.5f, z), new Vector3(w, girderH, girderW), timber, frame);
        const float rafterH = 0.22f;
        for (float x = X0 + 0.5f; x < X1; x += 0.8f)
            Box("Rafter", new Vector3(x, CeilY - rafterH * 0.5f, cz), new Vector3(0.12f, rafterH, d), timber, frame);
        Box("Plank Ceiling", new Vector3(cx, CeilY + 0.05f, cz), new Vector3(w, 0.1f, d), ceiling, frame);

        // long ceiling light panels between the rafters
        foreach (float x in new[] { -4.7f, -0.7f, 1.7f, 5.3f })
        foreach (float z in new[] { 0.9f, 4.7f })
            Box("Ceiling Light", new Vector3(x, CeilY - rafterH - 0.03f, z), new Vector3(0.3f, 0.05f, 1.4f), lamp, frame);
    }

    /// <summary>Window on a wall: snow + sky panes (emissive), timber frame with mullion, transom and sill.</summary>
    static void Window(Transform parent, Vector3 onWall, Vector3 inward, Material frameMat)
    {
        var snow = MakeMat("Window Snow", new Color(0.9f, 0.93f, 0.97f), new Color(0.82f, 0.86f, 0.92f));
        var sky = MakeMat("Window Sky", new Color(0.62f, 0.78f, 0.95f), new Color(0.55f, 0.72f, 0.93f));
        const float W = 1.4f, H = 1.7f;
        var t = new GameObject("Window").transform;
        t.SetParent(parent, false);
        t.SetPositionAndRotation(onWall, Quaternion.LookRotation(-inward)); // local -z points into the room
        GameObject L(string n, Vector3 lp, Vector3 size, Material m, PrimitiveType pt = PrimitiveType.Cube)
        {
            var go = Box(n, Vector3.zero, size, m, t, pt);
            go.transform.localPosition = lp;
            go.transform.localRotation = Quaternion.identity;
            return go;
        }
        L("Snow", new Vector3(0, -H * 0.3f, -0.005f), new Vector3(W, H * 0.4f, 1f), snow, PrimitiveType.Quad);
        L("Sky", new Vector3(0, H * 0.2f, -0.005f), new Vector3(W, H * 0.6f, 1f), sky, PrimitiveType.Quad);
        L("Head", new Vector3(0, H * 0.5f + 0.04f, -0.04f), new Vector3(W + 0.16f, 0.08f, 0.08f), frameMat);
        L("Sill", new Vector3(0, -H * 0.5f - 0.03f, -0.08f), new Vector3(W + 0.24f, 0.06f, 0.16f), frameMat);
        L("Jamb L", new Vector3(-W * 0.5f - 0.04f, 0, -0.04f), new Vector3(0.08f, H, 0.08f), frameMat);
        L("Jamb R", new Vector3(W * 0.5f + 0.04f, 0, -0.04f), new Vector3(0.08f, H, 0.08f), frameMat);
        L("Mullion", new Vector3(0, 0, -0.03f), new Vector3(0.05f, H, 0.05f), frameMat);
        L("Transom", new Vector3(0, H * 0.22f, -0.03f), new Vector3(W, 0.05f, 0.05f), frameMat);
    }

    /// <summary>Procedural 4x4 tile texture (brown-grey, light grout), tiled so one tile is 0.5 m.</summary>
    static Material TileMaterial(float w, float d)
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Personal", "Materials");
        string texPath = MatDir + "/Lodge Tile.png";
        if (!File.Exists(texPath))
        {
            const int N = 256, T = N / 4;
            var tex = new Texture2D(N, N, TextureFormat.RGB24, false);
            var rng = new System.Random(5);
            var tone = new float[16];
            for (int i = 0; i < 16; i++) tone[i] = 0.9f + (float)rng.NextDouble() * 0.2f;
            var baseC = new Color(0.5f, 0.42f, 0.36f);
            var grout = new Color(0.62f, 0.58f, 0.53f);
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int tx = x % T, ty = y % T;
                bool g = tx < 2 || ty < 2 || tx >= T - 1 || ty >= T - 1;
                float k = tone[(y / T) * 4 + x / T] * (0.97f + 0.06f * Mathf.PerlinNoise(x * 0.11f, y * 0.11f));
                tex.SetPixel(x, y, g ? grout : baseC * k);
            }
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
        }
        var m = MakeMat("Lodge Tile", Color.white, Color.black);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        m.SetTextureScale("_BaseMap", new Vector2(w / 2f, d / 2f));
        m.SetFloat("_Smoothness", 0.35f);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Cafeteria tables with chairs filling the hall behind the skier (LPI dining table + chairs).</summary>
    static void BuildTables()
    {
        var t = new GameObject("Tables").transform;
        t.SetParent(root, false);
        const string table = Lpi + "Prefabs/02_Tables/SM_LPI_Table_Dining_01.prefab";
        const string chair = Lpi + "Prefabs/01_Seating/SM_LPI_Seat_Chair_01.prefab";
        string tablePath = FindPrefab(table), chairPath = FindPrefab(chair);
        var spots = new[] { new Vector3(-5.0f, 0, 0.6f), new Vector3(1.6f, 0, 2.8f), new Vector3(-1.0f, 0, 4.6f),
                            new Vector3(5.4f, 0, 1.2f), new Vector3(-4.6f, 0, 5.2f), new Vector3(1.0f, 0, 7.4f), new Vector3(4.8f, 0, 5.6f) };
        foreach (var p in spots)
        {
            var tb = Place(tablePath, p, 0f, t);
            var b = BoundsOf(tb);
            bool alongX = b.size.x >= b.size.z;
            if (!alongX) { tb.transform.rotation = Quaternion.Euler(0, 90f, 0); b = BoundsOf(tb); }
            tb.transform.position += new Vector3(p.x - b.center.x, 0, p.z - b.center.z);
            b = BoundsOf(tb);
            int n = Mathf.Clamp(Mathf.FloorToInt(b.size.x / 0.6f), 1, 3);
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < n; i++)
            {
                float x = b.center.x + (i - (n - 1) * 0.5f) * (b.size.x / n);
                float z = b.center.z + side * (b.extents.z + 0.28f);
                // LPI fronts face -z: chairs on the +z side keep yaw 0 (face the table), -z side turn around
                var c = Place(chairPath, new Vector3(x, 0, z), side > 0 ? 0f : 180f, t);
                c.transform.Rotate(0, (float)((x * 37 + z * 11) % 7) - 3f, 0);
            }
        }
    }

    /// <summary>Resolve an LPI prefab by file name (folder layout varies between asset versions).</summary>
    static string FindPrefab(string guess)
    {
        if (File.Exists(guess)) return guess;
        string name = Path.GetFileNameWithoutExtension(guess);
        foreach (var g in AssetDatabase.FindAssets(name + " t:Prefab", new[] { Lpi.TrimEnd('/') }))
        {
            var path = AssetDatabase.GUIDToAssetPath(g);
            if (Path.GetFileNameWithoutExtension(path) == name) return path;
        }
        throw new System.Exception("prefab not found: " + name);
    }

    /// <summary>The resort trail map, framed on the back wall between the windows (background decor).</summary>
    static void BuildTrailMap()
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Imported/Textures/trail map.png");
        if (tex == null) { Debug.LogWarning(Log + "trail map texture not found"); return; }

        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Personal", "Materials");
        string path = MatDir + "/Trail Map.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.15f);
        EditorUtility.SetDirty(m);
        var frameMat = MakeMat("Trail Map Frame", new Color(0.3f, 0.2f, 0.13f), Color.black);

        const float W = 1.8f;
        float H = W * tex.height / tex.width;
        var map = new GameObject("Trail Map").transform;
        map.SetParent(root, false);
        map.position = new Vector3(-1.2f, 2.05f, Z1);
        Box("Frame", map.position + new Vector3(0, 0, -0.012f), new Vector3(W + 0.1f, H + 0.1f, 0.025f), frameMat, map);
        var pic = Box("Map", map.position + new Vector3(0, 0, -0.026f), new Vector3(W, H, 1f), m, map, PrimitiveType.Quad);
        pic.transform.rotation = Quaternion.identity; // quad faces -z, into the room
    }

    /// <summary>
    /// The LPI fireplace (surround + logs, taken from the Living room prefab so they stay fitted together) against
    /// the back wall with a stone chimney breast to the ceiling, lit with the fire FX. Returns the logs' floor point.
    /// </summary>
    static Vector3 BuildFireplace(Vector3 wallPoint)
    {
        var group = new GameObject("Fireplace").transform;
        group.SetParent(root, false);
        var room = Place(FindPrefab(Lpi + "Prefabs/Rooms/SM_LPI_Room_Living.prefab"), Vector3.zero, 0f, root);
        PrefabUtility.UnpackPrefabInstance(room, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
        var surround = Child(room, "SM_LPI_Fire_Surround_01");
        var logs = Child(room, "SM_LPI_Fire_Logs_01");
        var sb = BoundsOf(surround.gameObject);
        group.position = new Vector3(sb.center.x, 0f, sb.center.z);
        surround.SetParent(group, true);
        logs.SetParent(group, true);
        Object.DestroyImmediate(room);

        // in the Living room it sits on the +x wall facing -x; turn it to sit on the back (+z) wall facing -z
        group.rotation = Quaternion.Euler(0, -90f, 0);
        var gb = BoundsOf(group.gameObject);
        group.position += new Vector3(wallPoint.x - gb.center.x, -gb.min.y, wallPoint.z - gb.max.z);
        gb = BoundsOf(group.gameObject);

        var stone = MakeMat("Lodge Stone", new Color(0.56f, 0.53f, 0.49f), Color.black);
        float bw = gb.size.x + 0.3f, bd = 0.3f;
        group.position += new Vector3(0, 0, -bd);      // surround stands in front of the breast
        Box("Chimney Breast", new Vector3(gb.center.x, CeilY * 0.5f, Z1 - bd * 0.5f), new Vector3(bw, CeilY, bd), stone, group);

        Vector3 fire = BoundsOf(logs.gameObject).center;
        fire.y = 0f;
        LightFire(fire, logs);
        return fire;
    }

    static void LightFire(Vector3 fire, Transform logs)
    {
        var lb = BoundsOf(logs.gameObject);
        var fx = Place(Lpi + "Prefabs/FX/FX_LPI_Fire.prefab", new Vector3(lb.center.x, lb.min.y, lb.center.z), logs.eulerAngles.y, root);
        var light = fx.GetComponentInChildren<Light>();
        if (light != null)
        {
            light.intensity = 3.6f;
            light.range = 6.5f;
            light.color = new Color(1f, 0.58f, 0.26f);
        }
        var flicker = fx.AddComponent<Fireplace>();
        flicker.fireLight = light;
        flicker.flames = new Transform[0];
        flicker.flicker = 0.18f;
    }

    static Material MakeMat(string name, Color baseColor, Color emission)
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Personal", "Materials");
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", baseColor);
        m.SetFloat("_Smoothness", 0.2f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emission);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Box(string name, Vector3 center, Vector3 size, Material m, Transform parent, PrimitiveType t = PrimitiveType.Cube)
    {
        var go = GameObject.CreatePrimitive(t);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    static void BuildLighting()
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.78f, 0.74f, 0.66f);
        RenderSettings.ambientEquatorColor = new Color(0.64f, 0.55f, 0.45f);
        RenderSettings.ambientGroundColor = new Color(0.4f, 0.33f, 0.27f);
        RenderSettings.fog = false;

        var lights = new GameObject("Lights").transform;
        lights.SetParent(root, false);

        // cool winter daylight through the windows
        var sun = new GameObject("Winter Daylight", typeof(Light));
        sun.transform.SetParent(lights, false);
        sun.transform.rotation = Quaternion.Euler(34f, 60f, 0f);
        var sl = sun.GetComponent<Light>();
        sl.type = LightType.Directional;
        sl.color = new Color(0.85f, 0.9f, 1f);
        sl.intensity = 0.6f;
        sl.shadows = LightShadows.Soft;

        // warm-white ceiling panels
        foreach (float x in new[] { -4.7f, -0.7f, 1.7f, 5.3f })
        foreach (float z in new[] { 0.9f, 4.7f })
        {
            var go = new GameObject("Ceiling Light", typeof(Light));
            go.transform.SetParent(lights, false);
            go.transform.position = new Vector3(x, CeilY - 0.45f, z);
            var l = go.GetComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.9f, 0.74f);
            l.intensity = 1.3f;
            l.range = 6.5f;
            l.shadows = LightShadows.None;
        }
    }

    static float YawOf(Vector3 v) { v.y = 0; return Quaternion.LookRotation(v).eulerAngles.y; }

    static void BuildCamera(Vector3 pos, Quaternion rot)
    {
        var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(root, false);
        camGo.transform.SetPositionAndRotation(pos, rot);
        var cam = camGo.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.16f, 0.11f, 0.08f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 150f;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Personal/Settings/SampleSceneProfile.asset");
        if (profile != null)
        {
            var vol = new GameObject("Global Volume", typeof(Volume)).GetComponent<Volume>();
            vol.transform.SetParent(root, false);
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }
    }

    static void BuildGame(Transform skierSpot, Transform pipSpot, Transform instructorSpot, Transform dressCam, Transform slots)
    {
        var go = new GameObject("Gear Up Lesson");
        var g = go.AddComponent<GearUpLesson>();
        g.skierSpot = skierSpot;
        g.pipSpot = pipSpot;
        g.instructorSpot = instructorSpot;
        g.pipScale = 0.55f;
        g.skierScale = 1f;
        g.dressCameraSpot = dressCam;
        g.gearSlots = slots;
        g.dressHFov = 100f;

        const string ski = "Assets/Imported/Ski - Props for Winter Runner/models/";
        g.skierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ski + "prefab/skier_1.prefab");
        g.instructorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ski + "prefab/skier_2.prefab");
        if (g.instructorPrefab == null) throw new System.Exception("skier_2.prefab not found");
        g.baseMaterial = AssetDatabase.LoadAssetAtPath<Material>(ski + "Materials/snow.mat");
        g.sparkleMaterial = AssetDatabase.LoadAssetAtPath<Material>(Lpi + "Prefabs/FX/M_LPI_FireParticle.mat");
        g.helmetModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Imported/Models/helmet.obj");
        g.helmetShading = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Imported/Models/helmet shading.png");
        g.neckWarmerModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Imported/Models/neckwarmer.obj");
        g.neckWarmerShading = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Imported/Models/neckwarmer.png");

        Sprite S(string f) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Imported/Icons/" + f + ".png");
        g.iconHelmet = S("helmet"); g.iconGoggles = S("goggles"); g.iconGloves = S("gloves");
        g.iconSnowPants = S("snowpants"); g.iconBoots = S("boots"); g.iconJacket = S("jacket");
        g.iconKnitMittens = S("knitted gloves"); g.iconScarf = S("scarf"); g.iconSkiSocks = S("ski-socks");
        g.iconSunglasses = S("sunglasses"); g.iconWoolHat = S("toque"); g.iconHandWarmers = S("handwarmer");
        g.iconNeckWarmer = S("neck-warmer"); g.iconPoles = S("poles"); g.iconSkis = S("skis"); g.iconJeans = S("jeans");
        g.popClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Imported/Sounds/pop.wav");
        g.wrongClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Imported/Sounds/wrong.wav");
        g.iconShadeShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Personal/Shaders/UIShadeTint.shader");
        EditorUtility.SetDirty(g);
    }

    static void AddToBuildSettings() => BuildScenes.Ensure();

    /// <summary>The asset's fire particles use the Built-in particle shader (pink in URP): switch to URP Particles/Unlit, additive.</summary>
    static void ConvertFireParticleMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(Lpi + "Prefabs/FX/M_LPI_FireParticle.mat");
        if (m == null || (m.shader != null && m.shader.name.StartsWith("Universal Render Pipeline"))) return;
        var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) return;
        var tex = m.GetTexture("_MainTex");
        var col = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
        m.shader = sh;
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", col);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);                         // additive
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        Debug.Log(Log + "converted fire particle material to URP Particles/Unlit");
    }
}
