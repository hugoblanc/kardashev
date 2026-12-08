# Finitions de l'âge 1 : équité à 3 joueurs, allié en rouge, textes de 9 px

Agent « finitions âge 1 », 2026-12-08.
Trois défauts relevés par les critiques (`critique-gameplay-age1.md` section 5, `critique-interface-age1.md` points 1 et 2), vérifiés sur `main` puis corrigés.
Mesures brutes : `/private/tmp/claude-501/s/587528500821/scratchpad/finitions/` (séries headless, captures, journaux).

## 1. Équité à 3 joueurs

### Le défaut existait

`--players 3 --fairness`, sur `main` : marche vers l'ennemi le plus proche de 57 cases pour le siège 0, 52 pour les sièges 1 et 2, sur chaque graine.
Série `--players 3 --games 96 --nations usa` (bot Normal partout, même pays) : sièges 0 / 1 / 2 = 8 / 47 / 35 victoires, 6 nuls.
Sur 192 autres graines (`--seed 1001`) : 23 / 76 / 75.

### La cause n'était pas celle supposée

La critique soupçonnait le kit de départ (forêts et minerai), orienté par quadrant et non selon la vraie direction du centre.
J'ai d'abord tourné le kit avec l'angle exact de chaque siège : la marche est restée à 57 / 52 / 52, le kit n'y était pour rien.
Pire, à 4 joueurs le kit tourné (au lieu de mis en miroir) a cassé l'équilibre (9 / 35 / 9 / 27 au lieu de 19 / 24 / 16 / 23) : le reste de la simulation (`HqOffset`, les bases des scénarios) suit la symétrie miroir.
Je suis revenu au kit en miroir, inchangé.

La vraie cause : les unités marchent sur une grille à 8 directions (pas droit 1, pas diagonal 1,4, `Pathfinder`).
Une ligne droite y coûte sa longueur exacte le long d'un axe ou d'une diagonale, mais jusqu'à 8 % de plus vers 20 degrés.
À 3 joueurs régulièrement espacés, le siège 0 est dans le coin (225 degrés) : la route entre les sièges 1 et 2 suit la diagonale, celles du siège 0 vers les deux autres partent à 15 degrés d'un axe.
Les sièges 1 et 2 sont donc plus proches à pied l'un de l'autre (60 cases à vol d'oiseau en octile) que du siège 0 (65).

### Correction

`MapGenerator.SlotAngles` : à 3 joueurs, les sièges 1 et 2 glissent symétriquement vers le siège 0, sur le même cercle (même distance au centre), jusqu'à ce que les trois marches soient égales (dichotomie en virgule fixe sur l'angle).
Le siège 0 reste dans le coin, le kit de départ et les crêtes des Highlands suivent les nouveaux angles.
Pour tous les autres nombres de joueurs, rien ne change : même code, mêmes positions, mêmes empreintes de partie (vérifié graine par graine, voir plus bas).
Test ajouté : `MultiplayerTests.Three_starts_are_the_same_walk_apart` (cartes petite, moyenne et immense, écart de marche entre les trois départs au plus 1,5 case ; il était de 5,2).

J'ai d'abord appliqué la même règle à tous les nombres de joueurs (marche égale entre voisins tout autour du cercle).
Elle égalisait aussi les marches à 5, 6 et 7 joueurs (6 joueurs : 44 / 44 / 43 / 44 / 43 / 44 au lieu de 47 / 42 / 40 / 46 / 40 / 42), mais les résultats des bots devenaient moins équilibrés.
À 6 joueurs sur 192 parties (graines 1001+) : 21 / 25 / 23 / 20 / 22 / 19 avant, 41 / 10 / 21 / 31 / 2 / 42 après.
À 5 et 7 joueurs, même tendance sur 96 parties.
En chacun pour soi à 5 joueurs et plus, chaque bot vise un voisin selon un rang cyclique (`BotContext.PickTarget`) : des marches égales rendent ce choix fragile et figent des chaînes d'attaque, alors que des marches légèrement inégales répartissaient mieux les cibles (c'est une inférence tirée des séries, pas une analyse du bot).
J'ai donc limité la correction à 3 joueurs, le seul cas signalé et le seul où elle améliore les résultats.

### Mesures

`--fairness`, marche vers l'ennemi le plus proche :

| Joueurs | `main` | Après |
| --- | --- | --- |
| 3 | 57 / 52 / 52 | 56 / 55 / 55 |
| 2, 4, 5, 6, 7, 8 | inchangé | identique (mêmes positions) |

Séries headless, `--nations usa` (bot Normal partout, même pays), victoires par siège :

| Mode | Parties | `main` | Après |
| --- | --- | --- | --- |
| 3 joueurs | 96 (graines 1+) | 8 / 47 / 35, 6 nuls | 24 / 33 / 34, 5 nuls |
| 3 joueurs | 192 (graines 1001+) | 23 / 76 / 75, 18 nuls | 36 / 66 / 74, 16 nuls |
| 2, 4, 5, 6, 7, 8 joueurs, 2v2, 3v3 | 2 parties courtes par mode et par carte (Highlands, Lakes) | | empreintes identiques à `main` |

Le siège 0 passe de 11 % à 22 % des victoires sur l'ensemble (31 puis 60 sur 288), sans atteindre le tiers.

### Le reste de l'écart ne vient plus de la carte

Le désavantage du siège 0 existe aussi là où la carte est exactement symétrique : en 1 contre 1 sur `main`, 39 / 56 sur 96 parties ; en 2v2, 31 / 47 ; en 3v3, 31 / 50.
Expérience (non conservée) : siège 1 placé dans le coin et siège 0 à sa place, 192 parties : 60 / 53 / 66.
Le siège 0 hors du coin gagne autant que les autres ; dans le coin, le siège 1 gagne un peu moins (53).
L'écart restant mêle donc un léger désavantage du coin et un biais propre au siège 0 qui suit l'index du joueur, pas la carte.
Hypothèse : un départage par ordre d'Id dans la simulation ou les bots (ordre de mise à jour, choix de cible), hors de mon périmètre (`Simulation*.cs` et `src/Sim/Entities` réservés à l'autre agent).

## 2. Allié en rouge

### Le défaut existait

`--teamcheck` (2 contre 2) sur `main` : l'allié « Chine 2 » est rouge dans la liste des joueurs, sur la minicarte, sur ses bâtiments et ses unités (matériau d'équipe des modèles), sur l'écran de fin (en-têtes, verdicts, courbes) et dans la jauge du climat.
Les anneaux de sélection et les barres de vie étaient déjà justes : ils suivent la relation (`WorldView.RelationColor`, allié en cyan).
Cause : toutes ces vues lisent `Palette.TeamColor(siège)`, une couleur fixe par siège (siège 1 = rouge), quelle que soit l'équipe.

### Correction

Une seule source : `Palette.AssignSeatColors(équipes, joueur local)`, appelée par `MatchScene.Setup`, colore chaque siège depuis le point de vue du joueur.
Le joueur reste bleu ; les alliés prennent cyan, vert, violet ; les adversaires rouge, orange, jaune, rose.
Les adversaires sont servis d'abord : un adversaire seul contre sept alliés garde le rouge, et un allié ne reçoit jamais le rouge ni l'orange tant qu'il reste une autre couleur.
En 1 contre 1 rien ne change (bleu contre rouge).
Le menu Nouvelle partie montre les mêmes couleurs, recalculées à chaque changement d'équipe (`MatchSetupPanel.Refresh`).
Le `--teamcheck` vérifie maintenant qu'aucun allié n'est rouge et que chaque joueur a sa couleur.
Au-delà de 8 sièges (impossible aujourd'hui), `Palette.SeatColors` lève une exception plutôt que de donner deux fois le bleu.

Conséquence à connaître : deux joueurs humains d'une même partie en ligne ne verront pas les mêmes couleurs (chacun se voit bleu, ses adversaires rouges), comme l'option « couleurs d'équipe » des RTS. C'est de l'affichage seul : la simulation n'en sait rien.

## 3. Textes de 9 px

### Le défaut existait

L'interface est dessinée sur un canevas de 1600x900 réduit à 80 % en 1280x720.
Les tailles 10, 11 et 12 y tombent à 8, 8,8 et 9,6 pixels réels.
Elles étaient dans : le Gouvernement (descriptions des décrets, étiquettes Vertueux et Prédateur, génie, énergie), le guide « Prochaine étape », les boutons de commande (coût en 10, touche en 12, pastille en 11), les boutons d'ouvriers et militaires inactifs, la liste des joueurs (« Votre équipe », « Adversaires »), les axes des courbes de l'écran de fin, les losanges des moments clés, le compteur de file de production et le numéro des points de passage.

### Correction

Taille minimale de 13 (10,4 pixels réels en 1280x720), posée comme `UiTheme.MinTextSize`.
Tous les textes plus petits passent à 13.
Le coût des boutons de commande ne tenait pas à 13 dans 54 pixels de large (« 2500 2500 » du Projet planétaire mesure 62 pixels en gras 13) : les boutons passent de 54x52 à 66x54, pris sur le panneau de sélection qui avait de la place.
La colonne en haut à gauche (ouvriers et militaires inactifs, Gouvernement) passe de 150 à 172 pixels pour que « 188 militaires inactifs » tienne sur une ligne en 13 ; la barre du haut garde la place correspondante de chaque côté.
Garde-fou : `UiTheme.TextsTooSmall` parcourt tous les textes visibles (Label, RichTextLabel, Button) et liste ceux sous 13.
Le selftest l'appelle à chaque contrôle de mise en page, à côté de `Hud.LayoutBoxes()` ; le `--teamcheck` l'appelle aussi (liste des joueurs, visible seulement à 3 joueurs et plus) et le `--endcheck` sur chaque onglet de l'écran de fin.
Je l'ai vérifié en le rendant plus strict (14) : il signale bien les textes concernés, puis je l'ai remis à 13.
Les textes dessinés à la main (courbes, marqueurs, pastille de file) et les infobulles ne passent pas par lui : je les ai relevés un par un.

## Replays de référence

Les quatre replays de `ReferenceReplayTests` passent sans être régénérés : aucun n'est à 3 joueurs, et seule la carte à 3 joueurs a changé.
Je ne les ai donc pas régénérés.
La preuve que rien d'autre n'a bougé : mêmes empreintes d'état à chaque point de contrôle de ces replays, et mêmes empreintes de partie que `main` à 2, 4, 5, 6, 7 et 8 joueurs, en 2v2 et en 3v3, sur Highlands et Lakes.
Une sauvegarde ou un replay à 3 joueurs fait avant ce changement rejoue désormais une autre carte : il sera signalé divergent.
Je n'ai pas incrémenté le format des replays, ce qui invaliderait aussi tous les autres.

## Vérifications

- `dotnet build Kardashev.slnx` : 0 avertissement, 0 erreur.
- `dotnet test Kardashev.slnx` : simulation 244 réussis et 2 ignorés, réseau 62 réussis.
- `--selftest` : 175 sur 175 en 1600x900 et en 1280x720, captures regardées (production, grille de commandes, Gouvernement, inactifs, Projet planétaire).
- `--teamcheck` en 1280x720 : OK ; allié cyan dans la liste, sur la minicarte, sur ses bâtiments et sur l'écran de fin.
- `--endcheck` en 1280x720 : OK, aucun texte sous 13 dans les cinq onglets.
- Revue adverse par un sous-agent, constats traités (voir « Remonté »).

## Remonté

- Le siège 0 gagne encore moins que les autres, à 3 joueurs (22 % au lieu de 33 %) mais aussi en 1 contre 1 et en équipes, sur des cartes symétriques.
  C'est un biais lié à l'index du joueur, pas à la carte : à chercher dans les départages par ordre d'Id de la simulation ou des bots, hors de mon périmètre.
- En ligne, deux joueurs d'une même partie ne verront pas les mêmes couleurs : chacun se voit bleu, ses alliés en couleurs froides, ses adversaires en rouge, orange, jaune, rose.
  `MatchScene.LocalPlayer` vaut toujours 0 aujourd'hui : quand un joueur en ligne occupera un autre siège, il faudra le renseigner pour que ses couleurs soient calculées de son point de vue.
- Les boutons de commande sont plus larges (66 au lieu de 54 pixels) et la colonne en haut à gauche aussi (172 au lieu de 150) : la grille de commandes prend un peu plus de place sur le panneau de sélection.
- Revue adverse : `_sessions/2026-12-07-rts-futuriste-mvp/revue-finitions-age1.md`.
  Corrigés : rapport mis à jour, garde-fou de taille de texte étendu à `--teamcheck` et `--endcheck`, vérification des couleurs alliées limitée au rouge (avec 7 alliés, l'orange est forcément pris), couleur rouge nommée (`Palette.FirstEnemyColor`), exception au-delà de 8 sièges, commentaires périmés.
  Écartés : incrémenter le format des replays (invaliderait tous les replays pour un changement qui ne touche que les cartes à 3 joueurs), contrôler les infobulles et les textes dessinés à la main (relevés à la main, un garde-fou demanderait de lire le rendu).
