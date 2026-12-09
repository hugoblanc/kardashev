"""Torpilleur cinétique : il tire de lourdes torpilles sur les gros vaisseaux et les stations (âge 2).

Trait distinctif vu de dessus : une coque centrale étroite flanquée de deux gros tubes lance-torpilles plus longs
qu'elle, cerclés d'équipe ; le nez de chaque torpille dépasse de la bouche (groupe Payload : il disparaît au tir,
puis la torpille suivante glisse en place, TorpedoModel.cs). Éclair aux bouches (Flash). Pas de tourelle.
Style âge 2 : coque nacrée, feuille d'or, verre teinté.
Dessiné à sa hauteur de vol (H) ; groupe Body pour le flottement, Engines et Thrust (flammes, en vol seulement).
Axes : l'unité regarde vers +X, Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("torpedo")
H = 0.35
B = "Body"
TY = 0.17          # écart des tubes
TX0, TX1 = -0.36, 0.42  # arrière et bouche des tubes

# Coque centrale nacrée, dos d'équipe, cabine vitrée
hull = [(0.3, 0.0), (0.2, 0.08), (-0.42, 0.09), (-0.42, -0.09), (0.2, -0.08)]
k.extrude("hull", hull, 0.1, (0, 0, H), "pearl", bevel=0.014, rot=(90, 0, 0), group=B)
k.extrude("back", [(x * 0.94 - 0.01, y * 0.8) for x, y in hull], 0.03, (0, 0, H + 0.06), "team", bevel=0.007,
          rot=(90, 0, 0), group=B)
k.box("cab", (0.12, 0.1, 0.05), (0.1, 0, H + 0.09), "paint_white", bevel=0.012, group=B)
k.box("cab_glass", (0.025, 0.08, 0.03), (0.165, 0, H + 0.09), "glass", bevel=0.0, group=B)

# Deux pylônes et deux gros tubes, cerclages et dos d'équipe
for s in (-1, 1):
    y = s * TY
    k.box(f"pylon_fwd_{s}", (0.1, 0.12, 0.04), (0.12, s * 0.1, H), "metal_light", bevel=0.008, group=B)
    k.box(f"pylon_aft_{s}", (0.1, 0.12, 0.04), (-0.24, s * 0.1, H), "metal_light", bevel=0.008, group=B)
    k.cyl(f"tube_{s}", 0.075, TX1 - TX0, (0.5 * (TX0 + TX1), y, H), "paint_white", segments=10, bevel=0.0, rot=(0, 90, 0), group=B)
    k.box(f"tube_top_{s}", (TX1 - TX0 - 0.1, 0.1, 0.03), (0.5 * (TX0 + TX1) - 0.02, y, H + 0.07), "team", bevel=0.008, group=B)
    k.tube(f"tube_mouth_{s}", 0.085, 0.055, 0.05, (TX1, y, H), "metal_light", segments=10, rot=(0, 90, 0), group=B)
    k.tube(f"tube_ring_{s}", 0.082, 0.07, 0.04, (TX0 + 0.08, y, H), "gold_foil", segments=10, rot=(0, 90, 0), group=B)

# Les nez des torpilles chargées, qui dépassent des bouches (Payload)
for s in (-1, 1):
    k.cyl(f"warhead_{s}", 0.05, 0.08, (TX1 - 0.01, s * TY, H), "steel_edge", segments=8, bevel=0.0, rot=(0, 90, 0), group="Payload")
    k.cyl(f"warhead_tip_{s}", 0.05, 0.09, (TX1 + 0.075, s * TY, H), "team_glow", top=0.0, segments=8, bevel=0.0, rot=(0, 90, 0), group="Payload")
k.pivot("Payload", (TX1, 0, H))
k.parent("Payload", B)

# Deux réacteurs à l'arrière de la coque
for s in (-1, 1):
    k.cyl(f"engine_{s}", 0.05, 0.1, (-0.46, s * 0.05, H), "metal_light", segments=8, bevel=0.0, rot=(0, 90, 0), group=B)
    k.cyl(f"nozzle_{s}", 0.043, 0.04, (-0.52, s * 0.05, H), "team_glow", segments=8, bevel=0.0, rot=(0, 90, 0), group="Engines")
    k.cyl(f"thrust_{s}", 0.04, 0.22, (-0.54 - 0.11, s * 0.05, H), "flux", top=0.0, segments=6, bevel=0.0, rot=(0, -90, 0), group="Thrust")
k.pivot("Engines", (-0.51, 0, H))
k.parent("Engines", B)
k.pivot("Thrust", (-0.54, 0, H))
k.parent("Thrust", B)

# Éclair aux bouches des tubes
for s in (-1, 1):
    k.sphere(f"flash_{s}", 0.07, (TX1 + 0.1, s * TY, H), "flux", segments=8, rings=4, group="Flash")
k.pivot("Flash", (TX1 + 0.1, 0, H))
k.parent("Flash", B)

k.pivot(B, (0, 0, H))
k.build(hide=("Flash",))
