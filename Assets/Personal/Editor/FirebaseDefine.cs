using System.IO;
using UnityEditor;
using UnityEditor.Build;

/// <summary>
/// Defines SKISAFE_FIREBASE for Android and Standalone (editor play) while the Firebase DLLs exist locally,
/// removes it otherwise. Never for WebGL. The SkiSafeFirebase asmdef is gated on this symbol.
/// </summary>
[InitializeOnLoad]
static class FirebaseDefine
{
    const string Symbol = "SKISAFE_FIREBASE";
    const string Probe = "Assets/Firebase/Plugins/Firebase.Auth.dll";

    static FirebaseDefine()
    {
        bool have = File.Exists(Probe);
        Apply(NamedBuildTarget.Android, have);
        Apply(NamedBuildTarget.Standalone, have);
        Apply(NamedBuildTarget.WebGL, false);
    }

    static void Apply(NamedBuildTarget target, bool on)
    {
        PlayerSettings.GetScriptingDefineSymbols(target, out string[] defs);
        var list = new System.Collections.Generic.List<string>(defs);
        if (list.Contains(Symbol) == on) return;
        if (on) list.Add(Symbol); else list.Remove(Symbol);
        PlayerSettings.SetScriptingDefineSymbols(target, list.ToArray());
    }
}
