"""Complexe industriel (4x4) : usine de véhicules et de drones.

Hangar à toiture en sheds (pans d'équipe tournés vers la caméra, verrières au nord), grand portail roulant,
pont roulant extérieur qui déplace une caisse de blindé, aire de décollage de drones, cheminées.
Repères : Z vers le haut, la caméra de jeu regarde depuis -Y (la façade du portail).
Pièces animées par FactoryModel.cs : Door (monte en production), Crane et Hook (va-et-vient du pont et du
crochet), Drone (décolle et tourne au-dessus de l'aire), Beacon (gyrophares allumés en production).
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("factory")
H = 1.95  # demi-emprise (3,9 de côté)

# Sol : dalle, enrobé devant le portail et sous le pont roulant, marquages
k.box("slab", (3.9, 3.9, 0.05), (0, 0, 0.025), "concrete_dark", bevel=0.02)
k.box("apron", (1.7, 1.45, 0.014), (-0.3, -1.2, 0.055), "asphalt", bevel=0.0)
k.box("crane_yard", (1.1, 1.9, 0.014), (1.38, 0.12, 0.055), "asphalt", bevel=0.0)
for i in range(3):
    k.box(f"lane_{i}", (0.05, 0.28, 0.006), (-0.3, -1.75 + i * 0.42, 0.064), "reflective", bevel=0.0)

# Hangar : bardage acier sur soubassement béton
HX, HY, HW, HD, WALL = -0.55, 0.78, 2.6, 2.25, 1.15
y_front, y_back = HY - HD / 2, HY + HD / 2
k.box("hall", (HW, HD, WALL), (HX, HY, 0.05 + WALL / 2), "cladding", bevel=0.02)
k.box("hall_plinth", (HW + 0.03, HD + 0.03, 0.22), (HX, HY, 0.16), "concrete", bevel=0.012)
for i in range(9):
    x = HX - HW / 2 + 0.15 + i * 0.29
    if not -1.0 < x < 0.4:  # pas de raidisseur devant le portail
        k.box(f"rib_{i}", (0.04, 0.03, WALL - 0.25), (x, y_front - 0.012, 0.05 + 0.22 + (WALL - 0.25) / 2), "metal", bevel=0.006)
k.box("hall_band", (HW + 0.04, HD + 0.04, 0.12), (HX, HY, 0.05 + WALL - 0.04), "team", bevel=0.012)

# Toiture en sheds : quatre redents, pan incliné d'équipe vers l'avant, verrière verticale vers l'arrière
SHEDS, ROOF_Z, SHED_H = 4, 0.05 + WALL + 0.02, 0.42
depth = HD / SHEDS
for i in range(SHEDS):
    y0 = y_front + i * depth
    y1 = y0 + depth
    pts = []
    for sx in (-1, 1):
        x = HX + sx * HW / 2
        pts += [(x, y0, ROOF_Z), (x, y1, ROOF_Z), (x, y1, ROOF_Z + SHED_H)]
    k.hull(f"shed_{i}", pts, (0, 0, 0), "team", bevel=0.012)
    k.box(f"shed_glass_{i}", (HW - 0.1, 0.025, SHED_H - 0.1), (HX, y1 + 0.005, ROOF_Z + SHED_H / 2), "glass", bevel=0.0)
    k.box(f"shed_ridge_{i}", (HW + 0.04, 0.06, 0.04), (HX, y1 - 0.02, ROOF_Z + SHED_H + 0.01), "metal", bevel=0.008)
k.box("roof_vent_0", (0.24, 0.2, 0.14), (HX - 0.7, y_front + depth * 1.45, ROOF_Z + 0.3), "metal", bevel=0.012)
k.box("roof_vent_1", (0.24, 0.2, 0.14), (HX + 0.6, y_front + depth * 2.45, ROOF_Z + 0.3), "metal", bevel=0.012)

# Grand portail : baie sombre, éclairage intérieur, rideau métallique (Door), montants rayés
DX, DW, DH = -0.3, 1.3, 0.9
k.box("bay", (DW, 0.2, DH), (DX, y_front + 0.08, 0.05 + DH / 2), "rubber", bevel=0.0)
k.box("bay_light", (DW - 0.2, 0.04, 0.04), (DX, y_front + 0.15, 0.05 + DH - 0.06), "lamp", bevel=0.0)
for i, x in enumerate((DX - 0.3, DX + 0.3)):
    k.box(f"hull_inside_{i}", (0.3, 0.45, 0.16), (x, y_front + 0.4, 0.14), "olive", bevel=0.02)
for side, sx in (("l", -1), ("r", 1)):
    x = DX + sx * (DW / 2 + 0.05)
    k.box("jamb_" + side, (0.1, 0.08, DH + 0.06), (x, y_front - 0.02, 0.05 + (DH + 0.06) / 2), "concrete_dark", bevel=0.01)
    for j in range(3):
        k.box(f"hazard_{side}{j}", (0.105, 0.085, 0.07), (x, y_front - 0.02, 0.15 + j * 0.16), "safety_orange", bevel=0.0)
k.box("lintel", (DW + 0.2, 0.1, 0.12), (DX, y_front - 0.02, 0.05 + DH + 0.06), "concrete_dark", bevel=0.012)
for i in range(6):
    k.box(f"door_slat_{i}", (DW, 0.04, DH / 6 - 0.01), (DX, y_front - 0.03, 0.05 + DH / 12 + i * DH / 6), "metal", bevel=0.01, group="Door")
k.pivot("Door", (DX, y_front - 0.03, 0.05 + DH))  # le rideau s'enroule vers le haut : Godot l'écrase autour de ce point
for i, x in enumerate((DX - DW / 2 + 0.05, DX + DW / 2 - 0.05)):
    k.cyl(f"beacon_off_{i}", 0.035, 0.05, (x, y_front - 0.06, 0.05 + DH + 0.16), "safety_orange", segments=8, bevel=0.006)
    k.cyl(f"beacon_on_{i}", 0.04, 0.055, (x, y_front - 0.06, 0.05 + DH + 0.16), "beacon", segments=8, bevel=0.006, group="Beacon")

# Bureaux en avancée, coin avant gauche : volume bas vitré, toit d'équipe
OX, OY = -1.5, -0.62
k.box("office", (0.75, 0.5, 0.5), (OX, OY, 0.3), "concrete", bevel=0.015)
k.box("office_glass", (0.77, 0.52, 0.16), (OX, OY, 0.36), "glass", bevel=0.006)
k.box("office_roof", (0.82, 0.57, 0.05), (OX, OY, 0.575), "team", bevel=0.012)
k.box("office_hvac", (0.2, 0.16, 0.08), (OX - 0.15, OY + 0.05, 0.64), "metal_light", bevel=0.01)

# Pont roulant extérieur : rails au sol, portique orange (Crane), crochet et caisse de blindé (Hook)
CX0, CX1, CY, CZ = 0.95, 1.8, -0.05, 1.45
for i, x in enumerate((CX0, CX1)):
    k.box(f"rail_{i}", (0.05, 1.8, 0.03), (x, 0.12, 0.075), "metal", bevel=0.006)
    for j, y in enumerate((-0.76, 1.0)):
        k.box(f"rail_stop_{i}{j}", (0.09, 0.06, 0.08), (x, y, 0.1), "safety_orange", bevel=0.01)
for i, x in enumerate((CX0, CX1)):
    for j, dy in enumerate((-0.16, 0.16)):
        k.box(f"crane_leg_{i}{j}", (0.06, 0.06, CZ - 0.1), (x, CY + dy, 0.09 + (CZ - 0.1) / 2), "safety_orange", bevel=0.008, group="Crane")
    k.box(f"crane_bogie_{i}", (0.12, 0.42, 0.07), (x, CY, 0.12), "metal", bevel=0.01, group="Crane")
for j, dy in enumerate((-0.08, 0.08)):
    k.box(f"crane_girder_{j}", (CX1 - CX0 + 0.16, 0.06, 0.12), ((CX0 + CX1) / 2, CY + dy, CZ), "safety_orange", bevel=0.01, group="Crane")
k.box("crane_trolley", (0.2, 0.26, 0.09), ((CX0 + CX1) / 2, CY, CZ + 0.1), "metal", bevel=0.012, group="Crane")
k.box("crane_cab", (0.12, 0.12, 0.12), (CX1 - 0.02, CY - 0.17, CZ - 0.12), "glass", bevel=0.01, group="Crane")
HOOK_X = (CX0 + CX1) / 2
k.cyl("hook_cable", 0.012, 0.6, (HOOK_X, CY, CZ - 0.32), "metal", segments=5, bevel=0.0, group="Hook")
k.box("hook_block", (0.08, 0.06, 0.07), (HOOK_X, CY, CZ - 0.64), "safety_orange", bevel=0.01, group="Hook")
k.box("load_hull", (0.5, 0.3, 0.14), (HOOK_X, CY, CZ - 0.82), "team", bevel=0.025, group="Hook", taper=(0.85, 1.0))
k.box("load_track_l", (0.46, 0.06, 0.09), (HOOK_X, CY + 0.17, CZ - 0.86), "rubber", bevel=0.02, group="Hook")
k.box("load_track_r", (0.46, 0.06, 0.09), (HOOK_X, CY - 0.17, CZ - 0.86), "rubber", bevel=0.02, group="Hook")
k.cyl("load_turret", 0.11, 0.08, (HOOK_X - 0.03, CY, CZ - 0.71), "team", segments=10, group="Hook")
k.pivot("Hook", (HOOK_X, CY, CZ))
# Pièces détachées au pied du portique
for i, (x, y) in enumerate(((1.15, 0.7), (1.6, 0.55))):
    k.box(f"crate_{i}", (0.26, 0.22, 0.18), (x, y, 0.15), "olive", bevel=0.015)

# Aire de drones, coin avant droit : plot surélevé, cercle et H blancs, drone d'équipe (Drone)
PX, PY = 1.3, -1.28
k.box("pad", (1.0, 1.0, 0.1), (PX, PY, 0.1), "concrete", bevel=0.02)
k.cyl("pad_ring", 0.4, 0.01, (PX, PY, 0.155), "reflective", segments=20, bevel=0.0)
k.cyl("pad_inner", 0.34, 0.012, (PX, PY, 0.157), "concrete", segments=20, bevel=0.0)
k.box("pad_h_l", (0.05, 0.3, 0.01), (PX - 0.1, PY, 0.162), "reflective", bevel=0.0)
k.box("pad_h_r", (0.05, 0.3, 0.01), (PX + 0.1, PY, 0.162), "reflective", bevel=0.0)
k.box("pad_h_m", (0.2, 0.05, 0.01), (PX, PY, 0.162), "reflective", bevel=0.0)
for i, (dx, dy) in enumerate(((-0.47, -0.47), (0.47, -0.47), (-0.47, 0.47), (0.47, 0.47))):
    k.box(f"pad_light_{i}", (0.05, 0.05, 0.04), (PX + dx, PY + dy, 0.17), "team_glow", bevel=0.0)
DZ = 0.26
k.box("drone_body", (0.2, 0.14, 0.07), (PX, PY, DZ), "team", bevel=0.02, group="Drone")
k.dome("drone_cam", 0.04, (PX + 0.08, PY, DZ - 0.07), "metal", segments=8, rings=2, group="Drone")
for i, (dx, dy) in enumerate(((0.15, 0.15), (0.15, -0.15), (-0.15, 0.15), (-0.15, -0.15))):
    k.box(f"drone_arm_{i}", (abs(dx) * 1.3, 0.03, 0.025), (PX + dx / 2, PY + dy / 2, DZ + 0.01), "metal", bevel=0.0, rot=(0, 0, 45 if dx * dy > 0 else -45), group="Drone")
    k.cyl(f"drone_rotor_{i}", 0.09, 0.012, (PX + dx, PY + dy, DZ + 0.04), "metal_light", segments=10, bevel=0.0, group="Drone")
    k.cyl(f"drone_hub_{i}", 0.025, 0.04, (PX + dx, PY + dy, DZ + 0.03), "metal", segments=6, bevel=0.0, group="Drone")
k.box("drone_skid_l", (0.18, 0.02, 0.02), (PX, PY + 0.06, DZ - 0.07), "metal", bevel=0.0, group="Drone")
k.box("drone_skid_r", (0.18, 0.02, 0.02), (PX, PY - 0.06, DZ - 0.07), "metal", bevel=0.0, group="Drone")
k.pivot("Drone", (PX, PY, DZ))

# Cheminées au fond à droite : l'élément qui dépasse, bagué aux couleurs de l'équipe
for i, (x, y, h, r) in enumerate(((1.35, 1.5, 2.95, 0.13), (1.7, 1.15, 2.3, 0.1))):
    k.cyl(f"stack_{i}", r, h, (x, y, 0.05 + h / 2), "concrete", top=r * 0.85, segments=10, bevel=0.01)
    k.cyl(f"stack_band_{i}", r * 0.9, 0.16, (x, y, 0.05 + h - 0.25), "team", segments=10, bevel=0.008)
    k.cyl(f"stack_lip_{i}", r * 0.95, 0.05, (x, y, 0.05 + h), "metal", segments=10, bevel=0.006)
k.box("stack_base", (0.6, 0.6, 0.16), (1.5, 1.35, 0.13), "concrete_dark", bevel=0.015)

# Améliorations (FactoryModel.cs les montre quand le propriétaire les a achetées) -----------------------

# Neutre, blindage réactif : palettes de briques de blindage, coin avant gauche.
for i, (x, y) in enumerate(((-1.62, -1.62), (-1.3, -1.62))):
    k.box(f"era_pallet_{i}", (0.28, 0.28, 0.05), (x, y, 0.08), "wood_light", bevel=0.008, group="upg_neutral")
    for j in range(4):
        dx, dy = (j % 2 - 0.5) * 0.13, (j // 2 - 0.5) * 0.13
        k.box(f"era_tile_{i}_{j}", (0.12, 0.12, 0.14), (x + dx, y + dy, 0.18), "olive_dark", bevel=0.012, group="upg_neutral")

# Vertueuse, motorisation électrique : conteneur de batteries et deux bornes de recharge au bord du parvis.
k.box("battery", (0.6, 0.32, 0.32), (-1.55, -1.18, 0.21), "paint_white", bevel=0.015, group="upg_virtuous")
k.box("battery_band", (0.61, 0.33, 0.06), (-1.55, -1.18, 0.3), "team", bevel=0.0, group="upg_virtuous")
for i, y in enumerate((-1.62, -1.2)):
    k.box(f"charger_{i}", (0.1, 0.12, 0.3), (-1.05, y, 0.2), "paint_white", bevel=0.012, group="upg_virtuous")
    k.box(f"charger_screen_{i}", (0.02, 0.08, 0.06), (-0.995, y, 0.27), "lamp", bevel=0.0, group="upg_virtuous")
    k.beam(f"charger_cable_{i}", (-1.25, -1.18, 0.1), (-1.05, y, 0.08), 0.03, "rubber", bevel=0.0, group="upg_virtuous")

# Prédatrice, calibrage optimisé : banc d'essai, une caisse de blindé sur rouleaux, ordinateur qui « calibre »,
# pot d'échappement d'où sort la fumée noire (FactoryModel.cs).
BX, BY = 0.15, -1.5
for dx in (-0.15, 0.15):
    k.cyl(f"dyno_roller_{dx}", 0.05, 0.4, (BX + dx, BY, 0.1), "rubber", rot=(90, 0, 0), segments=8, bevel=0.0, group="upg_predatory")
k.box("dyno_frame", (0.5, 0.5, 0.04), (BX, BY, 0.07), "metal", bevel=0.008, group="upg_predatory")
k.box("dyno_hull", (0.48, 0.3, 0.14), (BX, BY, 0.23), "olive", bevel=0.02, taper=(0.85, 1.0), group="upg_predatory")
k.cyl("dyno_exhaust", 0.03, 0.28, (BX - 0.2, BY + 0.12, 0.36), "metal", segments=6, bevel=0.0, group="upg_predatory")
k.box("laptop_cart", (0.16, 0.12, 0.24), (BX + 0.38, BY - 0.12, 0.17), "metal_light", bevel=0.01, group="upg_predatory")
k.box("laptop_screen", (0.12, 0.02, 0.09), (BX + 0.38, BY - 0.1, 0.34), "lamp", bevel=0.0, rot=(-15, 0, 0), group="upg_predatory")
k.box("soot_patch", (0.5, 0.4, 0.008), (BX - 0.15, BY + 0.25, 0.066), "soot", bevel=0.0, group="upg_predatory")

k.build(hide=("Beacon", "upg_"))
