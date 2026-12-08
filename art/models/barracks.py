"""Base militaire (3x3) : casernement contemporain, cour d'appel, portail, mirador et mât au drapeau d'équipe.

Repères : Z vers le haut, la caméra de jeu regarde depuis -Y (l'avant du bâtiment, côté portail).
Pièces animées par BarracksModel.cs : Gate_L et Gate_R (coulissent en production), Beacon (gyrophare
allumé en production), Flag (flotte).
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("barracks")
H = 1.45  # demi-emprise (2,9 de côté)

# Sol : dalle, cour d'appel en enrobé, marquages
k.box("slab", (2.9, 2.9, 0.05), (0, 0, 0.025), "concrete_dark", bevel=0.02)
k.box("yard", (2.0, 1.55, 0.014), (-0.3, -0.55, 0.055), "asphalt", bevel=0.0)
for i, x in enumerate((-0.95, -0.55, -0.15, 0.25)):
    k.box(f"mark_{i}", (0.04, 0.5, 0.006), (x, -0.72, 0.064), "reflective", bevel=0.0)
k.box("mark_line", (1.3, 0.04, 0.006), (-0.35, -0.42, 0.064), "reflective", bevel=0.0)

# Enceinte : murets avec chaperon, ouverture du portail au centre de la façade avant
WALL_H, WALL_T, GAP = 0.24, 0.08, 0.42
def wall(name, size, at):
    k.box(name, (size[0], size[1], WALL_H), (at[0], at[1], 0.05 + WALL_H / 2), "concrete", bevel=0.015)
    k.box(name + "_cap", (size[0] + 0.02, size[1] + 0.02, 0.03), (at[0], at[1], 0.05 + WALL_H), "concrete_dark", bevel=0.008)

wall("wall_fl", (H - GAP, WALL_T), (-(H + GAP) / 2, -H + WALL_T / 2))
wall("wall_fr", (H - GAP, WALL_T), ((H + GAP) / 2, -H + WALL_T / 2))
wall("wall_l", (WALL_T, 1.95), (-H + WALL_T / 2, -H + 0.975))
wall("wall_r", (WALL_T, 1.25), (H - WALL_T / 2, -H + 0.625))

# Piliers du portail, chapeautés aux couleurs de l'équipe
for side, x in (("l", -GAP - 0.06), ("r", GAP + 0.06)):
    k.box("pillar_" + side, (0.13, 0.13, 0.42), (x, -H + 0.05, 0.26), "concrete_dark", bevel=0.015)
    k.box("pillar_cap_" + side, (0.16, 0.16, 0.05), (x, -H + 0.05, 0.49), "team", bevel=0.012)

# Vantaux coulissants (pièces nommées) : cadre et barreaux en acier
for side, sx in (("L", -1), ("R", 1)):
    g = "Gate_" + side
    cx = sx * GAP / 2
    k.box(f"gate_frame_{side}", (GAP, 0.035, 0.05), (cx, -H + 0.11, 0.3), "metal", bevel=0.008, group=g)
    k.box(f"gate_low_{side}", (GAP, 0.035, 0.05), (cx, -H + 0.11, 0.09), "metal", bevel=0.008, group=g)
    for i in range(4):
        k.box(f"gate_bar_{side}{i}", (0.035, 0.03, 0.22), (cx + sx * (0.04 + i * 0.11) - sx * GAP / 2, -H + 0.11, 0.2), "metal_light", bevel=0.006, group=g)
    k.box(f"gate_stripe_{side}", (GAP * 0.9, 0.04, 0.035), (cx, -H + 0.11, 0.2), "safety_orange", bevel=0.006, group=g)

# Casernement : bloc de deux niveaux au fond, toit-terrasse aux couleurs de l'équipe
BX, BY, BW, BD, BH = -0.42, 0.93, 1.96, 0.9, 0.84
k.box("block", (BW, BD, BH), (BX, BY, 0.05 + BH / 2), "concrete", bevel=0.02)
k.box("plinth", (BW + 0.03, BD + 0.03, 0.08), (BX, BY, 0.09), "concrete_dark", bevel=0.01)
for i, z in enumerate((0.3, 0.64)):
    k.box(f"win_{i}", (BW - 0.16, 0.03, 0.13), (BX, BY - BD / 2, z), "glass", bevel=0.006)
    for j in range(6):
        k.box(f"pier_{i}_{j}", (0.05, 0.05, 0.15), (BX - BW / 2 + 0.2 + j * 0.31, BY - BD / 2 - 0.005, z), "concrete", bevel=0.008)
k.box("roof", (BW - 0.06, BD - 0.06, 0.07), (BX, BY, 0.05 + BH + 0.02), "team", bevel=0.015)
k.box("parapet_f", (BW, 0.05, 0.06), (BX, BY - BD / 2 + 0.025, 0.05 + BH + 0.03), "concrete", bevel=0.01)
k.box("parapet_b", (BW, 0.05, 0.06), (BX, BY + BD / 2 - 0.025, 0.05 + BH + 0.03), "concrete", bevel=0.01)
# Hall d'entrée en saillie avec auvent d'équipe
k.box("hall", (0.46, 0.24, 0.5), (BX + 0.25, BY - BD / 2 - 0.1, 0.3), "concrete", bevel=0.015)
k.box("hall_door", (0.26, 0.03, 0.3), (BX + 0.25, BY - BD / 2 - 0.225, 0.2), "glass", bevel=0.006)
k.box("canopy", (0.6, 0.36, 0.05), (BX + 0.25, BY - BD / 2 - 0.14, 0.58), "team", bevel=0.012)
# Toiture technique : cage d'escalier, climatiseurs, mât radio et parabole
k.box("stair", (0.34, 0.3, 0.2), (BX - 0.6, BY + 0.12, 0.05 + BH + 0.12), "concrete_dark", bevel=0.015)
for i, x in enumerate((BX + 0.05, BX + 0.4)):
    k.box(f"hvac_{i}", (0.22, 0.18, 0.1), (x, BY + 0.18, 0.05 + BH + 0.1), "metal_light", bevel=0.012)
    k.cyl(f"fan_{i}", 0.06, 0.02, (x, BY + 0.18, 0.05 + BH + 0.16), "metal", segments=8)
k.cyl("mast", 0.018, 0.9, (BX + 0.78, BY + 0.25, 0.05 + BH + 0.45), "metal_light", segments=6, bevel=0.0)
for i, z in enumerate((0.35, 0.6, 0.85)):
    k.box(f"mast_bar_{i}", (0.16, 0.025, 0.025), (BX + 0.78, BY + 0.25, 0.05 + BH + z), "metal_light", bevel=0.0)
k.dome("dish", 0.13, (BX - 0.2, BY - 0.15, 0.05 + BH + 0.12), "paint_white", segments=10, rings=2, height=0.06)
k.cyl("dish_foot", 0.03, 0.1, (BX - 0.2, BY - 0.15, 0.05 + BH + 0.07), "metal", segments=6)

# Hangar à véhicules en demi-lune (type Nissen), porte côté cour
QX, QY, QR, QL = 0.98, 0.55, 0.42, 1.65
k.cyl("hangar", QR, QL, (QX, QY, 0.05), "olive", rot=(90, 0, 0), segments=14, bevel=0.015)
for i, y in enumerate((QY - QL / 2 + 0.1, QY + QL / 2 - 0.1)):
    k.cyl(f"hangar_rib_{i}", QR + 0.015, 0.07, (QX, y, 0.05), "olive", rot=(90, 0, 0), segments=14, bevel=0.01)
k.cyl("hangar_band", QR + 0.012, 0.2, (QX, QY - 0.2, 0.05), "team", rot=(90, 0, 0), segments=14, bevel=0.01)
k.box("hangar_door", (0.44, 0.03, 0.3), (QX, QY - QL / 2 - 0.005, 0.2), "metal", bevel=0.008)
k.box("hangar_lintel", (0.5, 0.04, 0.04), (QX, QY - QL / 2 - 0.01, 0.37), "concrete_dark", bevel=0.008)

# Poste de garde au portail, gyrophare sur le toit
GX, GY = 0.72, -1.1
k.box("booth", (0.34, 0.3, 0.3), (GX, GY, 0.2), "concrete", bevel=0.015)
k.box("booth_glass", (0.36, 0.32, 0.1), (GX, GY, 0.27), "glass", bevel=0.006)
k.box("booth_roof", (0.42, 0.38, 0.05), (GX, GY, 0.375), "team", bevel=0.012)
k.cyl("beacon_base", 0.045, 0.03, (GX + 0.08, GY - 0.06, 0.415), "metal", segments=8)
k.cyl("beacon_off", 0.04, 0.06, (GX + 0.08, GY - 0.06, 0.46), "safety_orange", segments=8, bevel=0.008)
k.cyl("beacon_on", 0.045, 0.065, (GX + 0.08, GY - 0.06, 0.46), "beacon", segments=8, bevel=0.008, group="Beacon")
# Barrière levante devant le portail : se relève en production (Boom tourne autour de son axe)
BPX, BPY, BPZ = GX - 0.17, GY - 0.13, 0.2
k.box("boom_post", (0.09, 0.09, 0.2), (BPX, BPY, 0.15), "concrete_dark", bevel=0.01)
for i in range(5):
    k.box(f"boom_{i}", (0.18, 0.04, 0.04), (BPX - 0.1 - i * 0.18, BPY, BPZ + 0.06), "safety_orange" if i % 2 == 0 else "paint_white", bevel=0.006, group="Boom")
k.pivot("Boom", (BPX, BPY, BPZ + 0.06))

# Mirador au coin avant gauche : quatre pieds, cabine vitrée, toit d'équipe
TX, TY = -1.12, -1.12
for i, (dx, dy) in enumerate(((-1, -1), (1, -1), (-1, 1), (1, 1))):
    k.box(f"tower_leg_{i}", (0.04, 0.04, 1.1), (TX + dx * 0.12, TY + dy * 0.12, 0.6), "metal", bevel=0.006)
for i, z in enumerate((0.45, 0.85)):
    k.box(f"tower_brace_x{i}", (0.28, 0.025, 0.025), (TX, TY - 0.12, z), "metal", bevel=0.0)
    k.box(f"tower_brace_y{i}", (0.025, 0.28, 0.025), (TX - 0.12, TY, z), "metal", bevel=0.0)
k.box("tower_floor", (0.4, 0.4, 0.04), (TX, TY, 1.15), "concrete_dark", bevel=0.01)
k.box("tower_cabin", (0.34, 0.34, 0.2), (TX, TY, 1.27), "olive", bevel=0.015)
k.box("tower_glass", (0.36, 0.36, 0.08), (TX, TY, 1.31), "glass", bevel=0.006)
k.box("tower_roof", (0.46, 0.46, 0.08), (TX, TY, 1.42), "team", bevel=0.015, taper=(0.55, 0.55))
k.box("searchlight", (0.07, 0.06, 0.05), (TX + 0.15, TY - 0.15, 1.39), "metal_light", bevel=0.01)
for i, (dx, dy) in enumerate(((0.3, 0.05), (0.3, 0.2), (0.05, 0.3), (0.2, 0.3))):
    k.box(f"sandbag_{i}", (0.14, 0.09, 0.07), (TX + dx, TY + dy, 0.095), "wood_light", bevel=0.025)

# Mât au drapeau d'équipe, au coin avant droit : vu de la caméra, le drapeau se détache sur le hangar olive,
# jamais sur un toit d'équipe.
FX, FY, FZ = 1.22, -1.2, 1.45
k.box("flag_plinth", (0.2, 0.2, 0.08), (FX, FY, 0.1), "concrete", bevel=0.015)
k.cyl("flag_pole", 0.025, FZ + 0.2, (FX, FY, 0.1 + (FZ + 0.2) / 2), "metal_light", segments=8, bevel=0.0)
k.sphere("flag_top", 0.04, (FX, FY, FZ + 0.32), "metal_light", segments=8, rings=4)
k.box("flag", (0.6, 0.025, 0.38), (FX - 0.32, FY, FZ), "team", bevel=0.008, group="Flag")
k.box("flag_hem", (0.05, 0.03, 0.38), (FX - 0.05, FY, FZ), "paint_white", bevel=0.006, group="Flag")
k.pivot("Flag", (FX, FY, FZ))

# Véhicule léger garé dans la cour
JX, JY = -0.95, -0.62
k.box("jeep_body", (0.42, 0.22, 0.1), (JX, JY, 0.15), "olive", bevel=0.02)
k.box("jeep_cab", (0.18, 0.2, 0.09), (JX - 0.04, JY, 0.24), "olive", bevel=0.015)
k.box("jeep_glass", (0.03, 0.18, 0.07), (JX + 0.06, JY, 0.24), "glass", bevel=0.005)
for i, (dx, dy) in enumerate(((0.13, 0.11), (0.13, -0.11), (-0.13, 0.11), (-0.13, -0.11))):
    k.cyl(f"jeep_wheel_{i}", 0.055, 0.05, (JX + dx, JY + dy, 0.11), "rubber", rot=(90, 0, 0), segments=8, bevel=0.008)

# Améliorations (BarracksModel.cs les montre quand le propriétaire les a achetées) ----------------------

# Neutre, gilets pare-balles : palette de caisses de gilets, au fond de la cour.
k.box("vest_pallet", (0.36, 0.3, 0.05), (0.3, -0.05, 0.08), "wood_light", bevel=0.008, group="upg_neutral")
for j, (dx, dy, dz) in enumerate(((-0.08, -0.06, 0), (0.08, -0.06, 0), (-0.08, 0.07, 0), (0.08, 0.07, 0), (0, 0, 0.12))):
    k.box(f"vest_crate_{j}", (0.15, 0.12, 0.11), (0.3 + dx, -0.05 + dy, 0.16 + dz), "olive_dark", bevel=0.012, group="upg_neutral")
k.box("vest_label", (0.1, 0.02, 0.05), (0.3, -0.18, 0.28), "reflective", bevel=0.0, group="upg_neutral")

# Vertueuse, réservistes citoyens : tente de recrutement ouverte sur la cour, banc et panneau d'accueil.
TX_, TY_ = -0.6, -0.05
k.box("tent", (0.6, 0.4, 0.3), (TX_, TY_, 0.21), "paint_white", bevel=0.0, taper=(0.02, 1.0), group="upg_virtuous")
k.box("tent_band", (0.62, 0.42, 0.06), (TX_, TY_, 0.09), "team", bevel=0.0, group="upg_virtuous")
k.box("tent_floor", (0.6, 0.4, 0.02), (TX_, TY_, 0.065), "concrete", bevel=0.0, group="upg_virtuous")
k.box("bench", (0.36, 0.08, 0.05), (TX_ + 0.05, TY_ - 0.36, 0.12), "wood_light", bevel=0.008, group="upg_virtuous")
for dx in (-0.14, 0.14):
    k.box(f"bench_leg_{dx}", (0.04, 0.06, 0.08), (TX_ + 0.05 + dx, TY_ - 0.36, 0.08), "metal", bevel=0.0, group="upg_virtuous")

# Prédatrice, sociétés militaires privées : deux 4x4 noirs garés au portail et un conteneur de bureau sans insigne.
for i, (x, y) in enumerate(((-0.45, -1.08), (-0.05, -1.08))):
    k.box(f"suv_body_{i}", (0.24, 0.42, 0.12), (x, y, 0.15), "suit", bevel=0.025, group="upg_predatory")
    k.box(f"suv_cab_{i}", (0.22, 0.26, 0.1), (x, y + 0.04, 0.26), "suit", bevel=0.02, group="upg_predatory")
    k.box(f"suv_glass_{i}", (0.2, 0.03, 0.07), (x, y - 0.1, 0.26), "glass", bevel=0.0, group="upg_predatory")
    for dx in (-0.12, 0.12):
        for dy in (-0.13, 0.13):
            k.cyl(f"suv_wheel_{i}_{dx}_{dy}", 0.06, 0.04, (x + dx, y + dy, 0.1), "rubber", rot=(0, 90, 0), segments=8,
                  bevel=0.0, group="upg_predatory")
k.box("pmc_box", (0.5, 0.26, 0.26), (-0.95, -0.12, 0.19), "suit", bevel=0.012, group="upg_predatory")
k.box("pmc_door", (0.1, 0.02, 0.18), (-0.85, -0.255, 0.16), "metal", bevel=0.0, group="upg_predatory")

k.build(hide=("upg_",))
