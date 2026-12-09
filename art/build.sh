#!/bin/sh
# Génère les modèles 3D du jeu avec Blender en mode headless.
# Usage : art/build.sh [clé...]      (sans argument : tous les art/models/*.py)
# Sorties : game/assets/models/<clé>.glb (commités) et art/renders/<clé>.png (vignette de contrôle, ignorée par git).
set -e
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
BLENDER="${BLENDER:-/Applications/Blender.app/Contents/MacOS/Blender}"
if [ $# -eq 0 ]; then
    set -- $(cd "$ROOT/art/models" && ls *.py | sed 's/\.py$//')
fi
status=0
for key in "$@"; do
    case "$key" in *[!a-z0-9_]*|'') echo "clé invalide : $key"; status=1; continue ;; esac
    script="$ROOT/art/models/$key.py"
    if [ ! -f "$script" ]; then echo "pas de script $script"; status=1; continue; fi
    out=$("$BLENDER" -b --factory-startup --python-exit-code 1 -P "$script" 2>&1) || { echo "$out" | tail -30; echo "ÉCHEC : $key"; status=1; continue; }
    echo "$out" | grep "^\[art\]" || true
    # Godot reads the .glb as a raw file (GlbModel): importer="keep" puts it as is in an exported game.
    import="$ROOT/game/assets/models/$key.glb.import"
    [ -f "$import" ] || printf '[remap]\n\nimporter="keep"\n' >"$import"
done
exit $status
