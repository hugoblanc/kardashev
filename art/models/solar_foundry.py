"""Fonderie solaire (3x3) : transforme le Flux (la lumière captée) en Matériaux avancés.

Trait distinctif vu de dessus : une grande parabole dorée dressée au fond, tournée vers la caméra, qui concentre la
lumière sur un creuset posé sur une tour en céramique ; le bain du creuset (matériau beacon) et le point focal
(matériau flux) luisent et pulsent quand la Fonderie tourne (SolarFoundryModel.cs). Lingots empilés devant.
Axes : +X à droite de l'écran, +Y vers le fond, Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("solar_foundry")

# Dalle anodisée, liseré d'équipe, dessus en céramique (comme le Substrat de calcul)
k.box("base", (2.7, 2.7, 0.18), (0, 0, 0.09), "anodized", bevel=0.03)
k.box("base_band", (2.76, 2.76, 0.06), (0, 0, 0.2), "team", bevel=0.015)
k.box("base_top", (2.6, 2.6, 0.04), (0, 0, 0.25), "ceramic", bevel=0.01)

# Parabole au fond : axe vers la caméra, relevé de 10°, sur un pylône anodisé
DY, DZ, TILT = 0.75, 1.35, 10
AX = (0.0, -math.cos(math.radians(TILT)), math.sin(math.radians(TILT)))
dish = [(0.0, 0.0), (0.35, 0.04), (0.7, 0.15), (1.05, 0.33)]
rot = (90 - TILT, 0, 0)
k.lathe("dish", dish, (0, DY, DZ), "anodized", segments=16, rot=rot, cap_top=False)
k.lathe("dish_in", dish, (0, DY, DZ), "mirror", segments=16, rot=rot, cap_top=False, cap_bottom=False, inside=True)
k.torus("dish_rim", 1.05, 0.045, (0 + AX[0] * 0.33, DY + AX[1] * 0.33, DZ + AX[2] * 0.33), "team", segments=24, sides=4, rot=rot)
k.box("pylon", (0.36, 0.3, DZ - 0.27), (0, DY + 0.25, (DZ + 0.27) / 2), "anodized", bevel=0.02)
k.box("pylon_band", (0.4, 0.34, 0.08), (0, DY + 0.25, 0.5), "team", bevel=0.01)
for s in (-1, 1):
    k.beam(f"strut_{s}", (s * 0.6, DY + 0.3, 0.28), (0, DY + 0.25, DZ - 0.2), 0.05, "steel_edge")

# Tour du creuset devant la parabole : fût en céramique, cuve anodisée, bain en fusion et point focal
F = 1.05
FOCUS = (AX[0] * F, DY + AX[1] * F, DZ + AX[2] * F)
TY = FOCUS[1]
k.box("tower", (0.5, 0.5, 0.75), (0, TY, 0.27 + 0.375), "ceramic", bevel=0.025)
k.box("tower_band", (0.54, 0.54, 0.08), (0, TY, 0.72), "team", bevel=0.01)
cup = [(0.16, 0.0), (0.28, 0.12), (0.36, 0.38)]
CZ = 1.02
k.lathe("crucible", cup, (0, TY, CZ), "anodized", segments=12, cap_top=False)
k.lathe("crucible_in", cup, (0, TY, CZ), "anodized", segments=12, cap_top=False, cap_bottom=False, inside=True)
k.torus("crucible_lip", 0.36, 0.035, (0, TY, CZ + 0.38), "gold_foil", segments=16, sides=4)
k.cyl("melt", 0.31, 0.04, (0, TY, CZ + 0.3), "beacon", segments=12, bevel=0.0)
k.sphere("focus", 0.12, (0, TY, CZ + 0.42), "flux", segments=10, rings=6)
# Coulée : une goulotte qui descend du creuset vers les lingots, à droite
k.beam("spout", (0.3, TY - 0.05, CZ + 0.2), (0.75, TY - 0.45, 0.55), (0.1, 0.05), "anodized")
k.beam("spout_melt", (0.3, TY - 0.05, CZ + 0.235), (0.75, TY - 0.45, 0.585), (0.05, 0.02), "beacon", bevel=0.0)

# Lingots de Matériaux avancés empilés devant, et deux radiateurs aux bords
for i, (x, y, z) in enumerate([(0.75, -0.85, 0.33), (0.95, -0.85, 0.33), (0.85, -0.85, 0.43),
                               (0.75, -1.08, 0.33), (0.95, -1.08, 0.33)]):
    k.box(f"ingot_{i}", (0.18, 0.2, 0.1), (x, y, z), "steel_edge", bevel=0.015)
for s in (-1, 1):
    k.box(f"rad_fin_{s}", (0.05, 0.9, 0.6), (s * 1.12, -0.25, 0.6), "steel_edge", bevel=0.01)
    k.box(f"rad_edge_{s}", (0.07, 0.9, 0.05), (s * 1.12, -0.25, 0.92), "team_glow", bevel=0.0)
    k.box(f"rad_foot_{s}", (0.2, 0.9, 0.06), (s * 1.12, -0.25, 0.3), "anodized", bevel=0.01)

k.build()
