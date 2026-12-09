"""Module de station : un module pressurisé lancé du Pas de tir, qui devient un Dock orbital à son arrivée.

Trait distinctif vu de dessus : un gros cylindre nacré couché, coiffé d'une large bande d'équipe sur le dos, un
anneau d'amarrage à l'avant et deux grandes ailes solaires en croix à l'arrière (groupe Wings, qui s'orientent
lentement vers le Soleil dans StationModuleModel.cs). Vu surtout en icône dans la file du Pas de tir.
Axes : +X vers l'avant, Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("station_module")
H = 0.42
L, R = 0.62, 0.15

# Coque pressurisée nacrée, couchée selon X, avec cerclages d'équipe et une selle d'équipe sur le dos
k.cyl("hull", R, L, (0, 0, H), "pearl", segments=14, bevel=0.01, rot=(0, 90, 0))
for i, x in enumerate((-0.22, 0.0, 0.22)):
    k.cyl(f"band_{i}", R + 0.012, 0.05, (x, 0, H), "team", segments=14, bevel=0.0, rot=(0, 90, 0))
k.box("saddle", (0.46, 0.14, 0.05), (0, 0, H + R - 0.005), "team", bevel=0.015)
k.box("window", (0.1, 0.05, 0.02), (0.12, 0, H + R + 0.025), "glass", bevel=0.006)
k.sphere("beacon", 0.03, (-0.15, 0, H + R + 0.04), "team_glow", segments=6, rings=4)

# Avant : cône de raccord et anneau d'amarrage
k.cyl("nose", R, 0.08, (L / 2 + 0.04, 0, H), "metal_light", top=0.09, segments=14, bevel=0.0, rot=(0, 90, 0))
k.torus("dock_ring", 0.085, 0.025, (L / 2 + 0.1, 0, H), "steel_edge", segments=14, sides=5, rot=(0, 90, 0))
k.cyl("hatch", 0.06, 0.02, (L / 2 + 0.1, 0, H), "metal", segments=10, bevel=0.0, rot=(0, 90, 0))

# Arrière : cloison en feuille d'or, poutre et ailes solaires
k.cyl("aft", R - 0.01, 0.06, (-L / 2 - 0.03, 0, H), "gold_foil", segments=14, bevel=0.0, rot=(0, 90, 0))
WX = -L / 2 - 0.09
k.cyl("truss", 0.025, 0.96, (WX, 0, H), "metal_light", segments=6, bevel=0.0, rot=(90, 0, 0), group="Wings")
for s in (-1, 1):
    k.box(f"wing_{s}", (0.22, 0.34, 0.02), (WX, s * 0.3, H + 0.004), "solar", bevel=0.004, group="Wings")
    k.box(f"wing_frame_{s}", (0.26, 0.38, 0.014), (WX, s * 0.3, H - 0.002), "paint_white", bevel=0.004, group="Wings")
    k.box(f"wing_rim_{s}", (0.27, 0.04, 0.03), (WX, s * 0.49, H), "team", bevel=0.005, group="Wings")
    k.box(f"wing_spar_{s}", (0.035, 0.38, 0.03), (WX, s * 0.3, H), "metal_light", bevel=0.004, group="Wings")
k.pivot("Wings", (WX, 0, H))

k.build()
