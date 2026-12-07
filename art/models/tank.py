"""Blindé : char de combat contemporain stylisé (docs/design/direction-artistique.md).

Caisse basse aux couleurs de l'équipe entre deux chenilles larges à crampons, tourelle en coin olive
cerclée d'un liseré d'équipe, canon long à manchon thermique. Pièces nommées animées par TankModel.cs :
Turret (vise), Barrel (recule au tir), Flash (bouche), Treads (crampons qui défilent), wheel_* (moyeux des galets).
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("tank")

TRACK_Y, TRACK_W, TRACK_TOP = 0.235, 0.13, 0.19
DECK = 0.29

# Chenilles : un stade de caoutchouc, des galets à moyeu clair sur la face extérieure, une jupe d'équipe
for side, s in (("l", 1), ("r", -1)):
    y = s * TRACK_Y
    k.extrude("track_" + side, [(-0.42, 0.0), (0.40, 0.0), (0.49, 0.07), (0.50, 0.13), (0.46, TRACK_TOP),
                                (-0.46, TRACK_TOP), (-0.51, 0.13), (-0.49, 0.06)], TRACK_W, (0, y, 0), "rubber", bevel=0.015)
    face = y + s * (TRACK_W / 2 + 0.006)
    for i, x in enumerate((-0.33, -0.17, -0.01, 0.15, 0.31)):
        g = f"wheel_{side}{i}"
        k.cyl(g + "_tire", 0.068, 0.014, (x, face, 0.075), "metal", segments=8, bevel=0.0, rot=(90, 0, 0))
        k.box(g + "_hub", (0.05, 0.02, 0.05), (x, face + s * 0.006, 0.075), "metal_light", bevel=0.0, group=g)
        k.pivot(g, (x, face, 0.075))
    k.box("skirt_" + side, (0.62, 0.02, 0.07), (0.02, y + s * (TRACK_W / 2 + 0.016), 0.16), "team", bevel=0.008)

# Crampons du brin supérieur : le groupe glisse d'un pas puis revient, ce qui fait défiler la chenille
PITCH = 0.076
for side, s in (("l", 1), ("r", -1)):
    for i in range(12):
        x = -0.455 + i * PITCH
        k.box(f"cleat_{side}{i}", (0.03, TRACK_W + 0.008, 0.024), (x, s * TRACK_Y, TRACK_TOP + 0.008), "metal_light", bevel=0.0, group="Treads")

# Caisse : glacis incliné, pont moteur aux couleurs de l'équipe
k.extrude("hull", [(-0.47, 0.06), (0.40, 0.06), (0.52, 0.17), (0.36, DECK), (-0.45, DECK), (-0.48, 0.25)], 0.36, (0, 0, 0), "olive", bevel=0.012)
k.box("deck", (0.86, 0.48, 0.03), (-0.04, 0, DECK + 0.01), "team", bevel=0.012)
k.extrude("glacis", [(0.36, DECK + 0.025), (0.40, DECK - 0.005), (0.51, 0.18), (0.48, 0.17), (0.34, DECK)], 0.46, (0, 0, 0), "team", bevel=0.006)
k.box("grille", (0.16, 0.3, 0.02), (-0.36, 0, DECK + 0.03), "metal", bevel=0.006)
for y in (0.1, -0.1):
    k.box(f"exhaust_{y}", (0.04, 0.08, 0.03), (-0.47, y, DECK - 0.03), "metal", bevel=0.008)
k.box("driver_hatch", (0.07, 0.09, 0.02), (0.30, 0.0, DECK + 0.03), "olive", bevel=0.008)
for y in (0.2, -0.2):
    k.box(f"light_{y}", (0.03, 0.04, 0.03), (0.44, y, DECK - 0.01), "metal_light", bevel=0.006)

# Tourelle : coin bas, liseré d'équipe, panier arrière, tourelleau et viseur
TX, TZ = -0.04, DECK + 0.025
k.cyl("ring", 0.2, 0.03, (TX, 0, TZ), "metal", segments=10, bevel=0.0, group="Turret")
turret = [(0.27, 0.0), (0.15, 0.205), (-0.19, 0.215), (-0.27, 0.17), (-0.27, -0.17), (-0.19, -0.215), (0.15, -0.205)]
k.extrude("turret", turret, 0.13, (TX, 0, TZ + 0.08), "olive", bevel=0.016, rot=(90, 0, 0), group="Turret")
k.extrude("turret_band", [(x * 1.04 + 0.004, y * 1.06) for x, y in turret], 0.05, (TX, 0, TZ + 0.1), "team", bevel=0.008, rot=(90, 0, 0), group="Turret")
k.box("bustle", (0.1, 0.36, 0.08), (TX - 0.31, 0, TZ + 0.09), "metal", bevel=0.01, group="Turret")
k.box("bustle_lid", (0.11, 0.37, 0.02), (TX - 0.31, 0, TZ + 0.14), "team", bevel=0.006, group="Turret")
k.cyl("cupola", 0.055, 0.05, (TX - 0.1, 0.1, TZ + 0.17), "olive", segments=8, bevel=0.01, group="Turret")
k.cyl("hatch", 0.045, 0.016, (TX - 0.1, 0.1, TZ + 0.2), "metal", segments=8, bevel=0.0, group="Turret")
k.box("mg", (0.13, 0.03, 0.03), (TX - 0.02, 0.1, TZ + 0.215), "metal", bevel=0.0, group="Turret")
k.box("sight", (0.07, 0.07, 0.06), (TX + 0.12, -0.12, TZ + 0.17), "metal", bevel=0.01, group="Turret")
k.box("sight_glass", (0.012, 0.05, 0.035), (TX + 0.156, -0.12, TZ + 0.175), "glass", bevel=0.0, group="Turret")
for y in (0.17, -0.17):
    k.box(f"smoke_{y}", (0.06, 0.05, 0.05), (TX + 0.13, y, TZ + 0.13), "metal", bevel=0.008, rot=(0, -20, 0), group="Turret")
k.pivot("Turret", (TX, 0, TZ))

# Canon : masque, tube, manchon thermique, frein de bouche, flamme de bouche (cachée hors du tir)
GX, GZ = TX + 0.22, TZ + 0.08
k.box("mantlet", (0.1, 0.16, 0.1), (GX, 0, GZ), "olive", bevel=0.014, group="Barrel")
k.cyl("tube", 0.03, 0.72, (GX + 0.39, 0, GZ), "metal", segments=8, bevel=0.0, rot=(0, 90, 0), group="Barrel")
k.cyl("sleeve", 0.038, 0.18, (GX + 0.2, 0, GZ), "olive", segments=8, bevel=0.006, rot=(0, 90, 0), group="Barrel")
k.cyl("evacuator", 0.042, 0.08, (GX + 0.48, 0, GZ), "olive", segments=8, bevel=0.008, rot=(0, 90, 0), group="Barrel")
k.cyl("muzzle", 0.036, 0.06, (GX + 0.74, 0, GZ), "metal", segments=8, bevel=0.0, rot=(0, 90, 0), group="Barrel")
k.pivot("Barrel", (GX, 0, GZ))
MX = GX + 0.78
k.sphere("flash_ball", 0.05, (MX + 0.03, 0, GZ), "muzzle_flash", segments=6, rings=4, group="Flash")
k.cyl("flash_core", 0.07, 0.24, (MX + 0.14, 0, GZ), "muzzle_flash", top=0.0, segments=6, bevel=0.0, rot=(0, 90, 0), group="Flash")
for rot, d in (((-90, 0, -45), (1, 1, 0)), ((90, 0, 45), (1, -1, 0)), ((0, 45, 0), (1, 0, 1)), ((0, 135, 0), (1, 0, -1))):
    k.cyl(f"flash_petal_{d}", 0.035, 0.12, (MX + 0.04 + d[0] * 0.04, d[1] * 0.04, GZ + d[2] * 0.04), "muzzle_flash",
          top=0.0, segments=5, bevel=0.0, rot=rot, group="Flash")
k.pivot("Flash", (MX, 0, GZ))

k.parent("Barrel", "Turret")
k.parent("Flash", "Barrel")
k.build(hide=("Flash",))
