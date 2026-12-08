"""Substrat de calcul (3x3) : des couches de calcul empilées, refroidies par de grands radiateurs.

Trait distinctif vu de dessus : un X de quatre radiateurs en ailettes qui partent d'une pyramide à gradins ; entre
chaque gradin, une fente qui luit en vert (le Calcul), et le gradin du sommet aux couleurs de l'équipe.
Les fentes (matériau data_glow) scintillent quand le Substrat calcule (ComputeSubstrateModel.cs).
Axes : +X à droite de l'écran, +Y vers le fond, Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("compute_substrate")

# Dalle anodisée, liseré d'équipe
k.box("base", (2.7, 2.7, 0.18), (0, 0, 0.09), "anodized", bevel=0.03)
k.box("base_band", (2.76, 2.76, 0.06), (0, 0, 0.2), "team", bevel=0.015)
k.box("base_top", (2.6, 2.6, 0.04), (0, 0, 0.25), "ceramic", bevel=0.01)

# Pyramide à gradins : couches de céramique séparées par des fentes lumineuses
z = 0.27
for i, (side, h) in enumerate([(1.5, 0.34), (1.28, 0.3), (1.06, 0.28), (0.82, 0.26)]):
    mat = "team" if i == 3 else "ceramic"
    k.box(f"layer_{i}", (side, side, h), (0, 0, z + h / 2), mat, bevel=0.025)
    z += h
    if i < 3:
        k.box(f"seam_{i}", (side - 0.1, side - 0.1, 0.07), (0, 0, z + 0.035), "data_glow", bevel=0.0)
        z += 0.07
TOP = z
k.box("crown", (0.42, 0.42, 0.12), (0, 0, TOP + 0.06), "anodized", bevel=0.02)
k.cyl("antenna", 0.03, 0.55, (0, 0, TOP + 0.38), "steel_edge", segments=6, bevel=0.0)
k.sphere("antenna_light", 0.06, (0, 0, TOP + 0.68), "team_glow", segments=6, rings=4)

# Quatre radiateurs en X : bras anodisé, ailette fine, bord lumineux
for i, (dx, dy) in enumerate([(1, 1), (1, -1), (-1, 1), (-1, -1)]):
    a = 45 if dx * dy > 0 else -45
    cx, cy = dx * 0.88, dy * 0.88
    k.box(f"rad_arm_{i}", (0.95, 0.1, 0.1), (cx, cy, 0.42), "anodized", bevel=0.01, rot=(0, 0, a))
    k.box(f"rad_fin_{i}", (0.85, 0.04, 0.75), (cx * 1.05, cy * 1.05, 0.9), "steel_edge", bevel=0.01, rot=(0, 0, a))
    k.box(f"rad_edge_{i}", (0.85, 0.06, 0.05), (cx * 1.05, cy * 1.05, 1.29), "team_glow", bevel=0.0, rot=(0, 0, a))

# Améliorations (ComputeSubstrateModel.cs les montre quand le propriétaire les a achetées) -----------------------

# Neutre, radiateurs à gouttelettes : des filets de gouttes qui tombent des ailettes avant.
for i, (dx, dy) in enumerate([(1, -1), (-1, -1)]):
    for j in range(4):
        t = 0.15 + j * 0.22
        k.sphere(f"upg_n_drop_{i}_{j}", 0.045, (dx * (0.6 + t * 0.6), dy * (0.6 + t * 0.6), 1.2 - j * 0.22), "ice",
                 segments=6, rings=4, group="upg_neutral")

# Vertueuse, esprits citoyens : un petit jardin rond au pied de la pyramide, devant à droite.
k.cyl("upg_v_garden", 0.3, 0.05, (0.5, -1.05, 0.3), "ceramic", segments=10, bevel=0.0, group="upg_virtuous")
for i, (x, y, r) in enumerate([(0.42, -1.05, 0.14), (0.6, -1.0, 0.11), (0.52, -1.17, 0.09)]):
    k.sphere(f"upg_v_tree_{i}", r, (x, y, 0.33 + r), "leaves_light", segments=6, rings=4, group="upg_virtuous")

# Prédatrice, copies servantes : des baies de serveurs entassées sur la dalle, devant à gauche, voyants orange.
for i in range(3):
    x = -0.6 + i * 0.28
    k.box(f"upg_p_rack_{i}", (0.24, 0.2, 0.42), (x, -1.08, 0.48), "metal_light", bevel=0.015, group="upg_predatory")
    k.box(f"upg_p_led_{i}", (0.18, 0.02, 0.05), (x, -1.19, 0.58), "beacon", bevel=0.0, group="upg_predatory")

k.build(hide=("upg_",))
