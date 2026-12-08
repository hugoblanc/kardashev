# Rapport : bornes de la couche réseau face à un pair hostile

Date : 2026-12-08.
Périmètre : `src/Net` et `src/Net.Tests` seulement, `src/Sim` n'est pas touché (refonte multi-cartes en cours ailleurs).
Point de départ : `critique-code-age1.md` relevait qu'un pair pouvait envoyer jusqu'à 16 Mo d'ordres par tick, décodés, relayés par l'hôte et enregistrés dans le replay avant que le budget de la simulation (300 points par joueur et par tick) ne coupe.

## Ce qui change

- Nouveau fichier `src/Net/Protocol/MessageLimits.cs` : toutes les bornes du protocole et leurs vérifications, au même endroit.
- `LockstepSession` vérifie chaque message reçu avant de le décoder, de le relayer, de l'exécuter ou de l'enregistrer.
- Un pair qui dépasse une borne est coupé proprement : il reçoit un `RejectMessage` qui dit pourquoi, puis la connexion est fermée.
- Côté hôte, son siège quitte la partie exactement comme pour une connexion perdue (`SeatLeftMessage` à tous, le joueur abandonne au même tick sur toutes les machines).
- Côté client, un hôte qui relaie des ordres hors bornes est quitté comme un hôte perdu (`HostLost`).
- La raison est lisible dans `LockstepSession.DisconnectReason`, en français : « Siège 2 déconnecté : Trop d'ordres dans un tick... » chez l'hôte, la raison reçue de l'hôte chez le client coupé.
- Le client n'envoie jamais ce que les autres refuseraient : `MessageLimits.TakeSendable` laisse en attente pour le tick suivant les ordres d'un joueur au-delà des bornes du tick, et jette ceux qui ne pourront jamais partir (type inconnu, plus de 300 unités).
- Les lobbys refusent eux aussi un message trop grand, coupent le nom d'un joueur à 32 caractères et la raison d'un refus à 300.
- Transport TCP : la trame maximale passe de 4 Mo à 1 Mo, et une connexion qui accumule plus de 16 Mo reçus mais pas encore lus par le jeu est coupée (point ouvert de la critique : file d'événements non bornée).

## Les bornes et leur justification

Pics légitimes mesurés le 2026-12-08 sur des parties complètes de bots Difficile sur la plus grande carte (208 cases), à 2, 4 et 8 joueurs (quatre parties, jusqu'à 45 minutes ou la victoire) :

| Mesure, par joueur et par tick | Pic mesuré | Humain | Borne réseau | Marge |
| --- | --- | --- | --- | --- |
| Ordres | 74 | quelques-uns | 300 | 4 fois |
| Points (1 par ordre + 1 par unité nommée) | 148 | 121 (toute l'armée) | 600 | 4 fois |
| Unités nommées par un ordre | 67 | 120 (population plafonnée) | 300 | 2,5 fois l'humain |
| Octets d'ordres | 2,6 Ko | | | |
| Coordonnée d'une cible, en cases | 197 | carte de 208 au plus | 4 096 | 20 fois la carte |

Le pic de points (148) recoupe celui de la critique (146) : les bots ont un peu changé depuis.

Les bornes d'ordres sont liées à `Simulation.CommandBudgetPerTick` (300) plutôt qu'au pic mesuré, pour une raison simple.
La simulation n'exécute rien au-delà de 300 points par joueur et par tick : un ordre qui nomme plus de 299 unités, ou le 301e ordre d'un tick, n'a de toute façon aucun effet.
Couper au-delà ne coûte donc rien à un joueur honnête, et si le budget de la simulation change, les bornes réseau suivent.
Le total de points est borné à deux fois le budget pour garder de la marge au-dessus de ce que la simulation exécute.

Taille maximale d'un message : 128 Ko, vérifiée avant tout décodage.
Le message honnête le plus lourd qui passe les bornes (8 joueurs sur le même siège, chacun à 300 ordres et 600 points) pèse environ 84 Ko ; un test le construit et vérifie qu'il tient.
En pratique, un message d'ordres pèse moins de 3 Ko par joueur.

Trame TCP maximale : 1 Mo, au-dessus des 128 Ko du protocole exprès.
Entre 128 Ko et 1 Mo, c'est la session qui coupe, avec un message ; au-delà, le préfixe de longueur n'a aucun sens et le transport ferme la connexion sans lire, sans pouvoir expliquer.
La mémoire allouée pour une trame reste ainsi bornée à 1 Mo, et l'attente de 16 Mo par connexion borne ce qu'un pair peut accumuler avant que le jeu ne lise.

## Ce qui est vérifié, dans l'ordre

1. Taille du message reçu, avant décodage (128 Ko).
2. Pour un message d'ordres : le nombre d'ordres annoncé dans les deux premiers octets, avant décodage (300 par joueur du siège).
3. Après décodage, pour chaque ordre : joueur du siège émetteur, type d'ordre connu (`Enum.IsDefined`, qui suivra les types ajoutés à l'âge 2), au plus 300 unités, identifiants d'unité positifs, coordonnées cibles dans plus ou moins 4 096 cases.
4. Par joueur et par tick : au plus 300 ordres et 600 points.
5. Pour une empreinte d'état (`HashMessage`) : tick positif ou nul, sinon un pair pouvait remplir la table des empreintes avec des ticks négatifs tous différents.

Ce qui reste ignoré sans couper, comme avant : un message indécodable, un ordre pour un tick déjà joué ou trop loin dans le futur, un message qui usurpe le siège d'un autre.
Le test existant `Garbage_and_forged_messages_neither_crash_nor_desync_the_match` fixe ce comportement ; son coût est désormais borné par la taille du message.

Le décodage des ordres reste fait par `Command.Deserialize` (dans `src/Sim`), après les deux vérifications bon marché.
Une fois la taille bornée à 128 Ko et le nombre d'ordres vérifié, ce décodage n'est plus coûteux ; réécrire un lecteur du format dans `src/Net` aurait dupliqué le format de `Command`.

## Tests (`src/Net.Tests/MessageLimitsTests.cs`)

- Un siège qui envoie trop d'ordres, des ordres trop lourds, un ordre de 301 unités, un type inconnu, un ordre pour le joueur d'un autre siège, une position absurde (y compris la valeur minimale d'un `long`, qui déjouait une comparaison par valeur absolue) ou un identifiant négatif est coupé ; il reçoit la raison, l'hôte la connaît, les autres sièges continuent sans lui et restent synchronisés.
- Une trame trop grande est coupée avant décodage, en mémoire et en TCP (le client coupé reçoit la raison).
- Un nombre d'ordres annoncé à 65 535 est coupé sans décodage.
- Une empreinte d'état pour un tick négatif est coupée.
- Un client quitte un hôte qui lui relaie des ordres hors bornes.
- En TCP, un préfixe de longueur absurde ferme la connexion sans rien lire ; un pair qui envoie plus vite que le jeu ne lit est coupé avant 16 Mo en attente.
- Le lobby de l'hôte refuse un message trop grand avec une raison et coupe un nom de 500 caractères à 32.
- Non-régression : un joueur local qui donne 610 ordres d'un coup n'est pas coupé, ses ordres passent en trois ticks dans l'ordre, et son abandon donné en dernier passe aussi.
- Non-régression : quatre bots Difficile sur deux sièges jouent six minutes en mémoire sans aucune coupure ni désynchronisation ; la partie TCP existante (`Two_sessions_play_over_real_tcp_and_agree`) passe toujours.
- Un test vérifie que les bornes ne sont jamais sous le budget de la simulation et que le message honnête le plus lourd tient dans 128 Ko.

## Vérifications de « fini »

- `dotnet build Kardashev.slnx` : 0 avertissement, 0 erreur.
- `dotnet test Kardashev.slnx` : Net 59 (dont 20 nouveaux), Sim 196 et 1 ignoré, tout vert.
- `--selftest` : 127/127 en 1600x900 et en 1280x720, captures regardées (le client Godot n'est pas modifié, mais le jeu solo passe par `LockstepSession.Offline`, donc par `TakeSendable`).

## Ce qui reste

- Le client Godot n'affiche pas encore `DisconnectReason` : à brancher quand le multijoueur aura son interface (agent menu-multi), à côté de `ClientLobby.RejectReason`.
- `src/Headless/NetPlay.cs` affiche « connexion à l'hôte perdue » sans la raison ; une ligne à ajouter, hors de mon périmètre.
- Le format du protocole ne change pas (`ProtocolVersion` reste 6) : seules les règles d'acceptation changent, et une ancienne version refusée par le lobby ne peut de toute façon pas jouer contre celle-ci.
- Un pair hostile peut toujours envoyer un message de 128 Ko indécodable à chaque image sans être coupé (règle existante : le bruit est ignoré) ; le coût est borné, le couper serait plus strict mais changerait un comportement testé.
