#!/bin/sh
# Exporte le serveur d'analyse des parties (src/Analysis.Mcp, docs/analyser-ses-parties.md) et son skill pour Claude :
#   $DIST/Kardashev-analyse-macos-arm64.zip    kardashev-analyse (Apple Silicon) et le dossier du skill kardashev-bilan
#   $DIST/Kardashev-analyse-macos-x86_64.zip   la même chose pour les Mac Intel
#   $DIST/Kardashev-analyse-windows.zip        kardashev-analyse.exe et le dossier du skill
#   $DIST/kardashev-bilan.zip                  le skill seul, à téléverser dans Claude Desktop
#   $DIST/SHA256SUMS-analyse.txt               les sommes SHA-256 des quatre archives, pour les vérifier après téléchargement
#
#   tools/export-analysis.sh        DIST=game/export/release par défaut ; n'efface rien d'autre que ses quatre archives et leurs sommes
#
# Chaque binaire est autonome (aucun .NET à installer) et en un seul fichier ; sur un Mac, dotnet publish le signe ad hoc.
# La version (KardashevVersion...) est celle de l'environnement, comme pour le jeu (tools/export-release.sh) : le serveur
# ne rejoue que les parties de sa version, il doit donc sortir du même commit que le jeu.
set -eu
cd "$(dirname "$0")/.."
DIST=${DIST:-game/export/release}
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" DOTNET_CLI_TELEMETRY_OPTOUT=1
mkdir -p "$DIST"
DIST=$(cd "$DIST" && pwd)
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
SKILL=docs/skills/kardashev-bilan

for TARGET in osx-arm64:macos-arm64 osx-x64:macos-x86_64 win-x64:windows; do
    RID=${TARGET%%:*}
    NAME=${TARGET##*:}
    OUT="$WORK/$NAME"
    dotnet publish src/Analysis.Mcp/Analysis.Mcp.csproj -c Release -r "$RID" --self-contained \
        -p:PublishSingleFile=true -p:DebugType=none -o "$OUT" -nologo > "$WORK/publish-$NAME.log" 2>&1 \
        || { tail -30 "$WORK/publish-$NAME.log"; exit 1; }
    EXE=kardashev-analyse
    [ "$RID" = win-x64 ] && EXE=kardashev-analyse.exe
    [ -s "$OUT/$EXE" ] || { echo "Binaire $EXE absent pour $RID" >&2; exit 1; }
    ls "$OUT" | grep -qvx "$EXE" && { echo "Fichiers en trop pour $RID : $(ls "$OUT")" >&2; exit 1; }
    cp -R "$SKILL" "$OUT/kardashev-bilan"
    rm -f "$DIST/Kardashev-analyse-$NAME.zip"
    (cd "$OUT" && zip -q -r -X "$DIST/Kardashev-analyse-$NAME.zip" .)
done
rm -f "$DIST/kardashev-bilan.zip"
(cd docs/skills && zip -q -r -X "$DIST/kardashev-bilan.zip" kardashev-bilan)

# Le binaire de cette machine démarre et dit la version attendue.
case "$(uname -s)-$(uname -m)" in
    Darwin-arm64) HERE=macos-arm64 ;;
    Darwin-x86_64) HERE=macos-x86_64 ;;
    *) HERE="" ;;
esac
if [ -n "$HERE" ]; then
    CHECK="$WORK/verification"
    mkdir -p "$CHECK"
    (cd "$CHECK" && unzip -q "$DIST/Kardashev-analyse-$HERE.zip")
    codesign --verify "$CHECK/kardashev-analyse"
    GOT=$("$CHECK/kardashev-analyse" --version)
    [ -z "${KardashevVersion:-}" ] || [ "$GOT" = "$KardashevVersion" ] || { echo "Le serveur dit la version $GOT au lieu de $KardashevVersion" >&2; exit 1; }
    echo "kardashev-analyse $GOT : démarre"
fi
(cd "$DIST" && shasum -a 256 Kardashev-analyse-macos-arm64.zip Kardashev-analyse-macos-x86_64.zip Kardashev-analyse-windows.zip kardashev-bilan.zip > SHA256SUMS-analyse.txt)
ls -l "$DIST"/Kardashev-analyse-*.zip "$DIST/kardashev-bilan.zip" "$DIST/SHA256SUMS-analyse.txt"
