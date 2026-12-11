"""Ouvrier américain contemporain, squeletté (art/lib/humanoid.py, mannequin et animations Quaternius CC0).

Brief : ouvrier de chantier américain, carré et massif.
- Silhouette : épaules larges, capuche de sweat qui dépasse dans le dos, jean droit, grosses chaussures.
- Couvre-chef : casque jaune à bord intégral (« full brim »), un disque large qui se lit de haut.
- Tenue : sweat à capuche gris sous un gilet haute visibilité aux couleurs de l'équipe, jean,
  ceinture porte-outils, gants et chaussures de sécurité en cuir brun.
- Palette : jaune du casque, gris du sweat, couleur d'équipe, bleu du jean, brun du cuir.
- Accessoire distinctif : la capuche grise et la poche à outils sur la hanche.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from humanoid import Humanoid  # noqa: E402
from worker_gear import face, gear, paint_head  # noqa: E402

k = Humanoid("worker_usa", head_scale=1.5)
k.inflate({"chest": 0.05, "belly": 0.045, "upperarm": 0.038, "forearm": 0.03, "foot": 0.026, "thigh": 0.024, "calf": 0.02})


def paint(zone, p):
    if zone in ("head", "neck"):
        return paint_head(zone, p)
    if zone in ("chest", "belly"):
        return "team"
    if zone == "hips":
        return "boot" if p.z > 0.97 else "denim"
    if zone in ("upperarm", "forearm"):
        return "concrete_dark"
    if zone in ("hand", "foot"):
        return "boot"
    return "denim"


k.outfit(paint)
face(k)

# Casque à bord intégral : le bord fait tout le tour, plus large que les épaules vues de dessus.
lo, hi = k.extent("head")
c = (lo + hi) / 2
r = (hi.y - lo.y) / 2
base = hi.z - r * 0.62
k.dome("helmet", r * 1.1, (c.x, c.y, base), "hardhat", segments=14, rings=4, height=r * 0.8, bone="Head")
k.cyl("brim", r * 1.85, 0.018, (c.x + r * 0.05, c.y, base + 0.004), "hardhat", segments=16, bevel=0.006, bone="Head")

# Capuche du sweat, rabattue dans le dos sous le casque.
neck = k.joint("neck_01")
k.sphere("hood", 0.06, (neck.x - 0.055, neck.y, neck.z - 0.005), "concrete_dark", segments=8, rings=5,
         scale=(0.8, 1.25, 0.75), bone="spine_03")

# Ceinture porte-outils : poche de cuir sur la hanche droite.
hip = k.joint("thigh_r")
k.box("pouch", (0.075, 0.04, 0.075), (hip.x + 0.01, hip.y - 0.08, hip.z + 0.005), "boot", bevel=0.01, bone="pelvis")

gear(k)
k.build(hide=("tool_", "cargo_"))
