"""Fantassin américain d'aujourd'hui, habillé du treillis « Swat » de Quaternius et de la tête de son ouvrier
(art/lib/outfit.py, CC0).

Brief : soldat de l'US Army en tenue de combat.
- Silhouette : gilet porte-plaques, genouillères, rangers ; casque de combat rond sur une tête rasée de près.
- Couvre-chef (fait maison) : casque recouvert de toile sable, couvre-casque aux couleurs de l'équipe sur le dessus.
- Tenue : treillis coyote (OCP), gilet aux couleurs de l'équipe, gants, genouillères et rangers coyote foncé.
- Palette : sable, coyote, couleur d'équipe, noir de l'arme.
- Accessoire (fait maison, art/lib/gear/infantry.py) : la carabine, posée là où les clips Mesh2Motion tiennent la leur.
"""

import os
import sys


sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from gear.infantry import carbine, gear_outfit, hide  # noqa: E402
from nations import USA  # noqa: E402
from outfit import Outfit  # noqa: E402

k = Outfit("infantry_usa", ["Swat_Body", "Swat_Legs", "Swat_Feet", "Worker_Head"])

# Matériau Quaternius -> palette. Le noir du Swat habille à la fois le gilet (couleur d'équipe), les gants, les
# genouillères et les rangers : la zone du corps les sépare. La tête est celle de l'ouvrier, sans casque de chantier
# ni moustache.
GEAR = {"chest": "team", "belly": "team", "neck": "team"}


def paint(mat, zone, p):
    if mat == "Swat_Black":
        return GEAR.get(zone, USA["uniform_dark"])
    if mat in ("Worker_Yellow", "Moustache"):
        return None
    return {"Swat": USA["uniform"], "Skin": "skin", "Eyebrows": "hair", "Eye": "hair"}[mat]


k.dress(paint)

# Casque de combat : coque qui descend sur les tempes et la nuque, couvre-casque aux couleurs de l'équipe.
c, w, h, d = k.head_box()
r = max(w, d) / 2
k.helmet("helmet", r * 1.35, (c.x - d * 0.05, c.y, c.z), USA["helmet"], height=r * 1.3, cover_from=0.5)

gear_outfit(k, rifle=carbine)
k.build(hide=hide())
