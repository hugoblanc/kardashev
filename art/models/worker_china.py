"""Ouvrier chinois contemporain, squeletté (art/lib/humanoid.py ; fiche : docs/design/personnages-nations.md).

Brief : ouvrier d'un grand chantier chinois d'aujourd'hui, plus sec et plus droit que l'américain.
- Silhouette : élancée, avant-bras nus (manches retroussées au-dessus du coude), serviette blanche autour du cou.
- Couvre-chef : casque de chantier orange à visière avant et nervure centrale, sans bord tout autour :
  de haut, un ovale orange pointé vers l'avant (l'américain est un grand disque jaune).
- Tenue : veste de travail aux couleurs de l'équipe (tenue d'entreprise, très répandue sur les chantiers chinois),
  pantalon de travail anthracite, chaussures de toile kaki (les « jiefang » encore portées sur les chantiers).
- Palette : orange, couleur d'équipe, blanc de la serviette, anthracite, kaki.
- Accessoire distinctif : la serviette blanche autour du cou, dont les deux pans tombent sur la poitrine.
Pas de chapeau conique, pas de traits forcés : le visage est le même que celui de l'américain.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from gear.worker import gear, hide  # noqa: E402
from humanoid import Humanoid  # noqa: E402
from mathutils import Vector  # noqa: E402
from nations import CHINA  # noqa: E402

k = Humanoid("worker_china")
k.inflate({"chest": 0.026, "belly": 0.022, "upperarm": 0.02, "forearm": 0.004, "thigh": 0.016, "calf": 0.012, "foot": 0.016})

# Limites de tenue (mètres du mannequin) : manche retroussée juste au-dessus du coude, bas de la veste, ourlet du pantalon.
SLEEVE, WAIST, ANKLE = k.mark("elbow") - 0.035, k.mark("waist") - 0.06, k.mark("ankle")
k.cut_x(SLEEVE)
k.cut_z(WAIST, ANKLE)


def paint(zone, p):
    if zone in ("head", "neck", "hand"):
        return "skin"
    if zone in ("upperarm", "forearm"):
        return "team" if abs(p.x) < SLEEVE else "skin"
    if zone in ("chest", "belly", "hips") and p.z > WAIST:
        return "team"
    if zone == "foot" or (zone == "calf" and p.z < ANKLE):
        return CHINA["canvas"]
    return CHINA["trousers"]


k.outfit(paint)
k.face()

# Casque à visière : coque haute, nervure du front à la nuque, visière courte vers l'avant.
c, w, h, d = k.head_box()
r = w / 2
base = c.z + h * 0.2
k.dome("helmet", r * 1.12, (c.x, c.y, base), CHINA["hardhat"], segments=14, rings=4, height=r * 1.02, bone="Head")
k.cyl("helmet_rim", r * 1.16, 0.022, (c.x, c.y, base + 0.006), CHINA["hardhat"], segments=14, bevel=0.005, bone="Head")
k.box("visor", (r * 0.8, r * 1.55, 0.018), (c.x + r * 1.3, c.y, base + 0.004), CHINA["hardhat"], bevel=0.006,
      bone="Head", taper=(0.8, 0.85))
k.box("ridge", (r * 2.0, r * 0.34, r * 0.3), (c.x, c.y, base + r * 0.9), CHINA["hardhat"], bevel=0.01, bone="Head")

# Serviette blanche : un anneau autour du cou et deux pans sur la poitrine.
neck = k.joint("neck_01")
k.collar("towel", "paint_white", thick=0.018)
for side in (1, -1):
    chest = k.surface((neck.x + 0.3, neck.y + side * 0.034, neck.z - 0.055), (-1, 0, 0))
    k.box(f"towel_end_{side}", (0.014, 0.032, 0.07), chest + Vector((0.009, 0, 0)), "paint_white", bevel=0.005,
          bone="spine_03")

# Manches retroussées : un bourrelet de tissu au-dessus du coude, à la limite coupée.
for side in "lr":
    elbow = k.joint("lowerarm_" + side)
    sign = 1 if side == "l" else -1
    at = Vector((elbow.x, elbow.y - sign * 0.035 * k.armature.scale.x, elbow.z))
    k.cyl(f"cuff_{side}", 0.04, 0.032, at, "team", rot=(90, 0, 0), segments=8, bevel=0.006, bone="upperarm_" + side)

gear(k)
k.build(hide=hide())
