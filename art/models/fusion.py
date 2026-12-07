"""Centrale à fusion (3x3) : tokamak futuriste, propre et lumineux, à l'opposé de la centrale thermique.

Un tambour nacré coiffé d'un dôme (couronne d'équipe), ceint d'un anneau de plasma violet rosé tenu par douze
bobines magnétiques (trait distinctif : l'anneau lumineux strié). Bâtiment de service au toit d'équipe devant
à droite, réservoirs cryogéniques devant à gauche. Les pièces en matériau "plasma" (groupe "Plasma" et hublots)
pulsent dans FusionModel.cs et s'éteignent presque pendant une grève.
Axes : +X à droite de l'écran, +Y vers le fond (la caméra de jeu regarde depuis -Y), Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("fusion")
SEG = 24

# Dalle claire, esplanade ronde sous le tokamak
k.box("ground", (2.9, 2.9, 0.06), (0, 0, 0.03), "concrete", bevel=0.012)
TX, TY = -0.12, 0.22
k.cyl("plaza", 1.2, 0.03, (TX, TY, 0.075), "concrete_dark", segments=SEG, bevel=0.0)

# Tokamak : socle, tambour, bandeau vitré, dôme à couronne d'équipe, balise au sommet
DRUM_R, DRUM_H = 0.8, 0.5
k.cyl("drum_foot", DRUM_R + 0.06, 0.1, (TX, TY, 0.14), "metal_light", segments=SEG, bevel=0.0)
k.lathe("drum", [(DRUM_R, 0.0), (DRUM_R, DRUM_H)], (TX, TY, 0.19), "pearl", segments=SEG, cap_bottom=False, cap_top=False)
k.lathe("drum_band", [(DRUM_R + 0.008, 0.0), (DRUM_R + 0.008, 0.08)], (TX, TY, 0.36), "glass", segments=SEG,
        cap_bottom=False, cap_top=False)
DOME_Z = 0.19 + DRUM_H
dome = [(DRUM_R, 0.0), (0.77, 0.12), (0.68, 0.26)]
crown = [(0.68, 0.26), (0.55, 0.38), (0.4, 0.46)]
cap = [(0.4, 0.46), (0.22, 0.52), (0.0, 0.54)]
k.lathe("dome", dome, (TX, TY, DOME_Z), "pearl", segments=SEG, cap_bottom=False, cap_top=False)
k.lathe("dome_crown", crown, (TX, TY, DOME_Z), "team", segments=SEG, cap_bottom=False, cap_top=False)
k.lathe("dome_cap", cap, (TX, TY, DOME_Z), "pearl", segments=SEG, cap_bottom=False, cap_top=False)
TOP = DOME_Z + 0.54
k.lathe("spire", [(0.17, 0.0), (0.12, 0.14), (0.05, 0.34), (0.035, 0.95), (0.0, 1.0)], (TX, TY, TOP - 0.04), "pearl", segments=8)
k.torus("halo", 0.2, 0.03, (TX, TY, TOP + 0.62), "team_glow", segments=16, sides=4)
k.sphere("beacon", 0.05, (TX, TY, TOP + 0.98), "team_glow", segments=8, rings=4)
print(f"[art] sommet : {TOP + 1.03:.3f}")

# Anneau de plasma et bobines magnétiques
RING_R, RING_Z = 1.0, 0.5
k.torus("plasma_ring", RING_R, 0.075, (TX, TY, RING_Z), "plasma", segments=36, sides=6, group="Plasma")
k.pivot("Plasma", (TX, TY, RING_Z))
for i in range(12):
    a = 2 * math.pi * i / 12 + math.pi / 12
    x, y = TX + math.cos(a) * RING_R, TY + math.sin(a) * RING_R
    k.box(f"coil_{i}", (0.26, 0.1, 0.28), (x, y, RING_Z), "metal_light", bevel=0.02, rot=(0, 0, math.degrees(a)))
    k.box(f"coil_cap_{i}", (0.2, 0.11, 0.03), (x, y, RING_Z + 0.15), "team", bevel=0.008, rot=(0, 0, math.degrees(a)))
    k.beam(f"coil_strut_{i}", (TX + math.cos(a) * (RING_R - 0.13), TY + math.sin(a) * (RING_R - 0.13), RING_Z),
           (TX + math.cos(a) * (DRUM_R - 0.02), TY + math.sin(a) * (DRUM_R - 0.02), RING_Z), 0.05, "metal")

# Bâtiment de service : volume bas nacré, toit d'équipe, baie vitrée, hublots de plasma
SX, SY = 0.88, -0.98
k.box("service", (0.95, 0.62, 0.38), (SX, SY, 0.06 + 0.19), "pearl", bevel=0.02)
k.box("service_roof", (1.0, 0.67, 0.06), (SX, SY, 0.47), "team", bevel=0.02)
k.box("service_glass", (0.7, 0.03, 0.14), (SX - 0.05, SY - 0.31, 0.29), "glass", bevel=0.006)
k.box("service_door", (0.16, 0.03, 0.24), (SX + 0.36, SY - 0.31, 0.18), "metal_light", bevel=0.006)
for i in range(3):
    k.box(f"service_light_{i}", (0.12, 0.12, 0.03), (SX - 0.25 + i * 0.25, SY + 0.08, 0.51), "plasma", bevel=0.01)
k.beam("conduit", (SX - 0.2, SY + 0.31, 0.3), (TX + 0.45, TY - 0.6, 0.3), (0.12, 0.1), "metal_light")

# Réservoirs cryogéniques, capsules nacrées cerclées d'équipe
for i, (x, y) in enumerate([(-1.05, -0.98), (-0.72, -1.14)]):
    body = [(0.0, 0.0), (0.12, 0.02), (0.15, 0.08), (0.15, 0.48), (0.12, 0.56), (0.0, 0.59)]
    k.lathe(f"tank_{i}", body, (x, y, 0.06), "pearl", segments=10)
    k.cyl(f"tank_band_{i}", 0.158, 0.05, (x, y, 0.06 + 0.42), "team", segments=10, bevel=0.0)
k.beam("tank_pipe", (-0.72, -1.0, 0.25), (TX - 0.35, TY - 0.7, 0.25), 0.05, "metal_light")

k.build()
