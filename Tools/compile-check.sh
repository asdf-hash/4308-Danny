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
  for a in Unity.InputSystem Unity.TextMeshPro UnityEngine.UI; do echo "-r:\"$SA/$a.dll\""; done
}
run() { # out defines rspextra-file
  local out=$1 defs=$2 extra=$3
  { base; echo "-define:$defs"; echo "-out:\"$S/$out.dll\""; cat "$extra"; } > "$S/$out.rsp"
  echo "== $out"; $CSC @"$S/$out.rsp" 2>&1 | grep -E "error|warning" | sed "s|$PWD/||" | head -40
}
find Assets/Personal/Scripts/SkiSafe -name "*.cs" -not -path "*/Editor/*" | sed 's/.*/"&"/' > "$S/rt.src"
run rt_editor  "UNITY_EDITOR"  "$S/rt.src"
run rt_webgl   "UNITY_WEBGL"   "$S/rt.src"
run rt_android "UNITY_ANDROID" "$S/rt.src"
{ echo "-r:\"$S/rt_editor.dll\""; echo "-r:\"$U/Managed/UnityEditor.dll\""; echo "-r:\"$SA/Unity.TextMeshPro.Editor.dll\""
  find Assets/Personal/Scripts/SkiSafe/Editor -name "*.cs" | sed 's/.*/"&"/'; } > "$S/ed.src"
run ed "UNITY_EDITOR" "$S/ed.src"
{ echo "-r:\"$U/NetStandard/compat/2.1.0/shims/netfx/mscorlib.dll\""; echo "-r:\"$S/rt_editor.dll\""; echo "-r:\"$S/ed.dll\""; echo "-r:\"$U/Managed/UnityEditor.dll\""; echo "-r:\"$SA/UnityEngine.TestRunner.dll\""
  echo "-r:\"$PWD/Library/PackageCache/com.unity.ext.nunit@508b95ff9afe/net472/unity-custom/nunit.framework.dll\""
  find Assets/Personal/Tests -name "*.cs" | sed 's/.*/"&"/'; } > "$S/tests.src"
run tests "UNITY_EDITOR;UNITY_INCLUDE_TESTS" "$S/tests.src"
