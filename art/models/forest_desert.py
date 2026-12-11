"""Forêt du désert : palmiers et arbres secs, même contrat que forest.py (tree_0 à tree_4, stump, posés à l'origine).

Les palmes sont des planches à arête centrale, en deux tronçons (montée puis retombée) : vues de haut, elles dessinent
l'étoile qui fait lire un palmier même en petit. Les feuillages gardent le préfixe "leaves" que le jeu teinte par arbre.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("forest_desert")


def seg(g, name, p0, p1, r0, r1, mat, segments=6):
    """Tronçon de tronc ou de branche entre deux points, conique de r0 à r1."""
    dx, dy, dz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
    length = math.sqrt(dx * dx + dy * dy + dz * dz)
    pitch = math.degrees(math.acos(dz / length))
    yaw = math.degrees(math.atan2(dy, dx))
    k.cyl(f"{g}_{name}", r0, length, ((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2, (p0[2] + p1[2]) / 2), mat, top=r1,
          segments=segments, bevel=0.0, rot=(0, pitch, yaw), group=g)


def ringed_trunk(g, points, r0, r1, mat):
    """Stipe de palmier : tronçons qui se chevauchent, chacun plus large en haut, d'où les anneaux des vieilles palmes."""
    n = len(points) - 1
    for i in range(n):
        r = r0 + (r1 - r0) * i / n
        seg(g, f"ring_{i}", points[i], points[i + 1], r * 0.93, r * 1.05, mat)


def plank(name, g, a, b, wa, wb, yaw, mat, thick=0.012, ridge=0.018):
    """Tronçon de palme : planche de a à b, largeur wa puis wb, avec une arête centrale relevée."""
    sx, sy = -math.sin(yaw), math.cos(yaw)
    pts = []
    for (x, y, z), w in ((a, wa), (b, wb)):
        for s in (-1, 1):
            pts.append((x + sx * s * w / 2, y + sy * s * w / 2, z - thick / 2))
            pts.append((x + sx * s * w / 2, y + sy * s * w / 2, z + thick / 2))
        pts.append((x, y, z + ridge))
    k.hull(name, pts, (0, 0, 0), mat, bevel=0.0, group=g)


def frond(g, i, base, yaw_deg, length, rise, droop, width, mat):
    """Palme arquée : monte en s'éloignant du stipe, puis retombe jusqu'à la pointe."""
    yaw = math.radians(yaw_deg)
    dx, dy = math.cos(yaw), math.sin(yaw)
    x, y, z = base
    mid = (x + dx * length * 0.45, y + dy * length * 0.45, z + rise)
    tip = (x + dx * length, y + dy * length, z + rise - droop)
    plank(f"{g}_frond_{i}_a", g, base, mid, width * 0.35, width, yaw, mat)
    plank(f"{g}_frond_{i}_b", g, mid, tip, width, 0.008, yaw, mat)


def palm_crown(g, top, count, length, rise, droop, width, offset=0, dark_every=2):
    """Couronne de palmes en étoile : une palme sur dark_every, plus basse et plus sombre (palmes anciennes)."""
    for i in range(count):
        old = i % dark_every == 1
        mat = "leaves_palm_dark" if old else "leaves_palm"
        yaw = offset + i * 360 / count + (11 if old else 0)
        frond(g, i, (top[0], top[1], top[2] - (0.03 if old else 0)), yaw, length * (0.92 if old else 1.0),
              rise * (0.5 if old else 1.0), droop * (1.25 if old else 1.0), width, mat)
    k.blob(f"{g}_heart", 0.055, (top[0], top[1], top[2] + 0.01), "leaves_palm_dark", subdivisions=1, jitter=0.15,
           seed=len(g) + count, group=g)


def blobs(g, items, seed):
    """Masses de feuillage : [(rayon, position, matériau, aplatissement)]."""
    for i, (r, at, mat, squash) in enumerate(items):
        k.blob(f"{g}_leaf_{i}", r, at, mat, subdivisions=2 if r > 0.1 else 1, jitter=0.14, scale=(1, 1, squash),
               seed=seed * 31 + i, group=g)


# 0. Palmier dattier : stipe droit et annelé, couronne dense en étoile, régimes de dattes sous les palmes.
g = "tree_0"
ringed_trunk(g, [(0, 0, 0), (0.005, 0, 0.24), (0.01, 0.005, 0.48), (0.015, 0.01, 0.72), (0.02, 0.01, 0.96),
                 (0.02, 0.01, 1.14)], 0.062, 0.05, "bark_palm")
k.cyl(f"{g}_flare", 0.1, 0.05, (0, 0, 0.025), "bark_palm", top=0.06, segments=6, bevel=0.0, group=g)
palm_crown(g, (0.02, 0.01, 1.16), 12, 0.43, 0.13, 0.3, 0.13)
for i, a in enumerate((40, 160, 280)):
    x, y = 0.02 + math.cos(math.radians(a)) * 0.07, 0.01 + math.sin(math.radians(a)) * 0.07
    k.blob(f"{g}_dates_{i}", 0.04, (x, y, 1.06), "wood_light", subdivisions=1, jitter=0.25, scale=(1, 1, 1.4),
           seed=40 + i, group=g)

# 1. Cocotier penché : stipe courbe et lisse, longues palmes qui retombent, noix de coco au cœur.
g = "tree_1"
curve = [(0, 0, 0), (0.05, 0.015, 0.26), (0.09, 0.028, 0.54), (0.115, 0.036, 0.82), (0.12, 0.04, 1.1)]
ringed_trunk(g, curve, 0.056, 0.044, "bark_jungle")
k.cyl(f"{g}_flare", 0.095, 0.05, (0, 0, 0.025), "bark_jungle", top=0.056, segments=6, bevel=0.0, group=g)
palm_crown(g, (0.12, 0.04, 1.12), 9, 0.32, 0.06, 0.44, 0.12, offset=20, dark_every=3)
for i, a in enumerate((0, 120, 240)):
    k.blob(f"{g}_coconut_{i}", 0.034, (0.12 + math.cos(math.radians(a)) * 0.05, 0.04 + math.sin(math.radians(a)) * 0.05,
                                     1.06), "wood", subdivisions=1, jitter=0.1, seed=50 + i, group=g)

# 2. Palmier doum : stipe qui se divise en Y, deux fois, chaque branche coiffée d'un bouquet d'éventails.
g = "tree_2"
seg(g, "trunk", (0, 0, 0), (0, 0, 0.5), 0.06, 0.05, "bark_palm")
k.cyl(f"{g}_flare", 0.095, 0.05, (0, 0, 0.025), "bark_palm", top=0.06, segments=6, bevel=0.0, group=g)
forks = [((0, 0, 0.48), (0.2, 0.06, 0.92)), ((0, 0, 0.48), (-0.12, -0.04, 0.72)),
         ((-0.12, -0.04, 0.7), (-0.24, 0.12, 1.04)), ((-0.12, -0.04, 0.7), (-0.12, -0.24, 0.96))]
for i, (a, b) in enumerate(forks):
    seg(g, f"fork_{i}", a, b, 0.04, 0.032, "bark_palm")
for c, (_, top) in enumerate(f for f in forks if f[1][2] > 0.8):
    for j in range(6):
        yaw = j * 60 + c * 25
        ca, sa = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        k.cyl(f"{g}_fan_{c}_{j}", 0.12, 0.014, (top[0] + ca * 0.1, top[1] + sa * 0.1, top[2] + 0.06),
              "leaves_palm" if j % 2 else "leaves_palm_dark", segments=5, bevel=0.0, rot=(0, 48, yaw), group=g)
    k.blob(f"{g}_heart_{c}", 0.05, (top[0], top[1], top[2] + 0.05), "leaves_palm_dark", subdivisions=1, jitter=0.15,
           seed=60 + c, group=g)

# 3. Arbre de Josué : tronc trapu, branches coudées, touffes de feuilles en pointe sur des jupes de feuilles mortes.
g = "tree_3"
seg(g, "trunk", (0, 0, 0), (0.02, 0, 0.5), 0.075, 0.06, "wood")
k.cyl(f"{g}_flare", 0.11, 0.05, (0, 0, 0.025), "wood", top=0.07, segments=6, bevel=0.0, group=g)
arms = [
    [(0.02, 0, 0.48), (0.2, 0.05, 0.64), (0.28, 0.08, 0.92)],
    [(0.02, 0, 0.48), (-0.12, 0.12, 0.66), (-0.16, 0.2, 0.98)],
    [(0.02, 0, 0.46), (-0.06, -0.18, 0.62), (-0.2, -0.24, 0.78)],
    [(0.02, 0, 0.5), (0.05, -0.04, 0.84), (0.0, -0.06, 1.12)],
    [(0.2, 0.05, 0.64), (0.24, -0.16, 0.8)],
]
for i, arm in enumerate(arms):
    for j in range(len(arm) - 1):
        seg(g, f"arm_{i}_{j}", arm[j], arm[j + 1], 0.045 - j * 0.008, 0.035 - j * 0.008, "wood")
    x, y, z = arm[-1]
    k.cyl(f"{g}_skirt_{i}", 0.06, 0.1, (x, y, z - 0.02), "wood_light", top=0.04, segments=6, bevel=0.0, group=g)
    k.blob(f"{g}_tuft_{i}", 0.085, (x, y, z + 0.08), "leaves_yucca", subdivisions=1, jitter=0.42, scale=(1, 1, 1.15),
           seed=70 + i, group=g)

# 4. Tamaris : plusieurs tiges fines, plumeau gris-vert vaporeux, quelques grappes roses.
g = "tree_4"
for i, (dx, dy, h) in enumerate([(0.12, 0.05, 0.72), (-0.1, 0.1, 0.66), (-0.02, -0.13, 0.62)]):
    seg(g, f"stem_{i}", (dx * 0.15, dy * 0.15, 0), (dx, dy, h), 0.03, 0.02, "wood")
blobs(g, [
    (0.2, (0.08, 0.04, 0.82), "leaves_tamarisk", 0.8),
    (0.19, (-0.13, 0.1, 0.78), "leaves_tamarisk", 0.8),
    (0.18, (-0.04, -0.16, 0.74), "leaves_tamarisk", 0.8),
    (0.19, (0.0, 0.0, 1.0), "leaves_tamarisk", 0.85),
    (0.13, (0.18, -0.12, 0.9), "leaves_tamarisk", 0.9),
], seed=8)
for i, (x, y, z) in enumerate([(0.12, 0.14, 1.0), (-0.16, -0.04, 0.96), (0.06, -0.12, 1.1), (-0.05, 0.18, 0.92)]):
    k.blob(f"{g}_bloom_{i}", 0.07, (x, y, z), "leaves_bloom", subdivisions=1, jitter=0.25, scale=(1, 1, 0.8),
           seed=90 + i, group=g)

# Souche de palmier : stipe cassé à ras, tronçon couché, palmes sèches au sol.
g = "stump"
ringed_trunk(g, [(0, 0, 0), (0, 0, 0.08), (0, 0, 0.16)], 0.065, 0.06, "bark_palm")
k.cyl("stump_flare", 0.11, 0.05, (0, 0, 0.025), "bark_palm", top=0.065, segments=6, bevel=0.0, group=g)
k.cyl("stump_cut", 0.055, 0.012, (0, 0, 0.17), "wood_light", segments=6, bevel=0.0, group=g)
ringed_trunk(g, [(0.08, 0.06, 0.05), (0.2, 0.18, 0.055), (0.32, 0.3, 0.055)], 0.05, 0.05, "bark_palm")
for i, yaw in enumerate((200, 300)):
    a = math.radians(yaw)
    plank(f"stump_dead_frond_{i}", g, (math.cos(a) * 0.08, math.sin(a) * 0.08, 0.012),
          (math.cos(a) * 0.36, math.sin(a) * 0.36, 0.012), 0.08, 0.01, a, "wood_light", thick=0.008, ridge=0.012)

k.build(render=False)

# Vignette : les essences en rang, la souche au bout (après l'export, qui les garde toutes à l'origine).
import bpy  # noqa: E402

for i in range(5):
    bpy.data.objects[f"tree_{i}"].location.y = (i - 2.5) * 0.95
bpy.data.objects["stump"].location.y = 2.5 * 0.95
bpy.context.view_layer.update()
k.render(size=900)
