#!/bin/sh
# Génère les sons et musiques synthétisés du jeu, puis vérifie les niveaux de tous les fichiers audio.
# Usage : art/audio/build.sh [nom...]   (sans argument : tout ; un nom = un son de sfx.py, une piste de music.py, victory ou defeat)
# Sorties : game/assets/audio/sfx/<nom>_<n>.ogg et game/assets/audio/music/*.ogg (commités).
# Les sons CC0 téléchargés sont dans game/assets/audio/cc0/ (CREDITS.md) : ce script ne les touche pas.
# Prérequis : python3 -m pip install --user numpy soundfile
set -e
DIR="$(cd "$(dirname "$0")" && pwd)"
python3 "$DIR/build.py" "$@"
out=$(python3 "$DIR/check_levels.py") && status=0 || status=$?
echo "$out" | grep -E "ÉCHEC|fichiers"
exit $status
