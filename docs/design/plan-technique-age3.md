# Plan technique : la carte du système solaire (âge 3)

Plan du 8 décembre 2026, aucune ligne de code écrite.
Il traduit `design-age3-stellaire.md` en lots confiables à des agents dans leurs worktrees, sur le modèle de `plan-technique-age2.md`.
Il s'appuie sur la lecture du code de `main` à `aea0ee9`, puis à `3f91fe3` pour les corrections après revue, sans compilation ni test : la machine était occupée.

## Corrections après revue

Version 2 du même jour, après la revue adverse `_sessions/2026-12-07-rts-futuriste-mvp/revue-plan-age3.md` (2 bloquants, 13 importants, 13 mineurs).

- **B1, ordre du Flux** : le socle du Flux (`ResourceKind.Flux`, champ de `Cost`, indexeur sans repli silencieux sur l'Hélium-3, stock de `PlayerState`, empreinte conditionnelle, budgets des bots) passe au lot 1 ; le Segment d'essaim passe au lot 3 avec la Forge ; le lot 6a garde le Substrat, la Station d'écopage, les coûts définitifs et l'affichage (sections 2, 3.5 et 9).
- **B2, joueur coincé** : la Forge stellaire donne 30 Flux par minute, l'Essaim se paie sans Flux, la Graine livre la Forge avec deux Essaims et un stock, la Navette se paie en Flux seul ; deux tests au lot 4 (section 3.2).
- **I1** : les endroits écrits pour deux cartes oubliés sont ajoutés à la section 2 (`!= Ground` dans `Simulation.Climate.cs`, `CanShow`, `MatchRunner`, guides) ; on garde l'énumération `Delivery` avec deux cas de plus et une table, au lieu de toucher ses douze lecteurs ; recherche de fin de lot 1 élargie.
- **I2** : plus de règle d'anneau ; des emplacements de Segment marqués par siège (`TheatreSite` avec `Seat`), en nombre égal pour chaque joueur, avec un test de place à 8 joueurs.
- **I3** : une planète rocheuse et une géante gazeuse dans chaque écart entre voisins, à des rayons différents (design, section 1).
- **I4** : nouveau lot 6p « prix et statistiques » (`UnitCost`, `BuildingCost` par clé, remboursement par la même fonction, `Stat` nouvelles) avant 6b et 6c ; « Quotas d'écopage » réécrit en effet exprimable.
- **I5** : emplacement du Grand Faisceau du côté du voisin ennemi ; « le décompte ne court que si le joueur tient toutes les cartes où il est entré » soumis à Hugo ; le lot 10 mesure aussi si le poseur de merveille menait déjà.
- **I6** : la référence du lot 0 va jusqu'à la fin de partie, contient une victoire par le Pétale et un retour, au format `.txt.gz` de `ReferenceReplayTests.Matches`.
- **I7** : la vague 4 est en trois temps ; un seul lot de simulation à la fois jusqu'à 6p, puis 6b et 6c sur des fichiers vraiment distincts ; `CommandGrid.cs` attribué à chaque lot de contenu.
- **I8** : l'interface du Grand Faisceau (`Hud.GreatBeam.cs`) entre dans le lot 6c.
- **I9** : les lots 3 et 5a attendent la réponse d'Hugo sur la maquette (lot M).
- **I10** : `ClientMaxAge` découplé et laissé à 2 jusqu'à la fin de la vague 4 ; le lot 10 ouvre l'âge 3 dans le menu.
- **I11** : écart avec le GDD (condition de passage, relais de commandement) posé à Hugo (design, question 8).
- **I12** : les tests de bots du lot 7b deviennent des tests d'invariants courts ; les résultats de partie se mesurent en headless au lot 10.
- **I13** : le Rideau de lumière baisse le Flux des Segments des autres joueurs au lieu des Fermes (soumis à Hugo, design question 5).
- **Mineurs** : pas de montée de `ProtocolVersion` (M1) ; raccord par double-clic retiré, caméra par théâtre reconnue comme existante (M2) ; tableau des passages corrigé pour la Masse orbitale (M3) ; indice calculé depuis les Segments seuls (M4) ; part du Soleil affichée par joueur seulement (M5) ; test du lot 1 refait (M6) ; population écrite (M7) ; rayons des planètes rentrés dans la carte (M8) ; Voile sans bonus contre les bâtiments, Segments fragiles (M9) ; vaisseaux de test retirés par 6b (M10) ; `Simulation.Petal.cs` dans la liste du lot 3 (M11) ; M12 et M13 posés à Hugo.

## Décisions d'Hugo du 8 décembre 2026 (lot M)

- Plateau du système validé sur les captures de la maquette (`design-age3-stellaire.md`, question 1), avec deux ajustements appliqués au lot 3 :
  - en duel, symétrie par demi-tour autour du Soleil (et non miroir nord-sud), pour que les deux emplacements du Grand Faisceau soient de part et d'autre du Soleil et non collés ; le duel est donc l'anneau à deux joueurs, avec un seul générateur ;
  - 20 emplacements de Segment par joueur (au lieu de 24), pour que tout tienne à 8 joueurs avec le Grand Faisceau et un passage libre entre deux arcs.
- Pour y tenir, l'anneau de captage va de 16 à 32 cases (cinq rangées) et la Forge est à 42 cases du Soleil (design, section 1.1).

## En bref

- **On ne réécrit pas le socle des théâtres** : une `Simulation`, une liste d'entités en ordre d'identifiant, `Entity.Theatre`, un `Step`, une empreinte.
  L'âge 2 l'a construit pour N cartes ; il reste quelques endroits écrits pour exactement deux cartes, qu'un premier lot généralise sans rien changer au jeu (section 2).
- **Le système solaire est un troisième théâtre** (`solar`, index 2), créé par `Simulation.Create` quand `MatchSetup.MaxAge` vaut 3, avec son générateur sans hasard, comme l'orbite.
- **Le Pétale achevé ouvre le système** quand `MaxAge` vaut 3, exactement comme le Projet planétaire ouvre l'orbite quand `MaxAge` vaut 2 ; il gagne toujours quand `MaxAge` vaut 2.
- **Formats** : `MaxAge` est déjà écrit sur le réseau, dans les replays et les sauvegardes (`MessageCodec.WriteSetup`, un octet) ; passer `MatchSetup.MaxSupportedAge` à 3 ne change aucun format.
  Le nouveau contenu change l'empreinte de contenu, qui refuse déjà un replay, une sauvegarde ou un pair d'une autre version, avec un message clair dans le salon (`src/Net/Lobby/HostLobby.cs:18` et `:19`) : pas de montée de `ProtocolVersion`.
- **Un replay de référence d'âge 2 d'abord** (recommandé par `critique-code-age2.md`, section 6) : le lot de généralisation touche le Pétale, les retours et l'âge du joueur, et doit prouver qu'il ne change ni l'âge 1 ni l'âge 2.
- **L'âge 3 reste caché dans le menu** jusqu'à la fin de la vague 4 : Hugo joue `main` et ne doit pas tomber sur un système vide.
- Seize lots (0 et 1 comptés ensemble) en six vagues (section 9) ; un seul lot de simulation à la fois touche les fichiers `Simulation*.cs` partagés, sauf 6b et 6c dont les fichiers sont listés et distincts.

## 1. Prérequis avant le premier lot

- **L'âge 2 déclaré fini** : la critique du gameplay de l'âge 2 est fusionnée (`aea0ee9`) mais pas encore vérifiée (build, tests, selftest dans les deux résolutions, guidecheck), et l'agent `unites-sol` doit reprendre et fusionner ses unités terrestres.
  Les lots de simulation de l'âge 3 partent de ce `main` vérifié.
- **Décisions de l'âge 2 qui changent l'âge 3** (`decisions-reveil.md`) : 47 (prix et décompte du Pétale, puisque le Pétale devient une porte), 51 (joueur coincé en orbite), 52 (Pétale à 3 joueurs et plus), 46 (seuil de débris et `Simulation.UnitCost`).
  Aucune ne bloque les vagues 1 et 2 ; 47 et 52 doivent être tranchées avant le lot 6c, 46 avant le lot 6p.
- **Le plateau du système validé par Hugo sur captures** (`design-age3-stellaire.md`, section 10, question 1) : bloque la carte (lot 3), son rendu (lot 5a), donc tout ce qui suit, et les modèles (lot 9).
  Seuls les lots 0 + 1, M et 7a n'en dépendent pas.

## 2. Ce qui est écrit pour deux cartes aujourd'hui

Lecture de `main` ; c'est la liste de travail du lot 1.

| Endroit | Aujourd'hui | Ce qu'il faut |
| --- | --- | --- |
| `PlayerState.Age` (`src/Sim/Entities/PlayerState.Theatres.cs`) | `PlanetaryDone ? 2 : 1` | Un âge atteint qui monte avec chaque porte : 2 au Projet planétaire, 3 au Pétale ; `PetalDone` comme `PlanetaryDone`, pour que le décompte ne se relance pas |
| `Simulation.Create` (`src/Sim/Simulation.cs`, ligne 102) | `if (MaxAge > 1) AddOrbitTheatre()` | Une boucle sur les `TheatreDef` dont l'âge est au plus `MaxAge`, chacune avec son générateur |
| `AddOrbitTheatre`, `OpenOrbit` (`Simulation.Theatres.cs`) | Écrits pour la clé `orbit` | `AddTheatreFor(def)` et `OpenTheatre(p, clé)` qui lisent dans la `TheatreDef` les unités d'arrivée et le stock d'arrivée (aujourd'hui `OrbitArrivalCargos`, `OrbitArrivalStock`) |
| `TheatreDef` (`src/Sim/Content/TheatreDefs.cs`) | Pas de clé de générateur | Une clé de générateur (`ground`, `orbit`, `solar`), l'âge qui ouvre la carte, les unités et le stock d'arrivée |
| `Delivery` (`src/Sim/Content/Defs.cs:86`), `Deliver`, `DeliveryTheatre`, `DeliveryBlocker` (`Simulation.Theatres.cs`) | Une énumération à deux cas (Module, Capsule), un `switch` par cas, « Projet planétaire achevé requis » en dur | On garde l'énumération, qui gagnera deux cas au lot 4 (Graine, Navette) ; une table « cas vers clé du théâtre d'arrivée et forme d'arrivée » remplace les `switch` ; la condition devient « l'âge qui ouvre ce théâtre est atteint ». Les lecteurs de `Delivery` hors simulation (`OrbitModule.cs:136`, `:150`, `:193`, `:257`, `:265`, `BasicBot.cs:147`, `ArmyModule.cs:71`, `Hud.cs:666` et `:750`, `Matchups.cs:15` et `:22`, `Hud.Theatres.cs:135`) testent un cas précis et ne changent pas |
| `CompletePetal` (`Simulation.Petal.cs`) | Victoire toujours | Victoire si `MaxAge` vaut 2 ; sinon `PetalDone` et ouverture du théâtre `solar` (lot 4) |
| `PetalSite`, `PetalBlocker`, `UpdatePetals` | Lisent l'orbite par sa clé | Inchangés : le Pétale reste un objet de l'orbite |
| Récolte orbitale (`src/Sim/Simulation.Climate.cs:89`) | `if (def.Theatre != GameContent.GroundTheatre)` applique `Stat.OrbitalGather` | `def.Theatre == OrbitTheatre`, sinon les améliorations de récolte orbitale de l'âge 2 (`GameContent.Age2Techs.cs:58` et `:62`) toucheraient les Essaims du système |
| Empreinte (`Simulation.Hash.cs`) | Plafond d'âge des technologies : 1 si une seule carte, sinon tout | Plafond d'âge = `MaxAge` de la partie ; les stocks, états et entités ajoutés par l'âge 3 n'entrent que si `MaxAge` vaut 3, pour que les replays de référence d'âge 1 et d'âge 2 gardent leur empreinte |
| `Cost` (`src/Sim/Content/Defs.cs:20` à `:42`), `ResourceKind` (`:10`) | Sept stocks ; l'indexeur finit par `_ => Helium3`, donc un stock oublié rend l'Hélium-3 sans erreur | `ResourceKind.Flux = 7`, un dernier paramètre optionnel `int Flux = 0` dans `Cost`, `Kinds`, `Percent`, un cas `Flux` explicite dans l'indexeur et un dernier cas qui lève une exception au lieu de rendre l'Hélium-3 ; le stock dans `PlayerState` ; `StateDump` et empreinte seulement si `MaxAge` vaut 3 (B1) |
| `BotContext.IsAge2` (`src/Bots/Skirmish/BotContext.cs`, ligne 175) et `BotContext.Sum` | `kind > Credits` | Renommé `IsLateStock`, qui couvre le Flux ; `Sum` compte le Flux |
| `SiteAllows` (`src/Sim/Simulation.Petal.cs:62`) | Lit les emplacements géostationnaires et L1 | Inchangé au lot 1 ; le lot 3 y ajoute le cas des emplacements de Segment marqués par siège (section 3.3) |
| Client : `MatchScene.Theatres.cs` (`IsSpaceTheatre`, `--theatre`, `CanShow` ligne 161), `SpaceBoard.cs`, `Hud.Theatres.cs`, `TheatreTabs.cs`, `Main.cs:209` | Testent la clé `orbit` ou `!= Ground` ; `CanShow` autorise toute carte dès `PlanetaryDone` | Un rendu par clé de générateur (Terre, orbite, système), le reste lit `Def.Name` ; `CanShow` lit l'âge qui ouvre la carte |
| Guides du client : `ProgressionGuide.cs:179`, `Hud.Guide.cs:22`, `Hud.Systems.cs:441` | « Vue orbite, sinon Terre » | Lisent la clé du théâtre affiché ; le contenu d'âge 3 des guides reste au lot 5b |
| Headless : `src/Headless/MatchRunner.cs:248` | `age2 = e.Theatre != Simulation.Ground` | Âge lu depuis la `TheatreDef` de l'entité |
| `OrbitModule.EnemyOnlyInOrbit` (`src/Bots/Skirmish/OrbitModule.cs:119`) | Un ennemi qui tient l'orbite sans la Terre est « seulement en orbite » | Laissé tel quel au lot 1, revu au lot 7b (un ennemi qui tient le système et l'orbite) |
| `LandCapsule` | Cherche l'ouvrier par la chaîne `"worker"` | La constante de `GameContent` (signalé par `critique-code-age2.md`) |

Le reste du socle est déjà générique : `EnteredTheatres` est un masque de bits, `CheckVictory` boucle sur les théâtres et leurs ancres, le réseau électrique et la population sont par carte (`MapEconomy`), chaque recherche de cible filtre sur le théâtre, `TheatreViews` crée une vue par théâtre de la partie, `StateDump` affiche le théâtre de chaque entité.

## 3. Le modèle dans `src/Sim`

### 3.1 Le théâtre `solar`

- `TheatreDef` : clé `solar`, nom « Système solaire », âge 3, ancre `stellar_forge`, budget du chercheur de chemin à mesurer (l'orbite a demandé 22 000 pour contourner un globe de rayon 20 ; le Soleil a un rayon de 12, les géantes de 6 à 8, sur 240 x 240 cases), `BlockedGoalRings` au-delà du rayon du Soleil, pas de débris dans le MVP.
- `SolarMapGenerator` (`src/Sim/World/SolarMapGenerator.cs`, nouveau) : sans hasard, entiers et `FixTrig` seulement, comme `OrbitMapGenerator`.
  `Generate(teams)` rend un anneau symétrique par rotation de 2 à 8 joueurs, le duel étant le demi-tour exact, case pour case (décision d'Hugo du 8 décembre), avec les zones de départ réservées, les 20 emplacements de Segment de chaque siège (`SiteKind.SwarmSegment`, `Seat` renseigné), l'emplacement du Grand Faisceau de chaque joueur (`SiteKind.GreatBeam`, du côté du voisin ennemi), les gisements (ceinture, une planète rocheuse et une géante gazeuse par écart entre voisins) et `Hub` au centre du Soleil.
- Coordonnées : 240 cases au plus, loin de la limite de `FixVec2.Distance` (46 340 unités, `rapport-maquette-espace.md`) ; aucune planète ni lune à moins de 8 cases du bord, sur les axes compris (design, section 1.1).

### 3.2 Ouvrir, tenir, perdre, revenir

- `CompletePetal` avec `MaxAge` 3 : `PetalDone`, puis `OpenTheatre(p, "solar")` (Forge, deux Essaims, stock d'arrivée), événement `TheatreOpened` existant.
- Ancre : Forge stellaire ; l'élimination sur toutes les cartes ne change pas (`CheckVictory` boucle déjà).
- Retours (`design-age3-stellaire.md`, section 2.2) : Graine d'essaim (Dock orbital vers système) et Navette de retour (Forge vers orbite), deux cas de `Delivery` lus par la table du lot 1 ; bouclier d'arrivée de 90 s inchangé (`RaiseArrivalShield`).
- Un retour se produit seulement si le joueur a atteint l'âge qui ouvre la carte d'arrivée et n'y est pas.
- **Revenu renouvelable du système (B2)** :
  - la Forge stellaire donne 30 Flux par minute, sur le modèle de `CreditsPerSecond` du Centre de gouvernement (`GameContent.cs:70`, appliqué dans `Simulation.Buildings.cs:24` à `:27`) ;
  - le même champ porte les 60 Flux par minute du Segment ; il ne dépend pas du réseau électrique (`EnergyRatio`), le système n'en a pas dans le MVP ;
  - l'Essaim de construction se paie en Matériaux avancés seuls, la Navette en Flux seul (150 Flux, soit cinq minutes de Forge seule) ;
  - la Graine livre la Forge avec deux Essaims et un stock d'arrivée, comme l'ouverture.
- Ce qui reste ouvert : un joueur réduit à une Forge, sans Matériaux avancés ni Essaim, peut toujours partir par la Navette, mais ne rebâtit rien sur place ; c'est une décision à poser à Hugo avec la décision 51 (design, question 9).

### 3.3 Règles nouvelles

| Règle | Où | Lot | Remarque |
| --- | --- | --- | --- |
| Emplacements de Segment par siège | `SiteKind.SwarmSegment`, `TheatreSite.Seat`, lus par `SiteAllows` (`Simulation.Petal.cs:62`) | 3 | Règle la réservation des arcs, l'équité, le nombre maximal de Segments et la pose par les bots, sans règle d'anneau ; les emplacements `Geostationary` de l'âge 2 ne sont lus nulle part et ne servent pas de modèle |
| Revenu en Flux d'un bâtiment | Champ de revenu par minute à côté de `CreditsPerSecond` (`Simulation.Buildings.cs:24`), multiplié par une `Stat` de rendement du Flux | 3 | La `Stat` reçoit plus tard les améliorations des Segments et l'ombre du Rideau (6c), sans toucher `Simulation.Buildings.cs` |
| Prix par joueur | `Simulation.UnitCost(p, def)` et `BuildingCost(p, def)` par clé, lus par le paiement (`Simulation.Commands.cs:290` et `:295`), le remboursement (`Simulation.Commands.cs:73`, `Simulation.Theatres.cs:133`), les bots et l'interface | 6p | Demandé par `critique-code-age2.md`, section 2 ; le remboursement passe par la même fonction, sinon une annulation rapporterait plus qu'elle n'a coûté |
| Statistiques nouvelles | `src/Sim/Content/SystemDefs.cs` : PV d'unité en pourcentage, portée des tourelles, bonus de dégâts d'un bâtiment contre une classe (`UpdateBuildingDefense` passe aujourd'hui une liste vide, `Simulation.Buildings.cs:96`), épuisement des gisements, Cohésion par tranche de Segments | 6p | Chaque `Stat` a un test de scénario ; une `Stat` sans effet du design est retirée |
| Vitesse accrue près du centre (Voile photonique) | `UnitDef.FastNearHubTiles`, `FastNearHubPercent`, lus là où la vitesse d'une unité est calculée (`Simulation.Movement.cs`) | 6b | Distance en cases entières au carré, pas de racine |
| Tir qui consomme un stock (Lance-faisceau, 1 Flux par tir) | Le tir des bâtiments (`Simulation.Buildings.cs`) | 6b | Sans Flux, la tourelle ne tire pas : infobulle au lot 6c |
| Ombre du Rideau de lumière | Modificateurs (`Simulation.Modifiers.cs`) : la `Stat` de rendement du Flux de chaque joueur baisse de 10 % si un autre joueur au moins a le Rideau | 6c | Un drapeau, pas un cumul ; à hacher ; sous réserve d'Hugo (design, question 5) |
| Merveille à décompte (Grand Faisceau) | Nouveau partiel `Simulation.GreatBeam.cs`, calqué sur `Simulation.Petal.cs`, une ligne dans `UpdateSystems` (`Simulation.Systems.cs:29` à `:35`) | 6c | Alerte dès le chantier ; règles du décompte selon les décisions d'Hugo (design, section 6.2) |

### 3.4 Indice Kardashev

- `KardashevIndex` (`Simulation.Planetary.cs`, ligne 15) lit aujourd'hui `TotalEnergyProduced` en MW.
- Quand le joueur a au moins un Segment debout, l'indice se calcule depuis les Segments seuls : N x 3,8 x 10^24 W, avec le `KardashevScale.Log2` existant.
  La Terre et l'orbite (10^16 W au plus) pèsent huit ordres de grandeur de moins et sont ignorées, sans somme de logarithmes ni table.
- Sans Segment, rien ne change.
- Un test fige quelques valeurs : 1 Segment, 1,86 ; 20 Segments, 1,99 ; 27, 2,00.
- Le prérequis de 400 MW du Projet planétaire ne change pas (il lit les MW, pas l'indice).

### 3.5 Le Flux dans `Cost`

- Le socle (énumération, champ de `Cost`, indexeur, `Percent`, stock de `PlayerState`, empreinte et `StateDump` conditionnels, `BotContext.Sum` et `IsLateStock`) est au lot 1, qui ne change aucune règle : aucun contenu ne coûte encore de Flux.
- Le Segment et le revenu en Flux sont au lot 3 ; l'affichage des coûts et des stocks du client (`StockStyle.cs`, `ResourceTips.cs`) et les coûts définitifs au lot 6a.
- `StateHashCoverageTests` tourne aussi sur une partie d'âge 3 (lot 4), sinon le stock de Flux n'est vérifié nulle part.

### 3.6 Ordre d'un tick

Inchangé ; la seule ligne ajoutée est le Grand Faisceau, après le Pétale, dans `UpdateSystems` (`Simulation.Systems.cs:29` à `:35`).
Les unités du système se mettent à jour avec les autres, en ordre d'identifiant global ; l'index spatial est construit par théâtre, déjà une fois par tick.

## 4. Contenu

- Nouveaux fichiers partiels, jamais `GameContent.cs` sauf l'appel d'enregistrement :
  - `GameContent.Age3Solar.cs` (Forge, Essaim, Segment, gisements, retours), lots 3 et 4 ;
  - `GameContent.Age3Economy.cs` (Substrat, Station d'écopage, coûts définitifs), lot 6a ;
  - `GameContent.Age3Fleet.cs` (Chantier, triangle, Voile, Remorqueur, Lance-faisceau), lot 6b ;
  - `GameContent.Age3Techs.cs` (améliorations, Grand Faisceau, effets d'âge 3 des génies), lot 6c.
- Le lot 6a écrit les coûts définitifs dans `GameContent.Age3Solar.cs` en même temps que `Age3Economy.cs` ; aucun autre lot de la vague 4 ne touche `Age3Solar.cs`.
- Classes de blindage : la Nuée de drones demande une classe nouvelle (`ArmorClass.Drone`) pour que les bonus du triangle ne touchent qu'elle ; Corvette et Frégate reprennent `Fighter` et `Ship`, les bonus de l'orbite ne pouvant pas s'appliquer d'une carte à l'autre (aucune cible hors de la carte).
- La Voile n'a pas de bonus contre les bâtiments (il n'existe de bonus que par classe, et un bonus contre `Building` en ferait une seconde unité de siège) : ce sont les Segments qui ont peu de PV.
- Population : comme le Dock orbital (`PopProvided = 10`, `GameContent.Age2Orbit.cs:43`), seule la Forge en donne ; les valeurs de chaque unité sont dans le design (section 5), à recaler en headless.
- Tout bâtiment et toute unité portent `Theatre = "solar"` et `Age = 3` ; la simulation refuse déjà un `Build` ou un `Train` hors de leur théâtre.
- Point de départ `systeme` (`src/Sim/Scenarios/ScenarioDef.cs`) : Pétale achevé chez chacun, système ouvert, `MinAge` 3 ; base des tests, des captures et des mesures, pour ne pas jouer quarante minutes à chaque essai.

## 5. Réseau, replays, sauvegardes

- `MatchSetup.MaxSupportedAge` passe à 3 au lot 4, quand la carte s'ouvre vraiment ; `MatchSetup.Validate`, `MaxAgeTests` et `MaxAgeFormatTests` s'en servent déjà.
- `ClientMaxAge` (`game/scripts/Ui/MatchSetupPanel.cs:39`) vaut aujourd'hui `MaxSupportedAge` ; le lot 4 le découple et le fixe à 2, le lot 10 le remet à `MaxSupportedAge`.
  D'ici là, l'âge 3 et le départ `systeme` restent grisés dans le menu (`MatchSetupPanel.cs:246`) ; le headless et les tests s'en servent librement.
- Format réseau, replay (format 6) et sauvegarde (format 2) inchangés : `MaxAge` y est déjà, et l'empreinte de contenu, calculée par réflexion sur tout `GameContent`, change avec le contenu de l'âge 3 et refuse un fichier ou un pair d'une autre version (`SaveGame.cs`, ligne 94).
- Pas de montée de `ProtocolVersion` : le salon refuse déjà un pair d'une autre version, sur `SimBuild` ou sur l'empreinte de contenu, avec un message clair (`src/Net/Lobby/HostLobby.cs:18` et `:19`).
- Test réseau : `SolarNetTests` (`src/Net.Tests`, sur le modèle de `OrbitNetTests`) : deux machines en mémoire, un joueur qui ouvre le système, des ordres sur les trois cartes, une Navette de retour ; même empreinte à chaque point de contrôle.
- `StateDump` : le stock de Flux, `PetalDone`, le Grand Faisceau et son décompte, le drapeau du Rideau.

## 6. Client

- **Rendu** : `SolarBoard.cs` (`game/scripts/Render`, nouveau), repris du prototype `game/prototypes/space/Boards/SolarBoard.cs` (Soleil, anneau de captage et ses emplacements, planètes, ceinture), à la place de `TerrainBuilder`, comme `SpaceBoard` pour l'orbite ; `TheatreViews` choisit le rendu par clé de générateur.
- **Caméra** : le réglage par théâtre existe déjà (`MatchScene.Theatres.cs`, autour de la ligne 130) ; le lot 5a y ajoute les valeurs du système.
- **Changer de carte** : F6 et les onglets, comme à l'âge 2 (`MatchScene.Theatres.cs:164` à `:181`) ; le raccord de la maquette (double-clic pour descendre, molette en butée pour remonter) n'existe pas dans le client et reste hors du MVP.
- **Onglets** (`TheatreTabs.cs`, `Hud.Theatres.cs`) : un troisième onglet, « Système solaire », avec la pastille des civilisations présentes et le signal « combat » ; texte de carte verrouillée (« Achevez le Premier Pétale… ») et indication de retour (« Navette de retour, produite à la Forge stellaire »).
- **Barre du haut** : les stocks de la carte affichée, comme aujourd'hui ; dans le système, Flux, Matériaux avancés, Hélium-3, Calcul et « Soleil capté : N % », la part du joueur seulement, jamais un total de tous les joueurs qui dépasserait 100 %.
  Règle d'Hugo « regrouper sans rien cacher » : rien n'est retiré, les stocks restent visibles sur la carte où ils servent, et l'infobulle de chacun dit d'où il vient.
- **Alertes** : celles d'une carte cachée restent cliquables ; avec trois cartes, elles portent le nom de la carte en tête.
- **Grille de commandes** (`CommandGrid.cs`, `SlotOf` ligne 45) : chaque lot de contenu y ajoute ses propres emplacements, en ajouts localisés (lot 3 : Forge, Essaim, Segment ; lot 4 : Graine sur le Dock, Navette ; lot 6a : Substrat, Station ; lot 6b : Chantier, vaisseaux, Lance-faisceau ; lot 6c : Grand Faisceau) ; le selftest vérifie que chaque bâtiment d'une carte en a un (`SelfTest.Theatres.cs:174`).
- **Grand Faisceau** (lot 6c, `game/scripts/Ui/Hud.GreatBeam.cs`, sur le modèle de `Hud.Petal.cs`) : bandeau de décompte, alertes du chantier et du décompte, marquage de l'emplacement, bouton de pose avec sa raison de refus ; infobulles du Rideau de lumière et du Lance-faisceau sans Flux.
- **Guide « Comment jouer »** (`game/scripts/Ui/Guide/GuideBook.cs`, `GuideVisuals.cs`) : un onglet « Âge 3 » (la carte, l'essaim et le Flux, le Rideau de lumière, le Grand Faisceau, revenir sur une carte perdue) ; « Qui bat qui » complété du triangle du système ; « Comment gagner » complété (le Pétale ouvre le système quand l'âge 3 est permis, le Grand Faisceau) ; page « Battre un pays sur toutes ses cartes » avec la Forge ; lexique (Flux, Segment, Grand Faisceau) ; `--guidecheck` étendu.
- **Guide « Prochaine étape »** (`ProgressionGuide.cs`) : la chaîne du système (Segments, puis Substrat, Chantier, Station d'écopage, puis Grand Faisceau), en nommant le bâtiment qui manque, leçon de `critique-gameplay-age2.md`, section 4.1.
- **Écran de fin** : les cartes tenues par chacun (trois), la part du Soleil captée par chacun dans les courbes.
- **Menu** : la bulle « Âge maximal » cite les trois victoires (Projet planétaire, Pétale, Grand Faisceau) selon l'âge choisi ; l'âge 3 n'y devient choisissable qu'au lot 10.
- **Tests dans le vrai client** : `SelfTest.Age3.cs` (nouveau partiel) : départ `systeme`, bascule sur les trois cartes, un ordre sur chaque carte, aucun ordre mélangé, un Segment posé hors d'un emplacement à soi refusé, alerte d'une carte cachée, captures en 1600 x 900 et 1280 x 720 ; `SelfTest.Age3Finish.cs` : victoire par le Grand Faisceau ; sauvegarde F5 puis F9 sur trois cartes.

## 7. Bots

- Les modules de l'âge 2 ne doivent pas voir le système tant qu'aucun module ne le joue : `BotContext.OnEarth` existe, l'orbite a son filtre ; le lot 7a vérifie qu'aucun bot ne donne d'ordre à une entité du système.
- `PetalModule` doit savoir que le Pétale ouvre le système quand `MaxAge` vaut 3 (lire `PetalDone`), et ne plus défendre le Pétale ensuite.
- `SolarModule.cs` et `SolarModule.Fleet.cs` (nouveaux), sur le modèle de `OrbitModule` : économie (Essaims sur la ceinture et les planètes, Segments sur ses emplacements jusqu'à un plafond selon le profil), construction (Chantier, Substrat, Station d'écopage, Lance-faisceau), flotte en triangle, raids de Voiles contre les Segments ennemis, défense de l'anneau, retours (Graine, Navette), Grand Faisceau (`GreatBeamModule.cs`, sur le modèle de `PetalModule`).
- `OrbitModule.EnemyOnlyInOrbit` (ligne 119) revu pour un ennemi qui tient le système.
- Profils : le vertueux prend Orbites inclinées et Esprits citoyens, le prédateur Rideau de lumière et Copies servantes ; le bot prédateur planifie déjà sa Cohésion (critique du gameplay de l'âge 1), il doit compter les malus de l'âge 3.
- À regrouper au passage, signalé par `critique-code-age2.md` : la chaîne Nanofabrique et Pas de tir écrite dans `PetalModule.BuildChain` et `OrbitModule.EarthWish`, et `FleetValue` en double ; un troisième module en ferait trois copies.
- Les bots ne tournent que sur la machine de leur siège et ont droit aux `double` : rien ne change pour le déterminisme.

## 8. Risques

| Risque | Parade |
| --- | --- |
| La généralisation change l'âge 1 ou l'âge 2 sans qu'on le voie | Lot 0 : replay de référence d'âge 2 jusqu'à la victoire par le Pétale, avec un retour ; les quatre replays d'âge 1 existants ; le lot 1 ne change aucune règle |
| Un endroit écrit pour l'orbite oublié | La liste de la section 2 ; à la fin du lot 1, recherche de `Ground`, `GroundTheatre`, `OrbitTheatre`, `"orbit"` et `PlanetaryDone` dans `src` et `game/scripts` : chaque occurrence restante est justifiée dans le rapport du lot |
| Le Pétale se réachève ou les bots attendent toujours sa victoire | `PetalDone` et ses lecteurs dans le lot 4, comme `PlanetaryDone` au lot 4 de l'âge 2 |
| Joueur coincé sur le système | Débit de Flux de la Forge, Navette payée en Flux seul, Essaim sans Flux, Graine livrée avec deux Essaims et un stock ; tests du lot 4 |
| Un stock oublié dans un `switch` sur `ResourceKind` | L'indexeur de `Cost` lève une exception sur un stock inconnu au lieu de rendre l'Hélium-3 |
| La merveille décide toutes les parties à plusieurs | Alerte dès le chantier, emplacement face au voisin ennemi, décompte sous condition (décisions d'Hugo) ; mesure à 3, 4 et 2v2 au lot 10, avec l'écart entre le poseur et les autres au début du chantier |
| Trois cartes à suivre pour un humain | Alertes cliquables par carte ; question du gouverneur posée à Hugo |
| Un âge 3 inachevé ouvert à Hugo dans le menu | `ClientMaxAge` à 2 jusqu'au lot 10 |
| Équilibre des nations rompu par un effet d'âge 3 | Séries dans les deux ordres de nations au lot 6c, comme la critique de l'âge 2 l'a fait |
| Coût de simulation | Mesuré à l'âge 2 : 0,31 à 0,40 ms par tick à 8 bots sur deux cartes, pour un tick de 50 ms ; `--perf` gagne un cas « trois cartes, 8 bots » au lot 8 |

## 9. Découpage en lots

Chaque lot suit la définition de « fini » de `CLAUDE.md` (build sans avertissement, `dotnet test Kardashev.slnx` vert, `--selftest` en 1600 x 900 et 1280 x 720 quand le client est touché, captures regardées, revue adverse par un sous-agent) et la règle de l'âge 2 : un état ajouté qui n'est pas dans l'empreinte et dans `StateDump` empêche le lot d'être fini.
Chaque mécanique ajoutée à `src/Sim` vient avec un test de scénario.

### Vague 1 : en parallèle

**Lot 0 + 1. Généraliser le socle, sans rien changer au jeu** (un seul agent, le lot 0 d'abord ; seul sur les `Simulation*.cs`).
- Lot 0 : une référence d'âge 2 de plus dans `ReferenceReplayTests.Matches` (`src/Sim.Tests/ReferenceReplayTests.cs:26` à `:39`), fichier `.txt.gz` dans `src/Sim.Tests/Data/` comme les autres, départ `orbite`, deux bots, jouée jusqu'à la fin de partie.
  La graine et les niveaux sont choisis pour que la partie contienne une victoire par le Pétale et au moins un retour (Module ou Capsule), vérifié avec le récit `--seed` avant d'enregistrer, sur `main` vérifié juste avant le lot 1 ; elle reste ensuite comme garde de l'âge 2.
- Lot 1 : toute la section 2 (âge atteint, `PetalDone` sans effet tant que `MaxAge` vaut au plus 2, création des théâtres par boucle et clé de générateur, `OpenTheatre`, table des retours, récolte orbitale limitée à l'orbite, plafond d'âge de l'empreinte, socle du Flux, `IsLateStock`, `CanShow` par âge, rendu du client choisi par clé, guides et headless lus par clé).
- Fichiers : `src/Sim/Simulation.cs`, `Simulation.Theatres.cs`, `Simulation.Petal.cs`, `Simulation.Hash.cs`, `Simulation.Climate.cs`, `src/Sim/Content/TheatreDefs.cs`, `Defs.cs`, `GameContent.Age2Orbit.cs`, `src/Sim/Entities/PlayerState.cs`, `PlayerState.Theatres.cs`, `src/Net/Diagnostics/StateDump.cs`, `src/Bots/Skirmish/BotContext.cs`, `src/Headless/MatchRunner.cs`, `game/scripts/Game/MatchScene.Theatres.cs`, `game/scripts/Render/TheatreViews.cs`, `game/scripts/Main.cs`, `game/scripts/Ui/ProgressionGuide.cs`, `Hud.Guide.cs`, `Hud.Systems.cs`.
- Tests : les replays de référence d'âge 1 et d'âge 2 identiques ; tous les tests existants verts sans changer leur logique ; la boucle crée exactement les théâtres d'avant avec `MaxAge` 1 et 2 ; l'indexeur de `Cost` rend le Flux et lève sur un stock inconnu ; l'empreinte d'une partie d'âge 2 ne contient pas le Flux ; Module et Capsule se comportent comme avant (`OrbitOpeningTests`, `ArrivalShieldTests` inchangés).
  Le théâtre d'âge 3 lui-même est testé au lot 3, par le bac à sable : `MatchSetup.Validate` refuse `MaxAge` 3 jusqu'au lot 4 (`src/Sim/MatchSetup.cs:56`).
- Conflits : élevés sur `src/Sim`, aucun autre lot de simulation pendant celui-ci.

**Lot M. Maquette du plateau pour Hugo** (client seulement, prototype).
- Reprendre `game/prototypes/space/Boards/SolarBoard.cs` selon `design-age3-stellaire.md`, section 1 : Soleil, anneau de captage et ses emplacements de Segment par joueur, Forges, une planète rocheuse et une géante par écart, ceinture, emplacements du Grand Faisceau, Terre en repère ; un duel, un anneau à 3 et un anneau à 4.
- Captures `captures/espace-plateau-3-systeme-duel.png`, `-anneau-3.png`, `-anneau-4.png`, un combat sur l'anneau, en 1600 x 900.
- Sortie : la question 1 du design posée à Hugo avec les captures ; ne touche ni `src` ni `game/scripts`.
- Le lot M passe avant les lots 3 et 5a : sa réponse les débloque.

**Lot 9. Modèles 3D du système** (seulement après le choix d'Hugo sur captures).
- Forge stellaire, Segment d'essaim, Chantier stellaire, Station d'écopage, Substrat de calcul, Lance-faisceau, Grand Faisceau ; Essaim de construction, Corvette, Nuée, Frégate, Voile, Remorqueur ; dans le style de `direction-artistique.md`.
- Fichiers : `art/models/*.py` (nouveaux), `game/assets/models/*.glb`, une ligne par modèle dans `ModelRegistry`.
- Conflits : `art/lib/kit.py` et `art/lib/palette.py`, ajouts localisés, et vérifier après fusion qu'aucune fonction de `kit.py` n'a perdu de lignes.

### Vague 2 : après la fusion du lot 1 et la réponse d'Hugo sur la maquette

**Lot 3. La carte du système dans la simulation** (réponse d'Hugo au lot M reçue le 8 décembre : demi-tour en duel, 20 emplacements par joueur).
- `TheatreDef` `solar`, `SolarMapGenerator` (anneau de 2 à 8 joueurs, duel par demi-tour), Forge stellaire (ancre, 30 Flux par minute), Essaim de construction (Matériaux avancés seuls), Segment d'essaim (emplacements par siège, 60 Flux par minute, `Stat` de rendement du Flux), gisements provisoires (Matériaux avancés, Hélium-3), deux vaisseaux de test aux coûts provisoires, emplacements du Grand Faisceau, `SandboxAddSolar`.
- Fichiers : `src/Sim/World/SolarMapGenerator.cs`, `src/Sim/Content/GameContent.Age3Solar.cs` (nouveaux), `TheatreDefs.cs`, `src/Sim/World/TheatreLayout.cs` (`SiteKind.SwarmSegment`, `SiteKind.GreatBeam`), `Simulation.Petal.cs` (`SiteAllows`), `Simulation.Buildings.cs` (revenu en Flux), `src/Sim/Content/SystemDefs.cs` (`Stat` de rendement du Flux), `Simulation.Sandbox.cs`, `game/scripts/Ui/CommandGrid.cs` (ajouts localisés).
- Tests : carte symétrique à 2, 3, 4, 5 et 8 joueurs (mêmes gisements par secteur, même distance au Soleil et aux planètes, une rocheuse et une géante par écart) ; aucune planète ni lune hors du plateau ; un Essaim récolte et dépose à la Forge ; un vaisseau contourne le Soleil sans sortir du budget du chercheur de chemin ; un Segment hors d'un emplacement à soi est refusé ; un Segment produit 60 Flux par minute, la Forge 30 ; 20 Segments et le Grand Faisceau tiennent sur les emplacements de chaque joueur à 8 joueurs, avec un passage libre.
- Conflits : faibles ; seul lot de simulation de sa vague.

**Lot 5a. Le client voit la troisième carte** (attend la réponse d'Hugo au lot M pour le `SolarBoard`).
- `SolarBoard` de rendu, valeurs de caméra du système, mini-carte, troisième onglet, `--theatre solar` (bac à sable) ; testé contre la vraie carte du lot 3.
- Fichiers : `game/scripts/Render/SolarBoard.cs` (nouveau), `TheatreViews.cs`, `game/scripts/Ui/Minimap.cs`, `TheatreTabs.cs`, `Hud.Theatres.cs`, `MatchScene.Theatres.cs`, `SelfTest.Age3.cs` (nouveau, première partie).
- Tests : `--selftest` (bascule sur trois cartes, ordres sur chacune, aucun ordre mélangé), captures des trois cartes en deux résolutions.
- Conflits : moyens sur `Hud*.cs` et `SelfTest.cs`, ajouts localisés.

**Lot 7a. Les bots restent hors du système** (après le lot 1 seulement).
- Aucun module ne lit ni ne commande une entité du système.
- Fichiers : `src/Bots/Skirmish/*.cs`.
- Tests : `--series` à départ `orbite` avec `--max-age 2` identique à graine égale ; aucun ordre de bot vers une entité du théâtre `solar` dans une partie à trois cartes (bac à sable).

### Vague 3 : après les lots 3 et 7a

**Lot 4. Ouvrir le système, le tenir, le perdre, y revenir.**
- Section 3.2 en entier : `CompletePetal` selon `MaxAge`, `PetalDone` et ses lecteurs (bots, `Hud.Petal.cs`), Forge d'arrivée avec deux Essaims et un stock, Graine d'essaim et Navette de retour (deux cas de `Delivery`), `MaxSupportedAge` 3, `ClientMaxAge` découplé et fixé à 2, point de départ `systeme`, indice Kardashev (section 3.4), `StateDump`.
- Fichiers : `Simulation.Petal.cs`, `Simulation.Theatres.cs`, `Simulation.Planetary.cs` (indice), `src/Sim/MatchSetup.cs`, `src/Sim/Scenarios/ScenarioDef.cs`, `GameContent.Age3Solar.cs`, `src/Net/Diagnostics/StateDump.cs`, `src/Bots/Skirmish/PetalModule.cs`, `game/scripts/Ui/Hud.Petal.cs`, `MatchSetupPanel.cs` (`ClientMaxAge`), `CommandGrid.cs` (Graine, Navette).
- Tests de scénario :
  - le Pétale gagne avec `MaxAge` 2 et ouvre le système avec `MaxAge` 3, une seule fois ;
  - perdre la Forge garde la Terre et l'orbite ; perdre les trois ancres élimine ; un joueur jamais entré dans le système est éliminé par la perte de ses deux autres cartes ;
  - Graine et Navette rendent une ancre avec bouclier, la Graine avec deux Essaims et son stock ;
  - Forge seule, 0 stock, aucun Segment ni Essaim : le joueur paie une Navette en moins de 6 minutes ;
  - Forge seule, 0 Flux, 210 Matériaux avancés : le joueur produit un Essaim et pose un Segment ;
  - un joueur réduit au système avec un Segment paie sa Navette ;
  - l'indice vaut 1,86 avec un Segment ; `MaxAge` 4 refusé ;
  - `StateHashCoverageTests` sur une partie d'âge 3 ; `SolarNetTests` sans désynchronisation ; replay d'une partie avec ouverture et retours vérifié ; replays de référence d'âge 1 et 2 inchangés.
- Conflits : moyens sur `Simulation.cs` ; seul lot de simulation de sa vague.

### Vague 4 : après le lot 4, en trois temps

Un seul lot de simulation à la fois jusqu'à 6p ; puis 6b et 6c en parallèle sur des fichiers distincts, listés ci-dessous.
`Hash.cs` et `StateDump.cs` ne sont touchés que par 6a, 6p et 6c, jamais en même temps.
L'âge 3 reste caché dans le menu pendant toute la vague.

**Temps 4.1 : 6a, avec 5b et 8 en parallèle.**

**Lot 6a. L'économie du système** : Substrat de calcul, Station d'écopage, coûts définitifs des lots 3 et 4, affichage des coûts et du Flux dans le client.
Fichiers : `GameContent.Age3Economy.cs` (nouveau), `GameContent.Age3Solar.cs` (coûts), `game/scripts/Ui/StockStyle.cs`, `ResourceTips.cs`, `CommandGrid.cs` (Substrat, Station), `src/Bots/Skirmish/BotContext.cs` (budgets sur huit stocks).
Tests : le Substrat consomme du Flux et s'arrête sans ; la Station d'écopage reçoit l'Hélium-3.

**Lot 5b. Le client suit trois cartes** : barre du haut du système (Flux, Soleil capté du joueur), alertes nommées par carte, écran de fin à trois cartes, bulle du menu, guide « Prochaine étape » de l'âge 3, `SelfTest.Age3.cs` complété, F5 et F9 sur trois cartes.
Fichiers : `Hud.TopBar.cs`, `Hud.Age2Stocks.cs` (à renommer pour tous les stocks d'après l'âge 1), `Hud.Theatres.cs`, `EndScreen.cs`, `MatchStats.cs`, `ProgressionGuide.cs`, `MatchSetupPanel.cs` (bulle seulement), `Texts.cs`.
Ne touche aucun fichier de simulation ; part avant 6a puisque le Flux existe depuis le lot 1.

**Lot 8. Outils headless** : `--max-age 3`, `--scenario systeme`, tableau par carte à trois cartes dans `--series`, cas « trois cartes, 8 bots » dans `--perf` (`src/Headless/SkirmishTools.cs`, `PerfMode.cs`).

**Temps 4.2 : 6p seul côté simulation.**

**Lot 6p. Prix et statistiques** (après 6a ; décision 46 de l'âge 2 tranchée).
- `Simulation.UnitCost(p, def)` et `BuildingCost(p, def)` par clé ; paiement, remboursement, bots et interface passent par elles.
- Les `Stat` nouvelles de la section 3.3 ; « Quotas d'écopage » devient « vos Essaims épuisent les gisements d'Hélium-3 30 % moins vite ».
- Fichiers : `Simulation.Commands.cs`, `Simulation.Theatres.cs` (remboursement), `Simulation.Modifiers.cs`, `Simulation.Buildings.cs` (bonus de dégâts des bâtiments), `Simulation.Climate.cs` (épuisement), `src/Sim/Content/SystemDefs.cs`, `Simulation.Hash.cs` et `StateDump.cs` si un état est ajouté, `src/Bots/Skirmish/BotContext.cs`, l'affichage des prix du client.
- Tests : une réduction de 25 % se paie et se rembourse au même prix ; un bot et l'interface lisent le même prix que la simulation ; chaque `Stat` a son test ; les replays de référence d'âge 1 et 2 inchangés.

**Temps 4.3 : 6b et 6c en parallèle, 7b.**

**Lot 6b. La guerre dans le système** : Chantier stellaire, Corvette, Nuée (`ArmorClass.Drone`), Frégate, Voile photonique (vitesse près du Soleil), Remorqueur, Lance-faisceau (tir payé en Flux) ; retire les deux vaisseaux de test du lot 3.
Fichiers : `GameContent.Age3Fleet.cs` (nouveau), `GameContent.Age3Solar.cs` (retrait des vaisseaux de test seulement), `Simulation.Movement.cs` (vitesse près du centre), `Simulation.Buildings.cs` (tir payé), `Defs.cs` (`ArmorClass.Drone`), `CommandGrid.cs` et `Matchups.cs` (ajouts localisés).
Tests : chaque pointe du triangle gagne un combat à coût égal ; une Voile va plus vite à 50 cases du Soleil qu'à 80 ; un Lance-faisceau sans Flux ne tire pas ; un Remorqueur abat une Forge plus vite qu'une Frégate ; une Voile rase un Segment plus vite qu'une Corvette.

**Lot 6c. Améliorations, merveille, génies, et leur interface** : les améliorations de chaque bâtiment (ombre du Rideau), le Grand Faisceau (`Simulation.GreatBeam.cs`, victoire avec `MaxAge` 3, deux voies de prix, alerte au chantier, décompte selon les décisions d'Hugo), les effets d'âge 3 des génies, `Hud.GreatBeam.cs`.
Fichiers : `GameContent.Age3Techs.cs` (nouveau), `Simulation.GreatBeam.cs` (nouveau), `Simulation.Systems.cs` (une ligne dans `UpdateSystems`), `Simulation.Modifiers.cs`, `Simulation.Hash.cs`, `StateDump.cs`, `game/scripts/Ui/Hud.GreatBeam.cs` (nouveau), `CommandGrid.cs` (ajout localisé), `src/Sim/Content/RealWorldNames.cs` seulement si Hugo choisit des génies propres à l'âge 3.
Aucun de ces fichiers n'est touché par 6b, sauf les ajouts localisés de `CommandGrid.cs` et la ligne d'enregistrement de `GameContent.cs`.
Tests : amélioration vertueuse et prédatrice exclusives ; le Rideau baisse le Flux des Segments des autres joueurs et pas le sien ; le Grand Faisceau exige 20 Segments, gagne au bout du décompte, s'annule s'il est détruit, et respecte la règle de décompte retenue par Hugo ; voie de l'Arche moins chère ; séries dans les deux ordres de nations.

**Lot 7b. Les bots dans le système** : `SolarModule.cs`, `SolarModule.Fleet.cs`, `GreatBeamModule.cs`, retours, `EnemyOnlyInOrbit`, regroupement de la chaîne Nanofabrique et de `FleetValue` (section 7).
Démarre en 4.3 par l'économie (Segments, Essaims, Substrat), branche la flotte quand 6b est fusionné et le Grand Faisceau quand 6c l'est.
Tests d'invariants courts, au départ `systeme` : le bot pose un Segment en moins de 3 minutes ; aucun ordre ne vise une entité d'une autre carte que celle de l'unité ; réduit au système, il produit une Navette ; il ne pose pas le Grand Faisceau sans 20 Segments.
Les résultats de partie (qui gagne, en combien de temps) ne sont pas des tests unitaires : ils se mesurent en headless au lot 10, parce qu'à l'âge 2 ces tests passaient au rouge à chaque changement d'économie.

### Vague 5 : après les lots 5b, 6 et 7b

**Lot 10. Finitions de l'âge 3** :
- `ClientMaxAge` remis à `MaxSupportedAge` : l'âge 3 devient choisissable dans le menu ;
- anneau de 3 à 8 joueurs vérifié en partie (alliés voisins, équité des secteurs et des planètes mesurée par `--fairness`) ;
- guide « Comment jouer » (onglet Âge 3, « Qui bat qui », « Comment gagner », lexique, `--guidecheck`) ;
- `SelfTest.Age3Finish.cs` (victoire par le Grand Faisceau) ;
- parties à 3, 4 et 2v2 mesurées : part des fins par merveille, et, pour chaque fin par merveille, si le poseur menait déjà nettement au début du chantier (cartes tenues, valeur de l'armée, Segments) ; si oui, la merveille n'est pas le problème ;
- mesure de l'ombre du Rideau sur l'économie des autres ;
- replay de référence d'âge 3 au départ `systeme`.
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
| 3 Carte du système | 1, choix d'Hugo sur captures | 5a, 7a |
| 5a Le client voit la troisième carte | 1, choix d'Hugo sur captures (3 pour finir) | 3, 7a |
| 7a Bots hors du système | 1 | 3, 5a |
| 4 Ouvrir, tenir, perdre, revenir | 3, 7a | 5a |
| 6a Économie | 4 | 5b, 8 |
| 5b Le client suit trois cartes | 4, 5a | 6a, 6p, 6b, 6c, 7b, 8 |
| 8 Outils headless | 4 | 5b, 6a, 6p, 6b, 6c, 7b |
| 6p Prix et statistiques | 6a, décision 46 | 5b, 8 |
| 6b Guerre | 6p | 6c, 7b, 5b, 8 |
| 6c Améliorations, merveille, génies | 6p, décisions 47 et 52 et questions 3, 4, 5 du design | 6b, 7b, 5b, 8 |
| 7b Bots dans le système | 6p (6b pour la flotte, 6c pour la merveille) | 6b, 6c, 5b, 8 |
| 10 Finitions | 5b, 6b, 6c, 7b, 8 | - |
| 11 Critique | 10 | - |

### Fichiers partagés, conflits probables

- `src/Sim/Content/GameContent.cs` (une ligne d'enregistrement par lot de contenu), `Defs.cs` (lots 1 et 6b), `Simulation.Hash.cs` et `StateDump.cs` (lots 1, 4, 6a, 6p, 6c, jamais deux en même temps) : ajouts localisés.
- `CommandGrid.cs` (lots 3, 4, 6a, 6b, 6c), `ModelRegistry`, `Hud*.cs`, `SelfTest.cs`, `GuideBook.cs`, `Texts.cs` : comme à l'âge 2, partiels et ajouts localisés.
- `art/lib/kit.py`, `art/lib/palette.py` : lot 9 seul.
- L'agent `unites-sol` touche le contenu terrestre, `CommandGrid.cs` et le guide : le fusionner avant la vague 1.

## 10. Ce qui bloque le démarrage

- **Rien ne bloque les lots 0 + 1 et M**, sauf l'âge 2 déclaré fini (section 1).
- **Le choix d'Hugo sur les captures du lot M bloque les lots 3 et 5a**, donc toute la suite, et les modèles (9).
- **À trancher avant le lot 6p** : décision 46 de l'âge 2 (`Simulation.UnitCost`).
- **À trancher avant le lot 6c** : règles du décompte du Grand Faisceau et Pétale à plusieurs (décision 52 de l'âge 2, design question 3), génies d'âge 3 (question 4), ombre du Rideau de lumière (question 5).
- **Ne bloque aucun lot** : gouverneur pour trois cartes, portée de commandement en V2, mise à jour du GDD (question 8), joueur réduit à une Forge sans ressources (question 9), durée d'une partie complète (question 10).
