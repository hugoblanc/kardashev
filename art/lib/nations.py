"""Couleurs propres à chaque nation, partagées par tous ses personnages (docs/design/personnages-nations.md).

Lu par les scripts art/models/<rôle>_<nation>.py ; un agent de personnage n'y touche pas : une couleur qui ne sert
qu'à son personnage se déclare dans son script avec Humanoid.color("<nation>_<nom>", ...).
"""

from palette import MATERIALS


def _add(name, rgb, rough=0.85, metal=0.0, emit=0.0):
    MATERIALS.setdefault(name, (rgb, rough, metal, emit))
    return name


# États-Unis : treillis coyote (OCP, brun sable), casque couvert de toile sable, sweat gris chiné des chantiers.
USA = {
    "uniform": _add("usa_coyote", (0.47, 0.44, 0.33)),
    "uniform_dark": _add("usa_coyote_dark", (0.33, 0.30, 0.23)),
    "helmet": _add("usa_helmet", (0.66, 0.57, 0.40), rough=0.9),
    "hoodie": _add("usa_hoodie", (0.56, 0.57, 0.58)),
    "hardhat": "hardhat",
    "denim": "denim",
    "leather": "boot",
}

# Chine : treillis vert (type 19, motif numérique « ciel étoilé » réduit à un vert unique), casque vert à rebord,
# chaussures de toile kaki des chantiers (« jiefang »), casque de chantier orange.
CHINA = {
    "uniform": _add("china_green", (0.33, 0.40, 0.29)),
    "uniform_dark": _add("china_green_dark", (0.22, 0.27, 0.20)),
    "helmet": _add("china_helmet", (0.30, 0.37, 0.26), rough=0.8),
    "canvas": _add("china_canvas", (0.55, 0.52, 0.38)),
    "trousers": _add("china_trousers", (0.22, 0.23, 0.25)),
    "hardhat": "safety_orange",
}

# Une nation future ajoute ici son dictionnaire (intégrateur seulement), sur le modèle des deux ci-dessus.
