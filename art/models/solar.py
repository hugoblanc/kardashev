"""Parc solaire (3x3) : quatre rangées de panneaux sur trackers, un poste onduleur aux couleurs de l'équipe.

Chaque rangée (groupe "Row0" à "Row3") pivote autour de son tube porteur : SolarModel.cs l'incline lentement
pour suivre le soleil. Les cellules sont des dalles bleu nuit brillantes séparées par un cadre d'équipe,
ce qui donne au champ la couleur du propriétaire sans toucher au bleu des cellules.
Axes : +X à droite de l'écran, +Y vers le fond (la caméra de jeu regarde depuis -Y), Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("solar")
H = 1.45

# Sol : gravier clair et allées
k.box("ground", (2.9, 2.9, 0.04), (0, 0, 0.02), "concrete_dark", bevel=0.01)
k.box("grass", (2.1, 2.76, 0.012), (-0.33, 0, 0.046), "leaves", bevel=0.004)

# Rangées : tube porteur sur poteaux, panneau découpé en dalles
X0, X1 = -1.32, 0.66
ROWS = [-1.02, -0.36, 0.3, 0.96]
AXIS_Z = 0.34
TILES = 4
for r, y in enumerate(ROWS):
    for x in (X0 + 0.15, (X0 + X1) / 2, X1 - 0.15):
        k.box(f"post_{r}_{x:.2f}", (0.05, 0.05, AXIS_Z), (x, y, AXIS_Z / 2 + 0.04), "metal", bevel=0.008)
    k.cyl(f"tube_{r}", 0.03, X1 - X0, ((X0 + X1) / 2, y, AXIS_Z), "metal_light", rot=(0, 90, 0), segments=6, bevel=0.0,
          group=f"Row{r}")
    tile = (X1 - X0) / TILES
    for t in range(TILES):
        cx = X0 + tile * (t + 0.5)
        k.box(f"frame_{r}_{t}", (tile - 0.03, 0.54, 0.035), (cx, y, AXIS_Z + 0.045), "team", bevel=0.008, group=f"Row{r}")
        k.box(f"cell_{r}_{t}", (tile - 0.1, 0.47, 0.02), (cx, y, AXIS_Z + 0.064), "solar", bevel=0.006, group=f"Row{r}")
    k.pivot(f"Row{r}", (0, y, AXIS_Z))

# Poste onduleur : armoire d'équipe, transformateur à ailettes, petit mât avec anémomètre
IX, IY = 1.06, -0.3
k.box("inverter_pad", (0.62, 1.3, 0.06), (IX, IY, 0.07), "concrete", bevel=0.01)
k.box("inverter", (0.5, 0.62, 0.42), (IX, IY - 0.2, 0.31), "concrete", bevel=0.016)
k.box("inverter_roof", (0.58, 0.7, 0.06), (IX, IY - 0.2, 0.55), "team", bevel=0.014)
k.box("inverter_band", (0.52, 0.64, 0.08), (IX, IY - 0.2, 0.46), "team", bevel=0.01)
for i in range(2):
    k.box(f"inverter_door_{i}", (0.18, 0.03, 0.3), (IX - 0.11 + i * 0.22, IY - 0.52, 0.27), "metal_light", bevel=0.006)
k.box("inverter_vent", (0.03, 0.3, 0.12), (IX - 0.26, IY - 0.2, 0.36), "metal", bevel=0.005)
k.box("transformer", (0.34, 0.34, 0.3), (IX, IY + 0.38, 0.25), "metal_light", bevel=0.012)
for i in range(3):
    k.box(f"fin_{i}", (0.42, 0.04, 0.24), (IX, IY + 0.26 + i * 0.12, 0.24), "metal", bevel=0.006)
for i in range(3):
    k.cyl(f"bushing_{i}", 0.03, 0.12, (IX - 0.1 + i * 0.1, IY + 0.38, 0.46), "concrete", segments=6, bevel=0.0)
MAST = (IX + 0.2, IY + 0.82)
k.cyl("mast", 0.025, 1.1, (MAST[0], MAST[1], 0.6), "metal_light", segments=6, bevel=0.0)
k.box("mast_flag", (0.03, 0.26, 0.15), (MAST[0], MAST[1] + 0.14, 1.04), "team", bevel=0.006)
k.box("mast_arm", (0.24, 0.03, 0.03), (MAST[0], MAST[1], 1.16), "metal", bevel=0.004)
for dx in (-0.12, 0.12):
    k.dome(f"mast_cup_{dx}", 0.04, (MAST[0] + dx, MAST[1], 1.16), "metal_light", segments=6, rings=2)

# Améliorations (SolarModel.cs les montre quand le propriétaire les a achetées) -------------------------

# Neutre, panneaux bifaciaux : un sol blanc réfléchissant sous chaque rangée renvoie la lumière sur leur face arrière.
for r, y in enumerate(ROWS):
    k.box(f"albedo_{r}", (X1 - X0 + 0.06, 0.64, 0.008), ((X0 + X1) / 2, y, 0.056), "paint_white", bevel=0.0, group="upg_neutral")

# Vertueuse, recyclage : conteneur de collecte et palette de vieux panneaux démontés, au fond à droite.
k.box("recycle_box", (0.52, 0.3, 0.28), (1.08, 1.1, 0.18), "concrete", bevel=0.014, group="upg_virtuous")
k.box("recycle_band", (0.53, 0.31, 0.08), (1.08, 1.1, 0.24), "crop_green", bevel=0.0, group="upg_virtuous")
k.box("recycle_pallet", (0.36, 0.3, 0.04), (0.98, 0.76, 0.06), "wood_light", bevel=0.006, group="upg_virtuous")
for i in range(3):
    k.box(f"recycle_panel_{i}", (0.32, 0.26, 0.03), (0.98, 0.76, 0.1 + i * 0.035), "solar" if i % 2 == 0 else "metal_light",
          bevel=0.004, group="upg_virtuous")

# Prédatrice, silicium au rabais : les panneaux bon marché cassent, un tas de dalles fendues jeté devant le poste.
for i, (dx, dy, rz, tilt) in enumerate(((0, 0, 10, 8), (0.1, 0.06, -25, -12), (-0.08, 0.1, 40, 15), (0.04, -0.06, 70, 0))):
    k.box(f"broken_{i}", (0.3, 0.22, 0.025), (1.05 + dx, -1.22 + dy, 0.08 + i * 0.03), "solar", bevel=0.004,
          rot=(tilt, 0, rz), group="upg_predatory")
k.box("broken_shard", (0.12, 0.08, 0.02), (0.82, -1.3, 0.06), "glass", bevel=0.0, rot=(0, 0, 30), group="upg_predatory")
k.box("broken_frame", (0.34, 0.04, 0.04), (1.25, -1.05, 0.08), "metal", bevel=0.004, rot=(0, 0, -35), group="upg_predatory")

k.build(hide=("upg_",))
