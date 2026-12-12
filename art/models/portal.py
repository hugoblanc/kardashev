"""Portail (3x3) : le noeud du réseau de transport de la galaxie, tous les Portails d'un joueur sont reliés.

Trait distinctif vu de dessus : un grand anneau debout, face à la caméra, en céramique cerclée d'or, tendu d'un voile
violet lumineux (l'horizon du passage), sur un socle hexagonal au bandeau d'équipe ; deux pylônes anodisés le tiennent,
coiffés d'un fanal d'équipe. Une couronne intérieure (groupe Ring) tourne dans le plan de l'anneau quand le Portail est
ouvert (PortalModel.cs).
Axes : +X à droite de l'écran, +Y vers le fond, Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("portal")

# Socle hexagonal : dessous anodisé, bandeau d'équipe, dalle en céramique
k.cyl("base_hull", 1.2, 0.2, (0, 0, 0.1), "anodized", top=1.28, segments=6, bevel=0.02, rot=(0, 0, 30))
k.cyl("base_band", 1.32, 0.08, (0, 0, 0.24), "team", segments=6, bevel=0.012, rot=(0, 0, 30))
k.cyl("base_top", 1.22, 0.06, (0, 0, 0.31), "ceramic", segments=6, bevel=0.01, rot=(0, 0, 30))

# L'anneau debout, dans le plan XZ (face à la caméra), et son voile
RZ, RR = 1.35, 0.92
k.torus("ring", RR, 0.13, (0, 0, RZ), "ceramic", segments=40, sides=8, rot=(90, 0, 0))
k.torus("ring_gold_front", RR + 0.02, 0.05, (0, -0.1, RZ), "gold_foil", segments=40, sides=4, rot=(90, 0, 0))
k.torus("ring_gold_back", RR + 0.02, 0.05, (0, 0.1, RZ), "gold_foil", segments=40, sides=4, rot=(90, 0, 0))
k.cyl("horizon", RR - 0.08, 0.03, (0, 0, RZ), "plasma", segments=32, bevel=0.0, rot=(90, 0, 0))

# Couronne intérieure qui tourne : six crochets d'équipe autour du voile
for i in range(6):
    a = math.pi / 3 * i
    x, z = math.cos(a) * (RR - 0.16), math.sin(a) * (RR - 0.16)
    k.box(f"clamp_{i}", (0.16, 0.2, 0.1), (x, 0, RZ + z), "team_glow", bevel=0.02, rot=(0, -math.degrees(a), 0), group="Ring")
k.pivot("Ring", (0, 0, RZ))

# Deux pylônes qui tiennent l'anneau, coiffés d'un fanal
for s in (-1, 1):
    px = s * (RR + 0.28)
    k.box(f"pylon_{s}", (0.24, 0.34, 1.3), (px, 0, 0.95), "anodized", bevel=0.03)
    k.beam(f"arm_{s}", (px - s * 0.1, 0, RZ), (s * (RR + 0.1), 0, RZ), (0.12, 0.16), "steel_edge")
    k.cyl(f"beacon_{s}", 0.09, 0.14, (px, 0, 1.68), "team_glow", segments=8, bevel=0.01)

k.build()
