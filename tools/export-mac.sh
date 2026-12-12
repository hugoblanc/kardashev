#!/bin/sh
# Exporte le jeu pour macOS (application universelle Apple Silicon et Intel) dans game/export/macos/Kardashev.zip,
# puis vérifie que l'application exportée se lance : le menu s'affiche, et deux copies jouent ensemble une courte
# partie réseau sur localhost sans désynchronisation.
#
#   tools/export-mac.sh            # export et vérification
#   tools/export-mac.sh --no-check # export seul
#
# L'application est signée « ad hoc » : sur un autre Mac, Gatekeeper la bloque à la première ouverture (marche à suivre
# dans docs/jouer-en-reseau.md). Les releases passent ensuite par tools/sign-mac.sh (Developer ID et notarisation).
set -eu
cd "$(dirname "$0")/.."
GODOT=${GODOT:-/Applications/Godot_mono.app/Contents/MacOS/Godot}
OUT=game/export/macos
ZIP=$OUT/Kardashev.zip

mkdir -p "$OUT"
rm -f "$ZIP"
dotnet build game/Game.csproj -c Release -nologo -v q
# L'export .NET de Godot exige game/Game.sln ; le dépôt n'a que Kardashev.slnx à la racine. Créé pour l'export et
# retiré ensuite : laissé en place, il gênerait un « dotnet build » lancé dans game/ (deux projets dans le dossier).
SLN=game/Game.sln
if [ ! -e "$SLN" ]; then
    trap 'rm -f "$SLN"' EXIT
    dotnet new sln --format sln -n Game -o game > /dev/null
    dotnet sln "$SLN" add game/Game.csproj > /dev/null
fi
echo "Export de l'application…"
"$GODOT" --headless --path game --export-release "macOS" "$(pwd)/$ZIP" > "$OUT/export.log" 2>&1 || { tail -30 "$OUT/export.log"; exit 1; }
[ -s "$ZIP" ] || { echo "Export raté : $ZIP absent, voir $OUT/export.log"; exit 1; }
if grep -q "ERROR: Export .NET" "$OUT/export.log" || ! unzip -l "$ZIP" | grep -q "Game.dll"; then
    grep "ERROR" "$OUT/export.log" | head -5
    echo "Export raté : le code C# du jeu n'est pas dans l'application, voir $OUT/export.log"
    exit 1
fi

# La signature ad hoc écrite par Godot porte des droits (entitlements) que macOS refuse : le noyau tue l'application
# au lancement (code 137, aucun message). On la re-signe ad hoc avec l'outil d'Apple, sans runtime renforcé, donc
# sans droits à déclarer, puis on refait le zip.
SIGN=$OUT/signature
rm -rf "$SIGN"
mkdir -p "$SIGN"
ditto -x -k "$ZIP" "$SIGN"
# Pas d'App Nap : un hôte dont la fenêtre est masquée doit continuer de répondre, sinon les invités se croient coupés.
plutil -replace NSAppSleepDisabled -bool YES "$SIGN/Kardashev.app/Contents/Info.plist"
codesign --force --deep --sign - "$SIGN/Kardashev.app"
codesign --verify --deep --strict "$SIGN/Kardashev.app"
rm -f "$ZIP"
ditto -c -k --norsrc --noextattr --keepParent "$SIGN/Kardashev.app" "$ZIP"
rm -rf "$SIGN"
echo "Exporté et signé ad hoc : $(pwd)/$ZIP ($(du -h "$ZIP" | cut -f1))"
[ "${1:-}" = "--no-check" ] && exit 0

# Vérification sur une copie dézippée, comme le fera l'ami.
CHECK=$OUT/verification
rm -rf "$CHECK"
mkdir -p "$CHECK"
ditto -x -k "$ZIP" "$CHECK"
APP=$CHECK/Kardashev.app
BIN=$APP/Contents/MacOS/Kardashev
# Through tools/godot.sh: the exported app never takes the focus either.
run() { GODOT_BIN="$BIN" tools/godot.sh "$@"; }
"$BIN" --headless --version > /dev/null || { echo "L'application exportée ne démarre pas (signature ?)"; exit 1; }

run --resolution 1280x720 --menu heberger --map random --name Verif --screenshot "$(pwd)/$CHECK/menu.png" --frames 240 > "$CHECK/menu.log" 2>&1
[ -s "$CHECK/menu.png" ] || { echo "L'application exportée ne s'affiche pas, voir $CHECK/menu.log"; exit 1; }
# The host page shows "Aléatoire", whose mosaic reads the nine map type pictures as raw files, like the guide's.
if grep -q "vignette de carte illisible" "$CHECK/menu.log"; then grep "vignette de carte illisible" "$CHECK/menu.log" | head -5; echo "Vignettes de carte manquantes dans l'export." >&2; exit 1; fi
echo "Menu affiché : $(pwd)/$CHECK/menu.png"

# Assets read as raw files (models, sounds, guide images) must be in the package: their .import says importer="keep".
run --autostart --seed 3 --sim-seconds 20 --screenshot "$(pwd)/$CHECK/partie.png" > "$CHECK/partie.log" 2>&1
if grep -qE "illisible|Can't open file" "$CHECK/partie.log"; then
    grep -E "illisible|Can't open file" "$CHECK/partie.log" | head -5
    echo "Fichiers manquants dans l'export : passer leur .import en importer=\"keep\"." >&2
    exit 1
fi
[ -s "$CHECK/partie.png" ] || { echo "Capture de partie absente : voir $CHECK/partie.log" >&2; exit 1; }
echo "Partie affichée avec ses modèles : $(pwd)/$CHECK/partie.png"

PORT=$((47950 + $$ % 40))
# Sans fenêtre : le réseau ne dépend pas de l'image (pas de capture de cette partie).
run --headless --resolution 1280x720 --host "$PORT" --name Hote --nettest "$(pwd)/$CHECK" --nettest-seconds 30 --fast 4 > "$CHECK/hote.log" 2>&1 &
HOST_PID=$!
sleep 4
run --headless --resolution 1280x720 --join "127.0.0.1:$PORT" --name Invite --nettest "$(pwd)/$CHECK" --fast 4 > "$CHECK/invite.log" 2>&1 &
GUEST_PID=$!
HOST_CODE=0; GUEST_CODE=0
wait "$HOST_PID" || HOST_CODE=$?
wait "$GUEST_PID" || GUEST_CODE=$?
cat "$CHECK"/nettest-*.txt 2>/dev/null || true
if [ "$HOST_CODE" != 0 ] || [ "$GUEST_CODE" != 0 ]; then
    echo "Partie réseau de l'application exportée en échec, voir $CHECK/hote.log et $CHECK/invite.log"
    exit 1
fi
echo "Application exportée vérifiée : $(pwd)/$ZIP"
