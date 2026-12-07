"""Quartier résidentiel (2x2) : un petit immeuble de quatre niveaux et deux maisons de ville à pignon.

Toits aux couleurs de l'équipe (toit-terrasse de l'immeuble, toits à deux pans des maisons), balcons vitrés,
jardin avec un arbre. Fenêtres éclairées en deux groupes (lights_a, lights_b) que le jeu allume et éteint,
pompe à chaleur dont le ventilateur tourne (Fan). Animé en C# (HousingModel.cs). Avant : -Y.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("housing")

k.box("plinth", (1.9, 1.9, 0.06), (0, 0, 0.03), "concrete_dark", bevel=0.015)
BASE = 0.06


def window(name, x, y, z, face, lit=None, w=0.15, h=0.19):
    """Fenêtre sur une façade (face "front" = -Y, "side" = +X) ; lit : groupe de la vitre éclairée, sinon verre."""
    size = (w, 0.02, h) if face == "front" else (0.02, w, h)
    off = (0, -0.006, 0) if face == "front" else (0.006, 0, 0)
    k.box(name + "_frame", (size[0] + 0.03, size[1], size[2] + 0.03) if face == "front" else (size[0], size[1] + 0.03, size[2] + 0.03),
          (x, y, z), "concrete", bevel=0.0)
    k.box(name, size, (x + off[0], y + off[1], z), "glass", bevel=0.0)
    if lit:
        k.box(name + "_lit", size, (x + 2 * off[0], y + 2 * off[1], z), "window_lit", bevel=0.0, group=lit)


# Immeuble à l'arrière gauche : quatre niveaux, bandeaux de plancher, balcons vitrés ----------------
AX, AY, AW, AD = -0.28, 0.48, 1.26, 0.84
LEVEL, LEVELS = 0.37, 4
TOP = BASE + LEVEL * LEVELS
k.box("block", (AW, AD, TOP - BASE), (AX, AY, (BASE + TOP) / 2), "plaster", bevel=0.012)
for i in range(1, LEVELS):
    k.box(f"band_{i}", (AW + 0.02, AD + 0.02, 0.035), (AX, AY, BASE + i * LEVEL), "concrete", bevel=0.006)
front, right = AY - AD / 2, AX + AW / 2
lit_front = {(0, 1): "lights_a", (1, 0): "lights_b", (2, 2): "lights_a", (3, 1): "lights_b", (1, 2): "lights_a"}
for lvl in range(LEVELS):
    z = BASE + lvl * LEVEL + 0.2
    for c, x in enumerate((AX - 0.4, AX, AX + 0.4)):
        window(f"wf_{lvl}_{c}", x, front - 0.01, z, "front", lit_front.get((lvl, c)))
    for c, y in enumerate((AY - 0.2, AY + 0.2)):
        window(f"ws_{lvl}_{c}", right + 0.01, y, z, "side", "lights_b" if (lvl + c) % 3 == 0 else None)
    if lvl > 0:
        for x in (AX - 0.4, AX + 0.4):
            k.box(f"balcony_{lvl}_{x}", (0.34, 0.17, 0.035), (x, front - 0.085, BASE + lvl * LEVEL + 0.02), "concrete", bevel=0.006)
            k.box(f"rail_{lvl}_{x}", (0.34, 0.03, 0.1), (x, front - 0.155, BASE + lvl * LEVEL + 0.085), "concrete", bevel=0.006)
k.box("entrance", (0.2, 0.02, 0.24), (AX, front - 0.012, BASE + 0.12), "window_lit", bevel=0.0, group="lights_a")
k.box("entrance_canopy", (0.34, 0.16, 0.03), (AX, front - 0.08, BASE + 0.28), "metal_light", bevel=0.006)

# Toit-terrasse : acrotère en béton, étanchéité d'équipe, cage d'escalier et pompe à chaleur ------
k.box("parapet", (AW + 0.04, AD + 0.04, 0.07), (AX, AY, TOP + 0.02), "concrete", bevel=0.01)
k.box("roof", (AW - 0.06, AD - 0.06, 0.03), (AX, AY, TOP + 0.045), "team", bevel=0.0)
k.box("stair", (0.36, 0.32, 0.24), (AX - 0.38, AY + 0.17, TOP + 0.17), "plaster", bevel=0.012)
k.box("stair_roof", (0.4, 0.36, 0.04), (AX - 0.38, AY + 0.17, TOP + 0.31), "team", bevel=0.008)
k.box("stair_door", (0.12, 0.02, 0.17), (AX - 0.42, AY + 0.0, TOP + 0.14), "metal_light", bevel=0.0)
HP = (AX + 0.3, AY + 0.12, TOP + 0.13)
k.box("heatpump", (0.3, 0.26, 0.16), HP, "metal_light", bevel=0.015)
k.cyl("fan_ring", 0.1, 0.02, (HP[0], HP[1], HP[2] + 0.08), "concrete_dark", segments=12, bevel=0.0)
for a in (0, 60, 120):
    k.box(f"blade_{a}", (0.17, 0.04, 0.012), (HP[0], HP[1], HP[2] + 0.095), "concrete", bevel=0.0, rot=(0, 0, a), group="Fan")
k.pivot("Fan", (HP[0], HP[1], HP[2] + 0.095))

# Deux maisons de ville à pignon, devant à droite -----------------------------------------------
RISE = 0.28
SLOPE = math.hypot(0.25, RISE)
PITCH = math.degrees(math.atan2(RISE, 0.25))
for i, (x, wall, h) in enumerate(((0.15, "plaster", 0.74), (0.67, "concrete", 0.86))):
    hy, hd, hw = -0.52, 0.76, 0.5
    k.box(f"house_{i}", (hw, hd, h), (x, hy, BASE + h / 2), wall, bevel=0.012)
    k.box(f"gable_{i}", (hw, hd, RISE), (x, hy, BASE + h + RISE / 2), wall, bevel=0.0, taper=(0.02, 1.0))
    for side in (-1, 1):
        cx, cz = x + side * (hw / 4 + 0.012), BASE + h + RISE / 2 + 0.02
        k.box(f"roof_{i}_{side}", (SLOPE + 0.07, hd + 0.1, 0.04), (cx, hy, cz), "team", bevel=0.008, rot=(0, side * PITCH, 0))
    hf = hy - hd / 2
    k.box(f"door_{i}", (0.12, 0.02, 0.24), (x - 0.12, hf - 0.008, BASE + 0.12), "wood", bevel=0.0)
    window(f"hw_{i}_0", x + 0.08, hf - 0.01, BASE + 0.17, "front", "lights_a" if i == 0 else None, w=0.2, h=0.2)
    window(f"hw_{i}_1", x, hf - 0.01, BASE + h - 0.17, "front", "lights_b" if i == 1 else None, w=0.24, h=0.17)
    if i == 1:
        window("hw_side", x + hw / 2 + 0.01, hy + 0.1, BASE + 0.4, "side", "lights_a", w=0.24, h=0.2)
k.cyl("flue", 0.03, 0.3, (0.08, -0.32, BASE + 0.74 + 0.2), "metal_light", segments=8, bevel=0.0)

# Jardin devant à gauche : pelouse, haie, arbre --------------------------------------------------
k.box("lawn", (0.8, 0.8, 0.02), (-0.5, -0.52, BASE + 0.01), "leaves", bevel=0.0)
k.box("path", (0.18, 0.8, 0.025), (-0.08, -0.52, BASE + 0.012), "concrete", bevel=0.0)
k.box("hedge", (0.78, 0.1, 0.12), (-0.5, -0.88, BASE + 0.06), "leaves", bevel=0.02)
k.cyl("trunk", 0.035, 0.32, (-0.6, -0.5, BASE + 0.16), "wood", segments=6, bevel=0.0)
k.sphere("crown", 0.23, (-0.6, -0.5, BASE + 0.48), "leaves", segments=8, rings=5, scale=(1, 1, 1.15))

k.build()
