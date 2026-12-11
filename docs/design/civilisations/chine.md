# Chine (`china`)

Réalisée le 11/12/2026 dans le cadre de `GABARIT.md` ; contenu dans `src/Sim/Content/GameContent.Nation.China.cs`.

## Identité

Bâtisseur électrique : chantiers rapides, énergie abondante, et une infanterie lourde qui tient tête aux blindés.
Forces : construction +15 %, Parcs solaires plus puissants et moins chers ; l'Exosoldat, qui perce les blindés.
Faiblesses : l'Exosoldat est lent, cher, consomme 1 MW et craint les tireurs d'élite ; le génie ne paie qu'à partir de l'orbite.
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
| 1 | Base militaire | Exosoldat (`exosoldier`) | En plus du Fantassin | 60 Nourriture, 40 Matériaux, 40 Crédits ; 120 PV ; dégâts 9, portée 3,5, un tir toutes les 1,2 s ; +200 % contre les véhicules, +50 % contre les drones, -25 % contre les bâtiments ; 22 s ; 1 MW | Tireur d'élite, Fantassin en nombre, Artillerie |

Banc de combat (`--fight`) : 10 Exosoldats (1 400) battent 6 Blindés (environ 2 100) ; 14 Exosoldats perdent contre 10 Tireurs d'élite ; contre le Fantassin, à coût égal, moins efficaces (10 battent 15).
Les âges 2 à 4 restent à concevoir.

## Profil d'IA

`NationAi(Rush: 90, Harass: 80, Timing: 100, Boom: 130, UniqueSharePercent: 40)` : des chantiers rapides servent le développement ; 40 % de l'infanterie en Exosoldats, le reste en Fantassins bon marché.

## Modèles et voix

- Modèle de l'Exosoldat (`art/models/exosoldier.py`) : à faire ; en attendant, le Fantassin chinois (`infantry_china`).
- Voix : celles de la Chine existent déjà (`AudioCatalog`).

## Équilibre

Voir `usa.md` : l'écart de 69 % en faveur des États-Unis venait du planificateur d'énergie des bots, pas du contenu.
Après correction, la Chine gagne 83 miroirs sur 159 (52 %).

## Risques

- L'Exosoldat consomme de l'énergie : un réseau qui tombe en panne affaiblit l'armée ; surveiller que les bots ne s'y piègent pas.
