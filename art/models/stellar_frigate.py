"""Frégate à bouclier de glace : le vaisseau de ligne du système, qui encaisse.

Trait distinctif vu de dessus : une proue de glace blanche à facettes, un gros bloc de glace qui protège la coque
large et trapue, trois réacteurs à l'arrière. Deux ponts d'équipe, une tour de passerelle, une tourelle double
(groupe Gun) et son éclair (Flash). Dessinée à sa hauteur de vol (H) ; groupe Body pour le flottement, Engines et
Thrust (flammes, en vol seulement) pour la poussée.
Axes : l'unité regarde vers +X, Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("stellar_frigate")
H = 0.35
B = "Body"

# Coque trapue : ventre en céramique, deux ponts d'équipe, flancs anodisés
hull = [(0.34, 0.0), (0.28, 0.19), (-0.42, 0.22), (-0.52, 0.15), (-0.52, -0.15), (-0.42, -0.22), (0.28, -0.19)]
k.extrude("belly", hull, 0.14, (0, 0, H + 0.02), "ceramic", bevel=0.02, rot=(90, 0, 0), group=B)
k.extrude("skirt", [(x * 1.02, y * 1.06) for x, y in hull], 0.05, (0, 0, H - 0.06), "anodized", bevel=0.012, rot=(90, 0, 0), group=B)
k.box("deck_fore", (0.3, 0.3, 0.05), (0.08, 0, H + 0.11), "team", bevel=0.012, group=B)
k.box("deck_aft", (0.36, 0.38, 0.05), (-0.32, 0, H + 0.11), "team", bevel=0.012, group=B)
k.box("bridge", (0.14, 0.16, 0.12), (-0.18, 0, H + 0.19), "anodized", bevel=0.015, group=B)
k.box("bridge_glass", (0.03, 0.12, 0.04), (-0.11, 0, H + 0.21), "glass", bevel=0.0, group=B)
k.sphere("bridge_light", 0.025, (-0.18, 0, H + 0.27), "team_glow", segments=6, rings=4, group=B)

# Bouclier de glace à la proue : un bloc à facettes, blanc bleuté, qui déborde de la coque
k.blob("ice", 0.24, (0.44, 0, H + 0.01), "ice", subdivisions=1, jitter=0.12, scale=(1.05, 1.15, 0.6), seed=3, group=B)
k.blob("ice_2", 0.13, (0.3, 0.19, H + 0.06), "ice", subdivisions=1, jitter=0.15, scale=(1.0, 1.0, 0.8), seed=8, group=B)
k.blob("ice_3", 0.12, (0.3, -0.19, H + 0.05), "ice", subdivisions=1, jitter=0.15, scale=(1.0, 1.0, 0.8), seed=11, group=B)

# Trois réacteurs
for i, y in enumerate((-0.12, 0.0, 0.12)):
    k.cyl(f"engine_{i}", 0.06, 0.12, (-0.55, y, H + 0.02), "anodized", segments=8, bevel=0.0, rot=(0, 90, 0), group=B)
    k.cyl(f"nozzle_{i}", 0.05, 0.04, (-0.63, y, H + 0.02), "team_glow", segments=8, bevel=0.0, rot=(0, 90, 0), group="Engines")
k.pivot("Engines", (-0.62, 0, H + 0.02))
k.parent("Engines", B)
# Flammes de poussée, montrées en vol seulement (groupe Thrust)
for i, y in enumerate((-0.12, 0.0, 0.12)):
    k.cyl(f"thrust_{i}", 0.045, 0.24, (-0.65 - 0.12, y, H + 0.02), "flux", top=0.0, segments=6, bevel=0.0, rot=(0, -90, 0), group="Thrust")
k.pivot("Thrust", (-0.65, 0, H + 0.02))
k.parent("Thrust", B)

# Tourelle double sur le pont avant
GX, GZ = 0.06, H + 0.19
k.cyl("gun_base", 0.09, 0.07, (GX, 0, GZ), "anodized", segments=8, bevel=0.01, group="Gun")
k.box("gun_cap", (0.12, 0.12, 0.04), (GX, 0, GZ + 0.05), "ceramic", bevel=0.01, group="Gun")
for s in (-1, 1):
    k.cyl(f"gun_barrel_{s}", 0.022, 0.26, (GX + 0.15, s * 0.04, GZ + 0.02), "steel_edge", segments=6, bevel=0.0, rot=(0, 90, 0), group="Gun")
k.pivot("Gun", (GX, 0, GZ))
k.parent("Gun", B)
FX = GX + 0.31
k.sphere("flash", 0.055, (FX, 0, GZ + 0.02), "flux", segments=6, rings=4, group="Flash")
k.pivot("Flash", (FX, 0, GZ + 0.02))
k.parent("Flash", "Gun")

k.pivot(B, (0, 0, H))
k.build(hide=("Flash",))
