"""Grand Faisceau (4x4) : la merveille de l'âge 3, un laser géant qui pousse une sonde vers une autre étoile.

Trait distinctif : le plus haut bâtiment du système, un pylône effilé haubané depuis quatre tours de condensateurs,
coiffé d'un grand anneau doré d'émetteurs (groupe Array, qui tourne pendant le décompte) autour d'une lentille de
Flux. Le faisceau lui-même, une colonne de lumière vers le ciel, est ajouté par GreatBeamModel.cs pendant le
décompte (Producing).
Axes : +X à droite de l'écran, +Y vers le fond, Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("great_beam")

# Socle carré à pans coupés, bandeau d'équipe, dalle en céramique
k.cyl("plinth", 1.98, 0.3, (0, 0, 0.15), "anodized", top=2.04, segments=8, bevel=0.03, rot=(0, 0, 22.5))
k.cyl("plinth_band", 2.1, 0.1, (0, 0, 0.35), "team", segments=8, bevel=0.015, rot=(0, 0, 22.5))
k.cyl("plinth_top", 2.0, 0.06, (0, 0, 0.43), "ceramic", segments=8, bevel=0.012, rot=(0, 0, 22.5))
k.cyl("plinth_ring", 1.05, 0.05, (0, 0, 0.48), "gold_foil", segments=16, bevel=0.0)

# Pylône effilé : fût en céramique, bagues lumineuses d'équipe
pylon = [(0.75, 0.0), (0.62, 0.6), (0.42, 1.8), (0.32, 2.6), (0.36, 2.75)]
k.lathe("pylon", pylon, (0, 0, 0.46), "ceramic", segments=12)
for i, z in enumerate((0.95, 1.75, 2.45)):
    r = 0.62 - (z - 0.46) * 0.14
    k.torus(f"pylon_ring_{i}", r, 0.035, (0, 0, z), "team_glow", segments=16, sides=4)
TOPZ = 0.46 + 2.75

# Quatre tours de condensateurs aux coins, haubans tendus vers le sommet du pylône
for i in range(4):
    a = math.radians(45 + 90 * i)
    x, y = math.cos(a) * 1.62, math.sin(a) * 1.62
    k.cyl(f"tower_{i}", 0.24, 1.15, (x, y, 1.03), "anodized", top=0.2, segments=8, bevel=0.01)
    k.cyl(f"tower_cap_{i}", 0.23, 0.12, (x, y, 1.66), "team", segments=8, bevel=0.01)
    for j, z in enumerate((0.75, 1.15)):
        k.torus(f"tower_coil_{i}_{j}", 0.24, 0.03, (x, y, z), "gold_foil", segments=12, sides=4)
    k.beam(f"stay_{i}", (x, y, 1.72), (math.cos(a) * 0.38, math.sin(a) * 0.38, TOPZ - 0.15), 0.035, "steel_edge")

# Couronne d'émetteurs : grand anneau doré, huit nœuds de Flux, rayons vers la lentille
RZ = TOPZ + 0.15
k.torus("array_ring", 1.25, 0.08, (0, 0, RZ), "gold_foil", segments=32, sides=6, group="Array")
for i in range(8):
    a = math.radians(22.5 + 45 * i)
    k.sphere(f"emitter_{i}", 0.12, (math.cos(a) * 1.25, math.sin(a) * 1.25, RZ + 0.04), "flux", segments=8, rings=4, group="Array")
    if i % 2 == 0:
        k.beam(f"spoke_{i}", (math.cos(a) * 1.18, math.sin(a) * 1.18, RZ), (math.cos(a) * 0.3, math.sin(a) * 0.3, RZ), 0.06,
               "anodized", group="Array")
k.pivot("Array", (0, 0, RZ))
k.cyl("lens_cradle", 0.38, 0.16, (0, 0, RZ), "anodized", segments=12, bevel=0.01)
k.sphere("lens", 0.32, (0, 0, RZ + 0.2), "flux", segments=12, rings=6)

# Pavillon d'équipe sur une tour, pour qu'on sache à qui est la merveille même de profil
k.cyl("flag_mast", 0.03, 0.7, (1.15, -1.15, 2.07), "steel_edge", segments=6, bevel=0.0)
k.box("flag", (0.03, 0.5, 0.3), (1.15, -0.88, 2.28), "team", bevel=0.006)

k.build()
