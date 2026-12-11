"""Ouvrier américain contemporain, squeletté (art/lib/humanoid.py ; fiche : docs/design/personnages-nations.md).

Brief : ouvrier de chantier américain, carré et massif.
- Silhouette : épaules larges, buste épais, capuche de sweat qui fait une bosse dans le dos.
- Couvre-chef : casque jaune à bord intégral (« full brim ») : de haut, un grand disque jaune avec une nervure aux
  couleurs de l'équipe.
- Tenue : gilet haute visibilité aux couleurs de l'équipe avec deux bandes réfléchissantes, sur un sweat à capuche
  bicolore (épaules et haut des manches aux couleurs de l'équipe, avant-bras gris chiné) ; jean, ceinture et
  chaussures de sécurité en cuir brun.
- Palette : jaune, couleur d'équipe, argent réfléchissant, gris chiné, bleu jean, brun.
- Accessoire distinctif : la capuche grise dans le dos et la poche à outils sur la hanche droite.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from gear.worker import gear, hide  # noqa: E402
from humanoid import Humanoid  # noqa: E402
from nations import USA  # noqa: E402

k = Humanoid("worker_usa")
k.inflate({"chest": 0.045, "belly": 0.04, "upperarm": 0.022, "forearm": 0.018, "foot": 0.024, "thigh": 0.014, "calf": 0.01})

# Limites de tenue, en mètres du mannequin (voir Humanoid.mark) : coupées en lignes nettes avant de peindre.
SHOULDER, WAIST, ANKLE, CHEST = k.mark("shoulder") + 0.01, k.mark("waist") - 0.07, k.mark("ankle"), k.mark("chest")
STRIPES = ((CHEST - 0.105, CHEST - 0.07), (CHEST - 0.015, CHEST + 0.02))
k.cut_x(SHOULDER)
k.cut_z(WAIST, WAIST + 0.05, ANKLE, *(z for band in STRIPES for z in band))


def paint(zone, p):
    if zone in ("head", "neck"):
        return "skin"
    if zone == "hand":
        return USA["leather"]
    if zone == "foot" or (zone == "calf" and p.z < ANKLE):
        return USA["leather"]
    if zone in ("chest", "belly", "hips") and p.z > WAIST + 0.05:
        if abs(p.x) > SHOULDER:
            return "team"  # haut du sweat, hors du gilet : sans bandes
        return "reflective" if any(lo < p.z < hi for lo, hi in STRIPES) else "team"
    if zone == "upperarm":
        return "team"
    if zone == "forearm":
        return USA["hoodie"]
    if zone in ("hips", "belly") and p.z > WAIST:
        return USA["leather"]  # ceinture
    return USA["denim"]


k.outfit(paint)
k.face(moustache=True)
k.collar("hood_collar", USA["hoodie"], thick=0.015)

# Casque à bord intégral : coque haute à nervure, bord en pente douce qui fait tout le tour.
c, w, h, d = k.head_box()
r = w / 2
base = c.z + h * 0.2
k.dome("helmet", r * 1.12, (c.x, c.y, base), USA["hardhat"], segments=14, rings=4, height=r * 0.95, bone="Head")
k.cyl("brim", r * 1.62, 0.02, (c.x + r * 0.04, c.y, base - 0.004), USA["hardhat"], top=r * 1.12, segments=16,
      bevel=0.005, bone="Head")
k.box("ridge", (r * 1.9, r * 0.3, r * 0.3), (c.x, c.y, base + r * 0.82), "team", bevel=0.008, bone="Head")

# Capuche du sweat rabattue dans le dos, sous le casque.
with k.attach("back") as s:
    k.box("hood", s.size(0.075, 0.035, 0.12), s.p(0.07, 0.008), USA["hoodie"], bevel=0.014, taper=(1.0, 0.75))

# Poche à outils en cuir sur la hanche droite.
with k.attach("hip_r") as s:
    k.box("pouch", s.size(0.075, 0.04, 0.075), s.p(0.04, 0.01, 0.01), USA["leather"], bevel=0.01)

gear(k)
k.build(hide=hide())
