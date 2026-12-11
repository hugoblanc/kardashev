#!/bin/sh
# Assemble le film en boucle de l'en-tête à partir des images de « site/tools/captures.sh <dossier> film ».
# Usage : site/tools/film.sh <dossier des images film-0000.png...>
# Outil : ffmpeg. Le film part du même cadre que l'image fixe de l'en-tête (terre-base, recadrée en 2:1) :
# l'image s'affiche d'abord, le film la remplace sans saut. La fin se fond dans le début, la boucle ne se voit pas.
set -eu
RAW="${1:?dossier des images du film}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
mkdir -p "$ROOT/video"
FADE=18   # images de fondu entre la fin et le début (0,6 s à 30 images par seconde)
COUNT="$(ls "$RAW" | grep -c '^film-[0-9]*\.png$')"
OFFSET="$(LC_ALL=C awk -v n="$COUNT" -v f="$FADE" 'BEGIN { printf "%.3f", (n - 2 * f) / 30 }')"
ffmpeg -loglevel error -y -framerate 30 -i "$RAW/film-%04d.png" -filter_complex \
    "[0]crop=iw:iw/2,split[a][b];[a]trim=start_frame=$FADE,setpts=PTS-STARTPTS[main];[b]trim=end_frame=$FADE,setpts=PTS-STARTPTS[head];[main][head]xfade=transition=fade:duration=0.6:offset=$OFFSET,format=yuv420p" \
    -an -c:v libx264 -profile:v high -preset veryslow -crf "${CRF:-30}" -movflags +faststart "$ROOT/video/accueil.mp4"
du -h "$ROOT/video/accueil.mp4"
