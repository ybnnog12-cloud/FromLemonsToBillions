#!/usr/bin/env bash
# Compila el juego en batchmode. Uso: scripts/build.sh [Windows|Linux|Mac]
set -uo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
VERSION="$(grep -oP 'm_EditorVersion: \K\S+' "$ROOT/ProjectSettings/ProjectVersion.txt" 2>/dev/null || true)"
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/$VERSION/Editor/Unity}"
[ -x "$UNITY" ] || { echo "No encuentro Unity en $UNITY (define UNITY=/ruta/a/Unity)"; exit 2; }
TARGET="${1:-Windows}"
mkdir -p "$ROOT/Logs"
"$UNITY" -batchmode -nographics -quit -projectPath "$ROOT" \
  -executeMethod "Lemons.Editor.Builders.BuildAll.$TARGET" -logFile "$ROOT/Logs/build-$TARGET.log"
code=$?
[ $code -eq 0 ] && echo "Build $TARGET correcta en Builds/$TARGET" || echo "Build $TARGET falló (mira Logs/build-$TARGET.log)"
exit $code
