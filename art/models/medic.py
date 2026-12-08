"""Infirmier : soldat sans arme qui soigne les fantassins (docs/design/direction-artistique.md).

Se distingue du fantassin et du tireur en silhouette : calot d'équipe à visière, gros sac médical carré sur le dos,
mains vides et gants blancs. Le signe de premiers secours (croix blanche sur fond vert, ISO 7010 E003) est sur le
dessus du sac, le calot et le brassard : la croix rouge est un emblème protégé, et le rouge se confondrait avec
une couleur d'équipe. L'équipe se lit sur le calot, la chasuble et les épaulettes.
Les jambes ont un genou (cuisse et tibia) pour soigner à genou. Le rouleau de pansement ("bandage") n'apparaît
que pendant les soins (MedicModel.cs).
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Bone, Kit, pose  # noqa: E402

k = Kit("medic")

HIP, KNEE, SHOULDER, HAND = 0.31, 0.17, 0.57, 0.30
SY = 0.132
LY = 0.054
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
])


def cross(name, at, size, axis, bone, depth=0.008):
    """Signe de premiers secours : carré vert et croix blanche, tourné vers axis ("x", "-x", "y", "-y" ou "z")."""
    n = "xyz".index(axis[-1])
    sign = -1 if axis.startswith("-") else 1
    a, b = [i for i in range(3) if i != n]

    def dims(sa, sb):
        d = [0.0, 0.0, 0.0]
        d[n], d[a], d[b] = depth, sa, sb
        return tuple(d)

    front = list(at)
    front[n] += sign * depth * 0.6
    k.box(name + "_bg", dims(size, size), at, "first_aid", bevel=0.0, bone=bone)
    k.box(name + "_v", dims(size * 0.2, size * 0.62), tuple(front), "paint_white", bevel=0.0, bone=bone)
    k.box(name + "_h", dims(size * 0.62, size * 0.2), tuple(front), "paint_white", bevel=0.0, bone=bone)


# Jambes : treillis, genouillère, rangers
for side, y in (("l", LY), ("r", -LY)):
    k.box("thigh_" + side, (0.086, 0.078, 0.16), (0, y, 0.235), "olive", bone="leg_" + side, taper=(1.1, 1.08))
    k.box("shin_" + side, (0.076, 0.07, 0.13), (0, y, 0.115), "olive", bone="shin_" + side)
    k.box("knee_" + side, (0.035, 0.062, 0.055), (0.04, y, 0.165), "olive_dark", bevel=0.008, bone="shin_" + side)
    k.box("boot_" + side, (0.122, 0.083, 0.072), (0.018, y, 0.037), "boot", bevel=0.018, bone="shin_" + side)
k.box("pelvis", (0.12, 0.175, 0.08), (0, 0, 0.31), "olive", bone="hips")
k.box("belt", (0.13, 0.185, 0.03), (0, 0, 0.348), "olive_dark", bevel=0.008, bone="hips")
k.box("satchel", (0.07, 0.05, 0.07), (0.02, -0.115, 0.31), "olive_dark", bevel=0.012, bone="hips")
cross("satchel_cross", (0.02, -0.142, 0.315), 0.045, "-y", "hips")

# Buste : veste, chasuble d'équipe, grand sac médical sur le dos
k.box("jacket", (0.125, 0.185, 0.2), (0, 0, 0.47), "olive", bone="chest", taper=(1.0, 1.1))
k.box("tabard", (0.15, 0.205, 0.165), (0.0, 0, 0.47), "team", bevel=0.014, bone="chest", taper=(0.95, 1.05))
for y in (0.07, -0.07):
    k.box(f"strap_{y}", (0.17, 0.045, 0.035), (-0.01, y, 0.563), "team", bevel=0.01, bone="chest")
k.box("collar", (0.1, 0.14, 0.03), (-0.005, 0, 0.585), "olive_dark", bevel=0.01, bone="chest")
k.box("medbag", (0.12, 0.2, 0.22), (-0.14, 0, 0.485), "olive_dark", bevel=0.02, bone="chest", taper=(0.92, 0.95))
k.box("medbag_flap", (0.125, 0.19, 0.03), (-0.14, 0, 0.59), "olive_dark", bevel=0.01, bone="chest")
cross("bag_top", (-0.14, 0, 0.608), 0.115, "z", "chest")
cross("bag_back", (-0.204, 0, 0.485), 0.12, "-x", "chest")

# Tête : calot d'équipe à visière, signe de premiers secours devant
k.sphere("head", 0.1, (0.006, 0, 0.665), "skin", segments=10, rings=6, scale=(0.95, 1.0, 1.0), bone="head", smooth=True)
for y in (0.034, -0.034):
    k.box(f"eye_{y}", (0.012, 0.02, 0.03), (0.096, y, 0.668), "eye", bevel=0.0, bone="head")
k.box("nose", (0.03, 0.028, 0.03), (0.104, 0, 0.648), "skin", bevel=0.007, bone="head")
k.box("hair", (0.05, 0.17, 0.05), (-0.07, 0, 0.68), "hair", bevel=0.014, bone="head")
k.cyl("cap", 0.108, 0.085, (-0.006, 0, 0.75), "team", top=0.1, segments=10, bevel=0.012, bone="head")
k.cyl("cap_band", 0.111, 0.025, (-0.006, 0, 0.72), "olive_dark", segments=10, bevel=0.0, bone="head")
cross("cap_top", (-0.006, 0, 0.795), 0.09, "z", "head")
k.box("visor", (0.08, 0.15, 0.014), (0.11, 0, 0.716), "olive_dark", bevel=0.005, rot=(0, -10, 0), bone="head")
cross("cap_cross", (0.1, 0, 0.758), 0.05, "x", "head")

# Bras : manche, brassard de premiers secours à gauche, gants blancs
for side, y in (("l", SY), ("r", -SY)):
    arm = "arm_" + side
    k.box("sleeve_" + side, (0.07, 0.066, 0.2), (0, y, 0.45), "olive", bone=arm, taper=(0.9, 0.9))
    k.box("pad_" + side, (0.09, 0.08, 0.06), (0, y * 1.03, 0.54), "team", bevel=0.018, bone=arm)
    k.box("glove_" + side, (0.064, 0.06, 0.062), (0.004, y * 1.05, HAND), "paint_white", bevel=0.016, bone=arm)
k.box("armband", (0.078, 0.074, 0.05), (0, SY * 1.02, 0.47), "paint_white", bevel=0.008, bone="arm_l")
cross("arm_cross", (0, SY + 0.04, 0.47), 0.042, "y", "arm_l")

# Rouleau de pansement dans la main droite
k.cyl("bandage", 0.03, 0.05, (0.05, -SY * 1.05, HAND - 0.01), "paint_white", rot=(90, 0, 0), segments=8, bevel=0.006,
      bone="arm_r", group="bandage")

# Animations (24 images par seconde) -------------------------------------------------------------

k.action("idle", 48, {
    "chest": [(0, pose(pitch=1)), (24, pose(pitch=3)), (48, pose(pitch=1))],
    "head": [(0, pose()), (16, pose(yaw=18)), (32, pose(yaw=-12, pitch=-4)), (48, pose())],
    "arm_l": [(0, pose(pitch=-3, roll=5)), (24, pose(pitch=2, roll=6)), (48, pose(pitch=-3, roll=5))],
    "arm_r": [(0, pose(pitch=-3, roll=-5)), (24, pose(pitch=2, roll=-6)), (48, pose(pitch=-3, roll=-5))],
    "leg_l": [(0, pose(roll=-3))],
    "leg_r": [(0, pose(roll=3))],
})

STEP = 32
k.action("walk", 12, {
    "leg_l": [(0, pose(pitch=STEP)), (6, pose(pitch=-STEP)), (12, pose(pitch=STEP))],
    "leg_r": [(0, pose(pitch=-STEP)), (6, pose(pitch=STEP)), (12, pose(pitch=-STEP))],
    "shin_l": [(0, pose(pitch=-6)), (3, pose(pitch=-10)), (6, pose(pitch=-30)), (9, pose(pitch=-26)), (12, pose(pitch=-6))],
    "shin_r": [(0, pose(pitch=-30)), (3, pose(pitch=-26)), (6, pose(pitch=-6)), (9, pose(pitch=-10)), (12, pose(pitch=-30))],
    "arm_l": [(0, pose(pitch=-28, roll=5)), (6, pose(pitch=28, roll=5)), (12, pose(pitch=-28, roll=5))],
    "arm_r": [(0, pose(pitch=28, roll=-5)), (6, pose(pitch=-28, roll=-5)), (12, pose(pitch=28, roll=-5))],
    "hips": [(0, pose(loc=(0, 0, -0.01))), (3, pose(loc=(0, 0, 0.012))), (6, pose(loc=(0, 0, -0.01))),
             (9, pose(loc=(0, 0, 0.012))), (12, pose(loc=(0, 0, -0.01)))],
    "chest": [(0, pose(pitch=8, yaw=-6)), (6, pose(pitch=8, yaw=6)), (12, pose(pitch=8, yaw=-6))],
    "head": [(0, pose(pitch=-5, yaw=4)), (6, pose(pitch=-5, yaw=-4)), (12, pose(pitch=-5, yaw=4))],
})

# Soins : une seconde, le temps entre deux soins. À genou, penché sur le blessé, les mains en avant enroulent le
# pansement l'une après l'autre.
KNEEL = {
    "hips": [(0, pose(loc=(-0.03, 0, -0.13)))],
    "leg_l": [(0, pose(pitch=82, roll=-6))], "shin_l": [(0, pose(pitch=-84))],
    "leg_r": [(0, pose(pitch=-14, roll=4))], "shin_r": [(0, pose(pitch=-76))],
}
k.action("heal", 24, {
    **KNEEL,
    "chest": [(0, pose(pitch=30)), (6, pose(pitch=34)), (12, pose(pitch=30)), (18, pose(pitch=34)), (24, pose(pitch=30))],
    "head": [(0, pose(pitch=18, yaw=-6)), (12, pose(pitch=18, yaw=6)), (24, pose(pitch=18, yaw=-6))],
    "arm_r": [(0, pose(pitch=52, roll=6)), (6, pose(pitch=72, roll=12)), (12, pose(pitch=58, roll=4)),
              (18, pose(pitch=44, roll=2)), (24, pose(pitch=52, roll=6))],
    "arm_l": [(0, pose(pitch=58, roll=-4)), (6, pose(pitch=44, roll=-2)), (12, pose(pitch=52, roll=-6)),
              (18, pose(pitch=72, roll=-12)), (24, pose(pitch=58, roll=-4))],
})

k.build(hide=("bandage",))
