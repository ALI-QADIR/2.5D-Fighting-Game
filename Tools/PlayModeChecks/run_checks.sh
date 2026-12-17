#!/usr/bin/env bash
# Runs the KOTH Play Mode checks in a live Unity Editor through the Unity CLI (com.unity.pipeline).
# Usage: Tools/PlayModeChecks/run_checks.sh [check ...]      (default: all, in order)
# Exit code: 0 = every [CHECK] passed, 1 = a check failed or a script failed to compile, 2 = Editor not reachable.
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
DIR="$ROOT/Tools/PlayModeChecks"
U=(unity command --no-banner --no-pager --caller plugin --skill unity-cli --project-path "$ROOT")
CHECKS=("$@"); [ ${#CHECKS[@]} -eq 0 ] && CHECKS=(join move climb camera hit unplug_replug)
declare -A WAIT=([join]=4 [move]=5 [climb]=42 [camera]=19 [hit]=9 [unplug_replug]=4)

state=$(timeout 30 unity status --format json --no-banner --project-path "$ROOT" 2>/dev/null | grep -o '"state": "[a-z]*"' | head -1)
[[ "$state" == *ready* ]] || { echo "Editor not ready ($state). Focus the Unity window and retry."; exit 2; }

echo "== dry-run compile"
for c in "${CHECKS[@]}" cleanup; do
  out=$("${U[@]}" script eval -- --file "$DIR/$c.cs" --dry-run true 2>&1) || { echo "COMPILE FAIL $c"; echo "$out" | tail -15; exit 1; }
  echo "  ok $c"
done

echo "== play mode"
"${U[@]}" scene open -- --path Assets/_Project/Scenes/KOTH_Prototype.unity >/dev/null 2>&1
"${U[@]}" editor set_auto_tick >/dev/null 2>&1
"${U[@]}" console clear >/dev/null 2>&1
"${U[@]}" editor.playmode start >/dev/null 2>&1
timeout 120 unity status --until-ready --project-path "$ROOT" --no-banner >/dev/null 2>&1
sleep 2
for c in "${CHECKS[@]}"; do
  echo "  run $c: $("${U[@]}" script eval -- --file "$DIR/$c.cs" 2>&1 | tail -1)"
  sleep "${WAIT[$c]:-5}"
done
"${U[@]}" script eval -- --file "$DIR/cleanup.cs" >/dev/null 2>&1

echo "== results"
log=$("${U[@]}" console get -- --tail 500 --level log 2>&1)
results=$(echo "$log" | python -c "
import sys,re,json
t=sys.stdin.read(); m=re.search(r'entries: (\[.*\])',t)
es=json.loads(m.group(1)) if m else []
for e in es:
    if e['message'].startswith('[CHECK]'): print(e['message'])
bad=[e for e in es if e['level'] in ('error','warn') and not e['message'].startswith('[CHECK]')]
for e in bad[:20]: print('[CONSOLE-'+e['level'].upper()+'] '+e['message'][:200])
")
echo "$results"
# --level log above excludes warnings/errors; read them separately and count them as failures.
console=$(for lv in warning error; do
  "${U[@]}" console get -- --tail 200 --level $lv 2>&1 | python -c "
import sys,re,json
t=sys.stdin.read(); m=re.search(r'entries: (\[.*\])',t)
for e in (json.loads(m.group(1)) if m else [])[:20]: print('[CHECK] console-$lv FAIL '+e['message'].splitlines()[0][:200])
"
done)
[ -n "$console" ] && echo "$console" && results="$results
$console"
"${U[@]}" editor.playmode stop >/dev/null 2>&1
pass=$(echo "$results" | grep -c ' PASS ' || true); fail=$(echo "$results" | grep -c ' FAIL ' || true)
echo "== $pass passed, $fail failed"
[ "$fail" -eq 0 ] && [ "$pass" -gt 0 ]
