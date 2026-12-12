"""Centre de données (3x3) : le centre de calcul de l'âge 2, refroidi à l'eau, qui produit le Calcul.

Trait distinctif vu de dessus : une tour de serveurs en gradins (trois modules nacrés empilés en retrait, terrasses
végétalisées), striée de rangées de voyants verts (le Calcul), coiffée d'une antenne ; à droite une salle des machines
au toit d'équipe portant trois gros ventilateurs ; devant à gauche un bassin de refroidissement.
Les voyants clignotent et les ventilateurs (groupes Fan0..2) tournent quand elle travaille (DataCenterModel.cs).
Axes : +X à droite de l'écran, +Y vers le fond (la caméra de jeu regarde depuis -Y), Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("datacenter")
G = 0.06

k.box("ground", (2.9, 2.9, G), (0, 0, G / 2), "concrete", bevel=0.012)

# Tour en gradins : chaque module recule vers le fond ; terrasses vertes, toit d'équipe au sommet
TX = -0.42
STEPS = [(1.5, 1.1, 0.55, 0.55), (1.2, 0.86, 0.5, 0.66), (0.86, 0.62, 0.48, 0.76)]
z = G
for i, (w, d, h, y) in enumerate(STEPS):
    k.box(f"tower_{i}", (w, d, h), (TX, y, z + h / 2), "pearl", bevel=0.02)
    k.box(f"tower_band_{i}", (w + 0.02, d + 0.02, 0.04), (TX, y, z + h - 0.05), "team", bevel=0.006)
    front = y - d / 2
    for r in range(3):
        rz = z + 0.1 + r * 0.12
        k.box(f"rack_{i}_{r}", (w - 0.2, 0.03, 0.06), (TX, front - 0.01, rz), "glass", bevel=0.0)
        k.box(f"light_{i}_{r}", (w - 0.3, 0.035, 0.025), (TX, front - 0.015, rz), "data_glow", bevel=0.0)
        k.box(f"side_light_{i}_{r}", (0.035, d - 0.3, 0.025), (TX + w / 2 + 0.005, y, rz), "data_glow", bevel=0.0)
    z += h
    if i < 2:
        nw, nd, _, ny = STEPS[i + 1]
        k.box(f"terrace_{i}", (w - 0.08, d - 0.08, 0.03), (TX, y, z + 0.015), "leaves", bevel=0.008)
TOP = z
k.box("roof", (0.9, 0.66, 0.05), (TX, 0.76, TOP + 0.025), "team", bevel=0.012)
k.cyl("antenna", 0.025, 0.7, (TX + 0.25, 0.86, TOP + 0.4), "steel_edge", segments=6, bevel=0.0)
k.sphere("antenna_light", 0.05, (TX + 0.25, 0.86, TOP + 0.77), "team_glow", segments=6, rings=4)
k.box("antenna_flag", (0.03, 0.26, 0.17), (TX + 0.25, 0.99, TOP + 0.62), "team", bevel=0.006)
print(f"[art] sommet : {TOP + 0.8:.3f}")

# Salle des machines à droite : toit d'équipe, trois ventilateurs de refroidissement
AX, AY = 0.9, 0.35
k.box("hall", (0.95, 1.7, 0.42), (AX, AY, G + 0.21), "pearl", bevel=0.02)
k.box("hall_roof", (1.0, 1.75, 0.05), (AX, AY, G + 0.445), "team", bevel=0.012)
k.box("hall_glow", (0.96, 0.025, 0.025), (AX, AY - 0.86, G + 0.33), "team_glow", bevel=0.0)
for i in range(3):
    fy = AY - 0.52 + i * 0.52
    k.tube(f"fan_shroud_{i}", 0.22, 0.18, 0.12, (AX, fy, G + 0.53), "metal_light", segments=14)
    k.cyl(f"fan_floor_{i}", 0.19, 0.02, (AX, fy, G + 0.48), "metal", segments=12, bevel=0.0)
    k.cyl(f"fan_hub_{i}", 0.05, 0.06, (AX, fy, G + 0.53), "steel_edge", segments=8, bevel=0.0, group=f"Fan{i}")
    for b in range(3):
        a = 120 * b
        k.box(f"fan_blade_{i}_{b}", (0.15, 0.05, 0.015), (AX + 0.09 * math.cos(math.radians(a)), fy + 0.09 * math.sin(math.radians(a)), G + 0.53),
              "metal", bevel=0.0, rot=(18, 0, a), group=f"Fan{i}")
    k.pivot(f"Fan{i}", (AX, fy, G + 0.53))

# Bassin de refroidissement devant à gauche, conduite vers la tour
BX, BY = -0.75, -0.9
k.box("basin_rim", (1.22, 0.86, 0.12), (BX, BY, G + 0.06), "pearl", bevel=0.015)
k.box("basin_water", (1.1, 0.74, 0.02), (BX, BY, G + 0.115), "water", bevel=0.0)
k.beam("basin_pipe", (BX + 0.4, BY + 0.43, G + 0.1), (BX + 0.4, 0.0, G + 0.1), 0.08, "metal_light")
k.beam("basin_pipe_2", (BX - 0.3, BY + 0.43, G + 0.1), (BX - 0.3, 0.0, G + 0.1), 0.08, "metal_light")

# Hall d'accueil vitré devant à droite
LX, LY = 0.78, -0.98
k.box("lobby", (0.62, 0.44, 0.3), (LX, LY, G + 0.15), "glass", bevel=0.012)
k.box("lobby_roof", (0.72, 0.54, 0.05), (LX, LY, G + 0.325), "paint_white", bevel=0.012)
k.box("lobby_band", (0.6, 0.02, 0.025), (LX, LY - 0.275, G + 0.32), "team_glow", bevel=0.0)

# Améliorations (DataCenterModel.cs les montre quand le propriétaire les a achetées) -------------------------

# Neutre, puces neuromorphiques : un dôme « cerveau » nacré cerclé de vert sur la terrasse du milieu.
k.dome("upg_n_dome", 0.18, (TX - 0.48, 0.56, G + 1.05), "pearl", segments=12, rings=3, group="upg_neutral")
k.torus("upg_n_ring", 0.17, 0.025, (TX - 0.48, 0.56, G + 1.09), "data_glow", segments=14, sides=4, group="upg_neutral")
k.torus("upg_n_ring_2", 0.11, 0.02, (TX - 0.48, 0.56, G + 1.18), "data_glow", segments=12, sides=4, group="upg_neutral")

# Vertueuse, calcul réversible : une ombrière solaire sur le bassin, qui ne chauffe plus.
for i in range(3):
    k.box(f"upg_v_panel_{i}", (0.36, 0.7, 0.03), (BX - 0.38 + i * 0.38, BY, G + 0.48), "solar", bevel=0.008,
          rot=(0, 12, 0), group="upg_virtuous")
for x in (BX - 0.5, BX + 0.5):
    for y in (BY - 0.3, BY + 0.3):
        k.beam(f"upg_v_post_{x:.2f}_{y:.2f}", (x, y, G + 0.12), (x, y, G + 0.46), 0.035, "metal_light", group="upg_virtuous")

# Prédatrice, collecte massive de données : un mât hérissé de caméras et de paraboles d'écoute, entre bassin et hall.
MX, MY = 0.12, -0.72
k.cyl("upg_p_mast", 0.04, 1.3, (MX, MY, G + 0.65), "metal", segments=6, bevel=0.0, group="upg_predatory")
for i, (h, a) in enumerate(((0.75, 0), (0.95, 120), (1.15, 240))):
    x, y = MX + 0.12 * math.cos(math.radians(a)), MY + 0.12 * math.sin(math.radians(a))
    k.dome(f"upg_p_dish_{i}", 0.13, (x, y, G + h), "paint_white", segments=10, rings=2, height=0.05, group="upg_predatory")
    k.box(f"upg_p_cam_{i}", (0.1, 0.06, 0.06), (MX, MY - 0.06, G + h - 0.12), "metal", bevel=0.008, group="upg_predatory")
k.sphere("upg_p_light", 0.05, (MX, MY, G + 1.33), "beacon", segments=6, rings=4, group="upg_predatory")

k.build(hide=("upg_",))
