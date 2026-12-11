"""Forêt de la toundra : conifères enneigés et feuillus nus, même contrat que forest.py (tree_0 à tree_3, stump).

La neige coiffe le haut de chaque étage d'un cône blanc cassé plus court : vu de haut, chaque étage garde une jupe
verte sous sa calotte, l'arbre se lit en volume au lieu d'une tache blanche sur la neige du sol.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("forest_tundra")


def seg(g, name, p0, p1, r0, r1, mat, segments=6):
    """Tronçon de tronc ou de branche entre deux points, conique de r0 à r1."""
    dx, dy, dz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
    length = math.sqrt(dx * dx + dy * dy + dz * dz)
    pitch = math.degrees(math.acos(dz / length))
    yaw = math.degrees(math.atan2(dy, dx))
    k.cyl(f"{g}_{name}", r0, length, ((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2, (p0[2] + p1[2]) / 2), mat, top=r1,
          segments=segments, bevel=0.0, rot=(0, pitch, yaw), group=g)


def trunk(g, height, r0, r1, mat="wood"):
    k.cyl(f"{g}_trunk", r0, height, (0, 0, height / 2), mat, top=r1, segments=7, bevel=0.0, group=g)
    k.cyl(f"{g}_flare", r0 * 1.7, 0.07, (0, 0, 0.035), mat, top=r0, segments=7, bevel=0.0, group=g)


def snowy_tiers(g, levels, seed, snow_from=0.4):
    """Étages de conifère [(rayon, base, hauteur)] ; une calotte de neige couvre chacun au-dessus de snow_from."""
    for i, (r, z, h) in enumerate(levels):
        rot = (0, 0, (seed * 23 + i * 26) % 51)
        mat = "leaves" if i >= len(levels) - 2 else "leaves_dark"
        k.cyl(f"{g}_tier_{i}", r, h, (0, 0, z + h / 2), mat, top=r * 0.08, segments=7, bevel=0.0, rot=rot, group=g)
        f = snow_from if i < len(levels) - 1 else snow_from + 0.15
        base = r * (1 - f * 0.92) * 1.07
        sh = h * (1 - f) + 0.012
        k.cyl(f"{g}_snow_{i}", base, sh, (0, 0, z + h * f + sh / 2), "snow", top=r * 0.04, segments=7, bevel=0.0,
              rot=rot, group=g)


def blobs(g, items, seed, mat_subdiv=2):
    for i, (r, at, mat, squash) in enumerate(items):
        k.blob(f"{g}_leaf_{i}", r, at, mat, subdivisions=mat_subdiv if r > 0.1 else 1, jitter=0.14,
               scale=(1, 1, squash), seed=seed * 31 + i, group=g)


# 0. Épicéa : flèche haute et étroite, six étages chargés de neige.
g = "tree_0"
trunk(g, 0.3, 0.05, 0.04)
snowy_tiers(g, [(0.3, 0.2, 0.34), (0.26, 0.4, 0.32), (0.22, 0.6, 0.3), (0.17, 0.79, 0.28), (0.12, 0.97, 0.28),
                (0.075, 1.15, 0.3)], seed=1)

# 1. Sapin : pyramide large à quatre étages, lourdement enneigée.
g = "tree_1"
trunk(g, 0.36, 0.062, 0.048)
snowy_tiers(g, [(0.43, 0.24, 0.4), (0.35, 0.5, 0.36), (0.26, 0.74, 0.32), (0.16, 0.95, 0.3)], seed=2, snow_from=0.28)

# 2. Bouleau nu : tronc blanc marqué, rameaux sombres dressés (ils se lisent sur la neige), quelques bouquets de feuilles jaunes.
g = "tree_2"
seg(g, "trunk", (0, 0, 0), (-0.03, 0.02, 1.0), 0.052, 0.03, "bark_birch")
k.cyl(f"{g}_flare", 0.075, 0.06, (0, 0, 0.03), "bark_birch", top=0.045, segments=6, bevel=0.0, group=g)
for i, (z, a) in enumerate([(0.18, 20), (0.36, 150), (0.52, 260), (0.68, 80), (0.84, 200)]):
    r = 0.045 - 0.018 * z
    x, y = math.cos(math.radians(a)) * r - 0.03 * z, math.sin(math.radians(a)) * r + 0.02 * z
    k.box(f"{g}_mark_{i}", (0.024, 0.05, 0.03), (x, y, z), "rock_dark", bevel=0.0, rot=(0, 0, a), group=g)
twigs = [((0, 0, 0.5), (0.26, 0.08, 0.88)), ((-0.01, 0.01, 0.6), (-0.24, 0.16, 0.98)),
         ((-0.02, 0.01, 0.7), (-0.08, -0.26, 1.02)), ((-0.02, 0.02, 0.82), (0.16, -0.14, 1.14)),
         ((-0.03, 0.02, 0.9), (-0.12, 0.2, 1.22)), ((0.15, 0.05, 0.74), (0.32, -0.1, 0.92))]
for i, (a, b) in enumerate(twigs):
    seg(g, f"twig_{i}", a, b, 0.02, 0.009, "wood", segments=5)
for i, (x, y, z, r) in enumerate([(0.24, 0.07, 0.9, 0.1), (-0.22, 0.15, 1.0, 0.09), (0.15, -0.13, 1.15, 0.09),
                                  (-0.08, -0.24, 1.02, 0.08), (-0.11, 0.19, 1.24, 0.08), (0.3, -0.09, 0.93, 0.07),
                                  (-0.03, 0.02, 1.08, 0.07)]):
    k.blob(f"{g}_leaf_{i}", r, (x, y, z), "leaves_gold", subdivisions=1, jitter=0.25, scale=(1, 1, 0.75),
           seed=20 + i, group=g)

# 3. Mélèze : cône doré en étages souples, sans neige (il perd ses aiguilles avant la première).
g = "tree_3"
trunk(g, 0.5, 0.055, 0.035, mat="wood_light")
blobs(g, [
    (0.32, (0.0, 0.0, 0.42), "leaves_gold_dark", 0.42),
    (0.27, (0.01, -0.01, 0.62), "leaves_gold_dark", 0.45),
    (0.22, (0.0, 0.01, 0.81), "leaves_gold", 0.5),
    (0.17, (-0.01, 0.0, 0.99), "leaves_gold", 0.55),
    (0.11, (0.0, 0.0, 1.15), "leaves_gold", 0.7),
], seed=4)
k.cyl(f"{g}_tip", 0.045, 0.16, (0, 0, 1.28), "leaves_gold", top=0.0, segments=6, bevel=0.0, group=g)

# Souche enneigée : souche coiffée de neige, bille couchée sous une couche blanche, congère au pied.
g = "stump"
k.cyl("stump_base", 0.085, 0.14, (0, 0, 0.07), "wood", top=0.075, segments=7, bevel=0.008, group=g)
k.cyl("stump_flare", 0.13, 0.05, (0, 0, 0.025), "wood", top=0.085, segments=7, bevel=0.0, group=g)
k.cyl("stump_cap", 0.082, 0.03, (0, 0, 0.152), "snow", top=0.06, segments=7, bevel=0.0, group=g)
k.cyl("stump_log", 0.055, 0.42, (0.06, 0.2, 0.055), "wood", segments=7, bevel=0.008, rot=(90, 0, 18), group=g)
k.box("stump_log_snow", (0.075, 0.4, 0.03), (0.06, 0.2, 0.108), "snow", bevel=0.006, rot=(0, 0, -18), group=g)
for i, y in enumerate((-0.01, 0.41)):
    k.cyl(f"stump_log_end_{i}", 0.046, 0.012, (0.06 - math.sin(math.radians(18)) * (y - 0.2), y, 0.055), "wood_light",
          segments=7, bevel=0.0, rot=(90, 0, 18), group=g)
k.blob("stump_drift", 0.2, (-0.05, -0.04, 0.0), "snow", subdivisions=1, jitter=0.12, scale=(1.1, 0.9, 0.22), seed=7,
       floor=0.0, group=g)

k.build(render=False)

import bpy  # noqa: E402

for i in range(4):
    bpy.data.objects[f"tree_{i}"].location.y = (i - 2) * 0.95
bpy.data.objects["stump"].location.y = 2 * 0.95
bpy.context.view_layer.update()
k.render(size=900)
