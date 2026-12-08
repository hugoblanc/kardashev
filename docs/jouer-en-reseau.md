# Jouer en réseau avec un ami

Deux Mac sur le même réseau, l'un héberge, l'autre rejoint.
L'ami n'a besoin ni de .NET ni de Godot : il reçoit l'application toute faite.
Les deux joueurs doivent lancer exactement la même application, sinon l'hôte refuse la connexion avec un message « Version du jeu différente ».

## 1. Exporter (chez Hugo, une fois par version)

```sh
tools/export-mac.sh
```

- Le script produit `game/export/macos/Kardashev.zip` (environ 150 Mo, Apple Silicon et Intel).
- Il vérifie aussi que l'application exportée se lance et que deux copies jouent ensemble sans désynchronisation.
- Hugo joue lui aussi avec cette application, pas avec `Jouer.command` : ainsi les deux versions sont identiques.

## 2. Envoyer

- AirDrop du fichier `Kardashev.zip` est le plus simple au coworking ; un lien de partage de fichiers marche aussi.
- Chacun double-clique sur le zip pour obtenir `Kardashev.app`, et peut la ranger dans Applications.

## 3. Ouvrir la première fois (Gatekeeper)

L'application n'est pas signée par un compte développeur Apple payant, donc macOS la bloque à la première ouverture d'un fichier reçu.
Deux façons de passer, au choix :

- Dans le Terminal, une fois : `xattr -dr com.apple.quarantine ~/Downloads/Kardashev.app` (adapter le chemin), puis double-clic.
- Ou : double-clic, refuser le message, puis Réglages Système > Confidentialité et sécurité, tout en bas « Ouvrir quand même », et confirmer.

Sur les macOS plus anciens, clic droit (ou Ctrl-clic) sur l'application > Ouvrir > Ouvrir suffit.

## 4. Autoriser le réseau

Au premier lancement en réseau, macOS peut poser deux questions, à accepter toutes les deux :

- « Autoriser Kardashev à trouver des appareils sur les réseaux locaux ? » : Autoriser.
  Sinon la liste des parties reste vide et la connexion à l'adresse de l'hôte échoue.
  Pour corriger après coup : Réglages Système > Confidentialité et sécurité > Réseau local, activer Kardashev.
- Chez l'hôte, le coupe-feu : « Voulez-vous que l'application Kardashev accepte les connexions entrantes ? » : Autoriser.
  Pour corriger après coup : Réglages Système > Réseau > Coupe-feu > Options, mettre Kardashev sur « Autoriser les connexions entrantes ».

## 5. Héberger (Hugo)

- Menu principal > Multijoueur, saisir son nom, puis « Héberger une partie ».
- L'écran affiche l'adresse à donner à l'ami, par exemple `10.1.60.165:47800`.
- Choisir les réglages (mode, IA, carte, graine, âge), attendre que l'ami apparaisse dans « Joueurs connectés », puis « Lancer la partie ».

## 6. Rejoindre (l'ami)

- Menu principal > Multijoueur, saisir son nom, puis « Rejoindre une partie ».
- La partie de Hugo apparaît dans « Parties trouvées sur ce réseau » : cliquer dessus.
- Si rien n'apparaît, saisir l'adresse affichée chez Hugo dans « Ou saisir l'adresse de l'hôte », puis « Se connecter ».
- L'écran montre les réglages choisis par Hugo et attend qu'il lance.

## En cours de partie

- Si l'un des deux perd le réseau, la partie se met en pause et affiche « En attente de … ».
- L'invité se reconnecte tout seul dès que le réseau revient, et la partie reprend là où elle en était.
- Après 45 secondes d'absence, l'hôte peut attendre encore, laisser une IA jouer à la place de l'ami (il reprend sa place en revenant), ou quitter.
- La partie est sauvegardée toutes les 30 secondes des deux côtés.
  Si un des jeux se ferme, Multijoueur propose « Reprendre la partie réseau sauvegardée » chez l'hôte et « Revenir dans la partie en cours » chez l'invité.

## Si le wifi du coworking isole les appareils

Beaucoup de wifi publics empêchent deux ordinateurs de se voir : la liste reste vide et la connexion à l'adresse échoue même avec les autorisations.

- Partage de connexion d'un iPhone : les deux Mac se connectent au même iPhone, l'hôte recommence « Héberger » et donne la nouvelle adresse (souvent `172.20.10.x:47800`).
  Une partie consomme très peu de données : seuls les ordres circulent.
- Ou Tailscale (gratuit pour un usage personnel) : installer Tailscale sur les deux Mac, se connecter au même compte ou partager la machine de l'hôte, puis saisir l'adresse Tailscale de l'hôte (`100.x.y.z:47800`, affichée aussi dans « Héberger »).
  La découverte automatique ne passe pas par Tailscale : saisir l'adresse à la main.

## Si quelque chose casse

- « Version du jeu différente » : les deux n'ont pas la même application ; renvoyer le même zip.
- Désynchronisation : la partie s'arrête et indique un dossier de diagnostic ; l'envoyer à Hugo.
  Il est dans `~/Library/Application Support/Godot/app_userdata/Kardashev/reseau/`.
