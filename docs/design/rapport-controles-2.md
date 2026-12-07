# Rapport contrôles 2 - retours de partie

Branche `worktree-agent-a7158c626e35873bd`, fusionnée avec `main` (commande `Delete` comprise).
Vérifié par `dotnet build Kardashev.slnx` (0 avertissement), `dotnet test Kardashev.slnx` (vert) et `--selftest` à 69/69 en 1600 x 900 et en 1280 x 720.
Captures : `captures/controles2-production-1600.png` et `captures/controles2-inactifs-reparer-1280.png`.

## 1. Défilement aux bords

La bande passe de 6 px à 2,8 % du petit côté du canevas, soit 25 px sur 1600 x 900 (`RtsCamera.EdgeBand`).
La vitesse monte de 30 % au bord intérieur de la bande à 100 % au bord de l'écran (`RtsCamera.EdgeScrollVector`).
Le canevas reste à 1600 x 900 quelle que soit la fenêtre (étirement `canvas_items`), donc la bande fait la même part de l'écran en fenêtré 1280 x 720 et en plein écran Retina (vérifié en plein écran sur l'écran 6016 x 3384 de la machine).
Au-dessus d'un bouton, d'une infobulle ou de la minicarte, la bande se réduit à 5 px pour que ces contrôles restent utilisables ; au-dessus d'un simple panneau, elle reste pleine.
La caméra suit maintenant la position du pointeur donnée par les événements, et s'arrête quand la souris sort de la fenêtre (`NotificationWMMouseExit`).
Glisser sur la minicarte suspend le défilement aux bords, ne touche pas la sélection, et la caméra reste dans la carte.

## 2. Ouvriers inactifs

Le compteur quitte le dessus de la minicarte pour le coin en haut à gauche, à côté de la barre des ressources sans la toucher (`Ui/IdleButton.cs`).
Il montre l'icône, le nombre en gros et « ouvriers inactifs », s'éteint à zéro et pulse trois fois quand le nombre monte.
Clic : l'ouvrier inactif suivant, caméra dessus ; double-clic, Maj ou Ctrl + clic : tous.
Le bouton des militaires inactifs est juste en dessous, en plus petit.
L'aide F1 cite la touche point et le bouton.

## 3. Clics bloqués par la « croix »

La croix est le mât d'antenne du Centre de gouvernement.
La sélection testait une boîte de 4 x 4 x 3,35 m, mât compris : tout ce qui se tenait derrière le mât, comme une mine, était caché par de l'air.
Un bâtiment terminé est maintenant touché sur ses triangles (`Game/Picking.cs`), avec le bas du bâtiment gardé plein pour qu'un clic entre deux colonnes le prenne encore.
Les calques 2D (barres de vie, drapeaux, indications) étaient déjà en `MouseFilter.Ignore`, et le drapeau de ralliement est en 3D, hors de la sélection.

## 4. Production sur plusieurs bâtiments

La production était déjà répartie sur le bâtiment le moins chargé, mais deux appuis rapides partaient dans le même bâtiment, car la file n'avait pas encore bougé.
Les ordres envoyés sont maintenant comptés jusqu'à ce que la file bouge, ce qui tient aussi avec le délai du lockstep (`PlayerInput.TrainSpread`).
Le bouton s'enfonce et s'allume à chaque usage, clic ou touche, et rejoue l'effet quand la grille se reconstruit.
Une pastille sur le bouton compte les unités de ce type en file dans la sélection.
Chaque bâtiment montre sa longueur de file à côté de sa barre, et un « +1 » monte au-dessus de lui quand il reçoit une unité.
Pas de son : le jeu n'a encore aucun audio.

## 5. Réparation

La réparation marchait déjà en simulation (clic droit d'un ouvrier sur un bâtiment allié endommagé), mais rien ne le disait.
Avec un ouvrier sélectionné, survoler un bâtiment allié endommagé affiche « Réparer : N matériaux » près du curseur (coût d'une réparation complète), et « Construire » sur un chantier ; le curseur devient une main.
La grille de l'ouvrier a un bouton Réparer (⚒) sur la touche V, puis clic sur le bâtiment.
Un ouvrier allié debout devant le bâtiment ne bloque plus le clic droit, comme pour l'indication.
Les fermes n'affichent pas « Réparer » : la simulation y envoie les ouvriers cultiver.
Limite connue : un ouvrier chargé de ressources qui vise le Centre dépose d'abord sa charge, sans réparer ; il faudrait une commande `Repair` dédiée côté simulation.

## 6. Suppr

Retour arrière n'est pas libre : il ramène à la vue précédente.
Suppr (et Cmd + Retour arrière sur un clavier Mac, qui n'a pas de touche Suppr) supprime la sélection avec `Command.Delete`.
Un seul ouvrier part tout de suite ; plusieurs unités ou un bâtiment demandent un second appui dans les trois secondes, sur la même sélection.
Pour le Centre de gouvernement, le message prévient que la partie est perdue sans lui.

## Autotest

24 vérifications de plus, une ou plusieurs par point ci-dessus.
« Retour arrière » et « clic molette glissé » attendent maintenant une condition au lieu d'un nombre fixe d'images, et le vrai pointeur ne fait plus dériver la caméra pendant les vérifications.
Le défilement réel aux bords n'est joué que si la fenêtre a le focus ; sinon l'autotest le dit et compte 67 vérifications au lieu de 69.
La réparation d'un bâtiment endommagé n'est pas jouée : rien ne l'abîme en début de partie, la simulation la couvre dans ses propres tests.

## Revue adverse

Une revue a relevé 8 constats importants et 10 mineurs.
Corrigés : effet du bouton perdu à la reconstruction, test d'enfoncement fragile, indication « Réparer » sur une ferme, clic droit et indication sur des cibles différentes, Suppr inaccessible sur Mac, répartition fausse sous lockstep, bande fine au-dessus des panneaux, confirmation pour plusieurs unités, bâtiments plus durs à cliquer, curseur jamais remis, glisser de minicarte bloqué, style du bouton réécrit chaque image, test du clignotement lent.
Écartés : la commande `Repair` dédiée (à faire côté simulation), le cache de triangles jamais vidé (les maillages sont partagés entre parties), l'état mis à jour dans le dessin du calque (sans effet visible).
