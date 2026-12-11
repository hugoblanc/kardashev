"""Palette partagée des modèles, en sRGB 0..1 (les mêmes valeurs que game/scripts/Render/Palette.cs).

Une couleur nommée ici devient un matériau de ce nom dans le .glb : réutiliser un nom garantit la cohérence entre familles.
"team" et "team_glow" sont réservés : Godot les remplace par la couleur du propriétaire.
"""

# (couleur sRGB, rugosité, métal, émission)
MATERIALS = {
    # Couleur d'équipe : remplacée en jeu. La valeur sert seulement aux vignettes Blender (bleu).
    "team": ((0.16, 0.52, 1.00), 0.55, 0.1, 0.0),
    "team_glow": ((0.36, 0.66, 1.00), 0.4, 0.0, 1.3),

    # Personnages
    "skin": ((0.86, 0.68, 0.52), 0.75, 0.0, 0.0),
    "skin_dark": ((0.55, 0.38, 0.27), 0.75, 0.0, 0.0),
    "hair": ((0.22, 0.16, 0.12), 0.9, 0.0, 0.0),
    "eye": ((0.08, 0.08, 0.10), 0.4, 0.0, 0.0),
    "hardhat": ((0.98, 0.78, 0.12), 0.45, 0.0, 0.0),
    "denim": ((0.22, 0.27, 0.36), 0.85, 0.0, 0.0),
    "shirt": ((0.84, 0.84, 0.80), 0.85, 0.0, 0.0),
    "boot": ((0.30, 0.20, 0.13), 0.8, 0.0, 0.0),
    "reflective": ((0.95, 0.95, 0.82), 0.3, 0.0, 0.25),
    "olive": ((0.30, 0.33, 0.24), 0.85, 0.0, 0.0),
    "olive_dark": ((0.20, 0.22, 0.16), 0.85, 0.0, 0.0),
    "suit": ((0.17, 0.18, 0.21), 0.7, 0.0, 0.0),
    "hair_grey": ((0.78, 0.78, 0.76), 0.8, 0.0, 0.0),
    # Fond vert du signe de premiers secours (ISO 7010 E003, croix blanche) : la croix rouge est un emblème protégé
    "first_aid": ((0.0, 0.52, 0.33), 0.7, 0.0, 0.0),

    # Matériaux de construction
    "concrete": ((0.80, 0.80, 0.78), 0.85, 0.0, 0.0),
    "concrete_dark": ((0.58, 0.59, 0.60), 0.85, 0.0, 0.0),
    "asphalt": ((0.20, 0.21, 0.22), 0.9, 0.0, 0.0),
    "glass": ((0.18, 0.32, 0.42), 0.12, 0.6, 0.0),
    "solar": ((0.10, 0.16, 0.36), 0.15, 0.6, 0.0),
    "metal": ((0.26, 0.29, 0.33), 0.5, 0.6, 0.0),
    "metal_light": ((0.55, 0.58, 0.62), 0.45, 0.5, 0.0),
    "steel_edge": ((0.75, 0.77, 0.80), 0.3, 0.8, 0.0),
    "rubber": ((0.12, 0.12, 0.13), 0.9, 0.0, 0.0),
    "safety_orange": ((0.95, 0.45, 0.12), 0.6, 0.0, 0.0),
    "soot": ((0.30, 0.29, 0.28), 0.95, 0.0, 0.0),
    "pearl": ((0.93, 0.94, 0.96), 0.3, 0.05, 0.0),
    "paint_white": ((0.93, 0.93, 0.91), 0.4, 0.0, 0.0),
    "beacon": ((1.00, 0.62, 0.15), 0.3, 0.0, 2.0),
    "lamp": ((1.00, 0.93, 0.78), 0.3, 0.0, 1.6),
    "cladding": ((0.78, 0.80, 0.82), 0.6, 0.0, 0.0),
    "plaster": ((0.90, 0.86, 0.78), 0.85, 0.0, 0.0),
    "window_lit": ((1.00, 0.80, 0.48), 0.4, 0.0, 1.2),

    # Nature et ressources
    "wood": ((0.42, 0.28, 0.17), 0.85, 0.0, 0.0),
    "wood_light": ((0.66, 0.48, 0.30), 0.85, 0.0, 0.0),
    "leaves": ((0.20, 0.42, 0.20), 0.85, 0.0, 0.0),
    "leaves_dark": ((0.13, 0.33, 0.18), 0.85, 0.0, 0.0),
    "crop": ((0.78, 0.70, 0.30), 0.85, 0.0, 0.0),
    "crop_green": ((0.40, 0.62, 0.22), 0.85, 0.0, 0.0),
    "soil": ((0.43, 0.32, 0.22), 0.95, 0.0, 0.0),
    "rock": ((0.47, 0.45, 0.43), 0.95, 0.0, 0.0),
    "ore": ((0.85, 0.55, 0.20), 0.35, 0.4, 0.35),
    "coal": ((0.11, 0.11, 0.12), 0.55, 0.2, 0.0),
    "hay": ((0.86, 0.74, 0.40), 0.9, 0.0, 0.0),

    # Énergie : plasma de fusion (violet rosé, la couleur réelle d'un plasma d'hydrogène ; ni bleu ni rouge d'équipe)
    "plasma": ((0.80, 0.50, 1.00), 0.3, 0.0, 2.2),

    # Effets : visibles un instant seulement (flamme de bouche au tir)
    "muzzle_flash": ((1.00, 0.80, 0.42), 0.5, 0.0, 2.0),
    "leaves_light": ((0.42, 0.60, 0.24), 0.85, 0.0, 0.0),
    "bark_birch": ((0.86, 0.84, 0.78), 0.8, 0.0, 0.0),
    "rock_dark": ((0.36, 0.35, 0.34), 0.95, 0.0, 0.0),
    "ore_crystal": ((1.00, 0.66, 0.26), 0.25, 0.2, 0.9),
    # Améliorations de bâtiments : eau des bassines et de l'irrigation (vert-de-gris, jamais le bleu d'équipe),
    # boue grise des résidus miniers
    "water": ((0.30, 0.50, 0.50), 0.08, 0.3, 0.0),
    "sludge": ((0.56, 0.55, 0.50), 0.2, 0.1, 0.0),

    # Âge 3, système solaire (direction-artistique.md, section 9) : céramiques claires pour que la coque se lise sur
    # le fond bleu nuit du plateau, métal anodisé sombre (bronze, jamais bleu) pour les structures, et la lumière du
    # Soleil captée (Flux, or chaud) comme seule couleur vive avec l'équipe. L'Hélium-3 est rose, comme sur la carte.
    # Les couleurs de sièges 3 à 8 (vert, jaune, rose...) existent aussi : rose et vert restent sur de petites pièces.
    "ceramic": ((0.80, 0.80, 0.78), 0.45, 0.05, 0.0),
    "anodized": ((0.25, 0.23, 0.22), 0.35, 0.8, 0.0),
    "gold_foil": ((0.88, 0.68, 0.30), 0.3, 0.9, 0.0),
    "mirror": ((1.00, 0.80, 0.42), 0.25, 0.2, 0.6),
    "flux": ((1.00, 0.84, 0.50), 0.3, 0.0, 2.2),
    "helium3": ((1.00, 0.66, 0.86), 0.3, 0.0, 1.1),
    "ice": ((0.86, 0.94, 0.96), 0.12, 0.1, 0.15),
    "data_glow": ((0.58, 0.95, 0.78), 0.3, 0.0, 1.0),

    # Biomes des cartes terrestres (forest_*, ore_*, decor_biomes) : feuillages préfixés "leaves" (le jeu les teinte
    # par arbre), neige blanc cassé (jamais blanc pur : elle doit garder son modelé de haut), roches locales.
    "leaves_palm": ((0.36, 0.50, 0.22), 0.85, 0.0, 0.0),
    "leaves_palm_dark": ((0.25, 0.39, 0.18), 0.85, 0.0, 0.0),
    "leaves_yucca": ((0.40, 0.50, 0.33), 0.85, 0.0, 0.0),
    "leaves_tamarisk": ((0.52, 0.57, 0.43), 0.85, 0.0, 0.0),
    "leaves_bloom": ((0.80, 0.56, 0.60), 0.85, 0.0, 0.0),
    "leaves_gold": ((0.88, 0.66, 0.22), 0.85, 0.0, 0.0),
    "leaves_gold_dark": ((0.72, 0.48, 0.16), 0.85, 0.0, 0.0),
    "leaves_jungle": ((0.17, 0.48, 0.17), 0.85, 0.0, 0.0),
    "leaves_jungle_dark": ((0.09, 0.31, 0.14), 0.85, 0.0, 0.0),
    "leaves_banana": ((0.45, 0.64, 0.20), 0.8, 0.0, 0.0),
    "leaves_savanna": ((0.40, 0.46, 0.19), 0.85, 0.0, 0.0),
    "leaves_savanna_dry": ((0.55, 0.53, 0.30), 0.85, 0.0, 0.0),
    "bark_palm": ((0.56, 0.43, 0.29), 0.9, 0.0, 0.0),
    "bark_jungle": ((0.58, 0.55, 0.47), 0.9, 0.0, 0.0),
    "bark_baobab": ((0.62, 0.54, 0.47), 0.9, 0.0, 0.0),
    "snow": ((0.88, 0.90, 0.92), 0.7, 0.0, 0.0),
    "moss": ((0.32, 0.45, 0.19), 0.95, 0.0, 0.0),
    "basalt": ((0.24, 0.24, 0.26), 0.9, 0.0, 0.0),
    "sandstone": ((0.82, 0.62, 0.40), 0.95, 0.0, 0.0),
    "sandstone_red": ((0.68, 0.38, 0.25), 0.95, 0.0, 0.0),
    "rock_pale": ((0.80, 0.77, 0.70), 0.95, 0.0, 0.0),
    "cactus": ((0.33, 0.50, 0.31), 0.8, 0.0, 0.0),
    "driftwood": ((0.72, 0.68, 0.60), 0.9, 0.0, 0.0),
    "termite_clay": ((0.68, 0.43, 0.27), 0.95, 0.0, 0.0),
    "ruin_stone": ((0.76, 0.72, 0.62), 0.9, 0.0, 0.0),
}


def srgb_to_linear(c):
    """Blender travaille en linéaire ; Godot reconvertit en sRGB à l'import du glTF."""
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)
