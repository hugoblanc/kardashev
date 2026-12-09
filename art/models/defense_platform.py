"""Plateforme de défense (3x3) : la tourelle fixe de l'orbite, posée par un Cargo.

Trait distinctif vu de dessus : un pont hexagonal nacré cerclé d'équipe, trois pylônes émetteurs de bouclier aux
coins (triangle de feux d'équipe) et, au centre, une grosse tourelle laser jumelée à capot d'équipe (groupe Gun,
qui vise sa cible ou balaie lentement le ciel) ; éclair de tir (Flash).
Axes : +X à droite de l'écran (la tourelle au repos regarde +X), +Y vers le fond, Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("defense_platform")

# Pont hexagonal : quille conique, caisson, bandeau d'équipe, dessus nacré, feux de pont
k.cyl("keel", 0.7, 0.16, (0, 0, 0.1), "metal", top=1.2, segments=6, bevel=0.0, rot=(0, 0, 30))
k.cyl("deck_box", 1.3, 0.16, (0, 0, 0.26), "metal_light", segments=6, bevel=0.015, rot=(0, 0, 30))
k.cyl("deck_band", 1.36, 0.07, (0, 0, 0.3), "team", segments=6, bevel=0.0, rot=(0, 0, 30))
k.cyl("deck_top", 1.2, 0.05, (0, 0, 0.365), "pearl", segments=6, bevel=0.01, rot=(0, 0, 30))
k.cyl("deck_ring", 0.62, 0.03, (0, 0, 0.4), "metal_light", segments=16, bevel=0.0)

# Trois pylônes émetteurs de bouclier aux coins, coiffés d'équipe, feu au sommet
for i in range(3):
    a = math.radians(90 + 120 * i)
    x, y = math.cos(a) * 1.02, math.sin(a) * 1.02
    k.box(f"pylon_{i}", (0.2, 0.2, 0.62), (x, y, 0.7), "paint_white", bevel=0.02, rot=(0, 0, math.degrees(a)), taper=(0.7, 0.7))
    k.box(f"pylon_cap_{i}", (0.2, 0.2, 0.08), (x, y, 1.03), "team", bevel=0.015, rot=(0, 0, math.degrees(a)))
    k.sphere(f"pylon_light_{i}", 0.07, (x, y, 1.12), "team_glow", segments=8, rings=4)
    k.beam(f"pylon_feed_{i}", (math.cos(a) * 0.62, math.sin(a) * 0.62, 0.42), (x * 0.92, y * 0.92, 0.42), 0.06, "metal")

# Tourelle laser jumelée (groupe Gun) : couronne, caisson à capot d'équipe, deux canons longs, radiateurs, capteur
GZ = 0.42
k.cyl("gun_ring", 0.5, 0.14, (0, 0, GZ + 0.07), "metal", segments=12, bevel=0.01, group="Gun")
k.box("gun_house", (0.84, 0.64, 0.28), (0.02, 0, GZ + 0.28), "metal_light", bevel=0.03, group="Gun", taper=(0.85, 0.85))
k.box("gun_hood", (0.72, 0.58, 0.06), (0.04, 0, GZ + 0.44), "team", bevel=0.02, group="Gun")
for s in (-1, 1):
    k.cyl(f"barrel_{s}", 0.06, 1.0, (0.88, s * 0.15, GZ + 0.27), "steel_edge", segments=8, bevel=0.0, rot=(0, 90, 0), group="Gun")
    k.cyl(f"lens_{s}", 0.08, 0.08, (1.4, s * 0.15, GZ + 0.27), "team_glow", segments=8, bevel=0.0, rot=(0, 90, 0), group="Gun")
    k.box(f"radiator_{s}", (0.36, 0.04, 0.24), (-0.5, s * 0.22, GZ + 0.33), "paint_white", bevel=0.008, group="Gun")
k.cyl("sensor_mast", 0.03, 0.2, (-0.12, 0, GZ + 0.54), "metal_light", segments=6, bevel=0.0, group="Gun")
k.dome("sensor", 0.1, (-0.12, 0, GZ + 0.62), "glass", segments=10, rings=2, group="Gun")
k.pivot("Gun", (0, 0, GZ))
FX = 1.52
k.sphere("flash", 0.13, (FX, 0, GZ + 0.27), "muzzle_flash", segments=8, rings=4, scale=(1.6, 1.4, 1), group="Flash")
k.pivot("Flash", (FX, 0, GZ + 0.27))
k.parent("Flash", "Gun")

k.build(hide=("Flash",))
