#!/bin/bash
# Runs a SkiSafe editor method in batchmode (Unity closed; with a GPU): Tools/kid/unity.sh Namespace.Class.Method [log]
cd "$(dirname "$0")/../.."
LOG="${2:-${TMPDIR:-/tmp}/skisafe-batch.log}"
/mnt/NvME/Unity/6000.6.7f1/Editor/Unity -batchmode -projectPath "$PWD" -executeMethod "$1" -quit -logFile "$LOG" >/dev/null 2>&1
echo "unity exit=$?"
grep -hE '^\[SkiSafe\]|error CS|^[A-Za-z]*Exception|^Shader error' "$LOG" | cut -c1-220 | head -40
