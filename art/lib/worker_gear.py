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


def paint_head(zone, p, skin="skin"):
    """Tête et cou en peau : les cheveux sont une calotte posée par face(), au bord net, pas une zone peinte."""
    return skin


def face(k, hair="hair", moustache=False):
    """Visage lisible de loin sans caricature : yeux (blanc et pupille), sourcils droits, nez, oreilles, cheveux courts.

    Chaque trait est posé à fleur de peau par un rayon lancé sur la tête au repos ; les tailles suivent la largeur
    de la tête, pour rester justes si une nation change ses proportions. moustache : une moustache courte.
    """
    lo, hi = k.extent("head")
    c = (lo + hi) / 2
    w, h, d = hi.y - lo.y, hi.z - lo.z, hi.x - lo.x
    fwd = Vector((1, 0, 0))

    def front(y, z):
        return k.surface((hi.x + 0.3, y, z), (-1, 0, 0)) or Vector((hi.x, y, z))

    eye_z = lo.z + h * 0.5
    for side in (1, -1):
        y = c.y + side * w * 0.19
        p = front(y, eye_z)
        k.box(f"eye_white_{side}", (w * 0.08, w * 0.17, w * 0.15), p, "paint_white", bevel=0.0, bone="Head")
        k.box(f"eye_{side}", (w * 0.08, w * 0.09, w * 0.13), p + fwd * w * 0.025 - Vector((0, side * w * 0.02, 0)),
              "eye", bevel=0.0, bone="Head")
        b = front(y, eye_z + w * 0.2)
        k.box(f"brow_{side}", (w * 0.07, w * 0.25, w * 0.045), b + fwd * w * 0.02, hair, bevel=0.0, bone="Head")
        ear = k.surface((c.x - d * 0.08, c.y + side * (w + 0.3), eye_z - h * 0.04), (0, -side, 0))
        if ear:
            k.box(f"ear_{side}", (w * 0.2, w * 0.1, w * 0.28), ear, "skin", bevel=0.0, bone="Head")
    nose = front(c.y, eye_z - w * 0.2)
    k.box("nose", (w * 0.16, w * 0.16, w * 0.26), nose + fwd * w * 0.04, "skin", bevel=0.0, bone="Head",
          taper=(0.55, 0.7))
    if moustache:
        m = front(c.y, eye_z - w * 0.44)
        k.box("moustache", (w * 0.09, w * 0.36, w * 0.08), m + fwd * w * 0.02, hair, bevel=0.0, bone="Head")
    # Cheveux courts : une calotte reculée qui épouse le crâne et la nuque ; son avant reste sous la peau du front.
    k.sphere("hair", 1.0, (c.x - d * 0.16, c.y, c.z + h * 0.06), hair, segments=10, rings=6,
             scale=(d * 0.5, w * 0.53, h * 0.38), bone="Head")  # sous la coque des casques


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
