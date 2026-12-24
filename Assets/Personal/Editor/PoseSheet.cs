using System.Collections.Generic;
using System.IO;
using System.Reflection;
using SkiSafe;
using SkiSafe.EditorTools;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Look check for the kid's code poses: renders the built kid prefab in every pose (front-left and side view) into one
/// PNG, with a plank where a chair seat would be. Batch: env SKISAFE_SHOTS=dir, -executeMethod PoseSheet.Batch
/// (with a GPU, i.e. without -nographics). SKISAFE_KID=girl|instructor picks another model.
/// </summary>
public static class PoseSheet
{
    const int W = 300, H = 320;

    /// <summary>All the kids' poses, or one model's (SKISAFE_KID).</summary>
    public static void Batch()
    {
        string one = System.Environment.GetEnvironmentVariable("SKISAFE_KID");
        foreach (var who in one != null ? new[] { one } : new[] { "boy", "girl" }) Sheet(who);
    }

    static void Sheet(string who)
    {
        string dir = System.Environment.GetEnvironmentVariable("SKISAFE_SHOTS");
        if (string.IsNullOrEmpty(dir)) { Debug.LogError("[SkiSafe] pose sheet: SKISAFE_SHOTS not set"); return; }
        Directory.CreateDirectory(dir);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(45, 200, 0);
        ToonLook.ApplyTo(ToonScene.Outdoor, sun);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.localScale = new Vector3(8, 0.2f, 8);
        floor.transform.position = new Vector3(0, -0.12f, 0);
        floor.GetComponent<Renderer>().sharedMaterial = ToonMaterials.Flat(new Color(0.85f, 0.9f, 0.98f));
        var seat = GameObject.CreatePrimitive(PrimitiveType.Cube);
        seat.transform.localScale = new Vector3(0.9f, 0.08f, 0.45f);
        seat.GetComponent<Renderer>().sharedMaterial = ToonMaterials.Flat(new Color(0.3f, 0.35f, 0.45f));
        var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.transform.localScale = new Vector3(0.9f, 0.04f, 0.04f);
        bar.GetComponent<Renderer>().sharedMaterial = seat.GetComponent<Renderer>().sharedMaterial;

        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.72f, 0.92f);
        cam.fieldOfView = 30f;

        var prefab = Resources.Load<GameObject>(who == "girl" ? KidModels.Girl : who == "instructor" ? KidModels.Coach : KidModels.Boy);
        var kid = Object.Instantiate(prefab);
        SkiStance.Straighten(kid.transform);
        var rig = SkierPoseRig.Build(kid.transform);
        var skins = kid.GetComponentsInChildren<SkinnedMeshRenderer>();   // active ones (one face)
        var baked = new MeshFilter[skins.Length];
        for (int i = 0; i < skins.Length; i++)
        {
            var go = new GameObject("Baked " + skins[i].name);
            baked[i] = go.AddComponent<MeshFilter>();
            baked[i].sharedMesh = new Mesh();
            go.AddComponent<MeshRenderer>().sharedMaterials = skins[i].sharedMaterials;
            skins[i].enabled = false;
        }
        var late = typeof(SkierPoseRig).GetMethod("LateUpdate", BindingFlags.NonPublic | BindingFlags.Instance);

        const float seatTop = LiftTopGeo.SkiDrop;   // the chair over the skis, as the lessons place the kid
        Vector3 seatPoint = LiftChairGeo.KidSeatLocal - LiftTopGeo.KidRootLocal;
        seatPoint.x = 0;
        Vector3 hips = LiftPoses.HipsOnSeat(seatPoint, rig.HipsBind);
        Vector3 barAt = LiftChairGeo.BarEnd(LiftChairGeo.BarDownDeg) - LiftTopGeo.KidRootLocal;
        barAt.x = 0;
        float seatFront = LiftChairGeo.SeatFrontZ - LiftTopGeo.KidRootLocal.z;
        seat.transform.localScale = new Vector3(0.9f, 0.08f, LiftChairGeo.SeatFrontZ - LiftChairGeo.BackZ);
        Vector3 Bar(float down) { var b = LiftChairGeo.BarEnd(LiftChairGeo.BarAngle(down)) - LiftTopGeo.KidRootLocal; b.x = 0; return b; }
        var cross = new MeshCross(who, kid.transform) { hiddenToo = true };

        var poses = new List<(string name, SkierPose pose, bool seated, bool bar)>
        {
            ("rest", default, false, false), ("stand", FallPoses.Stand, false, false), ("wobble", FallPoses.Wobble(1), false, false),
            ("tip", FallPoses.Tip, false, false), ("sit", FallPoses.Sit, false, false), ("push", FallPoses.PushHands, false, false),
            ("pushmid", FallPoses.PushMid, false, false), ("sitback", FallDecoyPoses.SitBack, false, false),
            ("fallfwd", FallDecoyPoses.FallForward, false, false), ("oneski", FallSkiPoses.StandOneSki, false, false),
            ("lookback", LiftPoses.LookBack, false, false), ("ready", LiftPoses.Ready, false, false),
            ("seated", LiftPoses.Seated(hips, seatTop), true, false), ("holdbar", LiftPoses.HoldBar(hips, seatTop, barAt), true, true),
            ("bar75", LiftPoses.HoldBar(hips, seatTop, Bar(0.75f)), true, true), ("bar60", LiftPoses.HoldBar(hips, seatTop, Bar(0.6f)), true, true),
            ("rising", LiftOffPoses.Rising(hips, seatTop), true, false), ("glide", LiftOffPoses.Glide, false, false),
            ("turn", LiftOffPoses.TurnRight, false, false), ("cheer", KidPoses.CheerUp, false, false), ("wave", KidPoses.WaveOut, false, false),
        };

        const int cols = 4;
        var sheet = new Texture2D(W * 2 * cols, H * Mathf.CeilToInt(poses.Count / (float)cols), TextureFormat.RGB24, false);
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        var shot = new Texture2D(W, H, TextureFormat.RGB24, false);
        for (int i = 0; i < poses.Count; i++)
        {
            var p = poses[i];
            rig.Set(p.pose);
            late.Invoke(rig, null);
            // edit mode only skins once a frame: bake each pose into plain meshes
            for (int k = 0; k < skins.Length; k++)
            {
                skins[k].BakeMesh(baked[k].sharedMesh, true);
                baked[k].transform.SetPositionAndRotation(skins[k].transform.position, skins[k].transform.rotation);
                baked[k].transform.localScale = skins[k].transform.lossyScale;
            }
            seat.SetActive(p.seated);
            seat.transform.position = new Vector3(0, seatTop - 0.04f, seatFront - seat.transform.localScale.z * 0.5f);
            bar.SetActive(p.bar);
            bar.transform.position = p.name.StartsWith("bar") ? Bar(float.Parse(p.name.Substring(3)) / 100f) : barAt;
            for (int v = 0; v < 2; v++)
            {
                float yaw = v == 0 ? 25f : 90f;
                Vector3 at = new Vector3(0, 0.8f, -0.1f);
                cam.transform.position = at + Quaternion.Euler(10, yaw, 0) * new Vector3(0, 0, 4.6f);
                cam.transform.LookAt(at);
                cam.targetTexture = rt;
                cam.Render(); if (i == 0) cam.Render();
                RenderTexture.active = rt;
                shot.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                sheet.SetPixels((i % cols) * W * 2 + v * W, sheet.height - (i / cols + 1) * H, W, H, shot.GetPixels());
                cam.targetTexture = null;
            }
            Debug.Log("[SkiSafe] pose sheet: " + i + " " + p.name + cross.Report());
        }
        sheet.Apply();
        // on the way from pose to pose, as the lessons play them
        foreach (var way in new[] { "stand>tip>sit>push>pushmid>stand", "stand>lookback>ready>seated", "stand>readyleft>seated", "seated>bar60>bar75>holdbar", "holdbar>bar75>bar60>seated", "seated>rising>glide>turn>stand", "stand>cheer>stand" })
        {
            var names = way.Split('>');
            for (int i = 0; i + 1 < names.Length; i++)
                for (float t = 0.2f; t < 0.9f; t += 0.2f)
                {
                    SkierPose Of(string n) => n == "readyleft" ? LiftPoses.ReadyLeft : poses.Find(x => x.name == n).pose;
                    rig.Set(SkierPose.Lerp(Of(names[i]), Of(names[i + 1]), t));
                    late.Invoke(rig, null);
                    string r = cross.Report();
                    if (r != "") Debug.Log("[SkiSafe] pose sheet: way " + names[i] + ">" + names[i + 1] + " " + t.ToString("F1") + r);
                }
        }
        cross.Dispose();
        File.WriteAllBytes(dir + "/poses-" + who + ".png", sheet.EncodeToPNG());
        Debug.Log("[SkiSafe] pose sheet: ok " + dir);
    }
}
