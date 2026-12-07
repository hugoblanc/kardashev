"""Forêt : un arbre par case, six essences en facettes plates, plus une souche.

Chaque essence est un groupe nommé (tree_0 à tree_5) posé à l'origine : ForestModel.cs en garde un selon la graine,
le fait balancer, et le remplace par la souche (groupe stump) quand la ressource est presque épuisée.
Les houppiers sont des icosphères déformées ; le dessous est plus sombre pour que l'arbre se lise en volume de haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("forest")


def trunk(g, height, r0, r1, mat="wood", lean=(0, 0), segments=7):
    """Tronc légèrement conique, avec un empattement au pied qui l'ancre dans le sol."""
    k.cyl(g + "_trunk", r0, height, (lean[0] * 0.5, lean[1] * 0.5, height / 2), mat, top=r1, segments=segments,
          bevel=0.0, rot=(-math.degrees(lean[1] / height), math.degrees(lean[0] / height), 0), group=g)
    k.cyl(g + "_flare", r0 * 1.7, 0.07, (0, 0, 0.035), mat, top=r0, segments=segments, bevel=0.0, group=g)


def branch(g, start, end, r, mat="wood"):
    """Branche droite entre deux points, cachée en partie dans le houppier."""
    sx, sy, sz = start
    ex, ey, ez = end
    dx, dy, dz = ex - sx, ey - sy, ez - sz
    length = math.sqrt(dx * dx + dy * dy + dz * dz)
    pitch = math.degrees(math.acos(dz / length))
    yaw = math.degrees(math.atan2(dy, dx))
    k.cyl(g + f"_branch_{ex:.2f}", r, length, ((sx + ex) / 2, (sy + ey) / 2, (sz + ez) / 2), mat, top=r * 0.6,
          segments=5, bevel=0.0, rot=(0, pitch, yaw), group=g)


def crown(g, blobs, seed):
    """Houppier : des boules de feuillage déformées. blobs = [(rayon, (x, y, z), matériau, aplatissement)]."""
    for i, (r, at, mat, squash) in enumerate(blobs):
        k.blob(f"{g}_leaf_{i}", r, at, mat, subdivisions=2, jitter=0.13, scale=(1, 1, squash), seed=seed * 31 + i, group=g)


def tiers(g, levels, mat, seed):
    """Étages de conifère : cônes à 7 pans tournés l'un par rapport à l'autre. levels = [(rayon, base, hauteur)].

    Les deux étages du haut, en pleine lumière, prennent le vert clair : vu de haut, le sapin n'est pas une tache noire.
    """
    for i, (r, z, h) in enumerate(levels):
        m = "leaves" if i >= len(levels) - 2 else mat
        k.cyl(f"{g}_tier_{i}", r, h, (0, 0, z + h / 2), m, top=r * 0.08, segments=7, bevel=0.0,
              rot=(0, 0, (seed * 23 + i * 26) % 51), group=g)


# 0. Chêne : tronc trapu, deux branches, houppier large en quatre masses.
g = "tree_0"
trunk(g, 0.62, 0.075, 0.05)
branch(g, (0, 0, 0.5), (0.2, 0.1, 0.82), 0.03)
branch(g, (0, 0, 0.45), (-0.18, -0.12, 0.78), 0.028)
crown(g, [
    (0.25, (0.0, 0.0, 0.92), "leaves_dark", 0.8),
    (0.22, (0.2, 0.12, 0.88), "leaves", 0.85),
    (0.22, (-0.17, -0.15, 0.86), "leaves_dark", 0.85),
    (0.2, (-0.12, 0.19, 0.94), "leaves", 0.85),
    (0.2, (0.16, -0.17, 0.95), "leaves", 0.85),
    (0.22, (0.02, 0.0, 1.15), "leaves", 0.85),
], seed=1)

# 1. Hêtre : houppier haut et rond, plus sombre.
g = "tree_1"
trunk(g, 0.7, 0.068, 0.045, lean=(0.03, -0.02))
branch(g, (0, 0, 0.55), (-0.14, 0.16, 0.9), 0.026)
crown(g, [
    (0.24, (0.02, 0.0, 0.98), "leaves_dark", 0.95),
    (0.2, (-0.15, 0.15, 0.9), "leaves_dark", 0.9),
    (0.19, (0.16, -0.09, 0.92), "leaves_dark", 0.9),
    (0.18, (0.13, 0.14, 1.1), "leaves", 0.95),
    (0.17, (-0.1, -0.12, 1.14), "leaves", 0.95),
    (0.15, (0.0, 0.03, 1.3), "leaves", 0.95),
], seed=2)

# 2. Bouleau : tronc blanc fin marqué de noir, feuillage clair en ovale.
g = "tree_2"
trunk(g, 1.05, 0.042, 0.03, mat="bark_birch", lean=(-0.04, 0.03))
for i, (z, a) in enumerate([(0.24, 20), (0.43, 150), (0.6, 260), (0.78, 80), (0.9, 200)]):
    r = 0.042 - 0.012 * z / 1.05
    x, y = math.cos(math.radians(a)) * r, math.sin(math.radians(a)) * r
    k.box(f"{g}_mark_{i}", (0.022, 0.05, 0.03), (x - 0.04 * z / 1.05, y + 0.03 * z / 1.05, z), "rock_dark",
          bevel=0.0, rot=(0, 0, a), group=g)
crown(g, [
    (0.28, (-0.02, 0.02, 1.1), "leaves_light", 1.3),
    (0.2, (0.15, 0.09, 0.92), "leaves_light", 1.1),
    (0.19, (-0.13, -0.11, 1.3), "leaves", 1.15),
    (0.15, (-0.12, 0.14, 0.95), "leaves", 1.1),
], seed=3)

# 3. Sapin : quatre étages larges, pointe fine.
g = "tree_3"
trunk(g, 0.4, 0.06, 0.045)
tiers(g, [(0.42, 0.28, 0.42), (0.34, 0.52, 0.38), (0.25, 0.76, 0.34), (0.15, 0.98, 0.34)], "leaves_dark", seed=4)

# 4. Épicéa : plus haut et plus étroit, cinq étages.
g = "tree_4"
trunk(g, 0.36, 0.055, 0.04)
tiers(g, [(0.33, 0.24, 0.36), (0.28, 0.44, 0.34), (0.22, 0.64, 0.32), (0.16, 0.84, 0.32), (0.1, 1.04, 0.34)],
      "leaves_dark", seed=5)

# 5. Pin sylvestre : long fût roux et nu, couronne plate en nuage.
g = "tree_5"
trunk(g, 1.08, 0.055, 0.035, mat="wood_light", lean=(0.07, 0.03))
branch(g, (0.05, 0.02, 0.9), (0.26, -0.06, 1.08), 0.025, "wood_light")
branch(g, (0.04, 0.02, 0.8), (-0.12, 0.18, 1.0), 0.022, "wood_light")
crown(g, [
    (0.24, (0.08, 0.03, 1.14), "leaves_dark", 0.5),
    (0.2, (0.29, -0.07, 1.07), "leaves_dark", 0.5),
    (0.19, (-0.11, 0.21, 1.03), "leaves_dark", 0.5),
    (0.17, (-0.1, -0.12, 1.12), "leaves", 0.55),
    (0.17, (0.16, 0.06, 1.28), "leaves", 0.55),
], seed=6)

# Souche : ce qui reste quand la forêt est presque abattue, avec une bille de bois et des copeaux.
g = "stump"
k.cyl("stump_base", 0.085, 0.14, (0, 0, 0.07), "wood", top=0.075, segments=7, bevel=0.008, group=g)
k.cyl("stump_flare", 0.13, 0.05, (0, 0, 0.025), "wood", top=0.085, segments=7, bevel=0.0, group=g)
k.cyl("stump_cut", 0.068, 0.012, (0, 0, 0.142), "wood_light", segments=7, bevel=0.0, group=g)
k.cyl("stump_log", 0.055, 0.42, (0.06, 0.2, 0.055), "wood", segments=7, bevel=0.008, rot=(90, 0, 18), group=g)
for i, y in enumerate((-0.01, 0.41)):
    k.cyl(f"stump_log_end_{i}", 0.046, 0.012, (0.06 - math.sin(math.radians(18)) * (y - 0.2), y, 0.055), "wood_light",
          segments=7, bevel=0.0, rot=(90, 0, 18), group=g)
for i, (x, y, a) in enumerate([(0.16, -0.06, 20), (-0.12, 0.1, 70), (-0.06, -0.15, 140), (0.13, 0.08, 200)]):
    k.box(f"stump_chip_{i}", (0.06, 0.035, 0.018), (x, y, 0.009), "wood_light", bevel=0.004, rot=(0, 0, a), group=g)

k.build(render=False)

# Vignette : les essences en rang, la souche au bout (après l'export, qui les garde toutes à l'origine).
import bpy  # noqa: E402

for i in range(6):
    bpy.data.objects[f"tree_{i}"].location.y = (i - 3) * 0.95
bpy.data.objects["stump"].location.y = 3 * 0.95
bpy.context.view_layer.update()
k.render(size=900)
