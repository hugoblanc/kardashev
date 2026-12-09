"""Chasseur orbital : le plus petit et le plus vif des vaisseaux de l'orbite (âge 2).

Trait distinctif vu de dessus : un delta trapu en flèche, presque aussi large que long, ailes d'équipe sur un
intrados blanc, saumons d'équipe relevés ; un seul gros réacteur à l'arrière ; une tourelle à deux canons sur le nez
(groupe Gun) et son éclair de tir (Flash). Style âge 2 : coque nacrée, verre teinté.
Agrandi de 1,1 autour de sa hauteur de vol pour rester lisible à côté de la Frégate.
Dessiné à sa hauteur de vol (H) ; groupe Body pour le flottement, Engines et Thrust (flammes, en vol seulement).
Axes : l'unité regarde vers +X, Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("fighter")
H = 0.35
B = "Body"

# Aile delta : intrados blanc, extrados d'équipe un peu en retrait (il couvre l'essentiel de la vue de dessus)
wing = [(0.3, 0.0), (0.02, 0.1), (-0.2, 0.3), (-0.3, 0.3), (-0.25, 0.0)]
wing = wing + [(x, -y) for x, y in reversed(wing[1:-1])]
k.extrude("wing", wing, 0.035, (0, 0, H), "paint_white", bevel=0.01, rot=(90, 0, 0), group=B)
k.extrude("wing_top", [(x * 0.94 - 0.005, y * 0.92) for x, y in wing], 0.02, (0, 0, H + 0.025), "team", bevel=0.006,
          rot=(90, 0, 0), group=B)

# Fuselage nacré, nez effilé, verrière teintée
k.hull("fuselage", [(-0.26, -0.065, -0.03), (-0.26, 0.065, -0.03), (-0.26, -0.065, 0.06), (-0.26, 0.065, 0.06),
                    (0.12, -0.06, -0.03), (0.12, 0.06, -0.03), (0.12, -0.05, 0.07), (0.12, 0.05, 0.07),
                    (0.36, 0.0, 0.0), (0.36, 0.0, 0.02)], (0, 0, H + 0.02), "pearl", bevel=0.012, group=B)
k.hull("canopy", [(-0.02, -0.04, 0.0), (-0.02, 0.04, 0.0), (0.16, -0.03, 0.0), (0.16, 0.03, 0.0), (0.03, 0.0, 0.05),
                  (0.1, 0.0, 0.035)], (0, 0, H + 0.09), "glass", bevel=0.008, group=B)

# Saumons relevés, d'équipe
for s in (-1, 1):
    k.hull(f"fin_{s}", [(x, s * 0.29 + d, z) for x, z in ((-0.3, 0.0), (-0.17, 0.0), (-0.29, 0.13), (-0.25, 0.13)) for d in (-0.012, 0.012)],
           (0, 0, H + 0.02), "team", bevel=0.004, group=B)

# Un gros réacteur central, tuyère lumineuse (Engines)
k.cyl("engine", 0.07, 0.14, (-0.3, 0, H + 0.03), "metal_light", segments=10, bevel=0.0, rot=(0, 90, 0), group=B)
k.cyl("nozzle", 0.06, 0.05, (-0.39, 0, H + 0.03), "team_glow", segments=10, bevel=0.0, rot=(0, 90, 0), group="Engines")
k.pivot("Engines", (-0.38, 0, H + 0.03))
k.parent("Engines", B)
k.cyl("thrust", 0.055, 0.24, (-0.42 - 0.12, 0, H + 0.03), "flux", top=0.0, segments=6, bevel=0.0, rot=(0, -90, 0), group="Thrust")
k.pivot("Thrust", (-0.42, 0, H + 0.03))
k.parent("Thrust", B)

# Tourelle à deux canons sur le nez
GX, GZ = 0.17, H + 0.1
k.cyl("gun_base", 0.045, 0.035, (GX, 0, GZ), "metal_light", segments=8, bevel=0.0, group="Gun")
for s in (-1, 1):
    k.cyl(f"gun_barrel_{s}", 0.016, 0.2, (GX + 0.1, s * 0.03, GZ + 0.01), "steel_edge", segments=6, bevel=0.0, rot=(0, 90, 0), group="Gun")
k.pivot("Gun", (GX, 0, GZ))
k.parent("Gun", B)
FX = GX + 0.23
k.sphere("flash", 0.045, (FX, 0, GZ + 0.01), "flux", segments=6, rings=4, group="Flash")
k.pivot("Flash", (FX, 0, GZ + 0.01))
k.parent("Flash", "Gun")

k.pivot(B, (0, 0, H))
k.scale(1.1, about=(0, 0, H))
k.build(hide=("Flash",))
