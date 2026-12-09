"""Graine d'essaim : la semence de l'essaim de Dyson, construite au Dock orbital et envoyée vers le Soleil, où elle
devient une Forge stellaire et deux Segments d'essaim.

Trait distinctif vu de dessus : un bourgeon, six pétales miroirs repliés autour d'un cœur d'équipe dont seule la
pointe lumineuse (Flux) dépasse, posé sur un anneau de propulsion. Le bourgeon (groupe Bud) tourne lentement sur
lui-même (SwarmSeedModel.cs). Vue surtout en icône dans la file du Dock orbital.
Axes : +X vers l'avant, Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("swarm_seed")
Z = 0.2          # bas du bourgeon
B = "Bud"

# Anneau de propulsion et tuyères sous le bourgeon
k.torus("ring", 0.2, 0.035, (0, 0, Z), "steel_edge", segments=16, sides=5)
k.cyl("base", 0.16, 0.08, (0, 0, Z - 0.02), "metal_light", top=0.12, segments=12, bevel=0.01)
for i in range(3):
    a = math.radians(120 * i + 30)
    k.cyl(f"nozzle_{i}", 0.035, 0.08, (math.cos(a) * 0.12, math.sin(a) * 0.12, Z - 0.09), "team_glow", top=0.02, segments=6, bevel=0.0)

# Cœur d'équipe en œuf, pointe de Flux
k.sphere("core", 0.17, (0, 0, Z + 0.2), "team", segments=12, rings=8, scale=(1, 1, 1.35), group=B)
k.sphere("tip", 0.055, (0, 0, Z + 0.43), "flux", segments=8, rings=4, group=B)

# Six pétales miroirs repliés, bordés d'équipe, qui laissent voir le cœur entre eux
for i in range(6):
    a = math.radians(60 * i)
    c, s = math.cos(a), math.sin(a)
    tx, ty = -s, c
    w = 0.07

    def p(r, z, t):
        return (c * r + tx * t, s * r + ty * t, z)

    pts = [p(0.15, Z + 0.02, -w), p(0.15, Z + 0.02, w), p(0.23, Z + 0.18, -w * 1.3), p(0.23, Z + 0.18, w * 1.3),
           p(0.11, Z + 0.4, 0), p(0.19, Z + 0.02, -w), p(0.19, Z + 0.02, w), p(0.25, Z + 0.18, 0)]
    k.hull(f"petal_{i}", pts, (0, 0, 0), "mirror", bevel=0.0, group=B)
    k.beam(f"petal_rib_{i}", p(0.2, Z + 0.03, 0), p(0.15, Z + 0.36, 0), 0.045, "team", bevel=0.0, group=B)

k.pivot(B, (0, 0, Z))
k.build()
