#!/bin/sh
# Refait les images du guide « Comment jouer » (game/assets/guide/) à partir de vraies captures du jeu.
# Prend les captures en 1600x900 dans un dossier de travail, puis les recadre et les annote avec guide_images.py.
# Usage : game/tools/guide_captures.sh <dossier de travail> [godot]
# Les recadrages de guide_images.py sont réglés sur ces captures : si l'interface bouge, regarder chaque image produite.
set -e
WORK="${1:?dossier de travail}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
# Toujours par tools/godot.sh : les fenêtres de capture s'ouvrent derrière les autres, sans prendre le focus.
[ -n "${2:-}" ] && export GODOT_BIN="$2"
GODOT="$ROOT/tools/godot.sh"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" PATH="$HOME/.dotnet:$PATH"
dotnet build "$ROOT/game/Game.csproj" -v q -nologo
# Each run must exit cleanly and say no ÉCHEC; a stale or missing capture would silently become a wrong picture.
run() {
    log="$WORK/run.log"
    "$GODOT" --path "$ROOT/game" --resolution 1600x900 "$@" > "$log" 2>&1 || { tail -20 "$log"; echo "Échec : $*" >&2; exit 1; }
    if grep -q "ÉCHEC" "$log"; then grep "ÉCHEC" "$log"; echo "Échec : $*" >&2; exit 1; fi
}
rm -rf "$WORK/base" "$WORK/auto" "$WORK/gs" "$WORK/gal"

mkdir -p "$WORK/base" "$WORK/auto" "$WORK/gs" "$WORK/gal"
run --selftest "$WORK/base/st.png"
run --autoplay --fast 12 --sim-seconds 420 --screenshot "$WORK/auto/eco.png"
run --scenario militaire --autoplay --fast 8 --sim-seconds 150 --fight --screenshot "$WORK/auto/fight.png"
run --theatre orbit --autoplay --fast 12 --reveal --guideshots "$WORK/gs"
for key in first_petal orbital_dock cargo launch_pad station_module return_capsule constellation genius asteroid regolith \
           infantry tank drone artillery sniper recon antiair fighter frigate torpedo defense_platform \
           corvette drone_swarm stellar_frigate solar_sail tug beam_lance stellar_forge construction_swarm swarm_segment great_beam; do
    run --gallery "$key" --screenshot "$WORK/gal/$key.png"
done

python3 "$ROOT/game/tools/guide_images.py" "$WORK/base" "$WORK/auto" "$WORK/gs" "$WORK/gal" "$ROOT/game/assets/guide"
