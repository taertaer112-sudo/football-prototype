#!/usr/bin/env bash
# Fails the build when gameplay code reaches around the simulation: no UnityEngine.Random, no
# Time.deltaTime, no Input, no Physics inside the simulation folders. The rules live in
# docs/INTEGRITY_PLAN.md. Writes what it found and where.
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
TARGETS="$ROOT/Assets/Scripts/Match/Core $ROOT/Assets/Scripts/Match/Sim $ROOT/Assets/Scripts/Match/Ai"
PATTERN='UnityEngine\.Random|new Random|Time\.deltaTime|Time\.unscaledDeltaTime|UnityEngine\.Input|[^a-zA-Z]Input\.|Physics\.|Rigidbody'
STATUS=0

for dir in $TARGETS; do
  [ -d "$dir" ] || continue
  HITS=$(grep -rnE "$PATTERN" "$dir" --include='*.cs' || true)
  if [ -n "$HITS" ]; then
    echo "ARCHITECTURE GUARD: forbidden call inside the simulation"
    echo "$HITS"
    STATUS=1
  fi
done

if [ "$STATUS" -eq 0 ]; then
  echo "ARCHITECTURE GUARD: clean"
fi
exit "$STATUS"
