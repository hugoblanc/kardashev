"""Habitat orbital (3x3) : le logement de l'équipage de la flotte en orbite (+20 de population).

Trait distinctif vu de dessus : une roue d'habitation dressée face à la caméra (le Dock orbital, lui, a un grand
anneau couché), percée de hublots éclairés, avec quatre modules d'équipe, autour d'un moyeu couché qui pointe un mât
d'amarrage vers la caméra ; deux ailes solaires dépassent derrière la roue.
La roue (groupe Wheel) tourne lentement autour du moyeu quand l'habitat est habité (OrbitalHabitatModel.cs).
Axes : +X à droite de l'écran, +Y vers le fond (la caméra regarde depuis -Y), Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("orbital_habitat")

HZ = 1.2  # hauteur de l'axe de la roue
WR = 0.95  # rayon de la roue

# Moyeu couché selon Y : coque nacrée, bandeaux d'équipe, cloison arrière en feuille d'or
k.cyl("hub", 0.25, 1.3, (0, 0.05, HZ), "pearl", segments=12, bevel=0.01, rot=(90, 0, 0))
for i, y in enumerate((-0.32, 0.36)):
    k.cyl(f"hub_band_{i}", 0.27, 0.09, (0, y, HZ), "team", segments=12, bevel=0.0, rot=(90, 0, 0))
k.cyl("hub_aft", 0.22, 0.08, (0, 0.74, HZ), "gold_foil", segments=12, bevel=0.0, rot=(90, 0, 0))

# Roue d'habitation dressée (groupe Wheel) : tore nacré, rayons, hublots éclairés et modules d'équipe
k.torus("wheel", WR, 0.13, (0, 0, HZ), "pearl", segments=32, sides=8, rot=(90, 0, 0), group="Wheel")
k.cyl("wheel_collar", 0.3, 0.16, (0, 0, HZ), "metal_light", segments=12, bevel=0.01, rot=(90, 0, 0), group="Wheel")
for i in range(4):
    a = math.pi / 2 * i
    c, s = math.cos(a), math.sin(a)
    k.beam(f"spoke_{i}", (c * 0.28, 0, HZ + s * 0.28), (c * (WR - 0.1), 0, HZ + s * (WR - 0.1)), (0.07, 0.06), "metal_light",
           group="Wheel")
for i in range(4):
    a = math.pi / 2 * i + math.pi / 4
    k.box(f"pod_{i}", (0.3, 0.34, 0.24), (math.cos(a) * WR, 0, HZ + math.sin(a) * WR), "team", bevel=0.03,
          rot=(0, -math.degrees(a) + 90, 0), group="Wheel")
for i in range(16):
    if i % 4 == 2:
        continue  # la place d'un module d'équipe
    a = math.pi / 8 * i + math.pi / 4
    k.box(f"window_{i}", (0.1, 0.03, 0.06), (math.cos(a) * WR, -0.13, HZ + math.sin(a) * WR), "window_lit", bevel=0.0,
          rot=(0, -math.degrees(a) + 90, 0), group="Wheel")
k.pivot("Wheel", (0, 0, HZ))

# Mât d'amarrage vers la caméra : poutre, collier d'équipe, feux de guidage
k.cyl("mast", 0.07, 0.62, (0, -0.92, HZ), "metal_light", segments=8, bevel=0.0, rot=(90, 0, 0))
k.cyl("collar", 0.15, 0.14, (0, -1.27, HZ), "team", segments=12, bevel=0.01, rot=(90, 0, 0))
k.cyl("collar_mouth", 0.1, 0.04, (0, -1.35, HZ), "metal", segments=12, bevel=0.0, rot=(90, 0, 0))
for i, y in enumerate((-0.75, -1.0)):
    k.box(f"guide_{i}", (0.2, 0.05, 0.05), (0, y, HZ + 0.08), "lamp", bevel=0.01)

# Ailes solaires derrière la roue, sur une poutre transversale ; balise d'équipe au bout du moyeu
k.beam("truss", (-1.42, 0.6, HZ), (1.42, 0.6, HZ), (0.08, 0.07), "metal_light")
for s in (-1, 1):
    k.box(f"wing_{s}", (0.5, 0.56, 0.03), (s * 1.18, 0.6, HZ), "solar", bevel=0.006)
    k.box(f"wing_rim_{s}", (0.06, 0.6, 0.05), (s * 1.44, 0.6, HZ), "team", bevel=0.008)
k.cyl("beacon_mast", 0.03, 0.42, (0, 0.6, HZ + 0.4), "metal_light", segments=6, bevel=0.0)
k.sphere("beacon", 0.06, (0, 0.6, HZ + 0.63), "team_glow", segments=8, rings=4)

k.build()
