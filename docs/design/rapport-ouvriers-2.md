# Rapport : répartition des ouvriers sur les forêts et les gisements

Session du 7 au 8 décembre 2026, retour d'Hugo en jouant : « quand t'essayes de les foutre à couper du bois, ils se rendent dedans, ils vont tous sur le même arbre, ils se répartissent pas suffisamment ».
La passe précédente (`rapport-gameplay-ouvriers.md`) donnait à chaque ouvrier sa place autour de sa cible, mais tous visaient encore le même arbre.
Ce qui change est dans `src/Sim` (déterministe), avec des tests de scénario dans `src/Sim.Tests/WorkerSpreadTests.cs`, plus un outil de capture côté client.

## Le problème, reproduit

Cinq ouvriers envoyés sur l'arbre le plus proche (cinq graines, 180 s, sonde headless) :

- les cinq travaillaient sur le même arbre, 4 arbres touchés par partie en moyenne ;
- 87 % du temps de travail se passait sur un arbre à trois ouvriers ou plus ;
- le corps d'un ouvrier entrait jusqu'à 0,27 case dans un arbre voisin, pendant 3 117 ticks-ouvrier : les places de coin, entre deux arbres, étaient à 0,25 case de l'arbre d'à côté, et les ouvriers coupaient les coins d'arbres en marchant.

Dans le client (`--workercheck`), les cinq ouvriers s'entassent autour d'un seul arbre : `docs/design/captures/ouvriers-2-avant.png`.

## Ce qui est corrigé

### 1. Un groupe se répartit sur plusieurs arbres

Chaque type de ressource a un plafond d'ouvriers par nœud, `ResourceNodeDef.MaxGatherers` : 2 par arbre, 3 par gisement.
Quand un ouvrier reçoit l'ordre de récolter un nœud plein, il prend le nœud de même type le plus proche du nœud cliqué (8 cases au plus) qui a de la place (`Simulation.PickNode`, nouveau fichier `Simulation.WorkSpots.cs`).
Un nœud a de la place s'il est sous son plafond et qu'une place autour de lui n'est tenue par personne, quel que soit le nœud de cet ouvrier : deux arbres voisins offrent parfois la même case.
Les ordres d'un groupe sont traités l'un après l'autre, chacun voit donc les choix des précédents.
Un arbre au cœur de la forêt, sans case libre autour, n'est jamais choisi tant qu'il y a mieux.
Si tout est plein, l'ouvrier partage plutôt que de rester inactif.
Les ouvriers d'autres joueurs comptent aussi : l'encombrement est physique.

### 2. Les ouvriers restent au bord des arbres et des gisements

- Une place se calcule dans sa case : à 0,08 case du bord de la cible, et à au moins 0,04 case de toute autre case bloquée (l'arbre d'à côté, l'eau, un bâtiment).
  Une case coincée entre deux arbres ne donne une place que si le corps y tient et atteint encore la cible.
- Une case fermée sur ses quatre côtés (ouverte seulement en diagonale entre deux arbres) n'est jamais une place : les chemins ne coupent pas les coins, elle est inaccessible, et chercher un chemin vers elle coûtait toute la carte, 7 800 cases explorées, toutes les 12 ticks.
- En marche, une unité ne coupe plus un virage (`CanCutCorner` dans `Simulation.Movement.cs`) si la ligne droite vers le point suivant frôle une case bloquée.
  Cela vaut pour toutes les unités terrestres, soldats compris.
- Un ouvrier est à sa place à 0,30 case près, mais seulement s'il ne touche aucun arbre (avant : 0,30 sans condition, il s'arrêtait parfois à 0,08 case du bord, le corps dans l'arbre).
- Un ouvrier poussé contre un arbre par des unités qui passent repart vers sa place.
  En partie de bots, j'en ai trouvé un qui se croyait muré et ne bougeait plus jusqu'à la fin : couvert par `A_worker_pushed_against_a_tree_walks_out_to_its_spot`.
- Une cible vraiment inaccessible fait abandonner l'ouvrier (il rapporte sa charge ou s'arrête) au lieu de relancer une recherche de chemin sur toute la carte toutes les 12 ticks.
  Le pathfinder répond à un but inaccessible par un chemin vers la case la plus proche : `PathToWorkSpot` vérifie donc que le chemin finit bien sur le but (`PathReaches`).

La caméra regarde vers le nord : le houppier d'un arbre cache celui qui se tient derrière, ce qui donne l'impression qu'il est dans l'arbre.
Les places à l'est et à l'ouest d'un arbre comptent donc pour une case de moins que celles au nord et au sud.
Pénaliser seulement le nord avantageait un coin de 1,4 % (les deux départs sont symétriques par un point, le nord de l'un est le sud de l'autre) : le test `Both_corners_gather_the_same_with_the_same_orders` l'a montré, d'où la pénalité sur les deux rangées.

### 3. Quand un arbre tombe

Le bûcheron cherche l'arbre le plus proche avec de la place dans un rayon de 12 cases autour de l'ancien, avec la même règle de plafond : deux bûcherons d'un même arbre peuvent repartir ensemble (le plafond est de 2), jamais trois sur un seul.
La case de l'arbre abattu est libérée immédiatement (`Map.Free` dans `UpdateGather`), sans attendre la fin du tick : un arbre qui n'était accessible que par elle redevient accessible pour le bûcheron d'à côté dans le même tick.

### 4. Le dépôt

Un porteur vise une place le long du mur du dépôt (`Entity.DropSpot`, comptée dans `ComputeHash`) : la plus proche, sauf si un autre porteur y va déjà et qu'une voisine est presque aussi proche.
Le chemin peut traverser l'emprise du dépôt si une place n'est pas accessible autrement ; le porteur dépose dès qu'il est à portée, avant d'y entrer.

## Mesures avant et après

Sonde headless (cinq graines, 180 s, ouvriers envoyés en groupe sur l'arbre le plus proche du QG) :

| | 5 bûcherons avant | 5 après | 10 bûcherons avant | 10 après |
| --- | --- | --- | --- | --- |
| Arbres travaillés par partie | 4,0 | 5,0 | 7,8 | 10,2 |
| Ouvriers au plus sur un arbre | 5 | 2 | 10 | 2 |
| Temps de travail sur un arbre à 3 ouvriers ou plus | 87 % | 0 % | 98 % | 0 % |
| Ticks-ouvrier où un corps entre dans un nœud | 3 117 | 0 | 11 159 | 61 |
| Profondeur maximale dans un nœud (case) | 0,275 | 0 | 0,272 | 0,011 |
| Paires de porteurs à moins de 0,4 case près du QG | 60 | 5 | 704 | 44 |
| Bois rapporté par partie | 545 | 543 | 1 039 | 1 013 |

Arbres de 40 de bois, cinq bûcherons, 240 s (abattages en chaîne) : 55 168 ticks-ouvrier sur un arbre à trois ouvriers ou plus avant, 406 après (les moments où tout est plein autour), bois rapporté 659 dans les deux cas.

Dans le client, `--workercheck` donne 2, 2 et 1 ouvriers par arbre à 10 s, contre 5 sur un seul avant : `docs/design/captures/ouvriers-2-apres.png`.
La capture du dépôt n'apprend rien avec cinq ouvriers (un porteur à la fois) : les chiffres du dépôt viennent de la sonde à dix.

## Économie des bots

Série `--series normal,normal --games 10 --minutes 45` :

| | Avant | Après |
| --- | --- | --- |
| Victoires A / B, côté p0 | 5 / 5, 8/10 | 5 / 5, 6/10 |
| Durée moyenne | 19,5 min | 20,2 min |
| 20 ouvriers atteints | 4 min 52 | 4 min 54 |
| Armée de 10 de population | 4 min 43 | 4 min 46 |
| Ouvriers à 10 min | 28 | 28 |
| Armée à 10 min | 75 | 74 |

Collecte totale par joueur en Normal contre Normal sur 20 graines (sonde) : 2 964 avant et 2 901 après à 5 min (-2,1 %), 9 074 avant et 8 819 après à 10 min (-2,8 %).
Le recul est le prix de l'espacement : avant, tous les ouvriers travaillaient sur le même point, le plus proche du dépôt.
J'ai écarté les autres causes une à une : sans redirection vers un autre nœud, la collecte remonte de 1,7 % ; le plafond des gisements (3 ou 5) ne change rien ; les places de dépôt et la tolérance d'arrivée non plus.
Il touche les deux camps de la même façon et les jalons de la série ne bougent que de 2 à 3 secondes.

Équité des coins : sur 20 graines, le coin 0 collecte plus que le coin 1 dans 12 parties (8 avant).
Une version intermédiaire était à 17 sur 20 : un ouvrier n'arrivait pas assez exactement sur sa place, poussé par des unités qui passaient, et la poussée de séparation n'est pas symétrique ; la tolérance de 0,30 case sans contact d'arbre l'a corrigé.
Les mêmes ordres donnés dans les deux coins rapportent la même chose à 1 % près (test `Both_corners_gather_the_same_with_the_same_orders`).

Performance (`--perf`, 4 bots Difficile, 15 min) : 0,098 ms par tick en moyenne contre 0,143 avant, p99 0,27 contre 0,66, 20 cases explorées par recherche A* contre 41.

## Vérifications

- `dotnet build Kardashev.slnx` : 0 avertissement.
- `dotnet test Kardashev.slnx` : 109 tests Sim (1 ignoré, existant) et 28 tests Net réussis.
- Tests de scénario ajoutés (`WorkerSpreadTests`) ; ceux de répartition, de profondeur, d'abattage et de dépôt échouent sur le code d'avant : répartition à deux par arbre près de l'arbre cliqué, arbre plein vers l'arbre libre le plus proche, trois mineurs par gisement, aucun corps dans un nœud (dix bûcherons et six mineurs pendant 150 s), abattages en chaîne sans regroupement ni ouvrier inactif, porteurs répartis le long du QG, ouvrier poussé contre un arbre, virage autour d'un arbre, équité des coins.
- Client : `--selftest` 95/95 en 1280x720 et 93/93 en 1600x900 (les deux contrôles de défilement aux bords ne se jouent que si la fenêtre a le focus), captures regardées.
- Outil ajouté : `--workercheck DOSSIER` (`game/scripts/Game/WorkerCheck.cs`, une ligne dans `Main.cs`) sélectionne cinq ouvriers, les envoie sur l'arbre le plus proche, échoue si plus de deux travaillent sur un même arbre à 10 s, et capture la forêt à 10 s et 60 s puis le QG.
  Ligne ajoutée dans les commandes de `CLAUDE.md`.

## Revue adverse

Rapport : `_sessions/2026-12-07-rts-futuriste-mvp/revue-ouvriers-2.md`.
Corrigés, chacun avec un test tiré de la reproduction du relecteur (fin de `WorkerSpreadTests`) :

- Haute : un porteur restait bloqué avec sa charge quand un bâtiment se construisait sur sa place de dépôt (vu en partie de bots, graine 4, minute 9).
  Arrivé au bout de son chemin sans être à portée, il recherche une place (`UpdateReturnCargo`).
- Moyenne : quand un bâtiment apparaissait sur son chemin, un bûcheron recalculait un chemin qui traversait son propre arbre (`FollowPath` ignorait l'emprise de la cible).
  L'emprise de la cible n'est plus ignorée que si le but est dedans.
- Moyenne : un arbre au bord d'une clairière fermée par d'autres arbres déclenchait 143 recherches sur toute la carte par minute, le chemin partiel étant pris pour un succès.
  Corrigé par `PathReaches` (section 2).
- Basses : test d'équité des coins sur quatre graines au lieu de deux, tolérance de 1,5 % (une livraison vaut 0,7 % ; sur 12 graines l'écart va dans les deux sens, 1,4 % au plus) ; branche morte retirée dans `FindReplacementSource` ; commentaires et chiffres des tests réalignés sur ce rapport ; `--workercheck` vérifie vraiment quelque chose.

Écarté : `CanCutCorner` rend le passage d'une brèche de deux cases un peu plus difficile pour les blindés (3 sur 16 restent coincés après 60 s, contre 1 avant).
Le bouchon existait avant, et laisser les blindés couper les coins les ferait passer à travers les arbres ; à surveiller en partie.

## Ce qui reste

- Le houppier cache encore un bûcheron placé au nord de son arbre quand l'arbre n'a de case libre qu'au nord (lisière nord d'une forêt dense) : c'est le cas des trois ouvriers du haut sur la capture d'après.
  Une correction dans la simulation ne peut pas être juste pour les deux coins ; la vraie correction est au rendu : estomper le houppier d'un arbre quand une unité se tient juste derrière lui (`ForestModel`).
  Je ne l'ai pas faite, ce fichier appartient à la direction artistique.
- Les mesures brutes et les sondes de mesure sont dans le scratchpad de session (`ouvriers-2/`), hors dépôt.
