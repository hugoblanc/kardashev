#!/bin/sh
# Prend la série de captures de contrôle du client (sans humain) dans le dossier donné.
# Usage : game/tools/captures.sh <dossier> [godot]
set -e
OUT="${1:?dossier de sortie}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
# Toujours par tools/godot.sh : les fenêtres de capture s'ouvrent derrière les autres, sans prendre le focus.
[ -n "${2:-}" ] && export GODOT_BIN="$2"
GODOT="$ROOT/tools/godot.sh"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" PATH="$HOME/.dotnet:$PATH"
mkdir -p "$OUT"
dotnet build "$ROOT/game/Game.csproj" -v q -nologo | tail -2
run() { "$GODOT" --path "$ROOT/game" "$@" 2>&1 | grep -E "capture|AUTOTEST|ENDCHECK|ÉCHEC" || true; }
run --screenshot "$OUT/menu.png" --frames 30
run --autostart --screenshot "$OUT/debut.png" --frames 90
run --selftest "$OUT/autotest.png"
run --autoplay --fast 12 --sim-seconds 180 --screenshot "$OUT/3-minutes.png"
run --autoplay --fast 20 --sim-seconds 420 --fight --zoom 20 --screenshot "$OUT/combat.png"
run --autoplay --fast 12 --foe-resigns-at 240 --sim-seconds 241 --screenshot "$OUT/victoire.png"
run --endcheck "$OUT/fin"
