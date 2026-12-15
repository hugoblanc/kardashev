# Personnages par nation

Ce document dit à quoi ressemble chaque personnage humain selon sa nation : ce qui ne change jamais d'une nation à l'autre (on reconnaît le rôle), et ce qui change (on reconnaît la nation).
La fabrication (fichiers, commandes, contrôles) est dans `docs/design/personnages-kit.md` ; le style général dans `docs/design/direction-artistique.md`.

## 1. Trois lectures, dans cet ordre

À la distance de jeu (caméra du match, une unité fait une trentaine de pixels de haut), un joueur doit lire trois choses, et dans cet ordre de priorité :

1. **L'équipe** : la couleur d'équipe couvre au moins un quart de ce qu'on voit d'en haut (direction artistique, section 6).
   Pour un personnage, d'en haut, c'est surtout le couvre-chef et les épaules : la couleur d'équipe va donc sur le haut du casque, le gilet, la veste ou le brassard, jamais seulement sur le buste caché par les bras.
2. **Le rôle** : par la silhouette et l'objet tenu, jamais par la couleur seule (invariants de la section 3).
3. **La nation** : par le couvre-chef, la couleur de la tenue (hors couleur d'équipe) et l'accessoire distinctif.
   Deux nations d'un même rôle doivent se distinguer en silhouette noire à la distance de jeu (`--gallery nations`, colonne du milieu) ou, à défaut, par une couleur de tenue franchement différente (sable contre vert).

## 2. Règle anti-caricature

- Même visage, même peau, même carrure de base pour toutes les nations : `Humanoid.face()` est commun, une nation ne change que les cheveux, la moustache ou la barbe.
- On distingue les nations par ce que portent leurs gens aujourd'hui (uniformes réglementaires, équipements de chantier courants, vêtements de travail), jamais par des traits physiques ni des clichés folkloriques (pas de chapeau conique, pas de sombrero, pas de béret-baguette).
- Une référence par nation et par rôle, réelle et actuelle : le treillis réglementaire de l'armée, le casque de chantier courant du pays, la blouse d'hôpital locale.
- En cas de doute, plus sobre : un personnage neutre bien fait vaut mieux qu'un personnage reconnaissable par une moquerie.

## 3. Invariants de chaque rôle

Ce qui reste vrai quelle que soit la nation : c'est ce qui permet de reconnaître le rôle d'un coup d'œil.
Les clips, eux, sont communs à toutes les nations d'un rôle (`art/lib/gear/<rôle>.py`).

| Rôle (clé) | Silhouette et objet | Couleur d'équipe | Clips |
| --- | --- | --- | --- |
| Ouvrier (`worker`) | Casque de chantier à bord (disque ou visière), outil à la main pendant le travail (hache, pioche, marteau), charge tenue devant la poitrine au retour | Gilet ou veste de travail | idle, walk, run, carry, chop, mine, farm, build, death_once |
| Fantassin (`infantry`) | Casque rond de soldat, fusil tenu en travers de la poitrine, épaulé pour viser | Couvre-casque, gilet de combat, brassard | idle, walk, run, aim, fire, reload, death_once |
| Tireur d'élite (`sniper`) | Fusil très long à grosse lunette (plus long que le fantassin), visée à genou | Brassard et couvre-chef seulement : il se fond dans le décor | idle, walk, run, aim, fire, reload, death_once |
| Infirmier (`medic`) | Sac de soins dans le dos avec une croix bien visible de dessus, pas d'arme, se penche sur le blessé | Croix du sac, brassard | idle, walk, run, heal, death_once |
| Éclaireur (`recon`) | Unité motorisée (la voiture d'éclaireur) : pas encore de personnage ; un conducteur à bord se décidera avec le modèle de la voiture | Celle de la voiture | aucun pour l'instant |
| Génie (`genius`) | Tenue civile de conférence, tablette à la main, gestes de parole et de direction ; pas sur la carte (galerie, portraits) | Badge ou écharpe | idle, talk, point, walk, run, death_once |
| Piquet de grève (`striker`) | Ouvrier de la nation (on reconnaît le métier) qui brandit une pancarte en cadence, près du brasero du bâtiment en grève | Bandeau de la pancarte, brassard | idle (pancarte), walk, run, death_once |

## 4. États-Unis (`usa`)

Couleurs de la nation dans `art/lib/nations.py` (`USA`).

| Aspect | Fiche |
| --- | --- |
| Silhouette | Carrure massive, buste élargi par l'équipement, épaules carrées |
| Couvre-chef | Ouvrier : casque de chantier jaune à bord tout autour (disque large) ; soldat : casque de combat couvert de toile sable, support de jumelles de vision nocturne sur le front |
| Tenue | Ouvrier : gilet haute visibilité aux couleurs de l'équipe à bandes réfléchissantes, sweat gris à capuche, jean, bottes de cuir ; soldat : treillis coyote (OCP réduit à un brun-vert uni), gilet porte-plaques aux couleurs de l'équipe, trois porte-chargeurs, radio dans le dos |
| Palette | Jaune de chantier, gris chiné, denim, sable, coyote |
| Accessoire distinctif | Ouvrier : moustache, poche à outils en cuir sur la hanche ; soldat : carabine longue à lunette (M4) |
| De loin | Ouvrier : un disque jaune large au-dessus d'épaules grises ; soldat : un corps sable et une carabine longue qui dépasse |

Prototype des tenues libres (décembre 2026, `docs/design/personnages-kit.md` section 1) : l'ouvrier et le soldat américains portent les tenues Quaternius « Worker » et « Swat », repeintes aux couleurs ci-dessus, et s'écartent de cette fiche.
L'ouvrier garde casque jaune, gilet d'équipe à bandes réfléchissantes et moustache, mais n'a plus la poche à outils ; le soldat garde treillis coyote, gilet et couvre-casque aux couleurs de l'équipe et carabine, sans support de vision nocturne, porte-chargeurs ni radio.
La fiche sera mise à jour si Hugo retient ces tenues pour toutes les nations.

## 5. Chine (`china`)

Couleurs de la nation dans `art/lib/nations.py` (`CHINA`).

| Aspect | Fiche |
| --- | --- |
| Silhouette | Plus fine et plus droite que l'américaine, moins d'équipement sur le buste, petit sac à dos chez le soldat |
| Couvre-chef | Ouvrier : casque de chantier orange de forme ovale à visière courte et nervure ; soldat : casque vert à rebord évasé tout autour |
| Tenue | Ouvrier : veste de travail aux couleurs de l'équipe, manches retroussées (avant-bras nus), serviette blanche autour du cou, pantalon sombre, chaussures de toile kaki ; soldat : treillis vert uni (type 19 réduit à un vert), gilet de combat aux couleurs de l'équipe à quatre poches, rangers noires |
| Palette | Orange de chantier, vert, vert sombre, kaki de toile, blanc de la serviette |
| Accessoire distinctif | Ouvrier : la serviette blanche au cou ; soldat : fusil bullpup court (QBZ-95, chargeur derrière la poignée, poignée de transport) et sac à dos |
| De loin | Ouvrier : une tête orange et une tache blanche au cou sur des bras nus ; soldat : un corps vert, un rebord de casque qui déborde, une bosse dans le dos |

## 6. Nations à venir

Une fiche par nation, sur le modèle des deux précédentes, remplie avant le premier personnage de la nation.
L'intégrateur ajoute ses couleurs à `art/lib/nations.py` ; chaque agent de personnage les lit sans y toucher.

### Nation 3 : à définir

| Aspect | Fiche |
| --- | --- |
| Silhouette | |
| Couvre-chef | |
| Tenue | |
| Palette | |
| Accessoire distinctif | |
| De loin | |

### Nation 4 : à définir

(même tableau)

### Nation 5 : à définir

(même tableau)

### Nation 6 : à définir

(même tableau)

### Nation 7 : à définir

(même tableau)

### Nation 8 : à définir

(même tableau)
