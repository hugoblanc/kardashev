"""Équipement et clips de l'infirmier, communs à toutes les nations (art/models/medic_<nation>.py).

Point de départ posé par la base commune, cuit sans erreur mais jamais regardé en jeu : l'agent de l'infirmier
américain (première vague) en est le propriétaire et le met au point ; l'agent chinois (deuxième vague) ne touche que
son script de modèle. Invariants du rôle (docs/design/personnages-nations.md) : sac de soins à croix bien visible de
dessus, pas d'arme ; il se penche sur le blessé (clip heal, joué quand l'unité soigne).
"""

import anim
from anim import Clip

CLIPS = {
    "idle": "Idle_Loop",
    "walk": "Walk_Loop",
    "run": "Jog_Fwd_Loop",
    "heal": Clip("Idle_Loop", anim.heal, seconds=2.0),
    "death_once": "Death01",
}


def gear(k, bag="paint_white"):
    """Le sac de soins dans le dos (croix aux couleurs de l'équipe sur le rabat), le bandage montré pendant le soin."""
    k.animations(CLIPS)
    with k.attach("back") as s:
        k.box("med_bag", s.size(0.12, 0.06, 0.13), s.p(-0.01, 0.03), bag, bevel=0.014)
        k.box("med_cross_v", s.size(0.075, 0.004, 0.022), s.p(-0.01, 0.061), "team", bevel=0.0)
        k.box("med_cross_h", s.size(0.022, 0.004, 0.075), s.p(-0.01, 0.061), "team", bevel=0.0)
    with k.attach("hand_r", group="tool_bandage__heal") as s:
        k.cyl("bandage", 0.022, 0.035, s.p(0.0, 0.0, 0.02), "paint_white", segments=8, bevel=0.0)


def hide():
    return ("tool_",)
