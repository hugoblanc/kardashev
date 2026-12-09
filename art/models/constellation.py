"""Constellation : trois satellites d'observation en formation, immobiles en orbite basse, qui révèlent un secteur de la Terre.

Trait distinctif vu de dessus : un trèfle de trois petits satellites autour d'un centre vide, reliés par un triangle
de liaisons laser ; chacun est un cube d'équipe entre deux grandes ailes solaires bordées d'équipe, avec une antenne
parabolique tournée vers la Terre (dessous) et une balise d'équipe sur le dos. La formation entière (groupe Formation)
tourne lentement autour de son centre (ConstellationModel.cs), chaque satellite gardant ses ailes tangentes au cercle.
Style de l'orbite (âge 2) : nacre, feuille d'or, cellules solaires ; pas la céramique de l'âge 3.
Axes : +X vers l'avant, Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("constellation")
H = 0.45   # hauteur de la formation
R = 0.3    # rayon de la formation
F = "Formation"

# Liaisons laser entre les trois satellites
pts = [(math.cos(math.radians(90 + 120 * i)) * R, math.sin(math.radians(90 + 120 * i)) * R) for i in range(3)]
for i in range(3):
    (ax, ay), (bx, by) = pts[i], pts[(i + 1) % 3]
    k.beam(f"link_{i}", (ax, ay, H + 0.02), (bx, by, H + 0.02), 0.014, "team_glow", bevel=0.0, group=F)

for i, (cx, cy) in enumerate(pts):
    a = math.radians(90 + 120 * i)
    deg = math.degrees(a)
    tx, ty = -math.sin(a), math.cos(a)   # tangente : axe des ailes
    # Corps : cube d'équipe sur une base en feuille d'or
    k.box(f"body_{i}", (0.13, 0.13, 0.09), (cx, cy, H + 0.025), "team", bevel=0.014, rot=(0, 0, deg), group=F)
    k.box(f"foil_{i}", (0.12, 0.12, 0.05), (cx, cy, H - 0.045), "gold_foil", bevel=0.01, rot=(0, 0, deg), group=F)
    # Antenne parabolique sous le ventre, tournée vers la Terre ; mât et balise sur le dos
    k.cyl(f"dish_{i}", 0.06, 0.025, (cx, cy, H - 0.085), "paint_white", top=0.025, segments=10, bevel=0.0, group=F)
    k.cyl(f"mast_{i}", 0.01, 0.09, (cx, cy, H + 0.11), "steel_edge", segments=5, bevel=0.0, group=F)
    k.sphere(f"beacon_{i}", 0.028, (cx, cy, H + 0.16), "team_glow", segments=6, rings=4, group=F)
    # Ailes solaires de part et d'autre, tangentes à la formation, bordées d'équipe
    for s in (-1, 1):
        k.beam(f"arm_{i}_{s}", (cx + tx * s * 0.06, cy + ty * s * 0.06, H + 0.025), (cx + tx * s * 0.1, cy + ty * s * 0.1, H + 0.025),
               0.02, "metal_light", bevel=0.0, group=F)
        k.box(f"wing_{i}_{s}", (0.13, 0.23, 0.02), (cx + tx * s * 0.22, cy + ty * s * 0.22, H + 0.027), "solar", bevel=0.004,
              rot=(0, 0, deg), group=F)
        # Cadre blanc sous les cellules : sans lui, les ailes sombres disparaissent sur le fond de l'espace
        k.box(f"wing_frame_{i}_{s}", (0.165, 0.26, 0.014), (cx + tx * s * 0.22, cy + ty * s * 0.22, H + 0.02), "paint_white", bevel=0.004,
              rot=(0, 0, deg), group=F)
        k.box(f"wing_rim_{i}_{s}", (0.16, 0.035, 0.024), (cx + tx * s * 0.355, cy + ty * s * 0.355, H + 0.025), "team", bevel=0.005,
              rot=(0, 0, deg), group=F)
        k.box(f"wing_spar_{i}_{s}", (0.03, 0.24, 0.022), (cx + tx * s * 0.22, cy + ty * s * 0.22, H + 0.025), "team", bevel=0.004,
              rot=(0, 0, deg), group=F)

k.pivot(F, (0, 0, H))
k.build()
