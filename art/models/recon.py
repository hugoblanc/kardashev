"""Éclaireur : 4x4 de reconnaissance léger et ouvert (docs/design/direction-artistique.md).

Ce qui le sépare du blindé et de l'artillerie en ombre chinoise : quatre grosses roues bien sorties de la caisse,
une caisse basse sans toit, une mitrailleuse sur pivot au milieu de l'habitacle et une longue antenne fouet à fanion.
Pièces animées par ReconModel.cs : wheel_* (moyeux), Turret (affût tournant), Barrel (arme, recul), Flash (bouche),
Antenna (fouet qui ploie au roulage).
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("recon")

WR, WY = 0.09, 0.2
TOP = 0.235

# Roues : gros pneus sortis de la caisse, moyeu clair en croix pour que la rotation se lise
for side, s in (("l", 1), ("r", -1)):
    for i, x in enumerate((0.25, -0.23)):
        g = f"wheel_{side}{i}"
        k.cyl(g + "_tire", WR, 0.07, (x, s * WY, WR), "rubber", segments=10, bevel=0.014, rot=(90, 0, 0))
        k.cyl(g + "_rim", 0.05, 0.012, (x, s * (WY + 0.033), WR), "metal", segments=8, bevel=0.0, rot=(90, 0, 0))
        k.box(g + "_hub", (0.075, 0.014, 0.024), (x, s * (WY + 0.04), WR), "metal_light", bevel=0.0, group=g)
        k.box(g + "_hub2", (0.024, 0.014, 0.075), (x, s * (WY + 0.04), WR), "metal_light", bevel=0.0, group=g)
        k.pivot(g, (x, s * WY, WR))
        k.extrude(f"fender_{side}{i}", [(-0.145, 0.13), (-0.1, 0.205), (0.1, 0.205), (0.145, 0.13), (0.12, 0.125), (0.085, 0.185),
                                         (-0.085, 0.185), (-0.12, 0.125)], 0.085, (x, s * WY, 0), "olive", bevel=0.006)
    k.box("sill_" + side, (0.24, 0.05, 0.03), (0.01, s * 0.18, 0.15), "olive", bevel=0.008)

# Châssis, essieux
k.box("frame", (0.7, 0.24, 0.05), (0.01, 0, 0.1), "metal", bevel=0.01)
for x in (0.25, -0.23):
    k.cyl(f"axle_{x}", 0.022, 0.34, (x, 0, WR), "metal", segments=6, bevel=0.0, rot=(90, 0, 0))

# Caisse basse aux couleurs de l'équipe : capot plongeant, habitacle ouvert, ridelles
k.extrude("body", [(-0.37, 0.12), (0.36, 0.12), (0.43, 0.165), (0.42, 0.205), (0.1, TOP), (-0.37, TOP)], 0.32, (0, 0, 0), "team", bevel=0.012)
k.box("hood_vent", (0.1, 0.14, 0.012), (0.27, 0, 0.225), "metal", bevel=0.004)
k.box("floor", (0.44, 0.25, 0.012), (-0.13, 0, TOP + 0.005), "olive_dark", bevel=0.0)
for s in (1, -1):
    k.box(f"wall_{s}", (0.47, 0.035, 0.07), (-0.13, s * 0.143, TOP + 0.03), "team", bevel=0.01)
k.box("wall_back", (0.035, 0.32, 0.07), (-0.355, 0, TOP + 0.03), "team", bevel=0.01)
for s in (1, -1):
    k.box(f"seat_{s}", (0.08, 0.09, 0.03), (0.02, s * 0.065, TOP + 0.02), "olive_dark", bevel=0.008)
    k.box(f"seat_back_{s}", (0.025, 0.09, 0.08), (-0.025, s * 0.065, TOP + 0.05), "olive_dark", bevel=0.008)

# Pare-brise bas rabattable et son cadre
k.extrude("windshield", [(0.085, TOP), (0.115, TOP), (0.075, 0.345), (0.05, 0.345)], 0.28, (0, 0, 0), "glass", bevel=0.0)
k.box("windshield_top", (0.03, 0.31, 0.022), (0.062, 0, 0.35), "metal", bevel=0.006)
for s in (1, -1):
    k.beam(f"windshield_post_{s}", (0.11, s * 0.148, TOP), (0.062, s * 0.148, 0.35), 0.022, "metal", bevel=0.004)

# Avant : pare-buffle et phares
k.box("guard_bar", (0.03, 0.3, 0.03), (0.45, 0, 0.13), "metal", bevel=0.008)
for s in (1, -1):
    k.box(f"guard_post_{s}", (0.03, 0.03, 0.1), (0.445, s * 0.1, 0.17), "metal", bevel=0.006)
    k.box(f"headlight_{s}", (0.02, 0.055, 0.04), (0.425, s * 0.11, 0.2), "metal_light", bevel=0.004)

# Arrière : roue de secours et jerricans
k.cyl("spare", 0.075, 0.04, (-0.395, 0, 0.2), "rubber", segments=10, bevel=0.01, rot=(0, 90, 0))
k.cyl("spare_hub", 0.035, 0.012, (-0.418, 0, 0.2), "metal", segments=8, bevel=0.0, rot=(0, 90, 0))
for s in (1, -1):
    k.box(f"jerrycan_{s}", (0.07, 0.04, 0.08), (-0.31, s * 0.1, TOP + 0.04), "olive", bevel=0.01)

# Affût : colonne fixe au milieu de l'habitacle, couronne et bouclier qui tournent
TX, TZ = -0.17, 0.38
k.cyl("pedestal", 0.025, TZ - TOP, (TX, 0, (TZ + TOP) / 2), "metal", segments=6, bevel=0.0)
k.cyl("mount", 0.055, 0.025, (TX, 0, TZ + 0.012), "metal", segments=8, bevel=0.006, group="Turret")
k.box("shield", (0.022, 0.18, 0.1), (TX + 0.075, 0, TZ + 0.06), "olive", bevel=0.008, rot=(0, -12, 0), group="Turret")
k.box("shield_band", (0.026, 0.185, 0.03), (TX + 0.082, 0, TZ + 0.1), "team", bevel=0.006, rot=(0, -12, 0), group="Turret")
k.box("ammo_box", (0.06, 0.04, 0.05), (TX + 0.01, -0.055, TZ + 0.04), "olive_dark", bevel=0.008, group="Turret")
k.pivot("Turret", (TX, 0, TZ))

# Mitrailleuse : boîtier, poignées, canon long à cache-flamme ; flamme cachée hors du tir
GZ = TZ + 0.06
k.box("receiver", (0.15, 0.045, 0.05), (TX + 0.01, 0, GZ), "metal", bevel=0.008, group="Barrel")
k.box("grips", (0.03, 0.08, 0.025), (TX - 0.075, 0, GZ - 0.005), "metal", bevel=0.004, group="Barrel")
k.cyl("gun_tube", 0.016, 0.26, (TX + 0.21, 0, GZ), "metal", segments=6, bevel=0.0, rot=(0, 90, 0), group="Barrel")
k.cyl("gun_jacket", 0.024, 0.1, (TX + 0.12, 0, GZ), "metal", segments=6, bevel=0.0, rot=(0, 90, 0), group="Barrel")
k.cyl("flash_hider", 0.024, 0.04, (TX + 0.35, 0, GZ), "metal_light", segments=6, bevel=0.0, rot=(0, 90, 0), group="Barrel")
k.pivot("Barrel", (TX, 0, GZ))
MX = TX + 0.37
k.sphere("flash_ball", 0.035, (MX + 0.02, 0, GZ), "muzzle_flash", segments=6, rings=4, group="Flash")
k.cyl("flash_core", 0.045, 0.15, (MX + 0.09, 0, GZ), "muzzle_flash", top=0.0, segments=6, bevel=0.0, rot=(0, 90, 0), group="Flash")
for rot, d in (((-90, 0, -45), (1, 1, 0)), ((90, 0, 45), (1, -1, 0)), ((0, 45, 0), (1, 0, 1)), ((0, 135, 0), (1, 0, -1))):
    k.cyl(f"flash_petal_{d}", 0.022, 0.08, (MX + 0.03 + d[0] * 0.025, d[1] * 0.025, GZ + d[2] * 0.025), "muzzle_flash",
          top=0.0, segments=5, bevel=0.0, rot=rot, group="Flash")
k.pivot("Flash", (MX, 0, GZ))

# Antenne fouet à l'arrière gauche, fanion d'équipe au sommet
AX, AY, AZ = -0.33, 0.12, TOP + 0.06
k.box("antenna_base", (0.04, 0.04, 0.04), (AX, AY, AZ - 0.01), "metal", bevel=0.006)
k.beam("antenna_whip", (AX, AY, AZ), (AX - 0.03, AY, 0.8), 0.016, "metal", bevel=0.0, group="Antenna")
k.extrude("pennant", [(0.0, 0.0), (-0.1, -0.025), (0.0, -0.06)], 0.01, (AX - 0.028, AY, 0.79), "team", bevel=0.0, group="Antenna")
k.pivot("Antenna", (AX, AY, AZ))

k.parent("Barrel", "Turret")
k.parent("Flash", "Barrel")
k.build(hide=("Flash",))
