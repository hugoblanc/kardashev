# Plan technique : le bras galactique (âge 4)

Plan du 10 décembre 2026, aucune ligne de code écrite.
Il traduit `design-age4-galactique.md` en lots confiables à des agents dans leurs worktrees, sur le modèle de `plan-technique-age3.md`.
Il s'appuie sur la lecture du code de `main` à `6bb43d0` (lots E1, E2, E3 fusionnés), sans compilation ni test : Hugo jouait une partie réseau sur la machine.
Les numéros de ligne cités sont ceux de `6bb43d0` ; chaque lot les revérifie.

## Corrections après revue

Version 2 du même jour, après la revue adverse `_sessions/2026-12-07-rts-futuriste-mvp/revue-conception-age4.md` (2 bloquants, 12 importants, 16 mineurs).

- **B1, lot 0 sans effet sur la mesure** : « tous arrivés » devient « 8 minutes après l'arrivée du dernier adversaire vivant » (délai de grâce), soupape de 10 minutes gardée ; la cible se mesure seulement sur les parties où tous sont arrivés ; l'étape 0 du lot recompte d'abord, sur les sorties existantes, les parties que la règle aurait changées.
- **B2, Type III rempli avant l'arrivée de l'autre** : zone de départ galactique (foyer, deux étoiles proches, ruine) protégée par `InOtherStartZone`, ruine réservée, test du premier arrivé seul 10 minutes.
- **I1** : le Siphon devient un ordre par étoile tenue, réserve de 15 minutes, gisement de 500, Cohésion -1 par étoile ; la voie prédatrice du Collecteur devient « Coques nues ».
- **I2** : deux Condenseurs au plus, étude d'une ruine limitée à 15 minutes, tableau d'offre et de demande de Matière exotique (design, section 3.2).
- **I3** : la dissimulation dans les nébuleuses passe en V2 ; seul le ralentissement reste.
- **I4** : le Cerveau en couches tient son étoile et se suspend quand elle est disputée.
- **I5** : décompte du Type III remis à zéro sous le seuil, étoiles d'équipe comptées une fois, équipes du départ, compteur d'attente jamais remis à zéro.
- **I6** : `MaxSupportedAge` passe à 4 au lot 1, `ClientMaxAge` découplé au même lot.
- **I7** : le gouverneur est un module neuf et court (ouvriers inactifs, logement, réparation), unités inactives seulement, budget par minute, brouillard du joueur.
- **I8** : un choix de Portails par ordre depuis le centre du groupe, pour tous les ordres lointains ; fichiers complétés ; « Portails ouverts » en V2 ; cible de coût réaliste.
- **I9** : l'acquisition de cible qui parcourt toutes les cartes est nommée comme point chaud, avec son correctif (section 8).
- **I10** : cible de reprise en moins de 60 secondes au lot 8.
- **I11** : 6c coupé en 6c (victoires et interface, après 6a) et 6e (améliorations, Siphon, génies) ; le lot G part après le lot 1 et ne déplace plus `MapStocks`.
- **I12** : barre « Étoiles tenues : n / seuil » seule, indice dans l'infobulle, pas d'année galactique.
- **Mineurs** : noms et chemins corrigés (M1, M2), ravitaillements dans la liste du lot 1 (M3), compte des lots (M4), mesure à plusieurs joueurs ajoutée au lot 0 (M5), Pétale explicitement hors de la règle (M6), phrase de l'indice (M7), « Visée stellaire » (M8), écart avec l'arbitrage 14 dit dans la question 4 (M9), arrondi du seuil (M10), minute minimale de Facile (M11), ordre des lots 9, 5b, 7a (M12), ruine en gisement neutre (M13), sauvegardes d'Hugo illisibles après le lot 1 (M14), PV du Collecteur à surveiller (M15), limite du lien avec la Terre dans la question 1 (M16).

## En bref

- **Lot 0 d'abord, pour l'âge 3** : le décompte du Grand Faisceau ne court que 8 minutes après l'arrivée du dernier adversaire vivant dans le système, ou après 10 minutes d'attente si l'un d'eux n'arrive jamais.
  Il s'attaque au constat du lot E2 (le premier arrivé au système gagne 11 parties sur 11) et écrit la règle sous une forme que les deux victoires de l'âge 4 reprendront telle quelle.
- **On ne réécrit pas le socle des théâtres** : l'âge 3 l'a généralisé à N cartes (`TheatreDef.Generator`, `AddTheatreFor`, `OpenTheatre`, table des retours, `EnteredTheatres` en masque de bits, `HoldsEveryOpenedMap`, `CatchUpPerMinute`).
  Il reste des endroits écrits pour trois cartes, qu'un lot 1 généralise sans rien changer au jeu (section 2).
- **Le bras galactique est un quatrième théâtre** (`galaxy`, index 3), créé par `Simulation.Create` quand `MatchSetup.MaxAge` vaut 4, avec son générateur tiré de la graine, comme l'orbite et le système depuis le lot E1.
- **Le Grand Faisceau achevé ouvre la galaxie** quand `MaxAge` vaut 4, exactement comme le Pétale ouvre le système ; il gagne toujours quand `MaxAge` vaut 3.
- **Une seule ressource nouvelle**, `ResourceKind.ExoticMatter = 8`, ajoutée au lot 1 comme le Flux l'avait été.
- **Formats inchangés** : `MaxAge` est déjà un octet du réseau, des replays et des sauvegardes ; le nouveau contenu change l'empreinte de contenu, qui refuse déjà un pair, un replay ou une sauvegarde d'une autre version (`src/Net/Lobby/HostLobby.cs`) ; pas de montée de `ProtocolVersion`.
- **L'âge 4 reste caché dans le menu** (`ClientMaxAge` à 3) jusqu'au lot 10 : Hugo joue `main` et ses amis aussi.
- **Le gouverneur de carte (lot G)** ne dépend pas du contenu de l'âge 4 et sert dès l'âge 3 : il part après le lot 1, dès que Hugo a répondu à la question 3 du design.
- Dix-neuf lots en sept vagues (section 9) ; un seul lot de simulation à la fois touche les fichiers `Simulation*.cs` partagés, sauf quand les fichiers sont listés et distincts.

## 1. Prérequis avant le premier lot

- **Le lot « tests sans focus » fusionné** (en cours au 10/12, `CONTEXT.md`) : il change la façon de lancer le selftest, que tous les lots utilisent.
- **Les réponses d'Hugo aux questions du design** :
  - question 5 (règle d'attente, délai de grâce et soupape) bloque le lot 0 ; sans réponse, la recommandation s'applique (8 et 10 minutes), réversible par deux constantes ;
  - question 1 (une seule ressource nouvelle) bloque le lot 1 ;
  - question 3 (gouverneur) bloque le lot G ;
  - questions 2 et 4 (victoires, Portails automatiques) bloquent les lots 6c et 6d, pas les vagues 1 à 4.
- **La partie de test d'Hugo sur `main` 6bb43d0** (prévue avant l'âge 4) : ses retours peuvent changer l'orbite ou le système ; le lot 0 part avant, les lots de contenu de l'âge 4 après.
- Les décisions encore ouvertes de l'âge 3 qui touchent l'âge 4 : 60 (décompte suspendu quand on perd une carte, repris tel quel), 62 (ombre du Rideau sur les alliés, modèle pour le Siphon), 63 (égalité de deux décomptes au même tick, à régler une fois pour les trois victoires de construction).

## 2. Ce qui est écrit pour trois cartes aujourd'hui

Lecture de `main` ; c'est la liste de départ du lot 1, que sa recherche de fin de lot complète.

| Endroit | Aujourd'hui | Ce qu'il faut |
| --- | --- | --- |
| `PlayerState.Age` (`src/Sim/Entities/PlayerState.Theatres.cs:63`) | `PetalDone ? 3 : PlanetaryDone ? 2 : 1` | `GreatBeamDone` (posé au lot 4) donne 4 ; un drapeau par porte, pour qu'un décompte ne se relance pas |
| `CompleteGreatBeam` (`src/Sim/Simulation.GreatBeam.cs`) | Victoire toujours | Victoire si `MaxAge` vaut 3 ; sinon `GreatBeamDone` et `OpenTheatre(p, "galaxy")` (lot 4) ; le lot 1 ne fait que séparer les deux branches |
| `TheatreGenerator` (`src/Sim/Content/TheatreDefs.cs`) | `Ground, Orbit, Solar` | `Galaxy` ajouté en fin d'énumération au lot 3, avec son cas dans `AddTheatreFor` (`Simulation.Theatres.cs:36`) |
| `ResourceKind`, `Cost` (`src/Sim/Content/Defs.cs:10` à `:70`) | Huit stocks, le Flux en dernier ; l'indexeur et `Of` lèvent une exception sur un stock inconnu | `ExoticMatter = 8`, un dernier paramètre optionnel `int ExoticMatter = 0` dans `Cost`, `Kinds`, `Of`, `Percent`, l'indexeur ; le stock dans `PlayerState` ; empreinte et `StateDump` seulement si `MaxAge` vaut 4 ; l'empreinte de contenu change, donc les sauvegardes et replays automatiques d'Hugo deviennent illisibles (à lui dire, comme la décision 26) ; évité au lot 1 : `ExoticMatter` à zéro et `TheatreDef.Where` restent hors de l'empreinte de contenu (`FingerprintSkipsDefault`, `NotInFingerprint`), qui ne change qu'avec le premier contenu de l'âge 4 (lot 3) |
| `MatchSetup.MaxSupportedAge` (`src/Sim/MatchSetup.cs:34`, validé `:60`), `MatchRunner.cs:113`, `ClientMaxAge` (`MatchSetupPanel.cs:39`) | 3 | 4 dès le lot 1, pour que les lots 3, 5a, 7a et 8 créent une vraie partie d'âge 4 ; `ClientMaxAge` découplé et fixé à 3 jusqu'au lot 10 ; `TheatreGeneralizationTests` et `MaxAgeTests` mis à jour |
| Ravitaillements (`IsSupply`, `Simulation.Theatres.cs:213`) et texte de livraison (`Hud.Theatres.cs:166`) | Écrits pour les deux ravitaillements existants | Lus par la table des livraisons, pour que le lot 4 n'ait qu'une entrée à ajouter |
| Empreinte (`src/Sim/Simulation.Hash.cs`) | Plafond d'âge = `MaxAge` ; le Flux et les états d'âge 3 seulement si le système existe | Même règle pour l'âge 4 : un replay d'âge 1, 2 ou 3 garde son empreinte |
| `BotContext.BudgetOf`, `Sum` (`src/Bots/Skirmish/BotContext.cs:187`) | Huit stocks en deux budgets | Le neuvième compté ; les bots n'en dépensent pas avant le lot 7b |
| `Hud.Stocks.MapStocks` (`game/scripts/Ui/Hud.Stocks.cs:43`) | Un cas par clé de carte, trois cartes ; `age2`, `age3` calculés à part (`:161`, `:162`) | Un cas `galaxy` (Flux, Matière exotique) ; l'âge lu depuis `PlayerState.Age` et la `TheatreDef`, plus de booléen par âge |
| `Hud.Stocks` (`:228` à `:232`) | Libellés « en orbite », « dans le système » par clé | Libellé lu dans la `TheatreDef` (nouveau champ `Where`, « dans la galaxie ») |
| `StockStyle.cs`, `ResourceTips.cs` | Huit stocks | Couleur, icône et infobulle de la Matière exotique (affichage seulement, aucun contenu ne la coûte encore) |
| `KardashevIndex` (`src/Sim/Simulation.Planetary.cs:20`) | Segments sinon MW | Inchangé au lot 1 ; le lot 4 ajoute les étoiles tenues en tête |
| `UpdateGreatBeams` (`Simulation.GreatBeam.cs`) | Lit `SolarTheatre` en dur | Inchangé : le Grand Faisceau reste un objet du système |
| Client : `TheatreViews.cs`, `MatchScene.Theatres.cs` (F6, `CanShow`, caméra), `TheatreTabs.cs`, `Hud.Theatres.cs`, `Minimap.cs` | Un cas par générateur pour trois cartes ; F6 et les onglets bouclent déjà sur la liste | Vérifier que tout boucle sur `Theatres` et qu'un quatrième générateur sans rendu lève une erreur claire au lieu de dessiner la Terre |
| Guides : `ProgressionGuide.cs`, `Hud.Guide.cs`, `Hud.Systems.cs` | Lisent la clé du théâtre affiché (lot 1 de l'âge 3) | Un cas « galaxie » vide jusqu'au lot 5b |
| Headless : `MatchRunner.cs`, `SystemReport.cs`, `ArrivalReport.cs`, `WonderReport.cs` | Tableaux à trois cartes par endroits | Une colonne par théâtre de la partie |
| Bots : `OrbitModule.EnemyOnlyInOrbit`, `Returns.cs`, `Supplies.cs` | Écrits pour la chaîne Terre, orbite, système | Revus au lot 7a pour un ennemi qui ne tient que la galaxie |

Le reste est déjà générique : `CheckVictory` boucle sur les théâtres et leurs ancres, `HoldsEveryOpenedMap` lit `Def.Age`, la population et le réseau sont par carte, `LateMinutes` et `CatchUp` lisent la `TheatreDef`, les sondes et les ancres armées sont des champs de contenu.

## 3. Le modèle dans `src/Sim`

### 3.1 Le théâtre `galaxy`

- `TheatreDef` : clé `galaxy`, nom « Bras galactique », âge 4, ancre `citadel`, générateur `Galaxy`, deux Réplicateurs et 400 Flux + 150 Matière exotique à l'arrivée, `ReturnStock` 200 Flux + 100 Matière exotique, `CatchUpPerMinute` 150 Flux + 30 Matière exotique, un Réplicateur toutes les 2 minutes, plafond 10 minutes, `BlockedGoalRings` au-delà du rayon du trou noir, pas de débris.
- `GalaxyMapGenerator` (`src/Sim/World/GalaxyMapGenerator.cs`, nouveau) : entiers, `FixTrig` et `DetRandom` sur son propre flux, comme `SolarMapGenerator` ; `SeatRotation` pour l'équité, `LayoutCheck` pour refuser un tirage qui se chevauche et retirer.
  Il rend : le trou noir et les gisements du disque d'accrétion, et pour chaque siège son foyer (naine jaune et zone de départ), deux étoiles proches (naine rouge, naine jaune), ses nébuleuses, sa ruine, puis dans l'écart suivant une géante bleue, une étoile morte et une ruine.
- Côté : `2 x max(Terre, 96) + 80`, la formule de l'orbite (272 à 496 cases), loin de la limite de `FixVec2.Distance` ; budget du chercheur de chemin grandi avec la surface (`Theatre.SearchBudget`), mesuré au lot 3.

### 3.2 Les disques d'étoile

- Aujourd'hui, `Simulation.Capture.cs` connaît un seul disque, autour du Soleil (rayons `CaptureInner` et `CaptureOuterFor`, `SolarMapGenerator.cs:27` et `:50`), avec le rendement de 150 % à 60 % et l'écart de 2 cases.
- Le lot 3 en fait une liste de disques par théâtre (`StarDisk` : centre, rayons, type, multiplicateur), le système n'en ayant qu'un : les règles de pose et de rendement deviennent communes aux Segments et aux Collecteurs.
- Le replay de référence de l'âge 3 doit rester identique : c'est le test de non-régression du changement.
- `StarHolder(theatre, disk)` : l'équipe qui y a seule des Collecteurs achevés (le Cerveau en couches compte comme un Collecteur), sinon personne ; calculé une fois par seconde, comme le démarrage du Grand Faisceau, et pas à chaque tick.
- Zone de départ galactique : le générateur dessine pour chaque siège une zone qui couvre son foyer, ses deux étoiles proches et sa ruine, lue par le mécanisme existant (`StartZones`, `InOtherStartZone`, `src/Sim/World/Theatre.cs:58` ; refus de pose `Simulation.Theatres.cs:366`).

### 3.3 Règles nouvelles

| Règle | Où | Lot | Remarque |
| --- | --- | --- | --- |
| Délai de grâce avant un décompte | `Simulation.GreatBeam.cs`, puis une fonction commune `RivalsSettled(p, theatre)` (dernier `ArrivedAt` des adversaires vivants plus 8 minutes, ou soupape) et un compteur d'attente par joueur et par victoire | 0, repris par 6c | Écrite pour un théâtre quelconque dès le lot 0 ; le délai de grâce se lit dans `ArrivalTicks`, sans état nouveau |
| Disques d'étoile multiples, étoiles tenues | `Simulation.Capture.cs` généralisé, `src/Sim/World/TheatreLayout.cs` (`StarDisk`) | 3 | L'âge 3 devient le cas d'un seul disque |
| Nébuleuses qui ralentissent | `Map` : un masque de cases lentes ; lu là où la vitesse d'une unité est calculée (`SpeedOf`, `Simulation.Movement.cs:93`, à côté de `FastNearHubTiles` de la Voile) | 3 | Entiers ; pas de dissimulation au MVP (l'acquisition de cible, `Simulation.Units.cs:54`, tire sur tout ce qui est à portée de vue) |
| Ruines : étudier, piller | Une ruine est un gisement neutre d'un genre nouveau (`Owner = -1`, comme les gisements, déjà exclus des cibles) ; `Simulation.Ruins.cs` (nouveau) ; étudier par l'ordre contextuel existant (`CommandType.Interact`), piller par un type de commande ajouté en fin d'énumération (`CommandType`, `src/Sim/Commands/Command.cs`) ; refus dans la zone de départ d'un autre siège | 6a | `MessageLimits.cs:118` valide le type par `Enum.IsDefined`, sans table fermée : format inchangé ; état de chaque ruine (qui l'étudie et depuis quand, pillée) dans l'empreinte |
| Conversion Flux vers Matière exotique | Le mécanisme de la Fonderie solaire (`IsConverter`, `Simulation.Age2Economy.cs:72`) et un plafond de deux bâtiments par joueur | 6a | Le plafond est la seule règle neuve |
| Portails reliés et routage automatique | `Simulation.Portals.cs` (nouveau) ; la fonction qui fixe la destination lointaine d'un ordre (déplacement, attaque-déplacement, attaque d'une cible, patrouille, ralliement) choisit une fois par ordre, depuis le centre du groupe et par distances en ligne droite, le meilleur couple (entrée, sortie), départagé par identifiant ; chaque unité garde son A* vers l'entrée ; `Simulation.Movement.cs` fait entrer, transiter 5 s, sortir | 6d | Au plus 6 Portails par joueur, donc 36 couples par ordre ; états `PortalEntry`, `PortalExit`, `TransitTicks` hachés ; une unité en transit est exclue de l'acquisition de cible et de l'index spatial ; un Portail détruit renvoie ceux qui y transitent à l'autre bout encore debout, ou à l'entrée |
| Siphon stellaire | Ordre sur un Collecteur d'une étoile tenue ; réserve de 15 minutes par disque (`StarDisk`), décomptée par seconde tant qu'il est siphonné ; à zéro, le disque s'éteint et un gisement de 500 Matière exotique apparaît | 6e | Le Flux du disque tombe à 0 pour tous ; l'étoile reste dans le total des étoiles |
| Victoire Type III | `Simulation.GalaxyVictory.cs` (nouveau), une ligne dans `UpdateSystems` | 6c | Seuil de 4 étoiles par joueur de la partie (`TypeIIIStarsPerPlayer`), borné aux étoiles de la carte (décision d'Hugo du 11/12), étoiles d'équipe comptées une fois ; décompte de 5 min remis à zéro sous le seuil ; délai de grâce ; suspension par `HoldsEveryOpenedMap` |
| Victoire Transcendance (Cerveau en couches) | Même fichier, calqué sur `Simulation.GreatBeam.cs` ; deux voies de prix comme `GreatBeamPathFor` | 6c | Pose dans un disque tenu ; prérequis 3 étoiles tenues ; tient son étoile ; suspendu quand son étoile est disputée |
| Retours et ravitaillement | Deux cas de `Delivery` (Graine galactique, Vaisseau de retour) et un ravitaillement du modèle `solar_supply` (`GameContent.Bridges.cs`) | 4 | Table du lot 1 de l'âge 3 ; aucun `switch` nouveau |

### 3.4 Indice de Kardashev

- `KardashevIndex` (`Simulation.Planetary.cs:20`) : si le joueur tient au moins une étoile de la galaxie, l'indice se calcule depuis les étoiles tenues seules, sinon comme aujourd'hui.
- `KardashevScale.IndexOfStars(held, threshold)` : 3,0 exactement quand `held` vaut le seuil du Type III de la partie, par le `Log2` existant, sans table.
- Un test fige quelques valeurs (1 étoile sur un seuil de 5 : environ 2,93 ; 5 sur 5 : 3,00).

### 3.5 Ordre d'un tick

Inchangé ; s'ajoutent dans `UpdateSystems` les victoires de la galaxie après le Grand Faisceau, et l'état des étoiles (tenues, siphon) une fois par seconde.
Les entités de la galaxie se mettent à jour avec les autres, en ordre d'identifiant global ; l'index spatial du déplacement est déjà construit par théâtre, mais pas l'acquisition de cible (section 8).

## 4. Contenu

- Nouveaux fichiers partiels, jamais `GameContent.cs` sauf l'appel d'enregistrement :
  - `GameContent.Age4Galaxy.cs` (Citadelle, Réplicateur, Collecteur, Sonde galactique, gisements), lots 3 et 4 ;
  - `GameContent.Age4Economy.cs` (Raffinerie, Condenseur, Habitat, ruines, coûts définitifs), lot 6a ;
  - `GameContent.Age4Fleet.cs` (Chantier, triangle, Lanceur, Bastion), lot 6b ;
  - `GameContent.Age4Portals.cs` (Portail), lot 6d ;
  - `GameContent.Age4Victory.cs` (Cerveau en couches), lot 6c ;
  - `GameContent.Age4Techs.cs` (améliorations, Siphon, effets d'âge 4 des génies), lot 6e.
- **Ordre d'enregistrement** : tout le contenu de l'âge 4 s'enregistre après tout le contenu existant, sondes comprises (règle du lot E1, `AddScouts`), pour qu'aucun index existant ne bouge.
- Pas de nouvelle classe de blindage : `Fighter`, `Torpedo`, `Ship`, `Siege` (design, section 5.1).
- Tout bâtiment et toute unité portent `Theatre = "galaxy"` et `Age = 4` ; la simulation refuse déjà un `Build` ou un `Train` hors de leur théâtre.
- Point de départ `galaxie` (`src/Sim/Scenarios/ScenarioDef.cs`) : Grand Faisceau achevé chez chacun, galaxie ouverte, `MinAge` 4 ; base des tests, des captures et des mesures.

## 5. Réseau, replays, sauvegardes

- `MatchSetup.MaxSupportedAge` passe à 4 au lot 4 ; `ClientMaxAge` (`game/scripts/Ui/MatchSetupPanel.cs:39`) en est découplé et fixé à 3 jusqu'au lot 10.
- Format réseau, replay et sauvegarde inchangés ; l'empreinte de contenu change avec l'âge 4 et refuse déjà ce qui vient d'une autre version.
- `GalaxyNetTests` (`src/Net.Tests`, sur le modèle de `SolarNetTests`) : deux machines en mémoire, un joueur qui ouvre la galaxie, des ordres sur les quatre cartes, un saut par Portail, un Vaisseau de retour ; même empreinte à chaque point de contrôle.
- Parties longues (design, section 6.4) : le lot 8 mesure `--save-bench` sur quatre cartes et une partie de 90 minutes, et `game/tools/nettest.sh` gagne un mode à quatre clients, avec coupure et reprise d'un invité, et reprise d'une partie réseau sauvegardée à quatre humains.
- `StateDump` : stock de Matière exotique, `GreatBeamDone`, étoiles tenues, réserves de siphon, ruines, sauts en cours, décomptes Type III et Transcendance et leurs attentes.

## 6. Client

- **Rendu** : `GalaxyBoard.cs` (`game/scripts/Render`, nouveau), sur le modèle de `SolarBoard.cs` : trou noir et disque d'accrétion, étoiles par type (couleur, taille, halo), disque d'une étoile dessiné en dégradé une fois vu, étoiles mortes, nébuleuses, ruines ; aucune zone colorée, aucun nom.
- **Brouillard** (`FogOfWar.cs`, rendu seulement) : noir au départ, décor compris ; les nébuleuses ne cachent rien au MVP (V2, avec une règle de tir dans la simulation).
- **Caméra, mini-carte, onglets** : valeurs de caméra de la galaxie, mini-carte noire hors de vue, quatrième onglet « Bras galactique » avec ses ouvriers inactifs et le signal « combat ».
- **Barre du haut** (`Hud.Stocks.cs`) : Flux, Matière exotique, population, « Étoiles tenues : n / seuil » (indice et total dans son infobulle), puis l'état de la civilisation (Cohésion comprise, qui choisit la voie de la merveille) ; le reste derrière « Autres stocks », rouge clignotant pour ce qui bloque (lot E3).
- **Grille de commandes** (`CommandGrid.cs`) : chaque lot de contenu ajoute ses emplacements ; Sonde sur B comme ailleurs ; « Piller » sur la grille du Réplicateur près d'une ruine ; « Siphonner cette étoile » sur celle du Collecteur.
- **Portails** : le trait d'ordre montre le saut ; un Portail sélectionné montre ses liaisons.
- **Victoires** (`Hud.Galaxy.cs`, nouveau, sur le modèle de `Hud.GreatBeam.cs`) : bandeaux du Type III et de la Transcendance, attente des adversaires avec son temps restant, suspension, alertes vues de tous.
- **Guide « Prochaine étape »** (`ProgressionGuide.cs`) : explorer, Collecteurs sur le foyer, Raffinerie près d'une étoile morte, Habitat, Chantier, ruines, Portails, puis la victoire visée ; Ravitaillement galactique quand la Matière exotique manque et que les Matériaux avancés dorment.
- **Guide « Comment jouer »** : onglet « Âge 4 », « Qui bat qui » du triangle galactique, « Comment gagner » (trois victoires, règle d'attente), lexique (Matière exotique, Collecteur, étoile tenue, Portail, ruine, Siphon), `--guidecheck` étendu.
- **Écran de fin** : quatre cartes, heure de chaque arrivée, étoiles tenues dans les courbes, bilan de civilisation (étoiles éteintes, ruines étudiées et pillées, Climat, Cohésion).
- **Menu** : bulle « Âge maximal » avec les victoires et la durée estimée de chaque choix ; âge 4 et départ « Galaxie » grisés jusqu'au lot 10.
- **Tests dans le vrai client** : `SelfTest.Age4.cs` (bascule sur quatre cartes, un ordre sur chacune, aucun ordre mélangé, Collecteur refusé hors d'un disque vu, saut par Portail, captures en 1600 x 900 et 1280 x 720) ; `SelfTest.Age4Finish.cs` (victoire Type III, victoire Transcendance) ; F5 et F9 sur quatre cartes.

## 7. Bots

- **Lot 7a** : aucun module ne lit ni ne commande une entité de la galaxie tant qu'aucun ne la joue ; `GreatBeamModule` sait que le Grand Faisceau ouvre la galaxie quand `MaxAge` vaut 4.
- **Lot 7b** : `GalaxyModule.cs`, `GalaxyModule.Fleet.cs`, `GalaxyProfile.cs`, `GalaxyVictoryModule.cs` (nouveaux), sur le modèle de `SolarModule` (le lot donne à `BotContext` sa vue de la galaxie, comme l'âge 3 l'a fait pour le système) :
  - économie identique à tous les niveaux (Sonde, Collecteurs du foyer puis des étoiles proches, Réplicateurs et Raffinerie, Habitats, Condenseur quand le Flux dort, Ravitaillement galactique par `Supplies.cs`) ;
  - expansion vers la géante bleue de l'écart puis les étoiles libres, Portail avancé chez Normal et Difficile ;
  - ruines et Siphon selon le profil (vertueux étudie, prédateur pille et siphonne sa plus faible étoile ; Difficile pille aussi celles que l'ennemi étudie) ;
  - flotte en triangle par `FleetMath`, Lanceurs contre les Citadelles, Sentinelles contre les Lanceurs ;
  - victoires : Type III près du seuil, Transcendance avec l'économie et le Calcul, défense de sa merveille, attaque de celle de l'autre ;
  - retours par `Returns.cs` ;
  - Facile : flotte plafonnée et attaques tardives, économie entière (retour 10 d'Hugo).
- Les bots ne tournent que sur la machine de leur siège et ont droit aux `double` : rien ne change pour le déterminisme.

## 8. Risques

| Risque | Parade |
| --- | --- |
| La généralisation ou les disques multiples changent les âges 1 à 3 sans qu'on le voie | Replays de référence des trois âges existants inchangés à chaque lot (seul le lot 0 réenregistre celui de l'âge 3, avec la raison) ; le lot 1 ne change aucune règle |
| La règle d'attente bloque une fin de partie | Soupape de 10 minutes ; test d'un adversaire jamais arrivé ; mesure de la durée des parties au lot 0 et au lot 10b |
| Le premier arrivé gagne toujours (âge 3 et âge 4) | Lot 0 mesuré avant tout le reste ; cible 55 à 75 % pour le premier arrivé, mesurée à 2, 3, 4 joueurs et en 2v2 |
| Portails : routage coûteux ou faux | Un choix par ordre depuis le centre du groupe, par distances en ligne droite ; au plus 36 couples ; chaque unité garde son seul A* vers l'entrée ; `--perf-pop` avec Portails ; tests de coupure pendant un transit |
| Acquisition de cible : `FindNearestEnemy` parcourt toutes les entités de toutes les cartes (`Simulation.Units.cs:239`), et une quatrième carte s'ajoute à chaque recherche | Mesure `--perf` du lot 8 ; si elle dépasse la cible, d'abord filtrer la boucle par théâtre (une liste d'entités par théâtre, en ordre d'identifiant), avant toute autre optimisation |
| Le premier arrivé remplit le Type III avant l'arrivée de l'autre | Zone de départ galactique réservée, délai de grâce de 8 minutes ; test du premier arrivé seul 10 minutes |
| Coût de simulation à quatre cartes | `--perf` « 8 bots Difficile, quatre cartes », cible moyenne < 2 ms, p99 < 15 ms, pire < 50 ms (un tick) ; `--perf-pop 2,4,8` sur la galaxie |
| Le Flux du système achète la galaxie entière | Matière exotique dans toute la guerre, les Portails et la merveille ; deux Condenseurs au plus ; ruines limitées à 15 minutes ; mesure de la part de la Matière exotique venue du Condenseur (cible < 30 %) |
| Joueur coincé dans la galaxie | Citadelle à 30 Flux/min, économie et retour en Flux seul, Condenseur ; tests du lot 4 |
| Quatre cartes à suivre | Gouverneur (lot G), alertes et ouvriers inactifs par onglet |
| Parties de quatre âges trop longues pour une soirée | Mesure de la durée totale au lot 10b, bulle du menu, départ « Galaxie », vitesse Rapide, sauvegarde et reprise vérifiées à quatre humains |
| Reprise d'une partie longue : tous les ticks rejoués depuis le début (`src/Net/Lockstep/ResumeData.cs`) | Cible manquée à 8 joueurs au lot 8 : instantanés de l'état dans chaque sauvegarde et chaque reprise réseau (`src/Sim/Simulation.Snapshot.cs`, `src/Net/Replays/StateSnapshot.cs`), les ordres restant à côté |
| Un âge 4 inachevé ouvert à Hugo ou à ses amis | `ClientMaxAge` à 3 jusqu'au lot 10 ; l'export Mac se fait depuis `main` |
| Équilibre des nations rompu par un effet d'âge 4 | Séries dans les deux ordres de nations au lot 6e |

## 9. Découpage en lots

Chaque lot suit la définition de « fini » de `CLAUDE.md` (build sans avertissement, `dotnet test Kardashev.slnx` vert, `tools/verify.sh full` avant de rendre, captures regardées, revue adverse par un sous-agent) et la règle des âges 2 et 3 : un état ajouté qui n'est pas dans l'empreinte et dans `StateDump` empêche le lot d'être fini.
Chaque mécanique ajoutée à `src/Sim` vient avec un test de scénario.
Les mesures headless se recopient dans le rapport du lot avec la commande exacte, avant et après.

### Vague 1 : le lot 0 seul

**Lot 0. Course au Grand Faisceau** (âge 3, à faire en premier).
- Étape 0, avant tout code : relire les sorties existantes de `--arrivals` et du `WonderReport` (lots E1 et E2, dossier des mesures du lot E2) et compter les parties décidées que chaque variante aurait changées (« tous arrivés » seul, délai de grâce de 8 minutes) ; le rapport du lot commence par ce compte.
- Règle : le décompte du Grand Faisceau n'avance que si le dernier adversaire vivant (non éliminé, ennemi et non allié) est arrivé dans le système depuis au moins `GreatBeamGraceTicks` (8 minutes, lu dans `ArrivedAt(solar)`, lot E2), ou si le joueur attend depuis `GreatBeamRivalWaitTicks` (10 minutes) parce qu'un adversaire n'est jamais arrivé.
  L'attente se compte à partir de l'achèvement du Grand Faisceau, dans un compteur par joueur (`GreatBeamWaitTicks`), qui ne se remet jamais à zéro.
  Les autres règles ne changent pas : suspension quand une carte est perdue ou en grève, annulation si le Grand Faisceau est détruit.
- Le Pétale n'est pas concerné (design, section 2.1).
- La condition s'écrit `RivalsSettled(p, theatre)` pour un théâtre quelconque, pour que le lot 6c la reprenne telle quelle.
- Fichiers : `src/Sim/Simulation.GreatBeam.cs`, `src/Sim/Entities/PlayerState.GreatBeam.cs` (compteur), `GameContent.Age3Techs.cs` (deux constantes), `Simulation.Hash.cs` (compteur haché seulement si le système existe), `src/Net/Diagnostics/StateDump.cs`, `game/scripts/Ui/Hud.GreatBeam.cs` (bandeau « En attente : le dernier adversaire est arrivé il y a m:ss, départ du décompte au plus tard dans m:ss »), `ProgressionGuide.cs` (étape « défendez votre Grand Faisceau en attendant »), `GuideBook.cs` et `Texts.cs` (« Comment gagner »), `src/Headless/WonderReport.cs` et `ArrivalReport.cs` (colonne d'attente ; `ArrivalReport` ne joue que des duels, `ArrivalReport.cs:11` : il gagne `--players` et `--teams`), `SeriesMode.cs` (part des victoires du premier arrivé), `src/Bots/Skirmish/GreatBeamModule.cs` seulement s'il lit le décompte.
- Tests : le décompte attend un ennemi absent ; il démarre 8 minutes après son arrivée ; il démarre après 10 minutes d'attente sans lui ; un ennemi éliminé et un allié ne comptent pas ; un ennemi arrivé puis chassé du système compte comme arrivé ; le compteur d'attente ne revient pas à zéro ; `StateHashCoverageTests` couvre le compteur ; replays de référence d'âge 1 et 2 identiques, celui d'âge 3 réenregistré avec la raison si son empreinte change.
- Mesures (avant et après) :
  - `dotnet run --project src/Headless -c Release -- --scenario orbite --max-age 3 --series normal,hard --games 12 --minutes 60` : part des victoires du premier arrivé dans le système, durée moyenne des parties ;
  - la même chose avec `--players 3` et `--teams 2v2` ;
  - `--arrivals --peaceful --bots hard,hard --scenario spatial --max-age 3 --games 12 --minutes 60` : écart d'arrivée et temps d'attente moyen ;
  - cible, mesurée seulement sur les parties où tous les joueurs sont arrivés dans le système : premier arrivé vainqueur dans 55 à 75 % des parties décidées ; la part des parties où un joueur n'est jamais arrivé est donnée à part ; parties allongées de 8 minutes au plus en moyenne ;
  - si la cible n'est pas atteinte, le rapport le dit et propose le levier suivant (des unités armées dans le rattrapage du retardataire), sans l'appliquer.
  - Suite (décision 83, rattrapage armé) : le retardataire du système reçoit 2 vaisseaux de guerre par minute de retard (Frégate, Remorqueur, Corvette tour à tour, plafond 10 minutes) et les Anneaux d'habitat qui les logent ; les bots frappent un Grand Faisceau qui attend dès que leur flotte pèse plus que sa garde, et gardent le leur.
    Duel pacifique Difficile, 24 graines : le premier arrivé gagne 15 parties sur 23 où les deux arrivent (65 %), contre 19 sur 23 (83 %) avant ; constantes dans `TheatreDefs.cs`.
- Conflits : `Simulation.GreatBeam.cs` et `Hud.GreatBeam.cs` ne sont touchés par aucun autre lot avant le lot 1.

### Vague 2 : après la fusion du lot 0, le lot 1 seul

**Lot 1. Généraliser le socle pour quatre cartes, sans rien changer au jeu** (seul sur les `Simulation*.cs`).
- Toute la section 2 : âge atteint 4 réservé, séparation des deux branches de `CompleteGreatBeam`, socle de la Matière exotique (énumération, `Cost`, stock, empreinte et `StateDump` conditionnels, budgets des bots, affichage), `MaxSupportedAge` 4 et `ClientMaxAge` découplé à 3, ravitaillements lus par la table, `MapStocks` et libellés par `TheatreDef`, client et headless qui bouclent sur les théâtres.
  Avec `MaxAge` 4 et avant le lot 3, la partie se crée sans galaxie (le générateur manquant est sauté, avec un avertissement dans le headless) ; le lot 3 la branche.
- Fichiers : `src/Sim/Content/Defs.cs`, `TheatreDefs.cs`, `src/Sim/MatchSetup.cs`, `src/Sim/Entities/PlayerState.cs`, `PlayerState.Theatres.cs`, `Simulation.GreatBeam.cs` (deux branches), `Simulation.Theatres.cs` (`IsSupply`), `Simulation.Hash.cs`, `src/Net/Diagnostics/StateDump.cs`, `src/Bots/Skirmish/BotContext.cs`, `game/scripts/Ui/Hud.Stocks.cs`, `Hud.Theatres.cs`, `StockStyle.cs`, `ResourceTips.cs`, `MatchSetupPanel.cs`, `TheatreViews.cs`, `MatchScene.Theatres.cs`, `src/Headless/MatchRunner.cs`, `src/Headless/*Report.cs`.
- Tests : replays de référence des âges 1 à 3 identiques ; l'indexeur de `Cost` rend la Matière exotique ; l'empreinte d'une partie d'âge 3 ne la contient pas ; `MaxAge` 4 accepté, 5 refusé ; le menu n'offre pas l'âge 4 ; tous les tests existants verts sans changer leur logique.
- Le rapport prévient Hugo que ses sauvegardes et replays automatiques d'avant le lot deviennent illisibles (empreinte de contenu).
  Fait autrement : l'empreinte de contenu est restée la même au lot 1 ; elle changera au lot 3, avec le premier contenu de l'âge 4.
- Reste pour le lot 3 : dès que la galaxie existe, un client sans son rendu (lot 5a) lève une exception claire dans `WorldView.Board` ; une partie d'âge 4 venue de `--max-age 4`, d'une sauvegarde ou d'un hôte distant y arriverait. Le lot 3 refuse côté client, avec un message, une partie dont une carte n'a pas de rendu (revue du lot 1, constat 1).
- Fin de lot : recherche de `SolarTheatre`, `"solar"`, `PetalDone`, `Age >= 3`, `Age < 3`, `age3` dans `src` et `game/scripts` ; chaque occurrence restante est justifiée dans le rapport.

**Lot G. Gouverneur de carte** (après le lot 1 et la réponse d'Hugo à la question 3 ; tous âges).
- `src/Bots/Governor/MapGovernor.cs` (nouveau) : un module neuf et court, qui ne réutilise pas les modules des bots (ceux-ci bâtissent casernes et projets d'âge, et `BotContext` est écrit pour la Terre, `BotContext.cs:71`) ; quatre actions : ouvrier inactif vers la ressource vue la plus proche de son dépôt, logement à population pleine quand une file est bloquée, réparation par un ouvrier inactif, et plus tard reconstruction d'un bâtiment d'économie détruit.
- Il ne commande que des unités inactives, dépense au plus un budget par minute réglé dans l'onglet, et ne lit que les entités que le joueur voit : le client lui passe le brouillard de la carte (`FogOfWar`), comme le HUD le passe déjà à `ProgressionGuide.Next` (lot E2).
- `game/scripts/Match/GovernorDriver.cs` (nouveau) : fait réfléchir le gouverneur du joueur local toutes les 2 secondes et envoie ses `Command` par le `ICommandChannel`, comme un clic ; éteint quand l'IA joue le siège local (autoplay) : les IA qui remplacent un joueur absent tournent chez l'hôte, pour un siège distant, dont le gouverneur est resté chez son client (fait au lot G) ; l'interrupteur, réglage du client, revient éteint après une reprise.
- `TheatreTabs.cs`, `Hud.Theatres.cs` : interrupteur, budget et infobulle ; `ProgressionGuide.cs` : le proposer à l'ouverture de la troisième carte.
- Headless : `--governor ground` (un siège sans bot, seulement le gouverneur de la Terre, contre un bot), pour les tests et la mesure ; le brouillard y est simulé par la vue des unités du siège.
- Tests : en 10 minutes, aucun ouvrier inactif plus de 20 s sur la carte gouvernée ; un logement est bâti à population pleine ; aucune unité de guerre formée ; aucun ordre à une unité qui n'était pas inactive ; aucune dépense au-delà du budget ; aucun ordre vers une ressource jamais vue ni vers une autre carte ; replay d'une partie avec gouverneur identique à la relecture.
- Conflits : `TheatreTabs.cs` et `Hud.Theatres.cs` avec le lot 5a, `ProgressionGuide.cs` avec les lots de contenu : ajouts localisés ; aucun fichier de simulation.

**Lot 9. Modèles 3D de la galaxie** (après la validation du plateau par Hugo, H1, et ses réponses aux questions 1, 2 et 4, qui fixent la liste).
- Bâtiments : Citadelle, Collecteur stellaire, Raffinerie exotique, Condenseur, Habitat galactique, Chantier galactique, Portail, Bastion, Cerveau en couches.
- Unités : Réplicateur, Sonde galactique, Sentinelle, Brise-coque, Vaisseau-monde, Lanceur relativiste.
- Décor : étoiles (trois types), étoile morte, trou noir, ruine, gisement de Matière exotique.
- Fichiers : `art/models/*.py`, `game/assets/models/*.glb`, une ligne par modèle dans `ModelRegistry` ; style de `direction-artistique.md`.
- Conflits : `art/lib/kit.py` et `art/lib/palette.py`, ajouts localisés, et vérifier après fusion qu'aucune fonction de `kit.py` n'a perdu de lignes.

### Vague 3 : après le lot 1 (G et 9 en parallèle, voir plus haut)

**Lot 3. La carte galactique dans la simulation.**
- `TheatreDef` `galaxy`, `GalaxyMapGenerator` avec les zones de départ galactiques, disques d'étoile multiples (section 3.2), nébuleuses lentes, Citadelle (ancre armée, 30 Flux/min, +10 de population), Réplicateur (Flux seul), Collecteur stellaire, Sonde galactique, gisements de Matière exotique aux montants du design (section 3.2), emplacements des ruines (sans leur règle), `SandboxAddGalaxy`.
- Fichiers : `src/Sim/World/GalaxyMapGenerator.cs`, `src/Sim/Content/GameContent.Age4Galaxy.cs` (nouveaux), `TheatreDefs.cs`, `src/Sim/World/TheatreLayout.cs` (`StarDisk`), `src/Sim/World/Map.cs` (cases lentes), `Simulation.Capture.cs`, `Simulation.Movement.cs` (vitesse en nébuleuse seulement), `Simulation.Theatres.cs` (cas du générateur), `Simulation.Sandbox.cs`, `game/scripts/Ui/CommandGrid.cs` (ajouts localisés).
- Tests : carte équitable à 2, 3, 4, 5, 8 joueurs et en équipes (quatre étoiles par siège, mêmes distances aux pairs, écart borné aux impairs comme au lot E1) ; tout dans le plateau ; un Réplicateur récolte et dépose à la Citadelle ; un vaisseau contourne le trou noir dans le budget du chercheur de chemin ; Collecteur refusé hors d'un disque ; rendement selon le type d'étoile et la distance ; étoile tenue, disputée, perdue, comptée une fois par équipe ; un autre siège ne bâtit rien dans la zone de départ galactique (foyer, étoiles proches) ; nébuleuse : -30 % de vitesse ; la Citadelle tire ; replay de référence d'âge 3 identique (disque unique).
- Mesures : `--fairness --max-age 4 --games 6` à 2, 3, 4, 6, 8 joueurs et en équipes.
- Conflits : seul lot de simulation de sa vague.

**Lot 5a. Le client voit la quatrième carte** (testé contre la vraie carte du lot 3).
- `GalaxyBoard.cs`, brouillard (les nébuleuses ne cachent rien au MVP), caméra, mini-carte, quatrième onglet, `--theatre galaxy` (bac à sable) et `--theatre galaxy --scenario galaxie --seed N` une fois le lot 4 fusionné.
- Fichiers : `game/scripts/Render/GalaxyBoard.cs` (nouveau), `TheatreViews.cs`, `FogOfWar.cs`, `game/scripts/Ui/Minimap.cs`, `TheatreTabs.cs`, `Hud.Theatres.cs`, `MatchScene.Theatres.cs`, `game/scripts/Game/SelfTest.Age4.cs` (nouveau, première partie).
- Sortie pour Hugo (**point de validation H1**) : captures du plateau en duel, à 4 et à 8, graines 1 à 3, brouillard levé et à demi exploré, en 1600 x 900 et 1280 x 720 ; elles bloquent les lots de contenu de la vague 4 comme la maquette bloquait ceux de l'âge 3.
- Conflits : `Hud*.cs` et `SelfTest.cs`, ajouts localisés ; `TheatreTabs.cs` avec le lot G.

**Lot 7a. Les bots restent hors de la galaxie** (après le lot 1 ; son test à quatre cartes après la fusion du lot 3).
- Aucun module ne lit ni ne commande une entité de la galaxie ; `EnemyOnlyInOrbit`, `Returns.cs`, `Supplies.cs` revus pour un ennemi qui ne tient que la galaxie.
- Tests : `--series` au départ `systeme` avec `--max-age 3` identique à graine égale ; aucun ordre de bot vers une entité du théâtre `galaxy` (bac à sable à quatre cartes).
- Fait (rapport `rapport-age4-lot7a.md`) : pas de second Grand Faisceau après l'ouverture, Grand Faisceau ennemi ouvert ignoré par la flotte, décompte ennemi sans alarme quand la partie a une galaxie (il ouvre une carte, ne gagne pas), `Returns.Underway` ne lit plus la galaxie ; tests sur une galaxie de remplacement (`BotGalaxyTests`).
- Reste pour le lot 3 : `No_bot_orders_an_entity_of_the_real_galaxy` ne joue rien tant que le contenu n'a pas de galaxie ; le lot 3 vérifie qu'il joue vraiment (sortie « orders per map », pas « nothing to play »).
- Reste pour le lot 7b : un ennemi qui ne tient que la galaxie n'est poursuivi par personne, donc une partie de bots d'âge 4 ne finit plus dès que le lot 4 rend ce cas possible (mesures `--series` d'âge 4 faussées jusque-là) ; lever le filtre de `Returns.Underway` si un bâtiment de la galaxie entraîne un retour  (la flotte qui gardait son propre Grand Faisceau, lot « rattrapage armé », cesse de le garder une fois `GreatBeamDone` posé : fait au lot 7a après la fusion).

### Vague 4 : après les lots 3 et 7a

**Lot 4. Ouvrir la galaxie, la tenir, la perdre, y revenir.**
- `CompleteGreatBeam` selon `MaxAge` (le décompte du lot 0 inchangé), `GreatBeamDone` et ses lecteurs (bots, `Hud.GreatBeam.cs`), Citadelle d'arrivée avec deux Réplicateurs, stock et rattrapage, Graine galactique et Vaisseau de retour (deux cas de `Delivery`), Ravitaillement galactique (`GameContent.Bridges.cs`), départ `galaxie`, indice de Kardashev par étoiles tenues (affiché dans une infobulle seulement), `StateDump`.
- Fichiers : `Simulation.GreatBeam.cs`, `Simulation.Theatres.cs`, `Simulation.Planetary.cs`, `src/Sim/Math/KardashevScale.cs`, `src/Sim/Scenarios/ScenarioDef.cs`, `GameContent.Age4Galaxy.cs`, `GameContent.Bridges.cs`, `src/Net/Diagnostics/StateDump.cs`, `src/Bots/Skirmish/GreatBeamModule.cs`, `game/scripts/Ui/Hud.GreatBeam.cs`, `CommandGrid.cs`.
- Tests de scénario :
  - le Grand Faisceau gagne avec `MaxAge` 3 et ouvre la galaxie avec `MaxAge` 4, une seule fois ;
  - perdre la Citadelle garde les trois autres cartes ; perdre les quatre ancres élimine ; un joueur jamais entré dans la galaxie est éliminé par la perte de ses trois autres cartes ;
  - Graine et Vaisseau de retour rendent une ancre avec bouclier ; le Ravitaillement livre deux Réplicateurs et 80 Matière exotique, refusé sans Citadelle, remboursé si la galaxie est perdue pendant le vol ;
  - Citadelle seule, 0 stock : le joueur paie un Vaisseau de retour en moins de 7 minutes, un Réplicateur puis un Collecteur ;
  - le retardataire reçoit son rattrapage, rien pour deux arrivées au même moment ;
  - le premier arrivé, seul dans la galaxie pendant 10 minutes, ne bâtit rien dans la zone de départ de l'autre ;
  - indice : 2,93 avec 1 étoile sur un seuil de 5, 3,00 au seuil ; `MaxAge` 5 refusé ;
  - `StateHashCoverageTests` sur une partie d'âge 4 ; `GalaxyNetTests` sans désynchronisation ; replays de référence des âges 1 à 3 inchangés.
- Conflits : seul lot de simulation de sa vague ; `CommandGrid.cs` en ajouts localisés.
- Fait (rapport `rapport-age4-lot4.md`) : la branche d'ouverture existait depuis le lot 3 ; le lot ajoute les trois passages (deux lignes `Delivery` et un ravitaillement à deux Réplicateurs, `SupplyUnitCount`), le départ `galaxie`, l'indice par étoiles tenues et `TypeIIIThreshold` (repris tel quel par le lot 6c), le refus d'un second Grand Faisceau, les textes du client à l'âge 4, `GalaxyNetTests`.
- Reste pour les lots suivants : étapes du guide « Prochaine étape » pour revenir dans la galaxie ou en partir (5b) ; une partie de bots au départ `galaxie` ne finit jamais (12 sur 12 sans vainqueur en 40 minutes : aucune victoire galactique avant 6c, aucun bot n'attaque une Citadelle avant 7b) ; briefing, bulle du menu et guide « Comment jouer » qui disent encore « le Grand Faisceau gagne » (10a, l'âge 4 restant caché).
- Reste pour le lot 5b : la case « Kardashev » de la barre du haut montre déjà l'indice par étoiles (2,93 dès la première étoile) sur toutes les cartes ; le design la remplace dans la galaxie par « Étoiles tenues : n / seuil » et garde l'indice dans l'infobulle, que le lot 4 a écrite (revue du lot 4, I2). L'indice parcourt les entités à chaque mise à jour de la barre (`StarHolders`) : à mesurer au lot 8.
- Reste pour le lot 6d : `GalaxyNetTests` ne fait entrer qu'un joueur dans la galaxie ; y faire arriver le second en retard fera passer le rattrapage par le réseau.

### Vague 5 : après le lot 4, en trois temps

Un seul lot touche `Simulation.Hash.cs` et `StateDump.cs` à la fois (6a, puis 6c, puis 6d et 6e, qui y font chacun un ajout localisé et fusionnent `main` avant de rendre).
L'âge 4 reste caché dans le menu pendant toute la vague.

**Temps 5.1 : 6a côté simulation, 5b et 8 en parallèle.**

**Lot 6a. L'économie de la galaxie** : Raffinerie exotique, Condenseur (deux au plus), Habitat galactique, ruines (étudier 15 minutes, piller, refus dans la zone d'un autre siège), coûts définitifs des lots 3 et 4, affichage des coûts, étapes du guide « Prochaine étape » pour ces bâtiments.
Fichiers : `GameContent.Age4Economy.cs` (nouveau), `GameContent.Age4Galaxy.cs` (coûts), `src/Sim/Simulation.Ruins.cs` (nouveau), `src/Sim/Commands/Command.cs` (type ajouté en fin d'énumération), `Simulation.Commands.cs` (son traitement), `Simulation.Hash.cs`, `StateDump.cs`, `CommandGrid.cs`, `ProgressionGuide.cs`, `src/Bots/Skirmish/BotContext.cs` (budgets).
Tests : le Condenseur change 300 Flux en 30 Matière exotique par minute et s'arrête sans Flux, un troisième est refusé ; étudier donne le revenu pendant 15 minutes et la Cohésion, à plusieurs ; piller donne 400, retire la ruine et coupe le revenu des autres ; ni l'un ni l'autre dans la zone de départ d'un autre siège ; l'Habitat ajoute 20 en galaxie seulement ; la Raffinerie reçoit la Matière exotique.
Fait (lot 6a) : la ruine n'est pas une entité mais un état de la simulation (`Simulation.Ruins.cs`, un `Ruin` par site `SiteKind.Ruin`, haché seulement s'il y en a), et un seul ordre `RuinWork` (17) sert aux deux actions, par les boutons Étudier et Piller du Réplicateur, sans clic droit sur la ruine.
Étudier ou piller, pas les deux : qui a étudié une ruine ne peut plus la piller, le pillage reste l'arme contre les études des autres.
Le Vaisseau de retour rapporte 150 Matériaux avancés (décision 85) ; `BotContext` n'a pas changé, la Matière exotique y est déjà le budget 3 depuis le lot 1 et aucun bot ne joue la galaxie avant le lot 7b ; le gouverneur bâtit déjà l'Habitat galactique (logement de la carte).
Reste pour 5b ou le trou de ver : la mini-carte de la galaxie peint encore une ruine pillée ; la ruine réservée suit `StartZones[siège]`, à revérifier quand les sorties sont plus nombreuses que les joueurs.

**Lot 5b. Le client suit quatre cartes** : barre du haut de la galaxie (« Étoiles tenues : n / seuil », indice et total dans l'infobulle), alertes nommées par carte, écran de fin à quatre cartes avec heures d'arrivée et bilan de civilisation, bulle du menu (victoires et durée estimée), squelette du guide « Prochaine étape » de l'âge 4 (explorer, Collecteurs) que chaque lot de contenu complète pour ses bâtiments, `SelfTest.Age4.cs` complété, F5 et F9 sur quatre cartes.
Fichiers : `Hud.Stocks.cs`, `Hud.Theatres.cs`, `EndScreen.cs`, `MatchStats.cs`, `ProgressionGuide.cs`, `MatchSetupPanel.cs` (bulle seulement), `Texts.cs`.
Ne touche aucun fichier de simulation.

**Lot 8. Outils headless et parties longues** : `--max-age 4`, `--scenario galaxie`, tableaux par carte à quatre cartes dans `--series`, `--arrivals` et `--fairness` sur la galaxie, cas « 8 bots, quatre cartes » dans `--perf`, galaxie dans `--perf-pop`, `--save-bench` sur une partie de 90 minutes à quatre cartes (cible : reprise en moins de 60 s sur le Mac d'Hugo ; sinon, le rapport propose des instantanés d'état périodiques, sans les faire), `nettest.sh` à quatre clients avec coupure, reprise d'un invité et reprise d'une partie sauvegardée.
Fichiers : `src/Headless/SkirmishTools.cs`, `PerfMode.cs`, `PopulationBench.cs`, `SaveBench.cs`, `TeamsMode.cs`, `ArrivalReport.cs`, `game/tools/nettest.sh`, `game/scripts/Game/NetTestCheck.cs`.

**Temps 5.2 : 6c et 6b en parallèle, 7b commence.**

**Lot 6c. Victoires et leur interface** (après 6a et les réponses d'Hugo aux questions 2 et 5).
- Les victoires Type III et Transcendance avec `RivalsSettled` du lot 0 et `HoldsEveryOpenedMap`, deux voies de prix de la merveille, le Cerveau qui tient son étoile et se suspend quand elle est disputée, l'égalité au même tick réglée une fois pour les trois victoires de construction (décision 63), `Hud.Galaxy.cs`, étapes du guide vers la victoire.
- Fichiers : `src/Sim/Simulation.GalaxyVictory.cs`, `game/scripts/Ui/Hud.Galaxy.cs`, `GameContent.Age4Victory.cs` (nouveaux), `Simulation.Capture.cs` (le Cerveau tient son étoile), `Simulation.Systems.cs` (une ligne dans `UpdateSystems`), `Simulation.GreatBeam.cs` (égalité), `Simulation.Hash.cs`, `StateDump.cs`, `CommandGrid.cs`, `ProgressionGuide.cs`.
- Tests : Type III : seuil de 4 étoiles par joueur (décision d'Hugo du 11/12), étoiles d'équipe comptées une fois, décompte remis à zéro sous le seuil, suspendu à la perte d'une carte, délai de grâce et soupape ; Transcendance : 3 étoiles requises, pose dans un disque tenu seulement, tient son étoile, suspendue quand elle est disputée, voie du Choeur moins chère, annulée si détruite ; deux décomptes achevés au même tick départagés selon la décision 63.

**Lot 6b. La guerre dans la galaxie** : Chantier galactique, Sentinelle, Brise-coque, Vaisseau-monde, Lanceur relativiste, Bastion.
Fichiers : `GameContent.Age4Fleet.cs` (nouveau), `CommandGrid.cs` et `Matchups.cs` (ajouts localisés).
Aucune règle de simulation nouvelle : classes de blindage, bonus, tourelles et portées existent.
Tests : chaque pointe du triangle gagne un combat à coût égal (rapport visé 1,5 à 2, mesuré comme au lot 10b de l'âge 3 sur les 8 phases d'acquisition) ; le Lanceur abat une Citadelle hors de portée de ses canons ; une Sentinelle tue un Lanceur ; un Bastion tient contre trois Sentinelles.

**Temps 5.3 : 6d et 6e en parallèle, 7b qui branche la suite.**

**Lot 6d. Les Portails** (après 6c pour `Simulation.Hash.cs`, et la réponse d'Hugo à la question 4).
- Section 3.3 : contenu du Portail, réseau par joueur, routage automatique de tous les ordres lointains (un choix par ordre), transit de 5 s, coupure, trait d'ordre et liaisons dans le client ; « Portails ouverts » est en V2.
- Fichiers : `GameContent.Age4Portals.cs`, `src/Sim/Simulation.Portals.cs` (nouveaux), `Simulation.Commands.cs`, `Simulation.Movement.cs`, `Simulation.Units.cs` (unité en transit exclue des cibles), `src/Sim/Entities/Entity.cs` (état de saut), l'index spatial (unité en transit retirée), `Simulation.Hash.cs`, `StateDump.cs`, `game/scripts/Render/WorldView.cs` et `FogOfWar.cs` (unité en transit cachée), `game/scripts/Ui/WorldOverlay.cs` (trait d'ordre), `CommandGrid.cs`.
- Tests : un ordre lointain (déplacement, attaque d'une cible, patrouille, ralliement) passe par les Portails quand c'est plus court, pas sinon ; égalité départagée par identifiant ; transit invisible et inattaquable ; un Portail détruit pendant un transit fait ressortir à l'autre bout, et à l'entrée si les deux tombent ; un seul Portail ne sert à rien ; un ennemi ne passe pas ; 6 Portails au plus ; empreinte identique sur deux machines (`GalaxyNetTests`).
- Mesure : `--perf-pop 2,4,8` galaxie avec 6 Portails par joueur, coût d'un ordre à toute une armée ; cible : le choix des Portails, une fois par ordre, coûte moins de 1 ms, et l'ordre entier reste dans l'ordre de grandeur mesuré au lot E3 (20 à 50 ms pour 500 unités).

**Lot 6e. Améliorations, Siphon, génies** (après 6c).
- Les améliorations de chaque bâtiment, le Siphon étoile par étoile (ordre sur un Collecteur d'une étoile tenue, réserve de 15 minutes, extinction, gisement de 500), les effets d'âge 4 des génies.
- Fichiers : `GameContent.Age4Techs.cs` (nouveau), `Simulation.Capture.cs` (réserve de siphon), `Simulation.Commands.cs` (l'ordre de siphon, type ajouté en fin d'énumération), `Simulation.Modifiers.cs`, `Simulation.Hash.cs`, `StateDump.cs`, `CommandGrid.cs`, `src/Sim/Content/RealWorldNames.cs` seulement si Hugo choisit des génies propres à l'âge 4.
- Tests : améliorations vertueuse et prédatrice exclusives ; le Siphon est refusé sur une étoile disputée ; une étoile siphonnée s'éteint au bout de 15 minutes de siphon, laisse son gisement et reste dans le total ; Cohésion -1 par étoile siphonnée, au plus -5 ; séries dans les deux ordres de nations.

**Lot 7b. Les bots dans la galaxie** : `GalaxyModule.cs`, `GalaxyModule.Fleet.cs`, `GalaxyProfile.cs`, `GalaxyVictoryModule.cs`, ruines, Portails, ravitaillement, retours (section 7).
Démarre en 5.2 par l'économie et l'expansion, branche la flotte quand 6b est fusionné, les victoires avec 6c, les Portails avec 6d, le Siphon (profil prédateur : sa plus faible étoile) avec 6e ; Facile ne vise une victoire de construction qu'après une minute minimale de présence dans la galaxie, comme `PlanetaryCommitMinute`.
Tests d'invariants courts au départ `galaxie` : un Collecteur en moins de 2 minutes ; une Raffinerie près d'une étoile morte en moins de 6 ; aucun ordre vers une entité d'une autre carte que celle de l'unité ; réduit à la galaxie, il produit un Vaisseau de retour ; il ne pose pas le Cerveau en couches sans 3 étoiles tenues.
Les résultats de partie se mesurent en headless au lot 10b, pas en tests unitaires (leçon des âges 2 et 3).

### Vague 6 : finitions

**Lot 10a. Le client et le menu** (après 5b, 6d, 6e, 7b) :
- `ClientMaxAge` remis à `MaxSupportedAge` : l'âge 4 et le départ « Galaxie » deviennent choisissables ;
- guide « Comment jouer » (onglet Âge 4, « Qui bat qui », « Comment gagner », lexique, `--guidecheck`) ;
- `SelfTest.Age4Finish.cs` (Type III, Transcendance) ;
- mise à jour du GDD une fois les réponses d'Hugo connues : ligne de l'âge 4 du tableau de la section 4, question 7 de la section 6 ;
- polissage des captures des quatre cartes.
Conflits : `GuideBook.cs`, `GuideVisuals.cs`, `SelfTest.cs`.

**Lot 10b. Mesures et équilibrage** :
- parties à 2, 3, 4 joueurs, en 2v2 et à 8, départ `galaxie` : part des fins par Type III, Transcendance et conquête ; pour chaque fin par victoire de construction, si le vainqueur menait déjà au début du décompte ;
- part des victoires du premier arrivé dans la galaxie, sur les parties où tous sont arrivés (cible 55 à 75 %), et à part celle des parties où un joueur n'est jamais arrivé ;
- durée totale d'une partie de quatre âges depuis le départ `debut`, Normal contre Normal et Facile contre Facile, pour la bulle du menu (cible 90 à 110 minutes) ;
- part des fins par victoire de construction où le vainqueur menait déjà au début du décompte, et part de celles arrêtées en disputant l'étoile du Cerveau ;
- PV du Collecteur : un raid de quelques Sentinelles, pas une Sonde, doit suffire à disputer une étoile ;
- Siphon pris par le profil prédateur : Flux gagné, étoiles éteintes, effet sur le Type III ;
- part de la Matière exotique venue du Condenseur (cible < 30 %) ;
- nations dans les deux ordres, voies vertueuse et prédatrice ;
- replay de référence d'âge 4 au départ `galaxie`.

### Vague 7 : critique

**Lot 11. Vague critique de l'âge 4**, deux agents en parallèle, chacun avec sa revue adverse :
- critique du code (`critique-code-age4.md`) : déterminisme et empreinte, fuites entre quatre cartes, Portails, endroits encore écrits pour une carte donnée, performances à 8 bots sur quatre cartes ;
- critique du gameplay et de l'interface (`critique-gameplay-age4.md`) : parcours d'un joueur du système à la galaxie, lisibilité des étoiles tenues et de la Matière exotique, victoires à plusieurs, joueur coincé, gouverneur, partie complète de quatre âges.
L'âge 4 est fini quand les deux critiques sont fusionnées et vérifiées sans constat bloquant, puis qu'Hugo a joué une partie de quatre âges.

### Résumé des dépendances

| Lot | Dépend de | En parallèle de |
| --- | --- | --- |
| 0 Course au Grand Faisceau | Tests sans focus fusionné ; question 5 (ou recommandation) | - |
| 1 Socle pour quatre cartes | 0 ; question 1 | - |
| G Gouverneur de carte | 1 ; question 3 | 3, 5a, 7a, 9 et la suite |
| 9 Modèles 3D | H1 ; questions 1, 2, 4 | Tous |
| 3 Carte galactique | 1 | 5a, 7a, G |
| 5a Le client voit la quatrième carte | 1 (3 pour finir) | 3, 7a |
| 7a Bots hors de la galaxie | 1 | 3, 5a |
| H1 Captures validées par Hugo | 5a | - |
| 4 Ouvrir, tenir, perdre, revenir | 3, 7a | 5a |
| 6a Économie | 4, H1 | 5b, 8 |
| 5b Le client suit quatre cartes | 4, 5a | 6a à 6e, 7b, 8 |
| 8 Outils headless et parties longues | 4 | 5b, 6a à 6e, 7b |
| 6c Victoires et interface | 6a ; questions 2 et 5 | 6b, 7b, 5b, 8 |
| 6b Guerre | 6a | 6c, 7b, 5b, 8 |
| 6d Portails | 6c ; question 4 | 6e, 7b, 5b, 8 |
| 6e Améliorations, Siphon, génies | 6c | 6d, 7b, 5b, 8 |
| 7b Bots dans la galaxie | 6a (6b, 6c, 6d, 6e pour brancher la suite) | 6b à 6e, 5b, 8 |
| 10a Client et menu | 5b, 6d, 6e, 7b | 10b |
| 10b Mesures | 6d, 6e, 7b, 8 | 10a |
| 11 Critique | 10a, 10b | - |

### Fichiers partagés, conflits probables

- `src/Sim/Content/GameContent.cs` (une ligne d'enregistrement par lot de contenu, toujours après l'existant), `Defs.cs` (lot 1), `Simulation.Hash.cs` et `StateDump.cs` (lots 0, 1, 4, 6a, 6c, puis 6d et 6e en ajouts localisés) : le second des deux derniers fusionne `main` avant de rendre.
- `Simulation.Commands.cs` : lots 6a, 6d, 6e ; 6e n'y ajoute qu'un cas.
- `Simulation.Movement.cs` : lot 3 (nébuleuses) puis lot 6d (Portails), jamais en même temps.
- `Simulation.Capture.cs` : lot 3 (disques multiples), lot 6c (le Cerveau tient son étoile), lot 6e (siphon), dans cet ordre.
- `CommandGrid.cs` (lots 3, 4, 6a, 6b, 6c, 6d, 6e), `ModelRegistry`, `Hud*.cs`, `SelfTest.cs`, `GuideBook.cs`, `Texts.cs` : partiels et ajouts localisés.
- `TheatreTabs.cs`, `Hud.Theatres.cs` : lots 1, G, 5a, 5b ; chacun fusionne `main` avant de rendre.
- `ProgressionGuide.cs` : lots 0, G, 5b, 6a, 6c ; ajouts localisés.
- `art/lib/kit.py`, `art/lib/palette.py` : lot 9 seul.

## 10. Ce qui bloque le démarrage

- **Rien ne bloque le lot 0** sauf la fusion du lot « tests sans focus » ; sans réponse d'Hugo à la question 5, il applique la recommandation (délai de grâce de 8 minutes, soupape de 10), réglable par deux constantes.
- **La réponse à la question 1 bloque le lot 1**, donc tout le contenu de l'âge 4 ; **la question 3 bloque le lot G**, qui n'est sur le chemin de rien.
- **Les captures du lot 5a (H1) bloquent la vague 5**, comme la maquette bloquait le contenu de l'âge 3.
- **À trancher avant le lot 6d** : question 4 (Portails automatiques).
- **À trancher avant le lot 6c** : question 2 (victoires de fin), décisions 60 et 63 de l'âge 3 ; avant le lot 6e, la décision 62 (modèle pour les effets d'un prédateur sur ses alliés).
- **Ne bloque aucun lot** : le Grand Filtre (V2), les génies propres à l'âge 4 (V2), la durée d'une partie complète (mesurée au lot 10b).
