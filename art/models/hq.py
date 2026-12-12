"""Centre de gouvernement (4x4) : le cœur de la base.

Architecture institutionnelle contemporaine : un socle à emmarchement, un corps bas en verre rythmé de
lames de béton, un portique, et au centre une rotonde coiffée d'un dôme de verre nervuré (le trait du
bâtiment). Une tour de transmission dépasse à l'arrière (parabole qui tourne, balise qui clignote) et le
drapeau de l'équipe flotte sur le parvis. Animé en C# (HqModel.cs) sur les groupes nommés.
Avant du bâtiment : -Y (face à la caméra de jeu).

build(style) dessine aussi les variantes régionales (art/lib/architecture.py, scripts hq_<style>.py) : même
silhouette et mêmes pièces animées, seuls changent la façade, les avant-toits, le dôme et les arbres.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402
from architecture import LIMESTONE, SLATE, STUCCO, STUCCO_DEEP, OCHRE, WHITE_RENDER, STYLES, tree  # noqa: E402

BODY_Y, BODY_D, BODY_W = 0.5, 2.1, 3.3
FLOOR, TOP = 0.26, 1.16
DOME_R, DOME_H, DOME_Z = 0.85, 0.8, 1.6
CAN_Y, CAN_Z = -0.86, 0.98


def build(style=None):
    assert style is None or style in STYLES, f"style inconnu : {style}"
    k = Kit("hq" if style is None else f"hq_{style}")
    na, ea, me, tr = (style == s for s in ("northamerica", "eastasia", "middleeast", "tropical"))
    # Pierre de façade et des corniches : le béton du modèle commun, la pierre calcaire, l'enduit sable, le béton blanc.
    stone = LIMESTONE if na else STUCCO if me else WHITE_RENDER if tr else "concrete"

    # Socle, parvis, emmarchement ------------------------------------------------------------------
    k.box("plinth", (3.9, 3.9, 0.08), (0, 0, 0.04), "concrete_dark", bevel=0.02)
    k.box("podium", (3.6, 2.85, 0.18), (0, 0.45, 0.17), STUCCO_DEEP if me else "concrete", bevel=0.015)
    k.box("step_1", (1.6, 0.3, 0.06), (0, -1.1, 0.11), "concrete", bevel=0.01)
    k.box("step_2", (1.6, 0.2, 0.06), (0, -1.05, 0.17), "concrete", bevel=0.01)
    k.box("forecourt", (3.7, 0.9, 0.015), (0, -1.45, 0.085), "concrete", bevel=0.005)

    # Corps principal : verre, plancher intermédiaire, façade du style ----------------------------
    k.box("body", (BODY_W - 0.1, BODY_D - 0.1, TOP - FLOOR), (0, BODY_Y, (FLOOR + TOP) / 2), "glass", bevel=0.0)
    k.box("slab", (BODY_W, BODY_D, 0.06), (0, BODY_Y, 0.7), stone, bevel=0.01)
    front, side = BODY_Y - BODY_D / 2, BODY_W / 2
    facade(k, style, stone, front, side)
    # Quelques bureaux éclairés derrière la façade, à l'étage
    for x in (-1.3, -0.9, 0.7, 1.3):
        k.box(f"lit_{x}", (0.13, 0.01, 0.3), (x, front - 0.002, 0.93), "window_lit", bevel=0.0, group="lit")
    if ea:
        # Avant-toit débordant en ardoise, coins légèrement relevés : la toiture d'équipe reste au centre.
        k.box("cornice", (BODY_W + 0.5, BODY_D + 0.5, 0.06), (0, BODY_Y, TOP + 0.04), SLATE, bevel=0.015)
        for sx in (-1, 1):
            for sy in (-1, 1):
                k.box(f"eave_tip_{sx}_{sy}", (0.34, 0.07, 0.05),
                      (sx * (BODY_W / 2 + 0.2), BODY_Y + sy * (BODY_D / 2 + 0.2), TOP + 0.08), SLATE, bevel=0.008,
                      rot=(0, -sx * 12, sx * sy * 45))
    else:
        k.box("cornice", (BODY_W + 0.15, BODY_D + 0.15, 0.1), (0, BODY_Y, TOP + 0.05), stone, bevel=0.015)
        if me:
            # Acrotère haut sur le pourtour : son ombre sur la façade, la toiture d'équipe reste visible au centre.
            w, d = BODY_W + 0.15, BODY_D + 0.15
            for s in (-1, 1):
                k.box(f"parapet_x{s}", (0.1, d, 0.1), (s * (w / 2 - 0.05), BODY_Y, TOP + 0.13), stone, bevel=0.01)
                k.box(f"parapet_y{s}", (w, 0.1, 0.1), (0, BODY_Y + s * (d / 2 - 0.05), TOP + 0.13), stone, bevel=0.01)
    roof_z = TOP + 0.11
    k.box("roof", (BODY_W - 0.05, BODY_D - 0.05, 0.03), (0, BODY_Y, roof_z), "team", bevel=0.0)
    for sx in (-1, 1):
        k.box(f"skylight_{sx}", (0.26, 1.3, 0.05), (sx * 1.3, BODY_Y - 0.05, roof_z + 0.02), "glass", bevel=0.01)
        k.box(f"skylight_frame_{sx}", (0.32, 1.36, 0.03), (sx * 1.3, BODY_Y - 0.05, roof_z), "metal_light", bevel=0.008)
    for x, y in ((-1.25, 1.35), (-0.9, 1.35)):
        k.box(f"hvac_{x}", (0.26, 0.3, 0.14), (x, y, roof_z + 0.08), "metal_light", bevel=0.015)

    if tr:
        # Toit-jardin : deux bacs plantés aux angles avant de la toiture.
        for sx in (-1, 1):
            k.box(f"roof_garden_{sx}", (0.5, 0.36, 0.07), (sx * 0.95, BODY_Y - 0.7, roof_z + 0.04), "leaves", bevel=0.02)
    portico(k, style, stone, front)

    # Rotonde et dôme nervuré --------------------------------------------------------------------
    k.cyl("drum", 0.95, 0.12, (0, BODY_Y, 1.34), stone, segments=24, bevel=0.012)
    k.cyl("drum_glass", 0.9, 0.12, (0, BODY_Y, 1.46), "glass", segments=24, bevel=0.0)
    if ea:
        # Un avant-toit circulaire sous le dôme, à la couleur d'équipe (il couvre l'anneau vu de dessus).
        k.cyl("drum_ring", 0.97, 0.08, (0, BODY_Y, 1.56), SLATE, segments=24, bevel=0.012)
        k.cyl("drum_eave", 1.2, 0.05, (0, BODY_Y, 1.6), "team", top=1.0, segments=24, bevel=0.01)
    else:
        k.cyl("drum_ring", 0.97, 0.08, (0, BODY_Y, 1.56), "team", segments=24, bevel=0.012)
    # Dôme : verre nervuré (commun, Asie de l'Est, Moyen-Orient), coupole blanche nervurée (Amérique du Nord),
    # verre sous une résille de béton blanc à grosses mailles (tropical, à la manière du modernisme brésilien).
    k.dome("dome", DOME_R, (0, BODY_Y, DOME_Z), "paint_white" if na else "glass", segments=24, rings=5, height=DOME_H)
    if tr:
        for i in range(8):
            rib(k, i, i * math.tau / 8 + math.tau / 16, stone, width=0.09)
        for j, phi in enumerate((28, 55)):
            p = math.radians(phi)
            k.torus(f"dome_ring_{j}", (DOME_R + 0.01) * math.cos(p), 0.035, (0, BODY_Y, DOME_Z + DOME_H * math.sin(p)), stone,
                    segments=24, sides=4)
    else:
        rib_mat = LIMESTONE if na else STUCCO_DEEP if me else "metal_light"
        for i in range(12):
            rib(k, i, i * math.tau / 12, rib_mat)
    k.cyl("lantern", 0.17, 0.12, (0, BODY_Y, DOME_Z + DOME_H + 0.04), "metal_light", segments=12, bevel=0.01)
    k.cyl("lantern_cap", 0.2, 0.05, (0, BODY_Y, DOME_Z + DOME_H + 0.12), "team", segments=12, bevel=0.01)

    # Tour de transmission à l'arrière droite : parabole et balise ---------------------------------
    TX, TY = 1.3, 1.35
    k.box("tower", (0.44, 0.44, 1.9), (TX, TY, FLOOR + 0.95), STUCCO_DEEP if me else "concrete_dark", bevel=0.015)
    k.box("tower_slit", (0.1, 0.02, 0.75), (TX, TY - 0.225, 1.65), "glass", bevel=0.0)
    k.box("tower_cap", (0.5, 0.5, 0.07), (TX, TY, FLOOR + 1.93), "team", bevel=0.012)
    MAST_Z = FLOOR + 1.97
    k.cyl("mast", 0.025, 1.05, (TX, TY, MAST_Z + 0.52), "metal_light", segments=6, bevel=0.0)
    k.box("mast_bar", (0.34, 0.035, 0.035), (TX, TY, MAST_Z + 0.75), "metal", bevel=0.0)
    k.box("mast_bar2", (0.035, 0.24, 0.035), (TX, TY, MAST_Z + 0.9), "metal", bevel=0.0)
    DISH_Z = MAST_Z + 0.32
    k.box("dish_arm", (0.16, 0.04, 0.04), (TX + 0.08, TY, DISH_Z), "metal_light", bevel=0.0, group="Dish")
    k.cyl("dish", 0.17, 0.07, (TX + 0.18, TY, DISH_Z), "metal_light", top=0.05, segments=12, bevel=0.008,
          rot=(0, -110, 0), group="Dish")
    k.cyl("dish_feed", 0.015, 0.12, (TX + 0.24, TY, DISH_Z + 0.02), "metal_light", segments=5, bevel=0.0, rot=(0, -110, 0), group="Dish")
    k.pivot("Dish", (TX, TY, DISH_Z))
    k.sphere("beacon", 0.055, (TX, TY, MAST_Z + 1.08), "team_glow", segments=8, rings=5, group="Beacon")

    # Drapeau sur le parvis : quatre bandes que le jeu fait onduler (HqModel.cs) -----------------------
    PX, PY = -1.62, -1.55
    k.cyl("flag_base", 0.09, 0.08, (PX, PY, 0.13), "concrete", segments=10, bevel=0.01)
    k.cyl("flag_pole", 0.026, 2.58, (PX, PY, 0.17 + 1.29), "metal_light", segments=8, bevel=0.0)
    k.sphere("flag_finial", 0.05, (PX, PY, 2.77), "metal_light", segments=8, rings=5)
    FLAG_W, FLAG_H, FLAG_Z = 0.2, 0.5, 2.45
    for i in range(4):
        left = PX + 0.025 + i * FLAG_W
        k.box(f"flag_{i}", (FLAG_W + 0.004, 0.025, FLAG_H), (left + FLAG_W / 2, PY, FLAG_Z), "team", bevel=0.0, group=f"flag_{i}")
        k.pivot(f"flag_{i}", (left, PY, FLAG_Z))

    # Arbres du parvis --------------------------------------------------------------------------
    for x in (-1.0, 1.1):
        k.box(f"planter_{x}", (0.42, 0.42, 0.1), (x, -1.5, 0.13), "concrete_dark", bevel=0.015)
        if style is None:
            k.cyl(f"trunk_{x}", 0.04, 0.3, (x, -1.5, 0.3), "wood", segments=6, bevel=0.0)
            k.sphere(f"crown_{x}", 0.24, (x, -1.5, 0.56), "leaves", segments=8, rings=5, scale=(1, 1, 1.1))
        else:
            tree(k, style, f"tree_{x}", x, -1.5, 0.13)
    if tr:
        # Bananiers au pied de la façade : de grandes feuilles qui débordent du socle.
        for x in (-1.45, 1.45):
            for i in range(5):
                a = i * math.tau / 5 + x
                k.box(f"banana_{x}_{i}", (0.26, 0.09, 0.02), (x + math.cos(a) * 0.1, -0.85 + math.sin(a) * 0.1, 0.42),
                      "leaves", bevel=0.0, rot=(0, -35, math.degrees(a)))
            k.cyl(f"banana_stem_{x}", 0.03, 0.3, (x, -0.85, 0.3), "leaves", segments=5, bevel=0.0)

    k.build()


def facade(k, style, stone, front, side):
    """Ce qui habille le corps en verre : lames de béton (commun), pilastres de pierre (Amérique du Nord),
    lames de bois (Asie de l'Est), écran ajouré (Moyen-Orient), brise-soleil en grille (tropical)."""
    h, mid = TOP - FLOOR, (FLOOR + TOP) / 2
    if style == "northamerica":
        for i in range(9):
            x = -1.6 + i * 0.4
            k.box(f"pilaster_f{i}", (0.15, 0.12, h), (x, front + 0.02, mid), stone, bevel=0.01)
        for i in range(5):
            y = front + 0.15 + i * 0.45
            for sx in (-1, 1):
                k.box(f"pilaster_s{i}_{sx}", (0.12, 0.15, h), (sx * (side - 0.02), y, mid), stone, bevel=0.01)
        return
    if style == "middleeast":
        # Moucharabieh contemporain : une grille régulière de barreaux devant le verre, pleins aux étages.
        for i in range(17):
            x = -1.6 + i * 0.2
            k.box(f"screen_v{i}", (0.05, 0.06, h), (x, front - 0.02, mid), stone, bevel=0.0)
        for j in range(6):
            z = FLOOR + 0.08 + j * 0.155
            k.box(f"screen_h{j}", (BODY_W, 0.05, 0.045), (0, front - 0.03, z), stone, bevel=0.0)
        for sx in (-1, 1):
            k.box(f"wall_s{sx}", (0.08, BODY_D, h), (sx * (side - 0.02), BODY_Y, mid), stone, bevel=0.01)
            for i in range(4):
                y = front + 0.35 + i * 0.47
                k.box(f"slot_s{i}_{sx}", (0.02, 0.09, 0.5), (sx * (side + 0.02), y, mid + 0.05), STUCCO_DEEP, bevel=0.0)
        return
    if style == "tropical":
        # Brise-soleil : cadres profonds en béton blanc, et pignons pleins à l'ocre.
        for i in range(9):
            x = -1.6 + i * 0.4
            k.box(f"fin_f{i}", (0.06, 0.22, h), (x, front - 0.05, mid), stone, bevel=0.008)
        for j in range(3):
            z = FLOOR + 0.18 + j * 0.3
            k.box(f"louvre_{j}", (BODY_W, 0.22, 0.04), (0, front - 0.05, z), stone, bevel=0.006)
        for sx in (-1, 1):
            k.box(f"wall_s{sx}", (0.08, BODY_D, h), (sx * (side - 0.02), BODY_Y, mid), OCHRE, bevel=0.01)
        return
    fin = "wood_light" if style == "eastasia" else stone
    for i in range(17):
        x = -1.6 + i * 0.2
        k.box(f"fin_f{i}", (0.06, 0.1, h), (x, front + 0.02, mid), fin, bevel=0.008)
    for i in range(10):
        y = front + 0.15 + i * 0.2
        for sx in (-1, 1):
            k.box(f"fin_s{i}_{sx}", (0.1, 0.06, h), (sx * (side - 0.02), y, mid), fin, bevel=0.008)


def portico(k, style, stone, front):
    """Portique d'entrée : auvent sur colonnes, bandeau d'équipe, filet lumineux, porte vitrée."""
    wide = style == "eastasia"
    k.box("canopy", (2.5 if wide else 2.2, 0.9 if wide else 0.76, 0.08), (0, CAN_Y, CAN_Z),
          SLATE if wide else stone, bevel=0.012)
    k.box("canopy_top", (2.1, 0.66, 0.02), (0, CAN_Y, CAN_Z + 0.05), "team", bevel=0.0)
    k.box("fascia", (2.24, 0.05, 0.11), (0, CAN_Y - 0.385, CAN_Z), "team", bevel=0.01)
    k.box("fascia_glow", (2.0, 0.03, 0.03), (0, CAN_Y - 0.36, CAN_Z - 0.065), "team_glow", bevel=0.0)
    col_bottom, col_top = 0.09, CAN_Z - 0.04
    for x in (-0.95, -0.32, 0.32, 0.95):
        if style == "tropical":
            # Colonnes en V, à la manière des pilotis modernistes.
            for dx in (-0.09, 0.09):
                k.beam(f"column_{x}_{dx}", (x, CAN_Y - 0.28, col_bottom), (x + dx, CAN_Y - 0.28, col_top), 0.05, stone)
        elif style == "northamerica":
            k.cyl(f"column_{x}", 0.07, col_top - col_bottom, (x, CAN_Y - 0.28, (col_bottom + col_top) / 2), stone,
                  segments=10, bevel=0.0)
        else:
            mat = "wood" if style == "eastasia" else stone
            k.cyl(f"column_{x}", 0.045, col_top - col_bottom, (x, CAN_Y - 0.28, (col_bottom + col_top) / 2), mat,
                  segments=8, bevel=0.0)
    k.box("door", (0.7, 0.03, 0.4), (0, front - 0.01, FLOOR + 0.2), "window_lit", bevel=0.0, group="lit")


def rib(k, i, angle, mat, steps=4, width=0.04):
    """Nervure méridienne du dôme, en tronçons droits posés sur l'ellipse (rayon DOME_R, hauteur DOME_H)."""
    pts = []
    for s in range(steps + 1):
        phi = math.radians(4 + s * (78 / steps))
        r, z = (DOME_R + 0.012) * math.cos(phi), (DOME_H + 0.012) * math.sin(phi)
        pts.append((r, z))
    for s in range(steps):
        (r0, z0), (r1, z1) = pts[s], pts[s + 1]
        length = math.hypot(r1 - r0, z1 - z0)
        tilt = math.degrees(math.atan2(r1 - r0, z1 - z0))
        rm, zm = (r0 + r1) / 2, (z0 + z1) / 2
        at = (rm * math.cos(angle), BODY_Y + rm * math.sin(angle), DOME_Z + zm)
        k.box(f"rib_{i}_{s}", (width, 0.035, length + 0.01), at, mat, bevel=0.0,
              rot=(0, tilt, math.degrees(angle)))


if __name__ == "__main__":
    build()
