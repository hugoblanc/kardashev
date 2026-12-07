"""Fantassin : soldat contemporain stylisé (docs/design/direction-artistique.md).

Se distingue de l'ouvrier en silhouette : casque rond sans bord, carrure plus large (plaques et épaulettes
aux couleurs de l'équipe), fusil surdimensionné tenu en travers de la poitrine. Le fusil a son propre os
("gun", enfant du buste) : au repos il est en travers, au tir il monte à l'épaule et recule.
La géométrie du fusil est dessinée en position épaulée (pose de repos de l'os).
"""

import os
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Bone, Kit, pose  # noqa: E402

k = Kit("infantry")

HIP, SHOULDER, HAND = 0.31, 0.575, 0.30
SY = 0.145                       # demi-largeur d'épaules : plus carré que l'ouvrier (0,125)
GUN = (0.25, -0.04, 0.53)        # poignée du fusil épaulé, sous l'œil droit
k.rig([
    Bone("root", (0, 0, 0), (0, 0, 0.12)),
    Bone("hips", (0, 0, HIP), (0, 0, 0.38), "root"),
    Bone("chest", (0, 0, 0.38), (0, 0, 0.6), "hips"),
    Bone("head", (0, 0, 0.6), (0, 0, 0.9), "chest"),
    Bone("arm_l", (0, SY, SHOULDER), (0, SY + 0.01, HAND), "chest"),
    Bone("arm_r", (0, -SY, SHOULDER), (0, -SY - 0.01, HAND), "chest"),
    Bone("leg_l", (0, 0.056, HIP), (0, 0.056, 0.03), "hips"),
    Bone("leg_r", (0, -0.056, HIP), (0, -0.056, 0.03), "hips"),
    Bone("gun", GUN, (GUN[0], GUN[1], GUN[2] + 0.1), "chest"),
])

# Jambes : treillis, genouillères, rangers
for side, y in (("l", 0.056), ("r", -0.056)):
    leg = "leg_" + side
    k.box("pant_" + side, (0.085, 0.078, 0.22), (0, y, 0.19), "olive", bone=leg, taper=(1.12, 1.1))
    k.box("knee_" + side, (0.03, 0.06, 0.05), (0.045, y, 0.17), "olive_dark", bevel=0.0, bone=leg)
    k.box("boot_" + side, (0.125, 0.085, 0.075), (0.018, y, 0.038), "boot", bevel=0.018, bone=leg)
k.box("pelvis", (0.125, 0.19, 0.08), (0, 0, 0.31), "olive", bone="hips")
k.box("belt", (0.135, 0.2, 0.035), (0, 0, 0.348), "olive_dark", bevel=0.008, bone="hips")
for y in (0.075, -0.075):
    k.box(f"hip_pouch_{y}", (0.05, 0.045, 0.06), (0.03, y * 1.25, 0.33), "olive_dark", bevel=0.0, bone="hips")

# Buste : veste de treillis sous un gilet porte-plaques aux couleurs de l'équipe
k.box("jacket", (0.13, 0.2, 0.2), (0, 0, 0.47), "olive", bone="chest", taper=(1.0, 1.1))
k.box("vest", (0.165, 0.225, 0.17), (0, 0, 0.465), "team", bevel=0.018, bone="chest", taper=(0.96, 1.06))
for y in (0.075, -0.075):
    k.box(f"vest_strap_{y}", (0.15, 0.06, 0.04), (0, y, 0.565), "team", bevel=0.012, bone="chest")
k.box("mag_pouches", (0.035, 0.17, 0.06), (0.095, 0, 0.42), "olive_dark", bevel=0.01, bone="chest")
k.box("collar", (0.11, 0.15, 0.035), (-0.005, 0, 0.59), "olive_dark", bevel=0.012, bone="chest")
k.box("pack", (0.08, 0.17, 0.16), (-0.12, 0, 0.47), "olive_dark", bevel=0.02, bone="chest", taper=(0.9, 0.95))
k.box("pack_flap", (0.085, 0.175, 0.03), (-0.12, 0, 0.555), "team", bevel=0.01, bone="chest")

# Tête : casque rond enveloppant, sans bord, avec des lunettes relevées
k.sphere("head", 0.1, (0.006, 0, 0.67), "skin", segments=10, rings=6, scale=(0.95, 1.0, 1.0), bone="head", smooth=True)
for y in (0.034, -0.034):
    k.box(f"eye_{y}", (0.012, 0.02, 0.03), (0.096, y, 0.672), "eye", bevel=0.0, bone="head")
k.box("nose", (0.03, 0.028, 0.03), (0.104, 0, 0.652), "skin", bevel=0.007, bone="head")
for y in (0.085, -0.085):
    k.box(f"chinstrap_{y}", (0.02, 0.012, 0.09), (0.03, y, 0.65), "rubber", bevel=0.0, rot=(0, -20, 0), bone="head")
k.dome("helmet", 0.126, (-0.008, 0, 0.705), "olive", segments=12, rings=4, height=0.105, bone="head")
k.cyl("helmet_rim", 0.13, 0.026, (-0.008, 0, 0.705), "olive", segments=12, bevel=0.008, bone="head")
k.cyl("helmet_band", 0.124, 0.034, (-0.008, 0, 0.738), "team", segments=12, bevel=0.0, bone="head")
k.box("goggles", (0.03, 0.15, 0.035), (0.1, 0, 0.758), "rubber", bevel=0.01, bone="head")
for y in (0.036, -0.036):
    k.box(f"lens_{y}", (0.012, 0.05, 0.026), (0.114, y, 0.758), "glass", bevel=0.0, bone="head")

# Bras : manche, épaulette d'équipe, gant
for side, y in (("l", SY), ("r", -SY)):
    arm = "arm_" + side
    k.box("sleeve_" + side, (0.072, 0.068, 0.19), (0, y, 0.44), "olive", bone=arm, taper=(0.9, 0.9))
    k.box("pad_" + side, (0.115, 0.095, 0.075), (0, y * 1.04, 0.545), "team", bevel=0.02, bone=arm)
    k.box("glove_" + side, (0.066, 0.062, 0.065), (0.004, y * 1.05, HAND), "rubber", bevel=0.016, bone=arm)


# Fusil : dessiné le long de +X avec la poignée à l'origine, puis posé épaulé sur l'os "gun".
def rifle_part(fn, *args, **kw):
    obj = fn(*args, bone="gun", **kw)
    obj.data.transform(Matrix.Translation(Vector(GUN)))
    return obj


rifle_part(k.box, "stock", (0.13, 0.04, 0.075), (-0.14, 0, -0.01), "rubber", bevel=0.01)
rifle_part(k.box, "receiver", (0.19, 0.05, 0.07), (0.015, 0, 0.0), "metal", bevel=0.01)
rifle_part(k.box, "handguard", (0.17, 0.05, 0.055), (0.19, 0, 0.005), "rubber", bevel=0.01)
rifle_part(k.cyl, "barrel", 0.015, 0.12, (0.32, 0, 0.012), "metal", rot=(0, 90, 0), segments=6, bevel=0.0)
rifle_part(k.box, "muzzle", (0.04, 0.036, 0.036), (0.385, 0, 0.012), "metal", bevel=0.0)
rifle_part(k.box, "magazine", (0.045, 0.036, 0.095), (0.07, 0, -0.07), "rubber", bevel=0.008, rot=(0, -12, 0))
rifle_part(k.box, "grip", (0.035, 0.032, 0.065), (-0.015, 0, -0.055), "rubber", bevel=0.0, rot=(0, 15, 0))
rifle_part(k.box, "optic", (0.08, 0.034, 0.04), (0.03, 0, 0.055), "metal", bevel=0.0)

# Animations (24 images par seconde) -------------------------------------------------------------

# Fusil en travers de la poitrine, canon vers le haut à gauche ; les mains suivent.
CARRY = pose(pitch=-45, yaw=82, roll=-20, loc=(-0.1, -0.03, -0.15))
CARRY_ARMS = {"arm_r": pose(pitch=32, roll=-14), "arm_l": pose(pitch=55, roll=34)}
# Fusil épaulé (pose de repos de l'os), les deux bras tendus vers l'avant.
AIM_ARMS = {"arm_r": pose(pitch=66, roll=-12), "arm_l": pose(pitch=74, roll=30)}


def held(p: dict, **extra):
    return {b: [(0, v)] for b, v in {**p, **extra}.items()}


k.action("idle", 48, {
    **held(CARRY_ARMS),
    "gun": [(0, CARRY)],
    "chest": [(0, pose(pitch=1)), (24, pose(pitch=3)), (48, pose(pitch=1))],
    "head": [(0, pose()), (16, pose(yaw=20)), (32, pose(yaw=-14, pitch=-4)), (48, pose())],
    "leg_l": [(0, pose(roll=-4))],
    "leg_r": [(0, pose(roll=4))],
})

STEP = 30
k.action("walk", 12, {
    "leg_l": [(0, pose(pitch=STEP)), (6, pose(pitch=-STEP)), (12, pose(pitch=STEP))],
    "leg_r": [(0, pose(pitch=-STEP)), (6, pose(pitch=STEP)), (12, pose(pitch=-STEP))],
    "arm_r": [(0, pose(pitch=28, roll=-14)), (6, pose(pitch=36, roll=-14)), (12, pose(pitch=28, roll=-14))],
    "arm_l": [(0, pose(pitch=58, roll=34)), (6, pose(pitch=52, roll=34)), (12, pose(pitch=58, roll=34))],
    "gun": [(0, CARRY)],
    "hips": [(0, pose(loc=(0, 0, -0.01))), (3, pose(loc=(0, 0, 0.014))), (6, pose(loc=(0, 0, -0.01))),
             (9, pose(loc=(0, 0, 0.014))), (12, pose(loc=(0, 0, -0.01)))],
    "chest": [(0, pose(pitch=9, yaw=-5)), (6, pose(pitch=9, yaw=5)), (12, pose(pitch=9, yaw=-5))],
    "head": [(0, pose(pitch=-7, yaw=4)), (6, pose(pitch=-7, yaw=-4)), (12, pose(pitch=-7, yaw=4))],
})

STANCE = {"leg_l": pose(pitch=16, roll=-3), "leg_r": pose(pitch=-12, roll=3)}
k.action("aim", 48, {
    **held(AIM_ARMS, **STANCE),
    "gun": [(0, pose()), (24, pose(pitch=-2, yaw=2)), (48, pose())],
    "chest": [(0, pose(pitch=6)), (24, pose(pitch=7, yaw=2)), (48, pose(pitch=6))],
    "head": [(0, pose(pitch=6, roll=-6))],
    "hips": [(0, pose(loc=(0, 0, -0.012)))],
})

# Tir : une seconde, le temps de recharge du fantassin. Le coup part à l'image 0 (WorldView dessine l'éclair),
# le fusil recule et se cabre aussitôt, le buste encaisse, puis tout revient en visée.
KICK, HOLD, BACK = 2, 4, 10
k.action("fire", 24, {
    **held(STANCE),
    "gun": [(0, pose()), (KICK, pose(pitch=-24, loc=(-0.08, 0, 0.025))), (HOLD, pose(pitch=-22, loc=(-0.07, 0, 0.02))), (BACK, pose(pitch=-3, loc=(-0.01, 0, 0))), (16, pose()), (24, pose())],
    "arm_r": [(0, AIM_ARMS["arm_r"]), (KICK, pose(pitch=54, roll=-12)), (HOLD, pose(pitch=55, roll=-12)), (BACK, pose(pitch=64, roll=-12)), (16, AIM_ARMS["arm_r"]), (24, AIM_ARMS["arm_r"])],
    "arm_l": [(0, AIM_ARMS["arm_l"]), (KICK, pose(pitch=88, roll=30)), (HOLD, pose(pitch=86, roll=30)), (BACK, pose(pitch=76, roll=30)), (16, AIM_ARMS["arm_l"]), (24, AIM_ARMS["arm_l"])],
    "chest": [(0, pose(pitch=6)), (KICK, pose(pitch=-8)), (HOLD, pose(pitch=-7)), (BACK, pose(pitch=4)), (16, pose(pitch=6)), (24, pose(pitch=6))],
    "head": [(0, pose(pitch=6, roll=-6)), (KICK, pose(pitch=-4, roll=-6)), (BACK, pose(pitch=5, roll=-6)), (24, pose(pitch=6, roll=-6))],
    "hips": [(0, pose(loc=(0, 0, -0.012))), (KICK, pose(loc=(-0.015, 0, -0.008))), (BACK, pose(loc=(0, 0, -0.012))), (24, pose(loc=(0, 0, -0.012)))],
})

k.build()
