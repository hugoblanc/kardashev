"""Frégate laser : le gros vaisseau de ligne de l'orbite (âge 2).

Trait distinctif vu de dessus : la plus longue coque de l'orbite, un pont d'équipe sur toute sa longueur, une grosse
tourelle laser à l'avant (groupe Gun, lentille lumineuse, éclair Flash), une passerelle étagée au milieu et deux
paires d'ailettes radiateurs blanches déployées en travers ; deux réacteurs à l'arrière.
Style âge 2 : coque nacrée, feuille d'or sur les réservoirs, verre teinté.
Dessinée à sa hauteur de vol (H) ; groupe Body pour le flottement, Engines et Thrust (flammes, en vol seulement).
Axes : l'unité regarde vers +X, Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("frigate")
H = 0.35
B = "Body"

# Coque nacrée en long hexagone, pont d'équipe dessus
hull = [(0.6, 0.0), (0.42, 0.12), (-0.38, 0.15), (-0.52, 0.12), (-0.52, -0.12), (-0.38, -0.15), (0.42, -0.12)]
k.extrude("hull", hull, 0.11, (0, 0, H), "pearl", bevel=0.015, rot=(90, 0, 0), group=B)
k.extrude("deck", [(x * 0.95 - 0.01, y * 0.82) for x, y in hull], 0.03, (0, 0, H + 0.065), "team", bevel=0.008,
          rot=(90, 0, 0), group=B)
k.box("keel", (0.8, 0.14, 0.05), (-0.04, 0, H - 0.07), "metal_light", bevel=0.012, group=B)

# Passerelle étagée : deux blocs blancs, toit d'équipe, verre teinté vers l'avant
k.box("bridge_lo", (0.3, 0.18, 0.08), (-0.12, 0, H + 0.11), "paint_white", bevel=0.015, group=B)
k.box("bridge_hi", (0.16, 0.13, 0.07), (-0.16, 0, H + 0.185), "paint_white", bevel=0.012, group=B)
k.box("bridge_roof", (0.17, 0.14, 0.025), (-0.16, 0, H + 0.23), "team", bevel=0.006, group=B)
k.box("bridge_glass", (0.025, 0.11, 0.035), (-0.075, 0, H + 0.19), "glass", bevel=0.0, group=B)
k.cyl("mast", 0.012, 0.12, (-0.22, 0, H + 0.29), "steel_edge", segments=6, bevel=0.0, group=B)

# Ailettes radiateurs blanches, déployées en travers, liseré doré
for i, x in enumerate((-0.02, -0.3)):
    for s in (-1, 1):
        k.box(f"radiator_{i}_{s}", (0.13, 0.22, 0.012), (x, s * 0.26, H + 0.02), "paint_white", bevel=0.004, group=B)
        k.box(f"radiator_rib_{i}_{s}", (0.02, 0.22, 0.02), (x, s * 0.26, H + 0.025), "gold_foil", bevel=0.0, group=B)

# Réservoirs latéraux en feuille d'or
for s in (-1, 1):
    k.cyl(f"tank_{s}", 0.045, 0.22, (-0.38, s * 0.15, H - 0.01), "gold_foil", segments=8, bevel=0.0, rot=(0, 90, 0), group=B)

# Deux réacteurs, tuyères lumineuses (Engines) et flammes (Thrust)
for s in (-1, 1):
    k.cyl(f"engine_{s}", 0.065, 0.14, (-0.57, s * 0.075, H), "metal_light", segments=10, bevel=0.0, rot=(0, 90, 0), group=B)
    k.cyl(f"nozzle_{s}", 0.055, 0.05, (-0.66, s * 0.075, H), "team_glow", segments=10, bevel=0.0, rot=(0, 90, 0), group="Engines")
    k.cyl(f"thrust_{s}", 0.05, 0.26, (-0.69 - 0.13, s * 0.075, H), "flux", top=0.0, segments=6, bevel=0.0, rot=(0, -90, 0), group="Thrust")
k.pivot("Engines", (-0.65, 0, H))
k.parent("Engines", B)
k.pivot("Thrust", (-0.69, 0, H))
k.parent("Thrust", B)

# Grosse tourelle laser à l'avant : tourelle nacrée, liseré d'équipe, long tube et lentille lumineuse
GX, GZ = 0.26, H + 0.12
k.cyl("gun_ring", 0.1, 0.04, (GX, 0, GZ - 0.02), "metal_light", segments=12, bevel=0.0, group="Gun")
k.box("gun_house", (0.2, 0.15, 0.08), (GX, 0, GZ + 0.03), "pearl", bevel=0.02, group="Gun")
k.box("gun_band", (0.205, 0.155, 0.02), (GX, 0, GZ + 0.05), "team", bevel=0.005, group="Gun")
k.cyl("gun_barrel", 0.028, 0.34, (GX + 0.25, 0, GZ + 0.03), "steel_edge", segments=8, bevel=0.0, rot=(0, 90, 0), group="Gun")
k.cyl("gun_coil", 0.04, 0.05, (GX + 0.18, 0, GZ + 0.03), "metal_light", segments=8, bevel=0.0, rot=(0, 90, 0), group="Gun")
k.cyl("gun_lens", 0.034, 0.025, (GX + 0.42, 0, GZ + 0.03), "team_glow", segments=8, bevel=0.0, rot=(0, 90, 0), group="Gun")
k.pivot("Gun", (GX, 0, GZ))
k.parent("Gun", B)
FX = GX + 0.47
k.sphere("flash", 0.06, (FX, 0, GZ + 0.03), "flux", segments=8, rings=4, group="Flash")
k.pivot("Flash", (FX, 0, GZ + 0.03))
k.parent("Flash", "Gun")

k.pivot(B, (0, 0, H))
k.build(hide=("Flash",))
