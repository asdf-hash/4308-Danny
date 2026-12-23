using System.IO;
using SkiSafe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Renders fixed views of every lesson scene to PNGs, to compare the look before and after an art change.
/// Batch (needs a GPU, so no -nographics): -executeMethod SceneShots.Batch, output folder in env SKISAFE_SHOTS.
/// </summary>
public static class SceneShots
{
    struct View { public string scene, name; public Vector3 pos, look; public float fov; }

    static View V(string scene, string name, Vector3 pos, Vector3 look, float fov = 50f) => new View { scene = scene, name = name, pos = pos, look = look, fov = fov };

    static readonly View[] Views =
    {
        V("Lift", "hut", new Vector3(-1.5f, 1.8f, -0.5f), new Vector3(3.2f, 1.2f, -4.6f)),
        V("Lift", "terminal", new Vector3(3.5f, 2.6f, 2f), new Vector3(-1.6f, 2.6f, -9f)),
        V("Lift", "towers", new Vector3(3f, 2f, -2f), new Vector3(-1f, 6f, 30f)),
        V("Lift Off", "station", new Vector3(-8f, 3f, 14f), new Vector3(-1f, 1f, -2f)),
        V("Lift Off", "ramp", new Vector3(-4.2f, 2.2f, 12f), new Vector3(-4.2f, 0f, -3f)),
        V("Falling", "slope", new Vector3(0f, 2.5f, -4f), new Vector3(0f, 4f, 20f), 60f),
        V("Gear Up", "hall", new Vector3(3f, 1.8f, -3.5f), new Vector3(-2f, 1.6f, 9f), 65f),
        V("Gear Up", "wall", new Vector3(-1f, 1.7f, 2f), new Vector3(-6.5f, 1.6f, 3f), 65f),
    };

    public static void Batch()
    {
        string dir = System.Environment.GetEnvironmentVariable("SKISAFE_SHOTS");
        if (string.IsNullOrEmpty(dir)) { Debug.LogError("SCENE_SHOTS SKISAFE_SHOTS not set"); return; }
        Directory.CreateDirectory(dir);
        SkiSafe.EditorTools.ToonConvert.All();   // shows texture / tint edits without rebuilding the scenes
        foreach (var sc in new[] { SceneFlow.GearUp, SceneFlow.Falling, SceneFlow.Lift, SceneFlow.LiftOff })
        {
            string path = null;
            foreach (var s in EditorBuildSettings.scenes) if (Path.GetFileNameWithoutExtension(s.path) == sc) path = s.path;
            if (path == null) { Debug.LogError("SCENE_SHOTS scene not in build settings: " + sc); continue; }
            EditorSceneManager.OpenScene(path);
            var look = Object.FindAnyObjectByType<ToonLook>();
            Light sun = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) sun = l;
            if (look != null) ToonLook.ApplyTo(look.kind, sun);
            ToonLook.ApplyBake(look);
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("SCENE_SHOTS no camera in " + sc); continue; }
            Shoot(cam, dir + "/" + sc + "-main.png");
            foreach (var v in Views)
            {
                if (v.scene != sc) continue;
                cam.transform.SetPositionAndRotation(v.pos, Quaternion.LookRotation(v.look - v.pos));
                cam.fieldOfView = v.fov;
                Shoot(cam, dir + "/" + sc + "-" + v.name + ".png");
            }
        }
        Debug.Log("SCENE_SHOTS ok: " + dir);
    }

    static void Shoot(Camera cam, string file)
    {
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render(); cam.Render();   // the first render can miss shadows / shader variants
        RenderTexture.active = rt;
        var t = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        t.Apply();
        File.WriteAllBytes(file, t.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        Object.DestroyImmediate(t);
        Object.DestroyImmediate(rt);
    }
}
