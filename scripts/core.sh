#!/usr/bin/env bash
# Compila el núcleo (Lemons.Core, C# puro) fuera de Unity con el .NET y el compilador que trae el editor,
# y opcionalmente ejecuta el simulador de balance: scripts/core.sh [balance [args]]
# Sirve para iterar en segundos; los tests oficiales siguen siendo scripts/test.sh.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
VERSION="$(grep -oP 'm_EditorVersion: \K\S+' "$ROOT/ProjectSettings/ProjectVersion.txt")"
DATA="${UNITY_DATA:-$HOME/Unity/Hub/Editor/$VERSION/Editor/Data}"
DOTNET="$DATA/NetCoreRuntime/dotnet"
CSC="$DATA/DotNetSdkRoslyn/csc.dll"
FW="$(ls -d "$DATA"/NetCoreRuntime/shared/Microsoft.NETCore.App/*/ | head -1)"
NJ="$(ls "$ROOT"/Library/PackageCache/com.unity.nuget.newtonsoft-json@*/Runtime/Newtonsoft.Json.dll | head -1)"
OUT="$ROOT/Logs/core"
mkdir -p "$OUT"
REFS=()
for f in "$FW"*.dll; do case "$(basename "$f")" in Microsoft.VisualBasic*|*Native*) ;; *) REFS+=("-r:$f");; esac; done
"$DOTNET" "$CSC" -nologo -nostdlib -nullable:disable -warnaserror+ -target:library -out:"$OUT/Lemons.Core.dll" \
  "${REFS[@]}" -r:"$NJ" $(find "$ROOT/Assets/Scripts/Core" -name '*.cs')
echo "Lemons.Core compilado"
if [ "${1:-}" = "balance" ]; then
  shift
  "$DOTNET" "$CSC" -nologo -nostdlib -nullable:disable -target:exe -out:"$OUT/Balance.dll" \
    "${REFS[@]}" -r:"$NJ" -r:"$OUT/Lemons.Core.dll" "$ROOT/Assets/Tests/Balance/BalanceBot.cs" "$ROOT/tools/BalanceCli/Program.cs"
  cp "$NJ" "$OUT/"
  cat > "$OUT/Balance.runtimeconfig.json" <<JSON
{ "runtimeOptions": { "tfm": "net6.0", "framework": { "name": "Microsoft.NETCore.App", "version": "$(basename "$FW")" } } }
JSON
  "$DOTNET" "$OUT/Balance.dll" "$ROOT/Assets/Data" "$@"
fi
