"""Capsule de retour : la capsule qui redescend de l'orbite vers la Terre perdue, payée en Matériaux avancés et Hélium-3.

Trait distinctif vu de dessus : un cône trapu d'équipe sur un large bouclier thermique noirci qui déborde, coiffé du
caisson blanc des parachutes repliés et d'une balise ; dessous, un petit module de service cylindrique à deux ailettes
solaires. Vue surtout en icône dans la file du Dock orbital.
Axes : +X vers l'avant, Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("return_capsule")
Z0 = 0.22   # dessus du module de service

# Module de service : tronc cylindrique, deux ailettes solaires, tuyère
k.cyl("trunk", 0.2, 0.14, (0, 0, Z0 - 0.07), "metal_light", top=0.22, segments=12, bevel=0.01)
k.cyl("trunk_band", 0.205, 0.035, (0, 0, Z0 - 0.11), "team", segments=12, bevel=0.0)
k.cyl("nozzle", 0.07, 0.07, (0, 0, Z0 - 0.17), "metal", top=0.04, segments=8, bevel=0.0)
for s in (-1, 1):
    k.box(f"fin_{s}", (0.13, 0.19, 0.018), (0, s * 0.32, Z0 - 0.068), "solar", bevel=0.004)
    k.box(f"fin_frame_{s}", (0.16, 0.22, 0.012), (0, s * 0.32, Z0 - 0.074), "paint_white", bevel=0.004)
    k.box(f"fin_arm_{s}", (0.02, 0.1, 0.02), (0, s * 0.19, Z0 - 0.07), "steel_edge", bevel=0.0)

# Bouclier thermique noirci qui déborde du cône
k.cyl("shield", 0.27, 0.05, (0, 0, Z0 + 0.025), "soot", top=0.255, segments=16, bevel=0.01)

# Cône d'équipe, bandeau nacré et hublots
k.cyl("cone", 0.24, 0.24, (0, 0, Z0 + 0.17), "team", top=0.12, segments=16, bevel=0.012)
k.cyl("cone_band", 0.2, 0.04, (0, 0, Z0 + 0.22), "pearl", top=0.185, segments=16, bevel=0.0)
for i, deg in enumerate((0, 45, -45)):
    a = math.radians(deg)
    k.box(f"porthole_{i}", (0.04, 0.06, 0.05), (math.cos(a) * 0.185, math.sin(a) * 0.185, Z0 + 0.14), "glass", bevel=0.008, rot=(0, 0, deg))

# Caisson des parachutes repliés, balise au sommet
k.cyl("chute_box", 0.12, 0.07, (0, 0, Z0 + 0.32), "paint_white", top=0.1, segments=12, bevel=0.01)
for i in range(4):
    k.box(f"chute_seam_{i}", (0.2, 0.012, 0.075), (0, 0, Z0 + 0.32), "metal_light", bevel=0.0, rot=(0, 0, 45 * i))
k.sphere("beacon", 0.035, (0, 0, Z0 + 0.39), "team_glow", segments=6, rings=4)

k.build()
