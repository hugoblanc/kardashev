"""Corvette à laser : rapide et légère, elle chasse les Nuées (triangle Corvette > Nuée > Frégate > Corvette).

Trait distinctif vu de dessus : une aiguille, la coque la plus longue et la plus fine du système, deux ailerons
en flèche à l'arrière et deux réacteurs. Dos d'équipe ; tourelle laser jumelée sur le dos (groupe Gun) ;
éclair de tir (Flash). Dessinée à sa hauteur de vol (H) ; groupe Body pour le flottement,
Engines et Thrust (flammes, en vol seulement) pour la poussée.
Axes : l'unité regarde vers +X, Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("corvette")
H = 0.35
B = "Body"

# Coque en aiguille : ventre en céramique, dos d'équipe, arête anodisée
hull = [(0.5, 0.0), (0.2, 0.065), (-0.3, 0.095), (-0.4, 0.07), (-0.4, -0.07), (-0.3, -0.095), (0.2, -0.065)]
k.extrude("belly", hull, 0.07, (0, 0, H), "ceramic", bevel=0.012, rot=(90, 0, 0), group=B)
k.extrude("back", [(x * 0.93 - 0.01, y * 0.8) for x, y in hull], 0.04, (0, 0, H + 0.05), "team", bevel=0.012, rot=(90, 0, 0), group=B)
k.box("spine", (0.32, 0.035, 0.035), (-0.12, 0, H + 0.08), "anodized", bevel=0.008, group=B)
k.box("canopy", (0.1, 0.06, 0.035), (0.14, 0, H + 0.075), "glass", bevel=0.01, group=B)

# Ailerons en flèche, bords d'équipe
for s in (-1, 1):
    fin = [(-0.12, 0.0), (-0.36, 0.24), (-0.42, 0.24), (-0.38, 0.0)]
    k.extrude(f"fin_{s}", [(x, y * s) for x, y in fin], 0.025, (0, 0, H + 0.01), "anodized", bevel=0.006, rot=(90, 0, 0), group=B)
    k.box(f"fin_tip_{s}", (0.08, 0.03, 0.03), (-0.39, s * 0.235, H + 0.015), "team", bevel=0.006, group=B)

# Deux réacteurs, tuyères lumineuses (groupe Engines)
for s in (-1, 1):
    k.cyl(f"engine_{s}", 0.045, 0.16, (-0.38, s * 0.06, H + 0.01), "anodized", segments=8, bevel=0.0, rot=(0, 90, 0), group=B)
    k.cyl(f"nozzle_{s}", 0.04, 0.04, (-0.47, s * 0.06, H + 0.01), "team_glow", segments=8, bevel=0.0, rot=(0, 90, 0), group="Engines")
k.pivot("Engines", (-0.46, 0, H + 0.01))
k.parent("Engines", B)
# Flammes de poussée, montrées en vol seulement (groupe Thrust)
for i, y in enumerate((-0.06, 0.06)):
    k.cyl(f"thrust_{i}", 0.035, 0.2, (-0.49 - 0.1, y, H + 0.01), "flux", top=0.0, segments=6, bevel=0.0, rot=(0, -90, 0), group="Thrust")
k.pivot("Thrust", (-0.49, 0, H + 0.01))
k.parent("Thrust", B)

# Tourelle laser jumelée sur le dos
GX, GZ = 0.02, H + 0.11
k.cyl("gun_base", 0.055, 0.04, (GX, 0, GZ), "anodized", segments=8, bevel=0.0, group="Gun")
for s in (-1, 1):
    k.cyl(f"gun_barrel_{s}", 0.014, 0.2, (GX + 0.11, s * 0.025, GZ + 0.01), "steel_edge", segments=6, bevel=0.0, rot=(0, 90, 0), group="Gun")
k.pivot("Gun", (GX, 0, GZ))
k.parent("Gun", B)
FX = GX + 0.24
k.sphere("flash", 0.04, (FX, 0, GZ + 0.01), "flux", segments=6, rings=4, group="Flash")
k.pivot("Flash", (FX, 0, GZ + 0.01))
k.parent("Flash", "Gun")

k.pivot(B, (0, 0, H))
k.build(hide=("Flash",))
