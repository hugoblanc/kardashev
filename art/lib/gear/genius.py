"""Équipement et clips du génie, communs à toutes les nations (art/models/genius_<nation>.py).

Point de départ posé par la base commune, cuit sans erreur mais jamais regardé en jeu : l'agent du génie américain
(première vague) en est le propriétaire et le met au point ; l'agent chinois (deuxième vague) ne touche que son script
de modèle. Le génie n'est pas une unité sur la carte : il vit dans la galerie et les portraits.
Invariants du rôle (docs/design/personnages-nations.md) : tenue civile, une tablette à la main, des gestes de parole
(talk) et de direction (point), jamais d'arme.
"""

import anim
from anim import Clip

CLIPS = {
    "idle": "Idle_FoldArms_Loop",
    "walk": "Walk_Loop",
    "run": "Jog_Fwd_Loop",
    "talk": "Idle_Talking_Loop",
    "point": Clip("Idle_Loop", anim.point, seconds=2.0),
    "death_once": "Death01",
}


def gear(k):
    """La tablette dans la main gauche, montrée quand il parle."""
    k.animations(CLIPS)
    with k.attach("hand_l", group="tool_tablet__talk") as s:
        k.box("tablet", s.size(0.01, 0.07, 0.095), s.p(0.0, 0.02, 0.0), "rubber", bevel=0.004)


def hide():
    return ("tool_",)
