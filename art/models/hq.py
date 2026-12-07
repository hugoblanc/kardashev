"""Centre de gouvernement (4x4) : le cœur de la base.

Architecture institutionnelle contemporaine : un socle à emmarchement, un corps bas en verre rythmé de
lames de béton, un portique, et au centre une rotonde coiffée d'un dôme de verre nervuré (le trait du
bâtiment). Une tour de transmission dépasse à l'arrière (parabole qui tourne, balise qui clignote) et le
drapeau de l'équipe flotte sur le parvis. Animé en C# (HqModel.cs) sur les groupes nommés.
Avant du bâtiment : -Y (face à la caméra de jeu).
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("hq")

# Socle, parvis, emmarchement ------------------------------------------------------------------
k.box("plinth", (3.9, 3.9, 0.08), (0, 0, 0.04), "concrete_dark", bevel=0.02)
k.box("podium", (3.6, 2.85, 0.18), (0, 0.45, 0.17), "concrete", bevel=0.015)
k.box("step_1", (1.6, 0.3, 0.06), (0, -1.1, 0.11), "concrete", bevel=0.01)
k.box("step_2", (1.6, 0.2, 0.06), (0, -1.05, 0.17), "concrete", bevel=0.01)
k.box("forecourt", (3.7, 0.9, 0.015), (0, -1.45, 0.085), "concrete", bevel=0.005)

# Corps principal : verre, plancher intermédiaire, lames verticales en béton ---------------------
BODY_Y, BODY_D, BODY_W = 0.5, 2.1, 3.3
FLOOR, TOP = 0.26, 1.16
k.box("body", (BODY_W - 0.1, BODY_D - 0.1, TOP - FLOOR), (0, BODY_Y, (FLOOR + TOP) / 2), "glass", bevel=0.0)
k.box("slab", (BODY_W, BODY_D, 0.06), (0, BODY_Y, 0.7), "concrete", bevel=0.01)
front, side = BODY_Y - BODY_D / 2, BODY_W / 2
for i in range(17):
    x = -1.6 + i * 0.2
    k.box(f"fin_f{i}", (0.06, 0.1, TOP - FLOOR), (x, front + 0.02, (FLOOR + TOP) / 2), "concrete", bevel=0.008)
for i in range(10):
    y = front + 0.15 + i * 0.2
    for sx in (-1, 1):
        k.box(f"fin_s{i}_{sx}", (0.1, 0.06, TOP - FLOOR), (sx * (side - 0.02), y, (FLOOR + TOP) / 2), "concrete", bevel=0.008)
# Quelques bureaux éclairés derrière les lames, à l'étage
for x in (-1.3, -0.9, 0.7, 1.3):
    k.box(f"lit_{x}", (0.13, 0.01, 0.3), (x, front - 0.002, 0.93), "window_lit", bevel=0.0, group="lit")
k.box("cornice", (BODY_W + 0.15, BODY_D + 0.15, 0.1), (0, BODY_Y, TOP + 0.05), "concrete", bevel=0.015)
k.box("roof", (BODY_W - 0.05, BODY_D - 0.05, 0.03), (0, BODY_Y, TOP + 0.11), "team", bevel=0.0)
for sx in (-1, 1):
    k.box(f"skylight_{sx}", (0.26, 1.3, 0.05), (sx * 1.3, BODY_Y - 0.05, TOP + 0.13), "glass", bevel=0.01)
    k.box(f"skylight_frame_{sx}", (0.32, 1.36, 0.03), (sx * 1.3, BODY_Y - 0.05, TOP + 0.11), "metal_light", bevel=0.008)
for x, y in ((-1.25, 1.35), (-0.9, 1.35)):
    k.box(f"hvac_{x}", (0.26, 0.3, 0.14), (x, y, TOP + 0.19), "metal_light", bevel=0.015)

# Portique d'entrée : auvent sur colonnes fines, bandeau d'équipe, filet lumineux ----------------
CAN_Y, CAN_Z = -0.86, 0.98
k.box("canopy", (2.2, 0.76, 0.08), (0, CAN_Y, CAN_Z), "concrete", bevel=0.012)
k.box("canopy_top", (2.1, 0.66, 0.02), (0, CAN_Y, CAN_Z + 0.05), "team", bevel=0.0)
k.box("fascia", (2.24, 0.05, 0.11), (0, CAN_Y - 0.385, CAN_Z), "team", bevel=0.01)
k.box("fascia_glow", (2.0, 0.03, 0.03), (0, CAN_Y - 0.36, CAN_Z - 0.065), "team_glow", bevel=0.0)
for x in (-0.95, -0.32, 0.32, 0.95):
    k.cyl(f"column_{x}", 0.045, CAN_Z - 0.04 - 0.09, (x, CAN_Y - 0.28, (0.09 + CAN_Z - 0.04) / 2), "concrete", segments=8, bevel=0.0)
k.box("door", (0.7, 0.03, 0.4), (0, front - 0.01, FLOOR + 0.2), "window_lit", bevel=0.0, group="lit")

# Rotonde et dôme nervuré --------------------------------------------------------------------
DOME_R, DOME_H, DOME_Z = 0.85, 0.8, 1.6
k.cyl("drum", 0.95, 0.12, (0, BODY_Y, 1.34), "concrete", segments=24, bevel=0.012)
k.cyl("drum_glass", 0.9, 0.12, (0, BODY_Y, 1.46), "glass", segments=24, bevel=0.0)
k.cyl("drum_ring", 0.97, 0.08, (0, BODY_Y, 1.56), "team", segments=24, bevel=0.012)
k.dome("dome", DOME_R, (0, BODY_Y, DOME_Z), "glass", segments=24, rings=5, height=DOME_H)


def rib(i, angle, steps=4):
    """Nervure méridienne du dôme, en tronçons droits posés sur l'ellipse (rayon DOME_R, hauteur DOME_H)."""
    pts = []
    for s in range(steps + 1):
        phi = math.radians(4 + s * (78 / steps))
        r, z = (DOME_R + 0.012) * math.cos(phi), (DOME_H + 0.012) * math.sin(phi)
        pts.append((r, z))
    for s in range(steps):
        (r0, z0), (r1, z1) = pts[s], pts[s + 1]
        length = math.hypot(r1 - r0, z1 - z0)
        tilt = math.degrees(math.atan2(r1 - r0, z1 - z0))
        rm, zm = (r0 + r1) / 2, (z0 + z1) / 2
        at = (rm * math.cos(angle), BODY_Y + rm * math.sin(angle), DOME_Z + zm)
        k.box(f"rib_{i}_{s}", (0.04, 0.035, length + 0.01), at, "metal_light", bevel=0.0,
              rot=(0, tilt, math.degrees(angle)))


for i in range(12):
    rib(i, i * math.tau / 12)
k.cyl("lantern", 0.17, 0.12, (0, BODY_Y, DOME_Z + DOME_H + 0.04), "metal_light", segments=12, bevel=0.01)
k.cyl("lantern_cap", 0.2, 0.05, (0, BODY_Y, DOME_Z + DOME_H + 0.12), "team", segments=12, bevel=0.01)

# Tour de transmission à l'arrière droite : parabole et balise ---------------------------------
TX, TY = 1.3, 1.35
k.box("tower", (0.44, 0.44, 1.9), (TX, TY, FLOOR + 0.95), "concrete_dark", bevel=0.015)
k.box("tower_slit", (0.1, 0.02, 0.75), (TX, TY - 0.225, 1.65), "glass", bevel=0.0)
k.box("tower_cap", (0.5, 0.5, 0.07), (TX, TY, FLOOR + 1.93), "team", bevel=0.012)
MAST_Z = FLOOR + 1.97
k.cyl("mast", 0.025, 1.05, (TX, TY, MAST_Z + 0.52), "metal_light", segments=6, bevel=0.0)
k.box("mast_bar", (0.34, 0.035, 0.035), (TX, TY, MAST_Z + 0.75), "metal", bevel=0.0)
k.box("mast_bar2", (0.035, 0.24, 0.035), (TX, TY, MAST_Z + 0.9), "metal", bevel=0.0)
DISH_Z = MAST_Z + 0.32
k.box("dish_arm", (0.16, 0.04, 0.04), (TX + 0.08, TY, DISH_Z), "metal_light", bevel=0.0, group="Dish")
k.cyl("dish", 0.17, 0.07, (TX + 0.18, TY, DISH_Z), "metal_light", top=0.05, segments=12, bevel=0.008,
      rot=(0, -110, 0), group="Dish")
k.cyl("dish_feed", 0.015, 0.12, (TX + 0.24, TY, DISH_Z + 0.02), "metal_light", segments=5, bevel=0.0, rot=(0, -110, 0), group="Dish")
k.pivot("Dish", (TX, TY, DISH_Z))
k.sphere("beacon", 0.055, (TX, TY, MAST_Z + 1.08), "team_glow", segments=8, rings=5, group="Beacon")

# Drapeau sur le parvis : quatre bandes que le jeu fait onduler (HqModel.cs) -----------------------
PX, PY = -1.62, -1.55
k.cyl("flag_base", 0.09, 0.08, (PX, PY, 0.13), "concrete", segments=10, bevel=0.01)
k.cyl("flag_pole", 0.026, 2.58, (PX, PY, 0.17 + 1.29), "metal_light", segments=8, bevel=0.0)
k.sphere("flag_finial", 0.05, (PX, PY, 2.77), "metal_light", segments=8, rings=5)
FLAG_W, FLAG_H, FLAG_Z = 0.2, 0.5, 2.45
for i in range(4):
    left = PX + 0.025 + i * FLAG_W
    k.box(f"flag_{i}", (FLAG_W + 0.004, 0.025, FLAG_H), (left + FLAG_W / 2, PY, FLAG_Z), "team", bevel=0.0, group=f"flag_{i}")
    k.pivot(f"flag_{i}", (left, PY, FLAG_Z))

# Arbres du parvis --------------------------------------------------------------------------
for x in (-1.0, 1.1):
    k.box(f"planter_{x}", (0.42, 0.42, 0.1), (x, -1.5, 0.13), "concrete_dark", bevel=0.015)
    k.cyl(f"trunk_{x}", 0.04, 0.3, (x, -1.5, 0.3), "wood", segments=6, bevel=0.0)
    k.sphere(f"crown_{x}", 0.24, (x, -1.5, 0.56), "leaves", segments=8, rings=5, scale=(1, 1, 1.1))

k.build()
