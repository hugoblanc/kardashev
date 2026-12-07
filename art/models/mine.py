"""Mine (2x2) : chevalement d'acier aux couleurs de l'équipe, molette, salle des machines, convoyeur et tas de minerai.

Le chevalement (trait distinctif, visible en ombre chinoise) se dresse au fond à gauche ; sa molette regarde la caméra.
Pièces animées par MineModel.cs : "Wheel" (la molette tourne), "Cage" (la cage monte et descend dans le puits),
"Ore0" à "Ore2" (les blocs de minerai avancent sur le convoyeur).
Axes : +X à droite de l'écran, +Y vers le fond (la caméra de jeu regarde depuis -Y), Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("mine")
H = 0.95

# Carreau de mine : dalle gravillonnée, terre battue devant
k.box("ground", (1.9, 1.9, 0.05), (0, 0, 0.025), "concrete_dark", bevel=0.01)
k.box("dirt", (1.0, 0.7, 0.02), (0.35, -0.55, 0.055), "soil", bevel=0.008)

# Chevalement : quatre montants qui se resserrent, entretoises, plateforme, jambe de force vers la machine
HX, HY, TOP = -0.38, 0.38, 1.5
for i, (dx, dy) in enumerate([(-1, -1), (1, -1), (-1, 1), (1, 1)]):
    k.beam(f"leg_{i}", (HX + dx * 0.24, HY + dy * 0.22, 0.05), (HX + dx * 0.1, HY + dy * 0.1, TOP), 0.06, "team")
for z, r in ((0.5, 0.2), (1.0, 0.15)):
    for side in (-1, 1):
        k.box(f"brace_x_{z}_{side}", (r * 2 + 0.06, 0.04, 0.04), (HX, HY + side * r, z), "metal", bevel=0.006)
        k.box(f"brace_y_{z}_{side}", (0.04, r * 2 + 0.06, 0.04), (HX + side * r, HY, z), "metal", bevel=0.006)
k.box("platform", (0.36, 0.34, 0.05), (HX, HY, TOP + 0.02), "metal", bevel=0.01)
k.beam("backleg", (HX + 0.1, HY, TOP - 0.05), (HX + 0.62, HY, 0.06), 0.07, "team")
k.beam("backleg_tie", (HX + 0.1, HY, 0.85), (HX + 0.36, HY, 0.82), 0.04, "metal")

# Molette : jante, rayons et moyeu, axe face à la caméra
WHEEL = (HX, HY - 0.02, TOP + 0.27)
for side in (-1, 1):
    k.box(f"bearing_{side}", (0.06, 0.05, 0.22), (HX, HY + side * 0.1, TOP + 0.14), "metal", bevel=0.008)
k.torus("wheel_rim", 0.23, 0.03, WHEEL, "metal_light", segments=20, sides=5, rot=(90, 0, 0), group="Wheel")
for a in (0, 45, 90, 135):
    r = math.radians(a)
    d = (math.cos(r) * 0.22, 0, math.sin(r) * 0.22)
    k.beam(f"spoke_{a}", (WHEEL[0] - d[0], WHEEL[1], WHEEL[2] - d[2]), (WHEEL[0] + d[0], WHEEL[1], WHEEL[2] + d[2]),
           0.03, "metal_light", bevel=0.004, group="Wheel")
k.cyl("hub", 0.05, 0.1, WHEEL, "metal", rot=(90, 0, 0), segments=8, group="Wheel")
k.pivot("Wheel", WHEEL)

# Puits : margelle sombre, cage qui monte et descend
k.box("collar", (0.34, 0.32, 0.08), (HX, HY, 0.09), "asphalt", bevel=0.012)
k.box("cage", (0.16, 0.16, 0.2), (HX, HY, 0.25), "metal_light", bevel=0.012, group="Cage")
k.box("cage_roof", (0.18, 0.18, 0.03), (HX, HY, 0.36), "team", bevel=0.006, group="Cage")
k.pivot("Cage", (HX, HY, 0.25))
k.beam("rope", (WHEEL[0] - 0.23, WHEEL[1], WHEEL[2]), (HX - 0.02, HY - 0.02, 0.38), 0.025, "rubber", bevel=0.0)

# Salle des machines : bâtiment de brique claire, toit d'équipe, câble vers la molette
MX, MY = 0.52, 0.5
k.box("hoist", (0.62, 0.66, 0.52), (MX, MY, 0.31), "concrete", bevel=0.014)
k.box("hoist_roof", (0.7, 0.74, 0.07), (MX, MY, 0.6), "team", bevel=0.014)
k.box("hoist_door", (0.2, 0.03, 0.3), (MX - 0.1, MY - 0.34, 0.2), "metal", bevel=0.006)
k.box("hoist_window", (0.16, 0.03, 0.12), (MX + 0.15, MY - 0.34, 0.36), "metal", bevel=0.006)
k.cyl("hoist_vent", 0.07, 0.16, (MX + 0.15, MY + 0.15, 0.71), "metal_light", segments=8)
k.beam("cable", (WHEEL[0] + 0.23, WHEEL[1], WHEEL[2]), (MX - 0.31, MY - 0.12, 0.48), 0.025, "rubber", bevel=0.0)

# Convoyeur : de la trémie au pied du chevalement jusqu'au tas de minerai, devant à droite
B0, B1 = (-0.2, -0.12, 0.5), (0.6, -0.44, 0.24)
k.box("hopper", (0.24, 0.22, 0.16), (B0[0] - 0.06, B0[1] + 0.02, 0.6), "metal_light", bevel=0.012, taper=(1.3, 1.3))
for dx in (-0.08, 0.08):
    k.box(f"hopper_leg_{dx}", (0.035, 0.035, 0.52), (B0[0] - 0.06 + dx, B0[1] + 0.02, 0.29), "metal", bevel=0.006)
k.beam("belt_frame", (B0[0], B0[1], B0[2] - 0.04), (B1[0], B1[1], B1[2] - 0.04), (0.16, 0.05), "metal")
k.beam("belt", B0, B1, (0.12, 0.02), "rubber", bevel=0.004)
for t in (0.45, 0.85):
    x, y, z = (B0[i] + (B1[i] - B0[i]) * t for i in range(3))
    k.box(f"belt_leg_{t}", (0.04, 0.04, z - 0.1), (x, y, (z - 0.1) / 2 + 0.05), "metal", bevel=0.006)
for i in range(3):
    k.box(f"ore_chunk_{i}", (0.08, 0.08, 0.06), (B0[0], B0[1], B0[2] + 0.04), "ore", bevel=0.015, rot=(0, 0, 20 * i),
          group=f"Ore{i}")
    k.pivot(f"Ore{i}", (B0[0], B0[1], B0[2] + 0.04))

# Tas de minerai et quelques blocs tombés
k.dome("ore_pile", 0.3, (0.6, -0.6, 0.05), "ore", segments=9, rings=3, height=0.2)
k.dome("rock_pile", 0.2, (0.22, -0.72, 0.05), "rock", segments=7, rings=2, height=0.12)
for i, (x, y) in enumerate([(0.85, -0.38), (0.78, -0.82), (0.25, -0.45)]):
    k.box(f"ore_bit_{i}", (0.07, 0.07, 0.06), (x, y, 0.08), "ore", bevel=0.015, rot=(0, 0, 30 * i))

# Wagonnet sur rails, devant à gauche
for side in (-1, 1):
    k.box(f"rail_{side}", (0.95, 0.03, 0.03), (-0.42, -0.62 + side * 0.08, 0.065), "metal_light", bevel=0.004)
for i in range(5):
    k.box(f"sleeper_{i}", (0.05, 0.24, 0.025), (-0.85 + i * 0.21, -0.62, 0.055), "concrete", bevel=0.004)
k.box("cart", (0.3, 0.2, 0.15), (-0.5, -0.62, 0.17), "metal", bevel=0.015, taper=(1.12, 1.12))
k.dome("cart_load", 0.12, (-0.5, -0.62, 0.24), "ore", segments=7, rings=2, height=0.07)
for dx in (-0.09, 0.09):
    k.cyl(f"cart_wheel_{dx}", 0.045, 0.24, (-0.5 + dx, -0.62, 0.1), "rubber", rot=(90, 0, 0), segments=8, bevel=0.0)

k.build()
