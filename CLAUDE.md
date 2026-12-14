# Kardashev - RTS de bâtisseur, de nos jours vers le futur

Genre « Age of Empires », mais les âges suivent l'échelle de Kardashev (civilisation ~0.7 aujourd'hui, puis planétaire, stellaire, galactique).
On joue un pays réel, des « génies » débloquent des bonds technologiques, et un axe éthique (écologie, cohésion sociale) donne des bonus aux civilisations vertueuses sans empêcher une civilisation prédatrice de gagner.
Le design vit dans `docs/design/` : `GDD.md` fait référence et tranche entre les quatre rapports détaillés.

## Architecture

| Dossier | Rôle |
| --- | --- |
| `src/Sim` | Simulation pure C#, déterministe, sans dépendance à Godot. Toute la règle du jeu est ici. |
| `src/Bots` | IA adverses. Elles lisent la simulation et produisent des `Command`, comme un joueur humain. `BotFactory.CreateBot(niveau, joueur)` ; le bot des niveaux Facile, Normal, Difficile est `Skirmish/` (un module par rôle : économie, construction, armée, tactique, systèmes). Les bots ne tournent que sur la machine de leur siège : ils ont le droit aux `double`. |
| `src/Net` | Lockstep, transport TCP, WebSocket (serveur en ligne) et en mémoire, lobby, empreinte du contenu, replays. Tests dans `src/Net.Tests`. |
| `src/Server` | Serveur de parties en ligne (ASP.NET Core) : liste des parties ouvertes et relais WebSocket entre l'hôte et ses invités, sans jamais lire le jeu. Protocole dans `src/Net/Relay`, tests dans `src/Server.Tests`, déploiement Coolify : `docs/serveur-en-ligne.md` ; adresse par défaut du jeu `https://kardashev.neverblunder.com` (`RelayServerAddress.Default`, `--server URL` pour une autre). |
| `src/Headless` | Matchs bot contre bot en console : la boucle de test rapide (économie, équilibrage, perfs). Outils d'escarmouche : `SkirmishTools.cs` (`--bots`, `--series`, `--bench`, `--fight`, `--perf`). |
| `src/Sim.Tests` | Tests xUnit : scénarios, déterminisme, garde-fous. |
| `game/` | Client Godot 4.7 (.NET) : rendu 3D, interface, entrées. Il ne fait que traduire des clics en `Command` et afficher l'état. |
| `game/scripts/Game` | `MatchScene` (une partie), `PlayerInput` (souris et clavier vers `Command`), `SelfTest` et `EndScreenCheck` (tests joués dans le vrai client). |
| `game/scripts/Watch` | Mode spectateur : `WatchController` (moments clés tirés des événements, vitesse, cartes d'explication, notes QA dans `user://qa-notes`), `WatchDirector` (caméra qui passe d'une carte à l'autre), `MomentTimeline` (frise). Lit la partie sans la changer. |
| `game/scripts/Net` | Multijoueur côté client : `HostLobbyRunner` et `JoinRunner` (lobby hors partie), `NetMatchController` (pause, reconnexion, choix de l'hôte, désynchronisation, sauvegarde auto), `NetLaunch` et `NetSaves`. Le menu est `Ui/MultiplayerPanel`. |
| `game/scripts/Update` | Mise à jour automatique (`docs/distribution.md`) : `UpdateService` (passage à une version installée plus récente, lecture du manifeste signé, téléchargement, installation), `UpdateBanner` (menu et Multijoueur), `UpdateCheck` (`--updatecheck`). La logique vérifiable (signature, sha256, décompression sûre) est dans `src/Net/Update`. |
| `game/scripts/Match` | `MatchDriver` (pas fixe, interpolation), `ICommandChannel`, `MatchStats` (historique lu côté client pour l'écran de fin). |
| `game/scripts/Ui` | `Hud` (barre du haut, panneau du bas), `CommandGrid`, `EndScreen`, `ClimateGauge`, `Minimap`, `IdleButton`. Le HUD est le fichier le plus partagé : y ajouter peu, préférer un nouveau fichier. |
| `game/scripts/Render` | `WorldView` (une `EntityVisual` par entité), `FogOfWar` (rendu seulement), `TerrainBuilder`, `RtsCamera`. Une entité ennemie hors de vue garde son dernier état vu : ne jamais afficher son état réel. |
| `game/scripts/Render/Models` | Un fichier par modèle 3D, rangé par famille, un contrat commun (`Models/Core`) et `ModelRegistry` (une ligne par modèle). |
| `art/` | Modèles 3D en Python pour Blender (`art/models/<clé>.py`), générés en `.glb` dans `game/assets/models/` par `art/build.sh`. Style et pipeline : `docs/design/direction-artistique.md`. |

Le seul chemin d'entrée dans la simulation est `Simulation.Step(commands)`.
Joueur local, bot et joueur distant passent tous par des `Command` : c'est ce qui rend possibles le multijoueur en lockstep et les replays.

## Règles non négociables (déterminisme cross-platform)

Le multijoueur sera en lockstep : chaque machine (Mac ARM, Windows x86) rejoue la même simulation à partir des mêmes ordres.
Le moindre écart diverge en désynchronisation. Donc, dans `src/Sim` :

- Jamais de `float`, `double`, `decimal` ni de `System.Math` flottant : utiliser `Fix` (virgule fixe 48.16) et `FixVec2`.
- Jamais de `System.Random` : utiliser `DetRandom` de la simulation.
- Jamais d'itération sur un `Dictionary`/`HashSet` : itérer `Entities` (ordre d'Id croissant) ou des `List`.
- Jamais d'heure système, de thread, de `Parallel`.
- Les entités sont toujours mises à jour dans l'ordre d'Id.
- Le contenu (`GameContent`) fait partie du protocole : deux clients d'une même partie ont exactement le même contenu.

Le test `Simulation_source_has_no_nondeterministic_constructs` fait échouer le build si une de ces règles est violée.
Le client Godot peut utiliser des `float` librement, pour l'affichage seulement : il ne réinjecte jamais un float dans la simulation.

Une sauvegarde et une reprise réseau partent d'un instantané de tout l'état (`Simulation.SaveState` et `LoadState`, dans `src/Sim/Simulation.Snapshot.cs`), puis rejouent les ordres qui suivent.
Tout champ ajouté à l'état d'une classe de `SnapshotLayout.StateTypes` (simulation, joueur, entité, carte, ruine...) ou d'une structure qu'elle contient (obus, débris, ordre en file) s'écrit dans la méthode Write de son propriétaire et se relit au même rang dans Read, avec les mêmes contrôles (indice, énumération).
Un champ qui n'a pas à être sauvé (tampon, cache, constante tirée du setup) se déclare dans `NotSaved` de `StateSnapshotTests` ou dans `StateComparer.Scratch`, avec la raison.
`StateSnapshotTests` échoue sur un champ oublié, et sur une nouvelle classe d'état absente de `SnapshotLayout.StateTypes`.

## Tester sans services externes

Pas d'authentification, de serveur, de compte ni de paiement tant que le jeu n'en a pas besoin.
Le réseau passe par une interface de transport avec une implémentation en mémoire pour les tests.
On vérifie le jeu en headless d'abord, l'image ensuite.

## Commandes

Le SDK .NET 10 est installé dans `~/.dotnet`, sans droits administrateur.
Sur ce Mac, il est déjà accessible partout : `dotnet` est lié dans `~/.local/bin`, `DOTNET_ROOT` est posé pour les sessions Claude par `.claude/settings.local.json` et pour les applications du Finder par `launchctl`.
Si une commande échoue malgré tout, préfixer par l'export ci-dessous.
Symptôme à reconnaître : Godot qui affiche « Failed to load .NET runtime », « hostfxr » ou « dotnet: command not found » puis plante en signal 11, c'est `DOTNET_ROOT` qui manque, pas un bug du jeu.

```sh
export PATH="$HOME/.dotnet:$PATH" DOTNET_ROOT="$HOME/.dotnet" DOTNET_CLI_TELEMETRY_OPTOUT=1   # seulement si besoin
dotnet build Kardashev.slnx                                                  # toute la solution, client Godot compris (~2 s)
dotnet test Kardashev.slnx                                                   # simulation et réseau (~1 min 35 s)
tools/verify.sh quick age3                                                   # build, tests (ceux qui lisent game/ seulement si src/ n'a pas bougé), selftest 1600x900 sans fenêtre des sections données (age1, age2, age3, age4) : une ligne VERIFY ; VERIFY_WINDOW=1 pour les captures
tools/verify.sh full                                                         # build, tests, selftest complet fenêtré en 1600x900 et 1280x720 en parallèle, avec captures (~4 min)
tools/verify.sh build                                                        # build et tests seulement
python3 tools/gen-sfx.py --dry-run                                           # effets, ambiances, voix (françaises et par nation) et musique ElevenLabs (clé dans ELEVENLABS_API_KEY) : liste ce qui manque ; provenance dans game/assets/audio/PROVENANCE.md
tools/check-no-key.sh                                                        # aucune clé ElevenLabs dans le dépôt, l'index ni l'historique
tools/lock.sh godot|tests COMMANDE                                           # verrou machine (6 Godot, 2 dotnet test à la fois) pour tout lancement hors verify.sh ; Godot y passe par tools/godot.sh
dotnet run --project src/Headless -c Release -- --seed 1 --minutes 30        # un match commenté minute par minute
dotnet run --project src/Headless -c Release -- --games 20 --minutes 40       # 20 matchs, taux de victoire
dotnet run --project src/Headless -c Release -- --games 40 --profiles virtuous,predator  # profils de bot, camps alternés
dotnet run --project src/Headless -c Release -- --series veryeasy,easy,normal,hard,extreme --games 20 --minutes 45  # équilibrage des cinq niveaux, équité des coins, première attaque par stratégie, ce que l'IA croyait de l'ennemi
dotnet run --project src/Headless -c Release -- --series veryeasy,easy,normal,hard --games 40   # garde du biais de siège (~3 min) : tableau « Équité des sièges et des pays », ligne « miroirs » ; pays tournés sur les sièges, ÉCART au-delà de 2,5 écarts types (le même tableau avec --players 4 --bots normal --games 80)
dotnet run --project src/Headless -c Release -- --scenario spatial --minutes 5   # même chose depuis un point de départ (debut, eco, militaire, spatial, fin-age1 ; orbite avec --max-age 2)
dotnet run --project src/Headless -c Release -- --start-age 3 --series normal,hard --games 6   # parties qui commencent à l'âge 2, 3 ou 4 (menu « Âge de départ ») : le départ de cet âge (orbite, systeme, galaxie), cartes d'avant développées, âge maximal N sauf --max-age
dotnet run --project src/Headless -c Release -- --checkpoint-probe 3 --scenario orbite --max-age 3 --games 24   # ce que possèdent les bots quand ils ouvrent l'âge 3 (stocks, bâtiments et unités par carte, technologies) : le calibrage des départs d'âge
dotnet run --project src/Headless -c Release -- --max-age 3 --scenario systeme --series normal,hard --games 6 --minutes 20  # âge 3 depuis le système ouvert : tableaux Segments, Flux, stocks et ancres par carte
dotnet run --project src/Headless -c Release -- --max-age 4 --scenario galaxie --series normal,hard --games 4   # âge 4 depuis la galaxie ouverte : tableaux par carte à quatre cartes et tableau Galaxie ; parties plafonnées à 60 min par défaut (les bots jouent la galaxie depuis le lot 7b)
dotnet run --project src/Headless -c Release -- --arrivals --max-age 4 --scenario systeme --games 6   # course à la galaxie par le Grand Faisceau (et à l'orbite, au système), plafonnée comme ci-dessus
dotnet run --project src/Headless -c Release -- --perf --max-age 3 --minutes 20   # coût d'un tick, dont 8 bots Difficile sur trois cartes (départ systeme)
dotnet run --project src/Headless -c Release -- --perf --max-age 4 --minutes 20   # coût d'un tick, dont 8 bots Difficile sur quatre cartes (départ galaxie), et coût d'un appel à l'indice par étoiles
dotnet run --project src/Headless -c Release -- --perf-pop 2,4,8              # armées au plafond de population (500) sur Terre, en orbite, dans le système et dans la galaxie : coût d'un ordre à toute l'armée et des ticks de combat
dotnet run --project src/Headless -c Release -- --perf-pop 2,4,8 --maps galaxy   # la même chose sur la galaxie seule, avec sa flotte (lot 6b) et 6 Portails par joueur (--portals N, lot 6d) : coût d'un choix de Portails
dotnet run --project src/Headless -c Release -- --bench-solar                    # flotte du système à prix égal : combats et rapports de contre (décision 64)
dotnet run --project src/Headless -c Release -- --bench-galaxy                   # flotte de la galaxie à prix égal, sur les 8 phases d'acquisition (~1 min 15)
dotnet run --project src/Headless -c Release -- --max-age 3 --scenario systeme --games 4 --research segment_curtain@0  # force une technologie chez un joueur (ou @all) : les bots n'achètent rien de l'âge 3
dotnet run --project src/Headless -c Release -- --disasters --games 10 --minutes 45   # catastrophes climatiques : chaque partie avec, sans, et avec un tick de retard (bruit) ; --maps, --pairs normal,normal/hard,hard
dotnet run --project src/Headless -c Release -- --save-bench --minutes 30       # sauvegarde une partie de bots puis mesure son rechargement, depuis l'instantané et en rejouant tous les ordres (--no-full : sans ce dernier)
dotnet run --project src/Headless -c Release -- --save-bench --max-age 4 --scenario galaxie --minutes 90 --players 4 --level hard   # partie de 90 min à quatre cartes : cible de reprise < 60 s (lot 8), temps réel et temps processeur
dotnet run --project src/Headless -c Release -- --teams 2v2 --map highlands --games 8   # 2 à 8 joueurs, équipes (2v2, 3v3, ffa avec --players N), types de carte
dotnet run --project src/Headless -c Release -- --players 6 --fairness                  # équité des départs seulement (ressources, marche vers le centre et l'ennemi)
dotnet run --project src/Headless -c Release -- --players 4 --fairness --max-age 4 --games 6   # la même chose avec l'orbite, le système et la galaxie (étoiles, géante, étoile morte, accrétion, ruine)
dotnet run --project src/Headless -c Release -- --players 4 --fairness --start-age 4 --games 6  # et ce que le départ d'âge donne à chaque siège : bâtiments, unités, distance à l'ancre par carte, technologies
tools/check-nation.sh france                                                 # LA commande qu'un agent de civilisation lance avant de rendre : build, tests des nations (garde d'équilibre, ~3 min), banc de ses unités propres, ses parties contre chaque autre nation ; code de sortie 0 si tout passe (docs/design/civilisations/GABARIT.md)
dotnet run --project src/Headless -c Release -- --nation-bench france       # le banc seul, en quelques secondes, pour régler une unité propre (contre sa famille, ses cibles, ses contres, à coût égal)
dotnet run --project src/Headless -c Release -- --nation-table veryeasy,easy,normal,hard --games 20   # équilibre des civilisations : toutes les paires de nations, même niveau des deux côtés, chaque graine dans les deux sièges, graines propres à chaque paire (~13 min à dix nations) ; DÉSÉQUILIBRE hors de 40 à 60 % au-delà de 3 écarts types (la garde NationBalanceTests : 35 à 65 %) ; --seed 2 pour une mesure indépendante
dotnet run --project src/Headless -c Release -- --nation-table --start-age 2 --games 8   # la même table au départ de l'âge 2, 3 ou 4 (graines propres, âge maximal N ; ~15 min à l'âge 2 ou 3) ; âge 4 : parties de 40 min au plus, celles qui ne finissent pas sont décidées aux points (NationBalance.Adjudicate) ; tools/check-nation.sh <clé> --start-age N pour une nation
```

Godot .NET : `/Applications/Godot_mono.app/Contents/MacOS/Godot` (version 4.7.2), qu'un agent ne lance jamais directement : toujours `tools/godot.sh` (voir plus bas).
Pour Hugo : `Jouer.command` à la racine compile et lance le jeu en double-clic.

Client (`game/`), à lancer depuis la racine du dépôt après `dotnet build game/Game.csproj` :

```sh
GODOT=tools/godot.sh                                                  # Godot sans jamais prendre le focus (voir plus bas) ; ajouter --headless si rien ne doit être vu
$GODOT --path game                                                    # menu principal
$GODOT --path game --autostart --seed 3 --nation china                # partie directe
$GODOT --path game --level veryeasy|easy|normal|hard|extreme|basic --autostart   # niveau de l'IA adverse (easy par défaut, comme le menu ; noms français acceptés : tres-facile, facile, normale, difficile, extreme)
$GODOT --path game --autostart --scenario spatial                     # démarre dans un état avancé : debut, eco, militaire, spatial, fin-age1
$GODOT --path game --autostart --start-age 3                          # partie qui commence à l'âge 3 (menu « Âge de départ » : 1 à 3 ; 4 en ligne de commande seulement)
$GODOT --path game --load rapide                                      # reprend la sauvegarde rapide (F5 en partie, F9 pour la recharger), ou --load FICHIER.kdsave
$GODOT --path game --selftest /tmp/autotest.png                       # joue les contrôles, vérifie, capture
$GODOT --path game --resolution 1280x720 --selftest /tmp/a.png        # idem dans la plus petite résolution supportée
$GODOT --path game --selftest /tmp/a.png --selftest-only age2,age3    # seulement ces sections (age1 ~57 s, age2 ~54 s, age3 ~22 s, age4 ~52 s) ; la ligne AUTOTEST dit « partiel »
$GODOT --path game --theatre galaxy --players 4 --seed 2                 # bac à sable des quatre cartes, la vraie galaxie ouverte à chacun (2 à 8 joueurs)
$GODOT --path game --galaxyshots /tmp/galaxie --players 8 --seed 1    # captures du plateau de la galaxie : arrivée, à demi explorée, révélée, trou noir
$GODOT --path game --teamcheck /tmp/equipes                          # partie à 4 (2v2 ; --teams 4v4, --players 4, --map lakes) : alliés, liste des joueurs, fin
$GODOT --path game --menu setup --teams 3v3 --screenshot /tmp/m.png   # page du menu (home, setup, settings) pour une capture
$GODOT --path game --endcheck /tmp/fin                                # joue une partie jusqu'au bout, vérifie et capture l'écran de fin
$GODOT --path game --watch --scenario orbite --players 4              # mode spectateur (menu « Regarder une partie », Regarder.command) : IA partout, action à x1, temps morts x16-x32, cartes d'explication, frise, intentions des IA, B note QA ; --all-reading, --no-explain, --reading-speed 2
$GODOT --path game --watchcheck /tmp/spectateur                      # partie regardée depuis fin-age1 : touches, caméra qui passe seule sur l'orbite, frise, note QA, fluidité à x16 et x32 (lignes WATCHPERF), captures (~2 min)
$GODOT --path game --workercheck /tmp/ouvriers                        # 5 ouvriers envoyés sur un arbre : répartition vérifiée, captures forêt et dépôt
$GODOT --path game --theatre test --perf 25 --perf-from 2 --perf-units 500   # temps par image avec deux armées de 500 unités qui se battent sur la Terre (--perf-select [alt] : la première armée sélectionnée, alt : toutes ses portées)
$GODOT --path game --readcheck /tmp/lisibilite                      # lisibilité du combat : cercles de portée, fiche d'unité, infobulle, verdict sur la cible, combat chargé ; contrôles et captures (Alt maintenu en partie : toutes les portées)
$GODOT --path game --combatcheck /tmp/combat                        # postures, obus et zone d'impact : une ligne (défensif, tenir, artillerie) face à une colonne serrée ; contrôles et captures (~40 s)
$GODOT --path game --autoplay --fast 12 --sim-seconds 180 --screenshot /tmp/3min.png
game/tools/captures.sh /tmp/captures                                  # toute la série de captures de contrôle
tools/lock.sh godot game/tools/mapshots.sh /tmp/cartes                # refait les vignettes du choix de carte (game/assets/ui/maps), vues choisies dans game/tools/mapshots.py
$GODOT --path game --menu cartes --map desert --screenshot /tmp/c.png # grille du choix de carte (--menu setup|heberger --map TYPE|random : la carte affichée)
$GODOT --path game --menu pays --nation japan --screenshot /tmp/p.png # écran de choix de nation sur la fiche de ce pays (Ui/Menu/NationPicker, fiches lues de src/Sim/Content/NationSheet et NationGuide)
$GODOT --path game --gallery worker --screenshot /tmp/worker.png      # planche d'un modèle 3D (aussi : all, lineup, --anim)
$GODOT --path game --gallery styles --screenshot /tmp/styles.png      # styles régionaux des bâtiments (essai : hq, housing) ; en partie : --theatre test --reveal --style-nations usa,china --styleshots /tmp/s.png
art/build.sh worker                                                   # régénère game/assets/models/worker.glb avec Blender
$GODOT --path game --host [PORT] --name Hugo                          # héberge une partie réseau (47800), la lance dès qu'un invité arrive ; réglages : --seed, --map, --net-bots N, --level, --coop, --max-age, --guests N
$GODOT --path game --join 127.0.0.1:47800 --name Ami                  # rejoint une partie réseau
$GODOT --path game --host [PORT] --net-resume FICHIER.kdsave          # reprend une sauvegarde réseau d'hôte dès que ses invités sont revenus
$GODOT --path game --join FICHIER.kdsave                              # reprend sa place depuis une sauvegarde réseau d'invité (hôte, siège et jeton) ; --net-saves DOSSIER : sauvegardes réseau ailleurs que dans user://
$GODOT --path game --menu heberger|rejoindre --screenshot /tmp/m.png  # pages Multijoueur pour une capture
game/tools/nettest.sh /tmp/nettest 120 40                             # deux jeux en réseau sur localhost, IA à chaque siège, coupure et reconnexion de l'invité à 40 s, aucune désynchronisation attendue (HOST_ARGS="--net-bots 1" pour des IA en plus)
GUESTS=3 QUIT_AT=70 RESUME=60 HOST_ARGS="--max-age 4 --scenario galaxie --net-bots 1" game/tools/nettest.sh /tmp/nettest4 120 40   # quatre jeux : coupure du 1er invité, le dernier ferme son jeu et revient par sa sauvegarde, puis l'hôte reprend la partie sauvegardée avec trois nouveaux invités (~1 min 20 s)
GUESTS=3 QUIT_AT=70 RESUME=40 game/tools/nettest.sh --online /tmp/nettest-en-ligne 120 40   # la même chose par le serveur en ligne (lancé en local ; SERVER_URL=... pour un serveur déjà lancé)
$GODOT --path game --server http://127.0.0.1:8080 --online-host                # partie en ligne listée sur ce serveur ; --online-join [ID] pour rejoindre (la première partie ouverte sans ID)
dotnet run --project src/Server -- --urls http://127.0.0.1:8080                # serveur de parties en ligne en local (image Docker : docs/serveur-en-ligne.md)
dotnet run --project src/Headless -c Release -- --relay-ping http://127.0.0.1:8080   # latence ajoutée par le serveur en ligne
tools/export-mac.sh                                                   # exporte game/export/macos/Kardashev.zip (signé ad hoc) et vérifie qu'il se lance et joue en réseau
tools/export-release.sh                                               # les archives d'une release (Mac universel, Mac par processeur, Windows) dans game/export/release, comme la CI
tools/sign-mac.sh game/export/release/Kardashev-macos*.zip            # signe Developer ID, notarise et agrafe les archives Mac, comme le job sign-mac (clé API : docs/distribution.md ; --sign-only sans notariser)
$GODOT --path game --updatecheck /tmp/maj                             # mise à jour jouée sur un manifeste local signé : bandeau du menu et du Multijoueur, installation, captures
```

Jouer en réseau, distribution à un ami et Gatekeeper : `docs/jouer-en-reseau.md` ; conception : `docs/design/conception-reseau-v1.md`.
Releases, version du jeu (`v2026.12.11-1a3594f`, `<sha>-dev` en local) et mise à jour automatique : `docs/distribution.md`.

La boucle de match passe par `ICommandChannel` (`game/scripts/Match`) : la couche réseau lockstep s'y branche à la place de `LocalCommandChannel`.
Le seul passage float vers `Fix` du client est `SimBridge.ToFix`.

Hugo travaille sur ce Mac pendant que les agents testent : un lancement d'agent ne doit jamais lui prendre le focus clavier ni passer devant ses fenêtres.
- Tout lancement de Godot par un agent ou un script passe par `tools/godot.sh` (`tools/lock.sh godot` le substitue au binaire Godot, et `game/tools/*.sh` l'utilisent par défaut).
  Il charge dans Godot `tools/nofocus/nofocus.m` (compilé à la première utilisation) : l'application n'est jamais activée, sa fenêtre s'ouvre derrière les autres et elle est quand même dessinée (captures identiques).
  Il pose aussi `KARDASHEV_NO_REPLAY=1`, et refuse de lancer une fenêtre s'il ne peut pas garantir l'absence de focus (bibliothèque non compilable, binaire qui refuse l'injection).
  Le binaire Godot lancé directement, lui, prend le focus dès sa création, avant tout script : `game/scripts/BackgroundRun.cs` ne fait que le rendre ensuite.
- `--headless` : aucune fenêtre du tout, et tout tourne (autotest complet, contrôles d'interface, réseau, sauvegardes, replays) sauf les captures, sautées avec « capture sautée (sans fenêtre) » (`game/scripts/NoWindow.cs`).
  C'est le mode par défaut de `tools/verify.sh quick` et de `game/tools/nettest.sh` ; une fenêtre ne sert qu'aux captures (`verify.sh full`, `VERIFY_WINDOW=1`, `--screenshot`, les `--*check` dont on regarde les images).
  Ce que `--headless` ne contrôle pas : l'image elle-même (shaders, modèles, éclairage, captures à regarder) et la disposition du clavier (sans fenêtre, les touches sont en QWERTY ; fenêtré, celle d'Hugo, AZERTY) ; `verify.sh full` contrôle les deux avant de rendre.
  À l'inverse, le défilement réel par le bord de l'écran ne joue que sans fenêtre (une fenêtre sans focus le saute).
- Les lancements automatiques sont aussi muets et s'ouvrent sur un écran autre que l'écran principal (`BackgroundRun.cs`).
  `KARDASHEV_FOREGROUND=1` les remet au premier plan, avec le son.
  Un lancement sans focus saute le contrôle du défilement par le bord de l'autotest : c'est attendu.

## Travailler à plusieurs agents

- Chaque agent travaille dans son worktree (`.claude/worktrees/`), commite localement, ne pousse jamais ; l'intégrateur fusionne dans `main`.
- Les conflits viennent presque toujours de `game/scripts/Ui/Hud.cs`, `game/scripts/Game/SelfTest.cs`, `art/lib/kit.py` et `art/lib/palette.py` : y faire des ajouts localisés, et après une fusion de `kit.py`, vérifier qu'aucune fonction n'a perdu de lignes.
- Définition de « fini » : build sans avertissement, `dotnet test Kardashev.slnx` vert, `--selftest` OK en 1600x900 et 1280x720, chaque capture regardée, et une revue adverse par un sous-agent avant de rendre.
- Vérifier avec `tools/verify.sh` : `quick <sections touchées>` pendant le travail, `full` une fois avant de rendre ; recopier la ligne `VERIFY` dans le rapport (elle porte le commit vérifié et dit `+modifs` s'il restait des fichiers non commités, nouveaux compris).
- Un worktree neuf n'a besoin d'aucun cache : le build complet prend ~2 s et le jeu ne réimporte rien (mesuré le 09/12/2026).
- Plusieurs agents partagent ce Mac : tout selftest, `--endcheck` ou dotnet test lancé à la main passe par `tools/lock.sh` ; ne jamais `pkill` ni tuer un processus qu'on n'a pas lancé.
- Une partie solo écrit son replay dans `user://replays` (les vraies parties d'Hugo) : un agent lance le jeu par `tools/lock.sh godot`, qui pose `KARDASHEV_NO_REPLAY=1`.
- Règle de fusion de l'intégrateur : si `/tmp/kardashev-verify/<worktree>/last-verify` est une ligne `VERIFY full OK` sans `+modifs`, que son commit est la pointe de la branche (`git rev-parse --short <branche>`) et que `git merge --ff-only <branche>` réussit : rien à relancer, c'est l'arbre déjà vérifié.
- Toute autre fusion (vraie fusion, même sans conflit) : `tools/verify.sh full`, car un changement de simulation d'un côté peut casser un contrôle client de l'autre.
- Pour rendre l'avance rapide possible, l'agent fusionne `main` dans sa branche juste avant son dernier `full`.
- Un `verify.sh full` sur `main` au moins une fois par vague, et toujours pour déclarer un âge fini.
- Le dossier `_sessions/` (ignoré par git) contient l'état de la session en cours, les rapports et les décisions d'Hugo : le lire avant de reprendre un sujet.
- La feuille de route `docs/ROADMAP.md` dit l'ordre des chantiers et leur état : chaque lot y correspond à une ligne, l'intégrateur la tient à jour.
- Les documents de conception dans `docs/design/` : `GDD.md` d'abord, puis les rapports thématiques (`design-ia.md`, `design-critique-sociale.md`, `direction-artistique.md`, les `rapport-*.md` des agents).
- Les noms de personnes réelles (génies parodiques) vivent tous dans `src/Sim/Content/RealWorldNames.cs`.
- Une civilisation est un fichier, `src/Sim/Content/GameContent.Nation.<Clé>.cs`, et une ligne du tableau `Civilisations` (`GameContent.Nations.cs`) ; contrat et étapes : `docs/design/civilisations/GABARIT.md`.

## Conventions

- Code en anglais, textes affichés au joueur en français.
- Fonctions courtes, commentaires rares : seulement le pourquoi que le code ne dit pas.
- Chaque mécanique de jeu ajoutée à `src/Sim` vient avec un test de scénario dans `src/Sim.Tests`.
- Jamais le tiret long (em dash) dans les textes : un tiret simple.
