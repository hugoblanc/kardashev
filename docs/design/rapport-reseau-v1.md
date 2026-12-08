# Rapport - multijoueur réseau v1

Objectif : jouer une vraie partie entre deux Mac sur le wifi d'un coworking, robuste aux coupures, sans serveur ni compte.
Conception : `docs/design/conception-reseau-v1.md`.
Mode d'emploi pour Hugo et son ami : `docs/jouer-en-reseau.md`.

## Ce qui est livré

- Protocole 7 dans `src/Net` : jeton de siège, reconnexion avec historique rejoué, siège tenu en pause ou joué par l'IA, échange des dumps après une désynchronisation, découverte LAN en UDP broadcast.
- Rien n'a changé dans `src/Sim` ni dans `src/Bots` : le déterminisme et les replays de référence sont intacts.
- Menu « Multijoueur » (`game/scripts/Ui/MultiplayerPanel.cs`) : nom du joueur, « Héberger une partie » (adresse à donner, joueurs connectés, réglages, Lancer) et « Rejoindre une partie » (parties trouvées, saisie `IP:port`, réglages de l'hôte pendant l'attente).
- Le menu propose aussi « Reprendre la partie réseau sauvegardée » chez l'hôte et « Revenir dans la partie en cours » chez l'invité.
- En partie (`game/scripts/Net/NetMatchController.cs`) : bandeau d'attente, dialogue de l'hôte après 45 s d'absence (attendre encore, continuer contre l'IA, quitter), reconnexion automatique de l'invité toutes les 2 s, pause et diagnostic écrit en cas de désynchronisation, sauvegarde automatique toutes les 30 s.
- Lancement sans clic : `--host [PORT]`, `--join ADRESSE:PORT`, `--name`, `--net-bots`, `--coop`, `--guests`, et le test automatique `--nettest` (une IA joue chaque siège, état final comparé, coupure simulée avec `--nettest-drop-at`).
- `game/tools/nettest.sh` lance deux jeux Godot reliés par localhost et ne tue que ses propres processus.
- `tools/export-mac.sh` exporte `game/export/macos/Kardashev.zip` (universel, signé ad hoc) et le vérifie.

## Vérifications

- Build sans avertissement (`Kardashev.slnx` et `game/Game.csproj`).
- `dotnet test` : Net.Tests 81/81 verts, dont 12 tests de reconnexion, 4 de découverte et 4 en vrai TCP.
- Sim.Tests : 365 verts, 2 ignorés, 3 rouges, tous des `SkirmishBotTests` d'orbite confiés à l'agent bots (`The_fleet_does_not_strike_a_shielded_dock`, `A_bot_that_loses_the_earth_comes_back_to_it`, `A_bot_that_loses_its_dock_comes_back_to_the_orbit`).
- Selftest Godot OK en 1600x900 et en 1280x720.
- Test réseau à deux clients sur localhost, sans désynchronisation :
  - 60 s de jeu avec coupure de l'invité à 20 s : reconnecté, historique rejoué en 14 ms, même empreinte au tick 1200 ;
  - 180 s avec une IA en plus chez l'hôte et coupure à 60 s : même empreinte au tick 3600 ;
  - après fusion de main, 150 s avec une IA et coupure à 50 s, puis 90 s avec coupure à 30 s : même empreinte des deux côtés.
- Application exportée : elle se lance, affiche le menu, et deux copies de l'application jouent ensemble 30 s en réseau avec la même empreinte finale.
- Captures regardées et copiées dans `_sessions/2026-12-07-rts-futuriste-mvp/captures/` : `reseau-heberger-*.png`, `reseau-rejoindre-liste-*.png` (partie trouvée par broadcast) et `reseau-rejoindre-*.png` (connecté, réglages de l'hôte affichés), en 1600x900 et 1280x720.

## Pièges trouvés en route

- La signature ad hoc écrite par Godot porte des droits que macOS refuse : le noyau tue l'application au lancement (code 137, sans message).
  Le script re-signe avec `codesign --force --deep --sign -`, sans runtime renforcé.
- L'export .NET de Godot exige `game/Game.sln` ; le dépôt n'a que `Kardashev.slnx` à la racine.
  Le script crée ce fichier pour l'export puis le retire, sinon `dotnet build` dans `game/` trouverait deux projets.
- L'export en ligne de commande génère des `.uid` et `.import` que `main` ne suit pas : ils sont restés hors des commits.
- Sur ce Mac, sept ponts réseau virtuels (`bridge100` à `bridge106`) passaient avant le wifi : l'hôte montre maintenant d'abord l'adresse de la route par défaut, sans les ponts.

## Revue adverse

Rapport : `_sessions/2026-12-07-rts-futuriste-mvp/revue-reseau-v1.md`.
Aucun bloquant pour l'usage visé ; les cinq exigences de sécurité sont tenues (messages bornés, rien d'exécuté, fichiers seulement sous `user://`, aucune donnée personnelle, `src/Sim` intact).

Corrigé :

- Important 1, saturation de l'hôte par des connexions muettes : une connexion sans `Hello` est fermée après 10 s au salon, trois connexions au plus par adresse (sauf localhost), et la fermeture de l'hôte attend 2 s au total au lieu de 2 s par connexion (64 s mesurées avant). Testé.
- Important 2, « Attendre encore » sans effet après 45 s : la durée d'absence est lue au moment du clic, et l'attente supplémentaire est remise à zéro au retour du joueur.
- Retour d'un joueur : l'hôte voit « X est revenu dans la partie ».
- Grâce de silence après une reconnexion ramenée de 120 s à 30 s, et la même grâce à la reprise d'une sauvegarde réseau.
- Sauvegarde de l'invité dès la première seconde (jeton de la bonne partie), effacée s'il quitte après un refus de l'hôte.
- Lancement raté chez l'hôte : le salon reste ouvert et le port libéré.
- Connexion de reprise fermée si l'invité retourne au menu.
- Historique reçu vérifié avant d'être rejoué : 24 h de jeu au plus, ordres décodables ; un lancement impossible ramène au menu avec la raison au lieu d'une exception.
- Dump de désynchronisation borné à 3 Mo, sous la file de 4 Mo ; écriture du diagnostic protégée contre un disque plein.
- Découverte : deux parties au plus par adresse, pour qu'une machine ne puisse pas remplir la liste. Testé.
- Les tests de découverte n'émettent plus sur le wifi (localhost seulement, nom « Test »), et un test sans `Assert` en a maintenant un.
- Application exportée : App Nap désactivé (`NSAppSleepDisabled`), pour qu'un hôte à la fenêtre masquée continue de répondre.
- Deux phrases fausses de la conception corrigées.

Écarté :

- Renouveler le jeton à chaque reconnexion : si le message de reprise se perd, le joueur ne pourrait plus jamais revenir, et un attaquant capable d'écouter le wifi peut de toute façon injecter des ordres.
- Bouton « Exclure » au salon : l'hôte voit qui est connecté et peut fermer le salon ; à faire si on joue à plus de deux.
- Reprise d'une sauvegarde à trois humains ou plus : les invités sont assis par ordre d'arrivée ; sans effet à deux.
- Un `Rejoin` reçu au salon est refusé avec un texte qui dit maintenant de passer par « Rejoindre une partie » ; la reprise automatique par `Hello` reste à faire.
- Envois synchrones de l'historique et du dump : 9 Ko d'historique mesurés pour 33 min, sans effet aujourd'hui.

## Ce qui n'a pas pu être vérifié ici

- Deux vrais Mac sur un vrai wifi : tout a tourné sur une seule machine (localhost et transport en mémoire avec latence, gigue, perte et coupures).
- Les fenêtres de macOS sur le Mac de l'ami : Gatekeeper sur un fichier reçu, autorisation « Réseau local », coupe-feu.
  Elles sont décrites dans `docs/jouer-en-reseau.md` d'après le fonctionnement connu de macOS, pas observées.
- Le partage de connexion d'un iPhone et Tailscale : non testés, décrits comme solutions de repli.
