"""Fantassin américain d'aujourd'hui, squeletté (art/lib/humanoid.py ; fiche : docs/design/personnages-nations.md).

Brief : soldat de l'US Army en tenue de combat, massif et chargé.
- Silhouette : buste carré élargi par le gilet porte-plaques, casque rond qui descend sur les oreilles, longue carabine.
- Couvre-chef : casque de combat recouvert de toile sable, support de jumelles de vision nocturne sur le front.
- Tenue : treillis coyote (OCP) aux manches et aux jambes, gilet porte-plaques aux couleurs de l'équipe chargé de
  trois porte-chargeurs, gants et rangers sable foncé.
- Palette : sable, coyote, couleur d'équipe, noir de l'arme.
- Accessoire distinctif : la carabine longue à lunette et le support du casque ; de loin, un dôme sable sur un pavé
  aux couleurs de l'équipe (le chinois : un dôme vert à rebord et un fusil court).
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from gear.infantry import carbine, gear, hide  # noqa: E402
from humanoid import Humanoid  # noqa: E402
from nations import USA  # noqa: E402

k = Humanoid("infantry_usa")
k.inflate({"chest": 0.06, "belly": 0.05, "upperarm": 0.02, "forearm": 0.014, "thigh": 0.018, "calf": 0.012, "foot": 0.02})

# Limites de tenue (mètres du mannequin) : le gilet s'arrête à l'épaule et au-dessus de la ceinture, les rangers à la cheville.
SHOULDER, WAIST, BOOT = k.mark("shoulder") - 0.01, k.mark("waist") - 0.05, k.mark("ankle") + 0.04
# Brassard aux couleurs de l'équipe en haut du bras : de loin, la couleur se lit aussi de côté et de dessus.
BAND = (SHOULDER + 0.03, SHOULDER + 0.08)
k.cut_x(SHOULDER, *BAND)
k.cut_z(WAIST, BOOT)


def paint(zone, p):
    if zone in ("head", "neck"):
        return "skin"
    if zone == "hand":
        return USA["uniform_dark"]
    if zone == "foot" or (zone == "calf" and p.z < BOOT):
        return USA["uniform_dark"]
    if zone == "upperarm" and BAND[0] < abs(p.x) < BAND[1]:
        return "team"
    if zone in ("chest", "belly", "hips") and p.z > WAIST and abs(p.x) < SHOULDER:
        return "team"
    return USA["uniform"]


k.outfit(paint)
k.face(helmet=True)
k.collar("collar", USA["uniform"], thick=0.016)

# Casque de combat : coque qui descend bas sur la nuque et les tempes, support de jumelles sur le front.
c, w, h, d = k.head_box()
r = w / 2
base = c.z + h * 0.1
k.dome("helmet", r * 1.32, (c.x - r * 0.06, c.y, base), USA["helmet"], segments=14, rings=4, height=r * 1.3, bone="Head")
k.cyl("helmet_edge", r * 1.34, 0.03, (c.x - r * 0.06, c.y, base + 0.008), USA["helmet"], segments=14, bevel=0.006, bone="Head")
k.cyl("helmet_band", r * 1.33, 0.026, (c.x - r * 0.06, c.y, base + r * 0.42), "team", top=r * 1.22, segments=14, bevel=0.0,
      bone="Head")
k.box("nvg_mount", (0.022, 0.05, 0.04), (c.x + r * 1.22, c.y, base + r * 0.7), "rubber", bevel=0.006, bone="Head")

# Trois porte-chargeurs sur le devant du gilet, une radio dans le dos.
with k.attach("chest") as s:
    for i in (-1, 0, 1):
        k.box(f"mag_pouch_{i}", s.size(0.06, 0.028, 0.04), s.p(-0.07, 0.012, i * 0.045), USA["uniform_dark"], bevel=0.006)
with k.attach("back") as s:
    k.box("radio", s.size(0.1, 0.04, 0.08), s.p(-0.02, 0.016, 0.0), USA["uniform_dark"], bevel=0.01)

gear(k, rifle=carbine)
k.build(hide=hide())
