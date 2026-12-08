# Plan technique : la carte du système solaire (âge 3)

Plan du 8 décembre 2026, aucune ligne de code écrite.
Il traduit `design-age3-stellaire.md` en lots confiables à des agents dans leurs worktrees, sur le modèle de `plan-technique-age2.md`.
Il s'appuie sur la lecture du code de `main` à `aea0ee9` (fichiers cités dans chaque section), sans compilation ni test : la machine était occupée.

## En bref

- **On ne réécrit pas le socle des théâtres** : une `Simulation`, une liste d'entités en ordre d'identifiant, `Entity.Theatre`, un `Step`, une empreinte.
  L'âge 2 l'a construit pour N cartes ; il reste quelques endroits écrits pour exactement deux cartes, qu'un premier lot généralise sans rien changer au jeu (section 2).
- **Le système solaire est un troisième théâtre** (`solar`, index 2), créé par `Simulation.Create` quand `MatchSetup.MaxAge` vaut 3, avec son générateur sans hasard, comme l'orbite.
- **Le Pétale achevé ouvre le système** quand `MaxAge` vaut 3, exactement comme le Projet planétaire ouvre l'orbite quand `MaxAge` vaut 2 ; il gagne toujours quand `MaxAge` vaut 2.
- **Formats** : `MaxAge` est déjà écrit sur le réseau, dans les replays et les sauvegardes (`MessageCodec.WriteSetup`, un octet) ; passer `MatchSetup.MaxSupportedAge` à 3 ne change aucun format.
  Le nouveau contenu change l'empreinte de contenu, qui refuse déjà un replay, une sauvegarde ou un pair d'une autre version.
  Seule montée proposée : `ProtocolVersion` 7 vers 8, pour qu'un ami resté sur l'ancienne version soit refusé dès le salon avec le message de version (section 5).
- **Un replay de référence d'âge 2 d'abord** (recommandé par `critique-code-age2.md`, section 6) : le lot de généralisation touche le Pétale, les retours et l'âge du joueur, et doit prouver qu'il ne change ni l'âge 1 ni l'âge 2.
- Quinze lots en six vagues (section 9) ; comme à l'âge 2, un seul lot de simulation à la fois touche les fichiers `Simulation*.cs` partagés.

## 1. Prérequis avant le premier lot

- **L'âge 2 déclaré fini** : la critique du gameplay de l'âge 2 est fusionnée (`aea0ee9`) mais pas encore vérifiée (build, tests, selftest dans les deux résolutions, guidecheck), et l'agent `unites-sol` doit reprendre et fusionner ses unités terrestres.
  Les lots de simulation de l'âge 3 partent de ce `main` vérifié.
- **Décisions de l'âge 2 qui changent l'âge 3** (`decisions-reveil.md`) : 47 (prix et décompte du Pétale, puisque le Pétale devient une porte), 51 (joueur coincé en orbite), 52 (Pétale à 3 joueurs et plus), 46 (seuil de débris et `Simulation.UnitCost`).
  Aucune ne bloque les vagues 1 et 2 ; 47 et 52 doivent être tranchées avant le lot 6c.
- **Le plateau du système validé par Hugo sur captures** (`design-age3-stellaire.md`, section 10, question 1) : bloque le contenu (lots 6a, 6b, 6c, 7b) et les modèles (lot 9), pas la mécanique (lots 0 à 5a, 7a).

## 2. Ce qui est écrit pour deux cartes aujourd'hui

Lecture de `main` ; c'est la liste de travail du lot 1.

| Endroit | Aujourd'hui | Ce qu'il faut |
| --- | --- | --- |
| `PlayerState.Age` (`src/Sim/Entities/PlayerState.Theatres.cs`) | `PlanetaryDone ? 2 : 1` | Un âge atteint qui monte avec chaque porte : 2 au Projet planétaire, 3 au Pétale ; `PetalDone` comme `PlanetaryDone`, pour que le décompte ne se relance pas |
| `Simulation.Create` (`src/Sim/Simulation.cs`, ligne 102) | `if (MaxAge > 1) AddOrbitTheatre()` | Une boucle sur les `TheatreDef` dont l'âge est au plus `MaxAge`, chacune avec son générateur |
| `AddOrbitTheatre`, `OpenOrbit` (`Simulation.Theatres.cs`) | Écrits pour la clé `orbit` | `AddTheatreFor(def)` et `OpenTheatre(p, clé)` qui lisent dans la `TheatreDef` les unités d'arrivée et le stock d'arrivée (aujourd'hui `OrbitArrivalCargos`, `OrbitArrivalStock`) |
| `TheatreDef` (`src/Sim/Content/TheatreDefs.cs`) | Pas de clé de générateur | Une clé de générateur (`ground`, `orbit`, `solar`), les unités et le stock d'arrivée, l'échelle de puissance pour l'indice Kardashev (section 3.4) |
| `Delivery` (`src/Sim/Content/Defs.cs`) et `Deliver`, `DeliveryTheatre`, `DeliveryBlocker` | Une énumération à deux cas (Module, Capsule), un `switch` par cas, « Projet planétaire achevé requis » en dur | `UnitDef.DeliversTo` (clé du théâtre d'arrivée) et `UnitDef.Lands` (ancre achevée, ou chantier d'ancre avec ouvriers) ; la condition devient « l'âge qui ouvre ce théâtre est atteint » |
| `CompletePetal` (`Simulation.Petal.cs`) | Victoire toujours | Victoire si `MaxAge` vaut 2 ; sinon `PetalDone` et ouverture du théâtre `solar` (lot 4) |
| `PetalSite`, `PetalBlocker`, `UpdatePetals` | Lisent l'orbite par sa clé | Inchangés : le Pétale reste un objet de l'orbite |
| Empreinte (`Simulation.Hash.cs`) | Plafond d'âge des technologies : 1 si une seule carte, sinon tout | Plafond d'âge = `MaxAge` de la partie ; les stocks, états et entités ajoutés par l'âge 3 n'entrent que si `MaxAge` vaut 3, pour que les replays de référence d'âge 1 et d'âge 2 gardent leur empreinte |
| `SiteKind` (`src/Sim/World/TheatreLayout.cs`) et `SiteAllows` | Géostationnaire et L1 | Une règle de zone par anneau autour du centre de la carte (`Theatre.Hub`) : un bâtiment qui porte un rayon minimal et maximal ne se pose que dans cet anneau (les Segments, section 3.3) |
| `BotContext.IsAge2` (`src/Bots/Skirmish/BotContext.cs`, ligne 175) | `kind > Credits` | Juste tant que les stocks des âges suivants viennent après ; le Flux y entrera comme stock « d'après l'âge 1 », à nommer `IsLateStock` |
| Client : `MatchScene.Theatres.cs` (`IsSpaceTheatre`, `--theatre`), `SpaceBoard.cs`, `Hud.Theatres.cs`, `TheatreTabs.cs`, `Main.cs` | Testent la clé `orbit` | Un rendu par clé de générateur (Terre, orbite, système), le reste lit `Def.Name` |
| `LandCapsule` | Cherche l'ouvrier par la chaîne `"worker"` | La constante de `GameContent` (signalé par `critique-code-age2.md`) |

Le reste du socle est déjà générique : `EnteredTheatres` est un masque de bits, `CheckVictory` boucle sur les théâtres et leurs ancres, le réseau électrique et la population sont par carte (`MapEconomy`), chaque recherche de cible filtre sur le théâtre, `TheatreViews` crée une vue par théâtre de la partie, `StateDump` affiche le théâtre de chaque entité.

## 3. Le modèle dans `src/Sim`

### 3.1 Le théâtre `solar`

- `TheatreDef` : clé `solar`, nom « Système solaire », âge 3, ancre `stellar_forge`, budget du chercheur de chemin à mesurer (l'orbite a demandé 22 000 pour contourner un globe de rayon 20 ; le Soleil a un rayon de 12, les géantes de 6 à 8, sur 240 x 240 cases), `BlockedGoalRings` au-delà du rayon du Soleil, pas de débris dans le MVP.
- `SolarMapGenerator` (`src/Sim/World/SolarMapGenerator.cs`, nouveau) : sans hasard, entiers et `FixTrig` seulement, comme `OrbitMapGenerator`.
  `Generate(teams)` rend le duel en miroir pour deux joueurs et l'anneau par rotation au-delà, avec les zones de départ réservées, l'emplacement du Grand Faisceau de chaque joueur (`SiteKind.GreatBeam`), les gisements (ceinture, planètes rocheuses, géantes gazeuses) et `Hub` au centre du Soleil.
- Coordonnées : 240 cases au plus, loin de la limite de `FixVec2.Distance` (46 340 unités, `rapport-maquette-espace.md`).

### 3.2 Ouvrir, tenir, perdre, revenir

- `CompletePetal` avec `MaxAge` 3 : `PetalDone`, puis `OpenTheatre(p, "solar")` (Forge, deux Essaims, stock d'arrivée), événement `TheatreOpened` existant.
- Ancre : Forge stellaire ; l'élimination sur toutes les cartes ne change pas (`CheckVictory` boucle déjà).
- Retours (`design-age3-stellaire.md`, section 2.2) : Graine d'essaim (Dock orbital vers système) et Navette de retour (Forge vers orbite), décrits par `DeliversTo` et `Lands` ; bouclier d'arrivée de 90 s inchangé (`RaiseArrivalShield`).
- Un retour se produit seulement si le joueur a atteint l'âge qui ouvre la carte d'arrivée et n'y est pas.

### 3.3 Règles nouvelles, toutes petites

| Règle | Où | Remarque |
| --- | --- | --- |
| Zone de pose en anneau (Segments seulement sur l'anneau de captage) | `BuildingDef.HubRingMin`, `HubRingMax`, lus par `SiteAllows` | Distance en cases entières au carré, pas de racine |
| Vitesse accrue près du centre (Voile photonique) | `UnitDef.FastNearHubTiles`, `FastNearHubPercent`, lus là où la vitesse d'une unité est calculée (`Simulation.Movement.cs`) | Même calcul en entiers au carré |
| Tir qui consomme un stock (Lance-faisceau, 1 Flux par tir) | Le tir des bâtiments (`Simulation.Buildings.cs`) | Sans Flux, la tourelle ne tire pas : à afficher dans l'infobulle |
| Effet sur la Terre de tous (Rideau de lumière : Fermes -10 % pour tous) | Modificateurs (`Simulation.Modifiers.cs`) | Un seul drapeau partagé « un joueur au moins a le Rideau », pas un cumul, pour rester lisible ; à hacher |
| Merveille à décompte (Grand Faisceau) | Nouveau partiel `Simulation.GreatBeam.cs`, calqué sur `Simulation.Petal.cs` | Alerte dès le chantier ; durée selon le nombre d'équipes adverses en jeu si Hugo le valide |

### 3.4 Indice Kardashev

- `KardashevIndex` (`Simulation.Planetary.cs`, ligne 15) lit aujourd'hui `TotalEnergyProduced` en MW.
- Il additionnera une puissance réelle par carte : MW x 2,5 x 10^11 W pour la Terre et l'orbite (l'échelle actuelle de `KardashevScale`), et 1 % de 3,8 x 10^26 W par Segment debout dans le système.
- Calcul en virgule fixe : le logarithme binaire de `KardashevScale` existe ; on additionne les logarithmes avec une table d'écart ou on travaille en exposant et mantisse entiers, au choix du lot, avec un test qui fige quelques valeurs (1 Segment : 1,86 ; 20 Segments : 1,99 ; 27 : 2,00).
- Le prérequis de 400 MW du Projet planétaire ne change pas (il lit les MW, pas l'indice).

### 3.5 Le Flux dans `Cost`

- `ResourceKind.Flux = 7`, un champ `Flux` dans `Cost` (avec `Kinds`, l'indexeur, `Percent`), le stock dans `PlayerState`, l'affichage des coûts du client, les budgets des bots.
- C'est le changement le plus large du contenu, comme au lot 6a de l'âge 2 : il reste dans un seul lot (6a).
- Empreinte et `StateDump` : le stock de Flux n'entre que si `MaxAge` vaut 3.

### 3.6 Ordre d'un tick

Inchangé ; la seule ligne ajoutée est le Grand Faisceau, avec le Pétale, dans les systèmes nationaux (étape 8 de `plan-technique-age2.md`, section 3.5).
Les unités du système se mettent à jour avec les autres, en ordre d'identifiant global ; l'index spatial est construit par théâtre, déjà une fois par tick.

## 4. Contenu

- Nouveaux fichiers partiels, jamais `GameContent.cs` sauf l'appel d'enregistrement : `GameContent.Age3Solar.cs` (Forge, Essaim, gisements, retours), `GameContent.Age3Economy.cs` (Segment, Substrat, Station d'écopage, Flux), `GameContent.Age3Fleet.cs` (Chantier, triangle, Voile, Remorqueur, Lance-faisceau), `GameContent.Age3Techs.cs` (améliorations, Grand Faisceau, effets d'âge 3 des génies).
- Classes de blindage : la Nuée de drones demande une classe nouvelle (`ArmorClass.Drone`) pour que les bonus du triangle ne touchent qu'elle ; Corvette et Frégate peuvent reprendre `Fighter` et `Ship` si les bonus de l'orbite ne s'appliquent pas d'une carte à l'autre (ils ne le peuvent pas : aucune cible hors de la carte).
- Tout bâtiment et toute unité portent `Theatre = "solar"` et `Age = 3` ; la simulation refuse déjà un `Build` ou un `Train` hors de leur théâtre.
- Point de départ `systeme` (`src/Sim/Scenarios/ScenarioDef.cs`) : Pétale achevé chez chacun, système ouvert, `MinAge` 3 ; base des tests, des captures et des mesures, pour ne pas jouer quarante minutes à chaque essai.

## 5. Réseau, replays, sauvegardes

- `MatchSetup.MaxSupportedAge` passe à 3 (lot 4, quand la carte s'ouvre vraiment) ; `MatchSetup.Validate`, `MaxAgeTests` et `MaxAgeFormatTests` s'en servent déjà, et `MatchSetupPanel` dégrise l'âge 3 seul (`ClientMaxAge = MaxSupportedAge`).
- Format réseau, replay (format 6) et sauvegarde (format 2) inchangés : `MaxAge` y est déjà, et l'empreinte de contenu, calculée par réflexion sur tout `GameContent`, change avec le contenu de l'âge 3 et refuse un fichier ou un pair d'une autre version (`SaveGame.cs`, ligne 94).
- `ProtocolVersion` 7 vers 8 : proposé pour que deux versions différentes se refusent au premier message du salon, avec le message existant.
  Je n'ai pas vérifié comment le salon présente aujourd'hui un écart d'empreinte de contenu ; si le message est déjà clair, cette montée est inutile.
- Test réseau : `SolarNetTests` (`src/Net.Tests`, sur le modèle de `OrbitNetTests`) : deux machines en mémoire, un joueur qui ouvre le système, des ordres sur les trois cartes, une Navette de retour ; même empreinte à chaque point de contrôle.
- `StateDump` : le stock de Flux, `PetalDone`, le Grand Faisceau et son décompte.

## 6. Client

- **Rendu** : `SolarBoard.cs` (`game/scripts/Render`, nouveau), repris du prototype `game/prototypes/space/Boards/SolarBoard.cs` (Soleil, anneaux, planètes, ceinture), à la place de `TerrainBuilder`, comme `SpaceBoard` pour l'orbite ; `TheatreViews` choisit le rendu par clé de générateur.
- **Caméra** : réglage par théâtre (taille, zoom, plan lointain) ; le raccord de la maquette (double-clic sur la Terre pour descendre, molette en butée pour remonter) est déjà dans le client pour l'orbite.
- **Onglets** (`TheatreTabs.cs`, `Hud.Theatres.cs`) : un troisième onglet, « Système solaire », avec la pastille des civilisations présentes et le signal « combat » ; texte de carte verrouillée (« Achevez le Premier Pétale… ») et indication de retour (« Navette de retour, produite à la Forge stellaire »).
- **Barre du haut** : les stocks de la carte affichée, comme aujourd'hui ; dans le système, Flux, Matériaux avancés, Hélium-3, Calcul et « Soleil capté : N % ».
  Règle d'Hugo « regrouper sans rien cacher » : rien n'est retiré, les stocks restent visibles sur la carte où ils servent, et l'infobulle de chacun dit d'où il vient.
- **Alertes** : celles d'une carte cachée restent cliquables ; avec trois cartes, elles portent le nom de la carte en tête.
- **Grille de commandes** (`CommandGrid.cs`) : emplacements de l'Essaim, de la Forge, du Chantier ; touches R T Y des améliorations, comme partout.
- **Guide « Comment jouer »** (`game/scripts/Ui/Guide/GuideBook.cs`, `GuideVisuals.cs`) : un onglet « Âge 3 » (la carte, l'essaim et le Flux, le Rideau de lumière, le Grand Faisceau, revenir sur une carte perdue) ; « Qui bat qui » complété du triangle du système ; « Comment gagner » complété (le Pétale ouvre le système quand l'âge 3 est permis, le Grand Faisceau) ; page « Battre un pays sur toutes ses cartes » avec la Forge ; lexique (Flux, Segment, Grand Faisceau) ; `--guidecheck` étendu.
- **Guide « Prochaine étape »** (`ProgressionGuide.cs`) : la chaîne du système (Segments, puis Substrat, Chantier, Station d'écopage, puis Grand Faisceau), en nommant le bâtiment qui manque, leçon de `critique-gameplay-age2.md`, section 4.1.
- **Écran de fin** : les cartes tenues par chacun (trois), la part du Soleil captée dans les courbes.
- **Menu** : la bulle « Âge maximal » cite les trois victoires (Projet planétaire, Pétale, Grand Faisceau) selon l'âge choisi.
- **Tests dans le vrai client** : `SelfTest.Age3.cs` (nouveau partiel) : départ `systeme`, bascule sur les trois cartes, un ordre sur chaque carte, aucun ordre mélangé, un Segment posé hors de l'anneau refusé, alerte d'une carte cachée, captures en 1600 x 900 et 1280 x 720 ; `SelfTest.Age3Finish.cs` : victoire par le Grand Faisceau ; sauvegarde F5 puis F9 sur trois cartes.

## 7. Bots

- Les modules de l'âge 2 ne doivent pas voir le système tant qu'aucun module ne le joue : `BotContext.OnEarth` existe, l'orbite a son filtre ; le lot 7a vérifie qu'aucun bot ne donne d'ordre à une entité du système.
- `PetalModule` doit savoir que le Pétale ouvre le système quand `MaxAge` vaut 3 (lire `PetalDone`), et ne plus défendre le Pétale ensuite.
- `SolarModule.cs` et `SolarModule.Fleet.cs` (nouveaux), sur le modèle de `OrbitModule` : économie (Essaims sur la ceinture et Jupiter, Segments jusqu'à un plafond selon le profil), construction (Chantier, Substrat, Station d'écopage, Lance-faisceau), flotte en triangle, raids de Voiles contre les Segments ennemis, défense de l'anneau, retours (Graine, Navette), Grand Faisceau (`GreatBeamModule.cs`, sur le modèle de `PetalModule`).
- Profils : le vertueux prend Orbites inclinées et Esprits citoyens, le prédateur Rideau de lumière et Copies servantes ; le bot prédateur planifie déjà sa Cohésion (critique du gameplay de l'âge 1), il doit compter les malus de l'âge 3.
- À regrouper au passage, signalé par `critique-code-age2.md` : la chaîne Nanofabrique et Pas de tir écrite dans `PetalModule.BuildChain` et `OrbitModule.EarthWish`, et `FleetValue` en double ; un troisième module en ferait trois copies.
- Les bots ne tournent que sur la machine de leur siège et ont droit aux `double` : rien ne change pour le déterminisme.

## 8. Risques

| Risque | Parade |
| --- | --- |
| La généralisation change l'âge 1 ou l'âge 2 sans qu'on le voie | Lot 0 : replay de référence d'âge 2 ; les quatre replays d'âge 1 existants ; le lot 1 ne change aucune règle |
| Un endroit écrit pour l'orbite oublié | La liste de la section 2 ; recherche de `OrbitTheatre` et de `"orbit"` dans `src` et `game/scripts` à la fin du lot 1 : il ne doit rester que le contenu de l'orbite et le Pétale |
| Le Pétale se réachève ou les bots attendent toujours sa victoire | `PetalDone` et ses lecteurs dans le lot 4, comme `PlanetaryDone` au lot 4 de l'âge 2 |
| Joueur coincé sur le système | Navette payée en Flux, revenu renouvelable des Segments |
| La merveille décide toutes les parties à plusieurs | Alerte dès le chantier, décompte selon les équipes adverses (décision d'Hugo), mesure à 3, 4 et 2v2 dans le lot 10 |
| Trois cartes à suivre pour un humain | Alertes cliquables par carte ; question du gouverneur posée à Hugo |
| Équilibre des nations rompu par un effet d'âge 3 | Séries dans les deux ordres de nations au lot 6c, comme la critique de l'âge 2 l'a fait |
| Coût de simulation | Mesuré à l'âge 2 : 0,31 à 0,40 ms par tick à 8 bots sur deux cartes, pour un tick de 50 ms ; `--perf` gagne un cas « trois cartes, 8 bots » au lot 8 |

## 9. Découpage en lots

Chaque lot suit la définition de « fini » de `CLAUDE.md` (build sans avertissement, `dotnet test Kardashev.slnx` vert, `--selftest` en 1600 x 900 et 1280 x 720 quand le client est touché, captures regardées, revue adverse par un sous-agent) et la règle de l'âge 2 : un état ajouté qui n'est pas dans l'empreinte et dans `StateDump` empêche le lot d'être fini.
Chaque mécanique ajoutée à `src/Sim` vient avec un test de scénario.

### Vague 1 : en parallèle

**Lot 0 + 1. Généraliser le socle, sans rien changer au jeu** (un seul agent, le lot 0 d'abord ; seul sur les `Simulation*.cs`).
- Lot 0 : `src/Sim.Tests/Data/reference-age2.kdrp`, départ `orbite`, deux bots Normal, dix minutes, graine 1, vérifié par `ReferenceReplayTests`, enregistré sur `main` vérifié juste avant le lot 1 ; il reste ensuite comme garde de l'âge 2.
- Lot 1 : toute la section 2 (âge atteint, `PetalDone` sans effet tant que `MaxAge` vaut au plus 2, création des théâtres par boucle et clé de générateur, `OpenTheatre`, retours décrits par `DeliversTo` et `Lands`, plafond d'âge de l'empreinte, règle de zone en anneau, `IsLateStock`, rendu du client choisi par clé).
- Fichiers : `src/Sim/Simulation.cs`, `Simulation.Theatres.cs`, `Simulation.Petal.cs`, `Simulation.Hash.cs`, `src/Sim/Content/TheatreDefs.cs`, `Defs.cs`, `GameContent.Age2Orbit.cs`, `src/Sim/Entities/PlayerState.Theatres.cs`, `src/Sim/World/TheatreLayout.cs`, `src/Bots/Skirmish/BotContext.cs`, `game/scripts/Game/MatchScene.Theatres.cs`, `game/scripts/Render/TheatreViews.cs`.
- Tests : les replays de référence d'âge 1 et d'âge 2 identiques ; tous les tests existants verts sans changer leur logique ; un théâtre de test d'âge 3 vide (bac à sable) créé par la boucle ; Module et Capsule se comportent comme avant (tests de `OrbitOpeningTests`, `ArrivalShieldTests` inchangés).
- Conflits : élevés sur `src/Sim`, aucun autre lot de simulation pendant celui-ci.

**Lot M. Maquette du plateau pour Hugo** (client seulement, prototype).
- Reprendre `game/prototypes/space/Boards/SolarBoard.cs` selon `design-age3-stellaire.md`, section 1 : Soleil, anneau de captage en secteurs, Forges, planètes contestées entre voisins, ceinture, emplacements du Grand Faisceau, Terre en repère ; un duel et un anneau à 4.
- Captures `captures/espace-plateau-3-systeme-duel.png`, `-anneau-4.png`, un combat sur l'anneau, en 1600 x 900.
- Sortie : la question 1 du design posée à Hugo avec les captures ; ne touche ni `src` ni `game/scripts`.

**Lot 9. Modèles 3D du système** (seulement après le choix d'Hugo sur captures).
- Forge stellaire, Segment d'essaim, Chantier stellaire, Station d'écopage, Substrat de calcul, Lance-faisceau, Grand Faisceau ; Essaim de construction, Corvette, Nuée, Frégate, Voile, Remorqueur ; dans le style de `direction-artistique.md`.
- Fichiers : `art/models/*.py` (nouveaux), `game/assets/models/*.glb`, une ligne par modèle dans `ModelRegistry`.
- Conflits : `art/lib/kit.py` et `art/lib/palette.py`, ajouts localisés, et vérifier après fusion qu'aucune fonction de `kit.py` n'a perdu de lignes.

### Vague 2 : après la fusion du lot 1, en parallèle

**Lot 3. La carte du système dans la simulation.**
- `TheatreDef` `solar`, `SolarMapGenerator` (duel et anneau), Forge stellaire (ancre), Essaim de construction, gisements provisoires (Matériaux avancés, Hélium-3), deux vaisseaux de test aux coûts provisoires, emplacements du Grand Faisceau, `SandboxAddSolar`.
- Fichiers : `src/Sim/World/SolarMapGenerator.cs`, `src/Sim/Content/GameContent.Age3Solar.cs` (nouveaux), `TheatreDefs.cs`, `src/Sim/World/TheatreLayout.cs` (`SiteKind.GreatBeam`), `Simulation.Sandbox.cs`.
- Tests : carte symétrique à 2, 3, 4 et 8 joueurs (mêmes gisements par secteur, même distance au Soleil et aux planètes) ; un Essaim récolte et dépose à la Forge ; un vaisseau contourne le Soleil sans sortir du budget du chercheur de chemin ; on ne bâtit pas dans le secteur d'un autre ; un bâtiment à zone en anneau est refusé hors de l'anneau.
- Conflits : faibles.

**Lot 5a. Le client voit la troisième carte.**
- `SolarBoard` de rendu, caméra par théâtre, mini-carte, troisième onglet, `--theatre solar` (bac à sable) ; testé contre le théâtre de test, puis contre la vraie carte quand le lot 3 est fusionné.
- Fichiers : `game/scripts/Render/SolarBoard.cs` (nouveau), `TheatreViews.cs`, `RtsCamera.cs`, `game/scripts/Ui/Minimap.cs`, `TheatreTabs.cs`, `Hud.Theatres.cs`, `MatchScene.Theatres.cs`, `SelfTest.Age3.cs` (nouveau, première partie).
- Tests : `--selftest` (bascule sur trois cartes, ordres sur chacune, aucun ordre mélangé), captures des trois cartes en deux résolutions.
- Conflits : moyens sur `Hud*.cs` et `SelfTest.cs`, ajouts localisés.

**Lot 7a. Les bots restent hors du système.**
- Aucun module ne lit ni ne commande une entité du système.
- Fichiers : `src/Bots/Skirmish/*.cs`.
- Tests : `--series` à départ `orbite` avec `--max-age 2` identique à graine égale ; aucun ordre de bot vers une entité du théâtre `solar` dans une partie à trois cartes (bac à sable).

### Vague 3 : après les lots 3 et 7a

**Lot 4. Ouvrir le système, le tenir, le perdre, y revenir.**
- Section 3.2 en entier : `CompletePetal` selon `MaxAge`, `PetalDone` et ses lecteurs (bots, `Hud.Petal.cs`), Forge d'arrivée, Graine d'essaim et Navette de retour, `MaxSupportedAge` 3, `ProtocolVersion` 8 si retenu, point de départ `systeme`, indice Kardashev (section 3.4), `StateDump`.
- Fichiers : `Simulation.Petal.cs`, `Simulation.Theatres.cs`, `Simulation.Planetary.cs` (indice), `src/Sim/MatchSetup.cs`, `src/Sim/Scenarios/ScenarioDef.cs`, `GameContent.Age3Solar.cs`, `src/Net/Protocol/MessageCodec.cs`, `src/Net/Diagnostics/StateDump.cs`, `src/Bots/Skirmish/PetalModule.cs`, `game/scripts/Ui/Hud.Petal.cs`.
- Tests de scénario : le Pétale gagne avec `MaxAge` 2 et ouvre le système avec `MaxAge` 3, une seule fois ; perdre la Forge garde la Terre et l'orbite ; perdre les trois ancres élimine ; un joueur jamais entré dans le système est éliminé par la perte de ses deux autres cartes ; Graine et Navette rendent une ancre avec bouclier ; un joueur réduit au système avec un Segment peut payer sa Navette ; l'indice vaut 1,86 avec un Segment ; `MaxAge` 4 refusé ; `SolarNetTests` sans désynchronisation ; replay d'une partie avec ouverture et retours vérifié ; replays de référence d'âge 1 et 2 inchangés.
- Conflits : moyens sur `Simulation.cs` ; seul lot de simulation de sa vague.

### Vague 4 : après le lot 4, en parallèle

**Lot 5b. Le client suit trois cartes** : barre du haut du système (Flux, Soleil capté), alertes nommées par carte, écran de fin à trois cartes, bulle du menu, guide « Prochaine étape » de l'âge 3, `SelfTest.Age3.cs` complété, F5 et F9 sur trois cartes.
Fichiers : `Hud.TopBar.cs`, `Hud.Age2Stocks.cs` (à renommer pour tous les stocks d'après l'âge 1), `Hud.Theatres.cs`, `EndScreen.cs`, `MatchStats.cs`, `ProgressionGuide.cs`, `MatchSetupPanel.cs`, `Texts.cs`.

**Lot 6a. L'économie du système** : `Cost.Flux` et `ResourceKind.Flux` (section 3.5), Segment d'essaim (zone en anneau, part du Soleil), Substrat de calcul, Station d'écopage, coûts définitifs des lots 3 et 4, affichage des coûts dans le client, budgets des bots sur huit stocks.
Fichiers : `src/Sim/Content/Defs.cs`, `GameContent.Age3Economy.cs` (nouveau), `src/Sim/Entities/PlayerState.cs`, `Simulation.Hash.cs`, `StateDump.cs`, `game/scripts/Ui/StockStyle.cs`, `ResourceTips.cs`, `src/Bots/Skirmish/BotContext.cs`.
Tests : un Segment hors de l'anneau refusé ; un Segment produit 60 Flux par minute ; le Substrat consomme du Flux et s'arrête sans ; l'empreinte d'une partie d'âge 2 ne contient pas le Flux.

**Lot 6b. La guerre dans le système** : Chantier stellaire, Corvette, Nuée (`ArmorClass.Drone`), Frégate, Voile photonique (vitesse près du Soleil), Remorqueur, Lance-faisceau (tir payé en Flux).
Fichiers : `GameContent.Age3Fleet.cs` (nouveau), `Simulation.Movement.cs` (vitesse près du centre), `Simulation.Buildings.cs` (tir payé), `CommandGrid.cs`, `Matchups.cs`.
Tests : chaque pointe du triangle gagne un combat à coût égal ; une Voile va plus vite à 50 cases du Soleil qu'à 80 ; un Lance-faisceau sans Flux ne tire pas ; un Remorqueur abat une Forge plus vite qu'une Frégate.

**Lot 6c. Améliorations, merveille, génies** : les améliorations de chaque bâtiment (Rideau de lumière partagé), le Grand Faisceau (`Simulation.GreatBeam.cs`, victoire avec `MaxAge` 3, deux voies de prix, alerte au chantier, décompte selon la décision d'Hugo), les effets d'âge 3 des génies.
Fichiers : `GameContent.Age3Techs.cs` (nouveau), `Simulation.GreatBeam.cs` (nouveau), `Simulation.Modifiers.cs`, `src/Sim/Content/RealWorldNames.cs` seulement si Hugo choisit des génies propres à l'âge 3.
Tests : amélioration vertueuse et prédatrice exclusives ; le Rideau baisse les Fermes de tous les joueurs ; le Grand Faisceau exige 20 Segments, gagne au bout du décompte, s'annule s'il est détruit ; voie de l'Arche moins chère ; séries dans les deux ordres de nations.
Les lots 6a, 6b et 6c écrivent dans des fichiers distincts ; 6b et 6c démarrent avec des coûts provisoires.

**Lot 7b. Les bots dans le système** : `SolarModule.cs`, `SolarModule.Fleet.cs`, `GreatBeamModule.cs`, retours, regroupement de la chaîne Nanofabrique et de `FleetValue` (section 7) ; tests `SkirmishBotTests` au départ `systeme`.
Dépend de 6a et 6b ; branche le Grand Faisceau quand 6c est fusionné.

**Lot 8. Outils headless** : `--max-age 3`, `--scenario systeme`, tableau par carte à trois cartes dans `--series`, cas « trois cartes, 8 bots » dans `--perf` (`src/Headless/SkirmishTools.cs`, `PerfMode.cs`).

### Vague 5 : après les lots 5b, 6 et 7b

**Lot 10. Finitions de l'âge 3** : anneau de 3 à 8 joueurs vérifié en partie (alliés voisins, équité des secteurs mesurée par `--fairness`), guide « Comment jouer » (onglet Âge 3, « Qui bat qui », « Comment gagner », lexique, `--guidecheck`), `SelfTest.Age3Finish.cs` (victoire par le Grand Faisceau), parties à 3, 4 et 2v2 mesurées (part des fins par merveille), replay de référence d'âge 3 au départ `systeme`.
Conflits : `GuideBook.cs`, `GuideVisuals.cs`, `SelfTest.cs`.

### Vague 6 : critique

**Lot 11. Vague critique de l'âge 3**, sur le modèle de l'âge 2, deux agents en parallèle, chacun avec sa revue adverse :
- critique du code (`critique-code-age3.md`) : déterminisme et empreinte, fuites entre trois cartes, endroits encore écrits pour une carte donnée, performances à 8 bots sur trois cartes, doublons dans les bots ;
- critique du gameplay et de l'interface (`critique-gameplay-age3.md`) : parcours d'un joueur de l'orbite au système, lisibilité du Flux et de la part du Soleil, merveille à plusieurs, joueur coincé, équilibre des nations et des voies éthiques, captures avant et après.
L'âge 3 est fini quand les deux critiques sont fusionnées et vérifiées sans constat bloquant.

### Résumé des dépendances

| Lot | Dépend de | En parallèle de |
| --- | --- | --- |
| 0 + 1 Généraliser le socle | Âge 2 fini et vérifié | M, 9 |
| M Maquette du plateau | - | 0 + 1 |
| 9 Modèles 3D | Choix d'Hugo sur captures (après M) | Tous |
| 3 Carte du système | 1 | 5a, 7a |
| 5a Le client voit la troisième carte | 1 (et 3 pour finir) | 3, 7a |
| 7a Bots hors du système | 1 | 3, 5a |
| 4 Ouvrir, tenir, perdre, revenir | 3, 7a | 5a |
| 5b Le client suit trois cartes | 4, 5a | 6, 7b, 8 |
| 6a, 6b, 6c Contenu | 4, choix d'Hugo sur captures ; 6c aussi décisions 47 et 52 | 5b, 7b, 8 |
| 7b Bots dans le système | 6a, 6b (6c pour la merveille) | 5b, 8 |
| 8 Outils headless | 4 | 5b, 6, 7b |
| 10 Finitions | 5b, 6, 7b | - |
| 11 Critique | 10 | - |

### Fichiers partagés, conflits probables

- `src/Sim/Content/GameContent.cs` (une ligne d'enregistrement par lot de contenu), `Defs.cs` (lots 1 et 6a), `Simulation.Hash.cs` et `StateDump.cs` (lots 1, 4, 6a, 6c) : ajouts localisés, fusionner 6a en premier.
- `CommandGrid.cs`, `ModelRegistry`, `Hud*.cs`, `SelfTest.cs`, `GuideBook.cs`, `Texts.cs` : comme à l'âge 2, partiels et ajouts localisés.
- `art/lib/kit.py`, `art/lib/palette.py` : lot 9 seul.
- L'agent `unites-sol` touche le contenu terrestre, `CommandGrid.cs` et le guide : le fusionner avant la vague 1.

## 10. Ce qui bloque le démarrage

- **Rien ne bloque les lots 0 + 1 et M**, sauf l'âge 2 déclaré fini (section 1).
- **Le choix d'Hugo sur les captures du lot M bloque le contenu** (6a, 6b, 6c, 7b) et les modèles (9).
- **À trancher avant le lot 6c** : décompte du Grand Faisceau et Pétale à plusieurs (décision 52 de l'âge 2), génies d'âge 3, Rideau de lumière partagé.
- **Ne bloque aucun lot** : gouverneur pour trois cartes, portée de commandement en V2, montée de `ProtocolVersion`.
