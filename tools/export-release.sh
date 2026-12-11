#!/bin/sh
# Exporte une version publiable du jeu (docs/distribution.md), comme le fait le workflow .github/workflows/release.yml :
#   $DIST/Kardashev-macos.zip          application universelle (Apple Silicon et Intel), celle de la page de téléchargement
#   $DIST/Kardashev-macos-arm64.zip    la même, réduite au processeur Apple Silicon (mise à jour automatique, deux fois plus légère)
#   $DIST/Kardashev-macos-x86_64.zip   la même pour les Mac Intel
#   $DIST/Kardashev-windows.zip        Kardashev.exe, Kardashev.pck et data_Game_windows_x86_64 à la racine
#   $DIST/identity.json                protocole, empreinte du contenu, version et numéro de build (pour latest.json)
#
#   tools/export-release.sh              DIST=game/export/release par défaut ; ALLOW_DIRTY=1 pour un arbre non propre (essai)
#
# La version est injectée au build (src/Sim/Version.props) par trois variables d'environnement, calculées ici depuis le
# commit quand elles manquent : KardashevVersion (le tag, « v2026.12.11-1a3594f »), KardashevBuild (nombre de commits,
# croissant sur main) et KardashevDate (date du commit, UTC). Elle ne change pas l'empreinte du contenu.
# Godot : $GODOT_BIN (par défaut celui de /Applications), toujours lancé par tools/godot.sh, sans fenêtre.
set -eu
cd "$(dirname "$0")/.."
ROOT=$(pwd)
DIST=${DIST:-game/export/release}
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" DOTNET_CLI_TELEMETRY_OPTOUT=1 KARDASHEV_NO_UPDATE=1
GODOT="$ROOT/tools/godot.sh"

[ -z "$(git status --porcelain)" ] || [ "${ALLOW_DIRTY:-}" = 1 ] || { echo "Arbre non propre : une version publiée doit venir d'un commit (ALLOW_DIRTY=1 pour un essai)." >&2; exit 1; }
[ -f game/update-public-key.pem ] || { echo "game/update-public-key.pem absent : le jeu ne pourrait pas vérifier ses mises à jour (docs/distribution.md, « Clé de signature »)." >&2; exit 1; }
SHA=$(git rev-parse HEAD)
: "${KardashevDate:=$(TZ=UTC git show -s --format=%cd --date=format-local:%Y-%m-%dT%H:%M:%SZ HEAD)}"
: "${KardashevVersion:=v$(echo "$KardashevDate" | cut -c1-10 | tr - .)-$(echo "$SHA" | cut -c1-7)}"
: "${KardashevBuild:=$(git rev-list --count HEAD)}"
export KardashevVersion KardashevBuild KardashevDate
echo "Version $KardashevVersion (build $KardashevBuild, $KardashevDate)"

rm -rf "$DIST"
mkdir -p "$DIST"
DIST=$(cd "$DIST" && pwd)
# L'export .NET de Godot exige game/Game.sln (voir tools/export-mac.sh) : créé ici pour les deux exports, retiré ensuite.
SLN=game/Game.sln
if [ ! -e "$SLN" ]; then
    trap 'rm -f "$ROOT/$SLN"' EXIT
    dotnet new sln --format sln -n Game -o game > /dev/null
    dotnet sln "$SLN" add game/Game.csproj > /dev/null
fi

# macOS : l'export signé ad hoc de tools/export-mac.sh, puis une copie par processeur.
GODOT="$GODOT" tools/export-mac.sh --no-check
cp game/export/macos/Kardashev.zip "$DIST/Kardashev-macos.zip"
for ARCH in arm64 x86_64; do
    case $ARCH in arm64) OTHER=x86_64 ;; *) OTHER=arm64 ;; esac
    T="$DIST/thin-$ARCH"
    rm -rf "$T"
    mkdir -p "$T"
    ditto -x -k "$DIST/Kardashev-macos.zip" "$T"
    APP="$T/Kardashev.app"
    lipo "$APP/Contents/MacOS/Kardashev" -thin "$ARCH" -output "$APP/Contents/MacOS/Kardashev.thin"
    mv "$APP/Contents/MacOS/Kardashev.thin" "$APP/Contents/MacOS/Kardashev"
    rm -rf "$APP/Contents/Resources/data_Game_macos_$OTHER"
    codesign --force --deep --sign - "$APP"
    codesign --verify --deep --strict "$APP"
    ditto -c -k --norsrc --noextattr --keepParent "$APP" "$DIST/Kardashev-macos-$ARCH.zip"
    rm -rf "$T"
done

# Windows : exporté depuis ce Mac (Godot écrit lui-même les ressources de l'exécutable, sans rcedit ni wine).
W="$DIST/windows"
mkdir -p "$W"
"$GODOT" --headless --path game --export-release "Windows Desktop" "$W/Kardashev.exe" > "$DIST/export-windows.log" 2>&1 || { tail -30 "$DIST/export-windows.log"; exit 1; }
for f in Kardashev.exe Kardashev.pck data_Game_windows_x86_64/Game.dll data_Game_windows_x86_64/Sim.dll data_Game_windows_x86_64/coreclr.dll; do
    [ -s "$W/$f" ] || { echo "Export Windows raté : $f absent, voir $DIST/export-windows.log" >&2; exit 1; }
done
if grep -q "ERROR: Export .NET" "$DIST/export-windows.log"; then grep ERROR "$DIST/export-windows.log" | head -5; exit 1; fi
(cd "$W" && zip -q -r -X "$DIST/Kardashev-windows.zip" .)
rm -rf "$W"

dotnet run --project src/Headless -c Release -- --identity > "$DIST/identity.json"
grep -q "\"simBuild\":\"$KardashevVersion\"" "$DIST/identity.json" || { echo "Version injectée absente du build : $(cat "$DIST/identity.json")" >&2; exit 1; }

# L'application exportée démarre, charge son code C# et porte la bonne version (processeur de cette machine, sans fenêtre).
CHECK="$DIST/verification"
rm -rf "$CHECK"
mkdir -p "$CHECK"
ditto -x -k "$DIST/Kardashev-macos-$(uname -m).zip" "$CHECK"
GODOT_BIN="$CHECK/Kardashev.app/Contents/MacOS/Kardashev" "$GODOT" --headless --no-update --print-version > "$CHECK/lancement.log" 2>&1 || { tail -20 "$CHECK/lancement.log"; exit 1; }
grep -q "^KARDASHEV_VERSION $KardashevVersion build $KardashevBuild\$" "$CHECK/lancement.log" || { echo "L'application exportée ne dit pas sa version :" >&2; tail -20 "$CHECK/lancement.log"; exit 1; }
rm -rf "$CHECK"
ls -l "$DIST"
