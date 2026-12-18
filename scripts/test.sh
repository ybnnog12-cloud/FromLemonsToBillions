#!/usr/bin/env bash
# Lanza Unity en batchmode con los tests EditMode, PlayMode y Balance y resume resultados.
# Uso: scripts/test.sh [EditMode|PlayMode|all]
set -uo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
VERSION="$(grep -oP 'm_EditorVersion: \K\S+' "$ROOT/ProjectSettings/ProjectVersion.txt" 2>/dev/null || true)"
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/$VERSION/Editor/Unity}"
[ -x "$UNITY" ] || { echo "No encuentro Unity en $UNITY (define UNITY=/ruta/a/Unity)"; exit 2; }
MODE="${1:-all}"
mkdir -p "$ROOT/Logs/tests"
fail=0
run() {
  local platform="$1" filter="${2:-}"
  local out="$ROOT/Logs/tests/$platform${filter:+-$filter}.xml"
  rm -f "$out"  # que un fallo de compilación no muestre resultados viejos
  echo "== $platform ${filter} =="
  "$UNITY" -batchmode -nographics -releaseCodeOptimization -projectPath "$ROOT" -runTests -testPlatform "$platform" \
    ${filter:+-testCategory "$filter"} -testResults "$out" -logFile "$ROOT/Logs/tests/$platform.log"
  local code=$?
  if [ -f "$out" ]; then
    grep -oP '<test-run[^>]*' "$out" | grep -oP '(total|passed|failed|skipped)="\d+"' | tr '\n' ' '; echo
  else
    echo "Sin resultados (mira Logs/tests/$platform.log)"
  fi
  [ $code -eq 0 ] || fail=1
}
case "$MODE" in
  EditMode) run EditMode ;;
  PlayMode) run PlayMode ;;
  all) run EditMode; [ -d "$ROOT/Assets/Tests/PlayMode" ] && ls "$ROOT"/Assets/Tests/PlayMode/*.cs >/dev/null 2>&1 && run PlayMode ;;
esac
[ $fail -eq 0 ] && echo "TODO EN VERDE" || echo "HAY FALLOS"
exit $fail
