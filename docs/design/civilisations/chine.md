# Chine (`china`)

Réalisée le 11/12/2026 dans le cadre de `GABARIT.md` ; contenu dans `src/Sim/Content/GameContent.Nation.China.cs`.

## Identité

Bâtisseur électrique : chantiers rapides, énergie abondante, et une infanterie lourde qui tient tête aux blindés.
Forces : construction +10 %, Parcs solaires plus puissants et moins chers ; l'Exosoldat, qui perce les blindés.
Faiblesses : l'Exosoldat est lent, consomme 1 MW et craint les tireurs d'élite ; le génie ne paie qu'à partir de l'orbite.
Elle se joue différemment parce que son réseau électrique nourrit aussi son armée, et que son infanterie oblige l'adversaire à repenser ses blindés.

## Bonus

| Source | Effet |
| --- | --- |
| Nation | Construction +10 % (+15 % avant le 13/12). |
| Génie (Roi des batteries) | Parcs solaires +25 % de MW et -15 % de coût, véhicules -30 % de consommation. |
| Signature (âge 2) | +1 Crédit/s (+2 avant le 14/12). |
| Âge 3 | Segments d'essaim -8 %. |
| Âge 4 | Collecteurs stellaires -15 %, vitesse de construction -10 % (depuis le 14/12), qui annule celle de la nation. |

## Unités propres

| Âge | Bâtiment | Unité | Remplace ou ajoute | Chiffres | Contres |
| --- | --- | --- | --- | --- | --- |
| 1 | Base militaire | Exosoldat (`exosoldier`) | En plus du Fantassin | 50 Nourriture, 30 Matériaux, 30 Crédits ; 120 PV ; dégâts 9, portée 3,5, un tir toutes les 1,2 s ; +250 % contre les véhicules, +50 % contre les drones, -25 % contre les bâtiments ; 22 s ; 1 MW | Tireur d'élite, Fantassin en nombre, Artillerie |

Banc à coût égal (`--nation-bench china`, valeur adverse battue par unité de valeur) : contre le Fantassin 0,95 (famille), contre le Blindé 1,09, le drone 1,75, l'éclaireur 2,73, l'antiaérien 3,41 (ses cibles) ; le Tireur d'élite le bat (1,80).
Une première version à 140 de coût et +200 % perdait contre le Blindé à coût égal (0,79) : le banc l'a refusée.
Les âges 2 à 4 restent à concevoir.

## Profil d'IA

`NationAi(Rush: 90, Harass: 80, Timing: 100, Boom: 130, UniqueSharePercent: 40)` : des chantiers rapides servent le développement ; 40 % de l'infanterie en Exosoldats, le reste en Fantassins bon marché.

## Modèles et voix

- Modèle de l'Exosoldat (`art/models/exosoldier.py`) : à faire ; en attendant, le Fantassin chinois (`infantry_china`).
- Voix : celles de la Chine existent déjà (`AudioCatalog`).

## Équilibre

Voir `usa.md` : l'écart de 69 % en faveur des États-Unis venait du planificateur d'énergie des bots, pas du contenu.
Après correction, la Chine gagne 83 miroirs sur 159 (52 %).

Équilibrage d'ensemble à dix nations (12/12/2026) : pas de levier retenu.
Mesure finale : 56 % au total (806 sur 1 439) ; Très facile 46 %, Facile 49 %, Normale 63 %, Difficile 66 %.
L'Exosoldat à 40 Crédits a été essayé : le total restait à 56 % et la Difficile passait de 64 à 62 %, dans le bruit ; le banc contre le Blindé tombait sur sa borne (1,00) ; retiré.
Mesure : `--nation-table --games 20` à `--seed 1` et `--seed 2`, chaque paire sur ses propres graines, 1 440 parties par nation (écart type 1,3 point au total, 2,6 par niveau) ; rapport `rapport-equilibrage-nations.md` du dossier de session.
À surveiller : la Difficile (66 %), au-dessus de la cible de 65 % ; prochaine retouche, `VehicleUpkeep` -20 % au lieu de -30 %, qui ne touche pas au banc de l'Exosoldat.


### Départ à un âge avancé (12/12/2026)

Mesure : `--nation-table --start-age N --games 8 --seed 1`, quatre niveaux, 288 parties par nation et par âge (écart type ~3 points).
Avant sur `main` d41825a (âge 1 : la mesure finale de `rapport-equilibrage-nations.md`), après sur `main` bd539d4 (murs et portes) avec le levier ; le détail est dans `rapport-depart-age.md` du dossier de session.

Levier : âge 3, Segments d'essaim de -15 à -8 % (les segments s'achètent par dizaines : c'était le plus gros rabais de l'âge 3).

| Départ | Avant | Après |
| --- | --- | --- |
| Âge 2 | 50 % | 51 % |
| Âge 3 | 62 % | 59 % |
| Âge 1 (graines 1 et 2) | 56 % | 57,6 % |

L'âge 3 est encore un peu haut, dans le bruit de la limite.

### Équilibrage de l'âge 1 (13/12/2026)

Levier retenu : construction +15 % → +10 % (`BuildSpeed`).
Diagnostic : en Normale et Difficile, la Chine gagne par des conquêtes avant la 20e minute (66 sur 90 parties finies avant 20 min) ; à armées égales jusqu'à la 12e minute, elle gagne le combat de la 12e à la 15e.
Deux essais sur l'Exosoldat ont été retirés, sans effet mesurable sur le total : formé en 26 s au lieu de 22 (56,4 %), puis 110 PV au lieu de 120 sans le bonus contre les drones (55,8 %), comme l'Exosoldat à 40 Crédits du 12/12.
La construction plus lente touche tous les niveaux et aussi les âges suivants, où la Chine était déjà haute.

| Niveau | Avant | Après |
| --- | --- | --- |
| Très facile | 43,3 % | 45,6 % |
| Facile | 56,8 % | 50,6 % |
| Normale | 59,9 % | 55,0 % |
| Difficile | 63,1 % | 60,0 % (3,8 σ) |
| Tous niveaux | 55,8 % (801 / 1 436, 4,4 σ) | 52,8 % (759 / 1 438, 2,1 σ) |
| Âge 2, Normale | 70 % | 69 % |
| Âge 3, Normale | 63 % | 62 % |

Mesuré à l'itération 3, le levier fait passer la Chine de 55,8 à 53,7 % (environ 1,1 écart type de différence) : direction plausible, amplitude dans le bruit.
Reste : la Difficile à 60 % ; prochaine retouche, `VehicleUpkeep` du génie -20 % au lieu de -30 %.
Mesure : `--nation-table veryeasy,easy,normal,hard --games 20` à `--seed 1` et `--seed 2`, 1 440 parties par nation (écart type 1,3 point au total, 2,6 par niveau) ; âges 2 et 3 : `--nation-table normal --start-age N --games 20 --seed 1`, 180 parties par nation (écart type 3,7 points). Avant : pointe 77838bb de la branche ; après : les quatre leviers du 13/12 (Nigeria, Chine, Russie, États-Unis) ensemble. Détail et diagnostic : `rapport-equilibrage-age1.md` du dossier de session `_sessions/2026-12-12-equilibrage-age1/` du worktree.

### Équilibrage des âges 2 à 4 (14/12/2026)

Levier retenu : signature (âge 2) +1 Crédit/s au lieu de +2, et à l'âge 4 vitesse de construction -10 % (`Age4Modifiers`, ligne cachée de la fiche comme tout l'âge 4).
Diagnostic : à l'âge 4 (Type III, tenir 8 étoiles), la Chine gagnait la course en Très facile et Facile par sa construction +10 %, et en Normale et Difficile par les Crédits de sa signature.
Essais écartés (diagnostic de 144 parties, écart type ~4 points) : Collecteurs stellaires remplacés par des Condenseurs, sans effet (74 %) ; vitesse de construction -10 % limitée aux Collecteurs, 59 % en Très facile et Facile ; signature +2 avec Crédits -1/s à l'âge 4, 60 % à l'âge 4 et 58 % à l'âge 2.
La signature à +1 coûte à la Chine les âges 2 et 3, où elle était haute (57 et 58 %).
À surveiller : à l'âge 2, la Chine tombe à 29 et 27 % en Très facile et Facile (course au Calcul), compensés par la Normale et la Difficile (57 et 63 %).

| Départ | Avant | Après | Après par niveau (TF / F / N / D) |
| --- | --- | --- | --- |
| Âge 2 | 57,5 % | 44,0 % | 29 / 27 / 57 / 63 |
| Âge 3 | 58,5 % | 53,0 % | 42 / 56 / 47 / 67 |
| Âge 4 | 71,7 % | 54,5 % | 55 / 40 / 59 / 64 |
| Âge 1 (`--games 20`) | 52,8 % | 52,8 % | 46 / 51 / 55 / 60 |

Mesure : `--nation-table veryeasy,easy,normal,hard --start-age N --games 8` à `--seed 1` et `--seed 2`, 576 parties par nation et par âge (écart type ~2 points au total, ~4 par niveau).
Avant : `main` 5fa1e41 ; après : les leviers du 14/12 sur les sept nations ensemble.
Âge 1 : avant, l'après de l'équilibrage de l'âge 1 ; après, mesuré sans les deux derniers leviers (Russie +15 au lieu de +10, Brésil), qui ne jouent pas avant la toute fin de l'âge 1.
Détail : `rapport-equilibrage-ages-2-4.md` du dossier de session `_sessions/2026-12-13-equilibrage-ages-2-4/` du worktree.

## Risques

- L'Exosoldat consomme de l'énergie : un réseau qui tombe en panne affaiblit l'armée ; surveiller que les bots ne s'y piègent pas.
