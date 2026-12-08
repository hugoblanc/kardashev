# Rapport : lots 0 et 1 de l'âge 2 (plusieurs cartes dans une seule simulation)

Rapport du 8 décembre 2026, branche de l'agent, sur `main` au commit `4bf8739` (âge 1 fini et fusionné).
Le plan suivi est `plan-technique-age2.md`, sections 3.1 à 3.6 et 12 (lots 0 et 1).

## En bref

- Lot 0 : quatre parties de bots de l'âge 1 enregistrées sur `main` avant le refactor, rejouées depuis leurs seuls ordres, avec une empreinte d'état comparée tous les 20 ticks.
- Lot 1 : une `Simulation` contient maintenant une liste de théâtres (cartes) ; `Simulation.Map` et `_pathfinder` n'existent plus, chaque entité porte `Entity.Theatre`.
- Aucune règle de l'âge 1 ne change : les quatre parties de référence donnent les mêmes empreintes à chaque point de contrôle, sans régénération.
- Temps par tick inchangé : 0,115 ms en moyenne avant et après (4 bots Difficile, trois mesures alternées).

## Lot 0 : le filet de l'âge 1

- `src/Sim.Tests/ReferenceReplayTests.cs` décrit quatre parties et les rejoue ; les données sont dans `src/Sim.Tests/Data/reference-age1-*.txt.gz` (130 Ko en tout).
- Les parties couvrent des cas différents :

| Partie | Joueurs | Bots | Carte | Durée | Fin |
| --- | --- | --- | --- | --- | --- |
| `1v1-normal-seed1` | 1 contre 1 | Normal contre Normal | Continent 96 | 20 min | à l'heure |
| `1v1-hard-easy-highlands-seed7` | 1 contre 1 | Difficile prédateur contre Facile vertueux | Hautes terres 96 | 13 min 40 | conquête |
| `2v2-lakes-seed3` | 2 contre 2 | Difficile, Difficile prédateur, Normal vertueux, Basique | Lacs 96 | 13 min 26 | conquête |
| `1v1-militaire-seed5` | 1 contre 1 | Difficile vertueux contre Normal prédateur | Continent 128, point de départ « militaire » | 10 min | à l'heure |

- Le fichier contient les ordres de chaque tick, une empreinte tous les 20 ticks (`HashInterval`, comme le lockstep), puis le tick final, l'état de fin et le vainqueur.
- Le test rejoue les ordres sans faire tourner les bots : une modification des bots ne le casse jamais, une modification des règles le casse toujours, au premier tick qui diverge.
- Le format est propre au test, pas celui de `src/Net/Replays` : le lot 2 passe les replays au format 4 et aurait rendu un fichier `.kdrp` illisible au milieu du lot 1.
- Pour réenregistrer après un changement voulu des règles : `KARDASHEV_RECORD_REFERENCE=1 dotnet test src/Sim.Tests --filter ReferenceReplayTests`.
- Les quatre parties se rejouent en 22 s, en parallèle avec le reste des tests.
- Le plan prévoyait de retirer ce replay à la fusion du lot 1 ; je propose de le garder : il ne coûte que 22 s de tests et il protège aussi les lots 3, 4 et 7a, qui ne doivent rien changer à une partie d'âge 1.
  L'intégrateur le réenregistre quand une fusion change volontairement les règles.

## Lot 1 : les théâtres

### Modèle

- `TheatreDef` (`src/Sim/Content/TheatreDefs.cs`) : clé, nom affiché, âge qui l'ouvre, bâtiment-ancre ; il entre dans `GameContent.Theatres`, donc dans l'empreinte de contenu.
  Le contenu ne déclare que la Terre (`ground`, ancre `hq`) ; la taille de la Terre vient toujours de `MatchSetup.MapSize`.
- `Theatre` (`src/Sim/World/Theatre.cs`) : index, définition, `Map`, `Pathfinder`, tête de liste de l'index spatial, « chez-soi » de chaque joueur sur cette carte.
- `Simulation.Theatres` remplace `Simulation.Map` ; `Simulation.Ground` vaut 0, `TheatreOf(e)` et `MapOf(e)` donnent la carte d'une entité.
- `Entity.Theatre` : 0 pour toute entité d'une partie d'âge 1.
- La liste des entités, les identifiants, le tick, le générateur aléatoire et l'empreinte restent uniques ; les unités sont mises à jour en ordre d'identifiant global, comme avant.
- `MatchSetup.MaxAge` n'est pas posé par ce lot : l'agent du lot 2 le pose (accord passé par message) et le lot 1 n'en a pas besoin, puisque seul le théâtre Terre existe dans le contenu.

### Ce qui devient propre à la carte de l'entité

- Apparition : `SpawnNode`, `SpawnBuilding`, `SpawnUnit` prennent un théâtre obligatoire, pour que le compilateur trouve chaque appel ; `SpawnUnitNear` prend celui du bâtiment, donc une unité produite apparaît sur la carte de son bâtiment.
- Placement : `CanPlaceBuilding(théâtre, ...)` ; un `Build` pose le chantier sur la carte de ses ouvriers.
- Déplacement : chemin, suivi de chemin, coins, déblocage, poussée et bornes de la carte de l'unité ; formations bornées à la carte du groupe.
- Index spatial : une grille par théâtre, des chaînes communes indexées comme la liste des entités ; deux unités de cartes différentes ne se repoussent jamais.
- Recherches limitées à la carte de l'entité concernée : ennemi le plus proche (unités et tourelles), appel à l'aide, dépôt le plus proche, source de remplacement, gisement servi par un nouveau dépôt, gisement choisi par un groupe (`PickNode`, signalé par la critique du code), places de travail tenues (`CollectHeldSpots`), unités sur une case, entité sous le point de ralliement, points de départ (`Simulation.Scenario.cs`).
- Garde-fous : `AssignInteraction` ignore une cible d'une autre carte, `EngageTarget` et `IsGatherable` refusent une entité d'une autre carte, un dépôt d'une autre carte n'est jamais pris.
- Un ordre agit sur la carte de sa première unité (la plus petite identifiant) : les unités d'une autre carte sont ignorées (`OwnUnits`).
- Les inondations ne frappent que la Terre ; les grèves restent nationales, comme le plan le prévoit.
- Le bonus de défense du territoire (près du Centre de gouvernement, `HomeDefenseBonus`) ne joue que sur la Terre : sans ce filtre, une unité en orbite posée aux coordonnées du Centre terrestre aurait eu le bonus (constat de la revue adverse).
- « Chez-soi » par carte : le premier bâtiment-ancre achevé du joueur sur cette carte ; `PlayerState.Home` reste celui de la Terre, lu par le client et par le bonus de défense du territoire.
- Bots : `BotContext.Refresh` et `BasicBot` ne lisent que la Terre, donc toutes leurs recherches d'ennemi le plus proche restent sur la Terre (premier point du lot 7a).
- Client, outils et tests : `sim.Map` devient `sim.Theatres[Simulation.Ground].Map`, sans rien construire de l'affichage multi-cartes (lot 5a).

### Empreinte

- L'empreinte n'ajoute le théâtre de chaque entité que si la partie a plus d'une carte : une partie d'âge 1 garde exactement l'empreinte d'avant, ce qui a permis de vérifier le refactor sans régénérer les références.
- `StateHashCoverageTests` : le test des champs d'entité ajoute une deuxième carte pour prouver que `Entity.Theatre` change l'empreinte ; `_theatres` est listé comme non haché (terrain issu des réglages, occupation et chez-soi issus des entités, le reste est du brouillon) ; `Theatre` entre dans le test d'état en lecture seule.
- `StateDump` écrit le théâtre de chaque entité.

### Bac à sable

- `SandboxAddTheatre(largeur, hauteur)` ajoute une carte de test vide (herbe, bord de roche, ancre `hq`) ; `SandboxSpawnUnit`, `SandboxSpawnBuilding` et le nouveau `SandboxSpawnNode` prennent un théâtre, 0 par défaut.

## Tests ajoutés (`src/Sim.Tests/TheatreTests.cs`)

- Une partie d'âge 1 n'a qu'une carte, la Terre, à la taille des réglages.
- Deux bases ennemies posées sur les mêmes cases de deux cartes pendant une minute : aucun tir, aucune poussée, aucun dégât, chaque ouvrier récolte sur sa carte, et un ouvrier dont le dépôt proche est sur l'autre carte marche jusqu'au sien.
  En retirant le filtre de carte de l'ennemi le plus proche, ce test échoue (vérifié).
- Un chemin sur une carte ignore un mur de l'autre carte.
- Un bâtiment n'occupe que les cases de sa carte, et un chantier se pose sur la carte de ses ouvriers.
- Une unité produite apparaît sur la carte de son bâtiment.
- Un ordre qui mélange deux cartes n'agit que sur la carte de sa première unité, et une cible d'une autre carte est ignorée.
- Une partie à deux cartes, une bataille sur chacune, jouée deux fois donne la même empreinte, et chaque tir relie deux entités de la même carte.
- Des ouvriers envoyés sur un gisement plein ne se dispersent que vers des gisements de leur carte (`PickNode`).
- Un appel à l'aide ne réveille jamais un soldat d'une autre carte, vérifié à chaque tick.
- Un point de ralliement posé sur une entité d'une autre carte n'y envoie pas l'unité produite.
- Les inondations ne frappent que la Terre.
- Chacun de ces tests échoue quand on retire le filtre qu'il garde (vérifié en retirant les filtres de l'ennemi le plus proche, de `PickNode`, de l'appel à l'aide et des inondations).
  Les autres filtres (dépôt, source de remplacement, gisement servi, unités sur une case, ralliement) sont doublés par les garde-fous de `AssignInteraction`, `EngageTarget` et `IsGatherable`, qui suffisent à faire passer les tests si l'un des deux manque.

## Vérifications

- `dotnet build Kardashev.slnx` : 0 avertissement, 0 erreur.
- `dotnet test Kardashev.slnx` : Sim 206 réussis et 1 ignoré (déjà ignoré sur `main`), Net 34 réussis.
- Parties de référence du lot 0 : identiques au tick près sur les quatre parties.
- `--perf`, graine 1 : mêmes empreintes finales qu'avant (`ab62eadf1b09ae74` pour le match à 4 bots Difficile, `7b6e9a3076db61db` pour la mêlée).
- `--series easy,normal,hard --games 4 --minutes 30` : sortie identique avant et après, ligne pour ligne hors temps.
- `--selftest` : 127/127 en 1600 x 900 et en 1280 x 720 ; captures comparées à celles de `main` (moins de 0,3 % de pixels différents, des animations) et regardées.
- `--endcheck`, `--teamcheck`, `--workercheck` : OK, captures regardées.

### Temps par tick

Mesuré avec `--perf --seed 1 --minutes 30`, l'ancien et le nouveau code compilés en Release et lancés en alternance trois fois.

| | Avant (moyenne, p99) | Après (moyenne, p99) |
| --- | --- | --- |
| Match 4 bots Difficile | 0,115 / 0,117 / 0,115 ms ; p99 0,37 à 0,42 ms | 0,116 / 0,118 / 0,112 ms ; p99 0,40 à 0,41 ms |
| Mêlée 4 x 120 de population | 0,021 à 0,023 ms | 0,023 ms |

Pas d'écart mesurable : le coût par carte est une boucle de plus sur une liste d'un élément.

## Hors périmètre, corrigé en passant

- Le bouton des inactifs affichait « 1 ouvriers inactifs » : il écrit maintenant « 1 ouvrier inactif » et « 0 militaire inactif », le pluriel à partir de 2 (`game/scripts/Ui/IdleButton.cs`).

## Revue adverse

Rapport complet : `_sessions/2026-12-07-rts-futuriste-mvp/revue-age2-lot1.md`. Aucun bloquant.

| Constat | Suite |
| --- | --- |
| Bonus de défense du territoire mesuré sans regarder la carte | Corrigé : Terre seulement |
| Le test de garde ne prouvait que quelques filtres | Corrigé en partie : quatre tests ciblés ajoutés, chacun vérifié en retirant son filtre ; les filtres doublés par un garde-fou restent sans test isolé |
| Les mises à jour d'ordre ne vérifient pas la carte de leur cible | Inatteignable tant qu'une entité ne change pas de carte ; noté dans le plan, section 3.7 |
| `BasicBot` cherchait les fermes sans filtre Terre | Corrigé |
| Nom du test d'ordre mélangé trompeur (c'est l'unité au plus petit identifiant qui décide) | Corrigé |
| Parties de référence sans ralliement, patrouille, suppression ni ordre en file | Écarté : ces chemins sont couverts par les tests existants, qui passent sans modification de leur logique |
| `Stop` filtré par carte sans raison | Écarté : sans effet tant que le client n'envoie que les unités de la carte affichée (lot 5a) |
| `sim.Theatres[Simulation.Ground].Map` répété hors de `src/Sim` | Écarté : le lot 5a remplace ces appels par la carte affichée, un raccourci vers la Terre serait à retirer aussitôt |
| Brouillard et affichage du client sans filtre de carte | Pour le lot 5a, sans effet tant qu'il n'y a qu'une carte |
| L'empreinte de contenu change (`GameContent.Theatres`) | Voulu : les anciens replays et sauvegardes sont de toute façon refusés par le lot 2 |
| Règle du singulier du bouton des inactifs fragile | Écarté : elle ne sert qu'aux deux libellés « ouvriers inactifs » et « militaires inactifs » |

## Ce qui reste pour les lots suivants

- Lot 3 : la carte orbitale (`TheatreDef` `orbit`, générateur, budget du chercheur de chemin par carte, zones de départ réservées).
- Lot 4 : réseau électrique et population par carte, ancres et élimination par carte (`CheckVictory` lit toujours `IsHeadquarters` sur toutes les cartes), `PlanetaryDone`, production vers une autre carte, `SimEvent` avec théâtre.
- Lot 5a : le client n'affiche que la Terre ; `PlayerInput` envoie ses ordres sans savoir qu'il existe d'autres cartes.
- Lot 7a : les modules des bots sont déjà limités à la Terre par `BotContext` ; il reste les tests du lot.

## Décisions à remonter à Hugo

- Garder les parties de référence de l'âge 1 après la fusion du lot 1 (proposé ci-dessus), au lieu de les retirer comme le plan le disait.
- Le bonus de défense du territoire existe-t-il aussi en orbite, autour du Dock ? Ce lot le limite à la Terre ; à trancher avant le lot 4.
