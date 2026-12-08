"""Forge stellaire (5x5) : l'ancre de la civilisation dans le système solaire (docs/design/design-age3-stellaire.md).

Une fonderie en orbite qui reçoit la lumière du Soleil : un pont hexagonal en céramique ceint d'un bandeau
d'équipe, trois bras d'amarrage (trait distinctif vu de dessus : l'étoile à trois branches, que ni le Dock orbital
rond ni le Segment carré n'ont), un creuset au centre où brille le cœur de Flux, tenu par un anneau de cardan qui
tourne, et trois miroirs dorés qui y concentrent la lumière. Mât de balise à l'arrière.
Groupes animés par StellarForgeModel.cs : Gimbal (anneau autour du cœur), Core (cœur qui pulse), Beacon.
Axes : +X à droite de l'écran, +Y vers le fond, Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("stellar_forge")


def polar(r, deg, z=0.0):
    a = math.radians(deg)
    return (math.cos(a) * r, math.sin(a) * r, z)


# Pont hexagonal : dessous anodisé, bandeau d'équipe, dessus en céramique
k.cyl("deck_hull", 2.05, 0.3, (0, 0, 0.15), "anodized", top=2.2, segments=6, bevel=0.02, rot=(0, 0, 30))
k.cyl("deck_band", 2.24, 0.1, (0, 0, 0.35), "team", segments=6, bevel=0.015, rot=(0, 0, 30))
k.cyl("deck_top", 2.12, 0.08, (0, 0, 0.44), "ceramic", segments=6, bevel=0.02, rot=(0, 0, 30))
k.cyl("deck_inner", 1.1, 0.05, (0, 0, 0.5), "anodized", segments=12, bevel=0.0)

# Trois bras d'amarrage : poutre en céramique, toit d'équipe, berceau ouvert où se posent les Essaims
ARMS = (90, 210, 330)
for i, a in enumerate(ARMS):
    k.box(f"arm_{i}", (1.35, 0.5, 0.26), polar(1.75, a, 0.6), "ceramic", bevel=0.03, rot=(0, 0, a))
    k.box(f"arm_roof_{i}", (1.1, 0.42, 0.06), polar(1.7, a, 0.76), "team", bevel=0.015, rot=(0, 0, a))
    for s in (-1, 1):
        off = math.radians(a + 90)
        x, y, _ = polar(2.2, a)
        k.box(f"cradle_{i}_{s}", (0.42, 0.08, 0.34), (x + math.cos(off) * 0.24 * s, y + math.sin(off) * 0.24 * s, 0.72),
              "anodized", bevel=0.012, rot=(0, 0, a))
    k.box(f"arm_light_{i}", (0.1, 0.44, 0.05), polar(2.36, a, 0.62), "team_glow", bevel=0.01, rot=(0, 0, a))

# Creuset : vasque anodisée sur pied, lèvre dorée, cœur de Flux à l'intérieur
vessel = [(0.5, 0.0), (0.62, 0.35), (0.85, 0.95), (0.95, 1.2)]
k.lathe("crucible", vessel, (0, 0, 0.5), "anodized", segments=12, cap_top=False)
k.lathe("crucible_in", vessel, (0, 0, 0.5), "anodized", segments=12, cap_top=False, cap_bottom=False, inside=True)
k.torus("crucible_lip", 0.95, 0.06, (0, 0, 1.7), "gold_foil", segments=24, sides=5)
k.sphere("core", 0.5, (0, 0, 1.55), "flux", segments=12, rings=7, group="Core")
k.pivot("Core", (0, 0, 1.55))

# Anneau de cardan autour du cœur : il tourne quand la Forge travaille
k.torus("gimbal", 0.78, 0.05, (0, 0, 1.55), "steel_edge", segments=24, sides=5, rot=(90, 0, 0), group="Gimbal")
for s in (-1, 1):
    k.sphere(f"gimbal_node_{s}", 0.08, (0.78 * s, 0, 1.55), "team_glow", segments=8, rings=4, group="Gimbal")
k.pivot("Gimbal", (0, 0, 1.55))

# Trois miroirs dorés entre les bras, ouverts vers le ciel comme une corolle, sur des mâts tendus de câbles
for i, a in enumerate(ARMS):
    m = a + 60
    foot = polar(1.75, m, 0.48)
    k.cyl(f"mast_{i}", 0.06, 1.7, polar(1.75, m, 1.3), "anodized", segments=6, bevel=0.0)
    k.box(f"mirror_{i}", (0.07, 1.05, 0.8), polar(1.68, m, 2.35), "mirror", bevel=0.02, rot=(0, 35, m))
    k.box(f"mirror_back_{i}", (0.04, 1.12, 0.87), polar(1.74, m, 2.31), "anodized", bevel=0.01, rot=(0, 35, m))
    k.beam(f"stay_{i}", polar(1.75, m, 2.1), polar(0.95, m, 1.72), 0.025, "steel_edge")
    k.box(f"mast_foot_{i}", (0.3, 0.3, 0.12), foot, "anodized", bevel=0.015, rot=(0, 0, m))

# Mât de balise et pavillon d'équipe à l'arrière (vers le fond de l'écran)
BX, BY = -0.25, 1.35
k.cyl("beacon_mast", 0.05, 2.4, (BX, BY, 1.7), "steel_edge", segments=6, bevel=0.0)
k.box("pennant", (0.04, 0.5, 0.32), (BX, BY + 0.27, 2.62), "team", bevel=0.008)
k.sphere("beacon", 0.09, (BX, BY, 2.96), "team_glow", segments=8, rings=4, group="Beacon")

# Améliorations (StellarForgeModel.cs les montre quand le propriétaire les a achetées) ---------------------------

# Neutre, fonderie autonome : un bras robot de manutention sur le bras avant.
NX, NY, _ = polar(1.55, 330, 0)
k.cyl("upg_n_base", 0.12, 0.12, (NX, NY, 0.85), "anodized", segments=8, bevel=0.0, group="upg_neutral")
k.beam("upg_n_arm1", (NX, NY, 0.9), (NX - 0.1, NY - 0.15, 1.35), 0.07, "safety_orange", group="upg_neutral")
k.beam("upg_n_arm2", (NX - 0.1, NY - 0.15, 1.35), (NX + 0.25, NY - 0.35, 1.2), 0.06, "safety_orange", group="upg_neutral")

# Vertueuse, recyclage intégral : trois bacs de tri en céramique à couvercle vert, sur le pont avant gauche.
for i in range(3):
    x, y, _ = polar(1.45, 236 + i * 11)
    k.box(f"upg_v_bin_{i}", (0.24, 0.24, 0.22), (x, y, 0.59), "ceramic", bevel=0.02, rot=(0, 0, 236 + i * 11), group="upg_virtuous")
    k.box(f"upg_v_lid_{i}", (0.22, 0.22, 0.03), (x, y, 0.71), "data_glow", bevel=0.006, rot=(0, 0, 236 + i * 11), group="upg_virtuous")

# Prédatrice, main-d'oeuvre jetable : un tas d'Essaims usés jetés sur le pont avant droit, et un feu de danger.
for i in range(4):
    x, y, _ = polar(1.35 + (i % 2) * 0.25, 290 + i * 7)
    k.box(f"upg_p_scrap_{i}", (0.22, 0.16, 0.1), (x, y, 0.55 + 0.06 * (i // 2)), "metal_light", bevel=0.01,
          rot=(10 * i, 15, 30 * i), group="upg_predatory")
x, y, _ = polar(1.85, 300)
k.cyl("upg_p_light", 0.06, 0.12, (x, y, 0.6), "beacon", segments=6, bevel=0.0, group="upg_predatory")

k.build(hide=("upg_",))
