"""Voile photonique : le pillard du système, poussé par la lumière, qui rase les Segments d'essaim.

Trait distinctif vu de dessus : un grand carré de voile posé en losange, quatre pans alternés or et couleur
d'équipe (un moulinet), tenus par deux espars en croix ; la nacelle est minuscule sous le moyeu. La voile
(groupe Sail) tourne sur son mât et s'incline en vol ; un petit émetteur sous la nacelle (Gun) tire, avec son éclair (Flash).
Dessinée à sa hauteur de vol (H) ; groupe Body pour le flottement.
Axes : l'unité regarde vers +X, Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("solar_sail")
H = 0.35
B = "Body"
SZ = H + 0.28  # hauteur de la voile
R = 0.5        # demi-diagonale de la voile

# Nacelle : capsule anodisée, bande d'équipe, émetteur dessous
k.sphere("pod", 0.09, (0, 0, H + 0.06), "anodized", segments=8, rings=5, scale=(1.5, 1, 0.8), group=B)
k.cyl("pod_band", 0.095, 0.04, (0, 0, H + 0.08), "team", segments=8, bevel=0.0, group=B)
k.cyl("mast", 0.02, 0.22, (0, 0, H + 0.17), "steel_edge", segments=6, bevel=0.0, group=B)

# Voile : quatre pans triangulaires alternés, espars en croix, ralingues tendues au bord
corners = [(R, 0), (0, R), (-R, 0), (0, -R)]
for i in range(4):
    a, b = corners[i], corners[(i + 1) % 4]
    mat = "team" if i % 2 == 0 else "mirror"
    pts = [(0, 0, 0.012), (a[0], a[1], 0.012), (b[0], b[1], 0.012), (0, 0, -0.012), (a[0], a[1], -0.012), (b[0], b[1], -0.012)]
    k.hull(f"panel_{i}", pts, (0, 0, SZ), mat, bevel=0.0, group="Sail")
for (ax, ay), (bx, by) in (((R, 0), (-R, 0)), ((0, R), (0, -R))):
    k.beam(f"spar_{ax}_{ay}", (ax * 1.04, ay * 1.04, SZ + 0.02), (bx * 1.04, by * 1.04, SZ + 0.02), 0.03, "steel_edge", group="Sail")
for i in range(4):
    a, b = corners[i], corners[(i + 1) % 4]
    k.beam(f"edge_{i}", (a[0], a[1], SZ + 0.015), (b[0], b[1], SZ + 0.015), 0.018, "anodized", bevel=0.0, group="Sail")
k.sphere("hub", 0.06, (0, 0, SZ + 0.03), "flux", segments=8, rings=4, group="Sail")
k.pivot("Sail", (0, 0, SZ))
k.parent("Sail", B)

# Émetteur sous la nacelle
GX, GZ = 0.08, H + 0.02
k.cyl("gun", 0.025, 0.14, (GX + 0.06, 0, GZ), "steel_edge", segments=6, bevel=0.0, rot=(0, 90, 0), group="Gun")
k.pivot("Gun", (GX, 0, GZ))
k.parent("Gun", B)
k.sphere("flash", 0.04, (GX + 0.16, 0, GZ), "flux", segments=6, rings=4, group="Flash")
k.pivot("Flash", (GX + 0.16, 0, GZ))
k.parent("Flash", "Gun")

k.pivot(B, (0, 0, H))
k.build(hide=("Flash",))
