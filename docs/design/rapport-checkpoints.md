# Rapport : points de départ et sauvegardes

Demande d'Hugo : gagner du temps avec des checkpoints, sans refaire tout le début de partie pour arriver au Centre spatial.
Ça sert à Hugo pour tester et aux agents pour leurs autotests et leurs captures.

## 1. Points de départ nommés (`--scenario`)

La partie démarre directement dans un état avancé, construit dans `src/Sim` au tick 0.

| Clé | Contenu (pour chaque joueur, adversaire compris) |
| --- | --- |
| `debut` | Départ normal : Centre de gouvernement et cinq ouvriers (valeur par défaut). |
| `eco` | Vers 8 minutes : 16 ouvriers au travail (fermes, minerai, bois), 1 logement, 2 fermes, 1 mine près du minerai, 2 parcs solaires, 1 centre d'affaires, stock 400/400/300. |
| `militaire` | `eco` plus 2 logements, 1 parc solaire, Base militaire, Complexe industriel, 18 ouvriers, 8 fantassins, 2 blindés, 2 drones, stock 600/600/400. |
| `spatial` | `militaire` plus Centre spatial, Fusion compacte et Lanceurs réutilisables recherchés, 3 centrales à fusion (425 MW, 95 % d'énergie propre), génie prêt à accueillir, stock 1000/3000/3000. |
| `fin-age1` | `spatial` avec le génie accueilli, 3 satellites lancés et le Projet planétaire en cours chez chacun (3 minutes), stock 1000/1000/1000. |

Avec `spatial`, il suffit d'accueillir le génie (300 Crédits) et de lancer 3 satellites (90 s) pour pouvoir démarrer le Projet planétaire (voie Transition, payée par le stock), soit moins de 2 minutes de jeu.

### Fonctionnement

- `MatchSetup.Scenario` (clé texte) fait partie des paramètres de la partie : il est encodé dans le protocole réseau et dans les replays (`ProtocolVersion` passe à 4, format de replay à 3).
- Le catalogue est dans `src/Sim/Scenarios/ScenarioDef.cs` (`ScenarioCatalog`) ; chaque étape reprend la précédente avec `with`.
- La construction de l'état est dans `src/Sim/Simulation.Scenario.cs`, appelée à la fin de `Simulation.Create`.
- Les bâtiments sont posés au plus près du QG (la mine au plus près du minerai), avec une case libre tout autour pour les chemins.
- Le placement se calcule dans un repère miroir (origine au coin du QG, axes vers le centre de la carte), comme le kit de départ du générateur de carte : les deux bases sont l'image exacte l'une de l'autre, vérifié par un test sur 5 graines et 4 scénarios.
- Les ouvriers sont mis au travail par le même chemin qu'un clic droit (`AssignInteraction`) : 3 par ferme, puis le minerai, puis la forêt.
- Aucun float, aucun aléatoire : le garde-fou anti-float passe, et un test vérifie que deux créations donnent la même empreinte, avant et après 30 s de jeu.
- Un stock de départ plus grand dans le contenu (`--rich`, selftest) l'emporte sur celui du scénario.
- Une clé inconnue est refusée (`ArgumentException` dans la simulation, avertissement et repli sur `debut` dans le client, code de sortie 2 dans Headless).

### Commandes

- Client : `--scenario NOM` (avec `--autostart`, `--autoplay`, `--selftest`, `--endcheck`).
- Headless : `--scenario NOM` pour les matchs commentés, `--series`, `--bots`, l'hôte réseau et `--save-bench`.
- Menu : non fait.
  L'agent menu-multi réécrit entièrement `MainMenu.cs` et `MatchOptions` (sièges, carte, `MatchSetupPanel`) : ajouter un choix au menu actuel aurait produit un conflit garanti pour rien.
  À faire après sa fusion : une liste déroulante « Point de départ » dans `MatchSetupPanel` qui remplit `MatchOptions.Scenario` (les noms affichables sont `ScenarioDef.Name` et `Description`), et un bouton « Reprendre » sur l'accueil qui appelle `Main.LoadSave(QuickSave.QuickPath)` quand le fichier existe.

## 2. Sauvegarde et reprise

Une sauvegarde est le replay de la partie : paramètres, graine, point de départ et journal des commandes, plus les options du client (niveau et posture des bots, options de test).
Le code réutilise `src/Net/Replays` : `ReplayRecorder` enregistre maintenant aussi une partie solo, `ReplayPlayer.CatchUp` rejoue jusqu'au tick sauvegardé, et `SaveGame` (nouveau) ajoute l'en-tête d'options, l'écriture atomique (fichier temporaire puis renommage) et la vérification.

- F5 en partie : sauvegarde rapide dans `user://saves/rapide.kdsave` (message en jeu avec l'heure de partie).
- F9 en partie : recharge cette sauvegarde (message si elle n'existe pas).
- `--load rapide` ou `--load FICHIER` : reprend une sauvegarde au lancement.
- Au chargement, la partie est rejouée sans rendu jusqu'au tick sauvegardé, puis l'empreinte `ComputeHash` est comparée à celle enregistrée : en cas d'écart, ou si le contenu du jeu a changé depuis la sauvegarde, la reprise est refusée avec la raison et l'écran courant reste affiché.
- Les bots réfléchissent à nouveau pendant le rejeu (leurs ordres sont jetés, le journal les contient déjà) : ils reprennent avec leur mémoire.
  Un test le prouve : après rechargement, une minute de plus donne la même empreinte que la partie d'origine.
- Les statistiques de l'écran de fin sont reconstruites pendant le rejeu.
- Une deuxième sauvegarde après une reprise contient tout l'historique depuis le tick 0.
- Sauvegarde refusée en réseau et après la fin de la partie.

### Temps de rechargement mesurés

Mesures `dotnet run --project src/Headless -c Release -- --save-bench --minutes 30` sur le Mac d'Hugo, rejeu complet compris :

| Partie | Fichier | Rechargement |
| --- | --- | --- |
| 30 min, bots faciles | 47 Kio | 0,5 à 0,6 s |
| 15 min, bots difficiles (fin par victoire) | 256 Kio | 0,5 à 0,7 s |
| 17 min depuis `militaire`, bots normaux | 167 Kio | 0,8 à 2 s selon les essais |
| 1 min de selftest, dans le client | - | 44 ms |

Une partie de 30 minutes se recharge donc en moins d'une seconde, et en quelques secondes au pire avec beaucoup d'unités : pas besoin d'optimiser maintenant.
Piste si les parties longues avec de grosses armées deviennent lentes à recharger (non réalisée) : enregistrer dans la sauvegarde un instantané complet de l'état tous les N minutes (sérialisation de `Simulation`) et ne rejouer que depuis le dernier, au prix d'un format d'état à maintenir ; les bots repartiraient alors sans mémoire.

### Limites connues

- Le brouillard de guerre ne se souvient plus des zones explorées avant la reprise, ni du dernier état vu des bâtiments ennemis : seul ce qui est en vue au moment de la reprise est affiché.
- Une seule sauvegarde rapide, pas de liste de sauvegardes.
- Après la fusion avec menu-multi, `SaveOptions` (dans `game/scripts/Game/MatchScene.Save.cs`) devra retrouver les sièges et niveaux par siège de la nouvelle `MatchOptions` ; la carte, les nations et le scénario viennent déjà du `MatchSetup` enregistré.

## 3. Selftest

Le selftest testait le Projet planétaire en construisant tout pour les deux joueurs (Fusion compacte, 4 centrales chacun, chaîne jusqu'au Centre spatial adverse, attente de la jauge de génie pendant ~16 minutes de jeu).
Il passe maintenant, après la capture principale, à une nouvelle partie `--scenario spatial` (mêmes options de test) et y joue la course au Projet planétaire.
Il vérifie aussi F5 (fichier écrit dans le dossier des captures, jamais sur la sauvegarde d'Hugo, rejoué au même tick avec la même empreinte) puis F9 (Main remplace la partie par la partie rechargée, en 28 ms).

- Durée du selftest en 1600x900 : 63,6 s avant, 39,4 s après.
- 100/100 en 1600x900, 98/98 en 1280x720 (les deux vérifications de défilement aux bords n'existent qu'en 1600x900, comme avant).
- `--endcheck` OK, `dotnet test` vert (Sim 106 + 1 ignoré, Net 33), build sans avertissement.

## Revue adverse

Rapport : `_sessions/2026-12-07-rts-futuriste-mvp/revue-checkpoints.md` (11 constats, aucun grave).
Corrigés :

- Les points de départ entrent dans l'empreinte du contenu (`ContentFingerprint`) : deux versions qui ne diffèrent que par un scénario sont refusées au salon au lieu de se désynchroniser (l'armée passe en `ArmyGroup` pour être vue par la réflexion).
- Fichier de sauvegarde abîmé ou hostile : tout échec de reprise est rattrapé (l'écran courant reste, message en français), le tick final est plafonné à 24 h de jeu et le nombre de ticks enregistrés est borné par la taille du fichier.
- `fin-age1` annonce au premier tick l'arrivée du génie et le lancement des Projets planétaires : l'alerte rouge et les moments clés de l'écran de fin apparaissent.
- Le selftest presse maintenant F9 (chemin client complet de la reprise).
- Un scénario inconnu reçu du réseau est refusé au décodage ; un génie n'est pas marqué accueilli pour une nation qui n'en a pas ; F9 refusé en réseau ; `Main.Restart` branche le retour au menu.

Écartés : l'égalité de `fin-age1` (décision ci-dessous), les ordres cliqués dans la même image que F5 (perte d'une image, sans effet sur la justesse), l'absence de message pendant le rechargement (moins d'une seconde), `--perf` sans `--scenario` et les paramètres inutilisés d'`OpenGround` (code d'un autre périmètre).

## Décisions à remonter à Hugo

- `fin-age1` démarre le Projet planétaire chez les deux joueurs au même tick : sans attaque, ils finissent au même tick et la simulation donne la victoire au joueur 0 (ordre des joueurs).
  C'est une égalité de règle préexistante (deux projets achevés au même tick), révélée par ce point de départ ; à trancher (égalité, ou départ décalé).
- Les techs données par un point de départ ne comptent pas comme « choix éthiques » sur l'écran de fin (elles n'ont pas été choisies).
