"""Ouvrier : modèle de référence de la direction artistique (docs/design/direction-artistique.md).

Personnage trapu aux proportions de figurine : grosse tête casquée, gilet aux couleurs de l'équipe,
gants et bottes sombres. Squelette rigide de 8 os, outils et chargements en pièces séparées que Godot
affiche selon l'action (WorkerModel.cs).
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Bone, Kit, pose  # noqa: E402

k = Kit("worker")

HIP, SHOULDER, HAND = 0.29, 0.53, 0.30
k.rig([
    Bone("root", (0, 0, 0), (0, 0, 0.12)),
    Bone("hips", (0, 0, HIP), (0, 0, 0.36), "root"),
    Bone("chest", (0, 0, 0.36), (0, 0, 0.56), "hips"),
    Bone("head", (0, 0, 0.56), (0, 0, 0.83), "chest"),
    Bone("arm_l", (0, 0.125, SHOULDER), (0, 0.135, HAND), "chest"),
    Bone("arm_r", (0, -0.125, SHOULDER), (0, -0.135, HAND), "chest"),
    Bone("leg_l", (0, 0.05, HIP), (0, 0.05, 0.03), "hips"),
    Bone("leg_r", (0, -0.05, HIP), (0, -0.05, 0.03), "hips"),
])

# Jambes et bassin
for side, y in (("l", 0.05), ("r", -0.05)):
    leg = "leg_" + side
    k.box("pant_" + side, (0.08, 0.072, 0.21), (0, y, 0.185), "denim", bone=leg, taper=(1.1, 1.1))
    k.box("boot_" + side, (0.115, 0.08, 0.065), (0.016, y, 0.033), "boot", bevel=0.018, bone=leg)
k.box("pelvis", (0.12, 0.175, 0.08), (0, 0, 0.3), "denim", bone="hips")
k.box("belt", (0.128, 0.182, 0.024), (0, 0, 0.334), "boot", bevel=0.006, bone="hips")

# Buste : chemise, gilet d'équipe à bandes réfléchissantes, épaulettes
k.box("shirt", (0.125, 0.18, 0.2), (0, 0, 0.455), "shirt", bone="chest", taper=(1.0, 1.12))
k.box("vest", (0.142, 0.2, 0.15), (0, 0, 0.43), "team", bevel=0.016, bone="chest", taper=(1.0, 1.08))
for z in (0.405, 0.455):
    k.box(f"stripe_{z}", (0.147, 0.205, 0.016), (0, 0, z), "reflective", bevel=0.004, bone="chest")
for y in (0.085, -0.085):
    k.box(f"strap_{y}", (0.12, 0.05, 0.03), (0, y, 0.54), "team", bevel=0.01, bone="chest")
k.cyl("neck", 0.032, 0.04, (0, 0, 0.575), "skin", bone="chest")

# Tête casquée : le casque jaune déborde largement pour se lire de loin
k.sphere("head", 0.108, (0.004, 0, 0.66), "skin", segments=12, rings=8, scale=(0.95, 1.0, 1.0), bone="head", smooth=True)
for y in (0.036, -0.036):
    k.box(f"eye_{y}", (0.012, 0.02, 0.03), (0.1, y, 0.672), "eye", bevel=0.0, bone="head")
k.box("nose", (0.032, 0.028, 0.032), (0.108, 0, 0.648), "skin", bevel=0.007, bone="head")
k.box("moustache", (0.022, 0.07, 0.018), (0.1, 0, 0.627), "hair", bevel=0.006, bone="head")
k.box("hair", (0.06, 0.18, 0.06), (-0.066, 0, 0.675), "hair", bevel=0.015, bone="head")
k.dome("helmet", 0.116, (0, 0, 0.712), "hardhat", segments=14, rings=4, height=0.092, bone="head")
k.cyl("brim", 0.13, 0.016, (0.022, 0, 0.714), "hardhat", segments=14, bevel=0.005, bone="head")
k.box("ridge", (0.17, 0.026, 0.022), (0.0, 0, 0.79), "hardhat", bevel=0.01, bone="head")

# Bras : manche, avant-bras, gant
for side, y in (("l", 0.13), ("r", -0.13)):
    arm = "arm_" + side
    k.box("sleeve_" + side, (0.07, 0.065, 0.11), (0, y, 0.48), "shirt", bone=arm)
    k.box("forearm_" + side, (0.058, 0.054, 0.1), (0, y * 1.02, 0.38), "skin", bone=arm)
    k.box("glove_" + side, (0.068, 0.062, 0.062), (0.004, y * 1.04, HAND), "wood_light", bevel=0.016, bone=arm)

# Outils tenus dans la main droite, manche vers l'avant : Godot n'en montre qu'un à la fois.
HY = -0.135
k.cyl("hammer_handle", 0.012, 0.2, (0.07, HY, HAND), "wood_light", rot=(0, 90, 0), segments=6, bevel=0.0, bone="arm_r", group="tool_hammer")
k.box("hammer_head", (0.05, 0.045, 0.1), (0.17, HY, HAND + 0.01), "metal", bevel=0.008, bone="arm_r", group="tool_hammer")

k.cyl("axe_handle", 0.012, 0.3, (0.11, HY, HAND), "wood_light", rot=(0, 90, 0), segments=6, bevel=0.0, bone="arm_r", group="tool_axe")
k.box("axe_blade", (0.07, 0.018, 0.1), (0.25, HY, HAND + 0.03), "steel_edge", bevel=0.006, bone="arm_r", group="tool_axe", taper=(0.5, 1))

k.cyl("pick_handle", 0.012, 0.3, (0.11, HY, HAND), "wood_light", rot=(0, 90, 0), segments=6, bevel=0.0, bone="arm_r", group="tool_pick")
k.box("pick_head", (0.035, 0.026, 0.24), (0.255, HY, HAND), "metal", bevel=0.008, bone="arm_r", group="tool_pick", taper=(0.5, 0.5))

k.cyl("hoe_handle", 0.011, 0.34, (0.13, HY, HAND), "wood_light", rot=(0, 90, 0), segments=6, bevel=0.0, bone="arm_r", group="tool_hoe")
k.box("hoe_blade", (0.016, 0.085, 0.075), (0.29, HY, HAND - 0.035), "metal", bevel=0.005, bone="arm_r", group="tool_hoe")

# Chargements portés sur le dos
for i, (x, y, z) in enumerate([(-0.115, 0, 0.44), (-0.115, 0, 0.5), (-0.16, 0, 0.47)]):
    k.cyl(f"log_{i}", 0.032, 0.28, (x, y, z), "wood", rot=(90, 0, 0), segments=7, bevel=0.006, bone="chest", group="cargo_wood")
k.box("crate", (0.1, 0.16, 0.1), (-0.13, 0, 0.45), "wood_light", bevel=0.01, bone="chest", group="cargo_food")
for i, (y, m) in enumerate([(0.045, "crop_green"), (-0.035, "crop"), (0.0, "crop_green")]):
    k.sphere(f"veg_{i}", 0.04, (-0.13, y, 0.51 + 0.01 * i), m, segments=7, rings=4, bone="chest", group="cargo_food")
k.box("ore_crate", (0.1, 0.16, 0.1), (-0.13, 0, 0.45), "metal_light", bevel=0.01, bone="chest", group="cargo_ore")
for i, y in enumerate((0.04, -0.04, 0.0)):
    k.sphere(f"ore_{i}", 0.038, (-0.13, y, 0.51 + 0.012 * i), "ore", segments=5, rings=3, bone="chest", group="cargo_ore")

# Animations (24 images par seconde) -------------------------------------------------------------

k.action("idle", 48, {
    "chest": [(0, pose(pitch=1)), (24, pose(pitch=3)), (48, pose(pitch=1))],
    "head": [(0, pose()), (16, pose(yaw=18)), (32, pose(yaw=-12, pitch=-4)), (48, pose())],
    "arm_l": [(0, pose(pitch=-3, roll=5)), (24, pose(pitch=2, roll=6)), (48, pose(pitch=-3, roll=5))],
    "arm_r": [(0, pose(pitch=-3, roll=-5)), (24, pose(pitch=2, roll=-6)), (48, pose(pitch=-3, roll=-5))],
})

STEP = 32
k.action("walk", 12, {
    "leg_l": [(0, pose(pitch=STEP)), (6, pose(pitch=-STEP)), (12, pose(pitch=STEP))],
    "leg_r": [(0, pose(pitch=-STEP)), (6, pose(pitch=STEP)), (12, pose(pitch=-STEP))],
    "arm_l": [(0, pose(pitch=-28, roll=4)), (6, pose(pitch=28, roll=4)), (12, pose(pitch=-28, roll=4))],
    "arm_r": [(0, pose(pitch=28, roll=-4)), (6, pose(pitch=-28, roll=-4)), (12, pose(pitch=28, roll=-4))],
    "hips": [(0, pose(loc=(0, 0, -0.01))), (3, pose(loc=(0, 0, 0.012))), (6, pose(loc=(0, 0, -0.01))),
             (9, pose(loc=(0, 0, 0.012))), (12, pose(loc=(0, 0, -0.01)))],
    "chest": [(0, pose(pitch=7, yaw=-6)), (6, pose(pitch=7, yaw=6)), (12, pose(pitch=7, yaw=-6))],
    "head": [(0, pose(pitch=-5, yaw=4)), (6, pose(pitch=-5, yaw=-4)), (12, pose(pitch=-5, yaw=4))],
})


def strike(name, frames, raised, hit, lean_up, lean_down, legs=(14, -12)):
    """Geste d'outil à deux mains : on lève lentement, on frappe vite, on marque l'impact."""
    up, top, impact, hold = 0, int(frames * 0.45), int(frames * 0.6), int(frames * 0.72)
    k.action(name, frames, {
        "arm_r": [(up, pose(pitch=raised - 25, roll=-8)), (top, pose(pitch=raised, roll=-8)), (impact, pose(pitch=hit, roll=-4)),
                  (hold, pose(pitch=hit + 4, roll=-4)), (frames, pose(pitch=raised - 25, roll=-8))],
        "arm_l": [(up, pose(pitch=raised - 35, roll=-22)), (top, pose(pitch=raised - 10, roll=-24)), (impact, pose(pitch=hit - 5, roll=-26)),
                  (hold, pose(pitch=hit, roll=-26)), (frames, pose(pitch=raised - 35, roll=-22))],
        "chest": [(up, pose(pitch=lean_up)), (top, pose(pitch=lean_up - 4)), (impact, pose(pitch=lean_down)),
                  (hold, pose(pitch=lean_down + 2)), (frames, pose(pitch=lean_up))],
        "head": [(0, pose(pitch=-8)), (impact, pose(pitch=6)), (frames, pose(pitch=-8))],
        "hips": [(0, pose(loc=(0, 0, 0))), (impact, pose(loc=(0, 0, -0.012))), (frames, pose(loc=(0, 0, 0)))],
        "leg_l": [(0, pose(pitch=legs[0]))],
        "leg_r": [(0, pose(pitch=legs[1]))],
    })


strike("chop", 20, raised=150, hit=55, lean_up=-6, lean_down=16)
strike("mine", 24, raised=175, hit=25, lean_up=-8, lean_down=28)
strike("farm", 24, raised=110, hit=20, lean_up=8, lean_down=26, legs=(18, -8))

k.action("build", 12, {
    "arm_r": [(0, pose(pitch=110, roll=-6)), (5, pose(pitch=118, roll=-6)), (7, pose(pitch=35, roll=-4)),
              (9, pose(pitch=38, roll=-4)), (12, pose(pitch=110, roll=-6))],
    "arm_l": [(0, pose(pitch=45, roll=-12))],
    "chest": [(0, pose(pitch=18)), (7, pose(pitch=26)), (12, pose(pitch=18))],
    "head": [(0, pose(pitch=8))],
    "leg_l": [(0, pose(pitch=22))],
    "leg_r": [(0, pose(pitch=-10))],
    "hips": [(0, pose(loc=(0, 0, -0.01)))],
})

k.build(hide=("tool_axe", "tool_pick", "tool_hoe", "cargo_"))
