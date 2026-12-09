"""Premier Pétale (3x3, au point de Lagrange L1) : le premier capteur de l'essaim de Dyson, dont l'achèvement gagne
l'âge 2 (ou ouvre le système solaire).

Trait distinctif vu de dessus : six grands pétales-miroirs dorés, nervurés d'équipe, en fleur autour d'un collecteur
lumineux, au sommet d'un mât porté par un trépied de lancement à pieds d'équipe. Les pétales (groupes Petal0 à Petal5, accrochés à
Sail) sont dessinés ouverts ; PetalModel.cs les replie en bouton pendant le chantier, puis fait tourner la corolle
et pulser le collecteur pendant le compte à rebours.
Axes : +X à droite de l'écran, +Y vers le fond, Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("first_petal")

# Trépied de lancement : anneau de base triangulaire, pieds d'équipe, jambes vers le collier du mât
FOOT_R = 1.2
feet = [(math.cos(math.radians(90 + 120 * i)) * FOOT_R, math.sin(math.radians(90 + 120 * i)) * FOOT_R) for i in range(3)]
for i, (x, y) in enumerate(feet):
    nx, ny = feet[(i + 1) % 3]
    k.beam(f"base_{i}", (x, y, 0.12), (nx, ny, 0.12), (0.12, 0.1), "metal_light")
    k.cyl(f"foot_{i}", 0.22, 0.2, (x, y, 0.12), "team", segments=6, bevel=0.015)
    k.sphere(f"foot_light_{i}", 0.06, (x, y, 0.28), "team_glow", segments=6, rings=4)
    k.beam(f"leg_{i}", (x, y, 0.2), (x * 0.18, y * 0.18, 1.15), 0.08, "gold_foil")

# Noyau de service : module nacré à bandeau d'équipe, mât, moyeu de la corolle
k.lathe("core", [(0.34, 0.0), (0.42, 0.12), (0.42, 0.85), (0.3, 1.05), (0.16, 1.15)], (0, 0, 0.1), "pearl", segments=12)
k.cyl("core_band", 0.44, 0.16, (0, 0, 0.6), "team", segments=12, bevel=0.0)
k.cyl("core_glow", 0.43, 0.04, (0, 0, 0.35), "team_glow", segments=12, bevel=0.0)
HZ = 2.45
k.cyl("mast", 0.07, HZ - 1.2, (0, 0, (1.2 + HZ) / 2), "metal_light", segments=8, bevel=0.0)
for z in (1.6, 2.0):
    k.cyl(f"mast_ring_{z}", 0.12, 0.05, (0, 0, z), "gold_foil", segments=8, bevel=0.0)

# Corolle (groupe Sail) : moyeu, collecteur de lumière (Core, montré une fois achevé), six pétales-miroirs
k.cyl("hub", 0.24, 0.16, (0, 0, HZ), "pearl", segments=12, bevel=0.01, group="Sail")
k.cyl("hub_band", 0.25, 0.05, (0, 0, HZ - 0.04), "team", segments=12, bevel=0.0, group="Sail")
k.sphere("collector", 0.2, (0, 0, HZ + 0.2), "flux", segments=12, rings=6, group="Core")
k.pivot("Core", (0, 0, HZ + 0.2))
k.parent("Core", "Sail")

TILT = -18  # pétales ouverts, levés de 18° vers le Soleil (rotation autour de Y, négative vers le haut)
petal = [(0.2, 0.0), (0.5, 0.26), (1.12, 0.3), (1.5, 0.0), (1.12, -0.3), (0.5, -0.26)]
for i in range(6):
    a = 30 + 60 * i
    g = f"Petal{i}"
    rot = (90, TILT, a)
    k.extrude(f"petal_{i}", petal, 0.03, (0, 0, HZ), "mirror", bevel=0.006, rot=rot, group=g)
    k.extrude(f"petal_back_{i}", [(x * 0.97 + 0.02, y * 0.9) for x, y in petal], 0.02, (0, 0, HZ - 0.025), "gold_foil",
              bevel=0.0, rot=rot, group=g)
    k.extrude(f"petal_rib_{i}", [(0.15, 0.06), (1.38, 0.04), (1.38, -0.04), (0.15, -0.06)], 0.05, (0, 0, HZ + 0.02),
              "team", bevel=0.0, rot=rot, group=g)
    k.pivot(g, (0, 0, HZ))
    k.parent(g, "Sail")
k.pivot("Sail", (0, 0, HZ))

k.build()
