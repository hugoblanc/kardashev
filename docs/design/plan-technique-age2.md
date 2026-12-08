# Plan technique : plusieurs cartes vivantes dans une même partie (préparation de l'âge 2)

Plan du 8 décembre 2026, aucune ligne de code de jeu écrite ; version corrigée après une revue adverse le même jour.
Il traduit en architecture la décision d'Hugo du 7 décembre (`GDD.md`, section 4) : un plateau RTS par âge, les cartes des âges précédents restent jouables, et il faut battre une civilisation sur toutes les cartes qu'elle occupe pour l'éliminer.
Le contenu de l'âge 2 est dans `design-age2-planetaire.md` ; ce plan ne décrit que ce qu'il faut pour que plusieurs cartes vivent ensemble.
Il s'appuie sur la lecture du code au commit `5c47606` (fichiers cités dans chaque section) et sur la maquette `game/prototypes/space/` (`rapport-maquette-espace.md`).

## En bref

- **Une seule `Simulation` qui contient plusieurs théâtres**, pas une `Simulation` par carte.
  Un théâtre est une carte jouable : sa grille (`Map`), son chercheur de chemin (`Pathfinder`), son index spatial et sa définition (taille, bâtiment-ancre, zones de départ).
  L'état commun (stocks, Climat, Cohésion, génies, technologies, décrets) reste là où il est aujourd'hui, dans `Simulation` et `PlayerState`.
  La maquette recommandait « une simulation par carte » : c'est un écart assumé, justifié en section 2 ; le principe de la maquette (toutes les cartes au même tick, dans le même lockstep) est gardé.
- **Les identifiants d'entités restent globaux** et chaque entité porte le numéro de son théâtre.
  Un ordre désigne ses unités par leur seul identifiant, et le théâtre d'un ordre se déduit de ses unités : `Command` ne change pas.
- **Un seul `Step`, un seul tick, un seul générateur aléatoire, une seule empreinte** : le lockstep, les replays et les sauvegardes ne changent pas de nature.
  Seul `MatchSetup` gagne un champ (`MaxAge`), ce qui oblige à monter la version du protocole, des replays et des sauvegardes.
- **On passe d'une carte à l'autre par une production qui apparaît sur l'autre carte** (un Module de station construit sur Terre apparaît en orbite), pas par un état « en vol » : c'est le plus simple qui ferme la question, et cela garantit qu'une partie peut toujours finir.
- **Le client garde une seule `MatchScene`**, avec une vue (`WorldView`) par théâtre dont une seule est affichée, une caméra qui change de réglages à la bascule, et la liste des cartes en haut à droite comme dans la maquette.
- **Le coût de simulation n'est pas le risque** (0,056 ms par tick mesurés pour une partie d'âge 1, `rapport-gameplay-ouvriers.md`) ; le risque est le refactor de `src/Sim`, qui touche tous les fichiers `Simulation*.cs`, doit se faire seul, et doit prouver qu'il ne change rien à l'âge 1.
- Treize lots en quatre vagues (section 12) ; seul le lot 1 ne peut tourner en parallèle d'aucun autre lot de simulation.

## 1. Ce qui existe aujourd'hui

| Élément | Où | État actuel |
| --- | --- | --- |
| Carte | `Simulation.Map` (`src/Sim/Simulation.cs`), `src/Sim/World/Map.cs` | Une seule grille de 96 x 96 cases (`MatchSetup.MapSize`), terrain et occupation ; une trentaine d'usages dans `src/Sim`, 64 hors de `src/Sim` (client, bots, outils) |
| Entités | `Simulation._entities` et `_byId` | Une liste en ordre d'identifiant croissant, un dictionnaire de recherche jamais itéré, `_nextId` global |
| Chemins | `Simulation._pathfinder` (`src/Sim/World/Pathfinder.cs`) | Un A* sur la grille unique, plafonné à 8 000 cases explorées (`MaxExpandedNodes`) ; les unités volantes (`UnitDef.Flying`) vont en ligne droite |
| Index spatial | `BuildSpatialIndex` (`src/Sim/Simulation.Movement.cs`) | Une grille de cases reconstruite à chaque tick, dimensionnée sur `Map.Width x Map.Height`, qui ne sert qu'à séparer les unités qui se chevauchent |
| Recherches de cibles | `FindNearestEnemy`, `FindNearestDropOff`, `FindReplacementSource`, `NodeServedBy`, `SourceAfterBuilding`, `ReactToAttack` (`Simulation.Units.cs`), tourelles (`Simulation.Buildings.cs`), `RandomBuilding` (`Simulation.Cohesion.cs`), `HomeOf` | Parcourent toute la liste des entités, sans index |
| Ordre d'un tick | `Simulation.Step` | Ordres, modificateurs, statistiques des joueurs, revenus, bâtiments, unités (ordre d'identifiant), séparation, climat, systèmes, nettoyage, victoire |
| Victoire | `CheckVictory` et `Defeat` (`Simulation.cs`), `CompletePlanetary` (`Simulation.Planetary.cs`) | Un joueur sans bâtiment `IsHeadquarters` est battu et toutes ses entités meurent ; le Projet planétaire achevé gagne la partie, et rien ne remet le Projet à zéro (`PlanetaryActive` vaut `PlanetaryPath != None`, `PlayerState.Systems.cs`) puisque la partie s'arrête |
| État d'un joueur | `src/Sim/Entities/PlayerState*.cs` | Stocks, MW, population, `Home` (position du Centre de gouvernement), Cohésion, génie, technologies, décrets, Projet : tout est national |
| Ordres | `src/Sim/Commands/Command.cs` | 16 types, désignant les entités par identifiant ; le lancement de satellite est une technologie répétable (`IsLaunch`), pas un ordre |
| Réseau | `src/Net/Lockstep/LockstepSession.cs`, `src/Net/Protocol/MessageCodec.cs` | `ProtocolVersion = 4` ; `WriteSetup` écrit `MatchSetup` ; empreinte d'état tous les 20 ticks (`HashInterval`) |
| Replays et sauvegardes | `src/Net/Replays/Replay.cs` (format 3), `SaveGame.cs` (format 1) | Une sauvegarde est un replay rejoué jusqu'au tick sauvé ; `SaveGame.Read` traduit déjà toute erreur de lecture en message français |
| Contenu | `src/Sim/Content/GameContent*.cs`, empreinte `src/Net/ContentFingerprint.cs` | L'empreinte parcourt tout le contenu par réflexion, points de départ compris |
| Client | `game/scripts/Game/MatchScene.cs` et 21 fichiers qui lisent `Simulation.Entities` | Une `WorldView`, une `RtsCamera`, un `PlayerInput`, un `Hud`, un `MatchAudio`, tous branchés sur la `Simulation` entière |
| Bots | `src/Bots/IBot.cs`, `src/Bots/Skirmish/` | `Think(Simulation)` lit toute la simulation et rend des `Command` |
| Maquette | `game/prototypes/space/Boards/` | Quatre plateaux, dont seul l'âge 1 est une vraie simulation ; raccords de caméra et liste des cartes déjà écrits |

## 2. Une Simulation par carte, ou une Simulation à plusieurs théâtres

| Critère | A. Une `Simulation` par carte, plus un coordinateur | B. Une `Simulation`, plusieurs théâtres (retenue) |
| --- | --- | --- |
| État commun (stocks, Climat, Cohésion, génies, technologies, décrets) | Dupliqué dans chaque instance, à synchroniser à chaque tick ; il faut sortir de `Simulation` tous les systèmes (`Simulation.Cohesion.cs`, `.Genius.cs`, `.Research.cs`, `.Climate.cs`, `.Planetary.cs`) pour qu'ils ne tournent pas une fois par carte | Ne bouge pas : les systèmes tournent une fois par tick, comme aujourd'hui |
| Identifiants | Chaque instance compte depuis 1 : un ordre, une sélection, un événement doivent porter (carte, identifiant) partout, client et bots compris | Globaux : rien ne change pour les ordres, la sélection, les événements |
| Passage d'une carte à l'autre | Détruire dans une instance, recréer dans l'autre | Créer l'entité sur l'autre théâtre, dans la même liste |
| Hasard, empreinte, replays | Un générateur et une empreinte par instance, à combiner dans un ordre fixe | Inchangés |
| Victoire sur toutes les cartes | Le coordinateur interroge chaque instance | Une boucle sur les entités |
| Refactor de `src/Sim` | Faible dans `Simulation`, mais l'extraction des systèmes partagés est le même travail, en plus gros | Moyen : la grille, le chemin, l'index spatial, les recherches de cibles, l'apparition et le bornage des positions deviennent propres au théâtre de l'entité |
| Risque propre | Écarts entre les copies de l'état commun | Fuite d'une carte à l'autre (une unité qui vise une entité d'une autre carte), fermée par une liste fermée de recherches et un test (section 3.4) |

Choix : B.
L'option A n'évite pas le refactor, elle le déplace vers l'état commun, la partie la plus délicate du jeu (Cohésion, génies, Projet), et elle ajoute un problème d'identifiants qui touche le client, les bots et le réseau.
B garde l'invariant qui fait marcher le jeu aujourd'hui : un seul `Step(commands)`, une seule liste d'entités en ordre d'identifiant.

## 3. Le modèle dans `src/Sim`

### 3.1 Théâtre

- `TheatreDef` (contenu, nouveau fichier `src/Sim/Content/TheatreDefs.cs`) : clé (`ground`, `orbit`), âge qui l'ouvre, taille en cases, clé du générateur, clé du bâtiment-ancre, zones de départ par siège, budget du chercheur de chemin, nom affiché.
  Il entre dans `GameContent`, donc dans l'empreinte de contenu sans toucher au réseau.
- `Theatre` (simulation, nouveau fichier `src/Sim/World/Theatre.cs`) : index, définition, `Map`, `Pathfinder`, tableaux de l'index spatial.
- `Simulation.Theatres` : la liste, dans l'ordre du contenu ; le théâtre 0 est toujours la Terre.
- **`Simulation.Map` et `_pathfinder` disparaissent.**
  Les garder comme raccourcis vers la Terre laisserait compiler chaque usage oublié, qui enverrait une unité de l'orbite chercher son chemin sur la grille terrestre sans qu'aucun test de l'âge 1 ne casse.
  Dans `src/Sim`, chaque usage passe par `MapOf(e)` ou `PathfinderOf(e)` ; hors de `src/Sim`, le remplacement de `sim.Map` par `sim.Theatres[0].Map` est mécanique et fait dans le même lot.
- Tous les théâtres d'une partie sont créés par `Simulation.Create`, selon `MatchSetup.MaxAge` (nouveau champ, 1 par défaut) : une partie limitée à l'âge 1 n'a qu'un théâtre et se joue exactement comme aujourd'hui.
  La carte orbitale est générée au début de la partie, même si personne n'y entre avant vingt minutes : 220 x 200 cases, et rien à figer dans l'ordre du tick.
- La carte orbitale est fixe et symétrique : son générateur n'utilise pas de hasard, donc il ne touche pas au générateur de la partie et l'âge 1 consomme exactement les mêmes tirages qu'aujourd'hui.
  Si une carte d'un âge suivant a besoin de hasard, elle prendra un générateur à graine dérivée de celle de la partie, créé dans `Create`.
- L'âge 2 se joue de 2 à 8 joueurs (finitions de l'âge 2, `rapport-age2-finitions.md`) : à deux, la carte orbitale reste le duel en miroir ; à partir de trois, `OrbitMapGenerator.GenerateRing` fait un anneau symétrique par rotation, le globe au centre, un Dock par joueur dans l'orbite basse (alliés côte à côte) et une Lune entre deux Docks voisins, avec son L1 et le Pétale d'un des deux.

### 3.2 Entité

- `Entity.Theatre` (octet, 0 par défaut).
- La liste `_entities` reste la seule source de vérité, avec `_byId` et `_nextId` globaux.
- Pas de liste par théâtre dans la simulation : le code de la simulation itère `_entities` et filtre par théâtre, et le client et les bots filtrent sur `e.Theatre`.
  Une liste par théâtre tenue à jour serait une deuxième vérité, périmée dès qu'une entité apparaît hors de `Step` (bac à sable, points de départ).
  Si le filtrage pèse côté client, on ajoutera une aide `EntitiesIn(theatre)` qui filtre à la lecture.
- Les champs de débris de l'âge 2 sont des entités d'un nouveau genre, `EntityKind.Hazard`, propriétaire -1 : ni gisement (on ne les récolte pas, sauf le Remorqueur en V2), ni bâtiment ; le rendu, la mini-carte et les boucles qui sautent `Owner < 0` doivent le prévoir (lot 6b).

### 3.3 Ce qui devient propre au théâtre de l'entité

| Code | Changement |
| --- | --- |
| `SpawnNode`, `SpawnBuilding`, `SpawnUnit`, `SpawnUnitNear`, `FindFreeTileAround`, `UnitsOnTile` | Prennent un théâtre ; `SpawnUnitNear` le prend du bâtiment |
| `CanPlaceBuilding`, `ApplyBuild`, `EntityAtTile` (point de ralliement) | Carte du théâtre des ouvriers ou du bâtiment de l'ordre |
| `ClampToMap`, `ApplyPositional`, formations (`Simulation.Formation.cs`) | Bornes de la carte de l'unité |
| `FollowPath`, `Unstick`, `RequestPath`, `PickWorkSpot`, `AtWork` (`Simulation.Movement.cs`, `.Units.cs`) | Carte et chercheur de chemin du théâtre de l'unité |
| `BuildSpatialIndex`, `SeparateUnits` | Une grille par théâtre ; deux unités de théâtres différents ne se repoussent jamais |
| Recherches de la section 3.4 | Seulement dans le théâtre de l'unité |
| `HomeOf` et `PlayerState.Home` | Un « chez soi » par théâtre (Centre de gouvernement sur Terre, Dock en orbite), pour que les égalités se départagent vers chez soi sur chaque carte, comme aujourd'hui sur Terre |
| `CleanupDead` | Libère la case sur la carte du théâtre de l'entité |
| `UpdateFloods` (`Simulation.Climate.cs`) | Inondations sur la Terre seulement |
| Points de départ et bac à sable (`Simulation.Scenario.cs`, cadre miroir compris, `.Sandbox.cs`) | Théâtre 0 par défaut, paramètre pour l'âge 2 |

La liste n'est pas une garantie : la garantie est que `Simulation.Map` n'existe plus, donc que le compilateur trouve chaque usage.

### 3.4 Aucune interaction entre cartes hors des règles prévues

Le risque propre de l'option B est une fuite : une tourelle en orbite qui tire sur un char posé aux mêmes coordonnées sur Terre.
Les recherches qui choisissent une autre entité forment une liste fermée, à munir chacune d'un filtre `e.Theatre == from.Theatre` :
`FindNearestEnemy`, `ReactToAttack` (appel à l'aide), `FindNearestDropOff`, `FindReplacementSource`, `NodeServedBy`, `SourceAfterBuilding`, `UnitsOnTile`, la cible des tourelles (`Simulation.Buildings.cs`), `Interact` et `AssignInteraction` (cible d'un ordre).
`RandomBuilding` (grèves) reste national : une grève peut frapper un bâtiment de n'importe quelle carte.
Toute nouvelle fonction qui choisit une entité entre dans cette liste ; une interaction entre deux théâtres n'existe que si elle est écrite exprès (section 3.7, et en V2 la frappe orbitale).
Test de garde : deux armées ennemies et deux bases (ouvriers, dépôts, tourelles) posées aux mêmes coordonnées sur deux théâtres pendant une minute ne se font aucun dégât, ne se repoussent pas, ne se prennent jamais pour cible, et aucun ouvrier ne dépose sur l'autre carte.

### 3.5 Ordre de mise à jour d'un tick

Le `Step` garde sa structure ; ce qui change est en gras.

1. `Events.Clear`, annonce du point de départ, arrêt si la partie est finie.
2. Application des ordres, dans l'ordre canonique fourni par le lockstep (joueur, puis ordre d'émission) ; **chaque ordre est ramené au théâtre de ses entités** (section 4.1).
3. Modificateurs, puis statistiques des joueurs : **population et réseau électrique calculés par théâtre**, revenus fixes nationaux.
4. Bâtiments (production, recherche, construction), toutes cartes confondues, en ordre d'identifiant ; **une production destinée à une autre carte y apparaît tout de suite** (section 3.7).
5. Unités, toutes cartes confondues, en ordre d'identifiant global, chacune avec la carte et le chemin de son théâtre.
6. **Index spatial de chaque théâtre**, dans l'ordre des théâtres, puis séparation par théâtre (l'index n'est construit qu'ici, juste avant d'être lu : critique du code de l'âge 2).
7. Débris (dégâts par seconde aux unités en orbite).
8. Climat, puis systèmes nationaux (Cohésion, génie, Projet planétaire, Premier Pétale), une seule fois.
9. Nettoyage des morts, victoire (section 3.8).

Mettre à jour les unités en ordre d'identifiant global plutôt que théâtre par théâtre ne change rien au déterminisme (il faut seulement un ordre fixe) et laisse l'âge 1 identique à aujourd'hui.

### 3.6 État commun et état propre à une carte

| État | Portée | Remarque |
| --- | --- | --- |
| Stocks (Nourriture, Matériaux, Crédits, puis les ressources de l'âge 2) | National | GDD, arbitrage 18 (proposition à confirmer) |
| Climat (°C), paliers, part de responsabilité | Partagé par tous, toutes cartes | `ClimateNanoDeg` ne bouge pas ; la Charge thermique de l'âge 2 et le Pare-soleil y écrivent |
| Cohésion, décrets, grèves, émeutes | National | |
| Génie, technologies, Projet planétaire | National | `HasCompletedBuilding` et `MeetsRequirements` cherchent sur toutes les cartes |
| Réseau électrique (MW produits, consommés, renouvelables, fusion) | Par théâtre | `PlayerState` gagne un tableau par théâtre ; les propriétés actuelles (`EnergyProduced`...) désignent la Terre, pour que le HUD de l'âge 1 ne change pas |
| Population et plafond | Par théâtre | Même schéma ; le plafond dur (`PopulationHardCap`) s'applique par théâtre |
| Indice Kardashev | National | Somme des MW produits sur toutes les cartes |
| Part propre du réseau (voie Transition du Projet) | National | Somme sur toutes les cartes |
| Entités, carte, chemins, index spatial, « chez soi » | Par théâtre | Section 3.3 |
| Brouillard de guerre | Par théâtre, côté client | Il n'existe pas dans la simulation ; la vision terrestre des Constellations est une règle du client (lot 6b) |

Les lecteurs du réseau par théâtre sont : `EnergyRatio` (vitesse de production, de recherche, revenus des bâtiments, qui prend le ratio de la carte du bâtiment), `KardashevIndex` et `CleanEnergyPercent` (somme), et `PlanetaryBlocker` (somme).

Empreinte d'état (`ComputeHash`, `HashSystems`) et `StateDump` : on y ajoute le théâtre de chaque entité, les tableaux par théâtre de `PlayerState`, les théâtres où chaque joueur est entré, l'état « Projet achevé », et chaque nouvel état des lots suivants (stocks, compteur de débris).
Ces ajouts ne s'appliquent que si la partie a plus d'un théâtre : une partie limitée à l'âge 1 garde exactement l'empreinte d'aujourd'hui, ce qui permet de prouver que le refactor ne change rien (lot 0).
Règle pour tous les lots de simulation : un état ajouté qui n'est pas dans l'empreinte et dans `StateDump` empêche le lot d'être fini.

### 3.7 Passer d'une carte à l'autre

Un seul mécanisme dans le MVP : **la production vers une autre carte**.
Un bâtiment produit une unité ou un bâtiment dont la définition porte un théâtre d'arrivée ; à la fin de la production, l'objet apparaît sur ce théâtre, dans la zone de départ du joueur (`TheatreDef`), sur la première place libre.
Il n'y a pas d'état « en vol » : pas d'entité hors de toute carte à exclure de chaque boucle, pas de règle d'arrivée.
Depuis le lot 1, `Entity.Theatre` n'est écrit qu'à l'apparition d'une entité, et les mises à jour d'ordre (`UpdateBuild`, `UpdateRepair`, dépôt) supposent leur cible sur la même carte : si un jour une entité change de carte sans être recréée, ce sera par une seule fonction qui vide ses ordres, son chemin, sa file et ses cibles.

| Production | Où elle se lance | Où elle apparaît | Rôle |
| --- | --- | --- | --- |
| Lancement de satellite (technologie répétable existante, `IsLaunch`) | Centre spatial, Terre | Une Constellation en orbite basse, près du Dock, si le joueur est entré en orbite | Le lancement de l'âge 1 garde son rôle et gagne un effet |
| Module de station | Pas de tir, Terre | Un Dock orbital dans la zone de départ du joueur | Revenir en orbite après avoir perdu son Dock |
| Capsule de retour | Dock, orbite | Un chantier de Centre de gouvernement et trois Ouvriers dans la zone de départ terrestre du joueur | Revenir sur Terre après l'avoir perdue |

Le Module et la Capsule ne sont productibles que si le joueur a déjà achevé son Projet planétaire, et chacun coûte cher et prend du temps, pour que revenir reste un pari.
Ils garantissent qu'une partie peut finir : un joueur chassé d'une carte peut toujours y revenir, et son adversaire peut toujours l'y atteindre en allant le chercher sur la carte qu'il tient encore.
Seule règle d'arrivée (lot 7b, décision du coordinateur du 8 décembre) : le Dock d'un Module et le chantier d'une Capsule ont un bouclier de 90 s qui tombe au premier tir du protégé (`Simulation.ArrivalShield.cs`) ; sans lui, deux joueurs tenant chacun une carte différente s'échangeaient des retours sans fin (`rapport-age2-lot7b.md`).
Le vrai voyage, avec un trajet visible et interceptable (flottes entre planètes, Atterrisseur), est pour l'âge 3 ou la V2 ; il prendra la forme d'un état de transit le jour où un vol a une durée qui compte.

### 3.8 Ouverture d'une carte, ancres et élimination

- `PlayerState` gagne `EnteredTheatres` (un masque de bits, pas un ensemble haché) ; la Terre y est dès le départ.
- `PlayerState` gagne `PlanetaryDone`, mis à vrai quand le Projet s'achève ; `PlanetaryActive` devient `PlanetaryPath != None && !PlanetaryDone`.
  Sans cela, le Projet se réachèverait à chaque tick dès qu'il ne termine plus la partie.
  Les lecteurs du Projet côté bots (`PlanetaryPlan.cs`, `TacticsModule.cs`, qui attend la fin du Projet) et côté HUD (compte à rebours) doivent lire `PlanetaryDone`.
- `CompletePlanetary` (`Simulation.Planetary.cs`) : si `MaxAge` vaut 1, victoire comme aujourd'hui ; sinon, le joueur entre dans le théâtre `orbit`, son Dock y apparaît dans sa zone de départ avec deux Cargos et 200 Masse orbitale (provisoirement des Matériaux tant que le lot 6a n'existe pas), et un événement `TheatreOpened` prévient tout le monde.
- Les zones de départ sont réservées : la carte orbitale marque les cases de chaque zone comme non constructibles pour l'adversaire, pour que le premier arrivé ne puisse pas bâtir sur le départ de l'autre.
- L'ancre d'un théâtre est nommée par sa `TheatreDef` (Centre de gouvernement pour la Terre, Dock orbital pour l'orbite), pas par `IsHeadquarters` : ce marqueur porte aujourd'hui d'autres effets (université du génie, revenus, choix des bots), que le Dock ne doit pas hériter.
- `CheckVictory` devient : pour chaque joueur et chaque théâtre où il est entré, chercher une ancre vivante.
  Un joueur qui n'a plus d'ancre dans un théâtre en est chassé : ses entités de ce théâtre meurent, il en sort, événement `TheatreLost`.
  Un joueur qui n'est plus dans aucun théâtre est battu (`Defeat`, inchangé) ; la fin de partie (une seule équipe restante) ne change pas.
- Avec un seul théâtre, cette règle est exactement celle d'aujourd'hui.
- Reste possible : deux joueurs qui se tiennent chacun une carte et ne vont jamais chercher l'autre.
  Le jeu leur en donne les moyens (section 3.7) ; faut-il en plus un garde-fou de durée ? Question posée à Hugo (section 13), elle ne bloque aucun lot.

## 4. Réseau lockstep

### 4.1 Ordres

- `Command` ne change pas : le théâtre d'un ordre est celui de sa première entité valide (unité, bâtiment, ouvrier) ; les entités de l'ordre qui sont sur un autre théâtre sont ignorées, comme le sont aujourd'hui les unités d'un autre joueur.
- `Build` place le chantier sur la carte des ouvriers ; `SetRally` et les positions de `Move`, `AttackMove`, `Patrol` sont bornées à la carte des unités.
- Une position cliquée sur la carte affichée n'a de sens que pour les unités de cette carte : le client n'envoie que les unités sélectionnées sur la carte affichée (section 7).
- Les ordres nationaux (`SetDecree`, `HostGenius`, `Resign`) n'ont pas de théâtre.
- Si un jour un ordre doit viser une carte sans entité (frappe orbitale sur un point de la Terre), il portera la carte visée dans un champ dédié ; ce n'est pas utile au MVP.

### 4.2 Protocole et session

- `MessageCodec.ProtocolVersion` passe de 5 à 6 (fait au lot 2 ; la nuit l'avait déjà montée de 4 à 5) : `WriteSetup` écrit `MatchSetup.MaxAge`.
  Le salon refuse déjà deux versions différentes (`HelloMessage`).
- `LockstepSession`, `InputBuffer`, `HashChecker` et `DelayEstimator` ne changent pas.
- `StateDump` (`src/Net/Diagnostics/StateDump.cs`, l'état écrit en texte pour comparer deux machines après une désynchronisation) suit l'empreinte (section 3.6).
- Test : deux machines en mémoire (`InMemoryNetwork`), un joueur qui ouvre l'orbite, des ordres sur les deux cartes, une Capsule de retour ; même empreinte à chaque point de contrôle.

## 5. Replays et sauvegardes

- `Replay` passe au format 6 (fait au lot 2, après le format 5 de la nuit ; `src/Net/Replays/Replay.cs`) parce que les réglages contiennent `MaxAge` ; `SaveGame` passe au format 2 pour que l'ancienne sauvegarde soit refusée par son en-tête, avec le message français qui existe déjà (« Format de sauvegarde 1 non pris en charge »).
  Aucune conversion : ni replay ni sauvegarde n'existe hors de la machine d'Hugo.
- Les points de départ (`src/Sim/Scenarios/ScenarioDef.cs`) gagnent `orbite` : les deux joueurs déjà entrés en orbite avec leur Dock, des Cargos et des ressources.
  Un point de départ déclare l'âge minimal qu'il exige ; `orbite` impose `MaxAge` au moins 2, et `Create` refuse la combinaison contraire.
  C'est le point de départ de tous les tests et captures de l'âge 2, pour ne pas jouer vingt minutes d'âge 1 à chaque essai (même raison que `rapport-checkpoints.md`).

## 6. Contenu

- Les définitions de l'âge 2 vivent dans de nouveaux fichiers partiels (`GameContent.Age2*.cs`), pas dans `GameContent.cs`, qui est partagé.
- `BuildingDef` et `UnitDef` gagnent le théâtre où ils existent, et éventuellement le théâtre d'arrivée (section 3.7) ; la grille de commandes du client n'affiche que ce qui se construit sur la carte affichée, et la simulation refuse un `Build` ou un `Train` hors de son théâtre.
- `Cost` (aujourd'hui Nourriture, Matériaux, Crédits) gagne les ressources de l'âge 2 ; c'est le changement de contenu le plus large (affichage des coûts, `CanAfford`, `Pay`, `Refund`), regroupé dans le lot 6a.
- La carte orbitale a son générateur (`src/Sim/World/OrbitMapGenerator.cs`) : globe et Lune en cases infranchissables, orbites et emplacements, gisements de régolithe et d'astéroïdes, zones de départ symétriques par rapport à l'axe Terre-Lune.
- Les vaisseaux sont des unités non volantes sur une carte presque vide : le A* actuel les fait contourner le globe et la Lune sans nouveau système de déplacement.
  Deux réglages à prévoir : le budget du chercheur de chemin par théâtre (`TheatreDef`, au lieu des 8 000 cases fixes, trop justes pour contourner un globe sur 220 x 200 cases) et la recherche de place libre autour d'un bâtiment (`FindFreeTileAround`, 6 anneaux aujourd'hui), à élargir pour les gros Docks ; un lissage de chemin si les trajets paraissent crénelés.
- Ordre de grandeur des coordonnées : 220 cases au plus en orbite, 300 à l'âge 4, très loin de la limite mesurée de `FixVec2.Distance` (46 340 unités, `rapport-maquette-espace.md`).

## 7. Client

- **Une seule `MatchScene`, avec bascule**, plutôt qu'une scène par carte : le HUD, l'audio, l'écran de fin, la sauvegarde rapide et le pilote de match (`MatchDriver`) restent uniques, et la maquette montre que la bascule tient en une seconde avec le raccord.
- **Une `WorldView` par théâtre**, toutes créées au départ, une seule visible.
  Une vue cachée ne met pas à jour ses visuels à chaque image : elle se resynchronise quand elle redevient visible.
  Son brouillard de guerre est mis à jour à 2 Hz, pour que le dernier état vu des ennemis reste juste quand on revient (règle de `CLAUDE.md` : ne jamais afficher l'état réel d'un ennemi hors de vue).
- **Tout ce qui lit `Simulation.Entities`** (21 fichiers du client) filtre sur la carte affichée : vues, sélection (`Picking.cs`, `PlayerInput.cs`), mini-carte, directeur de caméra, statistiques.
- **La caméra** (`RtsCamera`) garde un réglage par théâtre : taille de carte, bornes de zoom, plan lointain, dernière position.
  Gestes de la maquette : double-clic sur un cercle doré pour descendre, molette en butée de dézoom pour remonter, clic sur un onglet ; raccord de 1,1 s repris de `game/prototypes/space/Boards/BoardProto.cs`.
- **Rendu de la carte orbitale** : un constructeur de plateau spatial (`game/scripts/Render/SpaceBoard.cs`) qui reprend le globe (`Earth.cs`), les anneaux d'orbite et la Lune de la maquette, à la place de `TerrainBuilder` pour ce théâtre.
- **`PlayerInput`** : la sélection est propre à chaque carte et se retrouve quand on revient ; un groupe de contrôle ne sélectionne que ses membres de la carte affichée ; un ordre ne part qu'avec les unités de la carte affichée.
- **La liste des cartes en haut à droite** (`game/scripts/Ui/TheatreTabs.cs`, nouveau fichier) : un onglet par carte de la partie, une pastille par civilisation présente, le compteur de débris sur l'onglet orbital, un signal « combat » quand une entité du joueur est touchée sur une carte non affichée.
- **Alertes d'une carte non affichée** : le client retrouve la carte d'un événement par son entité (`SimEvent.A`) ; pour une entité déjà morte, `SimEvent` gagne le théâtre, rempli par une aide unique `Emit(type, entité, ...)` qui le lit sur l'entité, plutôt qu'un paramètre optionnel qu'on oublierait.
  Une attaque, un bâtiment achevé ou une recherche finie sur une autre carte produit une alerte cliquable qui bascule et centre la caméra.
- **Barre du haut** : les ressources de la carte affichée et son réseau électrique (`Hud.TopBar.cs` et un nouveau partiel `Hud.Theatres.cs`, pas de grosse modification de `Hud.cs`).
- **Mini-carte, audio, écran de fin** : la mini-carte montre la carte affichée ; l'audio ne joue les sons de position que pour la carte affichée et garde les alertes de toutes les cartes ; l'écran de fin liste les cartes tenues par chacun.
- **Lancer une partie ouverte à l'âge 2** : une case « Âge maximal » dans le menu et le salon (`MainMenu.cs`, menu multijoueur), enregistrée dans les options de sauvegarde ; `--max-age 2` en ligne de commande, et `--scenario orbite` qui l'impose.
- **Tests dans le vrai client** : `SelfTest.Theatres.cs` (nouveau partiel) bascule de carte, donne un ordre sur chaque carte, vérifie qu'aucun ordre ne mélange deux cartes, déclenche une alerte d'une carte cachée, et capture les deux cartes en 1600 x 900 et 1280 x 720.

## 8. Bots

- Aujourd'hui, les modules de `src/Bots/Skirmish/` parcourent toutes les entités : dès qu'il y a deux cartes, un bot enverrait son armée terrestre attaquer un Dock en orbite.
  Premier travail, mécanique : `BotContext` ne lit que les entités de la Terre.
- Ensuite un module de l'orbite (`OrbitModule.cs`), qui joue la carte orbitale avec les mêmes rôles que sur Terre : économie (Cargos, hélium-3), construction (Base lunaire, centrales en géostationnaire), armée (triangle de l'orbite), tactique (défendre le Dock, disputer L1), retour par Module ou Capsule.
  `PlanetaryPlan.cs` et `TacticsModule.cs` doivent savoir que, dans une partie ouverte à l'âge 2, le Projet ouvre une carte au lieu de gagner (`PlanetaryDone`).
- Les bots ne tournent que sur la machine de leur siège et ont droit aux `double` : rien ne change pour le déterminisme.

## 9. Performances

- Simulation : 0,056 ms par tick en moyenne pour une partie d'âge 1 (`rapport-gameplay-ouvriers.md`), soit environ 1 ms par seconde de jeu à 20 ticks par seconde.
  Une deuxième carte avec un plafond de population par théâtre double au pire le nombre d'unités ; les recherches de cibles parcourent toutes les entités, donc leur coût croît comme le carré du nombre d'entités : à mesurer, pas à supposer.
  `--perf` gagne un cas « deux théâtres pleins », avec l'empreinte finale pour vérifier qu'une optimisation ne change rien.
- L'index spatial est dimensionné sur la carte : 96 x 96 puis 220 x 200 cases, reconstruit deux fois par tick ; s'il pèse, ne reconstruire que les théâtres occupés.
- Client : le vrai coût est le rendu ; une seule vue visible et des vues cachées sans mise à jour de visuels le bornent à celui d'aujourd'hui, plus le brouillard des cartes cachées à 2 Hz.

## 10. Règles de déterminisme ajoutées

Elles complètent celles de `CLAUDE.md` et sont vérifiées par des tests.

- Les théâtres sont toujours parcourus dans l'ordre de leur index ; les entités dans l'ordre d'identifiant global.
- Aucun générateur aléatoire n'est créé en cours de partie.
- Les ensembles de théâtres sont des masques de bits ou des listes, jamais des ensembles hachés.
- Tout état ajouté entre dans l'empreinte et dans `StateDump` (section 3.6).
- Le test `Simulation_source_has_no_nondeterministic_constructs` couvre les nouveaux fichiers sans changement, puisqu'il lit tout `src/Sim`.

## 11. Risques

| Risque | Parade |
| --- | --- |
| Le refactor du lot 1 change l'âge 1 sans qu'on le voie | Lot 0 : un replay de référence, vérifié avant et après le refactor |
| Un usage oublié de la carte terrestre dans `src/Sim` | `Simulation.Map` supprimé : le compilateur trouve chaque usage |
| Conflits avec les branches en cours qui touchent `src/Sim` | Le lot 1 commence après la fusion des agents de la nuit qui touchent `src/Sim` (au moins ouvriers et menu-multi), et se fusionne avant tout autre lot de simulation |
| Fuite d'interaction entre cartes | Liste fermée des recherches (section 3.4) et test des deux bases superposées |
| Projet planétaire qui se réachève, bots et HUD qui attendent sa fin | `PlanetaryDone` dans le lot 4, avec ses lecteurs |
| Partie qui ne peut pas finir | Module de station et Capsule de retour dans le MVP (section 3.7) |
| Un bot qui ignore la deuxième carte, ou qui y envoie tout | Lot 7a avant le lot 4 |
| Micro-gestion à plusieurs écrans | Alertes cliquables dès le lot 5b ; la question du gouverneur reste à Hugo (GDD, section 6, point 7) |

## 12. Découpage en lots

Chaque lot est confiable à un agent dans son worktree, avec la définition de « fini » de `CLAUDE.md` (build sans avertissement, `dotnet test Kardashev.slnx` vert, `--selftest` en 1600 x 900 et 1280 x 720 quand le client est touché, captures regardées, revue adverse), plus la règle de la section 3.6 pour les lots de simulation.

### Vague 1 : en parallèle

**Lot 0 + 1. Les théâtres dans la simulation, sans rien changer à l'âge 1** (un seul agent, le lot 0 en premier).
- Lot 0 : un replay de référence (`src/Sim.Tests/Data/reference-age1.kdrp`, une partie de 20 minutes entre deux bots Normal, graine 1), enregistré sur `main` juste avant le refactor, et un test qui le vérifie (`ReplayPlayer.Verify` : mêmes empreintes à chaque point de contrôle).
  Le replay ne dépend pas des bots (il ne contient que des ordres), mais il dépend des règles : il cassera à la première fusion qui change volontairement le jeu.
  Il sert à la durée du lot 1 et est retiré à sa fusion ; l'intégrateur le réenregistre si une autre fusion change le jeu pendant le lot.
- Lot 1 : `TheatreDef`, `Theatre`, `Entity.Theatre`, `MatchSetup.MaxAge`, suppression de `Simulation.Map` et de `_pathfinder`, toutes les adaptations des sections 3.3 et 3.4, l'empreinte conditionnelle (section 3.6), un théâtre de test vide accessible au bac à sable (`Simulation.Sandbox.cs`).
- Fichiers : `src/Sim/World/Theatre.cs` (nouveau), `src/Sim/Content/TheatreDefs.cs` (nouveau), `src/Sim/MatchSetup.cs`, `src/Sim/Entities/Entity.cs`, `src/Sim/Entities/PlayerState.cs` (`Home`), tous les `src/Sim/Simulation*.cs`, et le remplacement mécanique de `sim.Map` dans `game/scripts`, `src/Bots`, `src/Headless`, `src/Net`, les tests.
- Tests : le replay de référence vérifié ; tous les tests existants verts sans modification de leur logique ; deux bases ennemies superposées sur deux théâtres sans interaction (section 3.4) ; une partie à deux théâtres jouée deux fois donne la même empreinte ; un chemin calculé sur le théâtre 1 ignore les obstacles du théâtre 0.
- Conflits : très élevés avec tout ce qui touche `src/Sim`, et larges mais mécaniques hors de `src/Sim` ; aucun autre lot de simulation pendant celui-ci, fusion à un moment calme.

**Lot 2. `MaxAge` dans les formats.**
- `MatchSetup.MaxAge` dans `MessageCodec.WriteSetup` et `ReadSetup`, `ProtocolVersion` 6, `Replay` format 6, `SaveGame` format 2, `MaxAge` dans `StateDump` et dans les options de sauvegarde.
- Fait : `rapport-age2-lot2.md`.
- Fichiers : `src/Net/Protocol/MessageCodec.cs`, `src/Net/Replays/Replay.cs`, `src/Net/Replays/SaveGame.cs`, `src/Net/Diagnostics/StateDump.cs`, `src/Net.Tests/*` ; le champ `MaxAge` de `MatchSetup.cs` est posé par celui des lots 1 ou 2 qui passe le premier.
- Tests : aller-retour de `MatchSetup` avec `MaxAge` ; replay au format 5 et sauvegarde au format 1 refusés proprement.
- Conflits : faibles. Petit lot, à confier au même agent qu'un autre petit travail réseau si besoin.

**Lot 9. Les modèles 3D de l'orbite** (seulement après le choix d'Hugo sur captures, section 13).
- Dock orbital, Base lunaire, Centrale solaire orbitale, Plateforme de défense, Cargo, Chasseur, Frégate, Torpilleur, Constellation, champ de débris, dans le style de `direction-artistique.md`.
- Fichiers : `art/models/*.py` (nouveaux), `game/assets/models/*.glb`, une ligne par modèle dans `ModelRegistry`.
- Conflits : `art/lib/kit.py` et `art/lib/palette.py`, à modifier par ajouts localisés.

### Vague 2 : après la fusion du lot 1, en parallèle

**Lot 3. La carte orbitale dans la simulation.**
- `TheatreDef` `orbit` (zones de départ réservées, budget du chercheur de chemin), `OrbitMapGenerator`, gisements de régolithe et d'astéroïdes en ressources provisoires (Matériaux), Dock orbital (ancre) et trois vaisseaux de test (Cargo, Frégate, Chasseur) aux coûts provisoires, emplacements L1 et géostationnaires marqués sur la carte, « chez soi » orbital.
- Fichiers : `src/Sim/World/OrbitMapGenerator.cs` (nouveau), `src/Sim/Content/GameContent.Age2Orbit.cs` (nouveau), `src/Sim/Content/TheatreDefs.cs`, `src/Sim/World/Pathfinder.cs` (budget en paramètre).
- Tests : carte symétrique pour deux joueurs ; un Cargo récolte et dépose au Dock ; une Frégate contourne le globe ; une flotte en attaque-déplacement combat une flotte ennemie ; l'adversaire ne peut pas bâtir dans la zone de départ de l'autre.
- Conflits : faibles (nouveaux fichiers).

**Lot 5a. Le client voit plusieurs cartes.**
- Une vue par théâtre, filtre de tous les lecteurs de `Simulation.Entities`, sélection et ordres limités à la carte affichée, bascule et raccord, caméra par théâtre, `SpaceBoard`, `--theatre orbit` ; testé contre le théâtre de test du bac à sable, puis contre la carte orbitale quand le lot 3 est fusionné.
- Fichiers : `game/scripts/Game/MatchScene.cs`, `PlayerInput.cs`, `Picking.cs`, `game/scripts/Render/WorldView.cs`, `RtsCamera.cs`, `FogOfWar.cs`, `SpaceBoard.cs` (nouveau), `game/scripts/Ui/Minimap.cs`, les autres lecteurs de `Entities`, `SelfTest.Theatres.cs` (nouveau partiel).
- Tests : `--selftest` (bascule, ordres sur chaque carte, aucun ordre mélangé) et captures des deux cartes en deux résolutions.
- Conflits : moyens, sur les fichiers partagés du client (`SelfTest.cs`, `MatchScene.cs`) : ajouts localisés, partiels.

**Lot 7a. Les bots restent sur Terre.**
- `BotContext` et tous les modules ne lisent que la Terre.
- Fichiers : `src/Bots/Skirmish/*.cs`, `src/Bots/BasicBot*.cs`.
- Tests : `--series easy,normal,hard` donne les mêmes résultats qu'avant à graine égale ; un bot ne donne aucun ordre à une entité hors de la Terre dans une partie à deux théâtres.
- Conflits : avec tout autre travail sur l'IA en cours.

### Vague 3 : après les lots 2, 3 et 7a

**Lot 4. Ouvrir l'orbite, la tenir, la perdre, y revenir.**
- Section 3.8 en entier (`MaxAge`, `PlanetaryDone` et ses lecteurs, Dock d'arrivée, ancres par `TheatreDef`, `EnteredTheatres`, élimination sur toutes les cartes) ; section 3.7 (production vers une autre carte : Constellation lancée, Module de station, Capsule de retour) ; ordres ramenés au théâtre de leurs entités (section 4.1) ; réseau électrique et population par théâtre (section 3.6) ; aide `Emit` et théâtre dans `SimEvent` ; point de départ `orbite`.
- Fichiers : `src/Sim/Simulation.Planetary.cs`, `src/Sim/Simulation.cs` (victoire), `src/Sim/Simulation.Theatres.cs` (nouveau : ouverture, production vers une autre carte, ancres), `src/Sim/Entities/PlayerState.Theatres.cs` (nouveau), `src/Sim/Entities/PlayerState.Systems.cs`, `src/Sim/Simulation.Commands.cs`, `src/Sim/Scenarios/ScenarioDef.cs`, et les lecteurs de `PlanetaryActive` dans `src/Bots` et `game/scripts/Ui`.
- Tests de scénario : le Projet achevé gagne avec `MaxAge` 1 et ouvre l'orbite avec `MaxAge` 2, une seule fois (un seul Dock, `PlanetaryActive` faux ensuite) ; un joueur qui perd son Dock garde la Terre et inversement ; un joueur qui perd ses deux ancres est éliminé ; un joueur jamais entré en orbite est éliminé par la seule perte de la Terre ; un ordre qui mélange des unités de deux cartes n'agit que sur la carte de sa première unité ; un Module de station rend un Dock, une Capsule rend un chantier de Centre de gouvernement ; le lancement d'un satellite pose une Constellation en orbite ; partie en mémoire à deux sièges sans désynchronisation ; replay d'une partie avec ouverture et retours vérifié.
- Conflits : moyens, sur `Simulation.cs` et `Simulation.Commands.cs` ; seul lot de simulation de sa vague.

### Vague 4 : après le lot 4, en parallèle

**Lot 5b. Le client suit plusieurs cartes** : `TheatreTabs`, alertes cliquables d'une carte cachée, barre du haut par carte (`Hud.TopBar.cs`, `Hud.Theatres.cs`), audio par carte, écran de fin, case « Âge maximal » du menu et du salon ; `SelfTest.Theatres.cs` complété.
Conflits : `Hud*.cs` et le menu multijoueur, ajouts localisés.

**Lot 6a. Les ressources de l'âge 2.**
- `Cost` étendu, stocks de Calcul, Matériaux avancés, Masse orbitale, Hélium-3 ; Pas de tir (Masse orbitale), Nanofabrique, Datacité, Étoile captive qui brûle l'hélium-3 ; Charge thermique vers le Climat ; coûts définitifs des définitions des lots 3 et 4.
- Fichiers : `src/Sim/Content/Defs.cs`, `GameContent.Age2Economy.cs` (nouveau), `src/Sim/Entities/PlayerState.cs`, affichage des coûts dans le client.
- Tests de scénario par mécanique (`CLAUDE.md` : chaque mécanique vient avec son test).

**Lot 6b. La guerre en orbite** : triangle Chasseur, Frégate, Torpilleur, Plateforme de défense, champs de débris (`EntityKind.Hazard`) et compteur sans cascade, vision terrestre des Constellations ; `GameContent.Age2Fleet.cs` (nouveau), `src/Sim/Simulation.Debris.cs` (nouveau), et côté client `FogOfWar.cs`, `EntityVisual.cs`, `Minimap.cs` pour les débris et la vision.

**Lot 6c. L1 et le passage à l'âge 3** : emplacements de L1, Premier Pétale (victoire avec `MaxAge` 2), technologies de l'âge 2 du MVP ; `GameContent.Age2Techs.cs` (nouveau), `src/Sim/Simulation.Petal.cs` (nouveau).
Livré (`rapport-age2-lot6c.md`) avec deux écarts : le prix du Pétale est ramené à l'économie du lot 6a (400 Calcul, 1 200 Matériaux avancés, 600 Masse), et sa victoire vient d'un décompte de 4 minutes une fois achevé ; les technologies du MVP sont quinze améliorations de bâtiment, à la manière de l'âge 1.

Les lots 6a, 6b et 6c écrivent dans des fichiers distincts ; 6b et 6c dépendent des coûts de 6a et peuvent démarrer avec des coûts provisoires.

**Lot 7b. Les bots en orbite** : `OrbitModule.cs`, retour par Module ou Capsule ; tests `SkirmishBotTests` sur le point de départ `orbite`.

**Lot 8. Outils headless** : `--max-age 2`, résultats par carte dans `--series`, cas « deux théâtres pleins » dans `--perf` (`src/Headless/PerfMode.cs`, `SkirmishTools.cs`).

### Résumé des dépendances

| Lot | Dépend de | En parallèle de |
| --- | --- | --- |
| 0 + 1 Théâtres dans la simulation | Fusion des branches en cours sur `src/Sim` | 2, 9 |
| 2 `MaxAge` dans les formats | - | 0 + 1, 9 |
| 9 Modèles 3D | Choix d'Hugo sur captures | Tous |
| 3 Carte orbitale | 1 | 5a, 7a |
| 5a Le client voit plusieurs cartes | 1 (et 3 pour finir) | 3, 7a |
| 7a Bots sur Terre | 1 | 3, 5a |
| 4 Ouvrir, tenir, perdre, revenir | 2, 3, 7a | 5a |
| 5b Le client suit plusieurs cartes | 4, 5a | 6, 7b, 8 |
| 6a, 6b, 6c Contenu de l'âge 2 | 4, choix d'Hugo sur captures | 5b, 7b, 8 |
| 7b Bots en orbite | 6a, 6b | 5b, 8 |
| 8 Outils headless | 4 | 5b, 6, 7b |

## 13. Ce qui bloque le démarrage

- **Rien ne bloque les lots 0 à 5b, 7a et 8** : ils construisent la mécanique des cartes multiples, valable quel que soit le contenu de l'âge 2, avec une carte orbitale provisoire.
  Seule condition : le lot 1 attend que les branches en cours qui touchent `src/Sim` soient fusionnées.
- **Le choix d'Hugo sur captures bloque le contenu** (lots 6a, 6b, 6c, 7b, 9) : il a demandé à choisir sur captures avant le début de l'âge 2 (CONTEXT.md, décisions espace) ; les captures `espace-plateau-07` et `espace-plateau-08` existent, il reste à les valider avec la carte décrite dans `design-age2-planetaire.md`, section 0.
- **À confirmer avant la vague 3, sans bloquer les vagues 1 et 2** : stocks nationaux avec réseau et population par carte (GDD, arbitrage 18), que le lot 4 implémente ; revenir en arrière coûterait un lot de simulation.
- **Question ouverte, ne bloque aucun lot** : faut-il un garde-fou de durée pour deux joueurs qui se tiennent chacun une carte sans jamais aller chercher l'autre (section 3.8) ?
