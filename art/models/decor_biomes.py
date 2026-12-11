"""Décor des biomes : petits éléments posés au sol par milliers (MultiMesh), sans rôle dans la partie.

Contrat : chaque élément est un seul objet maillé nommé prop_<nom>, centré à l'origine, pied à z = 0, moins de
150 triangles, plusieurs matériaux permis. Aucun biseau : à cette taille il coûte des triangles sans se voir.
"""

import math
import os
import random
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("decor_biomes")


def seg(g, p0, p1, r0, r1, mat, segments=5):
    """Tronçon cylindrique entre deux points, conique de r0 à r1."""
    dx, dy, dz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
    length = math.sqrt(dx * dx + dy * dy + dz * dz)
    pitch = math.degrees(math.acos(dz / length))
    yaw = math.degrees(math.atan2(dy, dx))
    return k.cyl(f"{g}_seg_{len(k.parts)}", r0, length, ((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2, (p0[2] + p1[2]) / 2),
                 mat, top=r1, segments=segments, bevel=0.0, rot=(0, pitch, yaw), group=g)


def blade(g, a, b, wa, wb, mat, thick=0.008):
    """Feuille plate de a à b, largeur wa puis wb, à plat dans le plan horizontal de son axe."""
    yaw = math.atan2(b[1] - a[1], b[0] - a[0])
    sx, sy = -math.sin(yaw), math.cos(yaw)
    pts = [(x + sx * s * w / 2, y + sy * s * w / 2, z + t) for (x, y, z), w in ((a, wa), (b, wb))
           for s in (-1, 1) for t in (-thick / 2, thick / 2)]
    k.hull(f"{g}_blade_{len(k.parts)}", pts, (0, 0, 0), mat, bevel=0.0, group=g)


def leaf(g, base, yaw_deg, length, rise, droop, width, mat):
    """Feuille arquée en deux tronçons : monte en s'éloignant, retombe jusqu'à la pointe."""
    yaw = math.radians(yaw_deg)
    dx, dy = math.cos(yaw), math.sin(yaw)
    x, y, z = base
    mid = (x + dx * length * 0.45, y + dy * length * 0.45, z + rise)
    tip = (x + dx * length, y + dy * length, z + rise - droop)
    blade(g, base, mid, width * 0.3, width, mat)
    blade(g, mid, tip, width, 0.006, mat)


def paint(obj, mat, test):
    """Second matériau sur les faces qui passent test(centre, normale) : neige ou mousse sur le dessus."""
    mesh = obj.data
    names = [m.name for m in mesh.materials]
    if mat not in names:
        mesh.materials.append(k.material(mat))
        names.append(mat)
    for p in mesh.polygons:
        if p.material_index == 0 and test(p.center, p.normal):
            p.material_index = names.index(mat)


def stone(g, r, at, mat, squash, seed, scale_x=1.25, sub=1, jitter=0.22):
    """Pierre posée à plat : icosphère déformée dont la base est coupée puis ramenée au sol."""
    return k.blob(f"{g}_stone_{len(k.parts)}", r, (at[0], at[1], r * 0.3 * squash), mat, subdivisions=sub, jitter=jitter,
                  scale=(scale_x, 1.0, squash), seed=seed, floor=-r * 0.3, group=g)


def on_top(limit):
    return lambda c, n: n.z > limit


# Saguaro : fût côtelé, deux bras coudés qui remontent.
g = "prop_cactus_tall"
k.cyl(f"{g}_trunk", 0.05, 0.56, (0, 0, 0.28), "cactus", top=0.044, segments=6, bevel=0.0, group=g)
k.cyl(f"{g}_top", 0.044, 0.05, (0, 0, 0.585), "cactus", top=0.02, segments=6, bevel=0.0, group=g)
for side, (h, reach, up) in ((1, (0.26, 0.11, 0.16)), (-1, (0.34, 0.09, 0.12))):
    elbow = (side * reach, 0.0, h)
    seg(g, (0, 0, h - 0.03), elbow, 0.032, 0.032, "cactus")
    tip = (side * reach, 0.0, h + up)
    seg(g, (side * reach, 0.0, h - 0.025), tip, 0.032, 0.028, "cactus")
    k.cyl(f"{g}_armtop_{side}", 0.028, 0.03, (tip[0], tip[1], tip[2] + 0.015), "cactus", top=0.012, segments=5,
          bevel=0.0, group=g)

# Cactus boule : deux tonneaux côtelés, une fleur sur le plus grand.
g = "prop_cactus_round"
k.lathe(f"{g}_big", [(0.07, 0.0), (0.095, 0.05), (0.09, 0.12), (0.05, 0.16), (0.0, 0.165)], (0, 0, 0), "cactus",
        segments=8, group=g)
k.lathe(f"{g}_small", [(0.045, 0.0), (0.06, 0.035), (0.05, 0.08), (0.0, 0.09)], (0.12, 0.06, 0), "cactus", segments=7,
        group=g)
k.cyl(f"{g}_flower", 0.035, 0.03, (0.0, 0.0, 0.17), "leaves_bloom", top=0.01, segments=5, bevel=0.0, group=g)

# Buisson sec : touffe basse et grise, rameaux qui dépassent.
g = "prop_dry_bush"
for i, (r, at) in enumerate([(0.11, (0.0, 0.0, 0.08)), (0.08, (0.1, 0.05, 0.06)), (0.08, (-0.08, 0.07, 0.07))]):
    k.blob(f"{g}_puff_{i}", r, at, "leaves_savanna_dry", subdivisions=1, jitter=0.3, scale=(1, 1, 0.7), seed=10 + i,
           group=g)
for i, a in enumerate((20, 140, 250)):
    ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
    seg(g, (ca * 0.05, sa * 0.05, 0.06), (ca * 0.17, sa * 0.17, 0.2), 0.01, 0.004, "wood", segments=3)

# Grès : bloc en deux strates, ocre sur rouge.
g = "prop_sand_rock"
stone(g, 0.16, (0, 0, 0), "sandstone_red", 0.45, seed=20)
k.blob(f"{g}_top", 0.12, (0.02, -0.01, 0.1), "sandstone", subdivisions=1, jitter=0.18, scale=(1.25, 1, 0.42), seed=21,
       rot=(0, 0, 30), group=g)

# Fougère : rosette de frondes arquées.
g = "prop_fern"
for i in range(6):
    leaf(g, (0, 0, 0.004), i * 60 + 10, 0.24 if i % 2 else 0.2, 0.2, 0.15, 0.08, "leaves_light" if i % 2 else "leaves_jungle")

# Buisson de jungle : larges feuilles dressées en éventail autour d'un cœur sombre.
g = "prop_jungle_bush"
k.blob(f"{g}_heart", 0.09, (0, 0, 0.048), "leaves_jungle_dark", subdivisions=1, jitter=0.2, scale=(1, 1, 0.8), seed=30,
       floor=-0.06, group=g)
for i in range(7):
    a = math.radians(i * 360 / 7 + 25)
    reach, lift = (0.26, 0.2) if i % 2 else (0.2, 0.28)
    blade(g, (math.cos(a) * 0.03, math.sin(a) * 0.03, 0.03), (math.cos(a) * reach, math.sin(a) * reach, lift), 0.05, 0.13,
          "leaves_jungle" if i % 2 else "leaves_banana")

# Rocher enneigé : granite coiffé de neige.
g = "prop_snow_rock"
obj = stone(g, 0.16, (0, 0, 0), "rock", 0.7, seed=40)
paint(obj, "snow", on_top(0.78))
obj = stone(g, 0.08, (0.15, 0.08, 0), "rock", 0.6, seed=41)
paint(obj, "snow", on_top(0.78))

# Buisson enneigé : touffe de conifère nain, neige sur le dessus.
g = "prop_snow_bush"
for i, (r, x, y) in enumerate([(0.13, 0.0, 0.0), (0.09, 0.11, -0.05)]):
    obj = k.blob(f"{g}_puff_{i}", r, (x, y, r * 0.6 * 0.75), "leaves_dark", subdivisions=2 - i, jitter=0.16,
                 scale=(1, 1, 0.75), seed=50 + i, floor=-r * 0.6, group=g)
    paint(obj, "snow", on_top(0.82))

# Termitière : cathédrale de terre rouge, flèche principale et contrefort.
g = "prop_termite_mound"
k.lathe(f"{g}_spire", [(0.13, 0.0), (0.11, 0.1), (0.075, 0.24), (0.05, 0.36), (0.02, 0.46), (0.0, 0.48)], (0, 0, 0),
        "termite_clay", segments=7, group=g)
k.lathe(f"{g}_side", [(0.08, 0.0), (0.06, 0.1), (0.03, 0.22), (0.0, 0.25)], (0.1, 0.05, 0), "termite_clay",
        segments=6, group=g)

# Hautes herbes sèches : touffe de brins qui s'évasent.
g = "prop_tall_grass"
rng = random.Random(60)
for i in range(12):
    a = math.radians(i * 30 + rng.uniform(-12, 12))
    h = rng.uniform(0.28, 0.42)
    lean = rng.uniform(10, 26)
    x, y = math.cos(a) * 0.04, math.sin(a) * 0.04
    k.cyl(f"{g}_blade_{i}", 0.016, h, (x + math.sin(math.radians(lean)) * h / 2 * math.cos(a),
                                       y + math.sin(math.radians(lean)) * h / 2 * math.sin(a), math.cos(math.radians(lean)) * h / 2),
          "hay" if i % 3 else "crop", top=0.0, segments=3, bevel=0.0, rot=(0, lean, math.degrees(a)), group=g)

# Rocher alpin : bloc anguleux gris, un éclat sombre à côté.
g = "prop_alpine_rock"
stone(g, 0.17, (0, 0, 0), "rock", 0.85, seed=70, scale_x=1.1, jitter=0.3)
stone(g, 0.09, (0.17, -0.06, 0), "rock_dark", 0.7, seed=71, jitter=0.3)

# Bois flotté : tronc blanchi couché, coudé, une racine qui se relève.
g = "prop_driftwood"
seg(g, (-0.26, -0.04, 0.035), (0.02, 0.0, 0.04), 0.04, 0.036, "driftwood", segments=5)
seg(g, (0.0, 0.0, 0.04), (0.24, 0.07, 0.03), 0.036, 0.022, "driftwood", segments=5)
seg(g, (-0.24, -0.04, 0.04), (-0.3, 0.06, 0.12), 0.022, 0.01, "driftwood", segments=4)
seg(g, (-0.25, -0.05, 0.03), (-0.33, -0.1, 0.08), 0.018, 0.008, "driftwood", segments=4)

# Rocher de plage : galets clairs, lisses et plats.
g = "prop_shell_rock"
stone(g, 0.15, (0, 0, 0), "rock_pale", 0.5, seed=80, jitter=0.12)
stone(g, 0.07, (0.15, 0.06, 0), "rock_pale", 0.5, seed=81, jitter=0.12)
stone(g, 0.05, (-0.12, 0.1, 0), "sandstone", 0.5, seed=82, jitter=0.12)

# Colonne en ruine : socle, fût cannelé brisé en biais, un tambour tombé au pied.
g = "prop_ruin_column"
k.box(f"{g}_plinth", (0.2, 0.2, 0.06), (0, 0, 0.03), "ruin_stone", bevel=0.0, group=g)
shaft = []
for i in range(8):
    a = math.tau * i / 8
    x, y = math.cos(a) * 0.065, math.sin(a) * 0.065
    shaft += [(x, y, 0.06), (x * 0.92, y * 0.92, 0.5 + 0.1 * math.cos(a - 0.6) + (0.03 if i % 3 == 0 else 0.0))]
k.hull(f"{g}_shaft", shaft, (0, 0, 0), "ruin_stone", bevel=0.0, group=g)
k.cyl(f"{g}_drum", 0.06, 0.12, (0.17, 0.1, 0.06), "ruin_stone", segments=8, bevel=0.0, rot=(90, 0, 70), group=g)

# Pan de mur effondré (0,8 m, pour rester dans sa case une fois tourné) : maçonnerie au sommet déchiqueté, blocs tombés devant.
g = "prop_ruin_wall"
k.extrude(f"{g}_wall", [(-0.4, 0.0), (0.4, 0.0), (0.4, 0.16), (0.29, 0.26), (0.19, 0.24), (0.1, 0.42), (-0.03, 0.5),
                        (-0.13, 0.36), (-0.24, 0.4), (-0.34, 0.22), (-0.4, 0.26)],
          0.12, (0, 0, 0), "ruin_stone", bevel=0.0, group=g)
for i, (x, y, rz) in enumerate([(0.22, 0.11, 15), (0.33, 0.12, -30), (-0.16, 0.11, 40)]):
    k.box(f"{g}_block_{i}", (0.12, 0.08, 0.07), (x, y, 0.035), "ruin_stone" if i % 2 else "rock_pale", bevel=0.0,
          rot=(0, 0, rz), group=g)

k.build(render=False)

# Vignette : les éléments en rangs de cinq (après l'export, qui les garde tous à l'origine).
import bpy  # noqa: E402

props = sorted((o for o in bpy.data.objects if o.name.startswith("prop_")), key=lambda o: o.name)
for o in props:
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    zmin = min(v.co.z for v in o.data.vertices)
    print(f"[art] {o.name}: {tris} triangles, hauteur {max(v.co.z for v in o.data.vertices):.2f}, pied {zmin:.3f}")
    assert tris < 150, f"{o.name} : {tris} triangles"
for i, o in enumerate(props):
    o.location = ((i // 5 - 1) * 0.9, (i % 5 - 2) * 0.9, 0)
bpy.context.view_layer.update()
k.render(size=900)
