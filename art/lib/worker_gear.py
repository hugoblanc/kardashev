"""Ce que partagent tous les ouvriers squelettés, quelle que soit leur nation : clips, outils, chargements, tête.

Une nation ne change que la tenue (zones peintes, volumes, couvre-chef, accessoires) : le contrat avec Godot
(noms des clips, des outils et des chargements, lus par WorkerRigModel.cs) reste le même pour toutes.
"""

from mathutils import Vector

# Nom du clip dans le jeu : clip de la source (art/third_party/quaternius/trim.py).
CLIPS = {
    "idle": "Idle_Loop",
    "walk": "Jog_Fwd_Loop",  # à l'échelle du jeu, l'ouvrier va à 2,2 m/s pour 1,15 m de haut : il court
    "chop": "TreeChopping_Loop",
    "mine": "Sword_Attack",
    "farm": "Farm_Harvest",
    "build": "Fixing_Kneeling",
    "death_once": "Death01",
}


def paint_head(zone, p, hair="hair", skin="skin"):
    """Visage et cou en peau, cheveux courts derrière et sur le crâne (coordonnées du mannequin, avant en -y)."""
    if zone == "head" and (p.y > 0.04 or p.z > 1.88):
        return hair
    return skin


def face(k, eye="eye"):
    """Deux yeux sombres : sans eux, le mannequin lisse paraît masqué en gros plan."""
    lo, hi = k.extent("head")
    c = (lo + hi) / 2
    h = hi.z - lo.z
    for side in (1, -1):
        y = c.y + side * (hi.y - lo.y) * 0.2
        k.box(f"eye_{side}", (0.012, 0.022, 0.03), (hi.x - 0.01, y, lo.z + h * 0.5), eye, bevel=0.0, bone="Head")


def gear(k):
    """Clips, outils dans la main droite et chargements sur le dos."""
    print(f"[art] {k.key}: course sans glissement à {k.stride(CLIPS['walk']):.2f} unités par seconde (avant l'échelle du jeu)")
    k.clips(CLIPS)

    # Outils : le manche traverse le poing d'arrière en avant ; au repos en T, « vers le haut » de l'outil
    # (le haut quand le bras pend) est l'intérieur, vers la tête.
    fist, out = k.hand_frame("r")
    up = -out
    fwd = Vector((1, 0, 0))

    def along(d, h=0.0):
        return fist + fwd * d + up * h

    k.beam("hammer_handle", along(-0.03), along(0.15), 0.024, "wood_light", bone="hand_r", group="tool_hammer")
    k.beam("hammer_head", along(0.14, -0.035), along(0.14, 0.05), (0.045, 0.045), "metal", bone="hand_r", group="tool_hammer")

    k.beam("axe_handle", along(-0.06), along(0.32), 0.024, "wood_light", bone="hand_r", group="tool_axe")
    k.beam("axe_blade", along(0.27, -0.005), along(0.27, 0.1), (0.08, 0.018), "steel_edge", bone="hand_r", group="tool_axe")

    k.beam("pick_handle", along(-0.05), along(0.26), 0.024, "wood_light", bone="hand_r", group="tool_pick")
    # La pioche frappe dans le plan du bras : sa tête est perpendiculaire au manche et à « vers le haut ».
    side = fwd.cross(up).normalized()
    k.beam("pick_head", along(0.245) - side * 0.1, along(0.245) + side * 0.1, (0.035, 0.03), "metal", bone="hand_r", group="tool_pick")

    # Chargements sur le dos, liés au haut du buste : ils suivent la course sans gêner les bras.
    lo, hi = k.extent("chest")
    back = Vector((lo.x - 0.055, (lo.y + hi.y) / 2, (lo.z + hi.z) / 2 + 0.03))
    k.box("crate", (0.1, 0.17, 0.11), back, "wood_light", bevel=0.01, bone="spine_03", group="cargo_food")
    for i, (y, m) in enumerate([(0.045, "crop_green"), (-0.035, "crop"), (0.0, "crop_green")]):
        k.sphere(f"veg_{i}", 0.042, back + Vector((0, y, 0.07 + 0.01 * i)), m, segments=7, rings=4, bone="spine_03", group="cargo_food")
    k.box("ore_crate", (0.1, 0.17, 0.11), back, "metal_light", bevel=0.01, bone="spine_03", group="cargo_ore")
    for i, y in enumerate((0.045, -0.045, 0.0)):
        k.sphere(f"ore_{i}", 0.04, back + Vector((0, y, 0.07 + 0.012 * i)), "ore", segments=5, rings=3, bone="spine_03", group="cargo_ore")
    for i, (dx, dz) in enumerate([(0, -0.03), (0, 0.035), (-0.05, 0.0)]):
        k.cyl(f"log_{i}", 0.034, 0.3, back + Vector((dx, 0, dz)), "wood", rot=(90, 0, 0), segments=7, bevel=0.006,
              bone="spine_03", group="cargo_wood")
