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

# Wagonnet sur rails, devant à gauche (groupe "rails" : le bassin de résidus prend sa place)
for side in (-1, 1):
    k.box(f"rail_{side}", (0.95, 0.03, 0.03), (-0.42, -0.62 + side * 0.08, 0.065), "metal_light", bevel=0.004, group="rails")
for i in range(5):
    k.box(f"sleeper_{i}", (0.05, 0.24, 0.025), (-0.85 + i * 0.21, -0.62, 0.055), "concrete", bevel=0.004, group="rails")
k.box("cart", (0.3, 0.2, 0.15), (-0.5, -0.62, 0.17), "metal", bevel=0.015, taper=(1.12, 1.12), group="rails")
k.dome("cart_load", 0.12, (-0.5, -0.62, 0.24), "ore", segments=7, rings=2, height=0.07, group="rails")
for dx in (-0.09, 0.09):
    k.cyl(f"cart_wheel_{dx}", 0.045, 0.24, (-0.5 + dx, -0.62, 0.1), "rubber", rot=(90, 0, 0), segments=8, bevel=0.0, group="rails")

# Améliorations (MineModel.cs les montre quand le propriétaire les a achetées) ----------------------------

# Neutre, engins électriques : poteau électrique et ligne vers la salle des machines, borne de recharge allumée.
PX, PY = 0.84, -0.08
k.cyl("pole", 0.035, 1.15, (PX, PY, 0.6), "wood", segments=6, group="upg_neutral")
k.box("pole_arm", (0.34, 0.05, 0.05), (PX, PY, 1.12), "wood", bevel=0.006, group="upg_neutral")
for dx in (-0.14, 0.14):
    k.cyl(f"insulator_{dx}", 0.03, 0.07, (PX + dx, PY, 1.18), "paint_white", segments=6, group="upg_neutral")
k.beam("power_line", (PX - 0.14, PY, 1.2), (MX + 0.2, MY - 0.2, 0.66), 0.025, "rubber", bevel=0.0, group="upg_neutral")
k.box("charger", (0.14, 0.1, 0.26), (PX, PY - 0.2, 0.18), "paint_white", bevel=0.012, group="upg_neutral")
k.box("charger_screen", (0.09, 0.02, 0.07), (PX, PY - 0.255, 0.24), "lamp", bevel=0.0, group="upg_neutral")
k.box("charger_band", (0.145, 0.105, 0.04), (PX, PY - 0.2, 0.1), "team", bevel=0.0, group="upg_neutral")

# Vertueuse, normes de sûreté : garde-corps jaunes autour du puits et le long du convoyeur, panneau de certification.
RL = 0.3
for name, size, at in [("front", (RL * 2, 0.035, 0.035), (HX, HY - RL, 0.32)), ("back", (RL * 2, 0.035, 0.035), (HX, HY + RL, 0.32)),
                       ("left", (0.035, RL * 2, 0.035), (HX - RL, HY, 0.32)), ("right", (0.035, RL * 2, 0.035), (HX + RL, HY, 0.32))]:
    k.box(f"rail_guard_{name}", size, at, "hardhat", bevel=0.0, group="upg_virtuous")
for i, (dx, dy) in enumerate([(-1, -1), (1, -1), (-1, 1), (1, 1)]):
    k.box(f"rail_guard_post_{i}", (0.04, 0.04, 0.3), (HX + dx * RL, HY + dy * RL, 0.17), "hardhat", bevel=0.0, group="upg_virtuous")
k.beam("belt_guard", (B0[0] + 0.02, B0[1] - 0.1, B0[2] + 0.12), (B1[0], B1[1] - 0.1, B1[2] + 0.12), 0.035, "hardhat",
       bevel=0.0, group="upg_virtuous")
for dx in (-0.12, 0.12):
    k.box(f"cert_post_{dx}", (0.035, 0.035, 0.42), (-0.8 + dx, -0.05, 0.25), "metal", bevel=0.0, group="upg_virtuous")
k.box("cert_board", (0.34, 0.03, 0.22), (-0.8, -0.06, 0.42), "paint_white", bevel=0.008, group="upg_virtuous")
k.box("cert_check", (0.12, 0.035, 0.12), (-0.8, -0.075, 0.42), "crop_green", bevel=0.01, rot=(0, 45, 0), group="upg_virtuous")

# Prédatrice, barrage de résidus économique : bassin de boue grise derrière une digue de terre fissurée,
# rempli par un tuyau qui part du convoyeur ; il remplace le wagonnet.
TX, TY, TW, TD = -0.46, -0.6, 0.9, 0.6
k.box("tailings_dike", (TW, TD, 0.14), (TX, TY, 0.1), "soil", bevel=0.02, taper=(0.88, 0.85), group="upg_predatory")
k.box("tailings_mud", (TW - 0.16, TD - 0.14, 0.02), (TX, TY + 0.01, 0.17), "sludge", bevel=0.0, group="upg_predatory")
k.box("tailings_crack", (0.07, 0.06, 0.15), (TX + 0.12, TY - TD / 2 + 0.03, 0.1), "rock_dark", bevel=0.0, rot=(0, 0, 25),
      group="upg_predatory")
k.dome("tailings_leak", 0.13, (TX + 0.14, TY - TD / 2 - 0.06, 0.05), "sludge", segments=7, rings=2, height=0.03,
       group="upg_predatory")
k.beam("tailings_pipe", (B0[0] - 0.02, B0[1] - 0.06, 0.3), (TX + 0.25, TY + 0.1, 0.2), 0.045, "metal_light",
       group="upg_predatory")

k.build(hide=("upg_",))
