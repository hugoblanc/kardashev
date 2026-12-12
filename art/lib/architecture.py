"""Styles architecturaux régionaux des bâtiments (essai du 12/12/2026).

Comme dans Age of Empires, quelques styles partagés entre nations, posés sur la même base : la silhouette et
l'emprise restent celles du modèle commun, seuls changent la forme du toit, les matériaux de façade et quelques
détails. Le modèle commun est le style européen (France, Russie) : il n'a pas de variante.
Les styles (northamerica, eastasia, middleeast, tropical), leurs nations et le choix de la variante d'après la nation
du propriétaire vivent côté client : game/scripts/Render/Models/Core/ArchitectureStyles.cs.

Les couleurs propres aux styles se déclarent ici (comme art/lib/nations.py) pour ne pas toucher à palette.py.
Aucune n'est un bleu ou un rouge saturé : la toiture reste à la couleur d'équipe.
"""

import math

from palette import MATERIALS


def _add(name, rgb, rough=0.85, metal=0.0, emit=0.0):
    MATERIALS.setdefault(name, (rgb, rough, metal, emit))
    return name


# Pierre calcaire claire des bâtiments fédéraux, brique des immeubles, bardage à clin des maisons, enduit sable, ocre tropical,
# tuiles et ardoise sombres d'Asie de l'Est, bois brûlé (charpentes), réservoirs d'eau noirs des toits.
LIMESTONE = _add("arch_limestone", (0.88, 0.85, 0.78), rough=0.8)
BRICK = _add("arch_brick", (0.60, 0.46, 0.38), rough=0.9)  # brique brune, jamais rouge : le rouge est une couleur d'équipe
SIDING = _add("arch_siding", (0.84, 0.82, 0.76), rough=0.7)
STUCCO = _add("arch_stucco", (0.87, 0.78, 0.62), rough=0.95)
STUCCO_DEEP = _add("arch_stucco_deep", (0.74, 0.62, 0.45), rough=0.95)
OCHRE = _add("arch_ochre", (0.88, 0.70, 0.42), rough=0.9)
SLATE = _add("arch_slate", (0.27, 0.28, 0.30), rough=0.7)
TIMBER = _add("arch_timber", (0.30, 0.22, 0.17), rough=0.85)
WHITE_RENDER = _add("arch_white", (0.92, 0.91, 0.88), rough=0.85)
# Les styles à variante : la clé est le suffixe des modèles (<bâtiment>_<style>), comme dans ArchitectureStyles.cs.
STYLES = ("northamerica", "eastasia", "middleeast", "tropical")


def tree(k, style, name, x, y, z, size=1.0):
    """Arbre d'agrément d'un parvis ou d'un jardin des variantes, à la végétation du style (le modèle commun garde le sien)."""
    s = size
    if style == "eastasia":
        # Pin taillé en plateaux : tronc incliné, trois coussins de feuillage aplatis et décalés.
        k.cyl(f"{name}_trunk", 0.035 * s, 0.42 * s, (x, y, z + 0.21 * s), "wood", segments=6, bevel=0.0, rot=(0, 8, 0))
        for i, (dx, dz, r) in enumerate(((0.0, 0.46, 0.22), (0.1, 0.32, 0.17), (-0.08, 0.58, 0.13))):
            k.cyl(f"{name}_pad{i}", r * s, 0.07 * s, (x + dx * s, y, z + dz * s), "leaves_dark", top=r * s * 0.8, segments=8, bevel=0.01)
    elif style == "middleeast":
        # Palmier dattier : stipe fuselé, couronne de huit palmes.
        top = z + 0.62 * s
        k.cyl(f"{name}_trunk", 0.04 * s, 0.62 * s, (x, y, z + 0.31 * s), "wood_light", top=0.03 * s, segments=6, bevel=0.0)
        for i in range(8):
            a = i * math.tau / 8 + 0.3
            reach = 0.17 * s
            k.box(f"{name}_frond{i}", (0.3 * s, 0.07 * s, 0.025 * s),
                  (x + math.cos(a) * reach, y + math.sin(a) * reach, top - 0.04 * s), "leaves", bevel=0.0,
                  rot=(0, 22 if i % 2 else 32, math.degrees(a)))
    elif style == "tropical":
        # Arbre parasol (manguier, flamboyant sans fleurs) : tronc court, houppier large et plat.
        k.cyl(f"{name}_trunk", 0.045 * s, 0.34 * s, (x, y, z + 0.17 * s), "wood", segments=6, bevel=0.0)
        k.sphere(f"{name}_crown", 0.3 * s, (x, y, z + 0.44 * s), "leaves", segments=9, rings=5, scale=(1, 1, 0.55))
    elif style == "northamerica":
        # Feuillu rond d'alignement, comme celui du modèle commun.
        k.cyl(f"{name}_trunk", 0.04 * s, 0.3 * s, (x, y, z + 0.17 * s), "wood", segments=6, bevel=0.0)
        k.sphere(f"{name}_crown", 0.24 * s, (x, y, z + 0.43 * s), "leaves", segments=8, rings=5, scale=(1, 1, 1.1))
    else:
        raise ValueError(f"style inconnu : {style}")
