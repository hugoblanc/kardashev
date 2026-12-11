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


# Outil : (clip source où il frappe, distance du fer au poing le long du manche).
STRIKES = {"tool_axe": ("TreeChopping_Loop", 0.27), "tool_pick": ("Sword_Attack", 0.245), "tool_hammer": ("Fixing_Kneeling", 0.14)}


def check_strikes(k, fist, fwd, strike, required=("tool_axe", "tool_pick")):
    """Le fer doit frapper du bon côté : à l'image où il va le plus vite, il avance dans le sens de son tranchant.

    On suit le fer et un point posé 10 cm plus loin côté tranchant ; le cosinus entre la vitesse du fer et la direction
    du tranchant doit être franchement positif (un outil tenu à l'envers frappe du dos : cosinus négatif).
    Le marteau est seulement affiché : le clip à genoux tapote de trop près pour trancher.
    """
    for tool, (clip, reach) in STRIKES.items():
        head = fist + fwd * reach
        frames = k.follow("hand_r", clip, [head, head + strike * 0.1])
        speed, cos = 0.0, 0.0
        for a, b in zip(frames, frames[1:]):
            v = b[0] - a[0]
            if v.length > speed:
                speed, cos = v.length, v.normalized().dot((b[1] - b[0]).normalized())
        print(f"[art] {k.key}: {tool} frappe du tranchant, cosinus {cos:+.2f} au plus vite du geste ({clip})")
        if tool in required and cos < 0.5:
            raise SystemExit(f"[art] {k.key}: {tool} tenu à l'envers dans {clip} (cosinus {cos:+.2f})")


def gear(k):
    """Clips, outils dans la main droite et chargements sur le dos."""
    print(f"[art] {k.key}: course sans glissement à {k.stride(CLIPS['walk']):.2f} unités par seconde (avant l'échelle du jeu)")

    # Repère du poing droit au repos en T : le manche le traverse vers l'avant du personnage (côté pouce) ; le fer
    # frappe dans le prolongement du bras (vers le bas quand le bras pend), c'est de ce côté que regarde le tranchant.
    fist, out = k.hand_frame("r")
    strike = out
    fwd = Vector((1, 0, 0))
    check_strikes(k, fist, fwd, strike)
    k.clips(CLIPS)

    def along(d, h=0.0):
        """Point du manche à d du poing, décalé de h vers le côté qui frappe."""
        return fist + fwd * d + strike * h

    k.beam("hammer_handle", along(-0.03), along(0.15), 0.024, "wood_light", bone="hand_r", group="tool_hammer")
    k.beam("hammer_head", along(0.14, -0.035), along(0.14, 0.05), (0.045, 0.045), "metal", bone="hand_r", group="tool_hammer")

    k.beam("axe_handle", along(-0.06), along(0.32), 0.024, "wood_light", bone="hand_r", group="tool_axe")
    k.beam("axe_blade", along(0.27, -0.015), along(0.27, 0.1), (0.08, 0.018), "steel_edge", bone="hand_r", group="tool_axe")

    # La pioche : une tête perpendiculaire au manche dans le plan de frappe, une pointe de chaque côté.
    k.beam("pick_handle", along(-0.05), along(0.26), 0.024, "wood_light", bone="hand_r", group="tool_pick")
    k.beam("pick_head", along(0.245, -0.08), along(0.245, 0.11), (0.035, 0.03), "metal", bone="hand_r", group="tool_pick")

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
