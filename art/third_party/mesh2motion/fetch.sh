#!/bin/sh
# Retélécharge les clips Mesh2Motion d'origine (CC0) depuis le dépôt officiel, à un commit épinglé, et vérifie leurs empreintes.
# Usage : art/third_party/mesh2motion/fetch.sh DOSSIER_NEUF
# Puis, pour régénérer m2m_human.glb (seulement pour ajouter un clip à trim.py et à la liste ci-dessous) :
#   Blender -b --factory-startup -P art/third_party/mesh2motion/trim.py -- DOSSIER_NEUF
# Ce ne sont que des fichiers glTF : rien n'y est exécuté.
set -e
dest="$1"
[ -n "$dest" ] && [ ! -e "$dest" ] || { echo "usage : $0 DOSSIER_NEUF (qui n'existe pas encore)"; exit 2; }
mkdir -p "$dest"
repo="https://raw.githubusercontent.com/Mesh2Motion/mesh2motion-app/342da14956893dab0d2a4687588c2ce09f423e01"

# chemin dans le dépôt, empreinte SHA-256 relevée le 2026-12-12 ; LICENSE-CC0.MD est la preuve de la licence
while read -r name sum; do
    file=$(basename "$name")
    curl -fsSL "$repo/$name" -o "$dest/$file"
    got=$(shasum -a 256 "$dest/$file" | cut -d' ' -f1)
    [ "$got" = "$sum" ] || { rm -f "$dest/$file"; echo "$name : EMPREINTE DIFFÉRENTE ($got), fichier retiré" >&2; exit 1; }
done <<EOF
LICENSE-CC0.MD 52fec1c484df708c16b4c27b2bf0d7f0d3994105c57adc4b9e6f95bcfd9de65f
static/assets/human/animations/rest-pose.glb e1669b4f6dee30e2c0723a359b269661d85aaee46ebd20d696922d3c4c05d25a
static/assets/human/animations/idle-a.glb 87b14d162867d6448bdf4f3e854e7fbd2901bcabafcc45aa06b64590c88eec15
static/assets/human/animations/walk.glb c961d6dd99856f597ef6f4d986260b5636fb55e8132ff6d0a3765cd8a34aeef1
static/assets/human/animations/jog.glb 8262507f43549549daedc4c660ee68d0aec56748140d4e81fd82b2315d37c70b
static/assets/human/animations/chop-tree.glb d783dce507331bf24b9eca4b7f993e33384e44183f6f66a314567c0121fdd99f
static/assets/human/animations/mining.glb 0f65bae918dbcb8433c0a8353d27c21fd15692a53e15d6a1b1953ada11576944
static/assets/human/animations/hammering.glb a9e559ca6bb62bff7d16e757458a0bf0cc5eec942aea8335c400ba80937c9037
static/assets/human/animations/farm-harvest.glb 2070c7bef2ef312e6d6871486e4f75bed0df0bcaccad305add608ab9125104b2
static/assets/human/animations/rifle-idle.glb d7b23200c8ecdfb9b9da030d84addefdb7e24c688b842f028477197320da39b6
static/assets/human/animations/rifle-fire.glb eb94aed2543bf06f74482b697e69cb0badbf57d98fdb13ef82af859dfd7d2d30
static/assets/human/animations/rifle-reload.glb 71a788327e6afdfd5d392ccc91f7330cb6f21cfe670cc491e436a9035be7ff08
static/assets/human/animations/rifle-walk.glb 16d936a4b47f611dffc5b046742e0dcd9a5c0021cdd3a33b325f6a4f1978546b
static/assets/human/animations/rifle-run.glb 1171c71e302ac3e7b9eab55f401ebff19a3af4fcf7a7376b46dcb305dfd71540
static/assets/human/animations/death-a.glb b2cd811cf25dd0d669b1884bac6a3a292d441eff197ea72a707b2f43a492cf14
EOF
echo "$(ls "$dest" | wc -l | tr -d ' ') fichiers (licence, squelette et clips) : empreintes vérifiées"
