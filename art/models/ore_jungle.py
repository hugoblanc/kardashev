"""Gisement de métaux de la jungle : même contrat qu'ore.py (rocks_0..2, crystals_0..2), mêmes dispositions.

Seuls les rochers changent : orgues de basalte sombre (colonnes hexagonales serrées), mousse sur les sommets et les
blocs. Pas de veines : sur des colonnes à grandes faces, elles deviendraient des pans entiers orange. Les cristaux
gardent "ore_crystal" : un gisement de métal se reconnaît dans tous les biomes.
"""

import math
import os
import random
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("ore_jungle")


def paint(obj, mat, test):
    """Donne le matériau mat aux faces de la roche qui passent test(centre, normale) : la mousse sur le basalte."""
    mesh = obj.data
    names = [m.name for m in mesh.materials]
    if mat not in names:
        mesh.materials.append(k.material(mat))
        names.append(mat)
    for p in mesh.polygons:
        if p.material_index == 0 and test(p.center, p.normal):
            p.material_index = names.index(mat)


def mossy(center, normal):
    return normal.z > 0.7


def rock(g, i, r, at, squash, seed):
    """Gros rocher : faisceau de colonnes de basalte de hauteurs inégales ; petit rocher : bloc moussu.

    Même encombrement que le rocher d'ore.py (rayon r, sommet vers 1,1 r x squash), pour que les cristaux s'y plantent.
    """
    rng = random.Random(seed)
    if r <= 0.16:
        obj = k.blob(f"{g}_rock_{i}", r, (at[0], at[1], r * 0.3 * squash * 0.92 - 0.01), "basalt", subdivisions=1,
                     jitter=0.22, scale=(1.25, 1.0, squash * 0.92), seed=seed, floor=-r * 0.3, group=g)
        paint(obj, "moss", mossy)
        return
    top = r * 1.1 * squash
    cr = r * 0.3
    spots = [(0.0, 0.0)] + [(math.cos(a) * r * 0.55, math.sin(a) * r * 0.55)
                            for a in (math.radians(rng.uniform(0, 360)) + j * math.tau / 5 for j in range(5))]
    for j, (x, y) in enumerate(spots):
        h = top * (1.0 if j == 0 else rng.uniform(0.55, 0.95))
        obj = k.cyl(f"{g}_rock_{i}_{j}", cr * rng.uniform(0.85, 1.05), h, (at[0] + x, at[1] + y * 0.85, h / 2), "basalt",
                    segments=6, bevel=0.0, rot=(rng.uniform(-6, 6), rng.uniform(-6, 6), rng.uniform(0, 60)), group=g)
        if j % 2 == 0:
            paint(obj, "moss", mossy)


def crystal(g, i, r, h, at, tilt, heading):
    """Prisme hexagonal à pointe, incliné vers l'extérieur."""
    rot = (0, tilt, heading)
    dx = math.sin(math.radians(tilt)) * math.cos(math.radians(heading))
    dy = math.sin(math.radians(tilt)) * math.sin(math.radians(heading))
    dz = math.cos(math.radians(tilt))
    x, y, z = at
    k.cyl(f"{g}_shaft_{i}", r, h, (x + dx * h / 2, y + dy * h / 2, z + dz * h / 2), "ore_crystal", segments=6,
          bevel=0.0, rot=rot, group=g)
    tip = r * 1.8
    k.cyl(f"{g}_tip_{i}", r, tip, (x + dx * (h + tip / 2), y + dy * (h + tip / 2), z + dz * (h + tip / 2)),
          "ore_crystal", top=0.0, segments=6, bevel=0.0, rot=rot, group=g)


LAYOUTS = [
    # (rochers [(rayon, position, aplatissement)], cristaux [(rayon, hauteur, pied, inclinaison, cap)])
    (
        [(0.27, (-0.05, 0.05, 0.1), 0.85),
         (0.2, (0.2, -0.13, 0.07), 0.75),
         (0.15, (-0.24, -0.18, 0.05), 0.7),
         (0.07, (0.28, 0.2, 0.02), 0.7)],
        [(0.055, 0.26, (0.02, 0.0, 0.22), 14, 20), (0.045, 0.2, (0.12, 0.06, 0.18), 34, 40),
         (0.04, 0.17, (-0.08, -0.05, 0.2), 30, 200), (0.035, 0.13, (0.2, -0.1, 0.14), 40, 300)],
    ),
    (
        [(0.24, (0.08, -0.04, 0.09), 0.9),
         (0.22, (-0.16, 0.12, 0.08), 0.8),
         (0.12, (-0.2, -0.2, 0.04), 0.7),
         (0.08, (0.25, 0.22, 0.03), 0.6)],
        [(0.05, 0.28, (0.1, -0.03, 0.2), 10, 300), (0.045, 0.2, (-0.12, 0.13, 0.18), 28, 140),
         (0.04, 0.15, (0.16, 0.1, 0.12), 42, 60), (0.032, 0.12, (-0.03, 0.06, 0.16), 36, 100)],
    ),
    (
        [(0.3, (0.0, 0.0, 0.1), 0.75),
         (0.16, (0.24, 0.16, 0.06), 0.8),
         (0.12, (-0.22, 0.2, 0.04), 0.7),
         (0.09, (0.1, -0.27, 0.03), 0.6)],
        [(0.06, 0.24, (-0.04, 0.03, 0.2), 8, 0), (0.045, 0.18, (0.1, -0.06, 0.18), 32, 330),
         (0.042, 0.18, (-0.14, -0.04, 0.16), 34, 190), (0.035, 0.12, (0.24, 0.12, 0.1), 40, 30),
         (0.03, 0.1, (-0.02, 0.15, 0.17), 40, 90)],
    ),
]

for n, (rocks, crystals) in enumerate(LAYOUTS):
    for i, (r, at, squash) in enumerate(rocks):
        rock(f"rocks_{n}", i, r, at, squash, seed=n * 17 + i)
    for i, (r, h, at, tilt, heading) in enumerate(crystals):
        crystal(f"crystals_{n}", i, r * 1.2, h * 1.35, at, tilt, heading)
        # Columns leave gaps: a short column under each crystal foot keeps it planted in the rock.
        x, y, z = at
        stub = k.cyl(f"rocks_{n}_stub_{i}", r * 1.5, z + 0.02, (x, y, (z + 0.02) / 2), "basalt", segments=6,
                     bevel=0.0, rot=(0, 0, i * 17), group=f"rocks_{n}")
        paint(stub, "moss", mossy)
    for i in range(5):
        a = math.radians(n * 50 + i * 72 + 15)
        k.blob(f"rocks_{n}_chip_{i}", 0.035, (math.cos(a) * 0.36, math.sin(a) * 0.36, 0.01), "moss" if i % 2 else "basalt",
               subdivisions=0, jitter=0.25, scale=(1.2, 1, 0.6), seed=n * 5 + i, floor=-0.01, group=f"rocks_{n}")
    k.pivot(f"crystals_{n}", (0, 0, 0.12))

k.build(render=False)

import bpy  # noqa: E402

for n in range(3):
    for g in ("rocks", "crystals"):
        bpy.data.objects[f"{g}_{n}"].location.y += (n - 1) * 0.9
bpy.context.view_layer.update()
k.render(size=700)
