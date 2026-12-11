"""Forêt de la jungle : géants à contreforts et sous-bois de grandes feuilles, même contrat que forest.py (tree_0 à
tree_4, stump, posés à l'origine).

Verts plus saturés que la forêt tempérée ; chaque essence garde une silhouette propre vue de haut : parasol du fromager,
dôme sombre du feuillu, éventails pâles du bananier, roue plate de la fougère, plumeau dressé du palmier.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("forest_jungle")


def seg(g, name, p0, p1, r0, r1, mat, segments=6):
    """Tronçon de tronc ou de branche entre deux points, conique de r0 à r1."""
    dx, dy, dz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
    length = math.sqrt(dx * dx + dy * dy + dz * dz)
    pitch = math.degrees(math.acos(dz / length))
    yaw = math.degrees(math.atan2(dy, dx))
    k.cyl(f"{g}_{name}", r0, length, ((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2, (p0[2] + p1[2]) / 2), mat, top=r1,
          segments=segments, bevel=0.0, rot=(0, pitch, yaw), group=g)


def plank(name, g, a, b, wa, wb, yaw, mat, thick=0.012, ridge=0.018):
    """Tronçon de feuille : planche de a à b, largeur wa puis wb, avec une nervure centrale relevée."""
    sx, sy = -math.sin(yaw), math.cos(yaw)
    pts = []
    for (x, y, z), w in ((a, wa), (b, wb)):
        for s in (-1, 1):
            pts.append((x + sx * s * w / 2, y + sy * s * w / 2, z - thick / 2))
            pts.append((x + sx * s * w / 2, y + sy * s * w / 2, z + thick / 2))
        pts.append((x, y, z + ridge))
    k.hull(name, pts, (0, 0, 0), mat, bevel=0.0, group=g)


def leaf(g, name, base, yaw_deg, length, rise, droop, width, mat, stalk=0.35, tip=0.008):
    """Feuille ou fronde arquée : monte en s'éloignant de sa tige, puis retombe jusqu'à la pointe."""
    yaw = math.radians(yaw_deg)
    dx, dy = math.cos(yaw), math.sin(yaw)
    x, y, z = base
    mid = (x + dx * length * 0.45, y + dy * length * 0.45, z + rise)
    end = (x + dx * length, y + dy * length, z + rise - droop)
    plank(f"{g}_{name}_a", g, base, mid, width * stalk, width, yaw, mat)
    plank(f"{g}_{name}_b", g, mid, end, width, tip, yaw, mat)


def blobs(g, items, seed, detail=0.12):
    """Masses de feuillage : [(rayon, position, matériau, aplatissement)] ; au-delà du rayon detail, 80 facettes."""
    for i, (r, at, mat, squash) in enumerate(items):
        k.blob(f"{g}_leaf_{i}", r, at, mat, subdivisions=2 if r > detail else 1, jitter=0.14, scale=(1, 1, squash),
               seed=seed * 31 + i, group=g)


# 0. Fromager : fût clair et droit sur des contreforts en lame, parasol plat tout en haut.
g = "tree_0"
seg(g, "trunk", (0, 0, 0), (0.01, 0, 1.22), 0.07, 0.045, "bark_jungle", segments=7)
for i in range(5):
    a = math.radians(i * 72 + 15)
    ca, sa = math.cos(a), math.sin(a)
    px, py = -sa * 0.014, ca * 0.014
    # Two convex blades meeting at a kink: the fin's edge curves in like a real buttress root.
    for j, outline in enumerate([((0.03, 0.0), (0.03, 0.42), (0.1, 0.1), (0.1, 0.0)), ((0.1, 0.0), (0.1, 0.1), (0.21, 0.0))]):
        pts = [(ca * d + px * s, sa * d + py * s, z) for d, z in outline for s in (-1, 1)]
        k.hull(f"{g}_buttress_{i}_{j}", pts, (0, 0, 0), "bark_jungle", bevel=0.0, group=g)
for i, end in enumerate([(0.26, 0.08, 1.24), (-0.2, 0.18, 1.22), (-0.06, -0.26, 1.2)]):
    seg(g, f"branch_{i}", (0.01, 0, 1.0), end, 0.03, 0.02, "bark_jungle", segments=5)
blobs(g, [
    (0.24, (0.0, 0.0, 1.36), "leaves_jungle", 0.36),
    (0.17, (0.24, 0.08, 1.27), "leaves_jungle_dark", 0.4),
    (0.17, (-0.18, 0.19, 1.26), "leaves_jungle_dark", 0.4),
    (0.16, (-0.06, -0.26, 1.25), "leaves_jungle_dark", 0.4),
    (0.14, (0.17, -0.17, 1.31), "leaves_jungle", 0.45),
    (0.13, (-0.23, -0.08, 1.32), "leaves_jungle", 0.45),
], seed=1, detail=0.2)

# 1. Grand feuillu tropical : dôme haut et sombre, larges feuilles en bordure, lianes qui pendent jusqu'au sol.
g = "tree_1"
seg(g, "trunk", (0, 0, 0), (0, 0.02, 0.62), 0.075, 0.055, "wood", segments=7)
k.cyl(f"{g}_flare", 0.13, 0.07, (0, 0, 0.035), "wood", top=0.075, segments=7, bevel=0.0, group=g)
blobs(g, [
    (0.25, (0.0, 0.02, 0.86), "leaves_jungle_dark", 0.85),
    (0.2, (0.18, 0.12, 0.8), "leaves_jungle_dark", 0.85),
    (0.2, (-0.17, -0.12, 0.8), "leaves_jungle_dark", 0.85),
    (0.19, (-0.13, 0.18, 0.92), "leaves_jungle", 0.9),
    (0.18, (0.15, -0.16, 0.96), "leaves_jungle", 0.9),
    (0.2, (0.0, 0.0, 1.12), "leaves_jungle", 0.85),
], seed=2, detail=0.2)
for i in range(7):
    a = i * 360 / 7 + 10
    r = 0.28
    leaf(g, f"bigleaf_{i}", (math.cos(math.radians(a)) * r, math.sin(math.radians(a)) * r, 0.9 + (i % 3) * 0.08), a, 0.16,
         0.0, 0.1, 0.13, "leaves_jungle", stalk=0.5, tip=0.03)
for i, (x, y, top) in enumerate([(0.3, 0.1, 0.72), (-0.22, 0.24, 0.74), (-0.05, -0.31, 0.72)]):
    seg(g, f"liana_{i}", (x, y, top), (x * 1.06, y * 1.06, 0.0), 0.012, 0.01, "moss", segments=4)

# 2. Touffe de bananiers : trois faux-troncs verts, grandes feuilles pâles en éventail, un régime vert.
g = "tree_2"
stems = [((0.05, 0.02), 0.92, 0), ((-0.06, 0.06), 0.74, 50), ((-0.01, -0.07), 0.6, 85)]
for s, ((x, y), h, turn) in enumerate(stems):
    seg(g, f"stem_{s}", (x, y, 0), (x, y, h), 0.045, 0.035, "crop_green")
    for j in range(4):
        old = j == 3
        leaf(g, f"leaf_{s}_{j}", (x, y, h - 0.02), turn + j * 90 + (s * 20), 0.37, 0.12 if not old else 0.0,
             0.2 if not old else 0.24, 0.19, "leaves_jungle" if old else "leaves_banana", stalk=0.2, tip=0.05)
k.blob(f"{g}_bunch", 0.05, (0.1, 0.05, 0.62), "crop_green", subdivisions=1, jitter=0.2, scale=(1, 1, 1.5), seed=33,
       group=g)

# 3. Fougère arborescente : stipe sombre et annelé, roue plate de frondes vert vif, crosse au centre.
g = "tree_3"
for i in range(4):
    seg(g, f"ring_{i}", (0.005 * i, 0, i * 0.22), (0.005 * (i + 1), 0, (i + 1) * 0.22 + 0.02), 0.05, 0.056, "wood")
for i in range(11):
    a = i * 360 / 11
    leaf(g, f"frond_{i}", (0.02, 0, 0.9), a, 0.42 if i % 2 else 0.38, 0.06, 0.16 if i % 2 else 0.1, 0.1,
         "leaves_light" if i % 2 == 0 else "leaves_jungle", stalk=0.4)
k.blob(f"{g}_crozier", 0.05, (0.02, 0, 0.95), "leaves_light", subdivisions=1, jitter=0.2, seed=44, group=g)

# 4. Palmier de sous-bois : stipe mince, palmes dressées en plumeau sombre.
g = "tree_4"
seg(g, "trunk", (0, 0, 0), (-0.03, 0.02, 0.68), 0.035, 0.028, "wood", segments=6)
k.cyl(f"{g}_flare", 0.06, 0.04, (0, 0, 0.02), "wood", top=0.035, segments=6, bevel=0.0, group=g)
for i in range(9):
    a = i * 40 + 5
    up = i % 3 == 0
    leaf(g, f"frond_{i}", (-0.03, 0.02, 0.68), a, 0.34 if up else 0.38, 0.32 if up else 0.2, 0.06 if up else 0.14,
         0.1, "leaves_jungle_dark" if i % 2 else "leaves_jungle", stalk=0.3)

# Souche : souche moussue, bille couchée, deux jeunes pousses qui reprennent déjà.
g = "stump"
k.cyl("stump_base", 0.09, 0.15, (0, 0, 0.075), "wood", top=0.08, segments=7, bevel=0.008, group=g)
k.cyl("stump_flare", 0.14, 0.05, (0, 0, 0.025), "wood", top=0.09, segments=7, bevel=0.0, group=g)
k.cyl("stump_cut", 0.072, 0.012, (0, 0, 0.152), "wood_light", segments=7, bevel=0.0, group=g)
k.cyl("stump_log", 0.06, 0.42, (0.06, 0.2, 0.06), "wood", segments=7, bevel=0.008, rot=(90, 0, 18), group=g)
k.blob("stump_moss", 0.09, (0.06, 0.2, 0.09), "moss", subdivisions=1, jitter=0.2, scale=(0.9, 2.2, 0.45), seed=5,
       rot=(0, 0, -18), group=g)
for i, (x, y, a) in enumerate([(-0.14, 0.02, 160), (0.02, -0.16, 280)]):
    leaf(g, f"sprout_{i}", (x, y, 0.0), a, 0.16, 0.12, 0.1, 0.07, "leaves_jungle", stalk=0.3)
    leaf(g, f"sprout_{i}_b", (x, y, 0.0), a + 140, 0.13, 0.1, 0.08, 0.06, "leaves_jungle", stalk=0.3)

k.build(render=False)

import bpy  # noqa: E402

for i in range(5):
    bpy.data.objects[f"tree_{i}"].location.y = (i - 2.5) * 0.95
bpy.data.objects["stump"].location.y = 2.5 * 0.95
bpy.context.view_layer.update()
k.render(size=900)
