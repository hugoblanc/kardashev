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
| Âge 3 | Segments d'essaim -15 %. |

## Unités propres

| Âge | Bâtiment | Unité | Remplace ou ajoute | Chiffres | Contres |
| --- | --- | --- | --- | --- | --- |
| 1 | Base militaire | Exosoldat (`exosoldier`) | En plus du Fantassin | 50 Nourriture, 30 Matériaux, 40 Crédits (30 avant l'équilibrage d'ensemble du 12/12) ; 120 PV ; dégâts 9, portée 3,5, un tir toutes les 1,2 s ; +250 % contre les véhicules, +50 % contre les drones, -25 % contre les bâtiments ; 22 s ; 1 MW | Tireur d'élite, Fantassin en nombre, Artillerie |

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

Équilibrage d'ensemble à dix nations (12/12/2026) : l'Exosoldat passe de 30 à 40 Crédits (coût 120), le banc reste OK.
Avant : 58 % au total, 62 à 64 % en Facile, Normale et Difficile (graines communes à toutes les paires, 720 parties).
Après : 56 % au total ; Très facile 51 %, Facile 50 %, Normale 61 %, Difficile 63 %.
Mesure : `--nation-table --games 20` aux graines 1 et 2, chaque paire sur ses propres graines (1 440 parties par nation) ; rapport `rapport-equilibrage-nations.md` du dossier de session.
À surveiller : la Normale et la Difficile ; prochaine retouche, `VehicleUpkeep` -20 % au lieu de -30 %.

## Risques

- L'Exosoldat consomme de l'énergie : un réseau qui tombe en panne affaiblit l'armée ; surveiller que les bots ne s'y piègent pas.
