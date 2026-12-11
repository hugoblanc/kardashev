"""Équipement et clips du piquet de grève, communs à toutes les nations (art/models/striker_<nation>.py).

Point de départ posé par la base commune, cuit sans erreur mais jamais regardé en jeu : l'agent du piquet de grève
américain (première vague) en est le propriétaire et le met au point ; l'agent chinois (deuxième vague) ne touche que
son script de modèle. Le gréviste se tient près du brasero d'un bâtiment en grève (ModelDressing, clé « striker »).
Invariants du rôle (docs/design/personnages-nations.md) : une pancarte brandie au-dessus de la tête et levée en
cadence, la tenue d'ouvrier de la nation (on reconnaît le métier).
"""

import anim
from anim import Clip

CLIPS = {
    "idle": Clip("Idle_Loop", anim.protest, seconds=2.0),
    "walk": Clip("Walk_Loop", anim.protest),
    "run": Clip("Jog_Fwd_Loop", anim.protest),
    "death_once": "Death01",
}


def gear(k, board="paint_white", band="team"):
    """La pancarte : un manche dans les deux poings, le panneau au-dessus de la tête, un bandeau aux couleurs de l'équipe."""
    k.animations(CLIPS)
    with k.attach("hand_r") as s:
        k.beam("placard_pole", s.p(-0.04), s.p(0.36), 0.018, "wood_light")
        k.box("placard", s.size(0.15, 0.012, 0.2), s.p(0.37), board, bevel=0.0)
        k.box("placard_band", s.size(0.035, 0.016, 0.202), s.p(0.37), band, bevel=0.0)


def hide():
    return ()
