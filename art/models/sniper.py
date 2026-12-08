"""Tireur d'élite : fantassin léger à longue portée (docs/design/direction-artistique.md).

Se distingue du fantassin en silhouette : chapeau de brousse à large bord mou au lieu du casque rond, cape de
camouflage à touffes de feuillage sur les épaules, pas de gilet porte-plaques, et un long fusil à lunette et bipied
porté sur l'épaule (canon vers le haut, en arrière). L'équipe se lit sur le foulard des épaules, la calotte du chapeau
et les brassards. Les jambes ont un genou (cuisse et tibia) pour le tir à genou.
La géométrie du fusil est dessinée en position épaulée (pose de repos de l'os "gun").
"""

import os
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Bone, Kit, pose  # noqa: E402

k = Kit("sniper")

HIP, KNEE, SHOULDER, HAND = 0.31, 0.17, 0.575, 0.30
SY = 0.135
LY = 0.056
GUN = (0.25, -0.04, 0.53)
k.rig([
    Bone("root", (0, 0, 0), (0, 0, 0.12)),
    Bone("hips", (0, 0, HIP), (0, 0, 0.38), "root"),
    Bone("chest", (0, 0, 0.38), (0, 0, 0.6), "hips"),
    Bone("head", (0, 0, 0.6), (0, 0, 0.9), "chest"),
    Bone("arm_l", (0, SY, SHOULDER), (0, SY + 0.01, HAND), "chest"),
    Bone("arm_r", (0, -SY, SHOULDER), (0, -SY - 0.01, HAND), "chest"),
    Bone("leg_l", (0, LY, HIP), (0, LY, KNEE), "hips"),
    Bone("leg_r", (0, -LY, HIP), (0, -LY, KNEE), "hips"),
    Bone("shin_l", (0, LY, KNEE), (0, LY, 0.03), "leg_l"),
    Bone("shin_r", (0, -LY, KNEE), (0, -LY, 0.03), "leg_r"),
    Bone("gun", GUN, (GUN[0], GUN[1], GUN[2] + 0.1), "chest"),
])

# Jambes : treillis, genouillère, rangers
for side, y in (("l", LY), ("r", -LY)):
    k.box("thigh_" + side, (0.088, 0.08, 0.16), (0, y, 0.235), "olive", bone="leg_" + side, taper=(1.1, 1.08))
    k.box("shin_" + side, (0.078, 0.072, 0.13), (0, y, 0.115), "olive", bone="shin_" + side)
    k.box("knee_" + side, (0.035, 0.064, 0.055), (0.04, y, 0.165), "olive_dark", bevel=0.008, bone="shin_" + side)
    k.box("boot_" + side, (0.125, 0.085, 0.075), (0.018, y, 0.038), "boot", bevel=0.018, bone="shin_" + side)
k.box("pelvis", (0.12, 0.18, 0.08), (0, 0, 0.31), "olive", bone="hips")
k.box("belt", (0.13, 0.19, 0.03), (0, 0, 0.348), "olive_dark", bevel=0.008, bone="hips")
k.box("hip_pouch", (0.05, 0.045, 0.06), (0.02, 0.1, 0.33), "olive_dark", bevel=0.0, bone="hips")

# Buste : veste de treillis, foulard d'équipe sur les épaules, cape de feuillage dans le dos
k.box("jacket", (0.125, 0.19, 0.2), (0, 0, 0.47), "olive", bone="chest", taper=(1.0, 1.1))
k.box("scarf", (0.17, 0.265, 0.075), (-0.01, 0, 0.555), "team", bevel=0.02, bone="chest", taper=(0.82, 0.78))
k.box("scarf_tail", (0.03, 0.09, 0.1), (0.07, 0.02, 0.5), "team", bevel=0.01, rot=(0, 0, 8), bone="chest")
k.beam("sling", (0.068, 0.09, 0.53), (0.068, -0.09, 0.39), (0.03, 0.012), "team", bevel=0.0, bone="chest")
k.box("ammo_pouch", (0.03, 0.08, 0.05), (0.07, 0.045, 0.42), "olive_dark", bevel=0.008, bone="chest")
k.blob("ghillie_back", 0.1, (-0.085, 0, 0.5), "leaves_dark", subdivisions=1, jitter=0.25, scale=(0.55, 1.05, 1.0), seed=3, bone="chest")
for i, (x, y, z, m) in enumerate([(-0.06, 0.085, 0.585, "leaves"), (-0.07, -0.08, 0.59, "leaves"), (-0.11, 0.0, 0.58, "leaves")]):
    k.blob(f"tuft_{i}", 0.045, (x, y, z), m, subdivisions=1, jitter=0.3, scale=(1.0, 1.0, 0.7), seed=10 + i, bone="chest")

# Tête : chapeau de brousse à bord mou, calotte d'équipe (lisible de dessus), touffes de feuillage
k.sphere("head", 0.1, (0.006, 0, 0.665), "skin", segments=10, rings=5, scale=(0.95, 1.0, 1.0), bone="head", smooth=True)
for y in (0.034, -0.034):
    k.box(f"eye_{y}", (0.012, 0.02, 0.03), (0.096, y, 0.668), "eye", bevel=0.0, bone="head")
k.box("nose", (0.03, 0.028, 0.03), (0.104, 0, 0.648), "skin", bevel=0.007, bone="head")
k.box("face_paint", (0.012, 0.15, 0.018), (0.093, 0, 0.64), "olive_dark", bevel=0.0, bone="head")
k.cyl("brim", 0.175, 0.03, (0.0, 0, 0.71), "olive", top=0.11, segments=12, bevel=0.0, bone="head")
k.cyl("crown", 0.104, 0.085, (-0.004, 0, 0.76), "team", top=0.09, segments=12, bevel=0.0, bone="head")
k.cyl("hat_band", 0.108, 0.03, (-0.004, 0, 0.732), "olive_dark", top=0.104, segments=12, bevel=0.0, bone="head")
for i, (x, y, m) in enumerate([(-0.03, 0.05, "leaves"), (0.0, -0.05, "leaves_dark")]):
    k.blob(f"hat_tuft_{i}", 0.032, (x, y, 0.8), m, subdivisions=1, jitter=0.3, scale=(1.0, 1.0, 0.8), seed=20 + i, bone="head")

# Bras : manche, brassard d'équipe, gant
for side, y in (("l", SY), ("r", -SY)):
    arm = "arm_" + side
    k.box("sleeve_" + side, (0.07, 0.066, 0.2), (0, y, 0.45), "olive", bone=arm, taper=(0.9, 0.9))
    k.box("armband_" + side, (0.078, 0.074, 0.05), (0, y * 1.02, 0.5), "team", bevel=0.01, bone=arm)
    k.box("glove_" + side, (0.064, 0.06, 0.062), (0.004, y * 1.05, HAND), "rubber", bevel=0.016, bone=arm)


# Fusil de précision : dessiné le long de +X avec la poignée à l'origine, puis posé épaulé sur l'os "gun".
def rifle_part(fn, *args, **kw):
    obj = fn(*args, bone="gun", **kw)
    obj.data.transform(Matrix.Translation(Vector(GUN)))
    return obj


rifle_part(k.box, "stock", (0.17, 0.04, 0.075), (-0.15, 0, -0.012), "wood", bevel=0.012)
rifle_part(k.box, "cheek", (0.08, 0.036, 0.03), (-0.12, 0, 0.035), "wood", bevel=0.008)
rifle_part(k.box, "butt", (0.02, 0.044, 0.085), (-0.24, 0, -0.012), "rubber", bevel=0.0)
rifle_part(k.box, "receiver", (0.17, 0.044, 0.055), (0.03, 0, 0.0), "metal", bevel=0.008)
rifle_part(k.box, "grip", (0.035, 0.032, 0.065), (-0.015, 0, -0.05), "wood", bevel=0.0, rot=(0, 15, 0))
rifle_part(k.box, "magazine", (0.04, 0.03, 0.05), (0.06, 0, -0.045), "metal", bevel=0.0)
rifle_part(k.box, "bolt", (0.02, 0.05, 0.016), (0.0, -0.035, 0.012), "metal_light", bevel=0.0)
rifle_part(k.box, "forend", (0.2, 0.046, 0.046), (0.21, 0, -0.002), "wood", bevel=0.01)
rifle_part(k.cyl, "barrel", 0.011, 0.3, (0.43, 0, 0.008), "metal", rot=(0, 90, 0), segments=6, bevel=0.0)
rifle_part(k.box, "brake", (0.055, 0.032, 0.032), (0.595, 0, 0.008), "metal", bevel=0.0)
rifle_part(k.cyl, "scope", 0.021, 0.2, (0.04, 0, 0.068), "rubber", rot=(0, 90, 0), segments=8, bevel=0.0)
rifle_part(k.cyl, "scope_bell", 0.03, 0.05, (0.15, 0, 0.068), "rubber", top=0.022, rot=(0, -90, 0), segments=8, bevel=0.0)
rifle_part(k.cyl, "scope_eye", 0.026, 0.035, (-0.07, 0, 0.068), "rubber", rot=(0, 90, 0), segments=8, bevel=0.0)
rifle_part(k.cyl, "lens", 0.025, 0.006, (0.176, 0, 0.068), "glass", rot=(0, 90, 0), segments=8, bevel=0.0)
for x in (-0.01, 0.09):
    rifle_part(k.box, f"mount_{x}", (0.02, 0.026, 0.04), (x, 0, 0.04), "metal", bevel=0.0)
for y in (0.016, -0.016):
    rifle_part(k.beam, f"bipod_{y}", (0.3, 0, -0.012), (0.36, y * 3, -0.13), 0.012, "metal", bevel=0.0)

# Animations (24 images par seconde) -------------------------------------------------------------

# Fusil sur l'épaule droite, canon vers le haut en arrière, la main droite sur la poignée devant la poitrine.
CARRY = pose(pitch=-132, loc=(-0.15, -0.105, -0.1))
CARRY_R = pose(pitch=40, roll=-4)
# Fusil épaulé (pose de repos de l'os), les deux bras tendus vers l'avant.
AIM_ARMS = {"arm_r": pose(pitch=66, roll=-12), "arm_l": pose(pitch=80, roll=30)}
# À genou : genou gauche levé devant, genou droit au sol, le bassin descend de la hauteur d'une cuisse.
KNEEL = {
    "hips": pose(loc=(-0.03, 0, -0.13)),
    "leg_l": pose(pitch=82, roll=-6), "shin_l": pose(pitch=-84),
    "leg_r": pose(pitch=-14, roll=4), "shin_r": pose(pitch=-76),
}


def held(p: dict, **extra):
    return {b: [(0, v)] for b, v in {**p, **extra}.items()}


k.action("idle", 48, {
    "gun": [(0, CARRY)],
    "arm_r": [(0, CARRY_R)],
    "arm_l": [(0, pose(pitch=-3, roll=5)), (24, pose(pitch=3, roll=6)), (48, pose(pitch=-3, roll=5))],
    "chest": [(0, pose(pitch=1)), (24, pose(pitch=3)), (48, pose(pitch=1))],
    "head": [(0, pose()), (16, pose(yaw=24)), (32, pose(yaw=-18, pitch=-3)), (48, pose())],
    "leg_l": [(0, pose(roll=-3))],
    "leg_r": [(0, pose(roll=3))],
})

STEP = 30
k.action("walk", 12, {
    "leg_l": [(0, pose(pitch=STEP)), (6, pose(pitch=-STEP)), (12, pose(pitch=STEP))],
    "leg_r": [(0, pose(pitch=-STEP)), (6, pose(pitch=STEP)), (12, pose(pitch=-STEP))],
    "shin_l": [(0, pose(pitch=-6)), (3, pose(pitch=-10)), (6, pose(pitch=-30)), (9, pose(pitch=-26)), (12, pose(pitch=-6))],
    "shin_r": [(0, pose(pitch=-30)), (3, pose(pitch=-26)), (6, pose(pitch=-6)), (9, pose(pitch=-10)), (12, pose(pitch=-30))],
    "arm_l": [(0, pose(pitch=-26, roll=5)), (6, pose(pitch=26, roll=5)), (12, pose(pitch=-26, roll=5))],
    "arm_r": [(0, CARRY_R), (6, pose(pitch=44, roll=-4)), (12, CARRY_R)],
    "gun": [(0, CARRY)],
    "hips": [(0, pose(loc=(0, 0, -0.01))), (3, pose(loc=(0, 0, 0.012))), (6, pose(loc=(0, 0, -0.01))),
             (9, pose(loc=(0, 0, 0.012))), (12, pose(loc=(0, 0, -0.01)))],
    "chest": [(0, pose(pitch=7, yaw=-5)), (6, pose(pitch=7, yaw=5)), (12, pose(pitch=7, yaw=-5))],
    "head": [(0, pose(pitch=-5, yaw=4)), (6, pose(pitch=-5, yaw=-4)), (12, pose(pitch=-5, yaw=4))],
})

AIM_CHEST = pose(pitch=8)
AIM_HEAD = pose(pitch=4, roll=-8)
k.action("aim", 48, {
    **held(AIM_ARMS, **KNEEL),
    "gun": [(0, pose(pitch=-6)), (24, pose(pitch=-7, yaw=1)), (48, pose(pitch=-6))],
    "chest": [(0, AIM_CHEST), (24, pose(pitch=9)), (48, AIM_CHEST)],
    "head": [(0, AIM_HEAD)],
})

# Tir : 1,75 s, le temps de recharge du tireur. Le coup part à l'image 0 : gros recul (le fusil se cabre, le buste
# part en arrière), retour en visée, puis la main droite manœuvre la culasse avant le coup suivant.
KICK, HOLD, BACK, BOLT, BOLT_END = 2, 5, 12, 20, 30
AR, AL = AIM_ARMS["arm_r"], AIM_ARMS["arm_l"]
k.action("fire", 42, {
    **held(KNEEL),
    "gun": [(0, pose(pitch=-6)), (KICK, pose(pitch=-28, loc=(-0.11, 0, 0.03))), (HOLD, pose(pitch=-25, loc=(-0.1, 0, 0.028))),
            (BACK, pose(pitch=-8, loc=(-0.01, 0, 0))), (16, pose(pitch=-6)), (BOLT, pose(pitch=-6, roll=-8)),
            (BOLT_END, pose(pitch=-6, roll=-8)), (34, pose(pitch=-6)), (42, pose(pitch=-6))],
    "arm_r": [(0, AR), (KICK, pose(pitch=48, roll=-12)), (HOLD, pose(pitch=50, roll=-12)), (BACK, pose(pitch=64, roll=-12)), (16, AR),
              (BOLT, pose(pitch=80, roll=-2)), (24, pose(pitch=72, roll=4)), (BOLT_END, pose(pitch=80, roll=-2)), (34, AR), (42, AR)],
    "arm_l": [(0, AL), (KICK, pose(pitch=96, roll=30)), (HOLD, pose(pitch=94, roll=30)), (BACK, pose(pitch=82, roll=30)), (16, AL), (42, AL)],
    "chest": [(0, AIM_CHEST), (KICK, pose(pitch=-10)), (HOLD, pose(pitch=-9)), (BACK, pose(pitch=5)), (16, AIM_CHEST), (42, AIM_CHEST)],
    "head": [(0, AIM_HEAD), (KICK, pose(pitch=-8, roll=-8)), (BACK, pose(pitch=3, roll=-8)), (16, AIM_HEAD), (42, AIM_HEAD)],
})

k.build()
