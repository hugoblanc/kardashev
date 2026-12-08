"""Segment d'essaim (2x2) : un capteur de l'essaim de Dyson, posé sur l'anneau de captage.

On en voit des dizaines côte à côte : le modèle reste sobre (budget bas, six matériaux).
Trait distinctif vu de dessus, repris de la maquette validée par Hugo : un miroir hexagonal doré, la chose la plus
claire de l'anneau après le Soleil, sur un cadre carré aux couleurs de l'équipe. Le miroir (groupe Mirror) oscille
doucement quand le Segment capte, et s'immobilise pendant une grève (SwarmSegmentModel.cs).
Axes : +X à droite de l'écran, +Y vers le fond, Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("swarm_segment")

# Cadre d'équipe et plateau anodisé qui flottent sur l'anneau
S, W = 1.78, 0.2
k.box("plate", (1.5, 1.5, 0.08), (0, 0, 0.16), "anodized", bevel=0.015)
for i, (x, y, sx, sy) in enumerate([(0, (S - W) / 2, S, W), (0, -(S - W) / 2, S, W),
                                    ((S - W) / 2, 0, W, S - 2 * W), (-(S - W) / 2, 0, W, S - 2 * W)]):
    k.box(f"frame_{i}", (sx, sy, 0.1), (x, y, 0.22), "team", bevel=0.015)
for i, (x, y) in enumerate([(1, 1), (1, -1), (-1, 1), (-1, -1)]):
    k.box(f"corner_{i}", (0.14, 0.14, 0.05), (x * (S - W) / 2, y * (S - W) / 2, 0.29), "team_glow", bevel=0.01)

# Moyeu : colonne anodisée et nœud de Flux qui reçoit la lumière
k.cyl("hub", 0.2, 0.42, (0, 0, 0.41), "anodized", top=0.14, segments=6, bevel=0.012)
k.beam("feed", (0.0, 0.0, 0.25), (0.62, -0.62, 0.25), 0.06, "steel_edge")
k.sphere("feed_node", 0.08, (0.62, -0.62, 0.3), "flux", segments=8, rings=4)

# Miroir hexagonal, légèrement tourné vers la caméra pour qu'on voie sa face dorée
TILT = 14
k.cyl("mirror", 0.8, 0.05, (0, 0, 0.72), "mirror", segments=6, bevel=0.012, rot=(TILT, 0, 0), group="Mirror")
k.cyl("mirror_back", 0.84, 0.05, (0, 0, 0.68), "anodized", segments=6, bevel=0.01, rot=(TILT, 0, 0), group="Mirror")
for i in range(3):
    a = math.radians(30 + 60 * i)
    k.beam(f"rib_{i}", (math.cos(a) * 0.78, math.sin(a) * 0.78 * math.cos(math.radians(TILT)), 0.75 + math.sin(a) * 0.78 * math.sin(math.radians(TILT))),
           (-math.cos(a) * 0.78, -math.sin(a) * 0.78 * math.cos(math.radians(TILT)), 0.75 - math.sin(a) * 0.78 * math.sin(math.radians(TILT))),
           (0.03, 0.02), "anodized", bevel=0.0, group="Mirror")
k.pivot("Mirror", (0, 0, 0.7))

# Améliorations (SwarmSegmentModel.cs les montre quand le propriétaire les a achetées) ---------------------------

# Neutre, miroirs autonettoyants : un bras balai posé en travers du miroir.
k.beam("upg_n_wiper", (-0.7, -0.15, 0.86), (0.7, 0.2, 0.84), (0.07, 0.04), "safety_orange", bevel=0.0, group="upg_neutral")

# Vertueuse, orbites inclinées : un anneau de petits miroirs incliné autour du capteur.
k.torus("upg_v_ring", 0.93, 0.03, (0, 0, 0.62), "ceramic", segments=18, sides=4, rot=(0, 22, 0), group="upg_virtuous")

# Prédatrice, rideau de lumière : deux grands volets sombres dressés sur les côtés, qui font de l'ombre au voisin.
for s in (-1, 1):
    k.box(f"upg_p_vane_{s}", (0.06, 1.3, 0.75), (s * 0.84, 0, 0.75), "metal_light", bevel=0.01, rot=(0, s * 12, 0), group="upg_predatory")

k.build(hide=("upg_",))
