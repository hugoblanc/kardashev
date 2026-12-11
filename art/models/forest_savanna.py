"""Forêt de la savane : arbres épars aux silhouettes franches, même contrat que forest.py (tree_0 à tree_3, stump).

Vus de haut, le parasol plat de l'acacia, le tronc-bouteille du baobab, le buisson bas et le dôme du marula ne se
confondent pas. Feuillages olive, plus secs que la forêt tempérée ; préfixe "leaves" pour la teinte par arbre.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("forest_savanna")


def seg(g, name, p0, p1, r0, r1, mat, segments=6):
    """Tronçon de tronc ou de branche entre deux points, conique de r0 à r1."""
    dx, dy, dz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
    length = math.sqrt(dx * dx + dy * dy + dz * dz)
    pitch = math.degrees(math.acos(dz / length))
    yaw = math.degrees(math.atan2(dy, dx))
    k.cyl(f"{g}_{name}", r0, length, ((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2, (p0[2] + p1[2]) / 2), mat, top=r1,
          segments=segments, bevel=0.0, rot=(0, pitch, yaw), group=g)


def blobs(g, items, seed, detail=0.12):
    """Masses de feuillage : [(rayon, position, matériau, aplatissement)] ; au-delà du rayon detail, 80 facettes."""
    for i, (r, at, mat, squash) in enumerate(items):
        k.blob(f"{g}_leaf_{i}", r, at, mat, subdivisions=2 if r > detail else 1, jitter=0.14, scale=(1, 1, squash),
               seed=seed * 31 + i, group=g)


# 0. Acacia parasol : tronc qui se divise en branches obliques, couronne plate et large, lobes du bord alternés clair et sombre.
g = "tree_0"
seg(g, "trunk", (0, 0, 0), (0.02, 0, 0.46), 0.06, 0.045, "wood", segments=7)
k.cyl(f"{g}_flare", 0.1, 0.05, (0, 0, 0.025), "wood", top=0.06, segments=7, bevel=0.0, group=g)
for i, end in enumerate([(0.24, 0.06, 0.96), (-0.2, 0.14, 0.94), (-0.04, -0.24, 0.95), (0.06, 0.12, 1.0)]):
    seg(g, f"branch_{i}", (0.02, 0, 0.44), end, 0.034, 0.02, "wood", segments=5)
crown = [(0.25, (0.0, 0.0, 1.05), "leaves_savanna", 0.22)]
for i in range(7):
    a = math.radians(i * 360 / 7 + 15)
    crown.append((0.15, (math.cos(a) * 0.29, math.sin(a) * 0.29, 0.99 + (i % 2) * 0.03),
                  "leaves_savanna" if i % 2 else "leaves_palm_dark", 0.26))
blobs(g, crown, seed=1, detail=0.2)

# 1. Baobab : tronc-bouteille massif, branches courtes et noueuses comme des racines en l'air, rares touffes.
g = "tree_1"
k.lathe(f"{g}_trunk", [(0.17, 0.0), (0.19, 0.1), (0.2, 0.3), (0.18, 0.55), (0.14, 0.74), (0.1, 0.84), (0.06, 0.88)],
        (0, 0, 0), "bark_baobab", segments=9, group=g)
tips = []
for i in range(6):
    a = math.radians(i * 60 + 10)
    ca, sa = math.cos(a), math.sin(a)
    mid = (ca * 0.2, sa * 0.2, 0.98 + (i % 2) * 0.04)
    seg(g, f"limb_{i}", (ca * 0.05, sa * 0.05, 0.82), mid, 0.05, 0.034, "bark_baobab", segments=5)
    for j, turn in enumerate((-22, 24)):
        b = a + math.radians(turn)
        tip = (mid[0] + math.cos(b) * 0.13, mid[1] + math.sin(b) * 0.13, mid[2] + 0.1 + 0.03 * j)
        seg(g, f"twig_{i}_{j}", mid, tip, 0.026, 0.014, "bark_baobab", segments=5)
        tips.append(tip)
for i, tip in enumerate(tips[::3]):
    k.blob(f"{g}_tuft_{i}", 0.07, tip, "leaves_savanna", subdivisions=1, jitter=0.22, scale=(1, 1, 0.7), seed=20 + i,
           group=g)

# 2. Arbuste épineux : buisson bas et large, tiges fines en éventail, rameaux nus qui dépassent.
g = "tree_2"
stems = [(0.2, 0.1, 0.4), (-0.16, 0.17, 0.38), (-0.08, -0.2, 0.36), (0.14, -0.14, 0.42), (0.0, 0.02, 0.5)]
for i, (x, y, z) in enumerate(stems):
    seg(g, f"stem_{i}", (x * 0.1, y * 0.1, 0), (x, y, z), 0.025, 0.016, "wood", segments=5)
blobs(g, [
    (0.18, (0.16, 0.08, 0.48), "leaves_savanna_dry", 0.62),
    (0.17, (-0.15, 0.13, 0.46), "leaves_savanna_dry", 0.62),
    (0.16, (-0.06, -0.18, 0.44), "leaves_savanna", 0.62),
    (0.15, (0.13, -0.13, 0.5), "leaves_savanna_dry", 0.62),
    (0.17, (0.0, 0.01, 0.62), "leaves_savanna", 0.6),
], seed=3)
for i, (a, b) in enumerate([((0.2, 0.1, 0.5), (0.36, 0.16, 0.7)), ((-0.15, 0.15, 0.5), (-0.3, 0.26, 0.68)),
                            ((0.0, 0.0, 0.66), (0.04, -0.06, 0.86)), ((-0.08, -0.2, 0.46), (-0.16, -0.34, 0.6))]):
    seg(g, f"thorn_{i}", a, b, 0.014, 0.005, "wood", segments=4)

# 3. Marula : fût gris, branches étalées, dôme arrondi et dense.
g = "tree_3"
seg(g, "trunk", (0, 0, 0), (-0.02, 0.01, 0.6), 0.068, 0.05, "bark_jungle", segments=7)
k.cyl(f"{g}_flare", 0.115, 0.06, (0, 0, 0.03), "bark_jungle", top=0.068, segments=7, bevel=0.0, group=g)
for i, end in enumerate([(0.2, 0.1, 0.86), (-0.2, 0.08, 0.84), (0.0, -0.2, 0.85)]):
    seg(g, f"branch_{i}", (-0.02, 0.01, 0.52), end, 0.032, 0.02, "bark_jungle", segments=5)
blobs(g, [
    (0.24, (0.0, 0.0, 1.0), "leaves_dark", 0.72),
    (0.2, (0.22, 0.1, 0.92), "leaves_dark", 0.72),
    (0.2, (-0.21, 0.1, 0.9), "leaves_dark", 0.72),
    (0.19, (0.02, -0.22, 0.9), "leaves_dark", 0.72),
    (0.18, (-0.08, 0.18, 1.12), "leaves", 0.75),
    (0.17, (0.12, -0.08, 1.16), "leaves", 0.75),
], seed=4)

# Souche : bois sec et grisé, bille couchée, touffe d'herbe sèche au pied.
g = "stump"
k.cyl("stump_base", 0.085, 0.14, (0, 0, 0.07), "wood", top=0.075, segments=7, bevel=0.008, group=g)
k.cyl("stump_flare", 0.13, 0.05, (0, 0, 0.025), "wood", top=0.085, segments=7, bevel=0.0, group=g)
k.cyl("stump_cut", 0.068, 0.012, (0, 0, 0.142), "wood_light", segments=7, bevel=0.0, group=g)
k.cyl("stump_log", 0.05, 0.4, (0.06, 0.2, 0.05), "wood", segments=7, bevel=0.008, rot=(90, 0, 18), group=g)
for i, y in enumerate((0.0, 0.4)):
    k.cyl(f"stump_log_end_{i}", 0.042, 0.012, (0.06 - math.sin(math.radians(18)) * (y - 0.2), y, 0.05), "wood_light",
          segments=7, bevel=0.0, rot=(90, 0, 18), group=g)
for i in range(7):
    a = math.radians(i * 51 + 100)
    lean = 22 + (i % 3) * 8
    k.cyl(f"stump_grass_{i}", 0.014, 0.18, (-0.13 + math.cos(a) * 0.04, -0.06 + math.sin(a) * 0.04, 0.08), "hay",
          top=0.0, segments=3, bevel=0.0, rot=(0, lean, math.degrees(a)), group=g)

k.build(render=False)

import bpy  # noqa: E402

for i in range(4):
    bpy.data.objects[f"tree_{i}"].location.y = (i - 2) * 0.95
bpy.data.objects["stump"].location.y = 2 * 0.95
bpy.context.view_layer.update()
k.render(size=900)
