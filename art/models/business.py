"""Centre d'affaires (3x3) : une tour de bureaux en verre sur un socle commercial.

Silhouette verticale forte : fût vitré à planchers fins et meneaux, étage supérieur en retrait couronné du
bandeau d'équipe et de l'enseigne, flèche à balise. Un ascenseur panoramique monte et descend sur la façade
avant (Lift), la balise clignote (Beacon). Le socle porte un toit d'équipe végétalisé et un totem d'enseigne
marque le parvis. Animé en C# (BusinessModel.cs). Avant : -Y.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("business")
BASE = 0.06
k.box("plinth", (2.9, 2.9, BASE), (0, 0, BASE / 2), "concrete_dark", bevel=0.015)
k.box("plaza", (2.8, 2.8, 0.012), (0, 0, BASE + 0.006), "concrete", bevel=0.0)

# Tour : fût vitré, piles d'angle, planchers, meneaux --------------------------------------------
TX, TY, TW = -0.38, 0.38, 1.3
SHAFT_TOP, FLOOR = 2.5, 0.3
k.box("glass", (TW - 0.06, TW - 0.06, SHAFT_TOP - BASE), (TX, TY, (BASE + SHAFT_TOP) / 2), "glass", bevel=0.0)
for sx in (-1, 1):
    for sy in (-1, 1):
        k.box(f"pier_{sx}{sy}", (0.11, 0.11, SHAFT_TOP - BASE), (TX + sx * (TW / 2 - 0.05), TY + sy * (TW / 2 - 0.05), (BASE + SHAFT_TOP) / 2),
              "concrete", bevel=0.01)
z = BASE + FLOOR
while z < SHAFT_TOP - 0.1:
    k.box(f"floor_{z:.2f}", (TW - 0.02, TW - 0.02, 0.045), (TX, TY, z), "concrete", bevel=0.0)
    z += FLOOR
for i in range(1, 5):
    off = -TW / 2 + i * TW / 5
    h = SHAFT_TOP - BASE
    for name, at, size in (("f", (TX + off, TY - TW / 2 + 0.025, 0), (0.035, 0.03, h)), ("b", (TX + off, TY + TW / 2 - 0.025, 0), (0.035, 0.03, h)),
                           ("r", (TX + TW / 2 - 0.025, TY + off, 0), (0.03, 0.035, h)), ("l", (TX - TW / 2 + 0.025, TY + off, 0), (0.03, 0.035, h))):
        k.box(f"mullion_{name}{i}", size, (at[0], at[1], (BASE + SHAFT_TOP) / 2), "metal_light", bevel=0.0)
k.box("setback_ledge", (TW + 0.04, TW + 0.04, 0.07), (TX, TY, SHAFT_TOP + 0.02), "concrete", bevel=0.012)

# Étage en retrait, couronne d'équipe, enseigne, flèche ------------------------------------------
UW, UTOP = 1.02, 3.0
UX, UY = TX - 0.06, TY + 0.06
k.box("upper", (UW, UW, UTOP - SHAFT_TOP), (UX, UY, (SHAFT_TOP + UTOP) / 2), "glass", bevel=0.0)
for sx in (-1, 1):
    for sy in (-1, 1):
        k.box(f"upier_{sx}{sy}", (0.09, 0.09, UTOP - SHAFT_TOP), (UX + sx * (UW / 2 - 0.04), UY + sy * (UW / 2 - 0.04), (SHAFT_TOP + UTOP) / 2),
              "concrete", bevel=0.008)
for i in (1, 2):
    off = -UW / 2 + i * UW / 3
    k.box(f"umullion_f{i}", (0.035, 0.03, UTOP - SHAFT_TOP), (UX + off, UY - UW / 2 - 0.01, (SHAFT_TOP + UTOP) / 2), "metal_light", bevel=0.0)
    k.box(f"umullion_r{i}", (0.03, 0.035, UTOP - SHAFT_TOP), (UX + UW / 2 + 0.01, UY + off, (SHAFT_TOP + UTOP) / 2), "metal_light", bevel=0.0)
k.box("ufloor", (UW + 0.02, UW + 0.02, 0.045), (UX, UY, SHAFT_TOP + 0.25), "concrete", bevel=0.0)
k.box("crown", (UW + 0.06, UW + 0.06, 0.16), (UX, UY, UTOP + 0.06), "team", bevel=0.015)
k.box("crown_roof", (UW - 0.06, UW - 0.06, 0.03), (UX, UY, UTOP + 0.13), "concrete_dark", bevel=0.0)
k.box("plant_room", (0.42, 0.36, 0.16), (UX + 0.15, UY + 0.15, UTOP + 0.22), "metal_light", bevel=0.015)
k.box("sign", (0.78, 0.05, 0.22), (UX, UY - UW / 2 - 0.06, UTOP - 0.16), "team", bevel=0.012)
k.box("sign_glow", (0.6, 0.02, 0.06), (UX, UY - UW / 2 - 0.09, UTOP - 0.16), "team_glow", bevel=0.0)
k.box("sign_arm", (0.05, 0.08, 0.05), (UX - 0.3, UY - UW / 2 - 0.02, UTOP - 0.16), "metal", bevel=0.0)
k.box("sign_arm2", (0.05, 0.08, 0.05), (UX + 0.3, UY - UW / 2 - 0.02, UTOP - 0.16), "metal", bevel=0.0)
k.cyl("spire", 0.035, 0.36, (UX - 0.2, UY - 0.15, UTOP + 0.31), "metal_light", top=0.015, segments=8, bevel=0.0)
k.sphere("beacon", 0.05, (UX - 0.2, UY - 0.15, UTOP + 0.5), "team_glow", segments=8, rings=5, group="Beacon")

# Ascenseur panoramique sur la façade avant -----------------------------------------------------
LX, LY = TX - 0.4, TY - TW / 2 - 0.06
k.box("lift_back", (0.28, 0.02, SHAFT_TOP - BASE - 0.05), (LX, LY + 0.04, (BASE + SHAFT_TOP) / 2), "concrete_dark", bevel=0.0)
for sx in (-1, 1):
    k.box(f"lift_rail_{sx}", (0.04, 0.04, SHAFT_TOP - BASE), (LX + sx * 0.13, LY, (BASE + SHAFT_TOP) / 2), "concrete", bevel=0.008)
k.box("lift_top", (0.28, 0.1, 0.05), (LX, LY + 0.01, SHAFT_TOP - 0.02), "metal_light", bevel=0.008)
LIFT_Z = BASE + 0.14
k.box("cabin", (0.2, 0.12, 0.22), (LX, LY - 0.005, LIFT_Z), "window_lit", bevel=0.008, group="Lift")
k.box("cabin_roof", (0.22, 0.14, 0.03), (LX, LY - 0.005, LIFT_Z + 0.12), "metal", bevel=0.006, group="Lift")
k.box("cabin_floor", (0.22, 0.14, 0.03), (LX, LY - 0.005, LIFT_Z - 0.12), "metal", bevel=0.006, group="Lift")
k.pivot("Lift", (LX, LY, LIFT_Z))

# Socle commercial devant à droite : rez vitré, étage à bandeau, toit d'équipe planté -------------
PX0, PX1, PY0, PY1 = -0.62, 1.4, -1.18, 0.0
PCX, PCY, PW, PD = (PX0 + PX1) / 2, (PY0 + PY1) / 2, PX1 - PX0, PY1 - PY0
GROUND, PTOP = 0.34, 0.6
k.box("shop_glass", (PW - 0.1, PD - 0.1, GROUND - BASE), (PCX, PCY, (BASE + GROUND) / 2), "glass", bevel=0.0)
k.box("podium", (PW, PD, PTOP - GROUND), (PCX, PCY, (GROUND + PTOP) / 2), "concrete", bevel=0.012)
k.box("ribbon_f", (PW - 0.2, 0.02, 0.1), (PCX, PY0 - 0.005, GROUND + 0.13), "glass", bevel=0.0)
k.box("ribbon_r", (0.02, PD - 0.2, 0.1), (PX1 + 0.005, PCY, GROUND + 0.13), "glass", bevel=0.0)
for x in (PX0 + 0.06, PX1 - 0.06):
    for y in (PY0 + 0.06, PY1 - 0.06):
        k.box(f"ppier_{x}_{y}", (0.09, 0.09, GROUND - BASE), (x, y, (BASE + GROUND) / 2), "concrete", bevel=0.008)
k.box("podium_roof", (PW - 0.08, PD - 0.08, 0.03), (PCX, PCY, PTOP + 0.012), "team", bevel=0.0)
for i, (x, y) in enumerate(((0.55, -1.0), (1.05, -0.55), (1.05, -1.05))):
    k.box(f"roof_planter_{i}", (0.3, 0.3, 0.07), (x, y, PTOP + 0.05), "concrete", bevel=0.01)
    k.sphere(f"roof_bush_{i}", 0.13, (x, y, PTOP + 0.13), "leaves", segments=7, rings=4, scale=(1, 1, 0.8))
k.box("canopy", (0.7, 0.24, 0.04), (0.35, PY0 - 0.12, GROUND + 0.01), "metal", bevel=0.008)
k.box("canopy_glow", (0.6, 0.02, 0.025), (0.35, PY0 - 0.235, GROUND - 0.015), "team_glow", bevel=0.0)
k.box("shop_lit", (0.5, 0.01, 0.2), (0.35, PY0 - 0.004, BASE + 0.13), "window_lit", bevel=0.0, group="lit")

# Parvis : totem d'enseigne, arbres -------------------------------------------------------------
k.box("totem", (0.14, 0.32, 0.95), (-1.18, -1.1, BASE + 0.475), "team", bevel=0.015)
k.box("totem_glow", (0.02, 0.2, 0.5), (-1.105, -1.1, BASE + 0.6), "team_glow", bevel=0.0)
k.box("totem_base", (0.22, 0.4, 0.06), (-1.18, -1.1, BASE + 0.03), "concrete_dark", bevel=0.01)
for i, (x, y) in enumerate(((0.75, 0.55), (1.1, 1.05), (0.4, 1.1))):
    k.cyl(f"trunk_{i}", 0.035, 0.32, (x, y, BASE + 0.16), "wood", segments=6, bevel=0.0)
    k.sphere(f"crown_{i}", 0.22, (x, y, BASE + 0.48), "leaves", segments=8, rings=5, scale=(1, 1, 1.1))
k.box("bench", (0.4, 0.12, 0.06), (0.75, 0.15, BASE + 0.05), "wood_light", bevel=0.01)

# Améliorations (BusinessModel.cs les montre quand le propriétaire les a achetées) ----------------------

# Neutre, trading haute fréquence : mât de faisceaux hertziens sur la couronne (la milliseconde gagnée sur la fibre).
MX_, MY_ = UX + 0.3, UY - 0.28
for i, (dx, dy) in enumerate(((-0.06, -0.06), (0.06, -0.06), (-0.06, 0.06), (0.06, 0.06))):
    k.beam(f"hft_leg_{i}", (MX_ + dx * 1.6, MY_ + dy * 1.6, UTOP + 0.14), (MX_ + dx * 0.4, MY_ + dy * 0.4, UTOP + 0.8), 0.03,
           "metal_light", bevel=0.0, group="upg_neutral")
for i, (z, rz) in enumerate(((UTOP + 0.45, 0), (UTOP + 0.62, 70), (UTOP + 0.76, -60))):
    k.cyl(f"hft_dish_{i}", 0.09, 0.06, (MX_, MY_ - 0.07, z), "paint_white", rot=(90, 0, rz), segments=10, bevel=0.0,
          group="upg_neutral")
k.sphere("hft_light", 0.035, (MX_, MY_, UTOP + 0.84), "beacon", segments=6, rings=4, group="upg_neutral")

# Vertueuse, économie sociale et solidaire : deux étals de marché sur le parvis, auvents rayés.
SS = 1.4  # grossis pour se lire à la distance de jeu
for i, (x, y) in enumerate(((-1.0, -0.45), (-0.88, -0.98))):
    k.box(f"stall_{i}", (0.3 * SS, 0.22 * SS, 0.16 * SS), (x, y, BASE + 0.08 * SS), "wood_light", bevel=0.01, group="upg_virtuous")
    for j in range(3):
        k.box(f"stall_crate_{i}_{j}", (0.08 * SS, 0.08 * SS, 0.05 * SS), (x + (-0.09 + j * 0.09) * SS, y - 0.04 * SS, BASE + 0.18 * SS),
              "crop_green" if j % 2 == 0 else "ore", bevel=0.01, group="upg_virtuous")
    for j in range(3):
        k.box(f"awning_{i}_{j}", (0.12 * SS, 0.3 * SS, 0.03), (x + (-0.12 + j * 0.12) * SS, y, BASE + 0.4 * SS),
              "paint_white" if j % 2 else "crop_green", bevel=0.0, rot=(-15, 0, 0), group="upg_virtuous")
    for dx in (-0.15, 0.15):
        k.box(f"stall_pole_{i}_{dx}", (0.03, 0.03, 0.34 * SS), (x + dx * SS, y - 0.12 * SS, BASE + 0.17 * SS), "wood", bevel=0.0,
              group="upg_virtuous")

# Prédatrice, optimisation fiscale agressive : héliport sur le socle et hélicoptère noir de l'actionnaire.
HX_, HY_, HZ, HS = 0.12, -0.55, PTOP + 0.03, 1.5
k.cyl("helipad", 0.45, 0.03, (HX_, HY_, HZ), "asphalt", segments=16, bevel=0.0, group="upg_predatory")
k.cyl("helipad_ring", 0.39, 0.035, (HX_, HY_, HZ), "reflective", segments=16, bevel=0.0, group="upg_predatory")
k.cyl("helipad_in", 0.34, 0.04, (HX_, HY_, HZ), "asphalt", segments=16, bevel=0.0, group="upg_predatory")
def hp(dx, dz):
    return (HX_ + dx * HS, HY_, HZ + dz * HS)
k.sphere("heli_body", 0.13 * HS, hp(0.02, 0.13), "suit", segments=10, rings=6, scale=(1.4, 0.85, 0.8), group="upg_predatory")
k.sphere("heli_glass", 0.08 * HS, hp(0.12, 0.15), "glass", segments=8, rings=4, scale=(1.0, 0.9, 0.7), group="upg_predatory")
k.beam("heli_tail", hp(-0.1, 0.15), hp(-0.42, 0.2), 0.05, "suit", group="upg_predatory")
k.box("heli_fin", (0.06 * HS, 0.03, 0.1 * HS), hp(-0.42, 0.25), "suit", bevel=0.0, group="upg_predatory")
for a in (20, 110):
    k.box(f"heli_blade_{a}", (0.6 * HS, 0.05, 0.015), hp(0.02, 0.25), "metal", bevel=0.0, rot=(0, 0, a), group="upg_predatory")
for dy in (-0.1, 0.1):
    k.box(f"heli_skid_{dy}", (0.3 * HS, 0.03, 0.03), (HX_ + 0.03, HY_ + dy, HZ + 0.04), "metal", bevel=0.0, group="upg_predatory")

k.build(hide=("upg_",))
