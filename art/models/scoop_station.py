"""Station d'écopage (3x3) : le dépôt d'Hélium-3, posé près d'une géante gazeuse.

Trait distinctif vu de dessus : trois sphères de stockage cerclées de rose (l'Hélium-3, de la couleur de la carte)
et une longue perche terminée par un entonnoir d'écopage tendu vers la planète. La couronne de l'entonnoir (groupe
Intake) tourne quand la station travaille ; les cerclages des sphères pulsent (ScoopStationModel.cs).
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

# Trois sphères d'Hélium-3 à l'arrière gauche, cerclées de rose, calottes d'équipe
TANKS = [(-0.55, 0.45, 0.42), (0.25, 0.7, 0.36), (-0.7, -0.35, 0.34)]
for i, (x, y, r) in enumerate(TANKS):
    z = 0.38 + r
    k.cyl(f"tank_foot_{i}", r * 0.6, 0.12, (x, y, 0.42), "anodized", segments=8, bevel=0.0)
    k.sphere(f"tank_{i}", r, (x, y, z), "ceramic", segments=14, rings=8)
    k.torus(f"tank_band_{i}", r * 1.01, 0.035, (x, y, z), "helium3", segments=18, sides=4, group="Bands")
    k.dome(f"tank_cap_{i}", r * 0.55, (x, y, z + r * 0.82), "team", segments=10, rings=2, height=r * 0.22)
k.pivot("Bands", (0, 0, 0.8))

# Perche d'écopage : bras en treillis vers l'avant droit, entonnoir anodisé, couronne d'admission rose
A = math.radians(-35)
BOOM_FROM = (0.2, -0.1, 0.6)
END = (0.2 + math.cos(A) * 0.8, -0.1 + math.sin(A) * 0.8, 0.95)
k.cyl("boom_base", 0.22, 0.35, (0.2, -0.1, 0.52), "anodized", segments=8, bevel=0.01)
for dz, dy in ((0.0, 0.06), (0.0, -0.06), (0.12, 0.0)):
    k.beam(f"boom_{dz}_{dy}", (BOOM_FROM[0], BOOM_FROM[1] + dy, BOOM_FROM[2] + dz), (END[0], END[1] + dy, END[2] + dz), 0.05, "steel_edge")
funnel = [(0.08, 0.0), (0.17, 0.18), (0.38, 0.4)]
rot = (0, 90, math.degrees(A))
k.lathe("funnel", funnel, END, "anodized", segments=12, rot=rot, cap_top=False)
k.lathe("funnel_in", funnel, END, "helium3", segments=12, rot=rot, cap_top=False, cap_bottom=False, inside=True)
MOUTH = (END[0] + math.cos(A) * 0.4, END[1] + math.sin(A) * 0.4, END[2])
k.torus("intake_ring", 0.4, 0.04, MOUTH, "steel_edge", segments=16, sides=4, rot=rot, group="Intake")
for i in range(4):
    b = math.pi / 2 * i
    off = (math.sin(b) * 0.4 * -math.sin(A), math.sin(b) * 0.4 * math.cos(A), math.cos(b) * 0.4)
    k.box(f"intake_vane_{i}", (0.06, 0.06, 0.12), (MOUTH[0] + off[0], MOUTH[1] + off[1], MOUTH[2] + off[2]), "team_glow",
          bevel=0.01, group="Intake")
k.pivot("Intake", MOUTH)

# Mât et fanion d'équipe, à l'arrière droite
k.cyl("mast", 0.04, 1.3, (0.95, 0.75, 0.98), "steel_edge", segments=6, bevel=0.0)
k.box("pennant", (0.03, 0.36, 0.22), (0.95, 0.94, 1.48), "team", bevel=0.006)
k.sphere("mast_light", 0.06, (0.95, 0.75, 1.66), "team_glow", segments=6, rings=4)

# Améliorations (ScoopStationModel.cs les montre quand le propriétaire les a achetées) ---------------------------

# Neutre, écopes renforcées : une seconde couronne d'admission et des ailettes sur l'entonnoir.
k.torus("upg_n_ring", 0.29, 0.04, (END[0] + math.cos(A) * 0.25, END[1] + math.sin(A) * 0.25, END[2]), "safety_orange",
        segments=14, sides=4, rot=rot, group="upg_neutral")

# Vertueuse, quotas d'écopage : une antenne de mesure qui surveille le gisement.
k.cyl("upg_v_mast", 0.035, 0.5, (0.85, -0.75, 0.6), "steel_edge", segments=6, bevel=0.0, group="upg_virtuous")
k.dome("upg_v_dish", 0.2, (0.85, -0.75, 0.82), "ceramic", segments=10, rings=2, height=0.08, group="upg_virtuous")
k.sphere("upg_v_eye", 0.045, (0.85, -0.75, 0.92), "data_glow", segments=6, rings=4, group="upg_virtuous")

# Prédatrice, écopage profond : un tuyau de forage qui prolonge l'entonnoir loin devant.
TIP = (MOUTH[0] + math.cos(A) * 0.4, MOUTH[1] + math.sin(A) * 0.4, MOUTH[2] - 0.15)
k.beam("upg_p_pipe", MOUTH, TIP, 0.09, "soot", group="upg_predatory")
k.cyl("upg_p_light", 0.06, 0.1, (TIP[0], TIP[1], TIP[2] + 0.08), "beacon", segments=6, bevel=0.0, group="upg_predatory")

k.build(hide=("upg_",))
