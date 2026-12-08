"""Batterie antiaérienne : char antiaérien à canons jumelés (docs/design/direction-artistique.md).

Ce qui la sépare du blindé en ombre chinoise : pas de canon long vers l'avant mais deux canons fins de part et d'autre
d'une tourelle haute, toujours levés vers le ciel, et un radar de veille rectangulaire qui tourne sur le toit.
Pièces animées par AntiAirModel.cs : Treads (crampons), wheel_* (galets), Turret (vise), Cradle (site des deux canons),
BarrelL et BarrelR (reculent tour à tour), FlashL et FlashR (bouches), Radar (tourne sans arrêt).
Le modèle est dessiné canons à l'horizontale.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("antiair")

TRACK_Y, TRACK_W, TRACK_TOP = 0.23, 0.12, 0.17
DECK = 0.27

# Chenilles plus courtes que celles du blindé, galets à moyeu clair, jupe d'équipe
for side, s in (("l", 1), ("r", -1)):
    y = s * TRACK_Y
    k.extrude("track_" + side, [(-0.36, 0.0), (0.36, 0.0), (0.45, 0.07), (0.46, 0.12), (0.42, TRACK_TOP),
                                (-0.42, TRACK_TOP), (-0.46, 0.12), (-0.45, 0.06)], TRACK_W, (0, y, 0), "rubber", bevel=0.015)
    face = y + s * (TRACK_W / 2 + 0.006)
    for i, x in enumerate((-0.28, -0.1, 0.08, 0.26)):
        g = f"wheel_{side}{i}"
        k.cyl(g + "_tire", 0.068, 0.014, (x, face, 0.072), "metal", segments=8, bevel=0.0, rot=(90, 0, 0))
        k.box(g + "_hub", (0.05, 0.02, 0.05), (x, face + s * 0.006, 0.072), "metal_light", bevel=0.0, group=g)
        k.pivot(g, (x, face, 0.072))
    k.box("skirt_" + side, (0.56, 0.02, 0.065), (0.0, y + s * (TRACK_W / 2 + 0.016), 0.145), "team", bevel=0.008)

PITCH = 0.076
for side, s in (("l", 1), ("r", -1)):
    for i in range(11):
        x = -0.41 + i * PITCH
        k.box(f"cleat_{side}{i}", (0.03, TRACK_W + 0.008, 0.024), (x, s * TRACK_Y, TRACK_TOP + 0.008), "metal_light", bevel=0.0, group="Treads")

# Caisse : nez haut et carré, pont aux couleurs de l'équipe
k.extrude("hull", [(-0.44, 0.06), (0.38, 0.06), (0.47, 0.15), (0.44, DECK), (-0.43, DECK), (-0.46, 0.22)], 0.36, (0, 0, 0), "olive", bevel=0.012)
k.box("deck", (0.84, 0.5, 0.03), (-0.0, 0, DECK + 0.01), "team", bevel=0.012)
k.box("grille", (0.14, 0.3, 0.02), (-0.36, 0, DECK + 0.03), "metal", bevel=0.006)
k.box("driver_hatch", (0.08, 0.1, 0.02), (0.33, 0.1, DECK + 0.03), "olive", bevel=0.008)
k.box("driver_glass", (0.012, 0.08, 0.03), (0.375, 0.1, DECK + 0.035), "glass", bevel=0.0)
for y in (0.19, -0.19):
    k.box(f"light_{y}", (0.03, 0.04, 0.03), (0.455, y, DECK - 0.03), "metal_light", bevel=0.006)
k.box("stowage", (0.12, 0.08, 0.05), (0.27, -0.12, DECK + 0.04), "olive", bevel=0.01)
for y in (0.1, -0.1):
    k.box(f"exhaust_{y}", (0.04, 0.08, 0.03), (-0.45, y, DECK - 0.03), "metal", bevel=0.008)

# Tourelle haute et carrée, toit d'équipe, radar de conduite de tir en façade
TX, TZ = -0.06, DECK + 0.025
k.cyl("ring", 0.19, 0.03, (TX, 0, TZ), "metal", segments=10, bevel=0.0, group="Turret")
turret = [(0.2, 0.0), (0.15, 0.155), (-0.19, 0.16), (-0.23, 0.12), (-0.23, -0.12), (-0.19, -0.16), (0.15, -0.155)]
TH = 0.19
k.extrude("turret", turret, TH, (TX, 0, TZ + 0.015 + TH / 2), "olive", bevel=0.016, rot=(90, 0, 0), group="Turret")
k.extrude("turret_roof", [(x * 0.92 - 0.01, y * 0.9) for x, y in turret], 0.025, (TX, 0, TZ + 0.015 + TH + 0.006), "team", bevel=0.008, rot=(90, 0, 0), group="Turret")
k.cyl("hatch", 0.045, 0.02, (TX + 0.04, -0.075, TZ + TH + 0.04), "metal", segments=8, bevel=0.0, group="Turret")
k.box("tracker_box", (0.06, 0.12, 0.08), (TX + 0.19, 0, TZ + 0.14), "olive", bevel=0.01, group="Turret")
k.cyl("tracker_dish", 0.06, 0.024, (TX + 0.23, 0, TZ + 0.14), "metal_light", segments=10, bevel=0.006, rot=(0, 90, 0), group="Turret")
k.cyl("radar_mast", 0.022, 0.1, (TX - 0.14, 0, TZ + TH + 0.07), "metal", segments=6, bevel=0.0, group="Turret")
k.pivot("Turret", (TX, 0, TZ))

# Radar de veille : panneau rectangulaire incliné vers le ciel, sur un bras
RX, RZ = TX - 0.14, TZ + TH + 0.12
k.box("radar_arm", (0.03, 0.06, 0.03), (RX, 0, RZ), "metal", bevel=0.006, group="Radar")
k.box("radar_panel", (0.03, 0.34, 0.12), (RX + 0.03, 0, RZ + 0.035), "metal_light", bevel=0.008, rot=(0, -20, 0), group="Radar")
k.box("radar_frame", (0.032, 0.36, 0.025), (RX + 0.012, 0, RZ - 0.02), "olive", bevel=0.006, rot=(0, -20, 0), group="Radar")
k.pivot("Radar", (RX, 0, RZ - 0.03))

# Berceau : axe de tourillon à travers la tourelle, deux nacelles de canons sur les flancs
CX, CZ = TX + 0.03, TZ + 0.12
GY = 0.215
k.cyl("trunnion", 0.03, 2 * GY, (CX, 0, CZ), "metal", segments=8, bevel=0.0, rot=(90, 0, 0), group="Cradle")
for name, s in (("L", 1), ("R", -1)):
    k.box(f"pod_{name}", (0.24, 0.07, 0.09), (CX - 0.01, s * GY, CZ), "olive", bevel=0.012, group="Cradle")
    k.box(f"pod_band_{name}", (0.2, 0.074, 0.025), (CX - 0.01, s * GY, CZ + 0.04), "team", bevel=0.006, group="Cradle")
    k.box(f"feed_{name}", (0.06, 0.03, 0.05), (CX - 0.07, s * (GY - 0.045), CZ - 0.01), "metal", bevel=0.006, group="Cradle")
k.pivot("Cradle", (CX, 0, CZ))

# Canons : manchon, tube fin, frein de bouche ; flammes cachées hors du tir
for name, s in (("L", 1), ("R", -1)):
    y = s * GY
    k.cyl(f"jacket_{name}", 0.03, 0.12, (CX + 0.17, y, CZ), "olive", segments=8, bevel=0.006, rot=(0, 90, 0), group="Barrel" + name)
    k.cyl(f"tube_{name}", 0.019, 0.42, (CX + 0.37, y, CZ), "metal", segments=6, bevel=0.0, rot=(0, 90, 0), group="Barrel" + name)
    k.box(f"brake_{name}", (0.06, 0.045, 0.045), (CX + 0.59, y, CZ), "metal_light", bevel=0.008, group="Barrel" + name)
    k.pivot("Barrel" + name, (CX, y, CZ))
    MX = CX + 0.63
    k.sphere(f"flash_ball_{name}", 0.04, (MX + 0.02, y, CZ), "muzzle_flash", segments=6, rings=4, group="Flash" + name)
    k.cyl(f"flash_core_{name}", 0.05, 0.18, (MX + 0.1, y, CZ), "muzzle_flash", top=0.0, segments=6, bevel=0.0, rot=(0, 90, 0), group="Flash" + name)
    for rot, d in (((-90, 0, -45), (1, 1, 0)), ((90, 0, 45), (1, -1, 0)), ((0, 45, 0), (1, 0, 1)), ((0, 135, 0), (1, 0, -1))):
        k.cyl(f"flash_petal_{name}_{d}", 0.025, 0.09, (MX + 0.03 + d[0] * 0.03, y + d[1] * 0.03, CZ + d[2] * 0.03), "muzzle_flash",
              top=0.0, segments=5, bevel=0.0, rot=rot, group="Flash" + name)
    k.pivot("Flash" + name, (MX, y, CZ))
    k.parent("Barrel" + name, "Cradle")
    k.parent("Flash" + name, "Barrel" + name)

k.parent("Cradle", "Turret")
k.parent("Radar", "Turret")
k.build(hide=("Flash",))
