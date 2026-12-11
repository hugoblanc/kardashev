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
- Chaque salle a un identifiant interne de 16 caractères, que le joueur ne voit jamais.
  Il sert à rejoindre la partie depuis la liste, à revenir après une coupure et à reprendre une sauvegarde sans rien saisir.
  Il est tiré de la clé secrète de l'hôte (16 octets au hasard, gardés dans sa sauvegarde) : l'identifiant est public pendant que la partie est listée, mais personne ne peut ouvrir une salle sous cet identifiant sans la clé.

Code : `src/Server` (ASP.NET Core, .NET 10), protocole partagé avec le jeu dans `src/Net/Relay`, transports du jeu dans `src/Net/Transport/RelayTransport.cs`, tests dans `src/Server.Tests`.

## Déployer sur Coolify

Le serveur tourne sur le VPS de hugoblanc.fr, sous Coolify, derrière son proxy Traefik.
Traefik termine le HTTPS (certificat Let's Encrypt) et transmet les WebSockets sans réglage particulier.
Le conteneur écoute en HTTP sur le port 8080, sans port ouvert sur la machine : tout passe par le 443 de Traefik.

### Une fois : préparer le dépôt et le DNS

1. Créer le dépôt GitHub privé `hugoblanc/kardashev` et y pousser `main`.
2. Dans GitHub, réglages de la GitHub App de Coolify (« Configure »), donner accès à ce dépôt, comme pour `hugoblanc/neverblunder` et `hugoblanc/hugoblanc.fr`.
3. DNS : rien à faire, l'enregistrement générique `*.neverblunder.com` pointe déjà vers le VPS.
   En attendant que le DNS réponde, Coolify sait donner une adresse `sslip.io` de la forme `http://<uuid>.<ip du VPS>.sslip.io`, utile pour un premier essai.

### Une fois : créer l'application

Dans le tableau de bord Coolify :

1. Créer un projet `kardashev`, puis « + New » > « Private Repository (with GitHub App) », choisir la GitHub App de Coolify et le dépôt `hugoblanc/kardashev`, branche `main`.
2. Build Pack : `Dockerfile`.
   - Base Directory : `/` (le Dockerfile copie `src/Sim`, `src/Bots`, `src/Net` et `src/Server` depuis la racine du dépôt).
   - Dockerfile Location : `/src/Server/Dockerfile`.
3. Réseau :
   - Ports Exposes : `8080`.
   - Ports Mappings : vide (aucun port publié sur la machine).
   - Domains : `https://kardashev.neverblunder.com` (Coolify demande le certificat à Let's Encrypt dès que le DNS pointe sur le VPS).
4. Watch Paths, pour ne pas reconstruire le serveur quand seul le client Godot change :

   ```text
   src/Server/**
   src/Net/**
   src/Sim/**
   src/Bots/**
   .dockerignore
   ```

5. Health check : laisser celui du Dockerfile (`HEALTHCHECK`, qui appelle `GET /health` sur le port 8080 depuis le conteneur, l'image n'ayant ni shell ni curl).
   Si on préfère celui de Coolify : chemin `/health`, port `8080`, réponse `200` avec le texte `ok`.
   L'application doit apparaître `running:healthy`.
6. Variables d'environnement : aucune n'est nécessaire, et il n'y a aucun secret.
   Les limites ont des valeurs par défaut raisonnables (tableau plus bas) ; pour en changer une, ajouter une variable, par exemple :

   ```text
   Relay__MaxRooms=100
   Relay__MaxRoomsPerAddress=4
   Relay__MaxConnectionsPerAddress=16
   Relay__TrustedProxies=10.0.0.0/8
   ```

   `Relay__TrustedProxies` vaut déjà `10.0.0.0/8` dans l'image, ce qui couvre le réseau Docker `coolify` (`10.0.1.0/24`) par lequel Traefik joint le conteneur.
7. Aucun volume, aucune limite de CPU à poser : le serveur n'écrit rien et ne fait que relayer.
8. « Deploy ».
   La première construction prend 2 à 3 minutes (restauration des paquets .NET), les suivantes moins grâce au cache des couches.

### À chaque mise à jour

Pousser sur `main` : Coolify reconstruit et remplace le conteneur si un fichier des Watch Paths a changé, sinon le bouton « Redeploy » le fait à la main.
Le redémarrage ferme les parties en cours ; les joueurs reprennent depuis leur sauvegarde automatique.

Le jeu et le serveur n'ont pas besoin d'être de la même version : le serveur relaie sans lire.
Si `RelayProtocol.Version` change, le jeu et le serveur doivent être mis à jour ensemble : un jeu d'une autre version reçoit un message clair (« Version du serveur en ligne différente de celle du jeu »).

### Vérifier

- `https://kardashev.neverblunder.com/health` répond `ok` (les nombres de parties et de connexions sont dans les journaux, pas sur cette page publique).
- `https://kardashev.neverblunder.com/v1/rooms` répond `[]`, ou la liste des parties ouvertes.
- Dans le jeu : Multijoueur, le champ « Serveur » contient déjà `https://kardashev.neverblunder.com` ; dans la carte « En ligne », « Créer une partie » sur une machine, dans la carte « En ligne », « Rejoindre une partie » sur une autre.
  Pour un autre serveur : le taper dans ce champ (il est retenu), ou lancer le jeu avec `--server URL`.

### Lire les journaux

- Onglet « Logs » de l'application dans Coolify.
- Une ligne par événement utile, sans donnée de partie ni adresse IP ni pseudo : « partie ouverte (3 parties, 7 connexions) », « partie fermée : hôte parti », « serveur plein ».

### Cloudflare

Le sous-domaine doit rester en « DNS only » (nuage gris) chez Cloudflare, si la zone y passe un jour.
Derrière le proxy Cloudflare (nuage orange), le serveur verrait les adresses de Cloudflare au lieu de celles des joueurs : tous les joueurs partageraient quelques adresses, donc les mêmes limites par adresse, et seraient refusés en masse.
Pour l'activer quand même, il faudrait faire croire l'en-tête `X-Forwarded-For` de Cloudflare à deux endroits : à Traefik (`forwardedHeaders.trustedIPs` de son point d'entrée 443, avec les plages de Cloudflare ; par défaut il jette cet en-tête quand il vient d'Internet) et au serveur (ces mêmes plages dans `Relay__TrustedProxies`, et `ForwardLimit` à 2 dans `src/Server/RelayApp.cs`), puis activer les WebSockets côté Cloudflare.

## Le site vitrine

Le même serveur sert la page du jeu à la racine : `https://kardashev.neverblunder.com/` répond le dossier `site/` du dépôt (`src/Server/SiteFiles.cs`).
L'image Docker embarque `site/` sans `site/tools/` ; le binaire du jeu n'y est pas, les boutons de téléchargement pointent vers les Releases GitHub.
La page ne charge que ses propres fichiers : la politique CSP n'autorise qu'un appel externe, `api.github.com`, pour afficher la dernière version.
Refaire les images : `site/tools/captures.sh <dossier brut>` (le vrai jeu, sans interface), puis `site/tools/images.sh <dossier brut>`.
`Relay__SiteDirectory` sert un autre dossier ; sans dossier `site/`, la racine répond une ligne de texte comme avant.

## Lancer le serveur en local

Avec .NET :

```sh
dotnet run --project src/Server -- --urls http://127.0.0.1:8080
```

Avec l'image Docker, exactement celle que Coolify construit :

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
Ce qui le protège, et la variable d'environnement de l'application Coolify qui change chaque limite (nom `Relay__` suivi de la propriété, par exemple `Relay__MaxRooms=50`) :

| Protection | Valeur par défaut | Variable |
| --- | --- | --- |
| Parties en même temps | 200 | `Relay__MaxRooms` |
| Joueurs par partie, hôte compris | 8 | `Relay__MaxPlayersPerRoom` |
| Connexions en tout / par adresse IP | 1000 / 16 | `Relay__MaxConnections`, `Relay__MaxConnectionsPerAddress` |
| Parties ouvertes par adresse IP, parties gardées pour un hôte coupé comprises | 4 | `Relay__MaxRoomsPerAddress` |
| Parties montrées dans la liste | 50, les plus récentes | `Relay__MaxListedRooms` |
| Demandes de liste par adresse IP | 120 par minute | `Relay__ListRequestsPerMinute` |
| Essais sur une partie qui n'existe pas | 60 par minute et par adresse | `Relay__FailedJoinsPerMinute` |
| Délai pour dire « j'héberge » ou « je rejoins » | 10 s | `Relay__HelloTimeoutSeconds` |
| Partie gardée pour un hôte coupé, si un invité était venu (sinon fermée tout de suite) | 120 s | `Relay__HostGraceSeconds` |
| Débit d'un invité | 128 Ko/s, rafale 1 Mo, 400 messages/s | `Relay__GuestBytesPerSecond`, `Relay__GuestBurstBytes`, `Relay__GuestMessagesPerSecond` |
| Débit d'un hôte | 2 Mo/s, rafale 8 Mo, 2000 messages/s | `Relay__HostBytesPerSecond`, `Relay__HostBurstBytes`, `Relay__HostMessagesPerSecond` |
| En attente d'envoi vers un invité / un hôte / une adresse IP / en tout | 8 Mo / 16 Mo / 32 Mo / 256 Mo | `Relay__MaxQueuedBytesToGuest`, `Relay__MaxQueuedBytesToHost`, `Relay__MaxQueuedBytesPerAddress`, `Relay__MaxQueuedBytesTotal` |
| Taille d'un message | 1 Mo | (protocole) |

- Les limites par adresse comptent une adresse IPv6 par son bloc /64, celui d'un foyer ou d'un serveur.
- Une salle reste ouverte tant que son hôte est connecté, même sans aucun message (salon qui attend, partie en pause) : c'est la limite de salles par adresse qui empêche d'en accumuler.
- Au-delà de son débit, une connexion n'est pas coupée : le serveur cesse de la lire un moment, ce qui ralentit l'envoyeur.
  Une reprise de partie qui envoie tout l'historique d'un coup passe donc, plus lentement (l'historique d'une longue partie pèse quelques centaines de Ko).
- Un message trop grand, un premier message illisible ou absent, un joueur qui ne lit plus ce qu'on lui envoie : la connexion est coupée.
- Une partie d'une autre version du jeu (protocole, version de la simulation ou empreinte du contenu différents de ceux de l'hôte) est refusée à l'entrée, avec la même phrase qu'en réseau local, et apparaît grisée dans la liste avec cette raison.
- Une salle ne reprend son hôte que sur présentation de sa clé (16 octets tirés au hasard par le jeu, gardés dans la sauvegarde de l'hôte).
- `Relay__TrustedProxies` (par défaut `10.0.0.0/8` dans l'image) : les proxys dont l'en-tête `X-Forwarded-For` est cru, pour compter les connexions par adresse IP réelle.
  Sous Coolify, Traefik joint l'application par le réseau Docker `coolify`, en `10.0.1.x`, et remplace tout `X-Forwarded-For` venu d'Internet par l'adresse du joueur ; le serveur ne croit que la dernière entrée (`ForwardLimit = 1`).
  Si ce réseau était différent, toutes les connexions sembleraient venir de Traefik et partageraient la limite par adresse : le symptôme serait des refus « 503 » dès 16 joueurs connectés.
  Ce réseau est partagé par les autres applications de la machine (NeverBlunder, hugoblanc.fr) : l'une d'elles pourrait forger cet en-tête et se faire passer pour une autre adresse.
  Sans importance tant que la machine ne fait tourner que vos propres applications ; sinon, mettre le sous-réseau exact (`docker network inspect coolify`).
  Cloudflare : voir plus haut.
- L'image part de `mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled` : sans shell ni gestionnaire de paquets, exécutée par l'utilisateur non root `app`.
  Son contrôle de santé Docker appelle le serveur lui-même (`--healthcheck`), sans curl.
- Aucun secret dans le dépôt ni dans l'image ; aucun n'est nécessaire.
