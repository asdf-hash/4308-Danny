#!/bin/bash
# Compile-check SkiSafe runtime (editor/webgl/android defines), editor tools and edit-mode tests with Unity's Roslyn.
set -u
cd "$(dirname "$0")/.."
U=/mnt/NvME/Unity/6000.6.7f1/Editor/Data
S="${TMPDIR:-/tmp}/skisafe-compile"; mkdir -p "$S"
CSC="$U/NetCoreRuntime/dotnet $U/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll"
SA="$PWD/Library/ScriptAssemblies"
base() {
  echo "-nologo -t:library -langversion:9 -nowarn:1701,1702"
  echo "-r:\"$U/NetStandard/ref/2.1.0/netstandard.dll\""
  for f in "$U"/Managed/UnityEngine/UnityEngine*.dll; do echo "-r:\"$f\""; done
  for a in Unity.InputSystem Unity.TextMeshPro UnityEngine.UI Unity.RenderPipelines.Core.Runtime; do echo "-r:\"$SA/$a.dll\""; done
}
run() { # out defines rspextra-file
  local out=$1 defs=$2 extra=$3
  { base; echo "-define:$defs"; echo "-out:\"$S/$out.dll\""; cat "$extra"; } > "$S/$out.rsp"
  echo "== $out"; $CSC @"$S/$out.rsp" 2>&1 | grep -E "error|warning" | sed "s|$PWD/||" | head -40
}
# Animation Rigging: use Unity's compiled DLL, or build it from the built-in package source if Unity hasn't yet
RIG="$SA/Unity.Animation.Rigging.dll"
if [ ! -f "$RIG" ]; then
  RIG="$S/Unity.Animation.Rigging.dll"
  RP="$U/Resources/PackageManager/BuiltInPackages/com.unity.animation.rigging/Runtime"
  { base; echo "-unsafe -nowarn:0618,0649,0414 -define:UNITY_EDITOR;UNITY_6000_3_OR_NEWER"; echo "-r:\"$SA/Unity.Burst.dll\""; echo "-r:\"$U/Managed/UnityEditor.dll\""; echo "-out:\"$RIG\""
    find "$RP" -name "*.cs" | sed 's/.*/"&"/'; } > "$S/rig.rsp"
  echo "== rigging (from package source)"; $CSC @"$S/rig.rsp" 2>&1 | grep -E "error" | head -10
fi
find Assets/Personal/Scripts/SkiSafe -name "*.cs" -not -path "*/Editor/*" | sed 's/.*/"&"/' > "$S/rt.src"
echo "-r:\"$RIG\"" >> "$S/rt.src"
echo "-r:\"$SA/Unity.RenderPipelines.Universal.Runtime.dll\" -r:\"$SA/Unity.RenderPipelines.Core.Runtime.dll\"" >> "$S/rt.src"
run rt_editor  "UNITY_EDITOR"  "$S/rt.src"
run rt_webgl   "UNITY_WEBGL"   "$S/rt.src"
run rt_android "UNITY_ANDROID" "$S/rt.src"
{ echo "-r:\"$S/rt_editor.dll\""; echo "-r:\"$U/Managed/UnityEditor.dll\""; echo "-r:\"$SA/Unity.TextMeshPro.Editor.dll\""; echo "-r:\"$SA/Unity.RenderPipelines.Universal.Runtime.dll\""
  find Assets/Personal/Scripts/SkiSafe/Editor -name "*.cs" | sed 's/.*/"&"/'; } > "$S/ed.src"
run ed "UNITY_EDITOR" "$S/ed.src"
{ echo "-r:\"$U/NetStandard/compat/2.1.0/shims/netfx/mscorlib.dll\""; echo "-r:\"$S/rt_editor.dll\""; echo "-r:\"$S/ed.dll\""; echo "-r:\"$U/Managed/UnityEditor.dll\""; echo "-r:\"$SA/UnityEngine.TestRunner.dll\""
  echo "-r:\"$PWD/Library/PackageCache/com.unity.ext.nunit@508b95ff9afe/net472/unity-custom/nunit.framework.dll\""
  find Assets/Personal/Tests/EditMode -name "*.cs" | sed 's/.*/"&"/'; } > "$S/tests.src"
run tests "UNITY_EDITOR;UNITY_INCLUDE_TESTS" "$S/tests.src"
# Assembly-CSharp (SlopeSmart lessons, imported scripts) and Assembly-CSharp-Editor (scene builders, WebGL build)
# Firebase folders are left out: they have their own asmdefs, so only Unity compiles them
{ echo "-r:\"$S/rt_editor.dll\""; echo "-r:\"$U/Managed/UnityEditor.dll\""; echo "-r:\"$RIG\""; echo "-nowarn:0618,0219,0414,0649,0168"
  find Assets -name "*.cs" -not -path "Assets/Personal/Scripts/SkiSafe/*" -not -path "Assets/Personal/Scripts/SkiSafeFirebase/*" -not -path "Assets/Firebase/*" -not -path "Assets/Personal/Tests/*" -not -path "*/Editor/*" | sed 's/.*/"&"/'; } > "$S/acs.src"
run acs "UNITY_EDITOR" "$S/acs.src"
{ echo "-r:\"$S/rt_editor.dll\""; echo "-r:\"$S/ed.dll\""; echo "-r:\"$S/acs.dll\""; echo "-r:\"$U/Managed/UnityEditor.dll\""; echo "-r:\"$RIG\""
  echo "-r:\"$U/NetStandard/compat/2.1.0/shims/netfx/mscorlib.dll\""
  for a in Unity.RenderPipelines.Universal.Runtime Unity.RenderPipelines.Core.Runtime Unity.TextMeshPro.Editor; do echo "-r:\"$SA/$a.dll\""; done
  find Assets -name "*.cs" -path "*/Editor/*" -not -path "Assets/Personal/Scripts/SkiSafe/*" | sed 's/.*/"&"/'; } > "$S/acse.src"
run acs_editor "UNITY_EDITOR" "$S/acse.src"
{ echo "-r:\"$U/NetStandard/compat/2.1.0/shims/netfx/mscorlib.dll\""; echo "-r:\"$S/rt_editor.dll\" -r:\"$S/ed.dll\""; echo "-r:\"$SA/UnityEngine.TestRunner.dll\""
  echo "-r:\"$PWD/Library/PackageCache/com.unity.ext.nunit@508b95ff9afe/net472/unity-custom/nunit.framework.dll\""
  echo "-r:\"$SA/Unity.RenderPipelines.Universal.Runtime.dll\" -r:\"$SA/Unity.RenderPipelines.Core.Runtime.dll\""
  find Assets/Personal/Tests/PlayMode -name "*.cs" | sed 's/.*/"&"/'; } > "$S/pm.src"
run tests_playmode "UNITY_EDITOR;UNITY_INCLUDE_TESTS" "$S/pm.src"
