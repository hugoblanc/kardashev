"""Étoile captive (4x4) : le réacteur de l'âge 2, qui brûle l'Hélium-3 de la Lune.

Trait distinctif vu de dessus : un petit soleil or chaud (pas le violet de la centrale à fusion) tenu haut au-dessus
d'un socle rond, dans deux anneaux magnétiques en cardan, sous un berceau d'équipe porté par trois pylônes nacrés ;
devant à droite, trois sphères d'Hélium-3 cerclées de rose ; derrière à gauche, la salle de contrôle.
Les anneaux tournent (Ring0 autour de la verticale, Ring1 autour de son axe à lui) et l'étoile pulse
(CaptiveStarModel.cs) ; pendant une grève, tout ralentit et l'étoile pâlit.
Axes : +X à droite de l'écran, +Y vers le fond (la caméra de jeu regarde depuis -Y), Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("captive_star")
G = 0.06
CX, CY = 0.25, 0.1

k.box("ground", (3.9, 3.9, G), (0, 0, G / 2), "concrete", bevel=0.012)

# Socle rond : tambour nacré, couronne d'équipe, plateau central sombre
k.cyl("plinth", 1.3, 0.3, (CX, CY, G + 0.15), "pearl", top=1.22, segments=24, bevel=0.015)
k.lathe("plinth_crown", [(1.24, 0.0), (0.95, 0.06)], (CX, CY, G + 0.3), "team", segments=24, cap_bottom=False)
k.cyl("plinth_core", 0.95, 0.08, (CX, CY, G + 0.34), "metal", segments=24, bevel=0.0)
k.torus("plinth_glow", 0.7, 0.03, (CX, CY, G + 0.39), "flux", segments=24, sides=4)

# Trois pylônes nacrés et le berceau d'équipe à la hauteur de l'étoile
SZ = G + 2.0
for i in range(3):
    a = math.radians(90 + i * 120)
    bx, by = CX + math.cos(a) * 1.1, CY + math.sin(a) * 1.1
    tx, ty = CX + math.cos(a) * 1.18, CY + math.sin(a) * 1.18
    k.beam(f"pylon_{i}", (bx, by, G + 0.3), (tx, ty, SZ - 0.05), (0.16, 0.12), "pearl")
    k.box(f"pylon_foot_{i}", (0.3, 0.3, 0.1), (bx, by, G + 0.33), "metal_light", bevel=0.015, rot=(0, 0, math.degrees(a)))
    k.box(f"pylon_glow_{i}", (0.035, 0.06, 0.9), (bx + math.cos(a) * 0.07, by + math.sin(a) * 0.07, G + 1.0), "team_glow",
          bevel=0.0, rot=(0, 0, math.degrees(a)))
k.torus("cradle", 1.18, 0.07, (CX, CY, SZ), "team", segments=30, sides=6)
for i in range(6):
    a = math.radians(30 + i * 60)
    k.box(f"cradle_clamp_{i}", (0.16, 0.12, 0.18), (CX + math.cos(a) * 1.18, CY + math.sin(a) * 1.18, SZ), "steel_edge",
          bevel=0.012, rot=(0, 0, math.degrees(a)))

# Le soleil captif et ses deux anneaux en cardan
k.sphere("star", 0.42, (CX, CY, SZ), "flux", segments=16, rings=10, group="Star", smooth=True)
k.pivot("Star", (CX, CY, SZ))
k.torus("ring_outer", 0.98, 0.055, (CX, CY, SZ), "steel_edge", segments=32, sides=5, rot=(90, 0, 0), group="Ring0")
for s in (-1, 1):
    k.box(f"ring_outer_coil_{s}", (0.16, 0.2, 0.2), (CX + s * 0.98, CY, SZ), "metal", bevel=0.015, group="Ring0")
k.pivot("Ring0", (CX, CY, SZ))
# L'anneau intérieur tourne autour de X (CaptiveStarModel.cs), sur deux axes tenus par les bobines de l'anneau extérieur.
k.torus("ring_inner", 0.78, 0.05, (CX, CY, SZ), "steel_edge", segments=28, sides=5, rot=(90, 0, 0), group="Ring1")
for s in (-1, 1):
    k.box(f"ring_inner_coil_{s}", (0.14, 0.18, 0.18), (CX + s * 0.78, CY, SZ), "metal", bevel=0.015, group="Ring1")
    k.beam(f"ring_axle_{s}", (CX + s * 0.8, CY, SZ), (CX + s * 0.92, CY, SZ), 0.05, "metal", group="Ring1")
k.pivot("Ring1", (CX, CY, SZ))
k.parent("Ring1", "Ring0")
print(f"[art] sommet : {SZ + 1.03:.3f}")

# Sphères d'Hélium-3 devant à droite, cerclées de rose, et leur conduite vers le socle
TANKS = [(1.62, -1.25, 0.27), (1.02, -1.58, 0.24), (1.7, -0.58, 0.22)]
for i, (x, y, r) in enumerate(TANKS):
    z = G + 0.14 + r
    k.cyl(f"tank_foot_{i}", r * 0.6, 0.14, (x, y, G + 0.07), "metal_light", segments=8, bevel=0.0)
    k.sphere(f"tank_{i}", r, (x, y, z), "pearl", segments=14, rings=8)
    k.torus(f"tank_band_{i}", r * 1.01, 0.03, (x, y, z), "helium3", segments=18, sides=4)
    k.dome(f"tank_cap_{i}", r * 0.6, (x, y, z + r * 0.78), "team", segments=10, rings=2, height=r * 0.25)
k.beam("tank_pipe", (1.3, -1.3, G + 0.12), (CX + 0.55, CY - 0.9, G + 0.12), 0.07, "metal_light")

# Salle de contrôle derrière à gauche : deux modules empilés, toit végétalisé puis toit d'équipe
RX, RY = -1.42, 1.38
k.box("control", (0.95, 0.95, 0.42), (RX, RY, G + 0.21), "pearl", bevel=0.02)
k.box("control_green", (0.87, 0.87, 0.04), (RX, RY, G + 0.44), "leaves", bevel=0.01)
k.box("control_glass", (0.75, 0.03, 0.14), (RX, RY - 0.48, G + 0.25), "glass", bevel=0.006)
k.box("control_top", (0.5, 0.5, 0.28), (RX - 0.1, RY + 0.1, G + 0.6), "pearl", bevel=0.02)
k.box("control_roof", (0.56, 0.56, 0.05), (RX - 0.1, RY + 0.1, G + 0.765), "team", bevel=0.012)

# Poste électrique devant à gauche : transformateurs et isolateurs, d'où partent les 400 MW
for i in range(2):
    x = -1.5 + i * 0.5
    k.box(f"transformer_{i}", (0.32, 0.26, 0.3), (x, -1.45, G + 0.15), "metal_light", bevel=0.02)
    k.box(f"transformer_fins_{i}", (0.34, 0.05, 0.22), (x, -1.6, G + 0.15), "metal", bevel=0.006)
    for j in (-1, 1):
        k.cyl(f"insulator_{i}_{j}", 0.03, 0.16, (x + j * 0.08, -1.45, G + 0.38), "paint_white", segments=6, bevel=0.0)
k.beam("feeder", (-1.0, -1.45, G + 0.12), (CX - 0.7, CY - 0.85, G + 0.12), 0.06, "metal")

# Améliorations (CaptiveStarModel.cs les montre quand le propriétaire les a achetées) -----------------------

# Neutre, aimants à haute température : trois grosses bobines givrées qui serrent les pylônes à mi-hauteur.
for i in range(3):
    a = math.radians(90 + i * 120)
    x, y = CX + math.cos(a) * 1.14, CY + math.sin(a) * 1.14
    k.torus(f"upg_n_coil_{i}", 0.15, 0.05, (x, y, G + 1.25), "steel_edge", segments=14, sides=5, group="upg_neutral")
    k.box(f"upg_n_frost_{i}", (0.2, 0.2, 0.06), (x, y, G + 1.34), "paint_white", bevel=0.02, rot=(0, 0, math.degrees(a)),
          group="upg_neutral")

# Vertueuse, combustion sobre : la salle de contrôle s'entoure d'arbres et d'une jauge d'Hélium-3 à moitié pleine.
for i, (x, y) in enumerate(((-1.75, 0.65), (-1.35, 0.72), (-0.95, 1.65))):
    k.cyl(f"upg_v_trunk_{i}", 0.03, 0.18, (x, y, G + 0.09), "asphalt", segments=5, bevel=0.0, group="upg_virtuous")
    k.blob(f"upg_v_tree_{i}", 0.15, (x, y, G + 0.3), "leaves_dark", seed=10 + i, scale=(1, 1, 1.1), group="upg_virtuous")
k.box("upg_v_gauge", (0.08, 0.08, 0.5), (1.85, -1.75, G + 0.25), "paint_white", bevel=0.01, group="upg_virtuous")
k.box("upg_v_gauge_level", (0.085, 0.085, 0.22), (1.85, -1.75, G + 0.12), "helium3", bevel=0.0, group="upg_virtuous")

# Prédatrice, dérogations de sûreté : un panneau du socle déposé au sol, des fûts jaunes et des gyrophares ambre.
k.box("upg_p_panel", (0.5, 0.36, 0.04), (CX - 0.95, CY - 1.42, G + 0.02), "pearl", bevel=0.01, rot=(0, 0, 25), group="upg_predatory")
for i, (x, y) in enumerate(((-0.55, -1.6), (-0.38, -1.72), (-0.45, -1.42))):
    k.cyl(f"upg_p_drum_{i}", 0.08, 0.17, (x, y, G + 0.085), "hardhat", segments=8, bevel=0.008, group="upg_predatory")
    k.cyl(f"upg_p_drum_band_{i}", 0.083, 0.035, (x, y, G + 0.1), "asphalt", segments=8, bevel=0.0, group="upg_predatory")
for i in range(3):
    a = math.radians(90 + i * 120)
    k.cyl(f"upg_p_amber_{i}", 0.05, 0.08, (CX + math.cos(a) * 1.18, CY + math.sin(a) * 1.18, SZ + 0.12), "beacon",
          segments=8, bevel=0.006, group="upg_predatory")

k.build(hide=("upg_",))
