"""Piquet de grève, posé devant un bâtiment en grève (ModelDressing.cs) : brasero, pancartes et banderole.

Ce n'est pas une clé de contenu : il habille n'importe quel bâtiment, avec un ouvrier de l'équipe à côté.
Pièce animée : "Flame" (les flammes du brasero vacillent).
Axes : +X à droite de l'écran, +Y vers le fond (la caméra de jeu regarde depuis -Y), Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("picket")

# Brasero : un fût de métal noirci, percé, sur lequel dansent les flammes
k.cyl("barrel", 0.11, 0.3, (0, 0, 0.15), "soot", segments=10, bevel=0.01)
k.cyl("barrel_rim", 0.115, 0.03, (0, 0, 0.3), "metal", segments=10, bevel=0.004)
for i, (x, y) in enumerate([(0.0, -0.105), (0.075, -0.075)]):
    k.box(f"barrel_hole_{i}", (0.05, 0.03, 0.04), (x, y, 0.12), "beacon", bevel=0.0, rot=(0, 0, 45 * i))
FLAME = (0, 0, 0.3)
for i, (dx, dy, h, r) in enumerate([(0, 0, 0.26, 0.08), (0.04, 0.03, 0.18, 0.06), (-0.04, -0.02, 0.2, 0.06)]):
    k.cyl(f"flame_{i}", r, h, (dx, dy, 0.3 + h / 2), "beacon", top=0.005, segments=6, bevel=0.0, group="Flame")
k.pivot("Flame", FLAME)

# Pancartes plantées : panneaux blancs barrés de noir (le slogan, illisible à cette distance, se devine)
for i, (x, y, ry) in enumerate([(0.3, 0.05, -12), (-0.28, 0.12, 10)]):
    k.box(f"sign_stick_{i}", (0.035, 0.035, 0.6), (x, y, 0.3), "wood_light", bevel=0.004, rot=(0, ry, 0))
    k.box(f"sign_{i}", (0.3, 0.03, 0.2), (x - ry * 0.004, y - 0.02, 0.58), "paint_white", bevel=0.01, rot=(0, ry, 0))
    for j in range(2):
        k.box(f"sign_text_{i}_{j}", (0.22 - j * 0.06, 0.035, 0.04), (x - ry * 0.004, y - 0.025, 0.62 - j * 0.07), "asphalt",
              bevel=0.0, rot=(0, ry, 0))

# Banderole tendue entre deux poteaux, derrière le brasero
for x in (-0.45, 0.45):
    k.box(f"banner_pole_{x}", (0.04, 0.04, 0.7), (x, 0.3, 0.35), "wood", bevel=0.006)
k.box("banner", (0.88, 0.025, 0.2), (0, 0.29, 0.56), "paint_white", bevel=0.006)
k.box("banner_band", (0.88, 0.03, 0.06), (0, 0.275, 0.56), "safety_orange", bevel=0.0)

k.build()
