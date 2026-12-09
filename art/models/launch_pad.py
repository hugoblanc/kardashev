"""Pas de tir (3x3) : le pas de tir réutilisable de l'âge 2, qui change les Matériaux avancés en Masse orbitale.

Trait distinctif vu de dessus : une fusée trapue sur pieds d'atterrissage, jupe noircie par ses retours (pas la fusée fine du Centre spatial dans sa tour) posée sur une
table de lancement ronde à couronne d'équipe, au-dessus d'un déflecteur de flammes noirci ; à côté, une tour de
service en treillis coiffée d'équipe, dont les deux bras « baguettes » enserrent la fusée ; derrière, les réservoirs
d'ergols couchés. Les bras pivotent d'un bloc pour s'écarter de la fusée pendant une production (groupe Arms) et la vapeur monte du déflecteur en
marche (LaunchPadModel.cs).
Axes : +X à droite de l'écran, +Y vers le fond (la caméra de jeu regarde depuis -Y), Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("launch_pad")
G = 0.06
PX, PY = 0.15, -0.05

k.box("ground", (2.9, 2.9, G), (0, 0, G / 2), "concrete", bevel=0.012)

# Déflecteur de flammes sous la table, chemin noirci vers l'avant
k.box("deck", (1.5, 1.5, 0.08), (PX, PY, G + 0.04), "concrete_dark", bevel=0.015)
k.box("trench", (0.6, 1.0, 0.03), (PX, PY - 0.55, G + 0.095), "soot", bevel=0.0)
k.hull("deflector", [(-0.3, -0.25, 0), (0.3, -0.25, 0), (-0.3, 0.25, 0), (0.3, 0.25, 0), (-0.3, -0.25, 0.08), (0.3, -0.25, 0.08),
                     (-0.3, 0.25, 0.28), (0.3, 0.25, 0.28)], (PX, PY, G + 0.08), "steel_edge", bevel=0.01)

# Table de lancement : six pieds nacrés, anneau à couronne d'équipe, bandeau lumineux
TZ = G + 0.72
for i in range(6):
    a = math.radians(30 + i * 60)
    x, y = PX + math.cos(a) * 0.52, PY + math.sin(a) * 0.52
    k.beam(f"table_leg_{i}", (x, y, G + 0.08), (x * 0.92 + PX * 0.08, y * 0.92 + PY * 0.08, TZ - 0.08), (0.12, 0.1), "pearl")
k.tube("table", 0.6, 0.27, 0.16, (PX, PY, TZ), "pearl", segments=18)
k.tube("table_crown", 0.61, 0.4, 0.04, (PX, PY, TZ + 0.1), "team", segments=18)
k.tube("table_glow", 0.605, 0.58, 0.025, (PX, PY, TZ - 0.04), "team_glow", segments=18, bevel=0.0)

# Fusée réutilisable nacrée : fût, bande d'équipe, coiffe, ailerons-grilles, pieds d'atterrissage
RB = TZ + 0.12
R = 0.21
k.lathe("rocket", [(R, 0.0), (R, 1.35), (R * 0.92, 1.55), (R * 0.6, 1.72), (0.0, 1.82)], (PX, PY, RB), "pearl", segments=14)
k.lathe("rocket_band", [(R + 0.01, 0.0), (R + 0.01, 0.22)], (PX, PY, RB + 0.95), "team", segments=14, cap_bottom=False, cap_top=False)
k.lathe("rocket_interstage", [(R + 0.008, 0.0), (R + 0.008, 0.12)], (PX, PY, RB + 1.22), "metal", segments=14, cap_bottom=False, cap_top=False)
k.lathe("rocket_skirt", [(R + 0.01, 0.0), (R + 0.01, 0.16)], (PX, PY, RB), "soot", segments=14, cap_bottom=False, cap_top=False)
for i in range(4):
    a = math.radians(45 + i * 90)
    k.box(f"grid_fin_{i}", (0.14, 0.03, 0.12), (PX + math.cos(a) * (R + 0.06), PY + math.sin(a) * (R + 0.06), RB + 1.3), "metal",
          bevel=0.006, rot=(0, 0, math.degrees(a)))
    fx, fy = PX + math.cos(a) * (R + 0.13), PY + math.sin(a) * (R + 0.13)
    k.beam(f"leg_{i}", (PX + math.cos(a) * R, PY + math.sin(a) * R, RB + 0.35), (fx, fy, RB + 0.0), 0.04, "metal")
    k.box(f"leg_foot_{i}", (0.08, 0.08, 0.025), (fx, fy, RB + 0.012), "metal", bevel=0.0)
print(f"[art] sommet fusée : {RB + 1.82:.3f}")

# Tour de service en treillis, coiffe d'équipe, bras « baguettes » (groupe Arms)
WX, WY, WS = -0.95, 0.2, 0.32
TOP = G + 2.45
for sx in (-1, 1):
    for sy in (-1, 1):
        k.beam(f"tower_post_{sx}_{sy}", (WX + sx * WS / 2, WY + sy * WS / 2, G), (WX + sx * WS / 2, WY + sy * WS / 2, TOP), 0.05, "metal_light")
for lvl in range(5):
    z0, z1 = G + lvl * 0.48, G + (lvl + 1) * 0.48
    for side, (ax, ay, bx, by) in enumerate(((-1, -1, 1, -1), (1, -1, 1, 1))):
        k.beam(f"tower_brace_{lvl}_{side}", (WX + ax * WS / 2, WY + ay * WS / 2, z0), (WX + bx * WS / 2, WY + by * WS / 2, z1), 0.025, "metal")
k.box("tower_cap", (0.44, 0.44, 0.12), (WX, WY, TOP + 0.06), "team", bevel=0.015)
k.cyl("tower_mast", 0.02, 0.3, (WX, WY, TOP + 0.27), "steel_edge", segments=6, bevel=0.0)
k.sphere("tower_light", 0.05, (WX, WY, TOP + 0.44), "team_glow", segments=6, rings=4)
k.box("tower_flag", (0.03, 0.26, 0.17), (WX, WY + 0.14, TOP + 0.3), "team", bevel=0.006)
AZ = RB + 1.15
k.box("arm_carriage", (0.4, 0.4, 0.16), (WX, WY, AZ), "metal", bevel=0.015, group="Arms")
dx, dy = PX - WX, PY - WY
dist = math.hypot(dx, dy)
ux, uy = dx / dist, dy / dist
nx, ny = -uy, ux
for s in (-1, 1):
    end = (PX + nx * s * (R + 0.05) - ux * 0.05, PY + ny * s * (R + 0.05) - uy * 0.05, AZ)
    k.beam(f"arm_{s}", (WX + nx * s * 0.14, WY + ny * s * 0.14, AZ), end, (0.08, 0.1), "pearl", group="Arms")
    k.box(f"arm_pad_{s}", (0.08, 0.08, 0.12), end, "team", bevel=0.01, group="Arms")
k.pivot("Arms", (WX, WY, AZ))

# Réservoirs d'ergols couchés derrière à droite, conduite vers la table
for i, y in enumerate((0.88, 1.22)):
    k.cyl(f"tank_{i}", 0.15, 0.95, (0.95, y, G + 0.21), "pearl", segments=12, bevel=0.01, rot=(0, 90, 0))
    k.cyl(f"tank_band_{i}", 0.155, 0.08, (0.95, y, G + 0.21), "team", segments=12, bevel=0.0, rot=(0, 90, 0))
    for x in (0.6, 1.3):
        k.box(f"tank_saddle_{i}_{x}", (0.08, 0.26, 0.1), (x, y, G + 0.05), "metal", bevel=0.006)
k.beam("feed_pipe", (0.6, 0.88, G + 0.1), (PX + 0.4, PY + 0.4, G + 0.1), 0.06, "metal_light")

# Château d'eau du déluge (le bruit et la chaleur du décollage), derrière à gauche
k.cyl("water_tower_leg", 0.05, 0.6, (-1.15, 1.15, G + 0.3), "metal", segments=6, bevel=0.0)
k.lathe("water_tower", [(0.08, 0.0), (0.22, 0.1), (0.22, 0.32), (0.0, 0.4)], (-1.15, 1.15, G + 0.55), "paint_white", segments=12)

# Améliorations (LaunchPadModel.cs les montre quand le propriétaire les a achetées) -------------------------

# Neutre, premiers étages récupérés : un premier étage posé sur sa zone d'atterrissage, devant à droite.
LX, LY = 1.02, -1.0
k.cyl("upg_n_zone", 0.36, 0.02, (LX, LY, G + 0.01), "concrete_dark", segments=16, bevel=0.0, group="upg_neutral")
k.box("upg_n_x1", (0.5, 0.06, 0.01), (LX, LY, G + 0.025), "paint_white", bevel=0.0, rot=(0, 0, 45), group="upg_neutral")
k.box("upg_n_x2", (0.5, 0.06, 0.01), (LX, LY, G + 0.025), "paint_white", bevel=0.0, rot=(0, 0, -45), group="upg_neutral")
k.cyl("upg_n_booster", 0.13, 0.75, (LX, LY, G + 0.48), "steel_edge", segments=12, bevel=0.01, group="upg_neutral")
k.cyl("upg_n_soot", 0.135, 0.22, (LX, LY, G + 0.22), "soot", segments=12, bevel=0.0, group="upg_neutral")
for i in range(4):
    a = math.radians(45 + i * 90)
    k.beam(f"upg_n_leg_{i}", (LX + math.cos(a) * 0.12, LY + math.sin(a) * 0.12, G + 0.35),
           (LX + math.cos(a) * 0.26, LY + math.sin(a) * 0.26, G + 0.03), 0.035, "metal", group="upg_neutral")

# Vertueuse, ergols de synthèse : panneaux solaires et un électrolyseur cerclé de vert, devant à gauche.
for i in range(2):
    k.box(f"upg_v_panel_{i}", (0.5, 0.26, 0.025), (-1.0, -0.8 - i * 0.34, G + 0.18), "solar", bevel=0.006, rot=(25, 0, 0),
          group="upg_virtuous")
    k.beam(f"upg_v_stand_{i}", (-1.0, -0.8 - i * 0.34, G), (-1.0, -0.8 - i * 0.34, G + 0.16), 0.04, "metal_light", group="upg_virtuous")
k.cyl("upg_v_tank", 0.12, 0.4, (-0.5, -1.2, G + 0.2), "pearl", segments=10, bevel=0.01, group="upg_virtuous")
k.cyl("upg_v_band", 0.125, 0.06, (-0.5, -1.2, G + 0.3), "crop_green", segments=10, bevel=0.0, group="upg_virtuous")

# Prédatrice, cadence infernale : la fusée suivante déjà couchée sur son transporteur, le long du bord droit.
k.box("upg_p_trailer", (0.3, 1.1, 0.08), (1.25, 0.05, G + 0.1), "metal", bevel=0.01, group="upg_predatory")
for y in (-0.4, 0.05, 0.5):
    for s in (-1, 1):
        k.cyl(f"upg_p_wheel_{y}_{s}", 0.06, 0.05, (1.25 + s * 0.16, y, G + 0.06), "rubber", segments=8, bevel=0.0,
              rot=(0, 90, 0), group="upg_predatory")
k.cyl("upg_p_rocket", 0.13, 1.05, (1.25, 0.05, G + 0.27), "steel_edge", segments=12, bevel=0.01, rot=(90, 0, 0), group="upg_predatory")
k.cyl("upg_p_band", 0.135, 0.12, (1.25, -0.25, G + 0.27), "team", segments=12, bevel=0.0, rot=(90, 0, 0), group="upg_predatory")
k.cyl("upg_p_beacon", 0.04, 0.06, (1.25, 0.6, G + 0.17), "beacon", segments=8, bevel=0.0, group="upg_predatory")

k.build(hide=("upg_",))
