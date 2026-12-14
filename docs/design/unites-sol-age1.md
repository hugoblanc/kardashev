# Unités au sol de l'âge 1 : quatre de plus

Conception du 8 décembre 2026, à la demande d'Hugo : « dommage qu'on n'ait pas plus de variété d'unités au sol, un seul fantassin c'est dommage ».
Hugo a choisi les quatre unités le même jour : tireur d'élite, véhicule de reconnaissance, défense antiaérienne mobile, infirmier.
Elles sont communes à tous les pays, pour garder l'équilibre ; les spécialités par pays sont pour plus tard (section 7).
Les chiffres sont ceux de `src/Sim/Content/GameContent.GroundUnits.cs` ; en cas d'écart, le code fait foi.
Le rapport de l'implémentation et des mesures est `rapport-unites-sol.md`.

## 1. Les trous que ces unités comblent

Avant, l'armée de l'âge 1 tenait en un triangle (Blindé bat Fantassin, Fantassin bat Drone, Drone bat Blindé) et une unité de siège.
Quatre trous en sortaient :

- La Base militaire ne formait qu'une unité : toute l'infanterie se jouait en un seul bouton.
- Rien ne punissait une masse de fantassins à part le Blindé : l'infanterie ne craignait aucune autre infanterie.
- L'Artillerie ne craignait que le Drone : une ligne d'artillerie derrière une armée au sol n'avait pas de réponse terrestre.
- Le Drone n'avait qu'un contre, le Fantassin généraliste, et aucune perte de points de vie n'était jamais rendue à une unité.

## 2. Les quatre unités

| Unité | Clé | Bâtiment | Coût | PV | Armure | Vitesse | Portée | Rôle |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Tireur d'élite | `sniper` | Base militaire | 55 Nou + 40 Cr | 45 | Infanterie | 2,0 | 9 | Abat les fantassins de loin, 16 dégâts toutes les 1,75 s, +200 % contre l'infanterie |
| Infirmier | `medic` | Base militaire | 40 Nou + 25 Cr | 50 | Infanterie | 2,2 | 3 (soin) | Sans arme, rend 6 PV par seconde à l'infanterie blessée |
| Éclaireur | `recon` | Complexe industriel | 25 Nou + 45 Mat + 30 Cr, 1 MW | 100 | Véhicule | 3,6 | 4 | Le plus rapide au sol : chasse l'artillerie (+200 %), les tireurs et les ouvriers (+120 %) |
| Batterie antiaérienne | `antiair` | Complexe industriel | 35 Nou + 75 Mat + 40 Cr, 2 MW, pop 2 | 140 | Véhicule | 1,8 | 7 | Abat les drones de plus loin qu'ils ne tirent (+400 % contre l'aérien) |

Chaque unité a un rôle net et des malus qui l'empêchent de déborder sur celui d'une autre :

- Le Tireur d'élite fait -75 % contre les véhicules, -60 % contre les drones et -80 % contre les bâtiments : c'est un chasseur d'infanterie, pas un soldat polyvalent.
- L'Éclaireur fait -70 % contre l'infanterie et -60 % contre les véhicules : il gagne par la vitesse et le choix de ses cibles, jamais en combat franc.
- La Batterie antiaérienne fait -75 % contre l'infanterie et -60 % contre les véhicules : sans drone en face, c'est un mauvais achat.
- L'Infirmier ne se bat pas : il rend sa valeur dans la durée, et il est la première cible facile d'un Tireur d'élite.

Les noms restent sobres : ce sont des unités de soutien d'une armée contemporaine, la satire du jeu passe par les choix éthiques, pas par les soldats.
Pas de croix rouge sur l'Infirmier : c'est un emblème protégé par les conventions de Genève, le modèle utilise un autre signe (voir le rapport).

## 3. Le soin

La seule mécanique nouvelle (`src/Sim/Simulation.Medics.cs`, testée dans `src/Sim.Tests/GroundUnitsTests.cs`) :

- Toutes les secondes, l'Infirmier rend 6 PV à l'unité d'infanterie blessée de son joueur la plus abîmée (en proportion) à 3 cases, sans dépasser ses PV maximum.
- Il soigne ce qu'il fasse : au repos, en marche, en attaque-déplacement.
- Au repos ou en attaque-déplacement, il va de lui-même vers le soldat le plus blessé qu'il voit.
- En attaque-déplacement, tant qu'un ennemi est en vue et que personne n'a besoin de lui, il s'arrête au lieu de marcher vers le combat ; il repart quand la voie est libre.
- Il ne soigne ni les véhicules, ni les ouvriers, ni les alliés d'un autre joueur : la règle tient en une phrase, « il soigne votre infanterie ».
- Les ennemis tirent d'abord sur ce qui tire (règle existante) : l'Infirmier n'est visé qu'après les combattants, sauf par un joueur qui le cible exprès.

Réparer les véhicules aurait doublé la règle (deux classes, deux rythmes) pour une unité qui n'en a pas besoin pour exister : ce sont les ouvriers qui les réparent (M13, plus bas).

## 4. Qui bat qui

Matrice mesurée au banc de combat à coût égal (`--bench`, budget 1 500, deux camps joués de chaque côté de la carte) : la valeur de la colonne que bat une unité de valeur de la ligne.
Au-dessus de 1, la ligne gagne ; 2 veut dire qu'elle bat le double de sa valeur.

| | Fantassin | Blindé | Drone | Artillerie | Tireur | Éclaireur | Antiaérien |
| --- | --- | --- | --- | --- | --- | --- | --- |
| **Fantassin** | 1 | 0,42 | **2,20** | 1,53 | 0,59 | 1,19 | 1,34 |
| **Blindé** | **2,04** | 1 | 0,50 | 1,79 | **2,81** | 1,39 | 1,67 |
| **Drone** | 0,42 | **1,87** | 1 | 1,46 | 0,99 | 1,52 | 0,32 |
| **Artillerie** | 0,58 | 0,52 | 0,61 | 1 | 0,73 | 0,28 | 0,72 |
| **Tireur d'élite** | **1,55** | 0,33 | 0,90 | 1,30 | 1 | 0,69 | 0,83 |
| **Éclaireur** | 0,82 | 0,69 | 0,62 | **3,22** | **1,38** | 1 | 1,15 |
| **Antiaérien** | 0,70 | 0,56 | **2,57** | 1,19 | 1,13 | 0,83 | 1 |

L'Artillerie perd partout en terrain ouvert : elle reste l'unité de siège (24 s pour raser un Centre de gouvernement à coût égal, plus de deux minutes pour toute autre unité).

En une ligne par unité :

| Unité | Fort contre | Faible contre |
| --- | --- | --- |
| Fantassin | Drone, Artillerie, Éclaireur, Antiaérien | Blindé, Tireur d'élite |
| Blindé | Fantassin, Tireur d'élite, Artillerie, Antiaérien, Éclaireur | Drone |
| Drone | Blindé, Artillerie, Éclaireur | Fantassin, Antiaérien |
| Artillerie | Bâtiments | Tout en terrain ouvert, surtout Éclaireur et Drone |
| Tireur d'élite | Fantassin (et ses Infirmiers), ouvriers | Blindé, Éclaireur, Drone |
| Infirmier | Rien : il fait durer l'infanterie | Tireur d'élite, et tout ce qui l'atteint |
| Éclaireur | Artillerie, Tireur d'élite, ouvriers | Blindé, Drone, Fantassin |
| Antiaérien | Drone (le contre le plus net du jeu) | Fantassin, Blindé, Éclaireur |

Les chaînes de contre et de contre-contre que ces unités ouvrent :

- Une masse de fantassins (avec ou sans Infirmiers) tombe sous les Tireurs d'élite, que les Éclaireurs et les Blindés chassent, que les Drones et les Fantassins battent.
- Une ligne d'artillerie tombe sous les Éclaireurs, que les Fantassins et les Blindés arrêtent.
- Un essaim de drones tombe sous les Batteries antiaériennes, que l'infanterie et les blindés écrasent.
- Les Infirmiers font gagner un combat d'infanterie à valeur égale (16 Fantassins et 5 Infirmiers battent 21 Fantassins sans perte), mais ne sauvent rien contre un contre (Blindés, Tireurs).

## 5. Bâtiments, touches et prérequis

- Base militaire : Fantassin, Tireur d'élite, Infirmier, sur les trois premières cases de la grille (Q W E en QWERTY, A Z E en AZERTY) ; ses améliorations gardent R T Y.
- Complexe industriel : Blindé, Drone, Artillerie, puis l'Éclaireur et la Batterie antiaérienne au début de la deuxième ligne (A S en QWERTY, Q S en AZERTY), comme le Torpilleur du Dock : la première ligne est pleine avec les améliorations.
  Ces deux touches sont aussi des touches de caméra : elles ne forment des unités que tant que le Complexe industriel est sélectionné, les flèches déplacent toujours la caméra.
  La case 11 (H) reste libre : elle sélectionne le Centre de gouvernement.
- Pas de prérequis en plus : le Complexe industriel demande déjà la Base militaire.
- Les améliorations existantes s'appliquent par classe d'armure : « Gilets pare-balles » protège aussi Tireurs et Infirmiers, « Blindage réactif » et la motorisation électrique valent pour tous les véhicules ; leurs textes le disent désormais.

## 6. Les bots

- Le mix d'armée vise une part de chaque unité et se tire vers les contres de ce qu'aligne l'ennemi, d'après la matrice de la section 4 (`src/Bots/Skirmish/CombatModel.cs`), au lieu de règles écrites à la main.
- La Batterie antiaérienne n'est produite que contre des drones ; l'Éclaireur arrive après la 5e minute et sert de premier choix pour harceler les ouvriers.
- Un Infirmier pour six soldats d'infanterie, à partir de la 6e minute.
- Les Tireurs et Infirmiers coûtent surtout de la Nourriture : un premier réglage plus cher en Crédits privait le bot Difficile de ses recherches et lui faisait perdre son avance sur le Normal.

## 7. Plus tard

- **Spécialités par pays** : une unité propre ou une variante par nation, comme les unités uniques d'Age of Empires, une fois l'équilibre commun stabilisé.
  Pistes : pour la Chine, une Batterie antiaérienne électrique (coût en MW réduit, la Chine menant la production de batteries) ; pour les États-Unis, un Éclaireur relié aux satellites (vision plus longue après les lancements).
- **Lance-roquettes** (infanterie antichar, l'« Escouade antichar » du rapport de l'âge 1) : écarté par Hugo le 8 décembre, le Drone et le Blindé couvrent ce rôle pour l'instant.
- **Unités vertueuse et prédatrice** (police de proximité, milice privée) liées aux améliorations de la Base militaire : écartées pour l'instant, à reprendre avec l'axe éthique.
- **Réparation des véhicules** : faite (M13, 12 décembre 2026) par les ouvriers, comme les bâtiments : clic droit sur un véhicule, une artillerie ou un drone de la Terre endommagé, la moitié de ses Matériaux pour toute sa vie, au rythme de sa formation, deux ouvriers au plus par véhicule (`src/Sim/Simulation.MachineRepair.cs`).
