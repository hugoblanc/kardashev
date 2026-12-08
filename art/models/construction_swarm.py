"""Essaim de construction : l'ouvrier du système, qui récolte, bâtit et répare.

Trait distinctif : un module hexagonal autour duquel tournent trois petits drones (groupe Orbiters), et une pince
jaune vif à l'avant, le jaune des ouvriers (direction-artistique.md, section 2). Le chargement (groupe Cargo, un bloc
de minerai serré dans la pince) n'apparaît que lorsqu'il revient plein ; le rayon tracteur (Tractor) s'allume quand il récolte ou bâtit.
Dessiné à sa hauteur de vol (H) ; groupe Body pour le flottement.
Axes : l'unité regarde vers +X, Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("construction_swarm")
H = 0.35
B = "Body"

# Module central : ventre anodisé, flancs en céramique, dessus d'équipe, feu de position
k.cyl("belly", 0.2, 0.08, (0, 0, H), "anodized", top=0.24, segments=6, bevel=0.01, group=B)
k.cyl("hull", 0.24, 0.12, (0, 0, H + 0.1), "ceramic", top=0.22, segments=6, bevel=0.012, group=B)
k.cyl("deck", 0.215, 0.05, (0, 0, H + 0.18), "team", top=0.17, segments=6, bevel=0.01, group=B)
k.box("sensor", (0.08, 0.1, 0.05), (0.2, 0, H + 0.12), "glass", bevel=0.01, group=B)
k.sphere("nav", 0.03, (0, 0, H + 0.22), "team_glow", segments=6, rings=4, group=B)
for s in (-1, 1):
    k.cyl(f"thruster_{s}", 0.045, 0.08, (-0.22, s * 0.1, H + 0.06), "team_glow", segments=6, bevel=0.0, rot=(0, 90, 0), group=B)

# Pince jaune à l'avant : deux mâchoires sur un bras court
k.box("claw_arm", (0.16, 0.06, 0.05), (0.27, 0, H + 0.03), "anodized", bevel=0.01, group=B)
for s in (-1, 1):
    k.box(f"claw_{s}", (0.14, 0.04, 0.06), (0.37, s * 0.06, H + 0.03), "hardhat", bevel=0.01, rot=(0, 0, -s * 22), group=B)

# Rayon tracteur, allumé pendant la récolte et le chantier
k.cyl("tractor", 0.07, 0.3, (0.55, 0, H + 0.03), "flux", top=0.015, segments=6, bevel=0.0, rot=(0, -90, 0), group="Tractor")
k.pivot("Tractor", (0.42, 0, H + 0.03))
k.parent("Tractor", B)

# Chargement : un bloc de minerai serré dans la pince, visible de dessus
k.blob("cargo", 0.11, (0.43, 0, H + 0.05), "rock", seed=4, jitter=0.2, scale=(1.2, 1, 0.8),
       accent=("ore_crystal", lambda c, n: n.z > 0.2), group="Cargo")
k.pivot("Cargo", (0.43, 0, H + 0.05))
k.parent("Cargo", B)

# Trois petits drones qui tournent autour du module
R = 0.34
for i in range(3):
    a = 2 * math.pi * i / 3
    x, y = math.cos(a) * R, math.sin(a) * R
    k.box(f"orbiter_{i}", (0.09, 0.09, 0.05), (x, y, H + 0.12), "team", bevel=0.012, rot=(0, 0, math.degrees(a)), group="Orbiters")
    k.box(f"orbiter_eye_{i}", (0.035, 0.035, 0.03), (x, y, H + 0.155), "hardhat", bevel=0.006, group="Orbiters")
k.pivot("Orbiters", (0, 0, H + 0.12))
k.parent("Orbiters", B)

k.pivot(B, (0, 0, H))
# Dessiné à l'échelle d'un ouvrier, puis grossi : vu de dessus sur le fond sombre, il doit se lire comme un Essaim.
k.scale(1.3, (0, 0, H))
k.build(hide=("Tractor",))
