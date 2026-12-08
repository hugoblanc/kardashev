"""Chantier stellaire (4x4) : la cale où naissent les vaisseaux de guerre du système.

Trait distinctif vu de dessus : un U ouvert vers la droite, un haut quai de portique au fond et un quai bas devant,
coiffés d'équipe et reliés par un pont, et la baie entre eux. Un pont roulant (groupe Crane) court le long des
poutres quand le chantier produit ; on voit alors la coque en cours (groupe Keel) et les points de soudure (Sparks).
Tour d'équipe au coin arrière gauche.
Axes : +X à droite de l'écran (sortie des vaisseaux), +Y vers le fond, Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("stellar_yard")

# Quille de la station : dalle anodisée, liseré d'équipe sur le fond
k.box("keel_plate", (3.7, 3.3, 0.24), (0, 0, 0.12), "anodized", bevel=0.03)
k.box("bay_floor", (2.6, 1.7, 0.04), (0.45, 0, 0.26), "ceramic", bevel=0.01)
for i in range(4):
    k.box(f"bay_mark_{i}", (0.3, 1.5, 0.02), (-0.4 + i * 0.6, 0, 0.29), "anodized", bevel=0.0)

# Deux quais de portique : le quai du fond, haut, porte le rail du pont roulant ; le quai avant reste bas pour qu'on
# voie la coque dans la baie depuis la caméra de jeu. Toits d'équipe, feux de baie à l'embouchure.
GY = 1.3
for s, h in ((1, 1.7), (-1, 0.6)):
    z = 0.24 + h / 2
    k.box(f"girder_{s}", (3.6, 0.5, h), (0, s * GY, z), "ceramic", bevel=0.03)
    k.box(f"girder_roof_{s}", (3.5, 0.56, 0.1), (0, s * GY, z + h / 2 + 0.04), "team", bevel=0.02)
    k.box(f"girder_rail_{s}", (3.5, 0.08, 0.06), (0, s * (GY - 0.16), z + h / 2 + 0.12), "steel_edge", bevel=0.0)
    for i in range(4):
        k.box(f"girder_rib_{s}_{i}", (0.08, 0.04, h - 0.25), (-1.3 + i * 0.85, s * (GY - 0.265), z), "anodized", bevel=0.0)
    k.box(f"mouth_light_{s}", (0.14, 0.14, 0.3), (1.82, s * (GY - 0.12), z + h / 2 - 0.1), "team_glow", bevel=0.01)
GZ = 0.24 + 1.7

# Pont du fond, qui ferme le U
k.box("back_bridge", (0.6, 2.1, 1.0), (-1.55, 0, 0.74), "ceramic", bevel=0.03)
k.box("back_bridge_roof", (0.66, 2.1, 0.08), (-1.55, 0, 1.28), "team", bevel=0.015)
k.box("back_window", (0.03, 1.5, 0.16), (-1.24, 0, 0.98), "window_lit", bevel=0.0)

# Tour de contrôle et pavillon d'équipe, coin arrière gauche
TX, TY = -1.5, 1.35
k.cyl("tower", 0.24, 1.0, (TX, TY, 2.35), "anodized", top=0.16, segments=8, bevel=0.01)
k.box("tower_cab", (0.5, 0.42, 0.26), (TX, TY, 2.95), "ceramic", bevel=0.02)
k.box("tower_glass", (0.52, 0.44, 0.08), (TX, TY, 2.98), "glass", bevel=0.0)
k.cyl("tower_spike", 0.025, 0.6, (TX, TY, 3.35), "steel_edge", segments=6, bevel=0.0)
k.box("tower_flag", (0.03, 0.42, 0.26), (TX, TY - 0.22, 3.5), "team", bevel=0.006)

# Pont roulant : une travée qui enjambe la baie, chariot et bras de soudure
CX = 0.4
CZ = GZ + 0.3
k.box("crane_span", (0.24, 2.75, 0.16), (CX, 0, CZ), "steel_edge", bevel=0.015, group="Crane")
k.box("crane_leg", (0.12, 0.12, CZ - 1.0), (CX, -GY + 0.16, (CZ + 1.0) / 2), "steel_edge", bevel=0.01, group="Crane")
k.box("crane_trolley", (0.34, 0.38, 0.2), (CX, 0.15, CZ - 0.17), "anodized", bevel=0.015, group="Crane")
k.box("crane_arm", (0.07, 0.07, 0.55), (CX, 0.15, CZ - 0.52), "steel_edge", bevel=0.0, group="Crane")
k.box("crane_lamp", (0.12, 0.12, 0.06), (CX, 0.15, CZ - 0.82), "team_glow", bevel=0.01, group="Crane")
k.pivot("Crane", (CX, 0, CZ))

# Coque en cours : membrures et premières tôles, visibles pendant la production
for i in range(5):
    x = -0.55 + i * 0.4
    k.torus(f"keel_rib_{i}", 0.4, 0.04, (x, 0, 0.72), "mirror", segments=12, sides=4, rot=(0, 90, 0), group="Keel")
k.box("keel_spine", (1.9, 0.12, 0.1), (0.25, 0, 0.36), "anodized", bevel=0.01, group="Keel")
k.box("keel_plates", (1.4, 0.62, 0.05), (-0.15, 0, 1.1), "ceramic", bevel=0.01, group="Keel")
k.box("keel_bow", (0.3, 0.5, 0.4), (1.05, 0, 0.72), "ceramic", bevel=0.03, taper=(0.4, 0.6), rot=(0, 90, 0), group="Keel")
for i, (x, y, z) in enumerate([(0.15, 0.36, 0.85), (0.55, -0.37, 0.6), (-0.35, -0.38, 0.95)]):
    k.sphere(f"spark_{i}", 0.06, (x, y, z), "flux", segments=6, rings=4, group="Sparks")

# Améliorations (StellarYardModel.cs les montre quand le propriétaire les a achetées) ----------------------------

# Neutre, coques modulaires : des modules de coque empilés sur le quai avant, à gauche.
for i, (x, y, z) in enumerate([(-1.2, -1.3, 1.07), (-0.75, -1.3, 1.07), (-0.97, -1.3, 1.33)]):
    k.box(f"upg_n_module_{i}", (0.4, 0.4, 0.26), (x, y - 0.0, z), "ceramic", bevel=0.02, group="upg_neutral")
    k.box(f"upg_n_module_cap_{i}", (0.36, 0.36, 0.03), (x, y, z + 0.14), "safety_orange", bevel=0.0, group="upg_neutral")

# Vertueuse, équipages volontaires : un petit anneau d'habitat éclairé au-dessus du pont du fond.
k.beam("upg_v_strut", (-1.55, 0, 1.3), (-1.55, 0, 1.4), 0.08, "steel_edge", group="upg_virtuous")
k.torus("upg_v_habitat", 0.5, 0.09, (-1.55, 0, 1.86), "ceramic", segments=20, sides=6, rot=(0, 90, 0), group="upg_virtuous")
k.torus("upg_v_windows", 0.5, 0.05, (-1.48, 0, 1.86), "window_lit", segments=20, sides=4, rot=(0, 90, 0), group="upg_virtuous")

# Prédatrice, pilotes sous contrat : un panneau de recrutement criard et un feu orange sur la poutre avant.
k.box("upg_p_board", (1.0, 0.05, 0.42), (-0.4, GY - 0.27, 1.55), "safety_orange", bevel=0.01, group="upg_predatory")
k.box("upg_p_board_text", (0.8, 0.03, 0.08), (-0.4, GY - 0.3, 1.6), "paint_white", bevel=0.0, group="upg_predatory")
k.cyl("upg_p_beacon", 0.07, 0.12, (1.55, GY, GZ + 0.22), "beacon", segments=6, bevel=0.0, group="upg_predatory")

k.build(hide=("upg_", "Keel", "Sparks"))
