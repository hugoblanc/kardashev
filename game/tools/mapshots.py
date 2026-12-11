#!/usr/bin/env python3
"""Vignettes du choix de carte : garde la vue choisie de chaque type, la recadre et la réduit.

Usage : mapshots.py <dossier des captures> <dossier de sortie> [types...]
Les captures viennent de MapShots.cs (game/tools/mapshots.sh) : <type>-<rang>-<distance>.png en 1600x900.
"""
import sys
from pathlib import Path

from PIL import Image, ImageEnhance

# La vue gardée pour chaque type : rang de la vue (1 = la mieux notée) et distance de caméra.
# Choisies en regardant les six vues de chaque type (graine 1) : ce qui rend le type reconnaissable d'un coup d'œil.
VUES = {
    "continent": (1, 30),    # une base, ses bosquets et son métal sur une terre tempérée ouverte
    "lakes": (3, 30),        # plusieurs lacs à contourner
    "highlands": (2, 44),    # le massif enneigé et ses rochers au-dessus des alpages
    "desert": (3, 30),       # une mesa à rampe et une oasis
    "tundra": (1, 30),       # un lac qui gèle, des conifères dans la neige
    "jungle": (1, 44),       # rivière, lac et forêt dense
    "savanna": (1, 44),      # le plateau central et son métal, un point d'eau
    "archipelago": (3, 44),  # des îles reliées par des bancs de sable
    "pangaea": (2, 44),      # neige, lac, désert et prairie autour d'une base
}
TAILLE = (512, 288)
# Recadrage au centre, un peu vers le bas : le haut d'une vue inclinée est flou et peut montrer le mur du bord.
GAUCHE, HAUT, LARGEUR = 0.06, 0.10, 0.88


def vignette(source: Path, cible: Path) -> None:
    img = Image.open(source).convert("RGB")
    w, h = img.size
    box = (round(w * GAUCHE), round(h * HAUT), round(w * (GAUCHE + LARGEUR)), round(h * (HAUT + LARGEUR)))
    img = img.crop(box).resize(TAILLE, Image.LANCZOS)
    # Un peu plus de couleur et de contraste : la vignette est petite, à côté d'une interface sombre.
    img = ImageEnhance.Color(img).enhance(1.12)
    img = ImageEnhance.Contrast(img).enhance(1.06)
    img.save(cible, optimize=True)


def main() -> None:
    captures, sortie = Path(sys.argv[1]), Path(sys.argv[2])
    types = sys.argv[3:] or list(VUES)
    sortie.mkdir(parents=True, exist_ok=True)
    inconnus = [t for t in types if t not in VUES]
    if inconnus:
        sys.exit(f"Types inconnus : {', '.join(inconnus)} (attendus : {', '.join(VUES)})")
    for t in types:
        rang, distance = VUES[t]
        source = captures / f"{t}-{rang}-{distance}.png"
        if not source.exists():
            sys.exit(f"Capture manquante : {source}")
        cible = sortie / f"{t}.png"
        vignette(source, cible)
        (sortie / f"{t}.png.import").write_text('[remap]\n\nimporter="keep"\n')
        print(f"vignette : {cible} ({cible.stat().st_size // 1024} Ko)")


if __name__ == "__main__":
    main()
