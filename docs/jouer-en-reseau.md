# Jouer en réseau avec un ami

Deux Mac sur le même réseau, l'un héberge, l'autre rejoint.
Pour jouer depuis n'importe où sans rien configurer, voir plus bas « Jouer en ligne » (il faut un serveur, `docs/serveur-en-ligne.md`).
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

L'application téléchargée depuis la page du jeu (`https://kardashev.neverblunder.com`, releases GitHub) est signée « Developer ID » et notarisée par Apple : elle s'ouvre d'un double-clic, macOS demande seulement de confirmer l'ouverture d'une application téléchargée (`docs/distribution.md`, « Signature et notarisation Mac »).
Le plus simple est donc d'envoyer à l'ami le lien de la page plutôt qu'un zip.

Ce qui suit ne concerne que l'application exportée par `tools/export-mac.sh` sur le Mac d'Hugo, signée seulement « ad hoc ».
Reçue par AirDrop ou téléchargée, elle porte une marque de quarantaine : macOS la lance puis la tue aussitôt (l'icône rebondit dans le Dock et disparaît, sans message, ou après une fenêtre d'avertissement).
Le journal système le confirme : « Terminating process due to Gatekeeper rejection ».

La méthode sûre, vérifiée le 2026-12-08 en reproduisant une réception AirDrop :

1. Ouvrir le Terminal et taper `xattr -cr ` (avec l'espace à la fin), sans valider.
2. Glisser `Kardashev.app` depuis le Finder dans la fenêtre du Terminal : son chemin exact s'écrit tout seul.
3. Valider avec Entrée, puis ouvrir l'application d'un double-clic.

Glisser l'application évite l'erreur la plus fréquente : un chemin tapé à la main qui ne désigne pas la bonne copie (dézippée dans un sous-dossier, ou déplacée dans Applications après coup).
Si l'application a été déplacée, refaire la commande sur sa nouvelle place.

Autre possibilité sans Terminal : double-clic, fermer le message, puis Réglages Système > Confidentialité et sécurité, tout en bas « Ouvrir quand même », et confirmer.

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
- « Votre pays » choisit sa nation, avant de se connecter ou pendant l'attente, jusqu'au lancement ; « Au choix de l'hôte » donne un pays que personne ne joue, parmi ceux qui suivent celui de Hugo dans la liste.
- L'écran montre les réglages choisis par Hugo, chaque joueur avec son pays, et attend qu'il lance.

## En cours de partie

- Si l'un des deux perd le réseau, la partie se met en pause et affiche « En attente de … ».
- L'invité se reconnecte tout seul dès que le réseau revient, et la partie reprend là où elle en était.
- Après 45 secondes d'absence, l'hôte peut attendre encore, laisser une IA jouer à la place de l'ami (il reprend sa place en revenant), ou quitter.
- La partie est sauvegardée toutes les 30 secondes des deux côtés.
  Si un des jeux se ferme, Multijoueur propose « Reprendre la partie réseau sauvegardée » chez l'hôte et « Revenir dans la partie en cours » chez l'invité.

## Jouer en ligne (depuis n'importe où)

Quand Hugo a déployé le serveur de parties en ligne (`docs/serveur-en-ligne.md`), aucune adresse IP ni port n'est à échanger :

- Menu principal > Multijoueur, saisir son nom ; le champ « Serveur » contient déjà `https://kardashev.neverblunder.com` (à changer seulement pour jouer sur un autre serveur).
- Pour héberger : dans la carte « En ligne », « Créer une partie », choisir les réglages, attendre les autres joueurs, « Lancer la partie ».
- Pour rejoindre : dans la carte « En ligne », « Rejoindre une partie », puis cliquer sur la partie dans la liste (pseudo de l'hôte, places libres, mode, carte, âge maximal, version).
  « Votre pays », en haut de la liste, choisit sa nation comme en réseau local.
  Une partie d'une autre version du jeu est grisée, avec la raison.
- Une coupure, la fermeture du jeu puis « Revenir dans la partie en cours », ou la reprise de la partie sauvegardée chez l'hôte marchent comme en réseau local, sans rien saisir.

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
