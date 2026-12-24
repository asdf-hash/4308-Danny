using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// WebGL build for itch.io: Build Settings scenes (Boot first), gzip with decompression fallback (itch.io does not
/// send Content-Encoding headers), output in Builds/WebGL plus Builds/SkiSafe-WebGL.zip (index.html at the zip root,
/// ready to upload as an HTML game). Menu: Ski Safe > Build WebGL (itch.io).
/// Batchmode (Unity closed): Unity -batchmode -nographics -projectPath . -executeMethod WebGLBuilder.BuildBatch -quit -logFile Builds/webgl.log
/// Needs the "WebGL Build Support" module (Unity Hub > Installs > 6000.6.7f1 > Add modules).
/// </summary>
public static class WebGLBuilder
{
    const string Tag = "WEBGL_BUILD ";
    const string OutDir = "Builds/WebGL";
    const string ZipPath = "Builds/SkiSafe-WebGL.zip";
    /// <summary>The local test build (not compressed, no zip): its own folder, so it is never the one uploaded.</summary>
    const string LocalDir = "Builds/WebGL-local";

    [MenuItem("Ski Safe/Build WebGL (itch.io)")]
    static void BuildMenu()
    {
        if (!EditorUtility.DisplayDialog("Build WebGL?", "Builds " + OutDir + " and " + ZipPath + ". This takes several minutes.", "Build", "Cancel")) return;
        Build();
    }

    public static void BuildBatch()
    {
        bool ok = Build();
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    [MenuItem("Ski Safe/Build WebGL (local test, faster)")]
    static void BuildLocalMenu() => Build(true);

    /// <summary>Batchmode: -executeMethod WebGLBuilder.BuildLocalBatch (.claude/launch.json serves the folder).</summary>
    public static void BuildLocalBatch()
    {
        bool ok = Build(true);
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    public static bool Build(bool local = false)
    {
        string OutDir = local ? LocalDir : WebGLBuilder.OutDir;
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
        {
            Debug.LogError(Tag + "error: WebGL Build Support is not installed (Unity Hub > Installs > 6000.6.7f1 > Add modules > WebGL Build Support)");
            return false;
        }
        SkiSafe.EditorTools.ToonLookAssets.Ensure();   // the settings asset refers to the world shaders, so the build keeps them
        SkiSafe.EditorTools.ToonConvert.All();
        SkiSafe.EditorTools.ToonOutlineFeature.Ensure();
        BuildScenes.Ensure();
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0 || Path.GetFileNameWithoutExtension(scenes[0]) != SkiSafe.SceneFlow.Boot)
        {
            Debug.LogError(Tag + "error: Boot must be the first enabled build scene (open the project once so the scene builders run)");
            return false;
        }
        CheckPlugins();

        // compressing (and the browser unpacking it again) only pays off over the internet
        PlayerSettings.WebGL.compressionFormat = local ? WebGLCompressionFormat.Disabled : WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = !local;   // local: never serve yesterday's data
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.nameFilesAsHashes = false;
        // function-name map for crash stacks (wasm-function[N] -> C# name); kept out of the itch.io zip below
        PlayerSettings.WebGL.debugSymbolMode = local ? WebGLDebugSymbolMode.Off : WebGLDebugSymbolMode.External;
        PlayerSettings.runInBackground = false;

        if (Directory.Exists(OutDir)) Directory.Delete(OutDir, true);
        Directory.CreateDirectory(OutDir);
        Debug.Log(Tag + "start: " + string.Join(", ", scenes.Select(Path.GetFileNameWithoutExtension)));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = OutDir,
            target = BuildTarget.WebGL,
            targetGroup = BuildTargetGroup.WebGL,
            options = BuildOptions.None,
            extraScriptingDefines = local ? new string[0] : new[] { "SKISAFE_RELEASE" },   // the itch.io build leaves dev tools out (DevFreeCam)
        });
        var sum = report.summary;
        if (local)   // leave the project as it ships
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.External;
        }
        if (sum.result != BuildResult.Succeeded)
        {
            Debug.LogError(Tag + "error: " + sum.result + ", " + sum.totalErrors + " errors (see the Console / log above)");
            return false;
        }
        if (local)
        {
            Debug.Log(Tag + "ok: " + OutDir + " (local, " + sum.totalTime.TotalSeconds.ToString("0") + " s)");
            return true;
        }
        foreach (var sym in Directory.GetFiles(OutDir, "*.symbols.json*", SearchOption.AllDirectories))
        {
            string dest = Path.Combine("Builds", Path.GetFileName(sym));
            if (File.Exists(dest)) File.Delete(dest);
            File.Move(sym, dest);   // Builds/WebGL.symbols.json(.gz): maps crash stacks to C# names, not shipped
        }
        if (File.Exists(ZipPath)) File.Delete(ZipPath);
        ZipFile.CreateFromDirectory(OutDir, ZipPath, System.IO.Compression.CompressionLevel.Optimal, false);
        Debug.Log(Tag + "ok: " + OutDir + " (" + (sum.totalSize / (1024 * 1024)) + " MB, " + sum.totalTime.TotalSeconds.ToString("0") + " s), zip " + ZipPath +
                  " (" + new FileInfo(ZipPath).Length / (1024 * 1024) + " MB)");
        return true;
    }

    /// <summary>The SkiSafe .jslib bridges (speech, storage, motion) and the audio guard .jspre must be enabled for WebGL.</summary>
    static void CheckPlugins()
    {
        foreach (var guid in AssetDatabase.FindAssets("SkiSafe", new[] { "Assets/Personal/Scripts/SkiSafe/Plugins/WebGL" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".jslib") && !path.EndsWith(".jspre")) continue;
            var imp = AssetImporter.GetAtPath(path) as PluginImporter;
            if (imp == null) { Debug.LogWarning(Tag + "no plugin importer for " + path); continue; }
            if (!imp.GetCompatibleWithPlatform(BuildTarget.WebGL))
            {
                imp.SetCompatibleWithAnyPlatform(false);
                imp.SetCompatibleWithPlatform(BuildTarget.WebGL, true);
                imp.SaveAndReimport();
                Debug.Log(Tag + "enabled for WebGL: " + path);
            }
            else Debug.Log(Tag + "plugin ok: " + path);
        }
    }
}
