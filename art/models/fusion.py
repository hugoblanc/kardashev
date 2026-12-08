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

# Améliorations (FusionModel.cs les montre quand le propriétaire les a achetées) -------------------------

# Neutre, aimants supraconducteurs : quatre grandes bobines verticales qui enserrent l'anneau de plasma,
# givrées (blanc) par le froid.
for i in range(4):
    a = math.pi / 4 + i * math.pi / 2
    x, y = TX + math.cos(a) * RING_R, TY + math.sin(a) * RING_R
    k.torus(f"sc_coil_{i}", 0.2, 0.045, (x, y, RING_Z), "steel_edge", segments=16, sides=5, rot=(90, 0, math.degrees(a)),
            group="upg_neutral")
    k.box(f"sc_frost_{i}", (0.1, 0.1, 0.06), (x, y, RING_Z + 0.24), "paint_white", bevel=0.02, rot=(0, 0, math.degrees(a)),
          group="upg_neutral")

# Vertueuse, science ouverte : radiotélescope de données publiques et kiosque vitré pour les visiteurs, à droite.
DX_, DY_ = 1.18, 0.72
k.cyl("open_mast", 0.04, 0.5, (DX_, DY_, 0.31), "metal_light", segments=6, bevel=0.0, group="upg_virtuous")
k.dome("open_dish", 0.24, (DX_, DY_ - 0.04, 0.58), "paint_white", segments=12, rings=3, height=0.1, group="upg_virtuous")
k.box("kiosk", (0.3, 0.36, 0.24), (1.2, 0.05, 0.18), "glass", bevel=0.012, group="upg_virtuous")
k.box("kiosk_roof", (0.36, 0.42, 0.04), (1.2, 0.05, 0.32), "team", bevel=0.008, group="upg_virtuous")
k.box("kiosk_board", (0.03, 0.26, 0.18), (1.03, 0.05, 0.2), "paint_white", bevel=0.004, group="upg_virtuous")

# Prédatrice, sûreté allégée : fûts jaunes de déchets entassés, ruban de chantier déchiré, gyrophares ambre.
for i, (x, y, z) in enumerate(((-0.25, -1.25, 0.15), (-0.03, -1.3, 0.15), (-0.14, -1.1, 0.15), (-0.14, -1.22, 0.33))):
    k.cyl(f"waste_{i}", 0.09, 0.18, (x, y, z), "hardhat", segments=8, bevel=0.008, group="upg_predatory")
    k.cyl(f"waste_band_{i}", 0.093, 0.04, (x, y, z), "asphalt", segments=8, bevel=0.0, group="upg_predatory")
for i in range(5):
    a = math.radians(200 + i * 18)
    x, y = TX + math.cos(a) * 1.16, TY + math.sin(a) * 1.16
    k.box(f"tape_{i}", (0.2, 0.03, 0.04), (x, y, 0.2), "hardhat" if i % 2 == 0 else "asphalt", bevel=0.0,
          rot=(0, 10 * (i % 3 - 1), math.degrees(a) + 90), group="upg_predatory")
for i, (x, y) in enumerate(((SX - 0.4, SY - 0.2), (SX + 0.4, SY - 0.2))):
    k.cyl(f"amber_{i}", 0.045, 0.07, (x, y, 0.535), "beacon", segments=8, bevel=0.006, group="upg_predatory")

k.build(hide=("upg_",))
