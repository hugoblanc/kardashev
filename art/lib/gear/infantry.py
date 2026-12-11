"""Équipement et clips du fantassin, communs à toutes les nations (art/models/infantry_<nation>.py).

Invariants du rôle (docs/design/personnages-nations.md) : casque rond de soldat, fusil tenu en travers de la poitrine,
gilet de protection aux couleurs de l'équipe, treillis de la nation. La nation choisit son fusil (carbine() ou
bullpup()), son casque, son treillis et ses poches ; les clips et la façon de tenir l'arme sont les mêmes pour toutes.

Le fusil est rigide dans la main droite (point d'accroche hand_r) : la poignée dans le poing, le canon le long du dos
de la main (axe b), le dessus de l'arme du côté du pouce (axe a). Les clips composés (anim.py) le portent en travers,
l'épaulent, le font reculer et le rechargent en plaçant la main gauche sous le garde-main, à geom["fore"] du poing.
"""

import anim
from anim import Clip


def clips(geom):
    """Clips du fantassin pour un fusil de géométrie geom (voir carbine())."""
    port = anim.rifle_port(geom)
    return {
        "idle": Clip("Idle_Loop", port),
        "walk": Clip("Walk_Loop", port),
        "run": Clip("Jog_Fwd_Loop", port),
        "aim": Clip("Idle_Loop", anim.rifle_aim(geom)),
        "fire": Clip("Idle_Loop", anim.rifle_fire(geom), seconds=1.0),
        "reload": Clip("Idle_Loop", anim.rifle_reload(geom), seconds=1.6),
        "death_once": "Death01",
    }


def carbine(k, body="metal", furniture="rubber"):
    """Carabine à crosse (M4 et ses cousines) : longue, chargeur droit devant la poignée, lunette.
    Rend la géométrie lue par les clips (unités du jeu, le long du canon depuis le poing)."""
    geom = {"rail": 0.045, "butt": -0.2, "fore": 0.15, "muzzle": 0.36}
    with k.attach("hand_r") as s:
        r = geom["rail"]
        k.beam("rifle_stock", s.p(r - 0.012, geom["butt"]), s.p(r - 0.004, -0.03), (0.048, 0.032), furniture)
        k.beam("rifle_body", s.p(r, -0.035), s.p(r, 0.12), (0.054, 0.034), body)
        k.beam("rifle_guard", s.p(r, 0.11), s.p(r, 0.24), (0.042, 0.036), furniture)
        k.beam("rifle_barrel", s.p(r, 0.23), s.p(r, geom["muzzle"]), 0.016, body)
        k.beam("rifle_mag", s.p(r - 0.02, 0.05), s.p(r - 0.085, 0.065), (0.036, 0.02), body)
        k.beam("rifle_scope", s.p(r + 0.035, 0.0), s.p(r + 0.035, 0.085), 0.024, furniture)
    return geom


def bullpup(k, body="metal", furniture="rubber"):
    """Fusil bullpup (QBZ-95 et ses cousins) : court, chargeur derrière la poignée, poignée de transport au-dessus.
    La crosse est plus loin derrière le poing, le garde-main plus court devant."""
    geom = {"rail": 0.05, "butt": -0.27, "fore": 0.1, "muzzle": 0.28}
    with k.attach("hand_r") as s:
        r = geom["rail"]
        k.beam("rifle_body", s.p(r - 0.006, geom["butt"]), s.p(r, 0.16), (0.06, 0.036), body)
        k.beam("rifle_barrel", s.p(r + 0.004, 0.15), s.p(r + 0.004, geom["muzzle"]), 0.016, body)
        k.beam("rifle_mag", s.p(r - 0.02, -0.11), s.p(r - 0.09, -0.12), (0.036, 0.02), furniture)
        k.beam("rifle_handle", s.p(r + 0.045, -0.06), s.p(r + 0.045, 0.08), (0.016, 0.02), body)
        for b in (-0.05, 0.07):  # montants entre la poignée de transport et le corps
            k.beam(f"rifle_post_{b}", s.p(r + 0.02, b), s.p(r + 0.045, b), (0.014, 0.018), body)
    return geom


# Les sections de beam() sont (largeur, épaisseur), la largeur restant horizontale au repos : pour une pièce le long du
# canon, c'est la hauteur de l'arme (axe a, vers l'avant au repos) puis son épaisseur.


def gear(k, rifle=carbine, **colours):
    """Le fusil choisi, les clips qui le tiennent, et le contrôle que le canon vise devant en joue et au tir."""
    geom = rifle(k, **colours)
    k.animations(clips(geom))
    k.aims("rifle", ["aim", "fire"], reach=geom["muzzle"])
    return geom


def hide():
    return ()
