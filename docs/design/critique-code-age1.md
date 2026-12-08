# Critique du code avant l'âge 2

Revue du 8 décembre 2026, après la fusion des dix agents de la nuit (base `e5bb9a2`, puis `main` à `40a2a81` fusionné).
Périmètre : ce que les fusions et le travail en parallèle ont laissé dans le code, la simulation, le réseau et le brouillard ; les règles du jeu et l'interface ont leurs propres critiques.
Règle suivie (décision d'Hugo) : corriger quand c'est sûr et ciblé, sinon remonter le point ; pas de grand refactor avant le lot 1 de l'âge 2 (`plan-technique-age2.md`).

## En bref

- L'empreinte d'état (`ComputeHash`) ne couvrait qu'une partie de l'état : une désynchronisation sur ces champs serait passée inaperçue. Elle couvre maintenant tout, et un test par réflexion casse dès qu'un champ ajouté est oublié ; il a déjà attrapé les champs ajoutés par la fusion des ouvriers.
- Un joueur distant pouvait geler toutes les machines avec un seul message : un ordre qui nomme 60 000 fois la même unité déclenche 60 000 recherches de chemin partout. Corrigé par la déduplication des unités et un budget d'ordres par joueur et par tick.
- L'état de la simulation était modifiable de l'extérieur (listes publiques, `Map.SetTerrain` public) : il est en lecture seule hors de `Step`, vérifié par un test.
- Le garde-fou de déterminisme ne voyait ni les `Dictionary` itérés, ni les états statiques mutables, ni la culture de la machine : élargi.
- Les deux tests les plus lents (60 s et 56 s) sont allégés et peuvent tourner en parallèle.
- Brouillard : deux fuites corrigées (lignes d'ordre vers la vraie position d'une cible cachée, brouillard figé à vitesse x2) ; la fuite de la ruine mémorisée est corrigée par critique-interface, dont la version est gardée.
- Point le plus important pour l'âge 2 : la simulation coûte 1,2 ms par tick dans une partie à 4 bots Difficile, pas 0,056 ms comme le plan l'écrit ; la moitié part dans une recherche d'ennemi qui parcourt toutes les entités.

## 1. Empreinte d'état (`ComputeHash`)

Constat : `ComputeHash` (`Simulation.cs` et `HashSystems` dans `Simulation.Systems.cs`) oubliait une vingtaine de champs qui changent le déroulement de la partie.
Côté entité : `TargetPos`, `IsComplete`, `CarryKind`, `AttackCooldown`, le chemin et ses compteurs, le contenu des files de production et de recherche (seul leur nombre était pris), `RallyPoint`, `Facing`, `LastAttackTick`, `TileX`/`TileY`.
Côté joueur : `GeniusHostedTick` (il règle l'effet du génie dans le temps), `GeniusReadyAnnounced`, `PlanetarySpaceportId`, les statistiques.
Côté partie : `IsOver`, `WinningTeam`, `Victory`, les ticks de franchissement des paliers climatiques.
Exemple de conséquence : deux machines dont un bâtiment est terminé sur l'une et pas sur l'autre avaient la même empreinte jusqu'à ce que l'écart se propage ailleurs, parfois des minutes plus tard, ce qui rend la cause introuvable.

Correction :
- `src/Sim/Simulation.Hash.cs` regroupe toute l'empreinte (une fonction pour la partie, une par joueur, une par entité) ; `HashSystems` est supprimé. Le lot 1 de l'âge 2 n'a plus qu'un fichier à toucher pour y ajouter le théâtre.
- `src/Sim.Tests/StateHashCoverageTests.cs` change par réflexion chaque champ de `Simulation`, `PlayerState` et `Entity`, un à un, et exige que l'empreinte change. Pour une liste, il change le contenu, pas seulement le nombre d'éléments.
- Les champs qui n'ont pas à y être sont listés avec leur raison : constantes du `MatchSetup`, valeurs recalculées au début de chaque `Step` (population, énergie, modificateurs), tampons de travail.
- Vérifié en retirant deux lignes de l'empreinte : le test nomme les deux champs.
- Il a servi tout de suite : la fusion de `main` a apporté `Entity.DropSpot` et trois tampons de `Simulation.WorkSpots.cs`, signalés par le test et traités.
- `StateDump` (le texte qu'on compare après une désynchronisation) affiche aussi les nouveaux champs, sinon il aurait montré deux états identiques pour deux empreintes différentes.

Effet de bord à connaître : les empreintes changent, donc une sauvegarde F5 faite avant cette fusion ne peut plus être reprise. Le format des replays passe de 4 à 5 pour qu'elle soit refusée dès la lecture (« Sauvegarde abîmée ou d'un format inconnu ») plutôt qu'après un rejeu complet avec un message qui ferait croire à une désynchronisation.
Le replay de référence du lot 0 doit être enregistré après cette fusion.

## 2. Sécurité des fichiers et des messages lus

Ce qui était déjà solide (vérifié en lisant le code) : trames TCP bornées à 4 Mo, longueurs de chaînes et de blocs vérifiées contre ce que le flux contient (`MessageCodec.ReadBlob`, `ReadText`), `MatchSetup.Validate` appelé à la lecture, nombre de points de contrôle et de trames bornés dans `Replay.Read`, toute erreur de lecture d'une sauvegarde traduite en message français, l'hôte ne relaie que les ordres d'un siège pour ses propres joueurs (`InputBuffer.Take` filtre `Command.Player`), entrées au plus 256 ticks en avance, pongs falsifiés ignorés.

Faille corrigée : coût illimité d'un ordre hostile.
- `OwnUnits` (`Simulation.Commands.cs`) parcourait les identifiants tels quels ; seul l'ordre de déplacement dédoublonnait (`DistinctOwnUnits`, dans `Simulation.Formation.cs`).
- Un `Interact` ou un `Build` qui nomme 65 535 fois la même unité lançait autant de choix de place et de recherches de chemin (jusqu'à 8 000 cases chacune) sur toutes les machines : plusieurs secondes à plusieurs minutes de gel, provoquées par un seul message de 260 Ko.
- Même effet avec des milliers d'ordres d'une unité dans le même tick, que la déduplication seule n'arrête pas.
- Correction : une seule fonction `OwnUnits`, qui dédoublonne et trie par identifiant, et `Simulation.CommandBudgetPerTick = 300` : un ordre coûte 1 plus le nombre d'unités nommées, et ce qui dépasse le budget d'un joueur dans un tick est ignoré, de la même façon sur toutes les machines. `Resign` n'est jamais coupé.
- Marge mesurée : un bot Difficile culmine entre 134 et 146 points par tick (trois parties complètes), un bot Facile à 60 ; un humain qui envoie toute son armée (population plafonnée à 120) consomme 121 points. Le budget vaut donc environ deux fois le pic légitime.
- Tests : `HostileCommandTests` (une inondation est coupée au budget sans toucher le budget de l'autre joueur ; elle ne coûte pas plus d'une recherche de chemin par point de budget ; une unité nommée 150 fois n'est mise en file qu'une fois). `FormationTests.Repeated_ids_count_once` mesurait un temps d'horloge (instable sous charge) avec 30 000 copies, désormais coupées par le budget : il vérifie le dédoublonnage dans le budget, sans chronomètre.
- Changement de comportement assumé : les unités d'un ordre sont traitées par identifiant croissant et non dans l'ordre de la sélection. Les deux sont déterministes ; aucun test ne dépendait de l'ancien ordre.

Points ouverts, non corrigés (faible gravité) :
- Une sauvegarde ou un replay peut annoncer jusqu'à 24 h de partie (`Replay.MaxTicks`) : charger un tel fichier rejoue tout, soit environ 45 s de gel avec les bots à la vitesse mesurée (3 696 ticks en 102 ms). Un plafond plus serré ou une barre de progression suffirait.
- La file d'événements d'une connexion (`FramedConnection`) n'est pas bornée : un pair qui envoie des trames de 4 Mo plus vite que le jeu ne les lit fait grossir la mémoire. Le jeu vide la file à chaque image, donc il faut un débit réseau énorme.
- Le nom d'un joueur (`HelloMessage.Name`) et les chaînes renvoyées dans un refus ne sont pas limités en longueur (jusqu'à 4 Mo) ; à couper à 32 caractères quand le lobby aura une interface.
- `SaveOptions.ToOptions` accepte une vitesse infinie (« Infinity ») : sans danger car `MatchDriver.MaxTicksPerFrame` plafonne, mais à borner par propreté.
- Faille de règle à transmettre à critique-gameplay : `CancelResearch` rembourse le prix au tarif du moment (`TechCost` avec les modificateurs actuels) alors qu'il a été payé au tarif de la mise en file ; si un modificateur de coût change entre les deux, annuler rapporte plus que payé.

## 3. Déterminisme

État constaté : pas de violation dans `src/Sim` (lecture des tris, des comparateurs, des collections, des conversions).
Les tris de `Simulation.Formation.cs` et `Simulation.Scenario.cs` départagent les égalités par identifiant ou par coordonnées : ordre total, donc sûr malgré un tri instable.

Garde-fou élargi (`DeterminismTests.Simulation_source_has_no_nondeterministic_constructs`) :
- `Dictionary<`, `.Keys`, `.Values`, `ToHashSet`, `ToDictionary` sont refusés ; les trois dictionnaires de recherche existants (`_byId`, `_byKey` du contenu, `_gatherers` des ouvriers) sont autorisés nommément. Avant, seul `foreach` sur `_byId` était vu.
- Threads : `Task`, `async`, `Thread`, `lock`.
- `GetHashCode()` (aléatoire par processus pour les chaînes), hors des surcharges de `Fix` et `FixVec2`.
- Culture et environnement de la machine : `ToLower`, `ToUpper`, `string.Compare`, `CurrentCulture`, `Environment.`.
- Champs `static` non `readonly` : un état partagé entre deux parties du même processus.

État de la simulation en lecture seule hors de `Step` :
- `Simulation.Events`, `Entity.OrderQueue`, `ProductionQueue` et `ResearchQueue` étaient des `List` publiques, et `Map.SetTerrain` était public : un client ou un bot qui y écrivait désynchronisait sa machine sans erreur.
- Ils sont exposés en `IReadOnlyList` (les listes internes s'appellent `_events`, `PendingOrders`, `ProductionItems`, `ResearchItems`) et `SetTerrain` est `internal`.
- Test `State_is_read_only_outside_the_simulation` : aucun setter public, aucune collection modifiable, aucun champ public, aucune méthode `Set*` publique sur `Simulation`, `Entity`, `PlayerState` et `Map`.

Ce que le garde-fou ne peut pas voir, à surveiller en revue : un comparateur de tri qui ne départage pas tout, un calcul qui déborde un `long` dans `Fix` (le débordement est le même partout, mais donne des résultats absurdes), un `float` qui entrerait par un ordre (seul `SimBridge.ToFix` convertit, une fois, sur la machine qui émet l'ordre).

## 4. Brouillard de guerre côté client

Audit complet du client par un sous-agent ; ce qui est bien filtré : visuels des unités, barres de vie, sons (y compris les tirs et explosions cachés), sélection au cadre, survol, mini-carte des unités, panneaux du joueur, statistiques réservées à l'écran de fin.

Corrigé ici :
- Lignes d'ordre (`WorldOverlay.cs`) : une unité à nous qui attaque une cible passée dans le brouillard traçait sa ligne et son drapeau jusqu'à la vraie position de la cible, donc la suivait à travers le brouillard. Elles vont maintenant à la dernière position vue (`SeenPosition`).
- Brouillard figé (`FogOfWar.cs`) : il n'était recalculé que sur les ticks pairs ; à vitesse x2, une image qui tombe toujours sur un tick impair ne le recalculait jamais, et les cases restaient visibles après le départ de nos unités. Il est recalculé dès que deux ticks ont passé.

Corrigé par critique-interface (sa version est celle de `main`, la mienne est retirée, décision du coordinateur) :
- Un bâtiment ennemi mémorisé détruit hors de vue disparaissait aussitôt, avec son explosion : il reste en ruine sur la carte et la mini-carte jusqu'à ce qu'on revoie sa case.
- Un bâtiment ennemi sélectionné hors de vue montrait ses points de vie et son avancement réels : il quitte la sélection dès qu'il sort de la vue.

Restent, faible gravité :
- Un tir dont le tireur est caché trace son rayon depuis la dernière position vue du tireur (`WorldView.HandleEvents`), ce qui signale un tireur à peu près là ; ne dessiner que l'impact.
- Une tourelle ennemie visible vise une cible cachée à sa vraie position (`EntityVisual.cs`, seulement en partie à plus de deux camps).
- `Hud.Systems.cs` : l'annulation du Projet planétaire d'un allié est annoncée comme « adverse » (texte faux, pas une fuite).

Décision à remonter à Hugo : la jauge de climat (`ClimateGauge.cs`) montre la part de réchauffement de chaque pays, alors que le GDD dit « chaque joueur voit sa part ». À deux joueurs, cela ne révèle rien (le total moins sa propre part donne celle de l'autre) ; à trois ou plus, cela révèle l'industrie fossile de chaque adversaire. Le texte « celui qui pollue garde seul le gain ; tout le monde paie la facture » suggère que la transparence est voulue : soit on garde et on corrige le GDD, soit on n'affiche que soi et ses alliés.

## 5. Tests lents et autotest

Mesures, machine partagée avec une dizaine d'agents (charge moyenne entre 21 et 28 pendant les mesures « après ») : les durées d'horloge sont bruitées, les gains se lisent mieux en temps de calcul.

| Mesure | Avant | Après |
| --- | --- | --- |
| `dotnet test Kardashev.slnx`, durée totale | 66 s (Sim 64 s, Net 4 s), 201 tests | 30 s (Sim 28 s, Net 5 s), 224 tests, charge 12 ; 62 s sous charge 22 |
| Test le plus long | `Bots_skip_a_disabled_planetary_victory` 61 s | idem, 32 s à 58 s selon la charge |
| Deuxième | `Four_bots_in_teams_...` 56 s | 38 s à 51 s selon la charge |
| `--selftest` 1600 x 900 | 45,4 s, 18,0 s de calcul, 123/123 | 46,2 s, 17,0 s de calcul, 127/127 |
| `--selftest` 1280 x 720 | 45,1 s, 17,3 s de calcul, 123/123 | 46,5 s, 14,8 s de calcul, 127/127 |

Corrections :
- `Four_bots_in_teams_are_deterministic_and_spare_their_allies` jouait trois parties de 12 minutes (deux avec les bots, une rejouée) : la deuxième partie avec les bots ne vérifiait que le déterminisme des bots eux-mêmes, déjà couvert par `SkirmishBotTests.Same_seed_gives_the_same_match`. Elle est retirée ; le rejeu du journal d'ordres, qui prouve le déterminisme de la simulation à 4 joueurs, reste. Un tiers du calcul en moins.
- `Bots_skip_a_disabled_planetary_victory` s'arrête dès le premier Centre spatial dans la partie où la victoire est active (vers la minute 12 au lieu de 16).
- Ce test est déplacé dans sa propre classe (`PlanetaryBotTests.cs`) : xUnit exécute à la suite les tests d'une même classe, et les deux plus longs étaient ensemble, ce qui faisait de `MultiplayerTests` le chemin critique de toute la suite.

Où passe le temps du selftest (mesuré en horodatant chaque ligne) : 45 s d'horloge pour 18 s de calcul, donc surtout de l'attente de temps de jeu. Les plus gros paliers : victoire planétaire 6 s, Ferme construite pour les améliorations 5 s, comptes à rebours 3 s, jauges de génie 3 s, effet d'Irrigation 3 s, puis une vingtaine d'attentes d'une seconde. Pistes, dans `SelfTest*.cs` (fichiers partagés, pas touchés ici) : passer la partie en vitesse x8 pendant les attentes de chantier et de projet, et remplacer les attentes fixes de 0,9 s par une attente de la condition.

## 6. Code dupliqué, code mort, options de ligne de commande

Inventaire par un sous-agent (comptage des références dans tous les `.cs`), à traiter au fil de l'eau plutôt qu'en un grand nettoyage avant l'âge 2.

Supprimé ici (aucune référence) : `Simulation.SandboxSetResources`, `Map.TerrainSpan`, `StateDump.FirstDifference`, et la mention d'une méthode `TakeEvents` inexistante dans `MatchDriver`.

Doublons notables, à fusionner quand on touche ces fichiers :
- Formatage du temps : quatre `Clock` qui ne donnent pas le même texte (`SystemsInfo.cs`, `QuickSave.cs`, `StatChart.cs`, `MatchRunner.cs`), plus deux versions écrites en ligne (`Hud.cs`, `EndScreen.cs`). À rassembler dans `Texts`.
- Noms des nations en trois exemplaires (`Texts.Nation`, `MatchSetupPanel.Nations`, `RealWorldNames`), alors que `NationDef.Name` existe dans le contenu ; le mode console utilise par défaut « india » et « eu », qui n'ont pas de `NationDef`.
- « Mon équipe a gagné ? » écrit trois fois (`EndScreen`, `MatchAudio`, `TeamCheck`), « le QG du joueur » sept fois alors que `PlayerState.Home` existe, « l'entité la plus proche » quatre fois dans les bots.
- Fabriques d'interface en double : `Section` et `Wrapped` (`ClimateGauge`, `GovernmentPanel`), `Row` (`SettingsPanel`, `MatchSetupPanel`), le style du bouton principal copié entre `MainMenu` et `MatchSetupPanel`.
- Texte de coût : `SystemsInfo.Missing` recopie `Texts.CostText` ; la ligne « Coût : … Durée : … » est identique dans `Hud.Systems.cs` et `Hud.Upgrades.cs`.

Code mort probable, laissé car hors de mon périmètre ou utile bientôt : couleurs inutilisées de `Palette.cs` et aides de `ModelKit.cs` (domaine de la direction artistique), branches réseau du client inatteignables tant que `MatchScene` crée toujours un `LocalCommandChannel` (elles serviront au multijoueur en ligne).

Options de ligne de commande :
- `--teams ffa` fait planter le client (`Main.cs:155`, `int.Parse("ffa")` sans garde), alors que le mode console l'accepte ; toute valeur mal écrite fait de même. Fichier partagé du menu : à corriger par son propriétaire, avec un repli sur 1v1 et un avertissement comme pour `--level`.
- `--size 128` est ignoré en silence par le client ; `--size small` fait planter trois modes de la console. Les deux outils n'acceptent pas les mêmes formes.
- La console ignore `--scenario` dans `--teams`, `--players` et `--perf`, et `--level` hors de `--save-bench`.
- `--fight` veut dire « cadrer un combat » dans le client et « banc de combat » dans la console.
- Non documentées dans `CLAUDE.md` : `--reveal`, `--rich`, `--size`, `--frames`, `--zoom`, `--foe-resigns-at`, `--proto` et ses options côté client ; `--host`, `--join`, `--replay`, `--diff`, `--record`, `--nations`, `--quiet` côté console ; les variables `KD_NOFOG` et `KD_DUMP`.

Conventions incohérentes : trois noms pour la même idée (`BotProfile.Predator`, `EthicsTag.Predatory`, `EthicsLean.Predatory`), « Stance » et « Profile » pour le même réglage des bots, quatre façons d'obtenir le joueur local dans le client, deux endroits où « pas à moi » est traité comme « ennemi » au lieu d'appeler `AreEnemies` (`Hud.cs:781`, `MatchAudio.cs:145`, faux en partie par équipes). Aucun tiret long ni texte anglais affiché au joueur.

## 7. Ce qui aidera ou gênera le chantier de l'âge 2

Aidera :
- L'empreinte est dans un seul fichier et le test de couverture rend mécanique la règle du plan (« un état ajouté qui n'est pas dans l'empreinte empêche le lot d'être fini ») : `Entity.Theatre` ou un tableau par théâtre oublié fera échouer le test.
- L'état en lecture seule et le test associé empêchent le client multi-vues (lot 5a) d'écrire dans la simulation par erreur.
- Le budget d'ordres est national et ne dépend pas de la carte : rien à changer pour les théâtres.

Gênera, à traiter dans le lot 1 ou le lot 8 :
- Coût de la simulation (mesuré par instrumentation temporaire de `Step`, retirée) : 1,2 ms par tick pour 4 bots Difficile pendant 12 minutes, 0,87 ms pour 2 bots Difficile dans le scénario militaire, contre 0,056 ms cité par le plan pour une partie d'âge 1 légère. 73 % du temps est dans la mise à jour des unités, dont la moitié dans `UpdateIdle`, qui appelle `FindNearestEnemy` (un parcours de toutes les entités, gisements compris) toutes les 8 ticks pour chaque soldat inactif ; un tiers dans la récolte. Les recherches de chemin coûtent peu (21 000 recherches, 230 000 cases sur 12 minutes). Avec deux théâtres et plus d'unités, c'est le premier poste à indexer : l'index spatial reconstruit à chaque tick (`BuildSpatialIndex`) ne contient que les unités, il faudrait y ajouter les bâtiments ou un index par joueur.
- Les tests de bots de 12 à 16 minutes de jeu sont les plus lents de la suite et le lot 1 doit tous les garder verts : avec une simulation plus coûteuse, la suite dépassera vite deux minutes. Prévoir de les regrouper derrière un filtre (trait xUnit `Slow`) lancé à la fusion plutôt qu'à chaque essai.
- `Simulation.WorkSpots.cs`, arrivé avec la fusion des ouvriers, ajoute des recherches de places qui parcourent toutes les entités (`CollectHeldSpots`) : elles entrent dans la liste fermée des recherches à filtrer par théâtre (section 3.4 du plan), qui ne les cite pas encore.
- `CLAUDE.md` et les options de ligne de commande divergent déjà ; le lot 2 en ajoute (`--max-age`, `--theatre`) : un seul analyseur d'options partagé par le client et la console éviterait deux comportements différents pour la même option.

## Vérifications

- `dotnet build Kardashev.slnx` et `game/Game.csproj` : 0 avertissement, 0 erreur.
- `dotnet test Kardashev.slnx` : Sim 188 réussis, 1 ignoré (trace manuelle) ; Net 34 réussis.
- `--selftest` : 127/127 en 1600 x 900 et en 1280 x 720 (dont le test de la ruine de critique-interface) ; captures des files d'ordres et de la base regardées.
- Revue adverse par un sous-agent : `_sessions/2026-12-07-rts-futuriste-mvp/revue-critique-code.md`, constats et suites ci-dessous.

## Revue adverse

Rapport complet : `_sessions/2026-12-07-rts-futuriste-mvp/revue-critique-code.md`.

Corrigé :
- Grave : avec un budget de 1 000, un pair hostile envoyait encore 499 déplacements d'une unité par tick, soit 99,5 ms de calcul par tick mesurées sur une carte de 96 cases, pour 50 ms disponibles : toutes les machines tournaient à mi-vitesse. Budget ramené à 300 (deux fois le pic légitime), et un test vérifie qu'une inondation ne coûte pas plus d'une recherche de chemin par point de budget. Résidu : environ 30 ms par tick dans le pire cas, ralentissement borné. Aller plus loin demande de limiter chaque unité à un ordre par tick.
- Le garde-fou de déterminisme ne voyait plus un `foreach` sur les dictionnaires autorisés : motif rétabli pour les trois.
- Les exemptions « recalculé à chaque étape » sont expliquées : les ordres lisent la valeur de l'étape précédente, elle-même dérivée de l'état haché, donc un écart y est vu un tick plus tard.
- Format des replays monté à 5 (voir section 1).
- `WorldOverlay.SeenPosition` retombait sur la vraie position d'une cible jamais vue : aucune ligne n'est tracée vers une unité cachée.

Écarté :
- « `ApplyDelete` compte deux fois une unité nommée deux fois » : faux, `Get` renvoie `null` pour une entité déjà à zéro point de vie, la deuxième copie est ignorée.

Laissé, faible gravité :
- Le test de couverture ne change que `TargetPos` dans un `QueuedOrder` : un champ ajouté plus tard à ce type et oublié passerait.
- Le test de lecture seule ne vise que les méthodes publiques `Set*`, et `GameContent` expose encore des tableaux modifiables (antérieur à cette branche).
- Un pair hostile peut envoyer jusqu'à 16 Mo d'ordres par tick, décodés, relayés par l'hôte et enregistrés dans le replay avant que le budget ne coupe : à borner dans `InputBuffer` (lot réseau).
- Le test à quatre bots ne vérifie plus que les bots en équipes sont eux-mêmes déterministes ; le test cité pour cela joue à deux, sans équipes.
