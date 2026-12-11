#!/bin/sh
# Génère les musiques synthétisées du jeu, puis vérifie les niveaux de tous les fichiers audio.
# Usage : art/audio/build.sh [nom...]   (sans argument : tout ; un nom = une piste de music.py, victory ou defeat)
# Sorties : game/assets/audio/music/*.ogg (commités).
# Effets, voix et ambiances viennent de tools/gen-sfx.py (ElevenLabs, game/assets/audio/PROVENANCE.md) : ce script ne les touche pas.
# Prérequis : python3 -m pip install --user numpy soundfile
set -e
DIR="$(cd "$(dirname "$0")" && pwd)"
python3 "$DIR/build.py" "$@"
out=$(python3 "$DIR/check_levels.py") && status=0 || status=$?
echo "$out" | grep -E "ÉCHEC|fichiers"
exit $status
