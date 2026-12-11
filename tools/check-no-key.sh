#!/bin/sh
# Vérifie qu'aucune clé ElevenLabs ne traîne dans le dépôt : fichiers suivis, index et tout l'historique git.
# La clé à chercher est lue dans ELEVENLABS_API_KEY ; elle n'est jamais affichée. Sort en 1 si elle est trouvée.
# Usage : ELEVENLABS_API_KEY=... tools/check-no-key.sh
set -e
cd "$(dirname "$0")/.."
key=$(printf '%s' "$ELEVENLABS_API_KEY" | tr -d "\"' ")
[ -n "$key" ] || { echo "ELEVENLABS_API_KEY absente : rien à chercher"; exit 2; }
found=0
git grep -qF "$key" -- . && { echo "clé trouvée dans un fichier suivi"; found=1; }
git diff --cached | grep -qF "$key" && { echo "clé trouvée dans l'index"; found=1; }
git log -p --all | grep -qF "$key" && { echo "clé trouvée dans l'historique"; found=1; }
[ $found -eq 0 ] && echo "aucune clé dans le dépôt, l'index ni l'historique"
exit $found
