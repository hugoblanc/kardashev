"""Dock orbital (5x5) : la station de départ de l'orbite, où les Cargos déposent et où naissent les vaisseaux.

Trait distinctif vu de dessus : un grand anneau d'habitation nacré à modules d'équipe qui tourne lentement autour
d'un moyeu empilé, une poutre transversale portant deux ailes de panneaux solaires aux extrémités, et un quai
d'amarrage qui s'avance vers la caméra, balisé de feux (ils clignotent quand le Dock produit, DockModel.cs).
Axes : +X à droite de l'écran, +Y vers le fond (la caméra regarde depuis -Y), Z vers le haut.
"""

import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("orbital_dock")

# Moyeu : modules pressurisés empilés, bandeau et coiffe d'équipe, mât d'antenne et balise
hub = [(0.42, 0.0), (0.66, 0.08), (0.72, 0.22), (0.72, 0.95), (0.62, 1.1), (0.5, 1.18)]
k.lathe("hub", hub, (0, 0, 0.12), "pearl", segments=16)
k.cyl("hub_band", 0.75, 0.14, (0, 0, 0.82), "team", segments=16, bevel=0.0)
k.cyl("hub_band_glow", 0.735, 0.04, (0, 0, 0.36), "team_glow", segments=16, bevel=0.0)
k.cyl("hub_crown", 0.5, 0.16, (0, 0, 1.38), "team", top=0.36, segments=16, bevel=0.01)
k.cyl("hub_top", 0.3, 0.22, (0, 0, 1.57), "pearl", top=0.22, segments=12, bevel=0.01)
k.cyl("mast", 0.035, 0.5, (0, 0, 1.93), "metal_light", segments=6, bevel=0.0)
k.dome("dish", 0.16, (0.0, 0.0, 1.72), "paint_white", segments=10, rings=2, height=0.07)
k.sphere("beacon", 0.07, (0, 0, 2.2), "team_glow", segments=8, rings=4)
print("[art] sommet : 2.27")

# Anneau d'habitation (groupe Ring) : tore nacré, rayons, modules d'équipe et verrières en alternance
RING_Z, RING_R = 0.62, 1.95
k.torus("ring", RING_R, 0.16, (0, 0, RING_Z), "pearl", segments=32, sides=8, group="Ring")
for i in range(8):
    a = 2 * math.pi * i / 8 + math.pi / 8
    x, y = math.cos(a) * RING_R, math.sin(a) * RING_R
    team = i % 2 == 0
    k.box(f"pod_{i}", (0.3, 0.46 if team else 0.34, 0.3 if team else 0.24), (x, y, RING_Z), "team" if team else "glass",
          bevel=0.03, rot=(0, 0, math.degrees(a)), group="Ring")
for i in range(4):
    a = 2 * math.pi * i / 4 + math.pi / 8
    c, s = math.cos(a), math.sin(a)
    k.beam(f"spoke_{i}", (c * 0.7, s * 0.7, RING_Z), (c * 1.8, s * 1.8, RING_Z), (0.09, 0.07), "metal_light", group="Ring")
k.pivot("Ring", (0, 0, RING_Z))

# Poutre transversale au-dessus de l'anneau, ailes solaires aux deux bouts, radiateurs blancs
TZ = 1.3
k.beam("truss", (-2.2, 0, TZ), (2.2, 0, TZ), (0.12, 0.1), "gold_foil")
k.beam("truss_rail", (-2.2, 0, TZ + 0.08), (2.2, 0, TZ + 0.08), 0.04, "metal_light")
for s in (-1, 1):
    k.box(f"wing_root_{s}", (0.16, 0.22, 0.16), (s * 2.25, 0, TZ), "team", bevel=0.02)
    for j, y in enumerate((-0.52, 0.52)):
        k.box(f"wing_{s}_{j}", (0.46, 0.84, 0.03), (s * 2.2, y, TZ), "solar", bevel=0.008)
        k.box(f"wing_frame_{s}_{j}", (0.5, 0.06, 0.05), (s * 2.2, y + (0.42 if y > 0 else -0.42), TZ), "metal_light", bevel=0.0)
    k.box(f"radiator_{s}", (0.5, 0.05, 0.36), (s * 1.15, 0.0, TZ + 0.28), "paint_white", bevel=0.01)

# Quai d'amarrage vers la caméra, sous le plan de l'anneau : passerelle, collier d'amarrage, feux de guidage
PZ = 0.2
k.beam("pier", (0, -0.6, PZ), (0, -2.15, PZ), (0.24, 0.14), "metal_light")
k.box("pier_deck", (0.36, 0.5, 0.08), (0, -2.15, PZ + 0.02), "pearl", bevel=0.015)
k.cyl("collar", 0.17, 0.16, (0, -2.4, PZ + 0.02), "team", segments=12, bevel=0.01, rot=(90, 0, 0))
k.cyl("collar_mouth", 0.11, 0.04, (0, -2.49, PZ + 0.02), "metal", segments=12, bevel=0.0, rot=(90, 0, 0))
for i in range(4):
    for s in (-1, 1):
        k.box(f"guide_{i}_{s}", (0.06, 0.06, 0.05), (s * 0.15, -0.9 - i * 0.33, PZ + 0.09), "lamp", bevel=0.01)

# Baie de chargement à l'arrière : cadre ouvert et conteneurs déposés par les Cargos
BY = 1.05
k.box("bay_floor", (0.9, 0.55, 0.06), (0, BY, 0.18), "metal_light", bevel=0.01)
for i, x in enumerate((-0.42, 0.42)):
    k.beam(f"bay_post_{i}", (x, BY, 0.2), (x, BY, 0.5), 0.05, "metal_light")
k.beam("bay_top", (-0.42, BY, 0.5), (0.42, BY, 0.5), 0.05, "metal_light")
for i, (x, mat) in enumerate(((-0.2, "gold_foil"), (0.2, "paint_white"))):
    k.box(f"crate_{i}", (0.3, 0.36, 0.24), (x, BY, 0.33), mat, bevel=0.015)

# Améliorations (DockModel.cs les montre quand le propriétaire les a achetées) -------------------------------

# Neutre, bras robotisés : deux bras articulés orange sur la poutre, pinces vers le quai.
for s in (-1, 1):
    base, elbow, hand = (s * 0.95, 0, TZ + 0.06), (s * 1.2, -0.4, TZ + 0.6), (s * 0.5, -1.0, TZ + 0.3)
    k.cyl(f"arm_base_{s}", 0.08, 0.1, base, "safety_orange", segments=8, bevel=0.0, group="upg_neutral")
    k.beam(f"arm_upper_{s}", base, elbow, 0.07, "safety_orange", group="upg_neutral")
    k.beam(f"arm_lower_{s}", elbow, hand, 0.06, "safety_orange", group="upg_neutral")
    k.box(f"arm_hand_{s}", (0.12, 0.12, 0.1), hand, "metal_light", bevel=0.015, group="upg_neutral")

# Vertueuse, traité de l'espace : un laboratoire-serre commun (dôme de verre, plantes) et un mât au fanion blanc.
GX, GY = -1.3, -0.7
k.cyl("lab_base", 0.38, 0.26, (GX, GY, 0.98), "pearl", segments=12, bevel=0.01, group="upg_virtuous")
k.cyl("lab_band", 0.39, 0.06, (GX, GY, 0.92), "glass", segments=12, bevel=0.0, group="upg_virtuous")
k.cyl("lab_garden", 0.33, 0.04, (GX, GY, 1.12), "leaves_light", segments=12, bevel=0.0, group="upg_virtuous")
k.blob("lab_plants", 0.2, (GX, GY, 1.16), "leaves", subdivisions=1, jitter=0.25, scale=(1.2, 1.2, 0.6), seed=3, group="upg_virtuous")
k.beam("lab_strut", (GX + 0.25, GY + 0.2, 0.92), (-0.55, -0.35, 0.92), 0.06, "metal_light", group="upg_virtuous")
k.cyl("pact_mast", 0.025, 0.6, (GX - 0.3, GY + 0.2, 1.4), "metal_light", segments=6, bevel=0.0, group="upg_virtuous")
k.box("pact_flag", (0.03, 0.3, 0.18), (GX - 0.3, GY + 0.35, 1.6), "paint_white", bevel=0.005, group="upg_virtuous")

# Prédatrice, ruée minière : un astéroïde arrimé au quai, foré, et un drapeau d'équipe planté dessus.
AX, AY, AZ = 0.95, -1.7, 0.42
k.blob("rush_rock", 0.46, (AX, AY, AZ), "rock", subdivisions=2, jitter=0.18, scale=(1.25, 1, 0.85), seed=7,
       accent=("ore_crystal", lambda c, n: n.z > 0.3 and c.x > 0.15), group="upg_predatory")
k.beam("rush_drill", (AX - 0.3, AY + 0.1, AZ + 0.35), (AX + 0.05, AY, AZ + 0.05), 0.07, "metal_light", group="upg_predatory")
k.beam("rush_tether", (0.15, -1.75, PZ + 0.05), (AX - 0.35, AY, AZ - 0.1), 0.04, "metal_light", group="upg_predatory")
k.cyl("rush_pole", 0.022, 0.6, (AX + 0.1, AY - 0.05, AZ + 0.55), "metal_light", segments=6, bevel=0.0, group="upg_predatory")
k.box("rush_flag", (0.03, 0.4, 0.26), (AX + 0.1, AY + 0.1, AZ + 0.75), "team", bevel=0.005, group="upg_predatory")
k.sphere("rush_light", 0.05, (AX + 0.1, AY - 0.05, AZ + 0.88), "beacon", segments=6, rings=4, group="upg_predatory")

k.build(hide=("upg_",))
