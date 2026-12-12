"""Ouvrier américain contemporain, habillé de la tenue « Worker » de Quaternius (art/lib/outfit.py, CC0).

Brief : ouvrier de chantier américain.
- Silhouette : casque de chantier jaune, gilet de sécurité aux couleurs de l'équipe à bandes réfléchissantes.
- Tenue : t-shirt gris chiné, bras nus, pantalon de travail en toile, chaussures de sécurité en cuir brun.
- Palette : jaune, couleur d'équipe, argent réfléchissant, gris chiné, bleu jean, brun.
- Accessoires (faits maison, art/lib/gear/worker.py) : hache, pioche, marteau, chargements.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from gear.worker import CLIPS_M2M, gear, hide  # noqa: E402
from nations import USA  # noqa: E402
from outfit import Outfit  # noqa: E402

k = Outfit("worker_usa", ["Worker_Body", "Worker_Legs", "Worker_Feet", "Worker_Head"])

# Matériau Quaternius -> palette. Le gilet porte la couleur d'équipe ; ses bandes et le casque partagent un jaune
# d'origine, séparés par la zone du corps.
COLOURS = {
    "Skin": "skin", "Worker_Vest": "team", "LightBrown": USA["hoodie"], "Brown": USA["denim"],
    "Brown2": USA["leather"], "Grey": USA["leather"], "Black": USA["leather"],
    "Eyebrows": "hair", "Moustache": "hair", "Eye": "hair",
}


def paint(mat, zone, p):
    if mat == "Worker_Yellow":
        return USA["hardhat"] if zone == "head" else "reflective"
    return COLOURS[mat]


k.dress(paint)
gear(k, CLIPS_M2M)
k.build(hide=hide())
