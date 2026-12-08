# Critique du code de l'âge 2

Revue du 8 décembre 2026, après la fusion des lots de l'âge 2 dans `main` (base `647b774`).
Périmètre : le code de la simulation multi-cartes (`src/Sim`), des bots (`src/Bots`), des outils console (`src/Headless`) et ce que le client en lit ; l'équilibrage, la lisibilité et les contrôles sont à la critique du gameplay et de l'interface.
`src/Net` et le menu multijoueur ne sont pas touchés (un agent réseau y travaille).
Règle suivie (décision d'Hugo) : modifier ou supprimer quand la confiance est haute, sinon signaler.

## En bref

- Aucun constat bloquant : pas de désynchronisation trouvée, l'empreinte d'état et `StateDump` couvrent tout l'état ajouté par l'âge 2, chaque recherche de cible reste sur la carte de l'entité.
- Corrigé : l'alerte « Pétale perdu » ne savait pas sur quelle carte il était quand toute l'orbite tombait ; l'empreinte d'une partie d'âge 1 dépendait de l'ordre des technologies dans le contenu ; l'index spatial était reconstruit deux fois par tick ; une recherche d'emplacement était copiée dans les bots.
- Le fichier le plus long de l'âge 2 (`OrbitModule.cs`, 626 lignes) est coupé en deux.
- Performances : 0,31 à 0,40 ms par tick en moyenne et 1,5 à 2,9 ms au p99 pour 8 bots Difficile sur l'anneau orbital à l'âge 2 (20 à 25 minutes de jeu), pour un tick de 50 ms ; les pires ticks (12 à 30 ms) restent sous le tick, et les ordres des bots plafonnent à 150 points par tick, la moitié du budget de 300.
- Point le plus important laissé ouvert : la règle du compteur de débris à 60 (coûts orbitaux doublés pour tous) n'existe pas dans le code, et il n'y a aucun replay de référence d'âge 2.

## 1. Déterminisme et désynchronisation

Vérifié en lisant le code, sans écart trouvé :
- `ComputeHash` (`Simulation.Hash.cs`) prend, dès qu'une partie a plus d'une carte, le théâtre de chaque entité, son bouclier d'arrivée, les prix d'âge 2 payés pour les recherches, les cartes tenues, `PlanetaryDone`, les quatre stocks d'âge 2, le Pétale et son décompte ; les champs de débris y sont dès qu'il en existe.
- `StateHashCoverageTests` vérifie déjà, champ par champ et par réflexion, les joueurs d'une partie d'âge 2 et les entités d'une partie à deux cartes ; les exemptions (économie par carte, foyers par carte, tampons de travail) sont toutes recalculées à chaque tick.
- `StateDump` (`src/Net/Diagnostics/StateDump.cs`) affiche le théâtre, le bouclier, les stocks d'âge 2, le Pétale, les cartes tenues, la population et l'énergie par carte et chaque champ de débris : le point laissé ouvert par le lot 7b est déjà fermé.
- Aucune itération de dictionnaire ni de flottant dans `src/Sim` ; les tris ajoutés (`ConstellationSectors`) départagent toutes les égalités ; la carte orbitale et l'anneau n'utilisent que des entiers et `FixTrig`, sans tirage aléatoire.
- Les sauvegardes sont des replays rejoués : aucun champ ne peut y manquer, et `MaxAge` est dans `MatchSetup`.

Corrigé, important pour l'avenir : l'empreinte d'une partie d'âge 1 n'incluait que les technologies placées en tête du contenu jusqu'à la première d'âge 2 (`Age1Techs`, une boucle qui s'arrêtait au premier changement d'âge).
Une technologie d'âge 1 ajoutée un jour après celles de l'âge 2 serait sortie de l'empreinte sans qu'aucun test ne casse, et une désynchronisation sur elle serait passée inaperçue.
`HashPlayer` filtre maintenant chaque technologie par son âge : même valeur aujourd'hui (les 4 replays de référence d'âge 1 restent identiques), quel que soit l'ordre demain.

## 2. Règles multi-cartes

Vérifié : chaque recherche qui choisit une autre entité filtre sur le théâtre (`FindNearestEnemy`, donc la cible des tourelles et de la Plateforme, `ReactToAttack`, `SourceAfterBuilding` par `NodeServedBy` et `PickNode`, `FindNearestDropOff`, `FindReplacementSource`, `NodeServedBy`, `PickNode` et ses places de travail, `UnitsOnTile`, `IsGatherable`, `EngageTarget`, `AssignInteraction`).
`UpdateBuild` et `UpdateRepair` ne filtrent pas, mais on n'y entre que par `AssignInteraction`, qui refuse une cible d'une autre carte.
Un ordre ne vise que les unités de la carte de sa première unité (`OwnUnits`), un chantier se pose sur la carte de ses ouvriers, un point de ralliement est borné à la carte du bâtiment.
Élimination (`CheckVictory`), retours par Module et Capsule (`Deliver`, refus et remboursement quand il n'y a pas de place), bouclier d'arrivée qui tombe au premier tir du protégé : conformes au plan, section 3.7 et 3.8.

Corrigé, mineur : quand un joueur perdait son Dock, tout ce qu'il avait en orbite mourait et était nettoyé dans le même tick, et l'annulation de son Pétale, constatée au tick suivant, partait avec une carte à -1 (`TheatreOfId` ne trouvait plus l'entité).
Le client ne pouvait donc pas proposer d'aller voir l'orbite depuis l'alerte.
Un Pétale est toujours en orbite : l'événement nomme l'orbite ; `PetalTests.Losing_the_orbit_loses_the_petal` le vérifie (il échoue sans la correction).
Aucun code du client ne lit encore la carte de cet événement (`Hud.Petal.cs`, `MatchStats.cs`) : rien ne change à l'écran aujourd'hui, la correction rend la donnée juste pour le jour où l'alerte sera cliquable.

Signalé, important : la règle du lot 6b « au-delà de 60 au compteur de débris, les coûts orbitaux doublent pour tous » n'est écrite nulle part.
Il faut d'abord un `Simulation.UnitCost` partagé par la simulation, les bots (`OrbitModule` lit les prix du contenu) et l'interface (`ShortCost`, infobulles), sinon la règle serait codée trois fois ; décision de design et chantier commun aux bots et à l'interface, donc laissé.
Les remboursements (annulation d'une production, retour refusé faute de place) lisent aussi le prix du contenu : ils devront passer par la même fonction, sinon un joueur paierait double et serait remboursé simple.

Signalé, mineur : `OpenOrbit` lève une exception si le Dock ne trouve aucune place dans 24 anneaux autour de son départ ; impossible aujourd'hui (la zone de départ est réservée contre les autres joueurs et ne porte aucun gisement), à garder en tête si la carte orbitale change.

## 3. Performances

Mesuré avec `dotnet run --project src/Headless -c Release -- --perf` (machine partagée avec d'autres agents : les pics isolés sans recherche de chemin sont du bruit de charge).

| Cas | Moyenne | p99 | Ticks au-delà de 5 ms |
| --- | --- | --- | --- |
| 4 bots Difficile, âge 1, 20 min | 0,255 ms | 5,3 ms | 247 sur 24 000 |
| 2 bots Difficile, âge 2, départ orbite, 20 à 25 min | 0,14 à 0,17 ms | 1,0 à 2,1 ms | 96 à 151 sur 24 000 |
| 8 bots Difficile, âge 2, anneau, départ orbite, 20 à 25 min | 0,31 à 0,40 ms | 1,5 à 2,9 ms | 49 à 235 sur 24 000 à 30 000 |
| Deux cartes pleines (2 x 120 de population sur Terre, 2 x 80 vaisseaux en orbite) | 0,03 à 0,10 ms | 0,2 à 0,7 ms | 1 à 10 sur 2 400 |

Un tick dure 50 ms : même à 8 joueurs sur deux cartes, la simulation en prend moins d'un centième en moyenne, et en lockstep c'est le pire tick qui compte.
Les pires ticks mesurés vont de 12 à 30 ms à l'âge 2, presque tous sans aucune recherche de chemin, donc de la charge de la machine (d'autres agents tournaient) ou du ramasse-miettes.
La revue adverse a mesuré sur 3 minutes seulement, machine chargée : 1,49 ms en moyenne, 20,7 ms au p99 et 29 ms au pire à 8 bots ; c'est sous le tick, mais à remesurer au calme avant de conclure sur la marge des premières minutes de l'orbite.
Les ticks lents de l'âge 1 viennent de quelques recherches de chemin terrestres qui explorent 20 000 à 47 000 cases ; ce n'est pas propre à l'âge 2.

Corrigé : `Step` construisait l'index spatial avant la mise à jour des unités, puis `SeparateUnits` le reconstruisait ; seul le second est lu.
Avec la carte orbitale (44 000 cases, 57 600 sur l'anneau), c'était un remplissage inutile par tick.
Aucun état ne change (index non haché, tests de replay identiques).

Ajouté à `--perf` : au-delà de l'âge 1, le duel puis une partie à 8 bots sur l'anneau (la mesure ne prenait que 2 joueurs, du temps où l'orbite n'avait que deux départs), sur la plus petite carte terrestre qui accepte le nombre de joueurs, et le pic du budget d'ordres de chaque bot.
Résultat : 144 à 150 points par tick au plus, jamais au-delà des 300 de `Simulation.CommandBudgetPerTick`, flotte comprise.

Laissé, mineur : `RecomputePlayerStats` et `CheckVictory` allouent un petit tableau à chaque tick ; invisible dans les mesures.

## 4. Incohérences entre lots, doublons, code laissé

Corrigé :
- `OrbitModule.Spot` recopiait la recherche d'emplacement de la simulation (`FindSite`, anneau par anneau, place libre tout autour) : `FindSite` est public avec un anneau de départ, et les bots d'orbite l'appellent.
  Même ordre de parcours, donc même comportement.
- Commentaires périmés : `BotContext.OnEarth` disait que seul le Centre spatial pouvait se trouver sur une autre carte ; l'aide de `SkirmishTools` disait qu'une partie au-delà de l'âge 1 prend deux joueurs.

Laissé, avec la raison :
- Bac à sable `--theatre orbit-test` et `--theatre test` (`MatchScene.Theatres.cs`, `Simulation.SandboxAddOrbit`, `SandboxAddTheatre`) : ce ne sont plus des contournements mais les montages du selftest, qui y fait apparaître des flottes tout de suite et vérifie le brouillard entre deux cartes de même nature, ce qu'une vraie partie ne permet pas sans jouer des minutes.
  Ils sont gardés par `IsSandbox`, et la sauvegarde y est refusée.
  Les retirer demanderait de réécrire `SelfTest.Theatres.cs` et `SelfTest.Fleet.cs`, fichiers partagés avec la critique de l'interface.
- `PetalModule.BuildChain` et `OrbitModule.EarthWish` font tous deux bâtir Nanofabrique et Pas de tir sur Terre, et `FleetValue` est écrit dans les deux modules : le lot 7c a mesuré l'équilibre des bots avec ce partage, le fondre changerait leur jeu.
  À regrouper au prochain travail sur les bots.
- `PetalModule.EnemyPetal` vise le Pétale ennemi du joueur au plus petit numéro, pas celui qui gagnerait le plus tôt : sans effet en duel, à revoir pour les parties à plus de deux joueurs avec le comportement des bots.
- `BotContext.IsAge2` compare l'énumération `ResourceKind` à `Credits` : juste tant que les stocks d'âge 2 restent après les trois premiers.
- `LandCapsule` cherche l'ouvrier par la chaîne `"worker"` alors que les autres clés ont leur constante dans `GameContent`.

## 5. Fichiers longs et sur-ingénierie

Corrigé : `OrbitModule.cs` (626 lignes) est coupé en `OrbitModule.cs` (listes, économie, retours, constructions, 377 lignes) et `OrbitModule.Fleet.cs` (composition de la flotte, frappe, repli, attente, 245 lignes), sans changer une ligne de logique.

Laissé : les plus longs fichiers sont dans le client (`SelfTest.cs` 968 lignes, `Hud.cs` 854, `PlayerInput.cs` 790), partagés avec les critiques de l'interface et du gameplay qui y travaillent en ce moment ; les couper en parallèle ferait des conflits pour rien.
Côté simulation, les nouveaux fichiers de l'âge 2 restent courts (`Simulation.Theatres.cs` 214 lignes, `Simulation.Debris.cs` 136, `Simulation.Petal.cs` 126), et je n'ai pas trouvé d'abstraction en trop.

## 6. Recommandations

- Enregistrer un replay de référence d'âge 2 (départ orbite, deux bots, dix minutes) dans `ReferenceReplayTests` dès que l'équilibrage de l'âge 2 se stabilise : aujourd'hui, un refactor de la simulation qui changerait le jeu en orbite ne serait vu que par les tests de scénario.
  Pas fait maintenant, car la critique du gameplay règle les coûts de l'âge 2 en parallèle et chaque réglage obligerait à le réenregistrer.
- Faire `Simulation.UnitCost` avant de brancher le seuil de débris (section 2).

## Vérifications

- Build sans avertissement (`dotnet build Kardashev.slnx`).
- `dotnet test Kardashev.slnx` : Sim 371 réussis (2 ignorés, comme avant), Net 63 réussis ; les 4 replays de référence d'âge 1 sont identiques.
- Selftest Godot : 227/227 en 1600 x 900, 229/229 en 1280 x 720, captures finales regardées.

## Revue adverse

Rapport du sous-agent : `_sessions/2026-12-07-rts-futuriste-mvp/revue-critique-code-age2.md`.
Aucun bloquant ; il a vérifié que l'index spatial supprimé n'était lu par personne, que le filtre par âge de l'empreinte hache exactement les mêmes valeurs, que `FindSite` parcourt les cases dans le même ordre que l'ancienne copie des bots, et qu'aucune ligne n'est perdue dans la coupe d'`OrbitModule`.

Corrigé après la revue :
- L'index spatial n'est valable que jusqu'au prochain changement de la liste d'entités : le commentaire de `BuildSpatialIndex` le dit, et l'ordre du tick du plan (section 3.5) est mis à jour, pour qu'un futur lecteur ne le lise pas périmé.
- `HashPlayer` parcourt les technologies avec une boucle indexée, sans allocation.
- `--perf` ne compte plus les abandons dans le budget d'ordres, comme la simulation.
- Commentaire de `BotContext.OnEarth` : `PetalModule` donne aussi des ordres en orbite.
- Rapport : p99 et pires ticks ajoutés aux performances, effet de la correction du Pétale ramené à ce qu'il est (aucun affichage ne lit encore cette carte), remboursements à faire passer par le futur `UnitCost`, liste des recherches filtrées complétée, constat sur `PetalModule.EnemyPetal`.

Écarté : la flotte qui attend centrée sur son Pétale plutôt qu'à côté (non vérifié en jeu, comportement des bots mesuré par le lot 7c, à voir avec la critique du gameplay).
