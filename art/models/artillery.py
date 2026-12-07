"""Artillerie : canon automoteur sur camion 6x6 (docs/design/direction-artistique.md).

Ce qui la sépare du blindé en ombre chinoise : six roues au lieu de chenilles, une cabine avancée, et surtout un
tube très long, posé sur la cabine en route et dressé à 40 degrés en batterie, bêche plantée au sol.
Pièces animées par ArtilleryModel.cs : wheel_* (moyeux des roues), Turret (affût, pivote), Cradle (berceau, site),
Barrel (tube, recul), Flash (bouche), Spade (bêche arrière). Le modèle est dessiné tube à l'horizontale, bêche baissée.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("artillery")

WR, WY = 0.1, 0.25
DECK = 0.2

# Roues : pneus larges, moyeu clair en croix pour que la rotation se lise
for side, s in (("l", 1), ("r", -1)):
    for i, x in enumerate((0.33, -0.1, -0.3)):
        g = f"wheel_{side}{i}"
        k.cyl(g + "_tire", WR, 0.075, (x, s * WY, WR), "rubber", segments=10, bevel=0.012, rot=(90, 0, 0))
        k.box(g + "_hub", (0.1, 0.03, 0.03), (x, s * (WY + 0.03), WR), "metal_light", bevel=0.0, group=g)
        k.box(g + "_hub2", (0.03, 0.03, 0.1), (x, s * (WY + 0.03), WR), "metal_light", bevel=0.0, group=g)
        k.pivot(g, (x, s * WY, WR))
    k.box("fender_f" + side, (0.26, 0.09, 0.025), (0.33, s * WY, 0.215), "metal", bevel=0.008)
    k.box("fender_r" + side, (0.46, 0.09, 0.025), (-0.2, s * WY, 0.215), "metal", bevel=0.008)

# Châssis et plateau
k.box("frame", (0.98, 0.34, 0.08), (-0.01, 0, 0.14), "metal", bevel=0.01)
k.box("deck", (0.7, 0.44, 0.04), (-0.16, 0, DECK), "team", bevel=0.01)
for side, s in (("l", 1), ("r", -1)):
    k.box("locker_" + side, (0.5, 0.11, 0.1), (-0.13, s * 0.25, DECK + 0.06), "team", bevel=0.014)
    k.box("locker_lid_" + side, (0.12, 0.08, 0.012), (-0.02, s * 0.25, DECK + 0.115), "metal", bevel=0.004)

# Cabine avancée aux couleurs de l'équipe, pare-brise incliné
cab = [(0.2, 0.17), (0.52, 0.17), (0.53, 0.28), (0.45, 0.42), (0.2, 0.43)]
k.extrude("cab", cab, 0.5, (0, 0, 0), "team", bevel=0.016)
k.extrude("windshield", [(0.448, 0.405), (0.522, 0.295), (0.534, 0.3), (0.46, 0.412)], 0.42, (0, 0, 0), "glass", bevel=0.0)
for s in (1, -1):
    k.box(f"window_{s}", (0.13, 0.012, 0.1), (0.36, s * 0.252, 0.35), "glass", bevel=0.0)
k.box("cab_hatch", (0.08, 0.1, 0.02), (0.28, 0.12, 0.44), "metal", bevel=0.006)
k.box("bumper", (0.05, 0.52, 0.05), (0.54, 0, 0.17), "metal", bevel=0.01)
for s in (1, -1):
    k.box(f"headlight_{s}", (0.02, 0.06, 0.035), (0.535, s * 0.19, 0.24), "metal_light", bevel=0.004)
k.box("travel_lock", (0.04, 0.1, 0.06), (0.4, 0, 0.46), "metal", bevel=0.008)

# Affût : socle tournant, flasques hautes
TX, TZ = -0.27, DECK + 0.02
k.cyl("mount", 0.15, 0.05, (TX, 0, TZ + 0.025), "metal", segments=10, bevel=0.008, group="Turret")
for s in (1, -1):
    k.extrude(f"cheek_{s}", [(-0.13, 0.0), (0.11, 0.0), (0.05, 0.31), (-0.05, 0.31)], 0.035, (TX, s * 0.085, TZ + 0.04), "olive", bevel=0.01, group="Turret")
    k.box(f"cheek_band_{s}", (0.17, 0.04, 0.05), (TX, s * 0.085, TZ + 0.16), "team", bevel=0.008, group="Turret")
k.pivot("Turret", (TX, 0, TZ))

# Berceau : culasse et freins de recul autour du tube, il porte le site
CZ = TZ + 0.3
k.box("cradle", (0.3, 0.13, 0.1), (TX + 0.02, 0, CZ), "olive", bevel=0.016, group="Cradle")
k.cyl("recuperator", 0.025, 0.36, (TX + 0.08, 0, CZ + 0.07), "metal", segments=8, bevel=0.0, rot=(0, 90, 0), group="Cradle")
k.pivot("Cradle", (TX, 0, CZ))

# Tube très long : culasse, tube, frein de bouche ; flamme cachée hors du tir
k.box("breech", (0.16, 0.1, 0.09), (TX - 0.13, 0, CZ), "metal", bevel=0.014, group="Barrel")
k.cyl("tube", 0.03, 1.2, (TX + 0.6, 0, CZ), "metal", segments=8, bevel=0.0, rot=(0, 90, 0), group="Barrel")
k.cyl("tube_root", 0.042, 0.3, (TX + 0.27, 0, CZ), "olive", segments=8, bevel=0.006, rot=(0, 90, 0), group="Barrel")
MX = TX + 1.2
k.box("muzzle_brake", (0.1, 0.09, 0.07), (MX, 0, CZ), "metal", bevel=0.012, group="Barrel")
k.pivot("Barrel", (TX, 0, CZ))
FX = MX + 0.06
k.sphere("flash_ball", 0.07, (FX + 0.03, 0, CZ), "muzzle_flash", segments=6, rings=4, group="Flash")
k.cyl("flash_core", 0.1, 0.32, (FX + 0.2, 0, CZ), "muzzle_flash", top=0.0, segments=6, bevel=0.0, rot=(0, 90, 0), group="Flash")
for s in (1, -1):
    k.cyl(f"flash_side_{s}", 0.05, 0.18, (FX + 0.03, s * 0.1, CZ), "muzzle_flash", top=0.0, segments=5, bevel=0.0, rot=(-90 * s, 0, 0), group="Flash")
k.pivot("Flash", (FX, 0, CZ))

# Bêche arrière, dessinée plantée au sol
SX, SZ = -0.5, 0.17
k.box("spade_arm", (0.06, 0.3, 0.04), (SX - 0.02, 0, SZ - 0.01), "metal", bevel=0.008, group="Spade")
k.box("spade", (0.03, 0.36, 0.15), (SX - 0.06, 0, SZ - 0.09), "olive", bevel=0.01, rot=(0, -25, 0), group="Spade")
k.pivot("Spade", (SX, 0, SZ))

k.parent("Cradle", "Turret")
k.parent("Barrel", "Cradle")
k.parent("Flash", "Barrel")
k.build(hide=("Flash",))
