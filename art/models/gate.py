"""Porte (1x1) : la porte d'un mur en béton préfabriqué, deux piliers et deux battants d'acier.

Deux piliers carrés au bord de la case, le long du mur (axe X), plus hauts que le mur, coiffés d'un feu et d'un bandeau
d'équipe, reliés en haut par un linteau où flotte un fanion d'équipe. Entre eux, deux battants grillagés (LeafL et
LeafR), chacun pivotant sur son pilier : le jeu les ouvre vers l'intérieur quand une unité du même camp passe
(GateModel.cs). Ouverte, la porte se lit d'un coup d'oeil : le passage est vide et les battants sont rabattus.
Le modèle suit un mur orienté selon X ; le jeu le tourne d'un quart de tour pour un mur selon Y.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("gate")

H = 0.82
PX = 0.41  # centre des piliers
PW = 0.18  # côté des piliers
PH = 1.18

k.box("sill", (0.66, 0.34, 0.03), (0, 0, 0.015), "asphalt", bevel=0.005)
for s, name in ((-1, "left"), (1, "right")):
    x = s * PX
    k.box(f"pillar_{name}", (PW, 0.36, PH), (x, 0, PH / 2), "concrete", bevel=0.015)
    k.box(f"pillar_{name}_cap", (PW + 0.04, 0.4, 0.06), (x, 0, PH + 0.03), "concrete_dark", bevel=0.012)
    k.box(f"pillar_{name}_band", (PW + 0.01, 0.37, 0.1), (x, 0, H - 0.05), "team", bevel=0.004)
    k.cyl(f"pillar_{name}_lamp", 0.035, 0.05, (x, 0, PH + 0.085), "beacon", segments=8, bevel=0.0)

# Linteau et fanion d'équipe.
k.box("lintel", (2 * PX + PW, 0.12, 0.08), (0, 0, PH - 0.06), "metal", bevel=0.01)
k.box("pennant", (0.22, 0.015, 0.16), (0, 0.065, PH - 0.2), "team", bevel=0.0)

# Battants : un cadre d'acier et des barreaux ; chacun tourne autour de l'axe vertical de son pilier.
INNER = PX - PW / 2  # face intérieure des piliers
LEAF = INNER  # chaque battant couvre la moitié du passage
LZ = 0.06
LH = H - 0.04
for s, group in ((-1, "LeafL"), (1, "LeafR")):
    hinge = s * INNER
    cx = hinge - s * LEAF / 2
    k.box(f"{group}_top", (LEAF, 0.05, 0.05), (cx, 0, LZ + LH - 0.025), "metal", bevel=0.006, group=group)
    k.box(f"{group}_bottom", (LEAF, 0.05, 0.06), (cx, 0, LZ + 0.03), "metal", bevel=0.006, group=group)
    k.box(f"{group}_stile", (0.05, 0.05, LH), (hinge - s * 0.025, 0, LZ + LH / 2), "metal", bevel=0.006, group=group)
    k.box(f"{group}_meet", (0.04, 0.05, LH), (s * 0.02, 0, LZ + LH / 2), "metal_light", bevel=0.006, group=group)
    for i in range(4):
        x = hinge - s * (0.07 + i * (LEAF - 0.1) / 3.5)
        k.box(f"{group}_bar_{i}", (0.02, 0.025, LH - 0.08), (x, 0, LZ + LH / 2), "metal_light", bevel=0.0, group=group)
    k.box(f"{group}_plate", (LEAF - 0.06, 0.03, 0.2), (cx, 0, LZ + 0.24), "team", bevel=0.004, group=group)
    k.pivot(group, (hinge, 0, 0))

k.build()
