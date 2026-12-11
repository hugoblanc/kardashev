# Serveur de parties en ligne

Le serveur permet de jouer depuis n'importe où, sans ouvrir de port ni échanger d'adresse IP.
Un joueur crée une partie en ligne, elle apparaît dans la liste des autres joueurs, ils la rejoignent d'un clic.

## Ce que fait le serveur, et ce qu'il ne fait pas

- C'est un relais avec un salon : chaque partie en ligne est une « salle » qui contient l'hôte et ses invités.
- Il ne fait pas tourner la simulation et ne lit jamais l'état du jeu.
  Il transmet les messages du jeu tels quels, de l'hôte vers un invité et d'un invité vers son hôte, jamais vers une autre salle.
- L'hôte reste un joueur comme en réseau local : les IA tournent chez lui, et le lockstep, la reconnexion, la sauvegarde automatique et la reprise sont exactement ceux du jeu en réseau local.
  Seul le transport change : un WebSocket sur HTTPS au lieu d'une connexion TCP directe.
- Pas de compte, pas de base de données, pas de fichier : tout vit en mémoire, un redémarrage du serveur ferme les parties en cours (les joueurs reprennent depuis leur sauvegarde automatique).
- La liste des parties ne montre que le pseudo de l'hôte et ses réglages (places, mode, carte, âge maximal, version du jeu), jamais une adresse IP.
- Chaque salle a un identifiant interne de 16 caractères tiré au hasard, que le joueur ne voit jamais.
  Il sert à rejoindre la partie depuis la liste, à revenir après une coupure et à reprendre une sauvegarde sans rien saisir.

Code : `src/Server` (ASP.NET Core, .NET 10), protocole partagé avec le jeu dans `src/Net/Relay`, transports du jeu dans `src/Net/Transport/RelayTransport.cs`, tests dans `src/Server.Tests`.

## Déployer sur CapRover

### Une fois : créer l'application

1. Dans le tableau de bord CapRover, « Apps », créer une application, par exemple `kardashev`.
   Ne pas cocher « Has Persistent Data » : le serveur n'écrit rien.
2. Onglet « HTTP Settings » de l'application :
   - « Container HTTP Port » : `8080` (le port sur lequel écoute le serveur dans son image).
   - Cocher « Websocket Support » puis « Save & Update ».
     Sans cette case, NGINX ne transmet pas l'en-tête `Upgrade` et aucune partie ne peut s'ouvrir.
   - « Enable HTTPS » (certificat Let's Encrypt), puis « Force HTTPS by redirecting all HTTP traffic to HTTPS ».
   - Facultatif : un domaine à soi (« Connect New Domain », par exemple `kardashev.exemple.fr`, avec un enregistrement DNS A vers la machine), puis « Enable HTTPS » sur ce domaine.
     Sinon l'adresse est `kardashev.<domaine racine de CapRover>`.
3. Onglet « App Configs » : aucune variable n'est nécessaire.
   Les limites ont des valeurs par défaut raisonnables ; pour en changer une, ajouter une variable d'environnement (voir plus bas).
   Il n'y a aucun secret à configurer.

### À chaque mise à jour : envoyer le code

Depuis la racine du dépôt, sur le commit à déployer :

```sh
deploy/caprover/pack.sh                                     # écrit /tmp/kardashev-server.tar (quelques centaines de Ko)
caprover deploy -t /tmp/kardashev-server.tar -a kardashev   # demande l'adresse de CapRover et le mot de passe la première fois
```

- `pack.sh` ne prend que les fichiers commités de `src/Sim`, `src/Bots`, `src/Net` et `src/Server`, et met `deploy/caprover/captain-definition` à la racine de l'archive.
  Ce fichier dit à CapRover de construire `src/Server/Dockerfile`.
- CapRover construit l'image sur la machine (2 à 3 minutes la première fois), puis remplace le conteneur.
- La CLI s'installe avec `npm install -g caprover`.
  Sans elle : onglet « Deployment » de l'application, « Method 2: Tarball », et envoyer le même fichier `.tar`.
- Pour un déploiement non interactif, CapRover propose un jeton d'application (« Deployment » > « App Token ») à passer par la variable `CAPROVER_APP_TOKEN`, jamais dans un fichier du dépôt.

Le jeu et le serveur n'ont pas besoin d'être de la même version : le serveur relaie sans lire.
Il ne faut le redéployer que quand `src/Net/Relay` ou `src/Server` change.
Si `RelayProtocol.Version` change, le jeu et le serveur doivent être mis à jour ensemble : un jeu d'une autre version reçoit un message clair (« Version du serveur en ligne différente de celle du jeu »).

### Vérifier

- `https://kardashev.exemple.fr/health` répond `ok 0 parties 0 connexions`.
- `https://kardashev.exemple.fr/v1/rooms` répond `[]`, ou la liste des parties ouvertes.
- Dans le jeu : Multijoueur, champ « Serveur » : `kardashev.exemple.fr`, puis « En ligne : créer une partie ».

### Lire les journaux

- Onglet « Deployment » de l'application, « View App Logs », ou sur la machine : `docker service logs srv-captain--kardashev --since 1h`.
- Une ligne par événement utile, sans donnée de partie ni adresse IP ni pseudo : « partie ouverte (3 parties, 7 connexions) », « partie fermée : hôte parti », « serveur plein ».

## Lancer le serveur en local

Avec .NET :

```sh
dotnet run --project src/Server -- --urls http://127.0.0.1:8080
```

Avec l'image Docker, exactement celle que CapRover construit :

```sh
docker build -f src/Server/Dockerfile -t kardashev-server .
docker run --rm -p 8080:8080 kardashev-server
```

Puis dans le jeu, champ « Serveur » : `http://127.0.0.1:8080` (en local, sans HTTPS, il faut écrire `http://`).
En ligne de commande : `--server http://127.0.0.1:8080 --online-host` d'un côté, `--server http://127.0.0.1:8080 --online-join` de l'autre (la première partie ouverte de cette version).

Test de bout en bout, quatre jeux qui jouent par le serveur, coupure, départ et retour d'un invité, reprise de la sauvegarde :

```sh
GUESTS=3 QUIT_AT=70 RESUME=40 game/tools/nettest.sh --online /tmp/nettest-en-ligne 120 40         # serveur local lancé par le script
SERVER_URL=http://127.0.0.1:8080 game/tools/nettest.sh --online /tmp/nettest-en-ligne 120 40     # contre le conteneur
dotnet run --project src/Headless -c Release -- --relay-ping http://127.0.0.1:8080                 # latence ajoutée par le relais
```

## Sécurité et limites

Le serveur est exposé sur Internet.
Ce qui le protège, et la variable de l'application CapRover qui change chaque limite (nom `Relay__` suivi de la propriété, par exemple `Relay__MaxRooms=50`) :

| Protection | Valeur par défaut | Variable |
| --- | --- | --- |
| Parties en même temps | 200 | `Relay__MaxRooms` |
| Joueurs par partie, hôte compris | 8 | `Relay__MaxPlayersPerRoom` |
| Connexions en tout / par adresse IP | 1000 / 16 | `Relay__MaxConnections`, `Relay__MaxConnectionsPerAddress` |
| Parties montrées dans la liste | 50, les plus récentes | `Relay__MaxListedRooms` |
| Demandes de liste par adresse IP | 120 par minute | `Relay__ListRequestsPerMinute` |
| Essais sur une partie qui n'existe pas | 60 par minute et par adresse | `Relay__FailedJoinsPerMinute` |
| Délai pour dire « j'héberge » ou « je rejoins » | 10 s | `Relay__HelloTimeoutSeconds` |
| Partie gardée pour un hôte coupé | 120 s | `Relay__HostGraceSeconds` |
| Partie sans aucun message fermée après | 30 min | `Relay__IdleRoomMinutes` |
| Débit d'un invité | 1 Mo/s, rafale 4 Mo, 400 messages/s | `Relay__GuestBytesPerSecond`, `Relay__GuestBurstBytes`, `Relay__GuestMessagesPerSecond` |
| Débit d'un hôte | 8 Mo/s, rafale 64 Mo, 2000 messages/s | `Relay__HostBytesPerSecond`, `Relay__HostBurstBytes`, `Relay__HostMessagesPerSecond` |
| En attente d'envoi vers un invité / un hôte / en tout | 96 Mo / 16 Mo / 512 Mo | `Relay__MaxQueuedBytesToGuest`, `Relay__MaxQueuedBytesToHost`, `Relay__MaxQueuedBytesTotal` |
| Taille d'un message | 1 Mo | (protocole) |

- Au-delà de son débit, une connexion n'est pas coupée : le serveur cesse de la lire un moment, ce qui ralentit l'envoyeur.
  Une reprise de partie qui envoie tout l'historique d'un coup passe donc, plus lentement.
- Un message trop grand, un premier message illisible ou absent, un joueur qui ne lit plus ce qu'on lui envoie : la connexion est coupée.
- Une partie d'une autre version du jeu (protocole, version de la simulation ou empreinte du contenu différents de ceux de l'hôte) est refusée à l'entrée, avec la même phrase qu'en réseau local, et apparaît grisée dans la liste avec cette raison.
- Une salle ne reprend son hôte que sur présentation de sa clé (16 octets tirés au hasard par le jeu, gardés dans la sauvegarde de l'hôte).
- `Relay__TrustedProxies` (par défaut `10.0.0.0/8` dans l'image) : les proxys dont l'en-tête `X-Forwarded-For` est cru, pour compter les connexions par adresse IP réelle.
  Sur CapRover, NGINX joint l'application par le réseau Docker interne, en `10.x.x.x`.
  Si ce réseau était différent, toutes les connexions sembleraient venir de NGINX et partageraient la limite par adresse : le symptôme serait des refus « 503 » dès 16 joueurs connectés.
- L'image part de `mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled` : sans shell ni gestionnaire de paquets, exécutée par l'utilisateur non root `app`.
  Son contrôle de santé Docker appelle le serveur lui-même (`--healthcheck`), sans curl.
- Aucun secret dans le dépôt ni dans l'image ; aucun n'est nécessaire.
