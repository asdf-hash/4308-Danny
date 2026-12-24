#!/bin/bash
# Runs the SkiSafe edit-mode tests in batchmode. Unity must be CLOSED (batchmode can't open a project the editor has open).
# Usage: Tools/run-editmode-tests.sh [PlayMode [filter]]   (filter = part of a test name, e.g. LiftOff)   -> prints a summary; full log + XML in ${TMPDIR:-/tmp}/skisafe-tests
# PlayMode runs on a fixed 1/60 s GameClock as fast as the CPU allows (SKISAFE_TEST_SPEED=1 = real time, 2 = 2x; unset = flat out).
# PlayMode = scene smoke tests (Boot, Map, Gear Up both tiers) with a temporary profile store.
set -u
cd "$(dirname "$0")/.."
UNITY=/mnt/NvME/Unity/6000.6.7f1/Editor/Unity
OUT="${TMPDIR:-/tmp}/skisafe-tests"; mkdir -p "$OUT"
if pgrep -f "Unity.*-projectpath.*4308-Danny" >/dev/null || pgrep -x Unity >/dev/null; then
  echo "Unity is running: close it first (or compile-check only with Tools/compile-check.sh)"; exit 2
fi
PLATFORM="${1:-EditMode}"
FILTER=(); [ -n "${2:-}" ] && FILTER=(-testFilter "$2")
"$UNITY" -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform "$PLATFORM" \
  -assemblyNames "SkiSafe.Tests.$PLATFORM" "${FILTER[@]}" -testResults "$OUT/results.xml" -logFile "$OUT/test.log" >/dev/null 2>&1
echo "unity exit=$? log=$OUT/test.log"
python3 - "$OUT/results.xml" <<'PY'
import sys, xml.etree.ElementTree as ET
r = ET.parse(sys.argv[1]).getroot()
print(r.attrib.get('result'), 'total', r.attrib.get('total'), 'passed', r.attrib.get('passed'),
      'failed', r.attrib.get('failed'), 'skipped', r.attrib.get('skipped'))
for t in r.iter('test-case'):
    if t.attrib['result'] != 'Passed':
        m = t.find('failure/message')
        if m is None: m = t.find('reason/message')
        print(t.attrib['result'], t.attrib['fullname'], (m.text or '').strip()[:300] if m is not None else '')
PY
[ "$PLATFORM" = PlayMode ] && grep -h "^\[SkiSafe\] speed" "$OUT/test.log"
grep -h "^\[SkiSafe\]" "$OUT/test.log" | grep -i "missing\|warn" | cut -c1-200
