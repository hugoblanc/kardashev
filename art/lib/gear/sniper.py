"""Équipement et clips du tireur d'élite, communs à toutes les nations (art/models/sniper_<nation>.py).

Point de départ posé par la base commune, cuit sans erreur mais jamais regardé en jeu : l'agent du tireur d'élite
américain (première vague) en est le propriétaire et le met au point ; l'agent chinois (deuxième vague) ne touche que
son script de modèle. Invariants du rôle (docs/design/personnages-nations.md) : fusil très long à grosse lunette, visée
à genou, tenue plus sobre que le fantassin.
"""

import anim
from anim import Clip


def clips(geom):
    port = anim.rifle_port(geom)
    return {
        "idle": Clip("Idle_Loop", port),
        "walk": Clip("Walk_Loop", port),
        "run": Clip("Jog_Fwd_Loop", port),
        "aim": Clip("Crouch_Idle_Loop", anim.rifle_aim(geom, kneel=True)),
        "fire": Clip("Crouch_Idle_Loop", anim.rifle_fire(geom, kneel=True), seconds=1.0),
        "reload": Clip("Idle_Loop", anim.rifle_reload(geom), seconds=1.6),
        "death_once": "Death01",
    }


def long_rifle(k, body="metal", furniture="rubber"):
    """Fusil de précision : long canon, grosse lunette, crosse pleine. Même contrat de géométrie que gear/infantry.py."""
    geom = {"rail": 0.045, "butt": -0.22, "fore": 0.17, "muzzle": 0.5}
    with k.attach("hand_r") as s:
        r = geom["rail"]
        k.beam("rifle_stock", s.p(r - 0.012, geom["butt"]), s.p(r - 0.004, -0.02), (0.05, 0.032), furniture)
        k.beam("rifle_body", s.p(r, -0.03), s.p(r, 0.14), (0.05, 0.034), body)
        k.beam("rifle_guard", s.p(r, 0.13), s.p(r, 0.28), (0.04, 0.034), furniture)
        k.beam("rifle_barrel", s.p(r, 0.27), s.p(r, geom["muzzle"]), 0.016, body)
        k.beam("rifle_scope", s.p(r + 0.04, -0.01), s.p(r + 0.04, 0.13), 0.032, body)
    return geom


def gear(k, rifle=long_rifle, **colours):
    geom = rifle(k, **colours)
    k.animations(clips(geom))
    k.aims("rifle", ["aim", "fire"], reach=geom["muzzle"])
    return geom


def hide():
    return ()
