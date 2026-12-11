#!/bin/sh
# Retélécharge les archives Quaternius d'origine (CC0, version gratuite « Standard ») et vérifie leurs empreintes.
# Usage : art/third_party/quaternius/fetch.sh DOSSIER_NEUF
# Puis, pour régénérer la source réduite ual_humanoid.glb (seulement pour ajouter un clip à trim.py) :
#   unzip DOSSIER_NEUF/ual1.zip -d DOSSIER_NEUF/ual1 ; unzip DOSSIER_NEUF/ual2.zip -d DOSSIER_NEUF/ual2
#   Blender -b --factory-startup -P art/third_party/quaternius/trim.py -- \
#     "DOSSIER_NEUF/ual1/Universal Animation Library[Standard]/Unreal-Godot/UAL1_Standard.glb" \
#     "DOSSIER_NEUF/ual2/Universal Animation Library 2[Standard]/Unreal-Godot/UAL2_Standard.glb"
# Les archives ne contiennent que des modèles et des textes : rien n'y est exécuté.
set -e
dest="$1"
[ -n "$dest" ] && [ ! -e "$dest" ] || { echo "usage : $0 DOSSIER_NEUF (qui n'existe pas encore)"; exit 2; }
mkdir -p "$dest"

# nom local, page itch.io, empreinte SHA-256 de l'archive vérifiée le 2026-12-11
fetch() {
    name="$1"; page="$2"; sum="$3"; cj="$dest/.cookies"
    curl -fsS -c "$cj" -b "$cj" -L "$page" -o "$dest/.page.html"
    tok=$(grep -o 'name="csrf_token" value="[^"]*"' "$dest/.page.html" | head -1 | sed 's/.*value="//;s/"$//')
    url=$(curl -fsS -c "$cj" -b "$cj" -X POST --data-urlencode "csrf_token=$tok" "$page/download_url" | sed 's/.*"url":"//;s/".*//;s#\\/#/#g')
    curl -fsS -c "$cj" -b "$cj" -L "$url" -o "$dest/.dl.html"
    tok=$(grep -o 'name="csrf_token" value="[^"]*"' "$dest/.dl.html" | head -1 | sed 's/.*value="//;s/"$//')
    id=$(grep -o -E 'data-upload_id="[0-9]+"' "$dest/.dl.html" | head -1 | grep -o -E '[0-9]+')
    file=$(curl -fsS -c "$cj" -b "$cj" -X POST --data-urlencode "csrf_token=$tok" "$page/file/$id?source=game_download" | sed 's/.*"url":"//;s/".*//;s#\\/#/#g')
    curl -fsS -L "$file" -o "$dest/$name.zip"
    got=$(shasum -a 256 "$dest/$name.zip" | cut -d' ' -f1)
    rm -f "$cj" "$dest/.page.html" "$dest/.dl.html"
    if [ "$got" != "$sum" ]; then
        rm -f "$dest/$name.zip"
        echo "$name.zip : EMPREINTE DIFFÉRENTE ($got), archive supprimée : vérifier la licence du pack mis à jour avant de changer l'empreinte" >&2
        exit 1
    fi
    echo "$name.zip : empreinte vérifiée"
}

fetch ual1 https://quaternius.itch.io/universal-animation-library cc73fc4e495b82958207316596317a3f40b9fa38065bde1027937452da537724
fetch ual2 https://quaternius.itch.io/universal-animation-library-2 4008ea208a604773a2b2177d965f0f5d3195498b5bf838c3f5785d68e95f2a68
