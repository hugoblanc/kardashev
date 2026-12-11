#!/bin/sh
# Vérifie qu'aucune clé ElevenLabs ne traîne dans le dépôt : fichiers suivis, index et tout l'historique git.
# La clé à chercher est lue dans ELEVENLABS_API_KEY ; elle n'est jamais affichée ni passée en argument (invisible dans ps).
# Sort en 1 si elle est trouvée. Usage, sans que la clé entre dans l'historique du shell :
#   ELEVENLABS_API_KEY=$(sed -n 's/^ELEVENLABS_API_KEY=//p' CHEMIN/.env) tools/check-no-key.sh
set -e
cd "$(dirname "$0")/.."
pattern=$(mktemp)
trap 'rm -f "$pattern"' EXIT
printf '%s\n' "$ELEVENLABS_API_KEY" | tr -d "\"' " > "$pattern"
[ -s "$pattern" ] && [ "$(wc -c < "$pattern")" -gt 1 ] || { echo "ELEVENLABS_API_KEY absente : rien à chercher"; exit 2; }
found=0
git grep -qF -f "$pattern" -- . && { echo "clé trouvée dans un fichier suivi"; found=1; }
git diff --cached | grep -qF -f "$pattern" && { echo "clé trouvée dans l'index"; found=1; }
git log -p --all | grep -qF -f "$pattern" && { echo "clé trouvée dans l'historique"; found=1; }
[ $found -eq 0 ] && echo "aucune clé dans le dépôt, l'index ni l'historique"
exit $found
