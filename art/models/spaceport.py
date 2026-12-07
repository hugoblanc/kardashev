"""Centre spatial (4x4) : le climax visuel d'une partie.

Pas de tir avec une fusée réutilisable sur son pas (point focal : blanche, haute, coiffe d'équipe), tour
d'ombilicaux en treillis derrière elle, carneau de déflexion, réservoirs sphériques, hall d'assemblage et
salle de contrôle à toit d'équipe, chemin de roulement qui mène l'œil à la fusée.
Repères : Z vers le haut, la caméra de jeu regarde depuis -Y.
Pièces animées par SpaceportModel.cs : Arm (bras d'accès, s'écarte pendant le projet), Beacon (feu de tour),
ProjectFx (anneau lumineux du pas de tir) et ProjectEngines (lueur des moteurs), montrés pendant le Projet planétaire.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("spaceport")
H = 1.95  # demi-emprise (3,9 de côté)

# Sol : dalle claire, chemin de roulement jusqu'au pas de tir, marquages
k.box("slab", (3.9, 3.9, 0.05), (0, 0, 0.025), "concrete_dark", bevel=0.02)
RX, RY = 0.35, 0.1  # axe de la fusée
k.box("crawlerway", (0.62, H + RY - 0.5, 0.014), (RX, (-H + RY - 0.5) / 2 + 0.0, 0.055), "asphalt", bevel=0.0)
for i in range(4):
    k.box(f"crawler_mark_{i}", (0.04, 0.2, 0.006), (RX, -1.75 + i * 0.36, 0.064), "reflective", bevel=0.0)

# Pas de tir : socle octogonal, anneau d'équipe, table de lancement sur quatre piliers
PAD_R, PAD_Z = 0.78, 0.22
k.cyl("pad", PAD_R, PAD_Z, (RX, RY, PAD_Z / 2 + 0.03), "concrete", top=PAD_R - 0.06, segments=8, bevel=0.02, rot=(0, 0, 22.5))
k.cyl("pad_ring", PAD_R - 0.1, 0.012, (RX, RY, PAD_Z + 0.035), "team", segments=24, bevel=0.0)
k.cyl("pad_ring_in", PAD_R - 0.22, 0.014, (RX, RY, PAD_Z + 0.037), "concrete", segments=24, bevel=0.0)
k.cyl("pad_hole", 0.3, 0.016, (RX, RY, PAD_Z + 0.04), "rubber", segments=12, bevel=0.0)
MOUNT_Z = PAD_Z + 0.2
for i in range(4):
    a = math.radians(45 + i * 90)
    k.box(f"mount_leg_{i}", (0.07, 0.07, 0.2), (RX + 0.3 * math.cos(a), RY + 0.3 * math.sin(a), PAD_Z + 0.1), "metal", bevel=0.01)
k.cyl("mount_table", 0.36, 0.05, (RX, RY, MOUNT_Z - 0.01), "metal", segments=12, bevel=0.01)
k.cyl("mount_hole", 0.24, 0.052, (RX, RY, MOUNT_Z - 0.01), "rubber", segments=12, bevel=0.0)

# Carneau de déflexion vers +X : murs béton, fond sombre (la vapeur en sort)
k.box("trench_floor", (1.0, 0.36, 0.02), (RX + 1.05, RY, 0.06), "rubber", bevel=0.0)
for side, dy in (("l", 0.22), ("r", -0.22)):
    k.box("trench_wall_" + side, (1.0, 0.08, 0.14), (RX + 1.05, RY + dy, 0.1), "concrete", bevel=0.012)

# Fusée réutilisable : premier étage, interétage et ailerons en grille, second étage, coiffe d'équipe
R = 0.2
BASE = MOUNT_Z + 0.02
k.cyl("engine_skirt", R * 1.05, 0.16, (RX, RY, BASE + 0.08), "metal", top=R, segments=16, bevel=0.01)
for i in range(4):
    a = math.radians(i * 90 + 45)
    k.cyl(f"nozzle_{i}", 0.05, 0.08, (RX + 0.09 * math.cos(a), RY + 0.09 * math.sin(a), BASE - 0.02), "metal", top=0.03, segments=8, bevel=0.0)
S1 = 2.0  # hauteur du premier étage
k.cyl("stage1", R, S1, (RX, RY, BASE + 0.16 + S1 / 2), "paint_white", segments=16, bevel=0.012)
k.cyl("stage1_soot", R + 0.004, 0.22, (RX, RY, BASE + 0.27), "metal_light", segments=16, bevel=0.0)
k.cyl("band_low", R + 0.006, 0.16, (RX, RY, BASE + 0.62), "team", segments=16, bevel=0.006)
k.cyl("band_high", R + 0.006, 0.08, (RX, RY, BASE + 0.16 + S1 - 0.35), "team", segments=16, bevel=0.006)
INTER = BASE + 0.16 + S1
k.cyl("interstage", R + 0.004, 0.24, (RX, RY, INTER + 0.12), "rubber", segments=16, bevel=0.008)
for i in range(4):
    a = math.radians(i * 90)
    k.box(f"grid_fin_{i}", (0.05, 0.16, 0.13), (RX + (R + 0.04) * math.cos(a), RY + (R + 0.04) * math.sin(a), INTER + 0.14),
          "metal_light", bevel=0.008, rot=(0, 0, i * 90))
S2 = 0.55
k.cyl("stage2", R, S2, (RX, RY, INTER + 0.24 + S2 / 2), "paint_white", segments=16, bevel=0.01)
FAIR = INTER + 0.24 + S2
k.cyl("fairing", R + 0.03, 0.34, (RX, RY, FAIR + 0.17), "team", segments=16, bevel=0.01)
k.cyl("nose", R + 0.03, 0.4, (RX, RY, FAIR + 0.34 + 0.2), "team", top=0.035, segments=16, bevel=0.01)
# Pieds d'atterrissage repliés contre le premier étage
for i in range(4):
    a = math.radians(i * 90 + 45)
    cx, cy = RX + (R + 0.025) * math.cos(a), RY + (R + 0.025) * math.sin(a)
    k.box(f"leg_{i}", (0.06, 0.05, 0.62), (cx, cy, BASE + 0.45), "rubber", bevel=0.012, rot=(0, 0, i * 90 + 45))
    k.box(f"foot_{i}", (0.09, 0.08, 0.05), (RX + (R + 0.05) * math.cos(a), RY + (R + 0.05) * math.sin(a), BASE + 0.12), "rubber", bevel=0.01, rot=(0, 0, i * 90 + 45))

# Tour d'ombilicaux en treillis, derrière la fusée : quatre montants, ceintures, croisillons, paratonnerre
TX, TY, TW, TH = RX, RY + 0.68, 0.4, 3.45
for i, (dx, dy) in enumerate(((-1, -1), (1, -1), (-1, 1), (1, 1))):
    k.box(f"tower_post_{i}", (0.05, 0.05, TH), (TX + dx * TW / 2, TY + dy * TW / 2, 0.05 + TH / 2), "metal", bevel=0.006)
LEVELS = 7
for j in range(LEVELS + 1):
    z = 0.05 + 0.15 + j * (TH - 0.15) / LEVELS
    k.box(f"tower_ring_f{j}", (TW + 0.05, 0.035, 0.035), (TX, TY - TW / 2, z), "metal", bevel=0.0)
    k.box(f"tower_ring_b{j}", (TW + 0.05, 0.035, 0.035), (TX, TY + TW / 2, z), "metal", bevel=0.0)
    k.box(f"tower_ring_l{j}", (0.035, TW + 0.05, 0.035), (TX - TW / 2, TY, z), "metal", bevel=0.0)
    k.box(f"tower_ring_r{j}", (0.035, TW + 0.05, 0.035), (TX + TW / 2, TY, z), "metal", bevel=0.0)
    if j < LEVELS:
        dz = (TH - 0.15) / LEVELS
        ang = math.degrees(math.atan2(dz, TW))
        sgn = 1 if j % 2 == 0 else -1
        k.box(f"tower_x_f{j}", (math.hypot(TW, dz), 0.03, 0.03), (TX, TY - TW / 2, z + dz / 2), "metal", bevel=0.0, rot=(0, sgn * ang, 0))
        k.box(f"tower_x_r{j}", (0.03, math.hypot(TW, dz), 0.03), (TX + TW / 2, TY, z + dz / 2), "metal", bevel=0.0, rot=(-sgn * ang, 0, 0))
k.box("tower_roof", (TW + 0.12, TW + 0.12, 0.06), (TX, TY, 0.05 + TH + 0.03), "team", bevel=0.012)
k.cyl("lightning_rod", 0.018, 0.5, (TX, TY, 0.05 + TH + 0.3), "metal_light", segments=6, bevel=0.0)
k.cyl("tower_beacon_off", 0.035, 0.06, (TX, TY, 0.05 + TH + 0.58), "metal_light", segments=8, bevel=0.0)
k.cyl("tower_beacon", 0.04, 0.065, (TX, TY, 0.05 + TH + 0.58), "lamp", segments=8, bevel=0.0, group="Beacon")
for j, z in enumerate((1.2, 2.3)):
    k.box(f"tower_lamp_{j}", (0.08, 0.04, 0.05), (TX - TW / 2 - 0.02, TY - TW / 2 - 0.02, z), "lamp", bevel=0.0)
# Bras d'accès de l'équipage, du haut de la tour à la coiffe (tourne autour du montant avant gauche)
ARM_Z = FAIR - 0.05
AX, AY = TX - TW / 2 + 0.05, TY - TW / 2
k.box("arm_beam", (0.1, 0.26, 0.07), (AX + 0.02, AY - 0.13, ARM_Z), "metal_light", bevel=0.01, group="Arm")
k.box("arm_cabin", (0.14, 0.1, 0.12), (AX + 0.02, AY - 0.28, ARM_Z + 0.02), "paint_white", bevel=0.012, group="Arm")
k.pivot("Arm", (AX, AY, ARM_Z))
# Conduites d'ergols de la tour vers la fusée
k.box("umbilical", (0.05, 0.34, 0.05), (RX + 0.12, RY + 0.36, BASE + 1.0), "metal_light", bevel=0.0)

# Réservoirs d'ergols sphériques au fond à droite, sur pieds, avec conduite vers le pas de tir
for i, (x, y, r) in enumerate(((1.42, 1.42, 0.34), (1.52, 0.68, 0.28))):
    for j in range(4):
        a = math.radians(j * 90 + 45)
        k.box(f"tank_leg_{i}{j}", (0.05, 0.05, 0.3), (x + r * 0.65 * math.cos(a), y + r * 0.65 * math.sin(a), 0.2), "metal", bevel=0.0)
    k.sphere(f"tank_{i}", r, (x, y, 0.3 + r * 0.85), "paint_white", segments=14, rings=8)
    k.cyl(f"tank_band_{i}", r * 1.01, 0.07, (x, y, 0.3 + r * 0.85), "team", segments=14, bevel=0.0)
k.box("pipe_x", (0.9, 0.05, 0.05), (RX + 0.75, RY + 0.55, 0.12), "metal_light", bevel=0.0)
k.box("pipe_y", (0.05, 0.85, 0.05), (1.2, 1.0, 0.12), "metal_light", bevel=0.0)

# Hall d'assemblage au fond à gauche : grand volume, toit d'équipe, haute porte vers le chemin de roulement
AX0, AY0, AW, AD, AH = -1.12, 1.22, 1.5, 1.2, 1.25
k.box("vab", (AW, AD, AH), (AX0, AY0, 0.05 + AH / 2), "cladding", bevel=0.02)
k.box("vab_roof", (AW + 0.04, AD + 0.04, 0.08), (AX0, AY0, 0.05 + AH + 0.02), "team", bevel=0.015)
k.box("vab_door", (0.5, 0.03, AH - 0.2), (AX0 + 0.3, AY0 - AD / 2 - 0.005, 0.05 + (AH - 0.2) / 2), "metal_light", bevel=0.006)
for i in range(4):
    k.box(f"vab_door_line_{i}", (0.52, 0.035, 0.02), (AX0 + 0.3, AY0 - AD / 2 - 0.008, 0.25 + i * 0.25), "metal", bevel=0.0)
k.box("vab_glass", (0.5, 0.03, 0.6), (AX0 - 0.35, AY0 - AD / 2 - 0.005, 0.6), "glass", bevel=0.006)
k.box("vab_hvac", (0.3, 0.24, 0.1), (AX0 - 0.35, AY0 + 0.2, 0.05 + AH + 0.1), "metal_light", bevel=0.012)

# Salle de contrôle à l'avant gauche : bandeau vitré, toit d'équipe, grande antenne parabolique
CX, CY = -1.2, -1.2
k.box("control", (1.05, 0.7, 0.42), (CX, CY, 0.26), "concrete", bevel=0.015)
k.box("control_glass", (1.07, 0.72, 0.14), (CX, CY, 0.3), "glass", bevel=0.006)
k.box("control_roof", (1.1, 0.75, 0.05), (CX, CY, 0.495), "team", bevel=0.012)
DX, DY = -0.45, -0.35
k.cyl("dish_pier", 0.08, 0.4, (DX, DY, 0.25), "concrete", segments=8)
k.box("dish_yoke", (0.12, 0.2, 0.08), (DX, DY, 0.48), "metal", bevel=0.01)
# Parabole : cône évasé incliné vers le ciel du sud-ouest, source au foyer
DISH_TILT = (35, 0, -30)
k.cyl("dish", 0.07, 0.14, (DX, DY, 0.6), "paint_white", top=0.36, segments=14, bevel=0.01, rot=DISH_TILT)
k.cyl("dish_feed", 0.02, 0.36, (DX - 0.06, DY - 0.1, 0.77), "metal", segments=5, bevel=0.0, rot=DISH_TILT)
k.cyl("dish_tip", 0.045, 0.06, (DX - 0.12, DY - 0.2, 0.93), "team", segments=8, bevel=0.0, rot=DISH_TILT)

# Réservoir horizontal à l'avant droit, sur berceaux
k.cyl("htank", 0.2, 0.95, (1.35, -1.3, 0.3), "paint_white", rot=(0, 90, 0), segments=12, bevel=0.015)
for i, x in enumerate((1.05, 1.65)):
    k.box(f"htank_saddle_{i}", (0.08, 0.3, 0.16), (x, -1.3, 0.13), "concrete", bevel=0.012)
k.cyl("htank_band", 0.205, 0.08, (1.35, -1.3, 0.3), "team", rot=(0, 90, 0), segments=12, bevel=0.0)

# Mâts d'éclairage aux coins du pas de tir
for i, (x, y) in enumerate(((1.4, -0.45), (-0.6, 0.55))):
    k.cyl(f"light_mast_{i}", 0.025, 1.6, (x, y, 0.85), "metal", segments=6, bevel=0.0)
    k.box(f"light_head_{i}", (0.16, 0.06, 0.1), (x, y, 1.67), "metal", bevel=0.01)
    k.box(f"light_lamp_{i}", (0.14, 0.02, 0.07), (x, y - 0.035, 1.67), "lamp", bevel=0.0)

# Projet planétaire : anneau lumineux autour du pas de tir et lueur sous les moteurs (cachés hors projet)
k.cyl("fx_ring", PAD_R + 0.09, 0.03, (RX, RY, 0.065), "team_glow", segments=24, bevel=0.0, group="ProjectFx")
for name, z, h in (("fx_band_low", BASE + 0.62, 0.17), ("fx_band_high", BASE + 0.16 + S1 - 0.35, 0.09)):
    k.cyl(name, R + 0.009, h, (RX, RY, z), "team_glow", segments=16, bevel=0.0, group="ProjectFx")
for j in range(1, LEVELS + 1, 2):
    z = 0.05 + 0.15 + j * (TH - 0.15) / LEVELS
    k.box(f"fx_tower_{j}", (TW + 0.07, TW + 0.07, 0.04), (TX, TY, z), "team_glow", bevel=0.0, group="ProjectFx")
k.cyl("fx_engines", 0.07, 0.14, (RX, RY, BASE - 0.13), "beacon", top=0.15, segments=10, bevel=0.0, group="ProjectEngines")
k.pivot("ProjectEngines", (RX, RY, BASE - 0.06))  # la flamme s'allonge vers le bas depuis les tuyères

k.build(hide=("Project",))
