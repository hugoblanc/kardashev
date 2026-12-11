"""Fantassin chinois d'aujourd'hui, squeletté (art/lib/humanoid.py ; fiche : docs/design/personnages-nations.md).

Brief : soldat de l'Armée populaire de libération en tenue de combat, plus léger et plus droit que l'américain.
- Silhouette : buste moins large (gilet de combat à poches, pas de plaques), petit sac à dos, fusil court.
- Couvre-chef : casque vert à rebord évasé tout autour (on le reconnaît à son bord qui déborde de la coque).
- Tenue : treillis vert (type 19, ramené à un vert uni), gilet de combat aux couleurs de l'équipe avec quatre poches,
  rangers noires.
- Palette : vert, vert sombre, couleur d'équipe, noir.
- Accessoire distinctif : le fusil bullpup court (chargeur derrière la poignée) et le sac à dos ; de loin, un dôme vert
  à rebord et une bosse dans le dos (l'américain : un dôme sable sans rebord et une carabine longue).
Pas de traits forcés : le visage est le même que celui de l'américain.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from gear.infantry import bullpup, gear, hide  # noqa: E402
from humanoid import Humanoid  # noqa: E402
from nations import CHINA  # noqa: E402

k = Humanoid("infantry_china")
k.inflate({"chest": 0.04, "belly": 0.035, "upperarm": 0.016, "forearm": 0.01, "thigh": 0.016, "calf": 0.01, "foot": 0.016})

# Limites de tenue (mètres du mannequin) : gilet jusqu'à l'épaule et à la ceinture, rangers jusqu'à mi-mollet.
SHOULDER, WAIST, BOOT = k.mark("shoulder") - 0.02, k.mark("waist") - 0.04, k.mark("ankle") + 0.06
# Brassard aux couleurs de l'équipe en haut du bras : de loin, la couleur se lit aussi de côté et de dessus.
BAND = (SHOULDER + 0.03, SHOULDER + 0.08)
k.cut_x(SHOULDER, *BAND)
k.cut_z(WAIST, BOOT)


def paint(zone, p):
    if zone in ("head", "neck"):
        return "skin"
    if zone == "hand":
        return CHINA["uniform_dark"]
    if zone == "foot" or (zone == "calf" and p.z < BOOT):
        return "rubber"
    if zone == "upperarm" and BAND[0] < abs(p.x) < BAND[1]:
        return "team"
    if zone in ("chest", "belly", "hips") and p.z > WAIST and abs(p.x) < SHOULDER:
        return "team"
    return CHINA["uniform"]


k.outfit(paint)
k.face(helmet=True)
k.collar("collar", CHINA["uniform"], thick=0.016)

# Casque à rebord : coque ronde, et un bord qui déborde tout autour, plus large sur la nuque.
c, w, h, d = k.head_box()
r = w / 2
base = c.z + h * 0.12
k.dome("helmet", r * 1.28, (c.x - r * 0.04, c.y, base), CHINA["helmet"], segments=14, rings=4, height=r * 1.2, bone="Head")
k.cyl("helmet_brim", r * 1.6, 0.02, (c.x - r * 0.08, c.y, base - 0.002), CHINA["helmet"], top=r * 1.3, segments=16,
      bevel=0.005, bone="Head")
k.cyl("helmet_band", r * 1.27, 0.026, (c.x - r * 0.04, c.y, base + r * 0.4), "team", top=r * 1.16, segments=14, bevel=0.0,
      bone="Head")

# Quatre poches sur le devant du gilet, un sac à dos.
with k.attach("chest") as s:
    for i in (-1.5, -0.5, 0.5, 1.5):
        k.box(f"pouch_{i}", s.size(0.05, 0.026, 0.034), s.p(-0.075, 0.011, i * 0.037), CHINA["uniform_dark"], bevel=0.006)
with k.attach("back") as s:
    k.box("pack", s.size(0.15, 0.06, 0.13), s.p(-0.03, 0.028, 0.0), CHINA["uniform"], bevel=0.016, taper=(0.9, 0.9))
    k.box("pack_lid", s.size(0.035, 0.066, 0.135), s.p(0.035, 0.03, 0.0), CHINA["uniform_dark"], bevel=0.01)

gear(k, rifle=bullpup)
k.build(hide=hide())
