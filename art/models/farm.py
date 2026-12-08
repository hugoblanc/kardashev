"""Ferme (3x3) : deux parcelles cultivées, un hangar au toit d'équipe, un silo et une éolienne de pompage.

Vue de dessus, le tiers droit porte les bâtiments (silo au fond, hangar au milieu, bottes de foin devant) ;
les deux tiers gauches sont des champs bas, où les ouvriers travaillent sans être cachés.
Le rotor de l'éolienne (groupe "Rotor") tourne quand la ferme est en marche (FarmModel.cs).
Axes : +X à droite de l'écran, +Y vers le fond (la caméra de jeu regarde depuis -Y), Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("farm")
H = 1.45  # demi-emprise

# Sol : terre des champs, cour gravillonnée sous les bâtiments
k.box("ground", (2.9, 2.9, 0.05), (0, 0, 0.025), "soil", bevel=0.01)
k.box("yard", (1.0, 2.84, 0.03), (0.92, 0, 0.06), "concrete_dark", bevel=0.01)

# Parcelles : blé doré devant, légumes verts au fond, séparés par un chemin
FX0, FX1 = -1.38, 0.34
WY0, WY1 = -1.38, -0.12
for i in range(7):
    x = FX0 + 0.14 + i * 0.24
    k.box(f"wheat_{i}", (0.19, WY1 - WY0 - 0.06, 0.12), (x, (WY0 + WY1) / 2, 0.1), "crop", bevel=0.012, taper=(0.75, 0.97))
# Le potager de droite (groupe "veg") laisse la place à la méga-bassine quand elle est achetée.
BASIN_X0 = -0.86
for i in range(5):
    y = 0.2 + i * 0.25
    k.box(f"veg_row_l_{i}", (BASIN_X0 - FX0 - 0.04, 0.12, 0.06), ((FX0 + 0.04 + BASIN_X0) / 2, y, 0.075), "leaves_dark", bevel=0.015)
    k.box(f"veg_row_r_{i}", (FX1 - BASIN_X0 - 0.04, 0.12, 0.06), ((BASIN_X0 + FX1 - 0.04) / 2, y, 0.075), "leaves_dark",
          bevel=0.015, group="veg")
    for j in range(6):
        x = FX0 + 0.16 + j * 0.27 + (i % 2) * 0.08
        k.sphere(f"veg_{i}_{j}", 0.085, (x, y, 0.12), "crop_green", segments=6, rings=4, scale=(1, 1, 0.75),
                 group="veg" if x > BASIN_X0 else None)

# Clôture basse en bois autour des champs
for name, size, at in [
    ("fence_front", (FX1 - FX0, 0.035, 0.035), ((FX0 + FX1) / 2, -H + 0.04, 0.14)),
    ("fence_back", (FX1 - FX0, 0.035, 0.035), ((FX0 + FX1) / 2, H - 0.04, 0.14)),
    ("fence_left", (0.035, 2.82, 0.035), (-H + 0.04, 0, 0.14)),
]:
    k.box(name, size, at, "wood_light", bevel=0.008)
for i, (x, y) in enumerate([(-H + 0.04, -H + 0.04), (-H + 0.04, H - 0.04), (FX1, -H + 0.04), (FX1, H - 0.04),
                            (-H + 0.04, -0.47), (-H + 0.04, 0.47), (-0.52, -H + 0.04), (-0.52, H - 0.04)]):
    k.box(f"post_{i}", (0.05, 0.05, 0.2), (x, y, 0.1), "wood", bevel=0.01)

# Hangar : murs clairs, grand toit à deux pans aux couleurs de l'équipe, porte tournée vers la caméra
BX, BY, BW, BD, WALL = 0.93, -0.12, 0.86, 1.06, 0.46
k.box("barn_walls", (BW, BD, WALL), (BX, BY, 0.075 + WALL / 2), "concrete", bevel=0.012)
k.box("barn_gable", (BW, BD, 0.3), (BX, BY, 0.075 + WALL + 0.15), "concrete", bevel=0.0, taper=(0.02, 1.0))
for side in (-1, 1):
    k.box(f"barn_roof_{side}", (0.56, BD + 0.12, 0.05), (BX + side * 0.235, BY, 0.075 + WALL + 0.155), "team",
          bevel=0.012, rot=(0, side * 33, 0))
k.box("barn_ridge", (0.07, BD + 0.14, 0.05), (BX, BY, 0.075 + WALL + 0.31), "metal", bevel=0.012)
k.box("barn_door", (0.48, 0.03, 0.4), (BX, BY - BD / 2 - 0.012, 0.075 + 0.2), "wood", bevel=0.008)
k.beam("barn_brace_a", (BX - 0.21, BY - BD / 2 - 0.03, 0.1), (BX + 0.21, BY - BD / 2 - 0.03, 0.45), 0.035, "wood_light", bevel=0.004)
k.beam("barn_brace_b", (BX + 0.21, BY - BD / 2 - 0.03, 0.1), (BX - 0.21, BY - BD / 2 - 0.03, 0.45), 0.035, "wood_light", bevel=0.004)
k.box("barn_door_frame", (0.54, 0.035, 0.05), (BX, BY - BD / 2 - 0.02, 0.5), "wood_light", bevel=0.006)

# Silo : grand cylindre métallique, coiffe d'équipe, échelle
SX, SY, SR, SH = 1.0, 0.98, 0.3, 1.25
k.cyl("silo_base", SR + 0.04, 0.1, (SX, SY, 0.12), "concrete_dark", segments=14)
k.lathe("silo", [(SR, 0.0), (SR, SH)], (SX, SY, 0.17), "concrete", segments=14, cap_bottom=False, cap_top=False)
for z in (0.45, 0.85, 1.25):
    k.cyl(f"silo_ring_{z}", SR + 0.012, 0.035, (SX, SY, 0.17 + z), "metal", segments=14, bevel=0.004)
k.lathe("silo_cap", [(SR + 0.03, 0.0), (SR + 0.03, 0.04), (SR * 0.72, 0.2), (0.07, 0.3), (0.0, 0.31)], (SX, SY, 0.17 + SH),
        "team", segments=14)
k.box("silo_ladder", (0.04, 0.09, SH - 0.1), (SX - SR - 0.02, SY - 0.06, 0.2 + SH / 2), "metal", bevel=0.006)
k.beam("silo_chute", (SX - 0.12, SY - SR + 0.02, 1.2), (BX + 0.1, BY + BD / 2 - 0.1, 0.075 + WALL + 0.22), 0.07, "metal")

# Bottes de foin devant le hangar
for i, (x, y) in enumerate([(0.72, -1.08), (1.08, -1.08), (0.9, -1.08)]):
    z = 0.17 if i < 2 else 0.4
    k.cyl(f"bale_{i}", 0.14, 0.26, (x, y, z), "hay", segments=10, rot=(90, 0, 0), bevel=0.02)

# Éolienne de pompage au fond des champs : tour en treillis, rotor à pales face à la caméra
WX, WY, WT = -1.08, 1.12, 1.4
for i, (dx, dy) in enumerate([(-1, -1), (1, -1), (-1, 1), (1, 1)]):
    k.beam(f"wind_leg_{i}", (WX + dx * 0.17, WY + dy * 0.17, 0.05), (WX + dx * 0.04, WY + dy * 0.04, WT), 0.04, "metal_light")
for z, r in ((0.45, 0.13), (0.9, 0.09)):
    k.box(f"wind_brace_{z}", (r * 2 + 0.04, r * 2 + 0.04, 0.03), (WX, WY, z), "metal_light", bevel=0.006)
k.box("wind_head", (0.12, 0.2, 0.1), (WX, WY + 0.02, WT + 0.04), "metal", bevel=0.012)
k.box("wind_tail", (0.03, 0.32, 0.22), (WX, WY + 0.27, WT + 0.08), "team", bevel=0.008, taper=(1, 0.6))
ROTOR = (WX, WY - 0.11, WT + 0.05)
k.cyl("wind_hub", 0.05, 0.06, ROTOR, "metal", rot=(90, 0, 0), segments=8, group="Rotor")
for i in range(8):
    a = math.radians(i * 45)
    cx, cz = math.sin(a) * 0.19, math.cos(a) * 0.19
    k.box(f"wind_blade_{i}", (0.07, 0.02, 0.27), (ROTOR[0] + cx, ROTOR[1], ROTOR[2] + cz), "concrete", bevel=0.004,
          rot=(0, i * 45, 0), group="Rotor")
k.pivot("Rotor", ROTOR)

# Améliorations (FarmModel.cs les montre quand le propriétaire les a achetées) -----------------------------

# Neutre, moissonneuses autonomes : une moissonneuse sans cabine, capteur sur le toit, qui fait des allers-retours
# dans le blé (groupe "upg_neutral", animé ; elle regarde vers la caméra, -Y).
HV, S = (-0.55, -0.75, 0.16), 1.45  # S : grossie pour se lire à la distance de jeu
def hv(dx, dy, dz):
    return (HV[0] + dx * S, HV[1] + dy * S, HV[2] + dz * S)
def hs(*size):
    return tuple(c * S for c in size)
k.box("harv_body", hs(0.24, 0.3, 0.14), hv(0, 0.03, 0.1), "team", bevel=0.02, group="upg_neutral")
k.box("harv_tank", hs(0.18, 0.14, 0.08), hv(0, 0.1, 0.21), "crop", bevel=0.015, group="upg_neutral")
k.cyl("harv_reel", 0.06 * S, 0.36 * S, hv(0, -0.16, 0.06), "metal_light", rot=(0, 90, 0), segments=8, group="upg_neutral")
k.box("harv_header", hs(0.4, 0.08, 0.04), hv(0, -0.16, 0.0), "metal", bevel=0.008, group="upg_neutral")
k.cyl("harv_lidar", 0.035 * S, 0.05 * S, hv(0, -0.02, 0.2), "lamp", segments=8, group="upg_neutral")
for dx in (-0.13, 0.13):
    for dy in (-0.06, 0.12):
        k.cyl(f"harv_wheel_{dx}_{dy}", 0.055 * S, 0.04 * S, hv(dx, dy, 0.02), "rubber", rot=(0, 90, 0),
              segments=8, bevel=0.0, group="upg_neutral")
k.pivot("upg_neutral", HV)

# Vertueuse, irrigation goutte-à-goutte : un tuyau noir le long de chaque rang du potager, une cuve d'eau de pluie
# derrière le hangar et une haie le long du champ de blé.
for i in range(5):
    y = 0.2 + i * 0.25 - 0.07
    k.box(f"drip_{i}", (FX1 - FX0 - 0.1, 0.035, 0.035), ((FX0 + FX1) / 2, y, 0.1), "rubber", bevel=0.0,
          group="upg_virtuous")
k.box("drip_main", (0.035, 1.1, 0.035), (FX1 - 0.02, 0.62, 0.1), "rubber", bevel=0.0, group="upg_virtuous")
# La cuve d'eau de pluie, devant à droite de la cour (visible de la caméra), alimente le réseau par un tuyau.
TK = (1.32, -1.28)
k.cyl("rain_tank", 0.12, 0.4, (TK[0], TK[1], 0.27), "water", segments=10, group="upg_virtuous")
k.cyl("rain_tank_lid", 0.13, 0.04, (TK[0], TK[1], 0.49), "concrete_dark", segments=10, group="upg_virtuous")
k.beam("rain_pipe", (TK[0] - 0.12, TK[1], 0.1), (FX1 + 0.02, -0.06, 0.1), 0.035, "rubber", bevel=0.0, group="upg_virtuous")
k.beam("rain_pipe_up", (FX1 + 0.02, -0.06, 0.1), (FX1 - 0.02, 0.62, 0.1), 0.035, "rubber", bevel=0.0, group="upg_virtuous")
for i in range(6):
    k.sphere(f"hedge_{i}", 0.11, (FX0 + 0.12 + i * 0.28, -H + 0.12, 0.16), "leaves", segments=6, rings=4,
             scale=(1.4, 0.8, 1), group="upg_virtuous")

# Prédatrice, méga-bassine : un réservoir à ciel ouvert sur talus, bâche noire, clôture, pompe qui tire la nappe.
BX0, BX1, BY0, BY1 = BASIN_X0 + 0.02, FX1 - 0.02, 0.08, H - 0.06
BCX, BCY, BW_, BD_ = (BX0 + BX1) / 2, (BY0 + BY1) / 2, BX1 - BX0, BY1 - BY0
k.box("basin_dike", (BW_, BD_, 0.16), (BCX, BCY, 0.13), "soil", bevel=0.02, taper=(0.9, 0.9), group="upg_predatory")
k.box("basin_liner", (BW_ - 0.12, BD_ - 0.12, 0.03), (BCX, BCY, 0.2), "rubber", bevel=0.01, group="upg_predatory")
k.box("basin_water", (BW_ - 0.22, BD_ - 0.22, 0.02), (BCX, BCY, 0.215), "water", bevel=0.0, group="upg_predatory")
for i, (x, y) in enumerate([(BX0, BY0), (BX1, BY0), (BX0, BY1), (BX1, BY1)]):
    k.box(f"basin_post_{i}", (0.04, 0.04, 0.22), (x, y, 0.29), "steel_edge", bevel=0.006, group="upg_predatory")
for name, size, at in [("front", (BW_, 0.03, 0.03), (BCX, BY0, 0.36)), ("back", (BW_, 0.03, 0.03), (BCX, BY1, 0.36)),
                       ("left", (0.03, BD_, 0.03), (BX0, BCY, 0.36)), ("right", (0.03, BD_, 0.03), (BX1, BCY, 0.36))]:
    k.box(f"basin_fence_{name}", size, at, "steel_edge", bevel=0.0, group="upg_predatory")
k.box("basin_pump", (0.16, 0.14, 0.14), (BX1 + 0.12, BY0 + 0.14, 0.15), "metal", bevel=0.012, group="upg_predatory")
k.beam("basin_pump_pipe", (BX1 + 0.05, BY0 + 0.14, 0.18), (BX1 - 0.12, BY0 + 0.2, 0.24), 0.04, "metal_light",
       group="upg_predatory")

k.build(hide=("upg_",))
