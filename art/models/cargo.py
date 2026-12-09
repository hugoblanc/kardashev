"""Cargo : l'ouvrier de l'orbite, qui récolte la Lune et les astéroïdes et bâtit les stations (âge 2).

Trait distinctif vu de dessus : une cabine nacrée à l'avant, un long cadre ouvert derrière elle où se rangent
quatre conteneurs d'équipe (groupe Load, montré seulement quand il porte une charge), et un bras articulé sous le
nez terminé par une pince à deux mâchoires (groupes Arm, Jaw_l et Jaw_r, animés au travail par CargoModel.cs).
Le dos du cadre et le toit de la cabine sont d'équipe pour qu'un Cargo vide se lise aussi.
Style âge 2 : coque nacrée, feuille d'or, panneaux solaires, verre teinté.
Dessiné à sa hauteur de vol (H) ; groupe Body pour le flottement, Engines et Thrust (flammes, en vol seulement).
Axes : l'unité regarde vers +X, Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("cargo")
H = 0.35
B = "Body"

# Cabine : bloc nacré, toit d'équipe, verrière teintée sur l'avant
k.hull("cab", [(0.12, -0.15, -0.06), (0.12, 0.15, -0.06), (0.12, -0.15, 0.1), (0.12, 0.15, 0.1),
               (0.38, -0.13, -0.06), (0.38, 0.13, -0.06), (0.32, -0.12, 0.1), (0.32, 0.12, 0.1)],
       (0, 0, H), "pearl", bevel=0.018, group=B)
k.box("cab_roof", (0.2, 0.26, 0.03), (0.22, 0, H + 0.11), "team", bevel=0.008, group=B)
k.hull("cab_glass", [(0.33, -0.11, 0.0), (0.33, 0.11, 0.0), (0.385, -0.11, -0.04), (0.385, 0.11, -0.04),
                     (0.325, -0.1, 0.08), (0.325, 0.1, 0.08)], (0, 0, H), "glass", bevel=0.0, group=B)

# Cadre ouvert derrière la cabine : deux longerons à dos d'équipe, trois traverses
X0, X1 = -0.42, 0.12
for s in (-1, 1):
    k.box(f"rail_{s}", (X1 - X0, 0.05, 0.06), (0.5 * (X0 + X1), s * 0.17, H - 0.02), "metal_light", bevel=0.01, group=B)
    k.box(f"rail_band_{s}", (X1 - X0 - 0.04, 0.06, 0.02), (0.5 * (X0 + X1), s * 0.17, H + 0.02), "team", bevel=0.005, group=B)
for i, x in enumerate((X0 + 0.03, -0.15, X1 - 0.02)):
    k.box(f"cross_{i}", (0.04, 0.32, 0.04), (x, 0, H - 0.04), "metal_light", bevel=0.008, group=B)
k.box("floor", (X1 - X0 - 0.06, 0.2, 0.015), (0.5 * (X0 + X1), 0, H - 0.055), "steel_edge", bevel=0.0, group=B)

# Panneaux solaires repliés le long du cadre, sous les longerons
for s in (-1, 1):
    k.box(f"solar_{s}", (0.3, 0.1, 0.012), (-0.18, s * 0.25, H - 0.03), "solar", bevel=0.003, group=B)
    k.box(f"solar_rib_{s}", (0.31, 0.015, 0.016), (-0.18, s * 0.2, H - 0.03), "steel_edge", bevel=0.0, group=B)

# Chargement : quatre conteneurs d'équipe, liserés dorés (Load)
for i, x in enumerate((-0.3, -0.04)):
    for s in (-1, 1):
        k.box(f"crate_{i}_{s}", (0.22, 0.13, 0.11), (x, s * 0.075, H + 0.02), "team", bevel=0.012, group="Load")
        k.box(f"crate_band_{i}_{s}", (0.03, 0.135, 0.115), (x, s * 0.075, H + 0.02), "gold_foil", bevel=0.004, group="Load")
k.pivot("Load", (-0.15, 0, H))
k.parent("Load", B)

# Bras sous le nez (Arm), pince à deux mâchoires (Jaw_l, Jaw_r)
AX, AZ = 0.3, H - 0.07
k.cyl("arm_hinge", 0.035, 0.1, (AX, 0, AZ), "metal_light", segments=8, bevel=0.0, rot=(90, 0, 0), group="Arm")
k.beam("arm", (AX, 0, AZ), (AX + 0.2, 0, AZ - 0.02), 0.045, "pearl", group="Arm")
k.box("arm_wrist", (0.05, 0.1, 0.05), (AX + 0.21, 0, AZ - 0.02), "metal_light", bevel=0.01, group="Arm")
k.pivot("Arm", (AX, 0, AZ))
k.parent("Arm", B)
JX = AX + 0.23
for s, g in ((1, "Jaw_l"), (-1, "Jaw_r")):
    k.box(f"jaw_{s}", (0.11, 0.025, 0.04), (JX + 0.055, s * 0.04, AZ - 0.02), "steel_edge", bevel=0.006, rot=(0, 0, -s * 15), group=g)
    k.box(f"jaw_tip_{s}", (0.03, 0.04, 0.04), (JX + 0.105, s * 0.025, AZ - 0.02), "gold_foil", bevel=0.006, group=g)
    k.pivot(g, (JX, s * 0.04, AZ - 0.02))
    k.parent(g, "Arm")

# Bloc moteur à l'arrière, deux tuyères (Engines), flammes (Thrust)
k.box("engine_block", (0.1, 0.26, 0.1), (X0 - 0.03, 0, H), "pearl", bevel=0.015, group=B)
for s in (-1, 1):
    k.cyl(f"engine_{s}", 0.05, 0.07, (X0 - 0.11, s * 0.08, H), "metal_light", segments=8, bevel=0.0, rot=(0, 90, 0), group=B)
    k.cyl(f"nozzle_{s}", 0.043, 0.04, (X0 - 0.16, s * 0.08, H), "team_glow", segments=8, bevel=0.0, rot=(0, 90, 0), group="Engines")
    k.cyl(f"thrust_{s}", 0.04, 0.2, (X0 - 0.18 - 0.1, s * 0.08, H), "flux", top=0.0, segments=6, bevel=0.0, rot=(0, -90, 0), group="Thrust")
k.pivot("Engines", (X0 - 0.15, 0, H))
k.parent("Engines", B)
k.pivot("Thrust", (X0 - 0.18, 0, H))
k.parent("Thrust", B)

k.pivot(B, (0, 0, H))
k.build()
