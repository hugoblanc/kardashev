# États-Unis (`usa`)

Réalisée le 11/12/2026 dans le cadre de `GABARIT.md` ; contenu dans `src/Sim/Content/GameContent.Nation.Usa.cs`.

## Identité

Puissance de feu et course à l'espace : peu de soldats, chers et solides, et la recherche la plus rapide.
Forces : la recherche (+10 %) et les lancements bon marché du génie, qui mènent tôt au Projet planétaire ; un fantassin qui gagne les petits combats d'infanterie à effectif égal.
Faiblesses : moins de soldats pour le même prix, donc des pertes qui coûtent cher ; aucun Fantassin bon marché à aligner en masse.
Elle se joue différemment parce qu'elle n'a pas l'unité de base la plus courante : chaque soldat compte.

## Bonus

| Source | Effet |
| --- | --- |
| Nation | Recherche +10 %. |
| Génie (Magnat des fusées) | Lancements -25 %, Centres d'affaires +25 %, Cohésion -5 (ego). |
| Signature (3 lancements) | +3 Crédits/s, Projet planétaire -20 %. |
| Âge 3 | Voiles photoniques et Navettes de retour -25 %. |

## Unités propres

| Âge | Bâtiment | Unité | Remplace ou ajoute | Chiffres | Contres |
| --- | --- | --- | --- | --- | --- |
| 1 | Base militaire | Marine (`marine`) | Remplace le Fantassin | 65 Nourriture, 35 Crédits ; 80 PV ; dégâts 7, portée 4, 1 tir/s ; +100 % contre les drones, -40 % contre les véhicules, -50 % contre les bâtiments ; 18 s | Blindé, Tireur d'élite, Artillerie (comme le Fantassin) |

Banc à coût égal (`--nation-bench usa`) : contre le Fantassin 0,86 (famille), contre le drone 1,93 (sa cible) ; le Blindé (2,08) et le Tireur d'élite (1,97) le battent.
Les âges 2 à 4 restent à concevoir (Dock orbital, Chantier stellaire, Chantier galactique).

## Profil d'IA

`NationAi(Rush: 80, Harass: 100, Timing: 130, Boom: 90)` : moins de rush (une petite armée chère s'y use), plus de frappe à l'heure (une armée solide et améliorée par la recherche).

## Modèles et voix

- Modèle du Marine (`art/models/marine.py`) : à faire ; en attendant, le Fantassin américain (`infantry_usa`).
- Voix : celles des États-Unis existent déjà (`AudioCatalog`).

## Équilibre

Avant le cadre, les États-Unis gagnaient 111 miroirs sur 160 (69 %), 85 % en Très facile et 75 % en Facile.
La cause n'était pas leur bonus mais le planificateur d'énergie des bots : il valait une minute de chantier 60 ressources même pendant la course au Projet, et le génie chinois, qui rend les Parcs solaires moins chers, poussait le bot chinois vers beaucoup de chantiers lents.
Après correction (`EnergyPlanner.RaceSiteMinute`), les États-Unis gagnent 76 miroirs sur 159 (48 %).
Mesures complètes : rapport `rapport-civilisations-tronc.md` du dossier de session `_sessions/2026-12-07-rts-futuriste-mvp/` (non versionné).

## Risques

- La recherche +10 % se cumule avec les futures améliorations d'armée par paliers : surveiller les parties Difficile au-delà de 20 minutes.
