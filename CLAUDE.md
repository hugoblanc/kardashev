# Kardashev - RTS de bâtisseur, de nos jours vers le futur

Genre « Age of Empires », mais les âges suivent l'échelle de Kardashev (civilisation ~0.7 aujourd'hui, puis planétaire, stellaire, galactique).
On joue un pays réel, des « génies » débloquent des bonds technologiques, et un axe éthique (écologie, cohésion sociale) donne des bonus aux civilisations vertueuses sans empêcher une civilisation prédatrice de gagner.
Le design vit dans `docs/design/` : `GDD.md` fait référence et tranche entre les quatre rapports détaillés.

## Architecture

| Dossier | Rôle |
| --- | --- |
| `src/Sim` | Simulation pure C#, déterministe, sans dépendance à Godot. Toute la règle du jeu est ici. |
| `src/Bots` | IA adverses. Elles lisent la simulation et produisent des `Command`, comme un joueur humain. |
| `src/Headless` | Matchs bot contre bot en console : la boucle de test rapide (économie, équilibrage, perfs). |
| `src/Sim.Tests` | Tests xUnit : scénarios, déterminisme, garde-fous. |
| `game/` | Client Godot 4.7 (.NET) : rendu 3D, interface, entrées. Il ne fait que traduire des clics en `Command` et afficher l'état. |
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

## Tester sans services externes

Pas d'authentification, de serveur, de compte ni de paiement tant que le jeu n'en a pas besoin.
Le réseau passe par une interface de transport avec une implémentation en mémoire pour les tests.
On vérifie le jeu en headless d'abord, l'image ensuite.

## Commandes

Le SDK .NET 10 est installé dans `~/.dotnet` (pas dans le PATH par défaut) :

```sh
export PATH="$HOME/.dotnet:$PATH" DOTNET_ROOT="$HOME/.dotnet" DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build Kardashev.slnx
dotnet test src/Sim.Tests
dotnet run --project src/Headless -c Release -- --seed 1 --minutes 30        # un match commenté minute par minute
dotnet run --project src/Headless -c Release -- --games 20 --minutes 40       # 20 matchs, taux de victoire
dotnet run --project src/Headless -c Release -- --games 40 --profiles virtuous,predator  # profils de bot, camps alternés
```

Godot .NET : `/Applications/Godot_mono.app/Contents/MacOS/Godot` (version 4.7.2, lancer avec `DOTNET_ROOT` exporté).

Client (`game/`), à lancer depuis la racine du dépôt après `dotnet build game/Game.csproj` :

```sh
GODOT=/Applications/Godot_mono.app/Contents/MacOS/Godot
$GODOT --path game                                                    # menu principal
$GODOT --path game --autostart --seed 3 --nation china                # partie directe
$GODOT --path game --selftest /tmp/autotest.png                       # joue les contrôles, vérifie, capture
$GODOT --path game --autoplay --fast 12 --sim-seconds 180 --screenshot /tmp/3min.png
game/tools/captures.sh /tmp/captures                                  # toute la série de captures de contrôle
$GODOT --path game --gallery worker --screenshot /tmp/worker.png      # planche d'un modèle 3D (aussi : all, lineup, --anim)
art/build.sh worker                                                   # régénère game/assets/models/worker.glb avec Blender
```

La boucle de match passe par `ICommandChannel` (`game/scripts/Match`) : la couche réseau lockstep s'y branche à la place de `LocalCommandChannel`.
Le seul passage float vers `Fix` du client est `SimBridge.ToFix`.

## Conventions

- Code en anglais, textes affichés au joueur en français.
- Fonctions courtes, commentaires rares : seulement le pourquoi que le code ne dit pas.
- Chaque mécanique de jeu ajoutée à `src/Sim` vient avec un test de scénario dans `src/Sim.Tests`.
- Jamais le tiret long (em dash) dans les textes : un tiret simple.
