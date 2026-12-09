"""Anneau d'habitat (3x3) : le logement de l'équipage dans le système solaire (+20 de population).

Trait distinctif vu de dessus : un tore de Stanford en céramique, ceint de verrières éclairées et de modules
d'équipe, autour d'un moyeu anodisé sur un socle hexagonal ; au-dessus, sur un mât, un miroir hexagonal doré incliné
vers la caméra renvoie la lumière du Soleil dans l'anneau.
L'anneau (groupe Ring) tourne lentement quand l'habitat est habité (SolarHabitatModel.cs).
Axes : +X à droite de l'écran, +Y vers le fond, Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("solar_habitat")

RZ, RR = 0.62, 1.15  # hauteur et rayon de l'anneau

# Socle hexagonal sous le moyeu : dessous anodisé, bandeau d'équipe, dessus en céramique
k.cyl("base_hull", 0.5, 0.18, (0, 0, 0.09), "anodized", top=0.56, segments=6, bevel=0.015, rot=(0, 0, 30))
k.cyl("base_band", 0.6, 0.07, (0, 0, 0.21), "team", segments=6, bevel=0.01, rot=(0, 0, 30))

# Moyeu : colonne anodisée, coiffe d'équipe
k.cyl("hub", 0.3, 0.7, (0, 0, 0.6), "anodized", segments=12, bevel=0.012)
k.cyl("hub_cap", 0.36, 0.12, (0, 0, 1.0), "team", top=0.28, segments=12, bevel=0.01)

# Anneau (groupe Ring) : tore en céramique, verrières lumineuses dessus, modules d'équipe, six rayons
k.torus("ring", RR, 0.2, (0, 0, RZ), "ceramic", segments=36, sides=8, group="Ring")
k.torus("ring_glass", RR, 0.13, (0, 0, RZ + 0.12), "window_lit", segments=36, sides=6, group="Ring")
for i in range(6):
    a = math.pi / 3 * i
    c, s = math.cos(a), math.sin(a)
    k.beam(f"spoke_{i}", (c * 0.3, s * 0.3, RZ), (c * (RR - 0.16), s * (RR - 0.16), RZ), (0.08, 0.06), "anodized", group="Ring")
    b = a + math.pi / 6
    k.box(f"pod_{i}", (0.3, 0.56, 0.5), (math.cos(b) * RR, math.sin(b) * RR, RZ + 0.04), "team", bevel=0.03,
          rot=(0, 0, math.degrees(b)), group="Ring")
k.pivot("Ring", (0, 0, RZ))

# Mât et miroir doré incliné vers la caméra, au-dessus du moyeu
TILT = 28
MZ = 1.95
k.cyl("mast", 0.05, MZ - 1.0, (0, 0, (MZ + 1.0) / 2), "steel_edge", segments=6, bevel=0.0)
k.cyl("mirror", 0.55, 0.04, (0, 0, MZ), "mirror", segments=6, bevel=0.01, rot=(TILT, 0, 0))
k.cyl("mirror_back", 0.59, 0.04, (0, 0.02, MZ - 0.035), "anodized", segments=6, bevel=0.008, rot=(TILT, 0, 0))
k.sphere("mirror_node", 0.07, (0, 0, MZ + 0.05), "team_glow", segments=8, rings=4)

k.build()
