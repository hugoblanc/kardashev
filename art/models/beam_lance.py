"""Lance-faisceau (2x2) : la tourelle de défense du système, longue portée, un tir coûte du Flux.

Trait distinctif : un long canon optique cerclé de trois bagues dorées et terminé par une lentille qui luit, sur une
tourelle qui pivote (groupe Turret) au sommet d'un fût en céramique. Le tir allume l'éclair de bouche (Flash) ;
les condensateurs d'équipe à la culasse se rechargent ensuite (BeamLanceModel.cs).
Axes : +X à droite de l'écran (le canon regarde par défaut vers la droite), +Y vers le fond, Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("beam_lance")

# Socle hexagonal, bandeau d'équipe, fût en céramique
k.cyl("pad", 0.82, 0.3, (0, 0, 0.15), "anodized", top=0.88, segments=6, bevel=0.02, rot=(0, 0, 30))
k.cyl("pad_band", 0.9, 0.08, (0, 0, 0.32), "team", segments=6, bevel=0.012, rot=(0, 0, 30))
k.cyl("pad_top", 0.84, 0.05, (0, 0, 0.385), "ceramic", segments=6, bevel=0.01, rot=(0, 0, 30))
k.cyl("column", 0.36, 0.75, (0, 0, 0.78), "ceramic", top=0.26, segments=8, bevel=0.015)
k.torus("column_ring", 0.3, 0.04, (0, 0, 1.0), "team_glow", segments=12, sides=4)
k.cyl("bearing", 0.32, 0.12, (0, 0, 1.2), "anodized", segments=12, bevel=0.01)

# Tourelle : carter en céramique au toit d'équipe, condensateurs à la culasse, canon optique vers +X
TZ = 1.42
k.box("housing", (0.62, 0.5, 0.34), (-0.05, 0, TZ), "ceramic", bevel=0.03, group="Turret")
k.box("housing_roof", (0.56, 0.46, 0.06), (-0.07, 0, TZ + 0.19), "team", bevel=0.015, group="Turret")
for s in (-1, 1):
    k.cyl(f"capacitor_{s}", 0.1, 0.36, (-0.25, s * 0.3, TZ), "anodized", segments=8, bevel=0.0, rot=(0, 90, 0), group="Turret")
    k.torus(f"capacitor_glow_{s}", 0.1, 0.025, (-0.18, s * 0.3, TZ), "team_glow", segments=10, sides=4, rot=(0, 90, 0),
            group="Turret")
k.cyl("barrel", 0.09, 1.05, (0.75, 0, TZ + 0.02), "anodized", top=0.07, segments=8, bevel=0.0, rot=(0, 90, 0), group="Turret")
for i, x in enumerate((0.45, 0.78, 1.08)):
    k.torus(f"focus_ring_{i}", 0.13 - i * 0.012, 0.03, (x, 0, TZ + 0.02), "gold_foil", segments=12, sides=4, rot=(0, 90, 0),
            group="Turret")
k.sphere("lens", 0.1, (1.3, 0, TZ + 0.02), "flux", segments=10, rings=5, group="Turret")
k.pivot("Turret", (0, 0, TZ))

# Éclair de tir, caché hors du tir
FX = 1.5
k.cyl("flash_core", 0.09, 0.4, (FX + 0.12, 0, TZ + 0.02), "flux", top=0.0, segments=6, bevel=0.0, rot=(0, 90, 0), group="Flash")
k.sphere("flash_ball", 0.12, (FX - 0.05, 0, TZ + 0.02), "flux", segments=8, rings=4, group="Flash")
k.pivot("Flash", (FX, 0, TZ + 0.02))
k.parent("Flash", "Turret")

# Amélioration neutre (les deux améliorations du Lance-faisceau sont neutres) : optique adaptative, un petit miroir
# déformable sur le toit de la tourelle.
k.cyl("upg_n_mount", 0.04, 0.14, (-0.15, 0, TZ + 0.28), "steel_edge", segments=6, bevel=0.0, group="upg_neutral")
k.cyl("upg_n_mirror", 0.17, 0.04, (-0.15, 0, TZ + 0.37), "mirror", segments=6, bevel=0.006, rot=(0, -30, 0), group="upg_neutral")
k.pivot("upg_neutral", (0, 0, TZ))
k.parent("upg_neutral", "Turret")

k.build(hide=("upg_", "Flash"))
