"""Nanofabrique (3x3) : l'usine de l'âge 2 qui change les Crédits en Matériaux avancés.

Trait distinctif vu de dessus : à droite, un assembleur rond et ouvert où flotte une grosse « molécule » violette
(sphères et liaisons, la couleur des Matériaux avancés au HUD) dans une cage d'arceaux ; à gauche, une halle nacrée
à voûte d'équipe ; derrière, deux modules empilés à toit végétalisé. Les caisses violettes sortent sur un tapis.
La molécule (groupe Molecule) tourne et le violet pulse quand l'usine travaille (NanofactoryModel.cs).
Axes : +X à droite de l'écran, +Y vers le fond (la caméra de jeu regarde depuis -Y), Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("nanofactory")
G = 0.06

k.box("ground", (2.9, 2.9, G), (0, 0, G / 2), "concrete", bevel=0.012)

# Halle à voûte : corps nacré, voûte d'équipe plus courte que le corps (pignons nacrés), liserés lumineux
HX, HY, HL = -0.5, 0.4, 1.6
arch = [(0.8, 0.42), (0.62, 0.68), (0.33, 0.83), (0.0, 0.88)]
body = [(-0.8, 0.0), (0.8, 0.0)] + arch + [(-x, z) for x, z in reversed(arch)][1:]
k.extrude("hall", body, HL, (HX, HY, G), "pearl", bevel=0.015)
outer = [(x * 1.05, z * 1.04 + 0.01) for x, z in arch]
shell = outer + [(-x, z) for x, z in reversed(outer)][1:]
inner = arch + [(-x, z) for x, z in reversed(arch)][1:]
k.extrude("hall_roof", shell + list(reversed(inner)), HL - 0.22, (HX, HY, G), "team", bevel=0.01)
for s in (-1, 1):
    k.box(f"hall_eave_{s}", (0.03, HL - 0.22, 0.03), (HX + s * 0.84, HY, G + 0.44), "team_glow", bevel=0.0)
k.box("hall_door", (0.6, 0.03, 0.36), (HX, HY - HL / 2 - 0.005, G + 0.2), "glass", bevel=0.008)
k.box("hall_lintel", (0.7, 0.05, 0.05), (HX, HY - HL / 2 - 0.01, G + 0.41), "metal_light", bevel=0.008)

# Assembleur : socle rond nacré cerclé d'équipe, halo violet, cage de quatre arceaux, molécule au centre
AX, AY = 0.72, -0.32
k.cyl("asm_base", 0.56, 0.24, (AX, AY, G + 0.12), "pearl", top=0.5, segments=16, bevel=0.012)
k.cyl("asm_band", 0.53, 0.06, (AX, AY, G + 0.27), "team", segments=16, bevel=0.0)
k.cyl("asm_plate", 0.42, 0.04, (AX, AY, G + 0.32), "metal_light", segments=16, bevel=0.0)
k.torus("asm_halo", 0.36, 0.03, (AX, AY, G + 0.36), "plasma", segments=18, sides=4)
CAGE_TOP = G + 1.32
for i in range(4):
    a = math.pi / 4 + i * math.pi / 2
    x, y = AX + math.cos(a) * 0.48, AY + math.sin(a) * 0.48
    xm, ym = AX + math.cos(a) * 0.55, AY + math.sin(a) * 0.55
    k.beam(f"cage_low_{i}", (x, y, G + 0.3), (xm, ym, G + 0.8), 0.05, "steel_edge")
    k.beam(f"cage_high_{i}", (xm, ym, G + 0.8), (AX + math.cos(a) * 0.36, AY + math.sin(a) * 0.36, CAGE_TOP), 0.05, "steel_edge")
k.torus("cage_crown", 0.36, 0.035, (AX, AY, CAGE_TOP), "team", segments=16, sides=4)
k.sphere("cage_light", 0.05, (AX, AY, CAGE_TOP + 0.08), "team_glow", segments=6, rings=4)
k.beam("cage_hang", (AX, AY, CAGE_TOP), (AX, AY, CAGE_TOP + 0.06), 0.03, "steel_edge")

MZ = G + 0.84
k.sphere("mol_core", 0.17, (AX, AY, MZ), "plasma", segments=10, rings=6, group="Molecule")
atoms = [(0.3, 0, 0.05), (-0.3, 0, -0.05), (0, 0.3, -0.08), (0, -0.3, 0.08), (0.12, 0.1, 0.28), (-0.1, -0.12, -0.27)]
for i, (dx, dy, dz) in enumerate(atoms):
    p = (AX + dx, AY + dy, MZ + dz)
    k.beam(f"mol_bond_{i}", (AX, AY, MZ), p, 0.035, "metal_light", bevel=0.0, group="Molecule")
    k.sphere(f"mol_atom_{i}", 0.1, p, "pearl", segments=8, rings=5, group="Molecule")
k.pivot("Molecule", (AX, AY, MZ))

# Modules empilés à l'arrière droite : toit végétalisé, puis un module plus petit à toit d'équipe
MX, MY = 0.82, 0.86
k.box("mod_low", (1.0, 0.95, 0.4), (MX, MY, G + 0.2), "pearl", bevel=0.02)
k.box("mod_low_green", (0.92, 0.87, 0.04), (MX, MY, G + 0.42), "leaves", bevel=0.01)
k.box("mod_low_glass", (0.7, 0.03, 0.12), (MX, MY - 0.48, G + 0.24), "glass", bevel=0.006)
k.box("mod_high", (0.55, 0.5, 0.3), (MX + 0.12, MY + 0.12, G + 0.59), "pearl", bevel=0.02)
k.box("mod_high_roof", (0.6, 0.55, 0.05), (MX + 0.12, MY + 0.12, G + 0.765), "team", bevel=0.012)
k.box("mod_high_band", (0.56, 0.51, 0.025), (MX + 0.12, MY + 0.12, G + 0.66), "team_glow", bevel=0.0)
for i in range(3):
    k.blob(f"shrub_{i}", 0.08, (MX - 0.32 + i * 0.12, MY - 0.28 + (i % 2) * 0.08, G + 0.47), "leaves", seed=i, scale=(1, 1, 0.7))

# Tapis de sortie et caisses de Matériaux avancés, devant la halle
k.box("conveyor", (0.34, 0.55, 0.06), (HX, -0.7, G + 0.1), "coal", bevel=0.01)
for s in (-1, 1):
    k.box(f"conveyor_rail_{s}", (0.03, 0.55, 0.05), (HX + s * 0.17, -0.7, G + 0.14), "metal_light", bevel=0.0)
CRATES = [(-0.62, -1.12, 0), (-0.38, -1.12, 0), (-0.62, -1.12, 1), (-0.5, -0.72, 0)]
for i, (x, y, level) in enumerate(CRATES):
    z = G + 0.21 if (x, y) == (-0.5, -0.72) else G + 0.1 + level * 0.2
    k.box(f"crate_{i}", (0.2, 0.2, 0.19), (x, y, z), "paint_white", bevel=0.012)
    k.box(f"crate_band_{i}", (0.205, 0.205, 0.04), (x, y, z), "plasma", bevel=0.0)

# Mât d'équipe entre l'assembleur et les modules
k.cyl("mast", 0.03, 1.4, (1.32, 0.24, G + 0.7), "steel_edge", segments=6, bevel=0.0)
k.box("pennant", (0.03, 0.34, 0.22), (1.32, 0.42, G + 1.24), "team", bevel=0.006)
k.sphere("mast_light", 0.05, (1.32, 0.24, G + 1.43), "team_glow", segments=6, rings=4)

# Améliorations (NanofactoryModel.cs les montre quand le propriétaire les a achetées) -------------------------

# Neutre, assemblage moléculaire : un bras robotisé orange qui sert l'assembleur, devant lui.
RX, RY = 0.2, -1.1
k.cyl("upg_n_arm_base", 0.12, 0.1, (RX, RY, G + 0.05), "steel_edge", segments=10, bevel=0.0, group="upg_neutral")
k.beam("upg_n_arm_low", (RX, RY, G + 0.08), (RX + 0.08, RY + 0.12, G + 0.5), 0.07, "safety_orange", group="upg_neutral")
k.beam("upg_n_arm_high", (RX + 0.08, RY + 0.12, G + 0.5), (AX - 0.32, AY - 0.4, G + 0.6), 0.06, "safety_orange", group="upg_neutral")
k.sphere("upg_n_arm_joint", 0.06, (RX + 0.08, RY + 0.12, G + 0.5), "steel_edge", segments=8, rings=4, group="upg_neutral")
k.box("upg_n_arm_tool", (0.08, 0.08, 0.1), (AX - 0.32, AY - 0.4, G + 0.56), "plasma", bevel=0.01, group="upg_neutral")

# Vertueuse, économie circulaire : trois bacs de tri verts qui rapportent les déchets de la ville.
for i in range(3):
    x = 0.85 + i * 0.2
    k.box(f"upg_v_bin_{i}", (0.16, 0.2, 0.2), (x, -1.18, G + 0.1), "leaves", bevel=0.015, group="upg_virtuous")
    k.box(f"upg_v_lid_{i}", (0.17, 0.21, 0.03), (x, -1.18, G + 0.215), "paint_white", bevel=0.006, group="upg_virtuous")
k.box("upg_v_sign", (0.5, 0.03, 0.14), (1.05, -1.3, G + 0.36), "paint_white", bevel=0.006, group="upg_virtuous")
k.box("upg_v_sign_leaf", (0.12, 0.035, 0.08), (1.05, -1.31, G + 0.36), "leaves", bevel=0.004, group="upg_virtuous")
k.beam("upg_v_post", (1.05, -1.3, G), (1.05, -1.3, G + 0.29), 0.03, "metal_light", group="upg_virtuous")

# Prédatrice, minerais de conflit : un tas de minerai noir veiné, et un camion kaki blindé qui l'a livré.
k.blob("upg_p_heap", 0.24, (-1.08, -1.0, G), "coal", seed=4, floor=0.0, scale=(1.2, 1, 0.8),
       accent=("ore", lambda c, n: n.z > 0.5 and c.x > 0.05), group="upg_predatory")
k.box("upg_p_truck", (0.34, 0.22, 0.16), (-1.1, -0.6, G + 0.12), "olive", bevel=0.02, group="upg_predatory")
k.box("upg_p_cab", (0.14, 0.2, 0.14), (-0.87, -0.6, G + 0.15), "olive", bevel=0.02, group="upg_predatory")
k.box("upg_p_window", (0.02, 0.16, 0.05), (-0.8, -0.6, G + 0.18), "glass", bevel=0.0, group="upg_predatory")

k.build(hide=("upg_",))
