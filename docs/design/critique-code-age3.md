# Critique du code de l'âge 3

Revue du 9 décembre 2026, après la fusion des lots de l'âge 3 dans `main` (base `ba34395`), lot 11 de `plan-technique-age3.md`.
Périmètre : la simulation à trois cartes (`src/Sim`), les bots (`src/Bots`), les outils console (`src/Headless`), `StateDump` (`src/Net/Diagnostics`), et les tests qui les couvrent.
Le client (`game/`), l'équilibrage et les règles du jeu sont à la critique du gameplay, menée en parallèle : rien ici ne change une règle ni un prix.
Règle suivie (décision d'Hugo) : modifier ou supprimer quand la confiance est haute, sinon signaler.

## En bref

- Aucun constat bloquant : pas de désynchronisation trouvée, l'empreinte d'état et `StateDump` couvrent tout l'état ajouté par l'âge 3, aucune recherche ne fuit d'une carte à l'autre.
- Les replays de référence d'âge 1, 2 et 3 sont inchangés : aucun correctif ne touche la simulation.
- Corrigé : huit tests qui ne prouvaient pas ce qu'ils disaient (chacun vérifié en mutation après correction) ; le pilotage de flotte écrit deux fois (orbite et système) ; la chaîne Nanofabrique et Pas de tir construite par deux modules ; quelques chaînes de caractères et un « plus de deux cartes » à la place d'une constante.
- Les correctifs des bots ne changent aucun ordre : empreintes de fin identiques sur 27 parties de bots d'âges 2 et 3, avant et après.
- Performances : à 8 bots Difficile sur trois cartes, 0,58 à 0,73 ms par tick en moyenne, p99 de 1,25 à 2,97 ms, pour un tick de 50 ms ; la carte du système coûte environ 0,03 ms par tick, la Terre presque tout le reste.

## 1. Déterminisme et empreinte

Vérifié en lisant le code, sans écart trouvé :
- `ComputeHash` (`src/Sim/Simulation.Hash.cs:34`) prend, dès que la partie a le système (`TopAge >= 3`), `PetalDone`, le Flux, `GreatBeamId` et `GreatBeamTicksDone` de chaque joueur, et le Flux payé pour les recherches (`:44`) ; le Flux des productions passe par `HashProductionPaid` (`:59-69`), seulement quand le prix payé diffère du prix catalogue, pour garder les empreintes d'avant le lot 6p.
- `StateHashCoverageTests` vérifie par réflexion chaque champ des joueurs à l'âge 3 et chaque champ des entités dans une partie à trois cartes.
- `StateDump` (`src/Net/Diagnostics/StateDump.cs:34`) affiche le Flux, `PetalDone`, le Grand Faisceau et son décompte, et le rendement du Flux (qui rend visible l'ombre du Rideau) ; les prix payés y sont écrits avec tous leurs stocks (`Cost` est un `record struct`).
- `Map.Version` et l'étiquetage des régions du pathfinder (lot 10b, `src/Sim/World/Pathfinder.cs:200-224`) ne sont pas hachés, à raison : la version ne bouge qu'avec les cases (posées par la simulation seule), et les régions sont une fonction de la carte à cette version ; un appel du client au pathfinder ne change donc aucun résultat de la simulation.
- Aucune itération de dictionnaire dans `src/Sim` (garde-fou `Simulation_source_has_no_nondeterministic_constructs`) ; les tris ajoutés départagent toutes les égalités par id ou par index ; `SolarMapGenerator` n'utilise que des entiers et `FixTrig`.
- Égalité de deux Grands Faisceaux au même tick : le siège le plus bas gagne (`Simulation.GreatBeam.cs:114-124`, `return` au premier) ; déterministe, déjà signalé à Hugo par la revue du lot 6c (M1), laissé.

Corrigé, important pour l'avenir : `StateHashCoverageTests` ne changeait un prix (`Cost`) que par ses Crédits (`Different`, ancienne ligne 200), stock déjà haché par `HashEntity`.
On pouvait retirer de l'empreinte le Calcul, les Matériaux avancés, la Masse orbitale et l'Hélium-3 payés pour une recherche (`Simulation.Hash.cs:43`), ou n'importe quel stock sauf les Crédits des productions payées (`:67-68`), sans qu'aucun test ne casse : une désynchronisation sur ces prix serait passée inaperçue.
Le test change maintenant chaque stock d'un prix l'un après l'autre (`CostKindsOf`, `Bump` dans `src/Sim.Tests/StateHashCoverageTests.cs`), et un prix ajouté à une liste vide vaut 1 de chaque stock : une production payée n'est hachée que si son prix diffère du catalogue, et une entrée vide, hachée tout entière dès le premier changement, ne prouvait aucun stock.
Mutations jouées : la ligne 43 retirée, il échoue sur quatre stocks ; le Flux retiré de la ligne 68, il échoue aussi, à l'âge 1 comme à l'âge 3.

## 2. Trois cartes

Vérifié : toutes les recherches de cible et de gisement restent sur la carte de l'entité (liste de la critique de l'âge 2, inchangée) ; les règles nouvelles de l'âge 3 lisent la bonne carte :
- `SpeedOf` (`Simulation.Movement.cs`) prend le centre de la carte de l'unité ; `GatherAmount` (`Simulation.Climate.cs:89`) réserve le bonus de récolte orbitale à l'orbite (il valait pour « tout sauf la Terre » avant l'âge 3) ; `LightShade` ne compte que les joueurs présents dans le système et non vaincus.
- `CheckVictory` traite chaque carte perdue par son bit (`Simulation.cs:371-375`) ; `HoldsEveryOpenedMap` (`Simulation.GreatBeam.cs:99-104`) parcourt toutes les cartes dont l'âge est atteint ; les retours sont décrits par une table (`Deliveries`, `Simulation.Theatres.cs:130`).
- Les modules de bots tiennent chacun leurs listes par carte (`BotContext` la Terre, `OrbitModule` et `PetalModule` l'orbite, `SolarModule` le système) ; aucun ordre ne mélange deux cartes (`CheckOnOneMap` dans `BotSolarTests` le vérifie à chaque ordre).

Restent écrits pour une carte donnée, à raison : la Constellation (secteurs de la Terre), la Cohésion (unités sur Terre), les catastrophes climatiques et la charge thermique (Terre), le Pétale (orbite), le Grand Faisceau (système).

Corrigé, mineur : quatre affichages des outils console (`MatchRunner.cs:214` et `:295`, `PerfMode.cs:102`, `Program.cs:172`) testaient « plus de deux cartes » pour dire « la partie a le système » ; une partie de bac à sable à cartes de test les aurait trompés.
Ils lisent `TheatreIndex(GameContent.SolarTheatre) >= 0`.

## 3. Performances

Mesuré avec `src/Headless -c Release -- --perf --max-age 3 --minutes 20`, machine partagée avec d'autres agents (charge mesurée jusqu'à 88).

| Cas | Moyenne | p99 | Pire tick | Ticks > 5 ms |
| --- | --- | --- | --- | --- |
| 2 Difficile, départ début, âge max 3 | 0,09 ms | 0,26 à 0,29 ms | 10 ms | 1 sur 19 385 |
| 8 Difficile, départ début, âge max 3 | 0,32 ms | 1,0 ms | 8 ms | 1 sur 24 000 |
| 8 Difficile, départ système, trois cartes, graine 1 | 0,63 à 0,67 ms | 1,4 à 1,9 ms | 20 ms (150 ms une fois) | 3 à 14 sur 24 000 |
| idem, graine 2 | 0,58 ms | 1,25 ms | 5 ms | 0 |
| idem, graine 3 | 0,74 ms | 2,97 ms | 14 ms | 22 |
| Bots, 8 Difficile sur trois cartes | 0,20 à 0,23 ms | 0,44 à 0,90 ms | 7 à 24 ms | 2 à 10 |

Le pic de 150 ms (graine 1) et un passage de la graine 3 à 325 ms au pire tick sont de la charge : ils ne se reproduisent pas au passage suivant, avec les mêmes recherches de chemin, et les bots ralentissent aux mêmes ticks.
Où va le temps (instrumentation temporaire de `Step`, retirée) : la mise à jour des unités fait 0,52 ms sur 0,63 ; celles de la Terre en prennent 0,47 (récolte, attaque-déplacement, attente), celles du système 0,03 et celles de l'orbite 0,01.
Le système n'est donc pas un coût : une partie qui l'ouvre est plus lourde parce que les économies terrestres y sont plus grandes.
Les ordres des bots plafonnent à 152 à 174 points par tick, sous le budget de 300.
Rien à corriger.

Laissé, mineur : `FleetMath.Strength` (`src/Bots/Skirmish/FleetMath.cs:35`) est en vaisseaux x vaisseaux ennemis ; invisible à 20 vaisseaux par flotte, à revoir si les plafonds de flotte montent beaucoup (la critique du gameplay les touche).
`StartGreatBeamCountdown` parcourt les entités à chaque tick tant qu'un chantier occupe l'emplacement (`Simulation.GreatBeam.cs:132`) : quelques microsecondes.

## 4. Doublons dans les bots

Corrigé :
- Pilotage de la flotte : `OrbitModule.Fleet.cs` et `SolarModule.Fleet.cs` avaient chacun une copie mot pour mot du repli (`FallBack`), de l'attente en grille autour d'un point et de l'attaque-déplacement qui ne se répète pas.
  Ils sont dans `FleetMath` (`Losing` ligne 89, `Hold` ligne 100, `AttackMove` ligne 112) ; chaque module garde ce qui lui est propre (cibles, menaces, Plateformes, débris, Grand Faisceau).
  `PetalModule.Ids` était une troisième copie de `FleetMath.Ids` : retirée.
- Chaîne Nanofabrique et Pas de tir : `PetalModule.BuildChain` les construisait sur Terre, comme `OrbitModule.EarthWish` (appelé par la construction de la Terre, qui pense avant).
  Sur 27 parties de bots d'âges 2 et 3 (départs orbite et système, deux et quatre joueurs), retirer ces deux constructions du Pétale ne change aucune empreinte de fin : la copie n'y a donné aucun ordre.
  Ce n'est pas une équivalence démontrée : l'ancienne copie ignorait le plafond de chantiers de la Terre ; elle aurait pu bâtir une Nanofabrique détruite pendant que la Terre était saturée de chantiers, la construction de la Terre le fait plus tard.
  `BuildChain` attend maintenant ces deux bâtiments (`EarthWish` les pose) et ne construit que la Datacité (`PetalModule.cs:72`).
- `PetalModule.Refresh` reconnaissait un vaisseau par `Damage > 0 && Speed > 0` ; il lit `FleetMath.IsWarship` comme les autres modules (même résultat avec le contenu actuel).
- `FleetValue` en double, signalé à l'âge 2, avait déjà été fondu dans `FleetMath.Value` par le lot 7b.

Vérification : les 27 parties (`--max-age 2 --scenario orbite`, `--max-age 3 --scenario orbite` et `systeme`, `--teams 2v2`, départs début) rejouées avant et après chaque changement ; empreintes de fin identiques.

Laissé :
- La Datacité est demandée par deux modules pour deux raisons (`PetalModule` pour le Pétale, `SolarModule.EarthWish` pour la Graine et le Grand Faisceau) ; ils ne se recouvrent pas dans le temps (le second seulement après le Pétale), et les fondre changerait l'ordre de construction de la Terre.
- `OrbitModule.BuildFleet` et `SolarModule.BuildFleet` choisissent le vaisseau le plus en retard sur sa part voulue avec la même boucle de dix lignes, mais l'un a deux passes (Calcul manquant) et l'autre les rôles (Voiles, Remorqueurs) : un tronc commun demanderait des paramètres pour chaque différence.

## 5. Chaînes de caractères à la place de constantes

Vérifié : aucun bot ni aucune règle de la simulation ne nomme un contenu d'âge 3 par une chaîne ; les clés ont leurs constantes dans `GameContent` (`StellarForgeKey`, `SwarmSegmentKey`, `GreatBeamKey`...), et celles des gisements du système dans `SolarMapGenerator`.

Corrigé : `EconomyModule` et `BasicBot` lisaient l'ouvrier par `"worker"` ; ils lisent `GameContent.WorkerKey`.
Restent en chaînes des clés d'âge 1 sans constante (`"hq"` à `Simulation.cs:94`, les bâtiments de `ConstructionModule`) : hors du périmètre de l'âge 3.

Signalé (client, laissé à la critique du gameplay qui y travaille) : `ProgressionGuide.cs:266` et `:297` lisent `"station_module"` et `"return_capsule"`, qui n'ont pas de constante ; les bots les trouvent par leur livraison (`Returns.Unit`), le guide pourrait faire de même.
Les tables du client (`CommandGrid`, `Texts`, `ModelFactory`) sont indexées par clé : c'est leur forme, pas un oubli.

## 6. Tests qui ne prouvaient pas ce qu'ils disaient

Audit des tests de l'âge 3 par un sous-agent, en lecture seule, puis chaque constat vérifié dans le code et corrigé ; chaque correction a été vérifiée en mutation (la règle retirée, le test échoue).

| Test | Ce qu'il laissait passer | Correction |
| --- | --- | --- |
| `StateHashCoverageTests.Every_entity_field_changes_the_hash` | un stock d'un prix payé hors de l'empreinte (section 1) | chaque stock changé à son tour |
| `GreatBeamTests.The_great_beam_needs_twenty_segments...` | un chantier inachevé qui décompte (`IsComplete` retiré de `Simulation.GreatBeam.cs:133`) | 5 s de jeu après la pose, pas de décompte |
| `GreatBeamTests.Losing_a_map_suspends...` | la Terre ignorée par `HoldsEveryOpenedMap` (seule l'orbite était retirée) | nouveau `Losing_the_earth_suspends_the_countdown_too` |
| `GreatBeamTests.The_arche_path_is_cheaper...` | `>=` devenu `>` au seuil de Cohésion de l'Arche (seuls 60 et 49 étaient essayés) | seuil exact et juste en dessous |
| `PathfinderTests.A_walled_in_goal...` | des régions jamais recalculées (la dernière recherche atteignait sa cible en 40 cases, sans jamais lire les régions) | un mur de roche impose un détour de plus de 1 000 cases, compté dans le test ; le mur est posé avant une recherche encore bloquée, pour que seule la case libérée (un occupant, comme en partie) oblige à recalculer |
| `BotSolarTests.A_bot_lays_the_great_beam_only_once...` et `A_bot_short_of_compute...` | un ordre de pose refusé par la simulation (mauvaise case, Calcul absent) : les tests comptaient l'ordre, pas le chantier | le chantier doit exister ; le Grand Faisceau après le Substrat |
| `SolarOpeningTests.A_return_shuttle_brings_back...` | une Navette qui pose aussi les deux Cargos d'arrivée de l'orbite | aucun Cargo après l'atterrissage |

Vérifiés et solides, d'après le même audit : l'ombre du Rideau (trois joueurs, minimum et non somme, joueur vaincu), les améliorations d'écopage limitées à l'Hélium-3, le plafond des Orbites inclinées, les génies d'âge 3, la symétrie de la carte du système.

## 7. Recommandations

- Décisions d'Hugo encore ouvertes qui touchent ce code, sans changement ici : égalité de deux Grands Faisceaux au même tick (siège le plus bas), écopage d'âge 3 qui vaut aussi pour l'Hélium-3 de l'orbite, Rideau qui ombre les alliés (décisions 60 à 63).
- Les bots n'achètent aucune amélioration d'âge 3 (`BotContext.LastAge = 2`) : chantier de la critique du gameplay, qui ouvre `SolarModule.Upgrades.cs`.

## Vérifications

- Build sans avertissement, `dotnet test Kardashev.slnx` vert, `tools/verify.sh full` après fusion de `main` (ligne `VERIFY` dans le message de commit de fusion et le rapport de l'agent).
- Replays de référence d'âge 1, 2 et 3 identiques (aucun changement de `src/Sim`).

## Revue adverse

Rapport du sous-agent : `_sessions/2026-12-07-rts-futuriste-mvp/revue-critique-code-age3.md`.
Aucun bloquant ; il a vérifié caractère par caractère que le pilotage déplacé dans `FleetMath` est celui des deux modules, et que les tests du Grand Faisceau, des bots et de la Navette cassent sans leur règle.

Corrigé après la revue :
- I1 : le test d'empreinte ne prouvait pas les stocks des productions payées (une entrée vide est hachée tout entière dès qu'elle change) ; prix de remplissage à 1 partout, mutation du Flux de la ligne 68 attrapée.
- I2 : le test du pathfinder recalculait les régions à cause du mur de roche posé en même temps ; il n'échouait pas si `SetOccupant` cessait de changer la version de la carte, le cas réel ; mur posé avant, mutation attrapée.
- M1 : l'équivalence de `BuildChain` est mesurée, pas démontrée : écrit ici et dans le commentaire de `PetalModule`.
- M2 : commentaires de `_costKind` et `CostKindsOf` remis à leur place ; le champ statique reste (les tests d'une classe passent un par un).
- M3 : nombre de tests, chemin du scratchpad retiré.
- M4 : `BasicBot` lit aussi `GameContent.WorkerKey`.
