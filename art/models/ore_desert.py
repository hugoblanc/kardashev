"""Gisement de métaux du désert : même contrat qu'ore.py (rocks_0..2, crystals_0..2), mêmes dispositions.

Seuls les rochers changent : grès en strates, galettes empilées et décalées, ocre et rouge en alternance, la strate du
haut veinée de métal. Les cristaux gardent "ore_crystal" : un gisement de métal se reconnaît dans tous les biomes.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("ore_desert")


def veins(freq, angle, width):
    """Faces d'un rocher traversées par une bande de métal : des veines obliques, pas des taches."""
    ca, sa = math.cos(math.radians(angle)), math.sin(math.radians(angle))

    def test(center, normal):
        u = center.x * ca + center.y * sa + center.z * 0.8
        return normal.z > -0.2 and abs(math.sin(u * freq)) < width
    return test


def rock(g, i, r, at, squash, seed, vein=None):
    """Rocher en strates : galettes empilées, chacune plus étroite et tournée, couleurs alternées.

    Même encombrement que le rocher d'ore.py (rayon r, hauteur ~ 1,1 r x squash), pour que les cristaux s'y plantent.
    """
    layers = 3 if r > 0.1 else 2
    h = r * 1.1 * squash / layers
    for j in range(layers):
        rj = r * (1.0 - 0.16 * j)
        mat = "sandstone" if (j + i) % 2 == 0 else "sandstone_red"
        accent = ("ore", vein) if vein and j == layers - 1 else None
        k.blob(f"{g}_rock_{i}_{j}", rj, (at[0] + 0.012 * j, at[1] - 0.01 * j, h * (j + 0.5)), mat,
               subdivisions=2 if accent else 1, jitter=0.16, scale=(1.2, 1.0, h * 0.62 / rj), rot=(0, 0, seed * 37 + j * 29), seed=seed * 7 + j,
               floor=-rj * 0.85 if j == 0 else None, accent=accent, group=g)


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
    # (rochers [(rayon, position, aplatissement, veines)], cristaux [(rayon, hauteur, pied, inclinaison, cap)])
    (
        [(0.27, (-0.05, 0.05, 0.1), 0.85, veins(9, 30, 0.17)),
         (0.2, (0.2, -0.13, 0.07), 0.75, veins(11, 110, 0.17)),
         (0.15, (-0.24, -0.18, 0.05), 0.7, None),
         (0.07, (0.28, 0.2, 0.02), 0.7, None)],
        [(0.055, 0.26, (0.02, 0.0, 0.22), 14, 20), (0.045, 0.2, (0.12, 0.06, 0.18), 34, 40),
         (0.04, 0.17, (-0.08, -0.05, 0.2), 30, 200), (0.035, 0.13, (0.2, -0.1, 0.14), 40, 300)],
    ),
    (
        [(0.24, (0.08, -0.04, 0.09), 0.9, veins(10, 60, 0.17)),
         (0.22, (-0.16, 0.12, 0.08), 0.8, veins(8, 160, 0.17)),
         (0.12, (-0.2, -0.2, 0.04), 0.7, None),
         (0.08, (0.25, 0.22, 0.03), 0.6, None)],
        [(0.05, 0.28, (0.1, -0.03, 0.2), 10, 300), (0.045, 0.2, (-0.12, 0.13, 0.18), 28, 140),
         (0.04, 0.15, (0.16, 0.1, 0.12), 42, 60), (0.032, 0.12, (-0.03, 0.06, 0.16), 36, 100)],
    ),
    (
        [(0.3, (0.0, 0.0, 0.1), 0.75, veins(8, 90, 0.18)),
         (0.16, (0.24, 0.16, 0.06), 0.8, veins(12, 10, 0.17)),
         (0.12, (-0.22, 0.2, 0.04), 0.7, None),
         (0.09, (0.1, -0.27, 0.03), 0.6, None)],
        [(0.06, 0.24, (-0.04, 0.03, 0.2), 8, 0), (0.045, 0.18, (0.1, -0.06, 0.18), 32, 330),
         (0.042, 0.18, (-0.14, -0.04, 0.16), 34, 190), (0.035, 0.12, (0.24, 0.12, 0.1), 40, 30),
         (0.03, 0.1, (-0.02, 0.15, 0.17), 40, 90)],
    ),
]

for n, (rocks, crystals) in enumerate(LAYOUTS):
    for i, (r, at, squash, vein) in enumerate(rocks):
        rock(f"rocks_{n}", i, r, at, squash, seed=n * 17 + i, vein=vein)
    for i, (r, h, at, tilt, heading) in enumerate(crystals):
        crystal(f"crystals_{n}", i, r * 1.2, h * 1.35, at, tilt, heading)
    for i in range(5):
        a = math.radians(n * 50 + i * 72 + 15)
        k.blob(f"rocks_{n}_chip_{i}", 0.035, (math.cos(a) * 0.36, math.sin(a) * 0.36, 0.01), "sandstone_red" if i % 2 else "sandstone",
               subdivisions=0, jitter=0.25, scale=(1.2, 1, 0.6), seed=n * 5 + i, floor=-0.01, group=f"rocks_{n}")
    k.pivot(f"crystals_{n}", (0, 0, 0.12))

k.build(render=False)

import bpy  # noqa: E402

for n in range(3):
    for g in ("rocks", "crystals"):
        bpy.data.objects[f"{g}_{n}"].location.y += (n - 1) * 0.9
bpy.context.view_layer.update()
k.render(size=700)
