"""Navette de retour : construite à la Forge stellaire, payée en Flux, elle ramène une présence vers l'orbite terrestre.

Trait distinctif vu de dessus : une navette ailée trapue, aile delta en métal anodisé à bords d'équipe, dos d'équipe
sur un ventre en céramique claire, dérive verticale et trois tuyères lumineuses. Style de l'âge 3 : elle vient du
système solaire. Vue surtout en icône dans la file de la Forge stellaire.
Axes : l'unité regarde vers +X, Z vers le haut.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit  # noqa: E402

k = Kit("return_shuttle")
H = 0.35

# Fuselage : ventre en céramique, dos d'équipe, verrière
body = [(0.42, 0.0), (0.3, 0.08), (0.0, 0.11), (-0.3, 0.11), (-0.34, 0.08), (-0.34, -0.08), (-0.3, -0.11), (0.0, -0.11), (0.3, -0.08)]
k.extrude("belly", body, 0.1, (0, 0, H), "ceramic", bevel=0.015, rot=(90, 0, 0))
k.extrude("back", [(x * 0.92, y * 0.8) for x, y in body], 0.05, (0, 0, H + 0.07), "team", bevel=0.015, rot=(90, 0, 0))
k.box("canopy", (0.12, 0.1, 0.05), (0.26, 0, H + 0.1), "glass", bevel=0.015, taper=(0.7, 0.8))

# Aile delta anodisée, bords d'équipe
for s in (-1, 1):
    wing = [(0.12, 0.08), (-0.3, 0.38), (-0.36, 0.38), (-0.34, 0.08)]
    k.extrude(f"wing_{s}", [(x, y * s) for x, y in wing], 0.03, (0, 0, H - 0.02), "anodized", bevel=0.008, rot=(90, 0, 0))
    k.box(f"wing_tip_{s}", (0.12, 0.04, 0.04), (-0.32, s * 0.37, H - 0.01), "team", bevel=0.008)
    k.beam(f"wing_edge_{s}", (0.08, s * 0.12, H), (-0.27, s * 0.35, H), 0.035, "team", bevel=0.006)

# Dérive verticale et tuyères
k.extrude("fin", [(-0.12, 0.0), (-0.3, 0.2), (-0.36, 0.2), (-0.34, 0.0)], 0.03, (0, 0, H + 0.09), "anodized", bevel=0.006)
for i, y in enumerate((-0.06, 0.0, 0.06)):
    k.cyl(f"engine_{i}", 0.035, 0.08, (-0.37, y, H + 0.03), "anodized", segments=8, bevel=0.0, rot=(0, 90, 0))
    k.cyl(f"nozzle_{i}", 0.03, 0.03, (-0.42, y, H + 0.03), "team_glow", segments=8, bevel=0.0, rot=(0, 90, 0))

k.build()
