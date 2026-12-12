"""Quartier résidentiel (2x2) : un petit immeuble de quatre niveaux et deux maisons de ville à pignon.

Toits aux couleurs de l'équipe (toit-terrasse de l'immeuble, toits à deux pans des maisons), balcons vitrés,
jardin avec un arbre. Fenêtres éclairées en deux groupes (lights_a, lights_b) que le jeu allume et éteint,
pompe à chaleur dont le ventilateur tourne (Fan). Animé en C# (HousingModel.cs). Avant : -Y.

build(style) dessine aussi les variantes régionales (art/lib/architecture.py, scripts housing_<style>.py) : mêmes
volumes et mêmes groupes animés ; changent les enduits, les toits des maisons (pignon, pignon à rives relevées,
toit plat à acrotère, toit à un pan) et quelques détails (porche, climatiseurs, pergola, réservoirs d'eau).
Chaque variante garde 12 matériaux au plus : la surélévation y reprend l'enduit de l'immeuble au lieu du bardage.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402
from architecture import BRICK, OCHRE, SIDING, SLATE, STUCCO, STUCCO_DEEP, WHITE_RENDER, STYLES, tree  # noqa: E402

BASE = 0.06
AX, AY, AW, AD = -0.28, 0.48, 1.26, 0.84
LEVEL, LEVELS = 0.37, 4
TOP = BASE + LEVEL * LEVELS
RISE = 0.28
SLOPE = math.hypot(0.25, RISE)
PITCH = math.degrees(math.atan2(RISE, 0.25))
HOUSES = ((0.15, 0.74), (0.67, 0.86))  # (x, hauteur des murs)
HW = 0.5
HIP_KICK, HIP_RISE, HIP_RIDGE_INSET = 0.06, 0.24, 0.17  # croupe des maisons d'Asie de l'Est

# Matériaux par style : immeuble, maisons (une par maison), modénature (bandeaux, encadrements, balcons), végétation.
STYLE_MATERIALS = {
    None: ("plaster", ("plaster", "concrete"), "concrete", "leaves"),
    "northamerica": (BRICK, (SIDING, SIDING), "paint_white", "leaves"),
    "eastasia": (WHITE_RENDER, (WHITE_RENDER, WHITE_RENDER), SLATE, "leaves_dark"),
    "middleeast": (STUCCO, (STUCCO, STUCCO_DEEP), STUCCO_DEEP, "leaves"),
    "tropical": (OCHRE, (WHITE_RENDER, OCHRE), WHITE_RENDER, "leaves"),
}


def build(style=None):
    assert style is None or style in STYLES, f"style inconnu : {style}"
    k = Kit("housing" if style is None else f"housing_{style}")
    wall, house_walls, trim, plant = STYLE_MATERIALS[style]
    roof_kind = {"eastasia": "hip", "middleeast": "flat", "tropical": "shed"}.get(style, "gable")
    # Les maisons nord-américaines reculent un peu pour laisser la place au porche.
    hy, hd = (-0.47, 0.66) if style == "northamerica" else (-0.52, 0.76)

    k.box("plinth", (1.9, 1.9, 0.06), (0, 0, 0.03), "concrete_dark", bevel=0.015)

    def window(name, x, y, z, face, lit=None, w=0.15, h=0.19):
        """Fenêtre sur une façade (face "front" = -Y, "side" = +X) ; lit : groupe de la vitre éclairée, sinon verre."""
        size = (w, 0.02, h) if face == "front" else (0.02, w, h)
        off = (0, -0.006, 0) if face == "front" else (0.006, 0, 0)
        k.box(name + "_frame", (size[0] + 0.03, size[1], size[2] + 0.03) if face == "front" else (size[0], size[1] + 0.03, size[2] + 0.03),
              (x, y, z), trim, bevel=0.0)
        k.box(name, size, (x + off[0], y + off[1], z), "glass", bevel=0.0)
        if lit:
            k.box(name + "_lit", size, (x + 2 * off[0], y + 2 * off[1], z), "window_lit", bevel=0.0, group=lit)

    # Immeuble à l'arrière gauche : quatre niveaux, bandeaux de plancher, balcons -----------------------
    k.box("block", (AW, AD, TOP - BASE), (AX, AY, (BASE + TOP) / 2), wall, bevel=0.012)
    for i in range(1, LEVELS):
        k.box(f"band_{i}", (AW + 0.02, AD + 0.02, 0.035), (AX, AY, BASE + i * LEVEL), trim, bevel=0.006)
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
                balcony(k, style, f"{lvl}_{x}", x, front, BASE + lvl * LEVEL, trim, wall)
    k.box("entrance", (0.2, 0.02, 0.24), (AX, front - 0.012, BASE + 0.12), "window_lit", bevel=0.0, group="lights_a")
    k.box("entrance_canopy", (0.34, 0.16, 0.03), (AX, front - 0.08, BASE + 0.28), "metal_light", bevel=0.006)
    block_details(k, style, front, right, trim)

    # Toit-terrasse (groupe "rooftop", que la surélévation remonte d'un niveau) : acrotère, étanchéité d'équipe, cage d'escalier et pompe à chaleur ------
    k.box("parapet", (AW + 0.04, AD + 0.04, 0.07), (AX, AY, TOP + 0.02), trim, bevel=0.01, group="rooftop")
    k.box("roof", (AW - 0.06, AD - 0.06, 0.03), (AX, AY, TOP + 0.045), "team", bevel=0.0, group="rooftop")
    k.box("stair", (0.36, 0.32, 0.24), (AX - 0.38, AY + 0.17, TOP + 0.17), wall, bevel=0.012, group="rooftop")
    k.box("stair_roof", (0.4, 0.36, 0.04), (AX - 0.38, AY + 0.17, TOP + 0.31), "team", bevel=0.008, group="rooftop")
    k.box("stair_door", (0.12, 0.02, 0.17), (AX - 0.42, AY + 0.0, TOP + 0.14), "metal_light", bevel=0.0, group="rooftop")
    HP = (AX + 0.3, AY + 0.12, TOP + 0.13)
    k.box("heatpump", (0.3, 0.26, 0.16), HP, "metal_light", bevel=0.015, group="rooftop")
    k.cyl("fan_ring", 0.1, 0.02, (HP[0], HP[1], HP[2] + 0.08), "concrete_dark", segments=12, bevel=0.0, group="rooftop")
    for a in (0, 60, 120):
        k.box(f"blade_{a}", (0.17, 0.04, 0.012), (HP[0], HP[1], HP[2] + 0.095), trim, bevel=0.0, rot=(0, 0, a), group="Fan")
    k.pivot("Fan", (HP[0], HP[1], HP[2] + 0.095))
    if style == "tropical":
        # Réservoirs d'eau sur le toit, comme sur les immeubles de Lagos ou de Rio.
        for i, x in enumerate((AX - 0.02, AX + 0.2)):
            k.cyl(f"water_tank_{i}", 0.09, 0.2, (x, AY - 0.2, TOP + 0.16), "rubber", segments=10, bevel=0.01, group="rooftop")
    k.pivot("rooftop", (AX, AY, TOP))

    # Deux maisons de ville, devant à droite ------------------------------------------------------
    for i, (x, h) in enumerate(HOUSES):
        house_wall = house_walls[i]
        k.box(f"house_{i}", (HW, hd, h), (x, hy, BASE + h / 2), house_wall, bevel=0.012)
        house_roof(k, style, roof_kind, i, x, hy, hd, h, house_wall)
        hf = hy - hd / 2
        k.box(f"door_{i}", (0.12, 0.02, 0.24), (x - 0.12, hf - 0.008, BASE + 0.12), "wood", bevel=0.0)
        window(f"hw_{i}_0", x + 0.08, hf - 0.01, BASE + 0.17, "front", "lights_a" if i == 0 else None, w=0.2, h=0.2)
        window(f"hw_{i}_1", x, hf - 0.01, BASE + h - 0.17, "front", "lights_b" if i == 1 else None, w=0.24, h=0.17)
        if i == 1:
            window("hw_side", x + HW / 2 + 0.01, hy + 0.1, BASE + 0.4, "side", "lights_a", w=0.24, h=0.2)
        house_details(k, style, i, x, hf, h, house_wall)
    if roof_kind == "gable":
        k.cyl("flue", 0.03, 0.3, (0.08, hy + 0.2, BASE + 0.74 + 0.2), "metal_light", segments=8, bevel=0.0)

    garden(k, style, trim, plant)
    upgrades(k, style, roof_kind, wall, hy, hd, front, right)
    k.build(hide=("upg_",))


def balcony(k, style, name, x, front, floor, trim, wall):
    k.box(f"balcony_{name}", (0.34, 0.17, 0.035), (x, front - 0.085, floor + 0.02), trim, bevel=0.006)
    if style == "eastasia":
        k.box(f"rail_{name}", (0.34, 0.03, 0.1), (x, front - 0.155, floor + 0.085), "glass", bevel=0.0)
    elif style == "middleeast":
        # Garde-corps plein, à hauteur d'homme assis : le balcon se protège des regards et du soleil.
        k.box(f"rail_{name}", (0.34, 0.03, 0.15), (x, front - 0.155, floor + 0.11), wall, bevel=0.006)
    else:
        k.box(f"rail_{name}", (0.34, 0.03, 0.1), (x, front - 0.155, floor + 0.085), trim, bevel=0.006)


def block_details(k, style, front, right, trim):
    """Ce qui signe l'immeuble : climatiseurs (Asie de l'Est), lames brise-soleil (tropical)."""
    if style == "eastasia":
        for lvl, x in ((1, AX - 0.2), (2, AX + 0.2), (3, AX - 0.2), (2, AX - 0.55)):
            k.box(f"ac_{lvl}_{x}", (0.11, 0.07, 0.08), (x, front - 0.04, BASE + lvl * LEVEL + 0.08), "metal_light", bevel=0.008)
        for lvl in (1, 3):
            k.box(f"ac_side_{lvl}", (0.07, 0.11, 0.08), (right + 0.04, AY, BASE + lvl * LEVEL + 0.08), "metal_light", bevel=0.008)
    elif style == "tropical":
        for x in (AX - 0.2, AX + 0.2):
            k.box(f"sunfin_{x}", (0.04, 0.12, TOP - BASE - 0.05), (x, front - 0.06, (BASE + TOP) / 2), trim, bevel=0.006)


def house_roof(k, style, kind, i, x, hy, hd, h, house_wall):
    """Toit d'une maison, à la couleur d'équipe : pignon (commun, Amérique du Nord), pignon à rives relevées
    (Asie de l'Est), toit plat à acrotère (Moyen-Orient), toit à un pan débordant (tropical)."""
    top = BASE + h
    if kind == "flat":
        k.box(f"roof_{i}", (HW - 0.04, hd - 0.04, 0.03), (x, hy, top + 0.01), "team", bevel=0.0)
        for side in (-1, 1):
            k.box(f"parapet_{i}_x{side}", (0.04, hd, 0.09), (x + side * (HW / 2 - 0.02), hy, top + 0.045), house_wall, bevel=0.006)
            k.box(f"parapet_{i}_y{side}", (HW, 0.04, 0.09), (x, hy + side * (hd / 2 - 0.02), top + 0.045), house_wall, bevel=0.006)
        return
    if kind == "shed":
        rise = 0.16
        k.hull(f"gable_{i}", [(sx * HW / 2, sy * hd / 2, z) for sx in (-1, 1) for sy in (-1, 1)
                              for z in ((0.0, rise) if sx < 0 else (0.0, 0.02))], (x, hy, top), house_wall, bevel=0.0)
        tilt = math.degrees(math.atan2(rise - 0.02, HW))
        length = math.hypot(HW, rise - 0.02)
        k.box(f"roof_{i}", (length + 0.16, hd + 0.14, 0.04), (x + 0.03, hy, top + (rise + 0.02) / 2 + 0.02), "team",
              bevel=0.008, rot=(0, tilt, 0))
        return
    if kind == "hip":
        # Croupe à coyau : un égout peu pentu qui déborde loin, puis quatre pans raides, faîtage d'ardoise.
        z0, inner_x, inner_y = top - 0.01, HW / 2 - 0.02, hd / 2 - 0.03
        k.hull(f"roof_{i}_skirt", [(sx * ex, sy * ey, z) for sx in (-1, 1) for sy in (-1, 1)
                                   for ex, ey, z in ((HW / 2 + 0.03, hd / 2 + 0.12, 0.0), (inner_x, inner_y, HIP_KICK))],
               (x, hy, z0), "team", bevel=0.0)
        k.hull(f"roof_{i}", [(sx * inner_x, sy * inner_y, HIP_KICK - 0.01) for sx in (-1, 1) for sy in (-1, 1)]
               + [(0, sy * (inner_y - HIP_RIDGE_INSET), HIP_KICK + HIP_RISE) for sy in (-1, 1)], (x, hy, z0), "team", bevel=0.0)
        k.box(f"ridge_{i}", (0.05, hd - 2 * 0.03 - 2 * HIP_RIDGE_INSET + 0.06, 0.04), (x, hy, z0 + HIP_KICK + HIP_RISE + 0.005),
              SLATE, bevel=0.006)
        return
    k.box(f"gable_{i}", (HW, hd, RISE), (x, hy, top + RISE / 2), house_wall, bevel=0.0, taper=(0.02, 1.0))
    for side in (-1, 1):
        cx, cz = x + side * (HW / 4 + 0.012), top + RISE / 2 + 0.02
        k.box(f"roof_{i}_{side}", (SLOPE + 0.07, hd + 0.1, 0.04), (cx, hy, cz), "team", bevel=0.008,
              rot=(0, side * PITCH, 0))


def house_details(k, style, i, x, hf, h, house_wall):
    if style == "northamerica":
        # Porche couvert sur toute la façade : plancher, poteaux blancs, petit toit d'équipe.
        k.box(f"porch_deck_{i}", (HW, 0.15, 0.03), (x, hf - 0.075, BASE + 0.015), "wood", bevel=0.004)
        for px in (x - HW / 2 + 0.04, x + HW / 2 - 0.04):
            k.box(f"porch_post_{i}_{px}", (0.04, 0.04, 0.3), (px, hf - 0.13, BASE + 0.15), "paint_white", bevel=0.0)
        k.box(f"porch_roof_{i}", (HW + 0.04, 0.2, 0.035), (x, hf - 0.09, BASE + 0.32), "team", bevel=0.006, rot=(12, 0, 0))
    elif style == "eastasia":
        # Pans de bois apparents aux angles et sous la toiture.
        for sx in (-1, 1):
            k.box(f"post_{i}_{sx}", (0.04, 0.04, h), (x + sx * (HW / 2 - 0.01), hf - 0.01, BASE + h / 2), "wood", bevel=0.0)
        k.box(f"beam_{i}", (HW + 0.02, 0.04, 0.04), (x, hf - 0.01, BASE + h - 0.03), "wood", bevel=0.0)
    elif style == "middleeast" and i == 0:
        # Écran ajouré devant la fenêtre de l'étage.
        for c in range(4):
            k.box(f"jali_{c}", (0.04, 0.03, 0.22), (x - 0.09 + c * 0.06, hf - 0.03, BASE + h - 0.17), STUCCO_DEEP, bevel=0.0)
    elif style == "middleeast" and i == 1:
        # Pergola sur le toit-terrasse : quatre poteaux, lames de bois.
        top = BASE + h
        for px in (x - 0.18, x + 0.18):
            for py in (-0.72, -0.4):
                k.box(f"pergola_post_{px}_{py}", (0.035, 0.035, 0.22), (px, py, top + 0.11), "wood_light", bevel=0.0)
        for s in range(5):
            k.box(f"pergola_slat_{s}", (0.44, 0.04, 0.025), (x, -0.74 + s * 0.09, top + 0.23), "wood_light", bevel=0.0)


def garden(k, style, trim, plant):
    """Jardin devant à gauche : pelouse ou cour, allée, clôture ou haie, arbre du style."""
    paved = style == "middleeast"
    k.box("lawn", (0.8, 0.8, 0.02), (-0.5, -0.52, BASE + 0.01), "concrete_dark" if paved else plant, bevel=0.0)
    k.box("path", (0.18, 0.8, 0.025), (-0.08, -0.52, BASE + 0.012), "concrete" if style is None else trim, bevel=0.0)
    if style == "northamerica":
        # Clôture blanche à la place de la haie.
        k.box("fence_rail", (0.78, 0.03, 0.035), (-0.5, -0.9, BASE + 0.09), "paint_white", bevel=0.0)
        for c in range(6):
            k.box(f"fence_post_{c}", (0.035, 0.035, 0.13), (-0.86 + c * 0.144, -0.9, BASE + 0.065), "paint_white", bevel=0.0)
    elif paved:
        k.box("bed", (0.4, 0.4, 0.05), (-0.6, -0.5, BASE + 0.03), plant, bevel=0.01)
        k.box("hedge", (0.78, 0.1, 0.12), (-0.5, -0.88, BASE + 0.06), STUCCO, bevel=0.01)
    else:
        k.box("hedge", (0.78, 0.1, 0.12), (-0.5, -0.88, BASE + 0.06), plant, bevel=0.02)
    if style is None:
        k.cyl("trunk", 0.035, 0.32, (-0.6, -0.5, BASE + 0.16), "wood", segments=6, bevel=0.0)
        k.sphere("crown", 0.23, (-0.6, -0.5, BASE + 0.48), "leaves", segments=8, rings=5, scale=(1, 1, 1.15))
    else:
        tree(k, style, "tree", -0.6, -0.5, BASE, size=1.0)


def upgrades(k, style, roof_kind, wall, hy, hd, front, right):
    """Améliorations (HousingModel.cs les montre quand le propriétaire les a achetées)."""
    # Neutre, surélévation : un cinquième niveau sur l'immeuble ; HousingModel.cs remonte le toit-terrasse d'autant.
    UP = TOP + LEVEL / 2
    k.box("raise", (AW, AD, LEVEL), (AX, AY, UP), "cladding" if style is None else wall, bevel=0.012, group="upg_neutral")
    k.box("raise_band", (AW + 0.02, AD + 0.02, 0.035), (AX, AY, TOP), STYLE_MATERIALS[style][2], bevel=0.006, group="upg_neutral")
    for c, x in enumerate((AX - 0.4, AX, AX + 0.4)):
        k.box(f"raise_wf_{c}", (0.15, 0.02, 0.19), (x, front - 0.012, TOP + 0.2), "glass", bevel=0.0, group="upg_neutral")
    for c, y in enumerate((AY - 0.2, AY + 0.2)):
        k.box(f"raise_ws_{c}", (0.02, 0.15, 0.19), (right + 0.012, y, TOP + 0.2), "glass", bevel=0.0, group="upg_neutral")

    # Vertueuse, rénovation thermique : panneaux solaires sur les toits des maisons.
    for i, (x, h) in enumerate(HOUSES):
        if roof_kind == "flat":
            k.box(f"pv_{i}", (HW * 0.6, hd * 0.6, 0.02), (x - 0.05, hy + 0.1, BASE + h + 0.06), "solar", bevel=0.004,
                  rot=(0, -15, 0), group="upg_virtuous")
            continue
        if roof_kind == "hip":
            run = HW / 2 - 0.02
            a = math.degrees(math.atan2(HIP_RISE, run))
            for side in (-1, 1):
                k.box(f"pv_{i}_{side}", (math.hypot(run, HIP_RISE) * 0.6, hd * 0.4, 0.02),
                      (x + side * run / 2 + side * 0.02, hy, BASE + h - 0.01 + HIP_KICK + HIP_RISE / 2 + 0.02), "solar",
                      bevel=0.004, rot=(0, side * a, 0), group="upg_virtuous")
            continue
        if roof_kind == "shed":
            tilt = math.degrees(math.atan2(0.14, HW))
            k.box(f"pv_{i}", (HW * 0.8, hd * 0.75, 0.02), (x + 0.03, hy, BASE + h + 0.15), "solar", bevel=0.004,
                  rot=(0, tilt, 0), group="upg_virtuous")
            continue
        for side in (-1, 1):
            a = math.radians(side * PITCH)
            cx = x + side * (HW / 4 + 0.012) + math.sin(a) * 0.03
            cz = BASE + h + RISE / 2 + 0.02 + math.cos(a) * 0.03
            k.box(f"pv_{i}_{side}", (SLOPE * 0.72, hd * 0.8, 0.02), (cx, hy, cz), "solar", bevel=0.004,
                  rot=(0, side * PITCH, 0), group="upg_virtuous")

    # Prédatrice, rénovation à bas coût : bardage métallique bon marché posé sur l'immeuble, noirci par un départ de feu.
    for c, x in enumerate((AX - 0.6, AX - 0.2, AX + 0.2, AX + 0.6)):
        k.box(f"clad_f_{c}", (0.07, 0.02, TOP - BASE - 0.1), (x, front - 0.014, (BASE + TOP) / 2), "metal_light", bevel=0.0,
              group="upg_predatory")
    for lvl in range(1, LEVELS + 1):
        z = BASE + lvl * LEVEL - 0.05
        k.box(f"clad_fh_{lvl}", (AW + 0.03, 0.03, 0.11), (AX, front - 0.016, z), "metal_light", bevel=0.0, group="upg_predatory")
        k.box(f"clad_sh_{lvl}", (0.03, AD + 0.03, 0.11), (right + 0.016, AY, z), "metal_light", bevel=0.0, group="upg_predatory")
    for c, y in enumerate((AY - 0.38, AY, AY + 0.38)):
        k.box(f"clad_s_{c}", (0.02, 0.08, TOP - BASE - 0.1), (right + 0.014, y, (BASE + TOP) / 2), "metal_light", bevel=0.0,
              group="upg_predatory")
    k.box("scorch", (0.024, 0.3, 1.0), (right + 0.02, AY - 0.2, BASE + 0.95), "soot", bevel=0.0, taper=(0.3, 1.0),
          group="upg_predatory")


if __name__ == "__main__":
    build()
