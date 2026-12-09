#!/usr/bin/env python3
"""Crops and annotates real captures of the game into the pictures of the "Comment jouer" guide (game/assets/guide/).

The captures come from the game's own modes, all at 1600x900:
  SELFTEST  --selftest DIR/st.png            (st-*.png: HUD, government, age 2, Petal...)
  AUTO      --autoplay ... --screenshot       (eco.png at 7 min, fight.png)
  SHOTS     --guideshots DIR                  (orbite-carte.png, orbite-l1.png, orbite-dock.png)
  GALLERY   --gallery KEY --screenshot DIR/KEY.png for every model
See game/tools/guide_captures.sh, which takes them all and runs this script.

Usage: guide_images.py SELFTEST AUTO SHOTS GALLERY OUT
       guide_images.py --age3 SELFTEST GALLERY OUT     (only the solar system's pictures)
"""
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageChops

ACCENT = (79, 209, 255)
WARN = (255, 107, 92)
GOLD = (255, 214, 77)
INK = (10, 16, 24)
FONT = "/System/Library/Fonts/HelveticaNeue.ttc"


def font(size):
    try:
        return ImageFont.truetype(FONT, size, index=1)  # Helvetica Neue Bold
    except OSError:
        return ImageFont.load_default()


class Pic:
    """One guide picture: a crop of a capture, scaled, then annotated in the scaled coordinates of the crop."""

    def __init__(self, src, box=None, scale=1.0):
        im = Image.open(src).convert("RGB")
        self.box = box or (0, 0, im.width, im.height)
        im = im.crop(self.box)
        self.scale = scale
        if scale != 1.0:
            im = im.resize((round(im.width * scale), round(im.height * scale)), Image.LANCZOS)
        self.im = im.convert("RGBA")
        self.layer = Image.new("RGBA", self.im.size, (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.layer)

    def p(self, x, y):
        """A point of the 1600x900 capture, in the picture."""
        return ((x - self.box[0]) * self.scale, (y - self.box[1]) * self.scale)

    def circle(self, x, y, r, color=ACCENT):
        cx, cy = self.p(x, y)
        r *= self.scale
        self.d.ellipse((cx - r, cy - r, cx + r, cy + r), outline=(0, 0, 0, 140), width=9)
        self.d.ellipse((cx - r, cy - r, cx + r, cy + r), outline=color + (255,), width=5)
        return self

    def rect(self, x0, y0, x1, y1, color=ACCENT):
        a, b = self.p(x0, y0), self.p(x1, y1)
        self.d.rounded_rectangle((a, b), radius=8, outline=(0, 0, 0, 140), width=9)
        self.d.rounded_rectangle((a, b), radius=8, outline=color + (255,), width=5)
        return self

    def arrow(self, x0, y0, x1, y1, color=ACCENT):
        a, b = self.p(x0, y0), self.p(x1, y1)
        self.d.line((a, b), fill=(0, 0, 0, 140), width=10)
        self.d.line((a, b), fill=color + (255,), width=6)
        dx, dy = b[0] - a[0], b[1] - a[1]
        n = max((dx * dx + dy * dy) ** 0.5, 1)
        ux, uy = dx / n, dy / n
        head = [b, (b[0] - 22 * ux + 13 * uy, b[1] - 22 * uy - 13 * ux), (b[0] - 22 * ux - 13 * uy, b[1] - 22 * uy + 13 * ux)]
        self.d.polygon(head, fill=color + (255,))
        return self

    def label(self, x, y, text, color=ACCENT, size=26, anchor="mm"):
        """A caption on a dark pill, centred on (x, y) of the capture unless anchor says otherwise."""
        f = font(size)
        px, py = self.p(x, y)
        l, t, r, b = self.d.textbbox((px, py), text, font=f, anchor=anchor)
        self.d.rounded_rectangle((l - 12, t - 8, r + 12, b + 8), radius=10, fill=INK + (225,), outline=color + (255,), width=2)
        self.d.text((px, py), text, font=f, fill=(255, 255, 255, 255), anchor=anchor)
        return self

    def save(self, out):
        im = Image.alpha_composite(self.im, self.layer).convert("RGB")
        frame = ImageDraw.Draw(im)
        frame.rectangle((0, 0, im.width - 1, im.height - 1), outline=(79, 209, 255), width=2)
        # Shown at most ~850 px wide on a page and ~380 px on a card: past that, only weight.
        cap = 640 if out.name.startswith(("gagner-", "but-", "lex-")) else 1280
        if im.width > cap:
            im = im.resize((cap, round(im.height * cap / im.width)), Image.LANCZOS)
        # 256 dithered colours: a third of the weight, no visible loss on the flat-shaded captures.
        im = im.quantize(colors=256, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.FLOYDSTEINBERG)
        im.save(out, optimize=True)
        print(f"{out.name}: {im.width}x{im.height}")


def model(gallery, key, out, size=(320, 240)):
    """The blue model of a --gallery sheet, cut from its 3/4 close-up cell around what differs from the ground."""
    im = Image.open(gallery / f"{key}.png").convert("RGB").crop((1072, 72, 1334, 462))
    ground = Image.new("RGB", im.size, im.getpixel((6, im.height - 6)))
    diff = ImageChops.difference(im, ground).convert("L").point(lambda v: 255 if v > 38 else 0)
    l, t, r, b = diff.getbbox() or (0, 0, im.width, im.height)
    cx, cy = (l + r) / 2, (t + b) / 2
    w = max(r - l, (b - t) * size[0] / size[1]) * 1.25
    h = w * size[1] / size[0]
    box = (max(0, cx - w / 2), max(0, cy - h / 2), min(im.width, cx + w / 2), min(im.height, cy + h / 2))
    tile = im.crop(tuple(round(v) for v in box)).resize(size, Image.LANCZOS)
    ImageDraw.Draw(tile).rectangle((0, 0, size[0] - 1, size[1] - 1), outline=(79, 209, 255), width=2)
    tile.save(out, optimize=True)
    print(f"{out.name}: {size[0]}x{size[1]}")


def main(st, auto, shots, gallery, out):
    out.mkdir(parents=True, exist_ok=True)
    S = lambda name: st / f"st-{name}.png"

    # Comment gagner ------------------------------------------------------------------------------------------
    Pic(S("compte-a-rebours"), (380, 56, 1240, 556)).circle(800, 367, 145, GOLD).rect(436, 120, 1164, 170) \
        .label(800, 548, "Centre spatial : à défendre 3 minutes", GOLD, anchor="md").save(out / "gagner-projet.png")
    Pic(S("age2-petale-decompte"), (380, 50, 1240, 550)).circle(800, 390, 110, GOLD).rect(436, 60, 1164, 138) \
        .label(800, 542, "Premier Pétale : 4 minutes sur pied", GOLD, anchor="md").save(out / "gagner-petale.png")
    Pic(S("age2-terre-perdue"), (0, 110, 1000, 690)).rect(8, 145, 173, 189, WARN) \
        .label(500, 680, "Chaque carte perdue détruit tout ce qu'on y avait", WARN, anchor="md").save(out / "gagner-conquete.png")
    Pic(auto / "eco.png", (1300, 6, 1600, 62), 2.4).rect(1488, 14, 1594, 46, WARN).save(out / "gagner-abandon.png")
    Pic(S("age2-petale-decompte")).circle(800, 390, 110, GOLD).rect(436, 60, 1164, 138, GOLD) \
        .label(800, 180, "Le décompte, vu de tous les joueurs", GOLD).label(800, 540, "Votre Pétale, sur L1").save(out / "petale.png")
    Pic(S("age2-orbite-perdue")).rect(8, 190, 173, 231, WARN).rect(496, 624, 1460, 659, WARN) \
        .label(190, 210, "Orbite perdue : la partie continue sur Terre", WARN, anchor="lm").save(out / "conquete-cartes.png")

    # Âge 1 -------------------------------------------------------------------------------------------------
    Pic(auto / "eco.png").rect(340, 4, 1262, 50).label(800, 92, "Stocks, énergie, population, cohésion, climat").save(out / "ressources.png")
    Pic(S("ouvriers")).circle(533, 420, 90).rect(1150, 678, 1586, 806) \
        .label(1368, 664, "Ouvriers choisis : leurs bâtiments", anchor="md").save(out / "batiments.png")
    Pic(auto / "fight.png").label(800, 640, "Les unités se battent seules à portée ; clic droit : attaquer").save(out / "armee.png")
    Pic(S("gouvernement"), (840, 100, 1320, 340), 2.0).save(out / "genies.png")
    Pic(S("gouvernement"), (276, 236, 846, 510), 1.6).save(out / "ethique.png")
    Pic(S("projet-planetaire")).circle(800, 353, 140).rect(506, 720, 1324, 894) \
        .label(915, 700, "Survol du bouton : ce qui manque encore", anchor="md").save(out / "projet.png")

    # Âge 2 -------------------------------------------------------------------------------------------------
    Pic(shots / "orbite-carte.png").label(533, 453, "La Terre").label(1311, 330, "La Lune", anchor="md") \
        .rect(1048, 335, 1112, 472, GOLD).label(1080, 515, "L1 : les Pétales", GOLD) \
        .circle(551, 240, 28).label(600, 196, "Votre Dock", anchor="lm").circle(496, 588, 28, WARN).label(470, 650, "Dock adverse", WARN) \
        .label(130, 740, "Orbites basse, moyenne et géostationnaire", anchor="lm") \
        .save(out / "orbite.png")
    Pic(S("age2-alerte")).rect(8, 145, 173, 231).label(195, 188, "Onglets de carte : clic ou F6", anchor="lm") \
        .rect(586, 624, 1014, 659, WARN).label(800, 590, "Alerte sur l'autre carte : clic pour y aller", WARN, anchor="md").save(out / "onglets.png")
    Pic(shots / "orbite-dock.png").circle(800, 387, 110).label(940, 387, "Dock orbital", anchor="lm") \
        .circle(653, 684, 55).label(730, 684, "Cargo", anchor="lm").save(out / "dock.png")
    Pic(S("orbite-debris")).circle(800, 440, 130, WARN).label(800, 610, "Champ de débris", WARN).rect(8, 856, 120, 884, WARN) \
        .save(out / "debris.png")
    Pic(S("petale-chantier"), (380, 140, 1240, 640)).circle(787, 387, 110, GOLD) \
        .label(787, 560, "Les Cargos bâtissent le Pétale sur L1", GOLD).save(out / "petale-chantier.png")
    Pic(S("age2-orbite-perdue")).circle(800, 333, 175).rect(664, 592, 1290, 624) \
        .label(800, 128, "Capsule arrivée : un chantier et trois ouvriers").save(out / "retour.png")

    # Contrôles ---------------------------------------------------------------------------------------------
    Pic(S("file-ordres")).circle(630, 425, 150).label(630, 250, "Maj + clic droit : une file d'ordres", anchor="md").save(out / "selection.png")
    Pic(S("chantiers")).rect(714, 556, 886, 660).label(800, 540, "Ctrl + 1 : groupe 1 ; 1 : le rappeler", anchor="md").save(out / "groupes.png")
    Pic(S("grille"), (1140, 660, 1590, 900), 2.0).save(out / "grille.png")
    Pic(S("aide"), (250, 140, 1350, 600)).save(out / "raccourcis.png")

    # Lexique -----------------------------------------------------------------------------------------------
    for key, name in [("first_petal", "lex-petale"), ("orbital_dock", "lex-dock"), ("cargo", "lex-cargo"), ("launch_pad", "lex-pas-de-tir"),
                      ("station_module", "lex-module"), ("return_capsule", "lex-capsule"), ("constellation", "lex-constellation"),
                      ("genius", "lex-genie"), ("asteroid", "lex-materiaux-avances"), ("regolith", "lex-helium3"),
                      ("infantry", "unit-infantry"), ("tank", "unit-tank"), ("drone", "unit-drone"), ("artillery", "unit-artillery"),
                      ("sniper", "unit-sniper"), ("recon", "unit-recon"), ("antiair", "unit-antiair"),
                      ("fighter", "unit-fighter"), ("frigate", "unit-frigate"), ("torpedo", "unit-torpedo"), ("defense_platform", "unit-defense_platform")]:
        model(gallery, key, out / f"{name}.png")
    Pic(shots / "orbite-l1.png", (560, 140, 1040, 500)).label(800, 470, "L1", GOLD).save(out / "lex-l1.png")
    Pic(S("orbite-debris"), (600, 290, 1000, 590)).save(out / "lex-debris.png")
    Pic(S("gouvernement"), (286, 100, 846, 220)).save(out / "lex-cohesion.png")
    Pic(auto / "eco.png", (900, 22, 1262, 52), 1.6).save(out / "lex-climat.png")
    Pic(S("gouvernement"), (286, 252, 846, 500)).save(out / "lex-ethique.png")
    Pic(S("age2-orbite-perdue"), (600, 190, 1000, 490)).save(out / "lex-bouclier.png")
    Pic(auto / "eco.png", (720, 22, 900, 52), 2.0).save(out / "lex-kardashev.png")
    Pic(S("compte-a-rebours"), (0, 0, 800, 450)).save(out / "but-terre.png")
    Pic(shots / "orbite-carte.png", (200, 60, 1500, 820)).save(out / "but-orbite.png")
    age3(st, gallery, out)


def age3(st, gallery, out):
    """The pictures of the solar system (lot 10 of plan-technique-age3.md), from the age 3 captures of the selftest."""
    S = lambda name: st / f"st-{name}.png"
    whole = S("age3-rendu-systeme-entier")
    Pic(whole, (300, 90, 1300, 650)).save(out / "but-systeme.png")
    Pic(whole).circle(801, 200, 34).label(860, 190, "Votre Forge", anchor="lm") \
        .rect(758, 230, 842, 290).label(740, 255, "Vos emplacements de Segment", anchor="rm") \
        .circle(928, 322, 24, GOLD).label(800, 475, "L'anneau de captage, autour du Soleil", GOLD) \
        .label(1225, 395, "Géantes : Hélium-3", anchor="mt").label(500, 605, "Ceinture et planètes : matériaux avancés", anchor="mt") \
        .save(out / "systeme.png")
    Pic(S("age3-client-systeme")).circle(782, 190, 70).label(870, 190, "Forge stellaire et Essaims", anchor="lm") \
        .rect(655, 285, 865, 465, GOLD).label(880, 380, "Vos emplacements de Segment", GOLD, anchor="lm").save(out / "forge.png")
    ready = S("age3-faisceau-a-batir")
    Pic(ready).rect(540, 28, 700, 52, GOLD).label(720, 120, "Soleil capté : votre part du Soleil", GOLD, anchor="lm") \
        .circle(762, 370, 125).save(out / "segments.png")
    decompte = S("age3-faisceau-decompte")
    Pic(decompte).rect(440, 86, 1160, 134, GOLD).circle(800, 395, 75, GOLD) \
        .label(800, 520, "Le décompte, vu de tous les joueurs", GOLD).save(out / "faisceau.png")
    Pic(decompte, (380, 60, 1240, 560)).circle(800, 395, 75, GOLD).rect(440, 86, 1160, 134, GOLD) \
        .label(800, 552, "Grand Faisceau : le décompte, vu de tous", GOLD, anchor="md").save(out / "gagner-faisceau.png")
    Pic(S("age3-faisceau-chantier")).circle(800, 395, 75, GOLD).rect(1258, 88, 1588, 175) \
        .label(800, 520, "Vos Essaims le bâtissent sur votre emplacement", GOLD).save(out / "faisceau-chantier.png")
    alone = S("age3-client-systeme-seul")
    Pic(alone).rect(8, 145, 173, 231, WARN).rect(1258, 88, 1588, 195) \
        .label(195, 188, "Terre et orbite perdues : la partie continue", WARN, anchor="lm").save(out / "retour3.png")
    Pic(ready, (540, 28, 700, 52), 2.4).save(out / "lex-soleil.png")
    Pic(whole, (640, 220, 960, 460)).save(out / "lex-anneau.png")
    Pic(S("age3-client-systeme-perdu"), (1258, 88, 1588, 215), 1.4).save(out / "lex-graine.png")
    Pic(alone, (1258, 88, 1588, 195), 1.4).save(out / "lex-navette.png")
    for key, name in [("corvette", "unit-corvette"), ("drone_swarm", "unit-drone_swarm"), ("stellar_frigate", "unit-stellar_frigate"),
                      ("solar_sail", "unit-solar_sail"), ("tug", "unit-tug"), ("beam_lance", "unit-beam_lance"),
                      ("stellar_forge", "lex-forge"), ("construction_swarm", "lex-essaim"), ("swarm_segment", "lex-segment"),
                      ("beam_lance", "lex-lance"), ("great_beam", "lex-faisceau")]:
        model(gallery, key, out / f"{name}.png")


if __name__ == "__main__":
    if len(sys.argv) == 5 and sys.argv[1] == "--age3":
        age3(*(Path(a) for a in sys.argv[2:]))
    elif len(sys.argv) == 6:
        main(*(Path(a) for a in sys.argv[1:]))
    else:
        sys.exit(__doc__)
