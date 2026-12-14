"""Équipement et clips de l'ouvrier, communs à toutes les nations (art/models/worker_<nation>.py).

Une nation ne change que la tenue (zones peintes, volumes, couvre-chef, accessoire distinctif) : les clips, les outils
et les chargements, donc le contrat avec Godot (RigModel.cs), restent les mêmes pour toutes.
"""

import anim
from anim import Clip

CLIPS = {
    "idle": "Idle_Loop",
    "walk": "Walk_Loop",
    "run": "Jog_Fwd_Loop",
    "carry": Clip("Jog_Fwd_Loop", anim.carry),
    "chop": "TreeChopping_Loop",
    "mine": Clip("Idle_Loop", anim.mine, seconds=1.25),
    "farm": "Farm_Harvest",
    "build": "Fixing_Kneeling",
    "death_once": "Death01",
}

# Ouvrier habillé d'une tenue Quaternius (art/lib/outfit.py) : les gestes de travail de Mesh2Motion.
CLIPS_M2M = {
    "idle": "m2m:Idle_A",
    "walk": "m2m:Walk",
    "run": "m2m:Jog",
    "carry": Clip("m2m:Jog", anim.carry),
    "chop": "m2m:Chop_Tree",
    "mine": "m2m:Mining",
    "farm": "m2m:Farm_Harvest",
    "build": "m2m:Hammering",
    "death_once": "m2m:Death_A",
}


def gear(k, clips=CLIPS):
    """Outils dans la main droite (montrés pendant leur clip), chargements tenus devant la poitrine, clips."""
    k.animations(clips)

    # Le manche traverse le poing (axe a du point d'accroche) ; le fer frappe du côté du dos de la main (axe b).
    with k.attach("hand_r", group="tool_hammer__build") as s:
        k.beam("hammer_handle", s.p(-0.03), s.p(0.16), 0.026, "wood_light")
        k.beam("hammer_head", s.p(0.15, -0.035), s.p(0.15, 0.055), (0.05, 0.05), "metal")
    with k.attach("hand_r", group="tool_axe__chop") as s:
        k.beam("axe_handle", s.p(-0.06), s.p(0.33), 0.026, "wood_light")
        k.beam("axe_blade", s.p(0.28, -0.015), s.p(0.28, 0.11), (0.09, 0.02), "steel_edge")
    with k.attach("hand_r", group="tool_pick__mine") as s:
        k.beam("pick_handle", s.p(-0.05), s.p(0.30), 0.026, "wood_light")
        k.beam("pick_head", s.p(0.285, -0.08), s.p(0.285, 0.12), (0.038, 0.032), "metal")
    k.strikes("tool_axe", "chop", 0.28)
    k.strikes("tool_pick", "mine", 0.285)
    k.strikes("tool_hammer", "build", 0.15, required=False)  # le clip à genoux tapote de trop près pour trancher

    # Chargements portés à deux mains contre la poitrine (clip carry), liés au buste.
    with k.attach("chest", group="cargo_food") as s:
        c = s.p(0.0, 0.085)
        k.box("crate", s.size(0.1, 0.11, 0.17), c, "wood_light", bevel=0.01)
        for i, (y, m) in enumerate([(0.045, "crop_green"), (-0.035, "crop"), (0.0, "crop_green")]):
            k.sphere(f"veg_{i}", 0.042, c + s.c * y + s.a * (0.07 + 0.01 * i), m, segments=7, rings=4)
    with k.attach("chest", group="cargo_ore") as s:
        c = s.p(0.0, 0.085)
        k.box("ore_crate", s.size(0.1, 0.11, 0.17), c, "metal_light", bevel=0.01)
        for i, y in enumerate((0.045, -0.045, 0.0)):
            k.sphere(f"ore_{i}", 0.04, c + s.c * y + s.a * (0.07 + 0.012 * i), "ore", segments=5, rings=3)
    with k.attach("chest", group="cargo_wood") as s:
        c = s.p(-0.01, 0.09)
        for i, (db, da) in enumerate([(0, -0.03), (0, 0.035), (0.05, 0.0)]):
            k.cyl(f"log_{i}", 0.034, 0.3, c + s.b * db + s.a * da, "wood", rot=(90, 0, 0), segments=7, bevel=0.006)


def hide():
    """Groupes cachés sur la vignette Blender : outils et chargements de rechange."""
    return ("tool_", "cargo_")

