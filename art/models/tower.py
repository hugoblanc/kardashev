"""Tourelle de défense (2x2) : un fortin en béton de 2025 coiffé d'une tourelle à canons jumelés.

Socle évasé en béton entouré de sacs de sable, fût octogonal percé de meurtrières sombres (l'abri des ouvriers et des
fantassins), coursive à garde-corps, et en haut la tourelle (groupe Gun) : couronne, caisson à capot d'équipe, deux
canons et un projecteur. Éclair de tir (Flash), feu de veille (Beacon), drapeau d'équipe (Flag) sur un mât.
Trait de silhouette vu de dessus : le capot d'équipe carré et ses deux canons qui dépassent du fût rond.
Animé en C# (TowerModel.cs). Le modèle regarde vers +X, canons compris.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("tower")

# Dalle et socle évasé ------------------------------------------------------------------------------
k.box("slab", (1.9, 1.9, 0.06), (0, 0, 0.03), "concrete_dark", bevel=0.015)
k.cyl("plinth", 0.78, 0.32, (0, 0, 0.22), "concrete_dark", top=0.66, segments=8, bevel=0.02, rot=(0, 0, 22.5))

# Sacs de sable en arc devant et sur les côtés : la ligne de défense lisible d'en haut
for i in range(15):
    a = math.radians(-126 + i * 18)
    r = 0.86
    k.box(f"sandbag_{i}", (0.2, 0.13, 0.09), (r * math.cos(a), r * math.sin(a), 0.1), "olive", bevel=0.03,
          rot=(0, 0, math.degrees(a) + 90))
    if i % 2 == 0:
        k.box(f"sandbag_top_{i}", (0.18, 0.12, 0.08), (r * math.cos(a), r * math.sin(a), 0.18), "olive_dark", bevel=0.03,
              rot=(0, 0, math.degrees(a) + 90))

# Fût octogonal avec meurtrières, bandeau d'équipe ------------------------------------------------------
SHAFT_TOP = 1.12
k.cyl("shaft", 0.52, SHAFT_TOP - 0.38, (0, 0, (0.38 + SHAFT_TOP) / 2), "concrete", top=0.48, segments=8, bevel=0.02,
      rot=(0, 0, 22.5))
for i in range(8):
    a = math.radians(i * 45)
    r = 0.5
    k.box(f"slit_{i}", (0.03, 0.22, 0.06), (r * math.cos(a), r * math.sin(a), 0.7), "asphalt", bevel=0.0,
          rot=(0, 0, math.degrees(a)))
k.box("door", (0.04, 0.24, 0.3), (-0.53, 0, 0.53), "metal", bevel=0.01)
k.cyl("band", 0.54, 0.08, (0, 0, 0.92), "team", top=0.53, segments=8, bevel=0.0, rot=(0, 0, 22.5))

# Coursive : dalle en porte-à-faux et garde-corps ---------------------------------------------------------
k.cyl("deck", 0.66, 0.07, (0, 0, SHAFT_TOP + 0.035), "concrete_dark", segments=8, bevel=0.015, rot=(0, 0, 22.5))
for i in range(8):
    a = math.radians(i * 45 + 22.5)
    r = 0.6
    k.cyl(f"post_{i}", 0.018, 0.16, (r * math.cos(a), r * math.sin(a), SHAFT_TOP + 0.15), "metal_light", segments=6, bevel=0.0)
k.torus("rail", 0.6, 0.016, (0, 0, SHAFT_TOP + 0.23), "metal_light", segments=16, sides=4)

# Tourelle (groupe Gun) : couronne, caisson, capot d'équipe, deux canons, projecteur ----------------------------
GZ = SHAFT_TOP + 0.07
k.cyl("gun_ring", 0.36, 0.1, (0, 0, GZ + 0.05), "metal", segments=12, bevel=0.01, group="Gun")
k.box("gun_house", (0.62, 0.52, 0.26), (0.02, 0, GZ + 0.23), "metal_light", bevel=0.03, group="Gun", taper=(0.85, 0.85))
k.box("gun_hood", (0.54, 0.48, 0.06), (0.03, 0, GZ + 0.38), "team", bevel=0.02, group="Gun")
k.box("gun_mantlet", (0.1, 0.36, 0.16), (0.34, 0, GZ + 0.22), "metal", bevel=0.02, group="Gun")
for s in (-1, 1):
    k.cyl(f"barrel_{s}", 0.04, 0.62, (0.66, s * 0.1, GZ + 0.22), "steel_edge", segments=8, bevel=0.0, rot=(0, 90, 0), group="Gun")
    k.cyl(f"brake_{s}", 0.055, 0.08, (0.95, s * 0.1, GZ + 0.22), "metal", segments=8, bevel=0.0, rot=(0, 90, 0), group="Gun")
k.box("ammo_box", (0.18, 0.22, 0.14), (-0.3, 0.12, GZ + 0.2), "olive", bevel=0.015, group="Gun")
k.cyl("searchlight", 0.07, 0.1, (-0.12, -0.17, GZ + 0.43), "metal", segments=8, bevel=0.0, rot=(0, 90, 0), group="Gun")
k.cyl("searchlight_lens", 0.055, 0.02, (-0.06, -0.17, GZ + 0.43), "lamp", segments=8, bevel=0.0, rot=(0, 90, 0), group="Gun")
k.pivot("Gun", (0, 0, GZ))

FX = 1.03
k.sphere("flash", 0.1, (FX, 0, GZ + 0.22), "muzzle_flash", segments=8, rings=4, scale=(1.8, 2.6, 1), group="Flash")
k.pivot("Flash", (FX, 0, GZ + 0.22))
k.parent("Flash", "Gun")

# Mât, drapeau d'équipe et feu de veille, à l'arrière --------------------------------------------------------
MX, MY = -0.62, -0.62
k.cyl("mast", 0.025, 1.5, (MX, MY, 0.81), "metal_light", segments=6, bevel=0.0)
k.box("flag", (0.32, 0.02, 0.2), (MX + 0.17, MY, 1.42), "team", bevel=0.0, group="Flag")
k.pivot("Flag", (MX, MY, 1.42))
k.sphere("beacon", 0.045, (MX, MY, 1.6), "beacon", segments=8, rings=4, group="Beacon")

k.build(hide=("Flash",))
