"""Digue (2x2) : un mur anti-crue en béton sur une levée de terre engazonnée, l'eau haute derrière.

Chaperon du mur et toit de la station de pompage aux couleurs de l'équipe, drapeau d'équipe au bout du mur,
vanne levante au centre (roue orange), conduite de refoulement qui passe par-dessus le mur, sacs de sable devant.
Le côté sec est à l'avant (-Y), face à la caméra ; l'eau est derrière (+Y). Animé en C# (DikeModel.cs).
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402
from palette import MATERIALS  # noqa: E402

# Toile de jute des sacs de sable : beige terne, propre à ce modèle.
MATERIALS.setdefault("sandbag", ((0.74, 0.66, 0.48), 0.95, 0.0, 0.0))

k = Kit("dike")

# Sol : tablier côté sec, eau haute côté crue ------------------------------------------------------------
k.box("apron", (1.9, 1.0, 0.05), (0, -0.45, 0.025), "concrete_dark", bevel=0.012)
k.box("water", (1.9, 0.62, 0.16), (0, 0.64, 0.08), "water", bevel=0.0)
k.box("water_lip", (1.9, 0.06, 0.2), (0, 0.92, 0.1), "rock_dark", bevel=0.01)

# Levée de terre : talus engazonné côté sec, enrochement côté eau -------------------------------------------
WY, CREST = 0.2, 0.26
k.extrude("levee", [(-0.42, 0.0), (0.34, 0.0), (0.16, CREST), (-0.2, CREST)], 1.9, (0, WY, 0), "leaves_light",
          bevel=0.0, rot=(0, 0, 90))
for i in range(9):
    x = -0.84 + i * 0.21
    k.blob(f"riprap_{i}", 0.09, (x, WY + 0.27 + (i % 2) * 0.05, 0.17), "rock_dark", jitter=0.25,
           scale=(1.2, 0.9, 0.6), seed=i)

# Mur en béton, contreforts et chaperon d'équipe ---------------------------------------------------------
WALL_H = 0.42
WALL_TOP = CREST + WALL_H
k.box("wall", (1.9, 0.16, WALL_H), (0, WY, CREST + WALL_H / 2), "concrete", bevel=0.012)
k.box("cap", (1.94, 0.24, 0.07), (0, WY, WALL_TOP + 0.035), "team", bevel=0.012)
for x in (-0.78, -0.48, 0.48, 0.78):
    k.box(f"buttress_{x}", (0.1, 0.12, WALL_H - 0.04), (x, WY - 0.13, CREST + (WALL_H - 0.04) / 2), "concrete_dark",
          bevel=0.01, taper=(1.0, 0.4))
# Échelle de crue peinte sur le mur
for i in range(4):
    k.box(f"gauge_{i}", (0.05, 0.02, 0.07), (-0.63, WY - 0.085, CREST + 0.06 + i * 0.09),
          "safety_orange" if i % 2 == 0 else "paint_white", bevel=0.0)

# Vanne levante au centre : deux piles, tablier en acier, passerelle, roue de manœuvre --------------------
for side in (-1, 1):
    k.box(f"pier_{side}", (0.14, 0.3, 0.86), (side * 0.22, WY, 0.43), "concrete", bevel=0.014)
k.box("gate", (0.3, 0.06, 0.5), (0, WY - 0.02, 0.33), "metal", bevel=0.01)
for i in range(3):
    k.box(f"gate_rib_{i}", (0.3, 0.075, 0.03), (0, WY - 0.03, 0.16 + i * 0.15), "metal_light", bevel=0.0)
k.box("gantry", (0.6, 0.3, 0.06), (0, WY, 0.89), "team", bevel=0.01)
k.box("gate_rod", (0.04, 0.04, 0.2), (0, WY, 0.99), "metal_light", bevel=0.0)
k.torus("wheel", 0.08, 0.018, (0, WY - 0.06, 1.1), "safety_orange", segments=14, sides=5, rot=(90, 0, 0))
k.box("wheel_hub", (0.05, 0.06, 0.05), (0, WY - 0.04, 1.1), "metal", bevel=0.0)
k.box("channel", (0.3, 0.42, 0.04), (0, -0.2, 0.06), "water", bevel=0.0)

# Station de pompage à droite, côté sec ----------------------------------------------------------------
HX, HY, HW, HD, HH = 0.58, -0.42, 0.56, 0.44, 0.46
k.box("pump_house", (HW, HD, HH), (HX, HY, 0.05 + HH / 2), "plaster", bevel=0.012)
k.hull("pump_roof", [(sx * (HW / 2 + 0.04), sy * (HD / 2 + 0.04), z) for sx in (-1, 1) for sy, z in ((-1, 0.0), (1, 0.12))]
       + [(sx * (HW / 2 + 0.04), sy * (HD / 2 + 0.04), z - 0.05) for sx in (-1, 1) for sy, z in ((-1, 0.0), (1, 0.12))],
       (HX, HY, 0.05 + HH + 0.04), "team", bevel=0.008)
k.box("pump_door", (0.16, 0.02, 0.28), (HX - 0.1, HY - HD / 2 - 0.006, 0.19), "metal_light", bevel=0.0)
k.box("pump_vent", (0.14, 0.02, 0.1), (HX + 0.14, HY - HD / 2 - 0.006, 0.36), "concrete_dark", bevel=0.0)
k.box("pump_lamp", (0.06, 0.04, 0.04), (HX - 0.1, HY - HD / 2 - 0.02, 0.38), "lamp", bevel=0.0)
# Conduite de refoulement : sort du toit, enjambe le mur et plonge dans l'eau
PX, PR = HX + 0.08, 0.045
k.cyl("pipe_up", PR, 0.42, (PX, HY + 0.1, 0.05 + HH + 0.15), "metal_light", segments=10, bevel=0.0)
k.beam("pipe_over", (PX, HY + 0.1, 0.05 + HH + 0.33), (PX, WY + 0.32, 0.05 + HH + 0.33), PR * 1.8, "metal_light",
       bevel=0.0)
k.cyl("pipe_down", PR, 0.42, (PX, WY + 0.32, 0.05 + HH + 0.14), "metal_light", segments=10, bevel=0.0)
for y in (HY + 0.1, WY + 0.32):
    k.cyl(f"pipe_elbow_{y}", PR * 1.35, 0.1, (PX, y, 0.05 + HH + 0.33), "metal", segments=10, bevel=0.0)
k.box("pipe_support", (0.06, 0.06, 0.2), (PX, WY, WALL_TOP + 0.13), "metal", bevel=0.0)

# Sacs de sable à gauche, en muret de trois rangs --------------------------------------------------------
for row, (n, z) in enumerate(((5, 0.09), (4, 0.17), (3, 0.25))):
    for i in range(n):
        x = -0.78 + (5 - n) * 0.055 + i * 0.11
        k.box(f"sandbag_{row}_{i}", (0.11, 0.17, 0.08), (x, -0.62, z), "sandbag", bevel=0.025)
for i in range(3):
    k.box(f"sandbag_loose_{i}", (0.11, 0.17, 0.08), (-0.25 + i * 0.12, -0.84, 0.09), "sandbag", bevel=0.025,
          rot=(0, 0, 90 if i == 1 else 0))

# Drapeau d'équipe au bout gauche du mur ---------------------------------------------------------------
FX = -0.88
k.cyl("flag_pole", 0.022, 0.75, (FX, WY - 0.02, WALL_TOP + 0.4), "metal_light", segments=8, bevel=0.0)
k.box("flag", (0.34, 0.025, 0.21), (FX + 0.18, WY - 0.02, WALL_TOP + 0.65), "team", bevel=0.005)

k.build()
