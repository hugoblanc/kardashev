# Chine (`china`)

Réalisée le 11/12/2026 dans le cadre de `GABARIT.md` ; contenu dans `src/Sim/Content/GameContent.Nation.China.cs`.

## Identité

Bâtisseur électrique : chantiers rapides, énergie abondante, et une infanterie lourde qui tient tête aux blindés.
Forces : construction +15 %, Parcs solaires plus puissants et moins chers ; l'Exosoldat, qui perce les blindés.
Faiblesses : l'Exosoldat est lent, consomme 1 MW et craint les tireurs d'élite ; le génie ne paie qu'à partir de l'orbite.
Elle se joue différemment parce que son réseau électrique nourrit aussi son armée, et que son infanterie oblige l'adversaire à repenser ses blindés.

## Bonus

| Source | Effet |
| --- | --- |
| Nation | Construction +15 %. |
| Génie (Roi des batteries) | Parcs solaires +25 % de MW et -15 % de coût, véhicules -30 % de consommation. |
| Signature (âge 2) | +2 Crédits/s. |
| Âge 3 | Segments d'essaim -8 %. |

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
| Âge 1 (graines 1 et 2) | 56 % | AGE1_CHINA |

L'âge 3 est encore un peu haut, dans le bruit de la limite.

## Risques

- L'Exosoldat consomme de l'énergie : un réseau qui tombe en panne affaiblit l'armée ; surveiller que les bots ne s'y piègent pas.
