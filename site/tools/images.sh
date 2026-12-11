#!/bin/sh
# Recadre et compresse les images brutes de site/tools/captures.sh vers site/img/ (webp, plusieurs largeurs).
# Usage : site/tools/images.sh <dossier brut>
# Outils : ImageMagick (magick) et cwebp. Aucune retouche de couleur : seulement le cadre et la taille.
set -eu
RAW="${1:?dossier des images brutes}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
IMG="$ROOT/img"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
mkdir -p "$IMG"

# make NOM SOURCE LARGEUR:HAUTEUR GRAVITÉ LARGEURS... : le plus grand cadre de ce rapport dans la source, calé sur la
# gravité (center, north, southeast...), puis une image webp par largeur, nommée NOM-LARGEUR.webp.
make() {
    NAME="$1"; SRC="$RAW/$2.png"; RATIO="$3"; GRAVITY="$4"
    shift 4
    [ -f "$SRC" ] || { echo "image brute absente : $SRC" >&2; exit 1; }
    AW="${RATIO%:*}"; AH="${RATIO#*:}"
    SW="$(magick identify -format %w "$SRC")"; SH="$(magick identify -format %h "$SRC")"
    CROP="$(awk -v sw="$SW" -v sh="$SH" -v aw="$AW" -v ah="$AH" 'BEGIN {
        if (sw * ah > sh * aw) { h = sh; w = int(sh * aw / ah) } else { w = sw; h = int(sw * ah / aw) }
        printf "%dx%d+0+0", w, h }')"
    for W in "$@"; do
        magick "$SRC" -gravity "$GRAVITY" -crop "$CROP" +repage -resize "${W}x" "$TMP/$NAME-$W.png"
        cwebp -quiet -q "${QUALITY:-76}" -m 6 -sharp_yuv "$TMP/$NAME-$W.png" -o "$IMG/$NAME-$W.webp"
    done
}

make hero terre-base 2:1 center 2400 1600 800
make hero-portrait terre-base 4:5 center 800 480
make terre-spatial terre-spatial 1:1 center 1400 900 600
make bataille bataille-2 16:9 center 1400 900 600
make voie-propre voie-propre 8:5 center 800 500
make voie-pillage voie-pillage 8:5 center 800 500

make biome-continent biome-continent 4:5 center 700 450
make biome-lakes biome-lakes-2 4:5 east 700 450
make biome-highlands biome-highlands-2 4:5 west 700 450
make biome-desert biome-desert-2 4:5 east 700 450
make biome-tundra biome-tundra-2 4:5 center 700 450
make biome-jungle biome-jungle-2 4:5 east 700 450
make biome-savanna biome-savanna-2 4:5 center 700 450
make biome-archipelago biome-archipelago-2 4:5 center 700 450
make biome-pangaea biome-pangaea-2 4:5 center 700 450

make orbite orbite-large 16:9 center 2400 1600 800
make orbite-dock orbite-dock 8:5 center 800 500
make equipes equipes 3:2 center 1800 1200 700
make systeme systeme-saturne-2 16:9 center 2400 1600 800
make systeme-soleil systeme-soleil 8:5 center 800 500
make galaxie galaxie-trou-noir-pres 16:9 center 2400 1600 800
make galaxie-disque galaxie-trou-noir 8:5 center 800 500
make galaxie-arrivee galaxie-arrivee 8:5 center 800 500
make flotte-orbite flotte-orbite-3 8:5 center 800 500
make flotte-systeme flotte-systeme-3 8:5 center 800 500
make flotte-galaxie flotte-galaxie-2 8:5 center 800 500

# L'image des partages (Open Graph), en jpeg : certains services ne lisent pas le webp.
magick "$RAW/terre-base.png" -gravity center -crop 2560x1344+0+0 +repage -resize 1200x630 -quality 82 "$IMG/partage.jpg"
du -sh "$IMG"
