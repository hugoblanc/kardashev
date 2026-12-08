# Plan technique : plusieurs cartes vivantes dans une même partie (préparation de l'âge 2)

Plan du 8 décembre 2026, aucune ligne de code de jeu écrite.
Il traduit en architecture la décision d'Hugo du 7 décembre (`GDD.md`, section 4) : un plateau RTS par âge, les cartes des âges précédents restent jouables, et il faut battre une civilisation sur toutes les cartes qu'elle occupe pour l'éliminer.
Le contenu de l'âge 2 est dans `design-age2-planetaire.md` ; ce plan ne décrit que ce qu'il faut pour que plusieurs cartes vivent ensemble.
Il s'appuie sur la lecture du code au commit `5c47606` (fichiers cités dans chaque section) et sur la maquette `game/prototypes/space/` (`rapport-maquette-espace.md`).

## En bref

- **Une seule `Simulation` qui contient plusieurs théâtres**, pas une `Simulation` par carte.
  Un théâtre est une carte jouable : sa grille (`Map`), son chercheur de chemin (`Pathfinder`), son index spatial et sa définition (taille, générateur, bâtiment-ancre).
  L'état commun (stocks, Climat, Cohésion, génies, technologies, décrets) reste là où il est aujourd'hui, dans `Simulation` et `PlayerState`.
- **Les identifiants d'entités restent globaux** et chaque entité porte le numéro de son théâtre.
  Changer de carte, c'est changer ce numéro et la position : les ordres, la sélection, les événements et les replays continuent de désigner une entité par son seul identifiant.
- **Un seul `Step`, un seul tick, un seul générateur aléatoire, une seule empreinte** : le lockstep, les replays et les sauvegardes ne changent pas de nature.
  `Command` gagne un octet de théâtre, ce qui oblige à monter la version du protocole et des replays.
- **Le client garde une seule `MatchScene`**, avec une vue (`WorldView`) par théâtre dont une seule est affichée, une caméra qui change de réglages à la bascule, et la liste des cartes en haut à droite comme dans la maquette.
- **Le coût de simulation n'est pas le risque** (0,056 ms par tick mesurés pour une partie d'âge 1, `rapport-gameplay-ouvriers.md`) ; le risque est le refactor de `src/Sim`, qui touche tous les fichiers `Simulation*.cs` et doit se faire seul, vite, et prouver qu'il ne change rien à l'âge 1.
- Neuf lots, en quatre vagues ; seul le lot 1 (les théâtres dans la simulation) ne peut pas tourner en parallèle d'un autre lot qui touche `src/Sim`.

## 1. Ce qui existe aujourd'hui

Ce que le plan doit faire évoluer, lu dans le code :

| Élément | Où | État actuel |
| --- | --- | --- |
| Carte | `Simulation.Map` (`src/Sim/Simulation.cs`), `src/Sim/World/Map.cs` | Une seule grille de 96 x 96 cases (`MatchSetup.MapSize`), terrain et occupation |
| Entités | `Simulation._entities` et `_byId` | Une liste en ordre d'identifiant croissant, un dictionnaire de recherche jamais itéré, `_nextId` global |
| Chemins | `Simulation._pathfinder` (`src/Sim/World/Pathfinder.cs`) | Un A* sur la grille unique ; les unités volantes (`UnitDef.Flying`) vont en ligne droite |
| Index spatial | `BuildSpatialIndex` (`src/Sim/Simulation.Movement.cs`) | Une grille de cases reconstruite à chaque tick, dimensionnée sur `Map.Width x Map.Height` |
| Ordre d'un tick | `Simulation.Step` | Ordres, modificateurs, statistiques des joueurs, revenus, bâtiments, unités (ordre d'identifiant), séparation, climat, systèmes, nettoyage, victoire |
| Victoire | `CheckVictory` et `Defeat` (`Simulation.cs`), `CompletePlanetary` (`Simulation.Planetary.cs`) | Un joueur sans bâtiment `IsHeadquarters` est battu et toutes ses entités meurent ; le Projet planétaire achevé gagne la partie |
| État d'un joueur | `src/Sim/Entities/PlayerState*.cs` | Stocks, MW produits et consommés, population, Cohésion, génie, technologies, décrets, Projet planétaire : tout est national |
| Ordres | `src/Sim/Commands/Command.cs` | 16 types ; sérialisés champ par champ (`Write`, `Read`) |
| Réseau | `src/Net/Lockstep/LockstepSession.cs`, `src/Net/Protocol/MessageCodec.cs` | `ProtocolVersion = 4` ; `WriteSetup` écrit `MatchSetup` ; empreinte d'état tous les 20 ticks (`HashInterval`) |
| Replays et sauvegardes | `src/Net/Replays/Replay.cs` (format 3), `SaveGame.cs` (format 1) | Une sauvegarde est un replay (réglages + tous les ordres) rejoué jusqu'au tick sauvé |
| Contenu | `src/Sim/Content/GameContent*.cs`, empreinte `src/Net/ContentFingerprint.cs` | L'empreinte parcourt tout le contenu par réflexion : un nouveau champ est couvert sans toucher au réseau |
| Client | `game/scripts/Game/MatchScene.cs` | Une `WorldView`, une `RtsCamera`, un `PlayerInput`, un `Hud`, un `MatchAudio`, tous initialisés avec la `Simulation` entière |
| Bots | `src/Bots/IBot.cs`, `src/Bots/Skirmish/` | `Think(Simulation)` lit toute la simulation et rend des `Command` |
| Maquette | `game/prototypes/space/Boards/` | Quatre plateaux, dont seul l'âge 1 est une vraie simulation ; les vaisseaux sont des jouets du client ; raccords de caméra et liste des cartes déjà écrits |

## 2. Une Simulation par carte, ou une Simulation à plusieurs théâtres

| Critère | A. Une `Simulation` par carte, plus un coordinateur | B. Une `Simulation`, plusieurs théâtres (retenue) |
| --- | --- | --- |
| État commun (stocks, Climat, Cohésion, génies, technologies, décrets) | Dupliqué dans chaque instance, à synchroniser à chaque tick ; il faut sortir de `Simulation` tous les systèmes (`Simulation.Cohesion.cs`, `.Genius.cs`, `.Research.cs`, `.Climate.cs`, `.Planetary.cs`) pour qu'ils ne tournent pas une fois par carte | Ne bouge pas : les systèmes tournent une fois par tick, comme aujourd'hui |
| Identifiants | Chaque instance compte depuis 1 : un ordre, une sélection, un événement doivent porter (carte, identifiant) partout, client et bots compris | Globaux : rien ne change pour les ordres, la sélection, les événements |
| Passage d'une carte à l'autre | Détruire dans une instance, recréer dans l'autre avec un nouvel identifiant ; le client perd la sélection | Changer le théâtre et la position de l'entité |
| Hasard, empreinte, replays | Un générateur et une empreinte par instance, à combiner dans un ordre fixe | Inchangés |
| Victoire sur toutes les cartes | Le coordinateur interroge chaque instance | Une boucle sur les entités |
| Refactor de `src/Sim` | Faible dans `Simulation`, mais l'extraction des systèmes partagés est le même travail, en plus gros | Moyen : la grille, le chemin, l'index spatial, l'apparition et le bornage des positions deviennent propres au théâtre de l'entité |
| Risque propre | Écarts entre les copies de l'état commun | Fuite d'une carte à l'autre (une unité qui vise une entité d'une autre carte), fermée par une règle unique et des tests (section 3.4) |

Choix : B.
L'option A n'évite pas le refactor, elle le déplace vers l'état commun, qui est la partie la plus délicate du jeu (Cohésion, génies, Projet), et elle ajoute un problème d'identifiants qui touche le client, les bots et le réseau.
B garde l'invariant qui fait marcher le jeu aujourd'hui : un seul `Step(commands)`, une seule liste d'entités en ordre d'identifiant.

## 3. Le modèle dans `src/Sim`

### 3.1 Théâtre

- `TheatreDef` (contenu, nouveau fichier `src/Sim/Content/TheatreDefs.cs`) : clé (`ground`, `orbit`), âge qui l'ouvre, taille en cases, clé du générateur, clé du bâtiment-ancre, nom affiché.
  Il entre dans `GameContent`, donc dans l'empreinte de contenu sans toucher au réseau.
- `Theatre` (simulation, nouveau fichier `src/Sim/World/Theatre.cs`) : index, définition, `Map`, `Pathfinder`, tableaux de l'index spatial, et une vue en lecture seule `Entities` (les entités de ce théâtre, en ordre d'identifiant).
- `Simulation.Theatres` : la liste, dans l'ordre du contenu ; le théâtre 0 est toujours la Terre.
  `Simulation.Map` reste et désigne la carte du théâtre 0, pour que le client, les bots et les tests d'âge 1 compilent sans changement.
- Tous les théâtres d'une partie sont créés par `Simulation.Create`, selon `MatchSetup.MaxAge` (nouveau champ, 1 par défaut) : une partie limitée à l'âge 1 n'a qu'un théâtre et se joue exactement comme aujourd'hui.
  La carte du théâtre `orbit` est générée au début de la partie, même si personne n'y entre avant vingt minutes : la générer plus tard obligerait à figer le moment de génération dans l'ordre du tick, sans rien y gagner (220 x 200 cases).
- Chaque théâtre autre que la Terre génère sa carte avec son propre générateur aléatoire, `new DetRandom(Seed ^ sel du théâtre)`, pas avec celui de la partie.
  Ainsi le théâtre 0 consomme exactement les mêmes tirages qu'aujourd'hui, et l'âge 1 reste identique, à l'empreinte près (section 3.6).

### 3.2 Entité

- `Entity.Theatre` (octet, 0 par défaut).
- La liste `_entities` reste la seule source de vérité, avec `_byId` et `_nextId` globaux.
- Les vues `Theatre.Entities` sont reconstruites à la fin de chaque `Step` et après `Create`, à partir de `_entities` filtrée par théâtre : elles servent au client et aux bots, pas au code de la simulation, qui pourrait les lire périmées au milieu d'un tick.
  Le code de la simulation itère `_entities` et filtre par théâtre quand il le faut.
- `Simulation.Entities` garde son sens actuel (toutes les entités) ; les appelants qui ne veulent qu'une carte passent à `Theatres[i].Entities`.

### 3.3 Ce qui devient propre au théâtre de l'entité

Le refactor consiste à remplacer chaque usage implicite de « la » carte par la carte de l'entité concernée, par deux aides : `TheatreOf(e)` et `MapOf(e)`.

| Code | Changement |
| --- | --- |
| `SpawnNode`, `SpawnBuilding`, `SpawnUnit`, `SpawnUnitNear`, `FindFreeTileAround`, `UnitsOnTile` | Prennent un théâtre ; `SpawnUnitNear` le prend du bâtiment |
| `CanPlaceBuilding`, `ApplyBuild` | Placement sur la carte du théâtre visé par l'ordre |
| `ClampToMap`, `ApplyPositional`, formations (`Simulation.Formation.cs`) | Bornes de la carte de l'unité |
| Déplacement, `Pathfinder` (`Simulation.Movement.cs`) | Le chercheur de chemin du théâtre de l'unité |
| `BuildSpatialIndex`, `SeparateUnits` | Une grille par théâtre ; deux unités de théâtres différents ne se repoussent jamais |
| Recherche de cibles et de dépôts (`Simulation.Units.cs`, `.Buildings.cs`) | Seulement dans le théâtre de l'unité (section 3.4) |
| `CleanupDead` | Libère la case sur la carte du théâtre de l'entité |
| `UpdateFloods` (`Simulation.Climate.cs`) | Inondations sur la Terre seulement |
| Scénarios et bac à sable (`Simulation.Scenario.cs`, `.Sandbox.cs`) | Théâtre 0 par défaut, paramètre optionnel pour les scénarios de l'âge 2 |

### 3.4 Aucune interaction entre cartes hors des règles prévues

Le risque propre de l'option B est une fuite : une tourelle en orbite qui tire sur un char posé aux mêmes coordonnées sur Terre.
Règle : toute recherche de voisin, de cible, de dépôt, de gisement ou de chantier passe par l'index spatial du théâtre ou compare `Entity.Theatre` ; une interaction entre deux entités de théâtres différents n'existe que si elle est écrite exprès (le transit, section 3.7, et en V2 la frappe orbitale).
`Interact` et `AssignInteraction` ignorent une cible d'un autre théâtre que l'unité.
Test de garde : deux armées ennemies posées aux mêmes coordonnées sur deux théâtres pendant une minute ne se font aucun dégât, ne se repoussent pas, et ne se prennent jamais pour cible.

### 3.5 Ordre de mise à jour d'un tick

Le `Step` garde sa structure ; ce qui change est en gras.

1. `Events.Clear`, annonce du scénario, arrêt si la partie est finie.
2. Application des ordres, dans l'ordre canonique fourni par le lockstep (joueur, puis ordre d'émission) ; **chaque ordre est validé contre son théâtre** (section 4.1).
3. Modificateurs, puis statistiques des joueurs : **population et réseau électrique calculés par théâtre**, revenus fixes nationaux.
4. Bâtiments (production, recherche, construction), toutes cartes confondues, en ordre d'identifiant.
5. **Index spatial de chaque théâtre**, dans l'ordre des théâtres.
6. Unités, toutes cartes confondues, en ordre d'identifiant global, chacune avec la carte, le chemin et l'index de son théâtre.
7. Séparation, par théâtre.
8. Climat, puis systèmes nationaux (Cohésion, génie, Projet planétaire), une seule fois.
9. **Arrivée des entités en transit dont le tick d'arrivée est atteint**, par tick d'arrivée puis identifiant (section 3.7).
10. Nettoyage des morts, **reconstruction des vues par théâtre**, victoire.

Mettre à jour les unités en ordre d'identifiant global plutôt que théâtre par théâtre ne change rien au déterminisme (il faut seulement un ordre fixe) et laisse l'âge 1 identique à aujourd'hui.

### 3.6 État commun et état propre à une carte

| État | Portée | Remarque |
| --- | --- | --- |
| Stocks (Nourriture, Matériaux, Crédits, puis les ressources de l'âge 2) | National | GDD, arbitrage 18 |
| Climat (°C), paliers, part de responsabilité | Partagé par tous, toutes cartes | `ClimateNanoDeg` ne bouge pas ; la Charge thermique de l'âge 2 et le Pare-soleil y écrivent |
| Cohésion, décrets, grèves, émeutes | National | Une grève peut frapper un bâtiment de n'importe quelle carte |
| Génie, technologies, Projet planétaire | National | `HasCompletedBuilding` et `MeetsRequirements` cherchent sur toutes les cartes |
| Réseau électrique (MW produits et consommés, ratio) | Par théâtre | `PlayerState` gagne un tableau par théâtre ; les propriétés actuelles (`EnergyProduced`...) désignent la Terre, pour que le HUD de l'âge 1 ne change pas |
| Population et plafond | Par théâtre | Même schéma ; le plafond dur (`PopulationHardCap`) s'applique par théâtre |
| Indice Kardashev | National | Somme des MW produits sur toutes les cartes |
| Entités, carte, chemins, index spatial | Par théâtre | Section 3.3 |
| Brouillard de guerre | Par théâtre, côté client | Il n'existe pas dans la simulation |

Empreinte d'état (`ComputeHash`, `HashSystems`) : on ajoute le théâtre de chaque entité, les tableaux par théâtre de `PlayerState` et les entités en transit, mais seulement quand la partie a plus d'un théâtre.
Une partie limitée à l'âge 1 garde donc exactement l'empreinte d'aujourd'hui, ce qui permet de prouver que le refactor ne change rien (lot 0).

### 3.7 Passer d'une carte à l'autre

Un mécanisme unique, le transit, sert à tous les passages : la Constellation lancée depuis la Terre (MVP), et plus tard le Module de station, l'Atterrisseur et les flottes de l'âge 3.

- Une entité en transit a `Theatre = Transit`, un théâtre de destination, un point d'arrivée et un tick d'arrivée.
  Elle n'est sur aucune carte : ni ciblable, ni dans un index spatial, ni sur une case.
- Le départ est un ordre comme un autre (`Launch`, nouveau type), donné à un bâtiment de lancement ; la simulation vérifie que le joueur est entré dans le théâtre de destination et que la destination a de la place.
- L'arrivée se fait à l'étape 9 du tick : position libre la plus proche du point d'arrivée, sur la carte de destination, avec un événement `TransitArrived` pour le client.
- Si la destination n'est plus tenue à l'arrivée (le Dock a été détruit pendant le vol), l'entité est perdue, avec un événement ; c'est simple, lisible, et cela évite un état « en attente » sans fin.
- Le Dock orbital que pose le Projet planétaire n'est pas un transit : il apparaît à l'emplacement de départ du joueur sur la carte orbitale, le tick où le Projet s'achève.

### 3.8 Ouverture d'une carte, ancres et élimination

- `PlayerState` gagne l'ensemble des théâtres où le joueur est entré ; la Terre y est dès le départ.
- `CompletePlanetary` (`Simulation.Planetary.cs`) : si `MaxAge` vaut 1, victoire comme aujourd'hui ; sinon, le joueur entre dans le théâtre `orbit`, son Dock y apparaît, et un événement `TheatreOpened` prévient tout le monde.
- Chaque `TheatreDef` nomme son bâtiment-ancre (Centre de gouvernement pour la Terre, Dock orbital pour l'orbite) ; `IsHeadquarters` reste le marqueur du contenu.
- `CheckVictory` devient : pour chaque joueur et chaque théâtre où il est entré, chercher une ancre vivante.
  Un joueur qui n'a plus d'ancre dans un théâtre en est chassé : ses entités de ce théâtre meurent, il en sort, événement `TheatreLost`.
  Un joueur qui n'est plus dans aucun théâtre est battu (`Defeat`, inchangé).
  La fin de partie (une seule équipe restante) ne change pas.
- Avec un seul théâtre, cette règle est exactement celle d'aujourd'hui.

## 4. Réseau lockstep

### 4.1 Ordres

- `Command.Theatre` (octet) : la carte que vise l'ordre, posée par le client d'après la carte affichée, et par les bots.
- Validation dans `ApplyCommand` : les unités et bâtiments d'un ordre qui ne sont pas dans ce théâtre sont ignorés, comme le sont aujourd'hui les unités d'un autre joueur ; `Build` place le chantier sur la carte de ce théâtre ; un ordre vers un théâtre où le joueur n'est pas entré est ignoré.
  Les ordres nationaux (`SetDecree`, `HostGenius`, `Resign`) ignorent le champ.
- Sérialisation : l'octet s'ajoute à la fin de `Command.Write` et `Command.Read`.

### 4.2 Protocole et session

- `MessageCodec.ProtocolVersion` passe de 4 à 5 : `Command` change de taille et `WriteSetup` écrit `MatchSetup.MaxAge`.
  Le salon refuse déjà deux versions différentes (`HelloMessage`).
- `LockstepSession`, `InputBuffer`, `HashChecker` et `DelayEstimator` ne changent pas : ils transportent des listes d'ordres et des empreintes, sans savoir ce qu'il y a dedans.
- `StateDump` (`src/Net/Diagnostics/StateDump.cs`, l'état écrit en texte pour comparer deux machines après une désynchronisation) ajoute le théâtre de chaque entité et les tableaux par théâtre, pour que la première différence se lise.
- Désynchronisation propre à plusieurs cartes, à couvrir par un test : deux machines en mémoire (`InMemoryNetwork`), un joueur qui ouvre l'orbite, des ordres sur les deux cartes, des transits ; même empreinte à chaque point de contrôle.

## 5. Replays et sauvegardes

- `Replay` passe au format 4 (`src/Net/Replays/Replay.cs`) : les ordres enregistrés contiennent l'octet de théâtre et les réglages contiennent `MaxAge`.
  Un replay au format 3 est refusé, comme aujourd'hui pour toute version inconnue ; aucune conversion, les replays ne sont pas encore un format public.
- `SaveGame` (format 1) enveloppe un `Replay` : son format ne change pas, mais une sauvegarde ancienne doit afficher un message en français : `Main.Saves.cs` affiche tel quel le message d'une `InvalidDataException`, et celui de `Replay.Read` est aujourd'hui en anglais.
- Les points de départ (`src/Sim/Scenarios/ScenarioDef.cs`) gagnent `orbite` : les deux joueurs déjà entrés dans l'orbite avec leur Dock, des Cargos, de la Masse orbitale.
  C'est le point de départ de tous les tests et captures de l'âge 2, pour ne pas jouer vingt minutes d'âge 1 à chaque essai (même raison que les scénarios de `rapport-checkpoints.md`).
  Le catalogue entre déjà dans l'empreinte de contenu.

## 6. Contenu

- Les définitions de l'âge 2 vivent dans de nouveaux fichiers partiels (`GameContent.Age2*.cs`), pas dans `GameContent.cs`, qui est partagé.
- `BuildingDef` et `UnitDef` gagnent la liste des théâtres où ils existent ; la grille de commandes du client n'affiche que ce qui se construit sur la carte affichée, et la simulation refuse un `Build` ou un `Train` hors de son théâtre.
- `Cost` (aujourd'hui Nourriture, Matériaux, Crédits) gagne les ressources de l'âge 2 ; c'est le changement de contenu le plus large (affichage des coûts, `CanAfford`, `Pay`, `Refund`), regroupé dans un seul lot (lot 6a).
- La carte orbitale a son générateur (`src/Sim/World/OrbitMapGenerator.cs`) : globe et Lune en cases infranchissables, orbites et emplacements, gisements de régolithe et d'astéroïdes, positions de départ symétriques par rapport à l'axe Terre-Lune.
- Les vaisseaux sont des unités non volantes sur une carte presque vide : le A* actuel les fait contourner le globe et la Lune sans nouveau code de déplacement.
  Si les trajets en ligne droite paraissent crénelés, on ajoute un lissage de chemin au lot 3, pas un nouveau système.
- Ordre de grandeur des coordonnées : 220 cases au plus en orbite, 300 à l'âge 4, très loin de la limite mesurée de `FixVec2.Distance` (46 340 unités, `rapport-maquette-espace.md`).

## 7. Client

- **Une seule `MatchScene`, avec bascule**, plutôt qu'une scène par carte : le HUD, l'audio, l'écran de fin, la sauvegarde rapide et le pilote de match (`MatchDriver`) restent uniques, et la maquette montre que la bascule tient en une seconde avec le raccord.
- **Une `WorldView` par théâtre**, toutes créées au départ, une seule visible.
  Une vue cachée ne met pas à jour ses visuels à chaque image : elle se resynchronise quand elle redevient visible.
  Son brouillard de guerre est mis à jour à 2 Hz, pour que le dernier état vu des ennemis reste juste quand on revient (règle de `CLAUDE.md` : ne jamais afficher l'état réel d'un ennemi hors de vue).
- **La caméra** (`RtsCamera`) garde un réglage par théâtre : taille de carte, bornes de zoom, plan lointain, dernière position.
  Gestes de la maquette : double-clic sur un cercle doré pour descendre, molette en butée de dézoom pour remonter, clic sur un onglet ; raccord de 1,1 s repris de `game/prototypes/space/Boards/BoardProto.cs`.
- **Rendu de la carte orbitale** : un constructeur de plateau spatial (`game/scripts/Render/SpaceBoard.cs`) qui reprend le globe (`Earth.cs`), les anneaux d'orbite et la Lune de la maquette, à la place de `TerrainBuilder` pour ce théâtre.
- **`PlayerInput`** pose `Command.Theatre` d'après la carte affichée ; la sélection est propre à chaque carte et se retrouve quand on revient ; un groupe de contrôle ne sélectionne que ses membres de la carte affichée.
- **La liste des cartes en haut à droite** (`game/scripts/Ui/TheatreTabs.cs`, nouveau fichier) : un onglet par carte de la partie, une pastille par civilisation présente, le compteur de débris sur l'onglet orbital, un signal « combat » quand une entité du joueur est touchée sur une carte non affichée.
- **Alertes d'une carte non affichée** : `SimEvent` gagne le théâtre (paramètre optionnel en fin d'enregistrement, pour ne pas toucher les appels existants) ; une attaque, un bâtiment achevé ou une recherche finie sur une autre carte produit une alerte cliquable qui bascule et centre la caméra.
- **Barre du haut** : les ressources de la carte affichée et son réseau électrique (partiel `Hud.Theatres.cs`, pas de grosse modification de `Hud.cs`).
- **Mini-carte, audio, écran de fin** : la mini-carte montre la carte affichée ; l'audio ne joue les sons de position que pour la carte affichée et garde les alertes de toutes les cartes ; l'écran de fin liste les cartes tenues par chacun.
- **Tests dans le vrai client** : `SelfTest.Theatres.cs` (nouveau partiel) bascule de carte, donne un ordre sur chaque carte, vérifie le théâtre des ordres, l'alerte d'une carte cachée, et capture les deux cartes en 1600 x 900 et 1280 x 720 ; `--scenario orbite` et `--theatre orbit` pour démarrer sur l'orbite.

## 8. Bots

- Aujourd'hui, les modules de `src/Bots/Skirmish/` parcourent toutes les entités : dès qu'il y a deux cartes, un bot enverrait son armée terrestre attaquer un Dock en orbite.
  Premier travail, mécanique : `BotContext` lit la Terre par `Theatres[0].Entities` et chaque ordre porte son théâtre.
- Ensuite un module de l'orbite (`OrbitModule.cs`), qui joue la carte orbitale avec les mêmes rôles que sur Terre : économie (Cargos, hélium-3), construction (Base lunaire, centrales en géostationnaire), armée (triangle de l'orbite), tactique (défendre le Dock, disputer L1).
  `PlanetaryPlan.cs` décide déjà quand lancer le Projet ; il faut qu'il sache que, dans une partie ouverte à l'âge 2, le Projet ouvre une carte au lieu de gagner.
- Les bots ne tournent que sur la machine de leur siège et ont droit aux `double` : rien ne change pour le déterminisme.

## 9. Performances

- Simulation : 0,056 ms par tick en moyenne pour une partie d'âge 1 (`rapport-gameplay-ouvriers.md`), soit environ 1 ms par seconde de jeu à 20 ticks par seconde.
  Une deuxième carte avec un plafond de population par théâtre double au pire le nombre d'unités ; même multiplié par quatre, le coût reste sous 1 % d'une image à 60 images par seconde.
  À mesurer quand même : `--perf` gagne un cas « deux théâtres pleins », avec l'empreinte finale pour vérifier qu'une optimisation ne change rien.
- Le point à surveiller est l'index spatial, dimensionné sur la carte : 96 x 96 puis 220 x 200 cases, reconstruit à chaque tick et deux fois par tick (unités et séparation) ; s'il pèse, ne reconstruire que les théâtres occupés.
- Client : le vrai coût est le rendu ; une seule vue visible et des vues cachées sans mise à jour de visuels le bornent à celui d'aujourd'hui, plus le brouillard des cartes cachées à 2 Hz.

## 10. Règles de déterminisme ajoutées

Elles complètent celles de `CLAUDE.md` et sont vérifiées par des tests.

- Les théâtres sont toujours parcourus dans l'ordre de leur index ; les entités dans l'ordre d'identifiant global.
- Aucun générateur aléatoire n'est créé en cours de partie ; ceux des théâtres sont créés par `Simulation.Create`, avec une graine dérivée de celle de la partie.
- Les transits arrivent par tick d'arrivée puis par identifiant.
- Les vues par théâtre ne sont jamais lues par la simulation elle-même.
- Le test `Simulation_source_has_no_nondeterministic_constructs` couvre les nouveaux fichiers sans changement, puisqu'il lit tout `src/Sim`.

## 11. Risques

| Risque | Parade |
| --- | --- |
| Le refactor du lot 1 change l'âge 1 sans qu'on le voie | Lot 0 : empreinte dorée d'une partie complète entre bots, posée avant le refactor et vérifiée après |
| Conflits avec les branches en cours qui touchent `src/Sim` | Le lot 1 commence après la fusion des agents de la nuit qui touchent `src/Sim` (au moins ouvriers et menu-multi), et se fusionne avant tout autre lot de simulation |
| Fuite d'interaction entre cartes | Règle de la section 3.4 et test des deux armées superposées |
| Un bot qui ignore la deuxième carte, ou qui y envoie tout | Lot 7a avant l'ouverture réelle de l'orbite (lot 4) |
| Micro-gestion à plusieurs écrans | Alertes cliquables dès le lot 5 ; la question du gouverneur reste à Hugo (GDD, section 6, point 7) |
| Replays et sauvegardes anciens illisibles | Accepté : refus propre avec message en français ; aucune sauvegarde de joueur n'existe hors de la machine d'Hugo |

## 12. Découpage en lots

Chaque lot est confiable à un agent dans son worktree, avec la définition de « fini » de `CLAUDE.md` (build sans avertissement, `dotnet test Kardashev.slnx` vert, `--selftest` en 1600 x 900 et 1280 x 720 quand le client est touché, captures regardées, revue adverse).

### Vague 1 : en parallèle

**Lot 0 + 1. Les théâtres dans la simulation, sans rien changer à l'âge 1** (un seul agent, le lot 0 en premier).
- Lot 0 : un test d'empreinte dorée (`src/Sim.Tests/GoldenHashTests.cs`) : deux bots Normal, graine 1, 20 minutes de jeu, empreinte finale écrite en dur, calculée sur `main` avant tout changement.
  Il vit le temps des lots 1 à 4, puis il est retiré : il casserait à chaque réglage d'équilibrage volontaire.
- Lot 1 : `TheatreDef`, `Theatre`, `Entity.Theatre`, `MatchSetup.MaxAge`, les vues par théâtre, toutes les adaptations de la section 3.3, l'empreinte conditionnelle (section 3.6), un théâtre de test accessible au bac à sable (`Simulation.Sandbox.cs`) pour les tests.
- Fichiers : `src/Sim/World/Theatre.cs` (nouveau), `src/Sim/Content/TheatreDefs.cs` (nouveau), `src/Sim/MatchSetup.cs`, `src/Sim/Entities/Entity.cs`, tous les `src/Sim/Simulation*.cs`.
- Tests : l'empreinte dorée inchangée ; tous les tests existants verts sans modification ; deux armées ennemies superposées sur deux théâtres sans interaction ; une partie à deux théâtres rejouée deux fois donne la même empreinte ; un chemin calculé sur le théâtre 1 ignore les obstacles du théâtre 0.
- Conflits : très élevés avec tout ce qui touche `src/Sim` ; aucun autre lot de simulation pendant celui-ci.

**Lot 2. L'octet de théâtre dans les ordres et les fichiers.**
- `Command.Theatre` et sa sérialisation, `MatchSetup.MaxAge` dans `MessageCodec.WriteSetup` et `ReadSetup` (le champ peut être ajouté par le lot 2 s'il passe avant le lot 1, en coordination), `ProtocolVersion` 5, `Replay` format 4, message français pour une sauvegarde ancienne, théâtres dans `StateDump`.
- Fichiers : `src/Sim/Commands/Command.cs`, `src/Net/Protocol/MessageCodec.cs`, `src/Net/Replays/Replay.cs`, `src/Net/Replays/SaveGame.cs`, `src/Net/Diagnostics/StateDump.cs`, `src/Net.Tests/*`.
- Tests : aller-retour d'un ordre avec théâtre ; replay au format 3 refusé proprement ; partie en mémoire à deux sièges sans désynchronisation.
- Conflits : faibles ; `MatchSetup.cs` est aussi touché par le lot 1 (une ligne, à coordonner).

**Lot 9. Les modèles 3D de l'orbite** (seulement après le choix d'Hugo sur captures, section 13).
- Dock orbital, Base lunaire, Centrale solaire orbitale, Plateforme de défense, Cargo, Chasseur, Frégate, Torpilleur, Constellation, champ de débris, dans le style de `direction-artistique.md`.
- Fichiers : `art/models/*.py` (nouveaux), `game/assets/models/*.glb`, une ligne par modèle dans `ModelRegistry`.
- Conflits : `art/lib/kit.py` et `art/lib/palette.py`, à modifier par ajouts localisés.

### Vague 2 : après la fusion du lot 1, en parallèle

**Lot 3. La carte orbitale dans la simulation.**
- `TheatreDef` `orbit`, `OrbitMapGenerator`, gisements de régolithe et d'astéroïdes en ressources provisoires (Matériaux), Dock orbital et trois vaisseaux de test (Cargo, Frégate, Chasseur) aux coûts provisoires, emplacements L1 et géostationnaires marqués sur la carte.
- Fichiers : `src/Sim/World/OrbitMapGenerator.cs` (nouveau), `src/Sim/Content/GameContent.Age2Orbit.cs` (nouveau), `src/Sim/Content/TheatreDefs.cs`.
- Tests : carte symétrique pour deux joueurs ; un Cargo récolte et dépose au Dock ; une Frégate contourne le globe ; une flotte en attaque-déplacement combat une flotte ennemie.
- Conflits : faibles (nouveaux fichiers).

**Lot 5. Le client à plusieurs cartes.**
- Section 7 en entier : une vue par théâtre, bascule et raccord, caméra par théâtre, `SpaceBoard`, `TheatreTabs`, alertes, `Command.Theatre` posé par `PlayerInput`, mini-carte, audio, `SelfTest.Theatres.cs`.
- Démarre contre le théâtre de test du bac à sable, puis contre la carte orbitale quand le lot 3 est fusionné.
- Fichiers : `game/scripts/Game/MatchScene.cs`, `PlayerInput.cs`, `game/scripts/Render/WorldView.cs`, `RtsCamera.cs`, `FogOfWar.cs`, `SpaceBoard.cs` (nouveau), `game/scripts/Ui/TheatreTabs.cs` (nouveau), `Hud.Theatres.cs` (nouveau partiel), `Minimap.cs`, `game/scripts/Audio/*`, `SelfTest.Theatres.cs` (nouveau partiel).
- Tests : `--selftest` et captures des deux cartes en deux résolutions.
- Conflits : moyens, sur les fichiers partagés du client (`Hud.cs`, `SelfTest.cs`, `MatchScene.cs`) : ajouts localisés, partiels.

**Lot 7a. Les bots restent sur Terre.**
- `BotContext` et tous les modules lisent `Theatres[0].Entities` et posent `Command.Theatre`.
- Fichiers : `src/Bots/Skirmish/*.cs`, `src/Bots/BasicBot*.cs`.
- Tests : `--series easy,normal,hard` donne les mêmes résultats qu'avant à graine égale ; un bot ne donne aucun ordre hors de la Terre dans une partie à deux théâtres.
- Conflits : avec tout autre travail sur l'IA en cours.

### Vague 3 : après les lots 2 et 3

**Lot 4. Ouvrir l'orbite, la tenir, la perdre.**
- `MaxAge`, Projet planétaire qui ouvre l'orbite (section 3.8), ancres et élimination sur toutes les cartes, validation des ordres par théâtre (section 4.1), transit et ordre `Launch` (la Constellation lancée depuis le Centre spatial), réseau électrique et population par théâtre, `SimEvent` avec théâtre, point de départ `orbite`.
- Fichiers : `src/Sim/Simulation.Planetary.cs`, `src/Sim/Simulation.cs` (victoire), `src/Sim/Simulation.Theatres.cs` (nouveau : ouverture, transit, ancres), `src/Sim/Entities/PlayerState.Theatres.cs` (nouveau), `src/Sim/Simulation.Commands.cs`, `src/Sim/Scenarios/ScenarioDef.cs`.
- Tests de scénario : le Projet achevé gagne avec `MaxAge` 1 et ouvre l'orbite avec `MaxAge` 2 ; un joueur qui perd son Dock garde la Terre et inversement ; un joueur qui perd ses deux ancres est éliminé ; un joueur jamais entré en orbite est éliminé par la seule perte de la Terre ; un ordre vers une carte où le joueur n'est pas est ignoré ; une Constellation lancée arrive au bon tick, ou est perdue si le Dock tombe pendant le vol ; replay d'une partie avec ouverture et transits vérifié.
- Conflits : moyens, sur `Simulation.cs` et `Simulation.Commands.cs` ; seul lot de simulation de sa vague.

### Vague 4 : après le lot 4, en parallèle

**Lot 6a. Les ressources de l'âge 2.**
- `Cost` étendu, stocks de Calcul, Matériaux avancés, Masse orbitale, Hélium-3 ; Pas de tir (Masse orbitale), Nanofabrique, Datacité, Étoile captive qui brûle l'hélium-3 ; Charge thermique vers le Climat ; coûts définitifs des définitions du lot 3.
- Fichiers : `src/Sim/Content/Defs.cs`, `GameContent.Age2Economy.cs` (nouveau), `src/Sim/Entities/PlayerState.cs`, affichage des coûts dans le client.
- Tests de scénario par mécanique (`CLAUDE.md` : chaque mécanique vient avec son test).

**Lot 6b. La guerre en orbite** : triangle Chasseur, Frégate, Torpilleur, Plateforme de défense, champs de débris et compteur (sans cascade), Constellation (vision terrestre) ; `GameContent.Age2Fleet.cs` (nouveau), `src/Sim/Simulation.Debris.cs` (nouveau).

**Lot 6c. L1 et le passage à l'âge 3** : emplacements de L1, Premier Pétale (victoire avec `MaxAge` 2), technologies de l'âge 2 du MVP ; `GameContent.Age2Techs.cs` (nouveau), `src/Sim/Simulation.Petal.cs` (nouveau).

Les lots 6a, 6b et 6c écrivent dans des fichiers distincts ; 6b et 6c dépendent des coûts de 6a et peuvent démarrer avec des coûts provisoires.

**Lot 7b. Les bots en orbite** : `OrbitModule.cs`, `PlanetaryPlan.cs` qui sait que le Projet ouvre une carte ; tests `SkirmishBotTests` sur le point de départ `orbite`.

**Lot 8. Outils headless** : `--max-age 2`, résultats par carte dans `--series`, cas « deux théâtres pleins » dans `--perf` (`src/Headless/PerfMode.cs`, `SkirmishTools.cs`).

### Résumé des dépendances

| Lot | Dépend de | En parallèle de |
| --- | --- | --- |
| 0 + 1 Théâtres dans la simulation | Fusion des branches en cours sur `src/Sim` | 2, 9 |
| 2 Octet de théâtre, formats | - | 0 + 1, 9 |
| 9 Modèles 3D | Choix d'Hugo sur captures | Tous |
| 3 Carte orbitale | 1 | 5, 7a |
| 5 Client à plusieurs cartes | 1 (et 3 pour finir) | 3, 7a |
| 7a Bots sur Terre | 1 | 3, 5 |
| 4 Ouvrir, tenir, perdre l'orbite | 2, 3 | 5 |
| 6a, 6b, 6c Contenu de l'âge 2 | 4, choix d'Hugo sur captures | 7b, 8 |
| 7b Bots en orbite | 6a, 6b | 8 |
| 8 Outils headless | 4 | 6, 7b |

## 13. Ce qui bloque le démarrage

- **Rien ne bloque les vagues 1 à 3** (lots 0 à 5, 7a) : elles construisent la mécanique des cartes multiples, valable quel que soit le contenu de l'âge 2, avec une carte orbitale provisoire.
- **Le choix d'Hugo sur captures bloque le contenu** (lots 6, 7b, 9) : il a demandé à choisir sur captures avant le début de l'âge 2 (CONTEXT.md, décisions espace) ; les captures `espace-plateau-07` et `espace-plateau-08` existent, il reste à les valider avec la carte décrite dans `design-age2-planetaire.md`, section 0.
- **À confirmer sans bloquer** : stocks nationaux avec réseau et population par carte (GDD, arbitrage 18), que le lot 4 implémente.
  Revenir en arrière coûterait un lot de simulation, donc mieux vaut l'avoir confirmé avant la vague 3.
