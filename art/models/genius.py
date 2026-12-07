"""Génie : personnage héros unique (docs/design/direction-artistique.md), pas encore placé sur la carte.

Civil élégant, plus élancé que l'ouvrier et le fantassin : tête nue aux cheveux argentés, lunettes,
long manteau aux couleurs de l'équipe ouvert sur un costume sombre, écharpe camel, tablette lumineuse
tenue contre la poitrine. Trait distinctif en silhouette : le manteau qui s'évase jusqu'aux genoux.
"""

import math
import os
import sys

from mathutils import Euler, Vector

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Bone, Kit, pose  # noqa: E402

k = Kit("genius")

HIP, SHOULDER, HAND = 0.37, 0.62, 0.36
SY = 0.12
k.rig([
    Bone("root", (0, 0, 0), (0, 0, 0.12)),
    Bone("hips", (0, 0, HIP), (0, 0, 0.44), "root"),
    Bone("chest", (0, 0, 0.44), (0, 0, 0.645), "hips"),
    Bone("head", (0, 0, 0.645), (0, 0, 0.95), "chest"),
    Bone("arm_l", (0, SY, SHOULDER), (0, SY + 0.01, HAND), "chest"),
    Bone("arm_r", (0, -SY, SHOULDER), (0, -SY - 0.01, HAND), "chest"),
    Bone("leg_l", (0, 0.05, HIP), (0, 0.05, 0.03), "hips"),
    Bone("leg_r", (0, -0.05, HIP), (0, -0.05, 0.03), "hips"),
])

# Jambes : pantalon de costume, chaussures de ville
for side, y in (("l", 0.05), ("r", -0.05)):
    leg = "leg_" + side
    k.box("trouser_" + side, (0.07, 0.065, 0.3), (0, y, 0.215), "suit", bone=leg, taper=(1.1, 1.1))
    k.box("shoe_" + side, (0.12, 0.07, 0.045), (0.022, y, 0.024), "rubber", bevel=0.014, bone=leg)

# Manteau long ouvert : le pan du bas suit le bassin, le haut suit le buste.
k.box("coat_skirt", (0.15, 0.2, 0.2), (-0.006, 0, 0.32), "team", bevel=0.014, bone="hips", taper=(0.88, 0.86))
k.box("coat_top", (0.15, 0.2, 0.2), (-0.006, 0, 0.53), "team", bevel=0.016, bone="chest", taper=(0.95, 1.08))
for y in (0.072, -0.072):
    k.box(f"lapel_{y}", (0.03, 0.045, 0.2), (0.07, y * 0.62, 0.53), "team", bevel=0.008, bone="chest",
          rot=(-12 if y > 0 else 12, 0, 0))
    k.box(f"skirt_edge_{y}", (0.02, 0.05, 0.2), (0.068, y * 0.7, 0.32), "team", bevel=0.006, bone="hips")
k.box("suit_front", (0.02, 0.075, 0.38), (0.068, 0, 0.44), "suit", bevel=0.0, bone="chest", taper=(1.0, 0.75))
k.box("shirt_front", (0.012, 0.04, 0.1), (0.08, 0, 0.56), "shirt", bevel=0.0, bone="chest", taper=(1.0, 1.4))
k.box("tie", (0.01, 0.024, 0.11), (0.087, 0, 0.53), "suit", bevel=0.0, bone="chest", taper=(1.0, 0.7))
k.box("scarf", (0.12, 0.16, 0.04), (0, 0, 0.635), "wood_light", bevel=0.014, bone="chest")
for y in (0.045, -0.045):
    k.box(f"scarf_end_{y}", (0.016, 0.04, 0.17), (0.08, y, 0.54), "wood_light", bevel=0.005, bone="chest")

# Tête nue : cheveux argentés en volume, lunettes, barbe courte
k.sphere("head", 0.098, (0.004, 0, 0.73), "skin", segments=10, rings=6, scale=(0.95, 0.96, 1.05), bone="head", smooth=True)
for y in (0.033, -0.033):
    k.box(f"lens_{y}", (0.012, 0.042, 0.03), (0.097, y, 0.742), "glass", bevel=0.0, bone="head")
    k.box(f"eye_{y}", (0.006, 0.016, 0.022), (0.1, y, 0.742), "eye", bevel=0.0, bone="head")
k.box("frame", (0.014, 0.12, 0.012), (0.1, 0, 0.758), "rubber", bevel=0.0, bone="head")
k.box("nose", (0.028, 0.024, 0.032), (0.104, 0, 0.72), "skin", bevel=0.007, bone="head")
k.box("beard", (0.05, 0.13, 0.05), (0.07, 0, 0.675), "hair_grey", bevel=0.016, bone="head", taper=(1.0, 0.8))
k.box("moustache", (0.022, 0.07, 0.016), (0.1, 0, 0.697), "hair_grey", bevel=0.005, bone="head")
# Chevelure en bataille, blanche : elle se repère de dessus comme le casque des autres personnages.
k.sphere("hair", 0.1, (-0.03, 0, 0.79), "hair_grey", segments=7, rings=4, scale=(1.05, 1.12, 0.78), bone="head")
for y in (0.085, -0.085):
    k.sphere(f"tuft_{y}", 0.05, (-0.03, y, 0.75), "hair_grey", segments=6, rings=3, scale=(1.2, 1.0, 1.1), bone="head")
k.sphere("tuft_back", 0.06, (-0.085, 0, 0.73), "hair_grey", segments=6, rings=3, scale=(0.9, 1.4, 1.0), bone="head")

# Bras : manche de manteau, main nue
for side, y in (("l", SY), ("r", -SY)):
    arm = "arm_" + side
    k.box("sleeve_" + side, (0.066, 0.062, 0.22), (0, y, 0.5), "team", bone=arm, taper=(0.9, 0.9))
    k.box("cuff_" + side, (0.062, 0.058, 0.02), (0, y * 1.03, 0.385), "shirt", bevel=0.0, bone=arm)
    k.box("hand_" + side, (0.05, 0.045, 0.05), (0.004, y * 1.04, HAND), "skin", bevel=0.014, bone=arm)
k.box("index", (0.02, 0.02, 0.05), (0.018, -SY * 1.04, HAND - 0.045), "skin", bevel=0.006, bone="arm_r")

# Tablette lumineuse tenue contre la poitrine, écran tourné vers le visage
TABLET_AT, TILT = Vector((0.16, 0.02, 0.49)), (0, -28, 0)
k.box("tablet", (0.13, 0.17, 0.014), TABLET_AT, "rubber", bevel=0.004, bone="chest", rot=TILT)
k.box("screen", (0.112, 0.15, 0.006), TABLET_AT + Euler([math.radians(a) for a in TILT]).to_matrix() @ Vector((0, 0, 0.009)),
      "team_glow", bevel=0.0, bone="chest", rot=TILT)

# Animations (24 images par seconde) -------------------------------------------------------------

TABLET = pose(pitch=60, roll=40)
TAP, TAP_DOWN = pose(pitch=56, roll=-36), pose(pitch=50, roll=-38)   # l'index pianote sur l'écran


k.action("idle", 72, {
    "arm_l": [(0, TABLET)],
    "arm_r": [(0, TAP), (6, TAP_DOWN), (10, TAP), (14, TAP_DOWN), (20, TAP), (32, pose(pitch=-2, roll=4)),
              (60, pose(pitch=-2, roll=4)), (72, TAP)],
    "head": [(0, pose(pitch=22)), (24, pose(pitch=24, yaw=-4)), (40, pose(pitch=-4, yaw=22)), (60, pose(pitch=-2, yaw=-10)), (72, pose(pitch=22))],
    "chest": [(0, pose(pitch=4)), (36, pose(pitch=1)), (72, pose(pitch=4))],
    "leg_l": [(0, pose(pitch=6, roll=-3))],
    "leg_r": [(0, pose(pitch=-4, roll=3))],
})

STEP = 26
k.action("walk", 14, {
    "leg_l": [(0, pose(pitch=STEP)), (7, pose(pitch=-STEP)), (14, pose(pitch=STEP))],
    "leg_r": [(0, pose(pitch=-STEP)), (7, pose(pitch=STEP)), (14, pose(pitch=-STEP))],
    "arm_l": [(0, TABLET)],
    "arm_r": [(0, pose(pitch=24, roll=-4)), (7, pose(pitch=-24, roll=-4)), (14, pose(pitch=24, roll=-4))],
    "hips": [(0, pose(loc=(0, 0, -0.008)), ), (3, pose(loc=(0, 0, 0.01))), (7, pose(loc=(0, 0, -0.008))),
             (10, pose(loc=(0, 0, 0.01))), (14, pose(loc=(0, 0, -0.008)))],
    "chest": [(0, pose(pitch=-2, yaw=-5)), (7, pose(pitch=-2, yaw=5)), (14, pose(pitch=-2, yaw=-5))],
    "head": [(0, pose(pitch=-4, yaw=3)), (7, pose(pitch=-4, yaw=-3)), (14, pose(pitch=-4, yaw=3))],
})

# Idée : le génie lève l'index au ciel, se redresse, puis revient à sa tablette.
k.action("eureka", 36, {
    "arm_l": [(0, TABLET)],
    "arm_r": [(0, TAP), (8, pose(pitch=165, roll=22)), (11, pose(pitch=155, roll=20)),
              (26, pose(pitch=160, roll=20)), (36, TAP)],
    "chest": [(0, pose(pitch=4)), (8, pose(pitch=-8)), (26, pose(pitch=-6)), (36, pose(pitch=4))],
    "head": [(0, pose(pitch=22)), (8, pose(pitch=-18)), (26, pose(pitch=-14, yaw=8)), (36, pose(pitch=22))],
    "hips": [(0, pose(loc=(0, 0, 0))), (8, pose(loc=(0, 0, 0.02))), (11, pose(loc=(0, 0, 0.012))), (26, pose(loc=(0, 0, 0.012))), (36, pose(loc=(0, 0, 0)))],
    "leg_l": [(0, pose(pitch=6, roll=-3))],
    "leg_r": [(0, pose(pitch=-4, roll=3))],
})

k.build()
