# Réseau v1 - conception

But : une vraie partie entre deux Mac sur le wifi d'un coworking, robuste aux coupures, sans serveur ni compte.
Périmètre : 2 humains (jusqu'à 4), des IA en plus qui tournent chez l'hôte, la même version du jeu des deux côtés.
Le code vit dans `src/Net` (protocole, lockstep, lobby, découverte) et `game/scripts/Net` (menu et pilotage d'une partie) ; rien dans `src/Sim`.

## Topologie

- Étoile : l'hôte écoute en TCP (port 47800, ou un port libre si pris), chaque invité se connecte à lui.
- L'hôte fait autorité sur le lobby : il attribue les sièges, les réglages, la graine, et lance la partie.
- Pendant la partie, chaque machine fait tourner toute la simulation (lockstep) : seuls les ordres circulent, l'hôte les relaie aux autres invités.
- Les IA d'un siège tournent sur la machine de ce siège (celles de l'hôte chez l'hôte) et envoient leurs ordres comme un joueur.

## Découverte et connexion

- L'hôte annonce sa partie une fois par seconde en UDP broadcast sur le port 47801 (`GameAnnouncement`, 512 octets au plus : nom choisi par le joueur, port, nombre de joueurs, version).
- « Rejoindre » écoute ces annonces et liste les parties ; une partie d'une autre version est affichée grisée.
- On peut toujours saisir `IP:port` à la main : c'est le chemin quand le wifi bloque le broadcast ou isole les appareils.
- « Héberger » affiche l'adresse de la route par défaut en premier, puis les autres (Tailscale compris), sans les ponts virtuels.

## Poignée de main

- L'invité envoie `Hello` : version du protocole (8), empreinte du contenu (`ContentFingerprint`), version de build de la simulation (`SimBuild`, qui contient le commit), son nom.
- Au moindre écart, l'hôte répond `Reject` avec un message en français qui dit quoi faire (« Version du jeu différente (hôte …, vous …). Les deux joueurs doivent avoir la même version du jeu. »), puis ferme.
- Le `Start` porte la partie complète (réglages, graine, sièges) et un jeton de siège aléatoire de 64 bits, propre à chaque invité.

## Délai d'entrée adaptatif

- Un ordre donné au tick T s'exécute à T + délai, le temps qu'il arrive partout.
- Le délai suit le pire aller-retour des 8 derniers pings (un toutes les 500 ms) : délai = ceil(RTT / 50 ms) + 1, borné entre 2 et 12 ticks (100 à 600 ms).
- Sur un wifi correct (RTT 10 à 40 ms) on joue à 2 ticks ; un pic de latence fait monter le délai au lieu de saccader.

## Pertes et latence du wifi

- TCP gère la perte et l'ordre ; le lockstep attend les ordres manquants au lieu de deviner.
- Le client rattrape un retard en jouant jusqu'à 4 ticks de plus par image, sans accélérer le temps affiché.
- Les tests (`src/Net.Tests`) passent sur un transport en mémoire avec latence, gigue, perte, coupures et reconnexion.

## Pause automatique

- Un pair silencieux 10 s (pas de ping) est considéré perdu, même si TCP ne l'a pas vu (Mac en veille, wifi coupé).
- Chez l'hôte, le siège d'un invité perdu est tenu : la simulation s'arrête au tick où il manque ses ordres, ce qui fait la pause pour tout le monde.
- Un bandeau dit « En attente de X… » ; chez l'hôte, un dialogue indique le temps restant avant de pouvoir continuer sans lui.

## Reconnexion

- L'invité qui perd l'hôte réessaie seul toutes les 2 s, avec son siège et son jeton (`Rejoin`).
- L'hôte vérifie version, empreinte, siège et jeton, remplace l'ancienne connexion, et envoie `Resume` : un instantané de l'état au tick courant avec son hash, et l'historique complet des ordres, le tout compressé (GZip, 64 Mo décompressés au plus), découpé en morceaux de 64 Ko.
- L'invité charge l'instantané, vérifie son hash, et reprend la partie au tick courant sans rien rejouer.
- Si l'instantané ne peut pas servir (autre version du jeu, abîmé, hash différent), l'invité rejoue l'historique depuis la graine, vérifie le dernier point de contrôle de hash, et reprend de même.
- L'historique reste envoyé dans tous les cas : c'est lui que l'invité garde pour ses propres sauvegardes et pour le diagnostic d'une désynchronisation.
- Après 45 s d'absence, l'hôte voit un choix : « Attendre encore », « Continuer contre l'IA » (une IA joue le siège ; le joueur peut le reprendre en revenant), « Quitter (partie sauvegardée) ».
- Un jeton faux, un siège déjà libéré ou un siège abandonné sont refusés avec un message clair.

## Désynchronisation

- Chaque machine envoie le hash de son état tous les 20 ticks (1 s) ; l'hôte compare.
- Au premier écart, la partie se met en pause, chaque machine envoie son dump d'état à l'autre (borné à 3 Mo), et chacune écrit dans `user://reseau/desync-<date>-siegeN/` : `rapport.txt`, l'état de chaque siège et leur diff.
- Le joueur voit un message qui dit où est le diagnostic ; la partie ne peut pas continuer.

## Sauvegarde automatique et reprise

- Toutes les 30 s, chaque machine sauvegarde la partie réseau (`user://saves/reseau-hote.kdsave` chez l'hôte, `reseau-invite.kdsave` chez l'invité) : réglages, ordres, un instantané de l'état, et pour l'invité l'adresse de l'hôte, son siège et son jeton.
- Chez l'hôte, « Reprendre la partie réseau sauvegardée » rouvre le lobby avec la même partie, chargée depuis l'instantané ; l'invité qui revient reçoit l'instantané et l'historique, et reprend son siège.
- Chez l'invité, « Revenir dans la partie en cours » relance la reconnexion après un plantage ou une fermeture.
- La sauvegarde est effacée à la fin normale de la partie.

## Sécurité

- Chaque message est borné à la lecture (`MessageLimits`) : taille de trame, nombre d'ordres, coordonnées, textes ; un message hors bornes coupe le pair.
- Ce qui arrive d'un pair est mis en file dans une limite (4 Mo venant d'un invité) ; l'envoi est synchrone avec un délai de 5 s ; les morceaux d'historique et de dump sont comptés avant d'être acceptés, la décompression est plafonnée.
- Rien de ce qui arrive du réseau n'est exécuté : ce ne sont que des ordres de jeu, validés par la simulation comme ceux d'un joueur local.
- Aucun chemin de fichier ne vient du réseau : les seuls fichiers écrits sont les sauvegardes et diagnostics sous `user://`, avec des noms construits localement.
- Rien de personnel ne part : ni nom de machine, ni compte, seulement le nom saisi dans le menu (32 caractères).
- Une connexion qui ne s'identifie pas en 10 s, au salon comme en partie, est fermée ; trois connexions au plus par adresse du réseau local, et la liste des parties trouvées en garde deux par adresse.
- L'historique reçu à la reconnexion est vérifié avant d'être rejoué : 24 h de jeu au plus, ordres décodables.
- L'instantané reçu est lu avec des bornes partout (nombres d'éléments, indices de contenu, de joueur et de carte, positions sur la carte, valeurs d'énumération), puis son hash est comparé : un instantané abîmé ou incohérent est refusé et l'historique est rejoué à la place.
- Le hash voyage avec l'instantané : il détecte une erreur, pas une falsification. Un instantané forgé avec soin peut donner un état faux mais lisible ; il ne doit pas faire planter la partie (`A_damaged_snapshot_is_refused_cleanly` joue quelques ticks après chaque état abîmé accepté), et l'hôte qui l'envoie peut de toute façon tricher autrement, comme avec les ordres.

## Hors périmètre

- Traversée de NAT et comptes : hors périmètre.
  Pour jouer hors du même réseau, le serveur de parties en ligne (`docs/serveur-en-ligne.md`, `src/Server`) relaie les mêmes messages par WebSocket ; Tailscale reste possible pour une connexion directe.
- Changer d'hôte en cours de partie : si l'hôte quitte, la partie est sauvegardée chez lui et se reprend plus tard.
