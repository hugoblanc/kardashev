"""Ouvrier chinois contemporain, squeletté (art/lib/humanoid.py, mannequin et animations Quaternius CC0).

Brief : ouvrier d'un grand chantier chinois d'aujourd'hui, plus élancé que l'américain.
- Silhouette : sec et droit, manches retroussées (avant-bras nus), serviette blanche autour du cou.
- Couvre-chef : casque de chantier orange à visière avant courte et nervure centrale, sans bord tout autour :
  vu de haut, un ovale orange pointé vers l'avant (l'américain est un grand disque jaune).
- Tenue : veste de travail aux couleurs de l'équipe (tenue d'entreprise, très répandue sur les chantiers chinois),
  pantalon de travail anthracite, chaussures de toile kaki (les « jiefang » encore portées sur les chantiers).
- Palette : orange du casque, couleur d'équipe, anthracite, blanc de la serviette, kaki des chaussures.
- Accessoire distinctif : la serviette blanche autour du cou, dont les deux pans tombent sur la poitrine.
Pas de chapeau conique, pas de traits forcés : le visage est le même que celui de l'américain.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from humanoid import Humanoid  # noqa: E402
from mathutils import Vector  # noqa: E402
from worker_gear import face, gear, paint_head  # noqa: E402

k = Humanoid("worker_china", head_scale=1.5)
k.inflate({"chest": 0.032, "belly": 0.028, "upperarm": 0.03, "forearm": 0.012, "thigh": 0.024, "calf": 0.02, "foot": 0.016})


def paint(zone, p):
    if zone in ("head", "neck"):
        return paint_head(zone, p)
    if zone in ("chest", "belly", "upperarm"):
        return "team"
    if zone in ("forearm", "hand"):
        return "skin"
    if zone == "foot":
        return "olive"
    return "suit"


k.outfit(paint)
face(k)

# Casque à visière : coque un peu haute, nervure du front à la nuque, visière courte vers l'avant.
lo, hi = k.extent("head")
c = (lo + hi) / 2
r = (hi.y - lo.y) / 2
base = hi.z - r * 0.62
k.dome("helmet", r * 1.1, (c.x, c.y, base), "safety_orange", segments=14, rings=4, height=r * 0.95, bone="Head")
k.cyl("helmet_rim", r * 1.14, 0.02, (c.x, c.y, base + 0.006), "safety_orange", segments=14, bevel=0.005, bone="Head")
k.box("visor", (r * 0.75, r * 1.5, 0.016), (c.x + r * 1.25, c.y, base + 0.006), "safety_orange", bevel=0.006,
      bone="Head", taper=(0.8, 0.85))
k.box("ridge", (r * 1.9, r * 0.32, 0.03), (c.x, c.y, base + r * 0.9), "safety_orange", bevel=0.01, bone="Head")

# Serviette blanche : un anneau autour du cou et deux pans sur la poitrine.
# L'anneau entoure la base du cou à fleur de peau et cache la limite entre la peau et la veste.
neck = k.joint("neck_01")
k.collar("towel", "paint_white", thick=0.015)
for side in (1, -1):
    chest = k.surface((neck.x + 0.3, neck.y + side * 0.032, neck.z - 0.05), (-1, 0, 0))
    k.box(f"towel_end_{side}", (0.012, 0.028, 0.06), chest + Vector((0.008, 0, 0)), "paint_white", bevel=0.005,
          bone="spine_03")

# Manches retroussées : un bourrelet de tissu au-dessus du coude.
for side in "lr":
    elbow = k.joint("lowerarm_" + side)
    k.cyl(f"cuff_{side}", 0.034, 0.03, elbow, "team", rot=(90, 0, 0), segments=8, bevel=0.006, bone="upperarm_" + side)

gear(k)
k.build(hide=("tool_", "cargo_"))
