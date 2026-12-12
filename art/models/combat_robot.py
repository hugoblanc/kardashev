"""Robot de combat : une machine de guerre bipède, trapue, qui se lit d'un coup d'œil comme ni un blindé ni un fantassin.

Forme simple et provisoire (les modèles faits main seront remplacés) : deux jambes, un torse d'équipe large, une tête
plate à l'œil vert (la couleur du Calcul qui paie le robot), un canon à chaque bras.
Axes : l'unité regarde vers +X, Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("combat_robot")

for side in (-1, 1):
    y = 0.17 * side
    k.box(f"foot_{side}", (0.3, 0.12, 0.06), (0.03, y, 0.03), "metal")
    k.box(f"shin_{side}", (0.09, 0.09, 0.3), (-0.04, y, 0.2), "anodized", rot=(0, -12, 0))
    k.box(f"thigh_{side}", (0.1, 0.1, 0.26), (0.02, y, 0.44), "metal", rot=(0, 20, 0))
    k.box(f"arm_{side}", (0.12, 0.1, 0.22), (0.02, 0.34 * side, 0.74), "metal_light")
    k.box(f"gun_{side}", (0.34, 0.07, 0.07), (0.2, 0.34 * side, 0.64), "metal")
    k.box(f"muzzle_{side}", (0.04, 0.05, 0.05), (0.38, 0.34 * side, 0.64), "steel_edge")

k.box("hips", (0.22, 0.36, 0.1), (0.0, 0.0, 0.58), "anodized")
k.box("torso", (0.36, 0.5, 0.3), (0.0, 0.0, 0.78), "team", bevel=0.03)
k.box("plate", (0.04, 0.32, 0.18), (0.19, 0.0, 0.8), "metal_light")
k.box("head", (0.2, 0.2, 0.1), (0.04, 0.0, 0.98), "metal", bevel=0.02)
k.box("eye", (0.03, 0.15, 0.03), (0.145, 0.0, 0.99), "data_glow", bevel=0.004)
k.box("pack", (0.14, 0.34, 0.22), (-0.22, 0.0, 0.8), "team_glow", bevel=0.02)

k.scale(1.1, (0, 0, 0))
k.build()
