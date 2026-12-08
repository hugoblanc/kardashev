"""Remorqueur d'astéroïdes : l'unité de siège du système, lente, qui lance des astéroïdes sur les bâtiments.

Trait distinctif : il pousse devant lui un gros rocher (groupe Payload) serré entre deux longs rails de lancement ;
à l'arrière, un bloc moteur trapu à quatre tuyères. Au tir, le rocher part (TugModel.cs le cache, puis un
nouveau rocher glisse dans les rails) et la bouche des rails s'allume (Flash).
Dessiné à sa hauteur de vol (H) ; groupe Body pour le flottement, Engines et Thrust
(flammes, en vol seulement) pour la poussée.
Axes : l'unité regarde vers +X, Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("tug")
H = 0.35
B = "Body"

# Bloc moteur : caisson en céramique, toit d'équipe, flancs anodisés
k.box("block", (0.42, 0.46, 0.22), (-0.38, 0, H + 0.06), "ceramic", bevel=0.03, group=B)
k.box("block_roof", (0.4, 0.44, 0.05), (-0.39, 0, H + 0.19), "team", bevel=0.015, group=B)
k.box("block_keel", (0.46, 0.5, 0.06), (-0.38, 0, H - 0.07), "anodized", bevel=0.015, group=B)
k.box("cab", (0.14, 0.24, 0.1), (-0.12, 0, H + 0.14), "anodized", bevel=0.015, group=B)
k.box("cab_glass", (0.03, 0.2, 0.04), (-0.05, 0, H + 0.15), "glass", bevel=0.0, group=B)

# Quatre tuyères à l'arrière
for i, (y, z) in enumerate([(-0.12, 0.0), (0.12, 0.0), (-0.12, 0.12), (0.12, 0.12)]):
    k.cyl(f"engine_{i}", 0.06, 0.1, (-0.63, y, H + z), "anodized", segments=8, bevel=0.0, rot=(0, 90, 0), group=B)
    k.cyl(f"nozzle_{i}", 0.05, 0.04, (-0.7, y, H + z), "team_glow", segments=8, bevel=0.0, rot=(0, 90, 0), group="Engines")
k.pivot("Engines", (-0.7, 0, H + 0.06))
k.parent("Engines", B)
# Flammes de poussée, montrées en vol seulement (groupe Thrust)
for i, y in enumerate((-0.12, 0.12)):
    k.cyl(f"thrust_{i}", 0.06, 0.24, (-0.72 - 0.12, y, H + 0.06), "flux", top=0.0, segments=6, bevel=0.0, rot=(0, -90, 0), group="Thrust")
k.pivot("Thrust", (-0.72, 0, H + 0.06))
k.parent("Thrust", B)

# Deux rails de lancement vers l'avant, bandes d'équipe, mâchoires qui serrent le rocher
for s in (-1, 1):
    k.box(f"rail_{s}", (0.78, 0.06, 0.08), (0.2, s * 0.24, H + 0.04), "anodized", bevel=0.012, group=B)
    k.box(f"rail_band_{s}", (0.5, 0.065, 0.03), (0.12, s * 0.24, H + 0.095), "team", bevel=0.006, group=B)
    k.box(f"rail_coil_{s}", (0.06, 0.09, 0.11), (0.52, s * 0.24, H + 0.04), "steel_edge", bevel=0.01, group=B)
    k.box(f"jaw_{s}", (0.14, 0.08, 0.06), (0.3, s * 0.19, H + 0.04), "steel_edge", bevel=0.01, rot=(0, 0, s * 25), group=B)
k.box("rail_bridge", (0.08, 0.5, 0.06), (-0.16, 0, H + 0.04), "anodized", bevel=0.01, group=B)

# Le rocher, serré entre les rails
k.blob("payload", 0.2, (0.3, 0, H + 0.05), "rock", subdivisions=1, jitter=0.22, scale=(1.1, 0.95, 0.85), seed=5,
       accent=("rock_dark", lambda c, n: n.z < -0.2), group="Payload")
k.pivot("Payload", (0.3, 0, H + 0.05))
k.parent("Payload", B)

# Éclair de lancement à la bouche des rails
k.sphere("flash", 0.09, (0.62, 0, H + 0.05), "flux", segments=8, rings=4, group="Flash")
k.pivot("Flash", (0.62, 0, H + 0.05))
k.parent("Flash", B)

k.pivot(B, (0, 0, H))
k.build(hide=("Flash",))
