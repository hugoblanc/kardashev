#!/bin/sh
# Refait les vignettes du choix de carte (game/assets/ui/maps/<type>.png) à partir de vraies vues du jeu.
# Pour chaque type : une partie à 2 joueurs, graine 1, brouillard levé, sans HUD ; MapShots.cs note les vues de la carte
# (eau, relief, forêts, métal, gués, climats, base) et capture les trois meilleures en 1600x900 dans le dossier de travail.
# Puis mapshots.py garde la vue choisie pour chaque type (table VUES), la recadre et la réduit.
# Usage : game/tools/mapshots.sh <dossier de travail> [types...]   (sans type : les neuf)
# Regarder chaque vignette produite : si une vue est terne, changer son numéro dans la table VUES de mapshots.py.
# Demande une fenêtre (les captures sont sautées sans fenêtre) et Pillow pour Python (pip install pillow).
# Par tools/lock.sh godot, qui pose GODOT ; sinon tools/godot.sh, jamais le binaire Godot directement.
set -e
WORK="${1:?dossier de travail}"
shift
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
TYPES="${*:-continent lakes highlands desert tundra jungle savanna archipelago pangaea}"
# Toujours par tools/godot.sh : les fenêtres de capture s'ouvrent derrière les autres, sans prendre le focus.
GODOT="${GODOT:-$ROOT/tools/godot.sh}"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" PATH="$HOME/.dotnet:$PATH"
dotnet build "$ROOT/game/Game.csproj" -v q -nologo
mkdir -p "$WORK"
for type in $TYPES; do
    log="$WORK/$type.log"
    KARDASHEV_MAPSHOTS="$WORK" "$GODOT" --path "$ROOT/game" --resolution 1600x900 --autostart --map "$type" --seed 1 --reveal > "$log" 2>&1 \
        || { tail -20 "$log"; echo "Échec : $type" >&2; exit 1; }
    grep -q "MAPSHOTS OK" "$log" || { grep "ÉCHEC" "$log" || tail -20 "$log"; echo "Échec : $type" >&2; exit 1; }
    grep "capture :" "$log"
done
python3 "$ROOT/game/tools/mapshots.py" "$WORK" "$ROOT/game/assets/ui/maps" $TYPES
