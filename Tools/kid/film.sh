#!/bin/bash
# Films lesson runs (real frames, needs a GPU; Unity closed): Tools/kid/film.sh <out dir> [test name filter, e.g. "Lift_"]
# -> <out>/<lesson>-<tier>/sheet-N.jpg + index.txt (what the meshes cross in each picture)
cd "$(dirname "$0")/../.."
OUT="$1"; mkdir -p "$OUT"
SKISAFE_FILM="$OUT" /mnt/NvME/Unity/6000.6.7f1/Editor/Unity -batchmode -projectPath "$PWD" -runTests -testPlatform PlayMode \
  -assemblyNames SkiSafe.Tests.PlayMode -testFilter "${2:-FullRun|GuidedRun}" -testResults "$OUT/results.xml" -logFile "$OUT/film.log" >/dev/null 2>&1
echo "unity exit=$?"
grep -hE 'error CS' "$OUT/film.log" | sort -u | head
grep -oE '<test-case [^>]*' "$OUT/results.xml" | grep -oE ' (name|result|duration)="[^"]*"' | paste - - - 
python3 Tools/kid/film_sheet.py "$OUT"
