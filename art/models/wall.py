"""Mur (1x1) : un tronçon de mur en béton préfabriqué de 2025, du genre des murs en T des bases militaires.

Un poteau central plus haut, coiffé d'un chapeau et d'un bandeau d'équipe, et quatre bras (ArmXp, ArmXn, ArmYp, ArmYn), un
par côté de la case : chacun est une demi-dalle de béton jusqu'au bord de la case, avec sa semelle, une couvertine et un
rouleau de barbelé. Le jeu n'affiche que les bras tournés vers un autre mur ou une porte du même joueur
(WallModel.cs) : une ligne se lit comme un mur continu, un coin comme un coin, un bout comme un bout.
Trait de silhouette vu de dessus : la ligne grise continue, rythmée par les poteaux et leur bandeau d'équipe.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("wall")

H = 0.82  # hauteur des dalles
T = 0.26  # épaisseur des dalles

k.box("footing", (0.42, 0.42, 0.08), (0, 0, 0.04), "concrete_dark", bevel=0.015)
PH = H + 0.3  # le poteau dépasse des dalles : son bandeau d'équipe reste visible
k.box("post", (0.34, 0.34, PH), (0, 0, PH / 2 + 0.04), "concrete", bevel=0.02, taper=(0.9, 0.9))
k.box("post_cap", (0.36, 0.36, 0.06), (0, 0, PH + 0.07), "concrete_dark", bevel=0.015)
k.box("post_band", (0.33, 0.33, 0.1), (0, 0, H + 0.2), "team", bevel=0.005)

ARMS = {"ArmXp": (1, 0), "ArmXn": (-1, 0), "ArmYp": (0, 1), "ArmYn": (0, -1)}
for group, (dx, dy) in ARMS.items():
    along_x = dx != 0
    # De la face du poteau (0.17) au bord de la case (0.5).
    length = 0.5 - 0.15
    mid = 0.15 + length / 2
    cx, cy = dx * mid, dy * mid
    size = (length, T, H) if along_x else (T, length, H)
    k.box(f"{group}_slab", size, (cx, cy, H / 2 + 0.06), "concrete", bevel=0.012, group=group,
          taper=(1.0, 0.82) if along_x else (0.82, 1.0))
    foot = (length, T + 0.16, 0.1) if along_x else (T + 0.16, length, 0.1)
    k.box(f"{group}_foot", foot, (cx, cy, 0.05), "concrete_dark", bevel=0.012, group=group)
    cope = (length, T * 0.75, 0.05) if along_x else (T * 0.75, length, 0.05)
    k.box(f"{group}_cope", cope, (cx, cy, H + 0.085), "concrete_dark", bevel=0.01, group=group)
    # Joint vertical marqué à mi-longueur : les dalles se lisent une à une.
    joint = (0.012, T + 0.01, H * 0.9) if along_x else (T + 0.01, 0.012, H * 0.9)
    k.box(f"{group}_joint", joint, (cx, cy, H / 2 + 0.06), "asphalt", bevel=0.0, group=group)
    # Barbelé : un rouleau couché sur la couvertine.
    rot = (0, 90, 0) if along_x else (90, 0, 0)
    k.cyl(f"{group}_wire", 0.05, length, (cx, cy, H + 0.15), "steel_edge", segments=6, bevel=0.0, rot=rot, group=group)

k.build()
