"""Station d'écopage (3x3) : le dépôt d'Hélium-3, posé près d'une géante gazeuse.

Trait distinctif vu de dessus : trois sphères de stockage cerclées de rose (l'Hélium-3, de la couleur de la carte)
et une épaisse perche en céramique terminée par un entonnoir d'écopage relevé vers la caméra. La couronne de
l'entonnoir (groupe Intake) tourne quand la station travaille ; les cerclages roses pulsent (ScoopStationModel.cs).
Axes : +X à droite de l'écran, +Y vers le fond, Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("scoop_station")

# Plateforme octogonale, bandeau d'équipe, pont en céramique
k.cyl("deck_hull", 1.3, 0.24, (0, 0, 0.12), "anodized", top=1.4, segments=8, bevel=0.02, rot=(0, 0, 22.5))
k.cyl("deck_band", 1.42, 0.09, (0, 0, 0.28), "team", segments=8, bevel=0.012, rot=(0, 0, 22.5))
k.cyl("deck_top", 1.34, 0.06, (0, 0, 0.35), "ceramic", segments=8, bevel=0.015, rot=(0, 0, 22.5))

# Trois sphères d'Hélium-3 à l'arrière gauche, cerclées de rose, larges calottes d'équipe
TANKS = [(-0.55, 0.45, 0.42), (0.25, 0.7, 0.36), (-0.7, -0.35, 0.34)]
for i, (x, y, r) in enumerate(TANKS):
    z = 0.38 + r
    k.cyl(f"tank_foot_{i}", r * 0.6, 0.12, (x, y, 0.42), "anodized", segments=8, bevel=0.0)
    k.sphere(f"tank_{i}", r, (x, y, z), "ceramic", segments=14, rings=8)
    k.torus(f"tank_band_{i}", r * 1.01, 0.035, (x, y, z), "helium3", segments=18, sides=4)
    k.dome(f"tank_cap_{i}", r * 0.78, (x, y, z + r * 0.6), "team", segments=12, rings=2, height=r * 0.38)

# Perche d'écopage : bras épais en céramique vers l'avant droit, sur un pied coiffé d'équipe ; l'entonnoir est
# relevé de 25° pour montrer sa bouche à la caméra, la couronne d'admission tourne autour de son axe.
A, TILT = math.radians(-35), math.radians(25)
DIR = (math.cos(TILT) * math.cos(A), math.cos(TILT) * math.sin(A), math.sin(TILT))
SIDE = (-math.sin(A), math.cos(A), 0.0)
UP = (DIR[1] * SIDE[2] - DIR[2] * SIDE[1], DIR[2] * SIDE[0] - DIR[0] * SIDE[2], DIR[0] * SIDE[1] - DIR[1] * SIDE[0])
BX, BY = 0.05, -0.05
END = (BX + math.cos(A) * 0.85, BY + math.sin(A) * 0.85, 0.85)
k.cyl("boom_base", 0.26, 0.4, (BX, BY, 0.55), "anodized", segments=8, bevel=0.01)
k.cyl("boom_cap", 0.3, 0.08, (BX, BY, 0.78), "team", segments=8, bevel=0.01)
k.beam("boom", (BX, BY, 0.8), END, (0.12, 0.09), "ceramic")
k.beam("boom_rail", (BX, BY, 0.86), (END[0], END[1], END[2] + 0.06), 0.04, "steel_edge")


def along(p, d):
    return (p[0] + DIR[0] * d, p[1] + DIR[1] * d, p[2] + DIR[2] * d)


funnel = [(0.08, 0.0), (0.17, 0.16), (0.36, 0.36)]
rot = (0, 90 - math.degrees(TILT), math.degrees(A))
k.lathe("funnel", funnel, END, "anodized", segments=12, rot=rot, cap_top=False)
k.lathe("funnel_in", funnel, END, "anodized", segments=12, rot=rot, cap_top=False, cap_bottom=False, inside=True)
MOUTH = along(END, 0.36)
k.torus("intake_glow", 0.3, 0.035, along(END, 0.3), "helium3", segments=14, sides=4, rot=rot)
k.torus("intake_ring", 0.38, 0.04, MOUTH, "steel_edge", segments=16, sides=4, rot=rot, group="Intake")
for i in range(4):
    b = math.pi / 2 * i
    off = [(math.sin(b) * SIDE[j] + math.cos(b) * UP[j]) * 0.38 for j in range(3)]
    k.box(f"intake_vane_{i}", (0.06, 0.06, 0.12), (MOUTH[0] + off[0], MOUTH[1] + off[1], MOUTH[2] + off[2]), "team_glow",
          bevel=0.01, group="Intake")
k.pivot("Intake", MOUTH)

# Mât et fanion d'équipe, à l'arrière droite
k.cyl("mast", 0.04, 1.3, (0.95, 0.75, 0.98), "steel_edge", segments=6, bevel=0.0)
k.box("pennant", (0.03, 0.36, 0.22), (0.95, 0.94, 1.48), "team", bevel=0.006)
k.sphere("mast_light", 0.06, (0.95, 0.75, 1.66), "team_glow", segments=6, rings=4)

# Améliorations (ScoopStationModel.cs les montre quand le propriétaire les a achetées) ---------------------------

# Neutre, écopes renforcées : des colliers orange qui renforcent la perche.
for i, d in enumerate((0.3, 0.6)):
    t = d / 0.85
    at = (BX + (END[0] - BX) * t, BY + (END[1] - BY) * t, 0.8 + (END[2] - 0.8) * t)
    k.box(f"upg_n_collar_{i}", (0.1, 0.2, 0.17), at, "safety_orange", bevel=0.015, rot=(0, 0, math.degrees(A)), group="upg_neutral")

# Vertueuse, quotas d'écopage : une antenne de mesure qui surveille le gisement, sur le pont avant.
VX, VY = -0.15, -0.95
k.cyl("upg_v_mast", 0.035, 0.5, (VX, VY, 0.62), "steel_edge", segments=6, bevel=0.0, group="upg_virtuous")
k.dome("upg_v_dish", 0.2, (VX, VY, 0.86), "ceramic", segments=10, rings=2, height=0.08, group="upg_virtuous")
k.sphere("upg_v_eye", 0.05, (VX, VY, 0.96), "data_glow", segments=6, rings=4, group="upg_virtuous")

# Prédatrice, écopage profond : un tuyau de forage qui sort de l'entonnoir.
TIP = along(MOUTH, 0.22)
k.beam("upg_p_pipe", along(END, 0.1), TIP, 0.09, "metal_light", group="upg_predatory")
k.cyl("upg_p_light", 0.06, 0.1, (TIP[0], TIP[1], TIP[2] + 0.08), "beacon", segments=6, bevel=0.0, group="upg_predatory")

k.build(hide=("upg_",))
