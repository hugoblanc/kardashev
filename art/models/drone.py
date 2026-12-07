"""Drone d'attaque : quadricoptère militaire (docs/design/direction-artistique.md).

Le trait distinctif vu de dessus est la croix de quatre hélices carénées, dont les carénages et la coque portent la
couleur d'équipe. Dessous : une tourelle de menton qui vise et deux missiles. Le drone est dessiné à son altitude
de vol (H) : Body (tout l'appareil, pour le flottement et l'inclinaison), rotor_0..3 (hélices), Gun et Flash.
L'ombre au sol est posée par DroneModel.cs.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("drone")
H = 1.5
B = "Body"

# Coque : ventre sombre, dos en losange allongé aux couleurs de l'équipe, arête dorsale
hull = [(0.27, 0.0), (0.12, 0.09), (-0.14, 0.08), (-0.21, 0.0), (-0.14, -0.08), (0.12, -0.09)]
k.extrude("belly", hull, 0.05, (0, 0, H - 0.02), "metal", bevel=0.012, rot=(90, 0, 0), group=B)
k.extrude("shell", [(x * 0.94, y * 0.9) for x, y in hull], 0.04, (0, 0, H + 0.025), "team", bevel=0.014, rot=(90, 0, 0), group=B)
k.box("spine", (0.2, 0.05, 0.03), (-0.02, 0, H + 0.055), "olive", bevel=0.01, group=B)
k.box("antenna", (0.03, 0.03, 0.05), (-0.11, 0, H + 0.08), "metal", bevel=0.008, group=B)
k.box("nav_light", (0.035, 0.035, 0.02), (-0.11, 0, H + 0.11), "team_glow", bevel=0.006, group=B)
k.box("sensor", (0.06, 0.07, 0.035), (0.2, 0, H + 0.02), "glass", bevel=0.01, group=B)

# Bras en croix, moteurs, carénages d'équipe, hélices bipales
R, RZ = 0.25, H + 0.03
for i, a in enumerate((45, 135, 225, 315)):
    c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
    k.box(f"arm_{i}", (0.2, 0.04, 0.03), (c * 0.14, s * 0.14, RZ - 0.01), "metal", bevel=0.008, rot=(0, 0, a), group=B)
    hub = (c * R, s * R, RZ)
    k.cyl(f"motor_{i}", 0.032, 0.06, (hub[0], hub[1], RZ - 0.005), "metal", segments=8, bevel=0.0, group=B)
    k.tube(f"duct_{i}", 0.15, 0.122, 0.04, hub, "team", segments=16, bevel=0.0, group=B)
    g = f"rotor_{i}"
    k.box(g + "_blade", (0.22, 0.035, 0.008), (hub[0], hub[1], RZ + 0.03), "metal_light", bevel=0.0, rot=(0, 0, a * 2), group=g)
    k.cyl(g + "_cap", 0.02, 0.02, (hub[0], hub[1], RZ + 0.035), "metal_light", segments=6, bevel=0.0, group=g)
    k.pivot(g, (hub[0], hub[1], RZ + 0.03))
    k.parent(g, B)

# Deux missiles sous les flancs
for side in (1, -1):
    y = side * 0.09
    k.box(f"pylon_{side}", (0.05, 0.02, 0.03), (0.0, y, H - 0.055), "metal", bevel=0.0, group=B)
    k.cyl(f"missile_{side}", 0.022, 0.2, (0.02, y, H - 0.08), "metal_light", segments=6, bevel=0.0, rot=(0, 90, 0), group=B)
    k.cyl(f"seeker_{side}", 0.022, 0.035, (0.137, y, H - 0.08), "olive", top=0.006, segments=6, bevel=0.0, rot=(0, 90, 0), group=B)

# Tourelle de menton : boule et canon court, flamme cachée hors du tir
GX, GZ = 0.1, H - 0.065
k.sphere("gun_ball", 0.04, (GX, 0, GZ), "olive", segments=8, rings=5, group="Gun")
k.cyl("gun_barrel", 0.015, 0.12, (GX + 0.08, 0, GZ - 0.005), "metal", segments=6, bevel=0.0, rot=(0, 90, 0), group="Gun")
k.pivot("Gun", (GX, 0, GZ))
k.parent("Gun", B)
FX = GX + 0.15
k.cyl("flash_core", 0.035, 0.1, (FX + 0.04, 0, GZ - 0.005), "muzzle_flash", top=0.0, segments=5, bevel=0.0, rot=(0, 90, 0), group="Flash")
k.sphere("flash_ball", 0.025, (FX, 0, GZ - 0.005), "muzzle_flash", segments=6, rings=4, group="Flash")
k.pivot("Flash", (FX, 0, GZ - 0.005))
k.parent("Flash", "Gun")

k.pivot(B, (0, 0, H))
k.build(hide=("Flash",))
