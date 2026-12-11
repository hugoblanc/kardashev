"""Réseau de froid (2x2) : une centrale de froid urbain basse, ses gros ventilateurs en toiture et un îlot de fraîcheur.

Hall technique au toit d'équipe avec deux ventilateurs, tour de refroidissement à l'arrière droite et son grand
ventilateur (trois groupes Fan_0, Fan_1, Fan_2 que le jeu fait tourner), conduites calorifugées blanches qui partent
dans le sol vers le quartier, et devant à gauche une ombrière vert d'eau pâle avec bancs, arbre et brumisateurs.
Animé en C# (CoolingModel.cs). Avant : -Y.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402
from palette import MATERIALS  # noqa: E402

# Toile d'ombrière : vert d'eau pâle et désaturé, propre à ce modèle (jamais le bleu d'équipe).
MATERIALS.setdefault("shade_cool", ((0.72, 0.88, 0.88), 0.8, 0.0, 0.0))

k = Kit("cooling")

k.box("plinth", (1.9, 1.9, 0.06), (0, 0, 0.03), "concrete_dark", bevel=0.015)
BASE = 0.06


def fan(i, x, y, z, radius):
    """Ventilateur vu de dessus : virole, grille sombre, quatre pales dans le groupe Fan_i autour de son axe."""
    k.tube(f"shroud_{i}", radius + 0.04, radius, 0.14, (x, y, z + 0.07), "metal_light", segments=16)
    k.cyl(f"well_{i}", radius, 0.02, (x, y, z + 0.02), "metal", segments=16, bevel=0.0)
    k.cyl(f"hub_{i}", radius * 0.22, 0.06, (x, y, z + 0.1), "concrete_dark", segments=8, bevel=0.0, group=f"Fan_{i}")
    for a in (0, 45, 90, 135):
        k.box(f"blade_{i}_{a}", (radius * 1.85, radius * 0.3, 0.015), (x, y, z + 0.1), "paint_white", bevel=0.0,
              rot=(0, 0, a), group=f"Fan_{i}")
    k.pivot(f"Fan_{i}", (x, y, z + 0.1))


# Hall technique, arrière gauche : murs en bardage, bandeau et toit d'équipe -----------------------------
AX, AY, AW, AD, AH = -0.3, 0.42, 1.22, 0.92, 0.52
TOP = BASE + AH
k.box("hall", (AW, AD, AH), (AX, AY, BASE + AH / 2), "cladding", bevel=0.012)
k.box("hall_band", (AW + 0.03, AD + 0.03, 0.06), (AX, AY, TOP - 0.03), "concrete", bevel=0.01)
k.box("hall_roof", (AW - 0.05, AD - 0.05, 0.03), (AX, AY, TOP + 0.01), "team", bevel=0.0)
hf = AY - AD / 2
for i, x in enumerate((AX - 0.42, AX + 0.42)):
    k.box(f"louvre_{i}", (0.3, 0.02, 0.22), (x, hf - 0.008, BASE + 0.24), "concrete_dark", bevel=0.0)
    for j in range(3):
        k.box(f"louvre_{i}_{j}", (0.3, 0.035, 0.025), (x, hf - 0.015, BASE + 0.16 + j * 0.07), "metal_light", bevel=0.0)
k.box("hall_door", (0.26, 0.02, 0.34), (AX, hf - 0.008, BASE + 0.17), "metal", bevel=0.0)
k.box("hall_sign", (0.4, 0.025, 0.08), (AX, hf - 0.012, BASE + 0.42), "team", bevel=0.004)
fan(0, AX - 0.3, AY + 0.04, TOP + 0.02, 0.2)
fan(1, AX + 0.2, AY + 0.04, TOP + 0.02, 0.2)

# Tour de refroidissement, arrière droite : plus haute, un grand ventilateur au sommet -------------------
TX, TY, TW, TH = 0.58, 0.5, 0.62, 0.92
TTOP = BASE + TH
k.box("tower", (TW, TW, TH), (TX, TY, BASE + TH / 2), "concrete", bevel=0.014)
k.box("tower_band", (TW + 0.04, TW + 0.04, 0.08), (TX, TY, TTOP - 0.04), "team", bevel=0.012)
for j in range(4):
    k.box(f"tower_slat_{j}", (TW - 0.12, 0.03, 0.04), (TX, TY - TW / 2 - 0.012, BASE + 0.32 + j * 0.1), "concrete_dark",
          bevel=0.0)
    k.box(f"tower_slat_s_{j}", (0.03, TW - 0.12, 0.04), (TX + TW / 2 + 0.012, TY, BASE + 0.32 + j * 0.1),
          "concrete_dark", bevel=0.0)
fan(2, TX, TY, TTOP, 0.25)

# Conduites calorifugées : deux tubes blancs cerclés, du hall au regard enterré devant à droite -------------
for n, (px, pz) in enumerate(((0.3, BASE + 0.1), (0.44, BASE + 0.1))):
    k.beam(f"pipe_{n}", (px, hf + 0.15, pz), (px, -0.62, pz), 0.08, "paint_white", bevel=0.0)
    for j, y in enumerate((-0.05, -0.32, -0.55)):
        k.cyl(f"pipe_ring_{n}_{j}", 0.05, 0.03, (px, y, pz), "metal_light", segments=10, bevel=0.0, rot=(90, 0, 0))
k.box("pipe_rack", (0.34, 0.05, 0.04), (0.37, -0.32, BASE + 0.03), "metal", bevel=0.0)
k.box("manhole", (0.36, 0.26, 0.08), (0.37, -0.72, BASE + 0.04), "concrete", bevel=0.012)
k.box("manhole_lid", (0.2, 0.14, 0.02), (0.37, -0.74, BASE + 0.09), "metal", bevel=0.0)
k.box("valve", (0.08, 0.08, 0.12), (0.37, -0.16, BASE + 0.2), "metal", bevel=0.0)
k.torus("valve_wheel", 0.05, 0.012, (0.37, -0.16, BASE + 0.27), "safety_orange", segments=10, sides=4)

# Îlot de fraîcheur, devant à gauche : ombrière sur quatre poteaux, bancs, arbre, brumisateurs ---------------
SX, SY = -0.48, -0.5
for sx in (-1, 1):
    for sy in (-1, 1):
        k.cyl(f"shade_post_{sx}_{sy}", 0.022, 0.5, (SX + sx * 0.34, SY + sy * 0.28, BASE + 0.25), "metal_light",
              segments=6, bevel=0.0)
k.box("shade", (0.84, 0.7, 0.035), (SX, SY, BASE + 0.52), "shade_cool", bevel=0.01, rot=(6, 0, 0))
k.box("shade_edge", (0.86, 0.05, 0.05), (SX, SY - 0.35, BASE + 0.49), "team", bevel=0.008)
for i, y in enumerate((SY - 0.12, SY + 0.14)):
    k.box(f"bench_{i}", (0.42, 0.1, 0.03), (SX - 0.06, y, BASE + 0.1), "wood_light", bevel=0.006)
    for x in (SX - 0.22, SX + 0.1):
        k.box(f"bench_leg_{i}_{x}", (0.03, 0.08, 0.09), (x, y, BASE + 0.045), "metal", bevel=0.0)
for i, (x, y) in enumerate(((SX + 0.4, SY - 0.38), (SX - 0.4, SY - 0.38))):
    k.cyl(f"mist_post_{i}", 0.02, 0.4, (x, y, BASE + 0.2), "metal_light", segments=6, bevel=0.0)
    k.sphere(f"mist_{i}", 0.07, (x, y, BASE + 0.44), "ice", segments=8, rings=4, scale=(1.3, 1.3, 0.8))
k.cyl("trunk", 0.03, 0.3, (-0.85, -0.04, BASE + 0.15), "wood", segments=6, bevel=0.0)
k.sphere("crown", 0.17, (-0.85, -0.04, BASE + 0.4), "leaves", segments=8, rings=5, scale=(1, 1, 1.1))

k.build()
