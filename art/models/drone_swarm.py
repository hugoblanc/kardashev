"""Nuée de drones : une seule unité à l'écran, faite de sept petits drones qui volent en grappe.

Trait distinctif : c'est la seule unité en morceaux séparés, un nuage de chevrons d'équipe à des hauteurs
différentes (groupes Drone0 à Drone6, que DroneSwarmModel.cs fait tourbillonner et piquer vers la cible au tir).
Chaque chevron a un œil vert, la couleur du Calcul qui paie la Nuée ; au tir, les trois drones de tête crachent
un éclair (groupe Flash).
Axes : l'unité regarde vers +X, Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("drone_swarm")

# (x, y, z, échelle) : une grappe un peu allongée vers l'avant, le plus gros au centre
DRONES = [(0.05, 0.0, 0.52, 1.25), (0.3, 0.12, 0.42, 1.0), (0.22, -0.22, 0.6, 0.95), (-0.18, 0.25, 0.62, 1.0),
          (-0.25, -0.12, 0.4, 0.95), (-0.02, -0.33, 0.36, 0.85), (-0.05, 0.38, 0.44, 0.85)]
chevron = [(0.13, 0.0), (-0.09, 0.11), (-0.04, 0.0), (-0.09, -0.11)]
for i, (x, y, z, s) in enumerate(DRONES):
    g = f"Drone{i}"
    s *= 1.2
    pts = [(px * s, py * s) for px, py in chevron]
    k.extrude(f"d{i}_belly", pts, 0.03 * s, (x, y, z), "anodized", bevel=0.006, rot=(90, 0, 0), group=g)
    k.extrude(f"d{i}_back", [(px * 0.85, py * 0.85) for px, py in pts], 0.025 * s, (x - 0.005, y, z + 0.025 * s), "team",
              bevel=0.006, rot=(90, 0, 0), group=g)
    k.box(f"d{i}_eye", (0.035 * s, 0.035 * s, 0.025 * s), (x + 0.07 * s, y, z + 0.035 * s), "data_glow", bevel=0.004, group=g)
    k.box(f"d{i}_jet", (0.03 * s, 0.05 * s, 0.02 * s), (x - 0.06 * s, y, z + 0.005), "team_glow", bevel=0.0, group=g)
    k.pivot(g, (x, y, z))

# Tirs des trois drones de tête (groupe Flash, montré un instant après le tir)
for i in (0, 1, 2):
    x, y, z, _ = DRONES[i]
    k.sphere(f"flash_{i}", 0.045, (x + 0.24, y, z + 0.02), "flux", segments=6, rings=4, group="Flash")
k.pivot("Flash", (0.3, 0, 0.5))

# La grappe entière grossit autour de son centre : chaque drone doit se lire à la distance de jeu.
k.scale(1.25, (0, 0, 0.45))
k.build(hide=("Flash",))
