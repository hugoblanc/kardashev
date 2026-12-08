"""Centrale thermique au charbon (3x3) : le bâtiment « sale » du jeu.

Deux tours de refroidissement en hyperboloïde (trait distinctif) noircies au sommet, une haute cheminée cerclée
aux couleurs de l'équipe, une chaufferie et une salle des machines aux toits d'équipe, un tas de charbon et sa
galerie de convoyage. La vapeur blanche et la fumée noire sont des particules ajoutées par ThermalModel.cs,
aux points CHIMNEY_TOP et TOWER_* (à garder en accord avec le C#).
Axes : +X à droite de l'écran, +Y vers le fond (la caméra de jeu regarde depuis -Y), Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("thermal")
SEG = 16

# Dalle et sol noirci autour du charbon
k.box("ground", (2.9, 2.9, 0.06), (0, 0, 0.03), "concrete_dark", bevel=0.012)
k.box("coal_yard", (1.25, 1.0, 0.02), (-0.78, -0.82, 0.07), "asphalt", bevel=0.008)


def tower(name, x, y, scale):
    """Tour de refroidissement : pied sombre, coque en hyperboloïde, couronne de suie, paroi intérieure."""
    s = scale
    k.cyl(f"{name}_feet", 0.56 * s, 0.14, (x, y, 0.13), "asphalt", segments=SEG, bevel=0.0)
    shell = [(0.55, 0.0), (0.47, 0.35), (0.40, 0.8), (0.365, 1.2), (0.37, 1.45)]
    k.lathe(f"{name}_shell", [(r * s, z * s) for r, z in shell], (x, y, 0.2), "concrete", segments=SEG,
            cap_top=False, cap_bottom=False)
    rim = [(0.37, 1.45), (0.385, 1.62), (0.41, 1.75)]
    k.lathe(f"{name}_soot", [(r * s, z * s) for r, z in rim], (x, y, 0.2), "soot", segments=SEG, cap_top=False, cap_bottom=False)
    inner = [(0.33, 1.25), (0.37, 1.75)]
    k.lathe(f"{name}_inner", [(r * s, z * s) for r, z in inner], (x, y, 0.2), "asphalt", segments=SEG,
            cap_top=False, cap_bottom=True, inside=True)
    k.lathe(f"{name}_lip", [(0.41 * s, 1.75 * s), (0.37 * s, 1.75 * s)], (x, y, 0.2), "soot", segments=SEG,
            cap_top=False, cap_bottom=False)
    return 0.2 + 1.75 * s


TOWER_A = (-0.68, 0.52, 1.0)
TOWER_B = (0.34, 0.84, 0.88)
top_a = tower("tower_a", *TOWER_A)
top_b = tower("tower_b", *TOWER_B)
print(f"[art] sommets des tours : {top_a:.3f} {top_b:.3f}")

# Cheminée : fût de béton effilé, bandeau d'équipe, couronne noircie
CX, CY, CH = 1.06, 1.02, 2.62
k.cyl("chimney_base", 0.24, 0.16, (CX, CY, 0.14), "concrete_dark", segments=10)
k.lathe("chimney", [(0.17, 0.0), (0.105, CH)], (CX, CY, 0.22), "concrete", segments=10, cap_bottom=False, cap_top=False)
k.lathe("chimney_band", [(0.125, 0.0), (0.118, 0.26)], (CX, CY, 0.22 + CH - 0.62), "team", segments=10,
        cap_bottom=True, cap_top=True)
k.lathe("chimney_crown", [(0.112, 0.0), (0.104, 0.22), (0.12, 0.26)], (CX, CY, 0.22 + CH - 0.22), "soot", segments=10,
        cap_bottom=False, cap_top=False)
k.cyl("chimney_hole", 0.09, 0.02, (CX, CY, 0.22 + CH + 0.03), "rubber", segments=10, bevel=0.0)
k.cyl("chimney_gallery", 0.18, 0.04, (CX, CY, 0.22 + CH - 0.9), "metal", segments=10, bevel=0.006)
print(f"[art] sommet de la cheminée : {0.22 + CH + 0.04:.3f}")

# Chaufferie : haut bloc sombre, acrotère d'équipe ; salle des machines devant, plus basse
BX, BY = 0.82, -0.25
k.box("boiler", (0.95, 0.85, 1.05), (BX, BY, 0.06 + 0.525), "concrete_dark", bevel=0.014)
k.box("boiler_roof", (1.0, 0.9, 0.08), (BX, BY, 1.15), "team", bevel=0.014)
for i in range(3):
    k.box(f"boiler_window_{i}", (0.2, 0.03, 0.4), (BX - 0.3 + i * 0.3, BY - 0.43, 0.62), "glass", bevel=0.006)
k.box("hall", (1.25, 0.58, 0.5), (0.72, -1.05, 0.31), "concrete", bevel=0.014)
k.box("hall_roof", (1.3, 0.63, 0.07), (0.72, -1.05, 0.59), "team", bevel=0.014)
for i in range(4):
    k.box(f"hall_vent_{i}", (0.12, 0.12, 0.08), (0.27 + i * 0.3, -1.05, 0.66), "metal_light", bevel=0.01)
k.box("hall_door", (0.3, 0.03, 0.32), (0.4, -1.35, 0.22), "metal_light", bevel=0.006)
k.beam("flue", (BX + 0.25, BY + 0.3, 1.05), (CX - 0.1, CY - 0.1, 1.1), 0.16, "metal_light")
k.cyl("boiler_stack", 0.07, 0.25, (BX - 0.25, BY + 0.2, 1.3), "metal_light", segments=8)

# Tas de charbon et galerie de convoyage jusqu'en haut de la chaufferie
k.dome("coal_pile", 0.48, (-0.82, -0.86, 0.06), "coal", segments=10, rings=3, height=0.34)
k.dome("coal_pile_b", 0.28, (-0.28, -1.12, 0.06), "coal", segments=8, rings=2, height=0.18)
G0, G1 = (-0.62, -0.5, 0.32), (BX - 0.47, BY - 0.05, 0.92)
k.beam("gallery", G0, G1, (0.15, 0.13), "metal_light")
k.beam("gallery_belt", (G0[0], G0[1], G0[2] + 0.07), (G1[0], G1[1], G1[2] + 0.07), (0.1, 0.02), "rubber", bevel=0.0)
k.box("gallery_foot", (0.18, 0.18, 0.3), (G0[0], G0[1], 0.18), "concrete", bevel=0.01)
for t in (0.55,):
    x, y, z = (G0[i] + (G1[i] - G0[i]) * t for i in range(3))
    k.box(f"gallery_leg_{t}", (0.05, 0.05, z - 0.1), (x, y, (z - 0.1) / 2 + 0.06), "metal", bevel=0.006)

# Améliorations (ThermalModel.cs les montre quand le propriétaire les a achetées) -----------------------

# Neutre, turbines à cycle combiné : turbine à gaz sous capot, filtres d'admission, conduit vers la chaufferie.
GX, GY = 0.07, 0.08
k.box("gt_hood", (0.46, 0.3, 0.26), (GX, GY, 0.19), "cladding", bevel=0.015, group="upg_neutral")
k.box("gt_band", (0.47, 0.31, 0.05), (GX, GY, 0.27), "team", bevel=0.0, group="upg_neutral")
for i, dx in enumerate((-0.12, 0.08)):
    k.box(f"gt_filter_{i}", (0.16, 0.16, 0.16), (GX + dx, GY + 0.05, 0.4), "metal_light", bevel=0.012, group="upg_neutral")
k.beam("gt_duct", (GX + 0.23, GY, 0.2), (BX - 0.47, BY + 0.25, 0.3), 0.1, "metal", group="upg_neutral")

# Vertueuse, captage de carbone : colonne d'absorption nacrée entre la chaufferie et la cheminée, tuyauterie.
AX_, AY_ = 1.13, 0.48
k.cyl("absorber", 0.15, 1.5, (AX_, AY_, 0.81), "pearl", segments=12, group="upg_virtuous")
k.cyl("absorber_band", 0.155, 0.12, (AX_, AY_, 1.3), "team", segments=12, bevel=0.0, group="upg_virtuous")
k.dome("absorber_cap", 0.15, (AX_, AY_, 1.56), "pearl", segments=12, rings=2, height=0.08, group="upg_virtuous")
k.beam("absorber_pipe", (AX_, AY_ + 0.12, 1.1), (CX - 0.05, CY - 0.15, 1.1), 0.06, "metal_light", group="upg_virtuous")
k.beam("absorber_feed", (AX_ - 0.1, AY_ - 0.1, 0.5), (BX + 0.3, BY + 0.3, 0.6), 0.06, "metal_light", group="upg_virtuous")
k.cyl("co2_tank", 0.1, 0.4, (AX_ + 0.15, AY_ - 0.25, 0.26), "paint_white", rot=(90, 0, 0), segments=10, group="upg_virtuous")

# Prédatrice, normes d'émission assouplies : filtres démontés posés au sol, suie partout ; la chaufferie crache
# un second panache noir (ThermalModel.cs).
for i, (x, y) in enumerate(((0.05, -0.55), (-0.22, -0.2), (1.25, -0.72))):
    k.box(f"soot_{i}", (0.42, 0.34, 0.008), (x, y, 0.064), "soot", bevel=0.0, rot=(0, 0, 25 * i), group="upg_predatory")
for i, y in enumerate((-0.2, -0.02)):
    k.box(f"filter_dump_{i}", (0.16, 0.16, 0.12), (-1.25, y, 0.12), "metal", bevel=0.012, rot=(0, 0, 20 * i),
          group="upg_predatory")
k.lathe("chimney_soot", [(0.128, 0.0), (0.121, 0.5)], (CX, CY, 0.22 + CH - 1.2), "soot", segments=10,
        cap_bottom=False, cap_top=False, group="upg_predatory")

k.build(hide=("upg_",))
