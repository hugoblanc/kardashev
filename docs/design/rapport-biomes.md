# Rapport : biomes, relief et météo de la Terre (âge 1)

Branche `worktree-agent-a5093c9b3b2536d06`, partie de `930e3dc`.
Ce document décrit ce qui est en jeu, avec les chiffres ; les règles vivent dans `src/Sim/Content/GameContent.Terrain.cs` (contenu, donc protocole) et `src/Sim/Simulation.Terrain.cs`.

## Types de carte

Le menu solo et le menu réseau proposent neuf types, chacun avec une infobulle (`game/scripts/Ui/MapTypeNames.cs`).
Continent et Lacs sont inchangés (plats, tempérés).
Les sept autres ont du relief, des climats et des ressources posées par le générateur (`src/Sim/World/MapGenerator.Biomes.cs`) :

| Type | Climat | Ce qui change le jeu |
| --- | --- | --- |
| Montagnes et cols | alpin | Une crête rocheuse entre chaque paire de bases, franchie par un seul col ; un massif enneigé au milieu. |
| Désert | désert, oasis | Mesas à rampe riches en métal, oasis à palmiers, métal au milieu face à chaque siège, tempêtes de sable. |
| Toundra | toundra | Lacs qui gèlent l'hiver et se traversent, plus d'hiver au-delà de +2 °C. |
| Jungle | jungle | Collines boisées, lac central, rivières franchies seulement à des gués. |
| Savane | savane | Plaine, plateau central à rampes avec 12 gisements, points d'eau. |
| Archipel | jungle, plages | Une île par base, une île entre deux voisins, une au milieu, reliées par des bancs de sable à gué ; chaque île porte bois et métal. |
| Pangée | tous | Les climats tournés comme les sièges, rivières à gué, lacs qui gèlent. |

Biomes dessinés : tempéré, désert, oasis, toundra, jungle, savane, alpin, plage.
Chacun a sa couleur de sol (qui change avec l'altitude : grès des mesas, éboulis puis neige en montagne), ses roches, son décor (cactus, fougères, termitières, bois flotté...), ses forêts et ses gisements.
Huit modèles neufs dans `art/models/` : `forest_desert`, `forest_tundra`, `forest_jungle`, `forest_savanna`, `ore_desert`, `ore_snow`, `ore_jungle`, `decor_biomes`.
Le métal garde ses cristaux jaunes partout ; seule la roche qui les porte change (grès, granite enneigé, basalte).

## Relief : règles et chiffres

L'altitude est un entier par case ; le client la dessine à 10 cm par unité.
Deux cases marchables voisines ne diffèrent jamais de plus de 6 (`Relief.MaxClimb`) : une marche plus raide est une falaise, peinte en roche par le générateur.

- Tir d'en haut : +25 % de dégâts si le tireur est au moins 8 unités plus haut, -25 % s'il est 8 plus bas.
- Portée : un tireur à distance (portée de 2 cases ou plus) à 16 unités au-dessus de sa cible porte une case plus loin.
- Vue : une crête cache ce qui est derrière (ligne de vue à hauteur d'yeux, 4 unités au-dessus du sol) ; une falaise ne cache pas le plateau qu'elle porte.
  Une unité ne choisit pas une cible qu'elle ne voit pas, et ne tire pas sur elle même sur ordre : elle la poursuit, autour ou par-dessus la crête.
  Le brouillard de guerre suit la même règle.
- Pente : chaque unité d'altitude gravie d'une case à l'autre coûte 7 % de vitesse (une marche de 6 coûte 42 %) ; descendre ne coûte rien.
  Le calcul de chemin compte ce temps : entre deux chemins de même longueur, il prend celui qui ne monte pas.
- On ne construit pas sur une pente de plus de 3 sous l'emprise.
- Les unités volantes ignorent tout le relief.

## Les trois idées hors du genre

Choisies parce qu'elles changent les décisions du joueur sans demander d'interface nouvelle, et qu'elles se lient au climat, le cœur du jeu.

1. **Gués.**
   Les rivières de la jungle et de la Pangée, et les bancs de sable de l'archipel, ne se franchissent qu'à des gués : vitesse divisée par 2, tir -25 % depuis le gué, aucune construction.
   Un gué est un point de passage obligé, donc un lieu de bataille et d'embuscade lisible.
2. **Saisons et lacs gelés, liés au réchauffement.**
   Toundra et Pangée ont des années de 7 minutes ; l'hiver dure 150 s, les lacs gèlent et se traversent (vitesse 85 %), ce qui ouvre des raccourcis vers l'ennemi.
   Le dégel est annoncé 20 s avant ; qui reste sur la glace rejoint la rive à la nage, ou se noie s'il est à plus de 8 cases d'une rive.
   Au-delà de +2 °C de réchauffement, il n'y a plus d'hiver : les raccourcis disparaissent.
   Une civilisation qui pollue se ferme ses propres routes d'hiver, ce qui donne au climat un effet tactique direct.
3. **Tempêtes de sable.**
   Sur le désert, des tempêtes de 9 cases de rayon tournent autour du milieu (un tour en 6 minutes), sans jamais s'approcher des bases.
   Dedans, la vue et la portée tombent à 3 cases et la vitesse à 80 % : une armée peut s'y cacher, ou s'y faire surprendre.

Écartées : volcans et séismes (aléatoires, donc frustrants en compétitif), marées (trop proches des gués pour le coût).

## Équité des départs

Mesurée par `--players N --map TYPE --fairness` sur 5 graines, en temps de marche (une montée ou un gué comptent le temps qu'ils coûtent).
Ressources à 20 cases identiques partout (minerai : écart 0, forêt : 1 au plus).
Écart le plus grand, toutes colonnes, à 2, 4 et 8 joueurs : Continent 2/3/3, Lacs 1/1/3, Montagnes 3/3/6, Désert 2/2/3, Toundra 2/2/3, Jungle 5/2/3, Savane 2/2/5, Archipel 3/3/4, Pangée 2/2/3.
Les écarts au-delà de 3 sont dans la colonne « marche vers le centre » seulement, à 8 joueurs (les huit directions de marche ne tombent pas pareil sur chaque siège) et sur une graine de jungle à 2 joueurs.
Le générateur est symétrique par rotation autour du vrai milieu de la carte : la revue a comparé chaque case à son opposée sur les sept types, 0 à 4 cases différentes sur 9 216.

Sur l'archipel, le siège p1 a d'abord gagné 14 parties sur 18 en Normal contre Normal.
La revue a montré que c'est le pays et non le siège : les séries mettent toujours les États-Unis en p0 et la Chine en p1 ; à pays égal, 20-19 et 18-16 sur 40 parties.

## Bots sur les nouvelles cartes

Fichiers bruts : `_sessions/2026-12-07-rts-futuriste-mvp/mesures-biomes/`.
Pour chacun des huit types (et Continent en contrôle) : 6 parties Facile contre Difficile, Normal contre Normal, Difficile contre Difficile, et 3 parties à 4 Difficile, 40 minutes.

- Facile contre Difficile : Difficile gagne 6 sur 6 partout, en 13 minutes environ.
- Normal et Difficile en miroir : toutes les parties finissent, par conquête ou projet planétaire, entre 15 et 23 minutes en moyenne.
- Cinq parties étaient nulles à 40 minutes (archipel, jungle et Pangée à 4, une Pangée en 1v1) : rejouées sur 80 minutes, toutes finissent, sauf une partie d'archipel où les deux bots n'avaient plus de métal.
  D'où les ressources sur chaque île ; depuis, 15 parties d'archipel sans nul.
- Aucun bot bloqué : la revue a lancé 210 recherches de chemin par type entre bases voisines, toutes abouties.

## Performances

Client, carte la plus grande (huge, 4 joueurs, brouillard levé, 1600x900, 20 s mesurées) : temps moyen par image Continent 16,1 ms, Montagnes 15,7, Désert 14,7, Jungle 13,7, Pangée 9,5 ; p95 entre 16,7 et 18,1 ms.
Pas de régression notable par rapport à Continent ; le relief ajoute des triangles (1,37 M contre 0,99 M sur Montagnes).
Simulation (`--perf --map TYPE`, 4 Difficile, 20 min) : 0,13 à 0,16 ms par tick en moyenne, contre 0,14 sur Continent.

## Réseau, replays, sauvegardes

Les 16 réglages de terrain font partie du contenu : l'empreinte de contenu change, deux versions différentes refusent de jouer ensemble.
Le replay de référence de l'âge 1 sur Montagnes (`src/Sim.Tests/Data/reference-age1-1v1-hard-easy-highlands-seed7.txt.gz`) a été réenregistré : la carte et le combat y ont changé.
Les états nouveaux (glace, tempêtes) se déduisent du tick et du climat, déjà dans le hash d'état ; une sauvegarde étant un replay, l'hiver est reproduit.

## Captures à regarder d'abord

Dossier `_sessions/2026-12-07-rts-futuriste-mvp/captures-biomes/`, en 1600x900 et 1280x720, une planche par résolution (`planche-1600x900.png`, `planche-1280x720.png`).
Pour chaque type : `1-base` (base de départ), `2-dessus` (carte entière, brouillard levé), `3-relief` et `3-relief-jeu` (point le plus haut, de près et à la distance de jeu), `4-gue`, `5-tempete`, `6-foret-<climat>`, `7-metal-<climat>`, `8-lac-gele`.
À regarder d'abord :

1. `highlands-...-2-dessus` et `highlands-...-3-relief-jeu` : les crêtes, les cols et le massif enneigé.
2. `desert-...-3-relief-jeu` et `desert-...-5-tempete` : une mesa et une tempête de sable.
3. `tundra-...-8-lac-gele` : un lac gelé en hiver, avec le message de l'hiver.
4. `jungle-...-4-gue` et `archipelago-...-2-dessus` : les gués et les bancs de sable.
5. `pangaea-...-2-dessus` : tous les climats sur une même carte.

## Questions pour Hugo

1. Le dégel doit-il vraiment noyer (règle plus dure : sauvetage à 2 ou 3 cases), ou le renvoi à la nage suffit-il ?
2. Les tours profitent du bonus de dégâts en hauteur mais pas de la case de portée en plus : les aligner ?
3. Le bord de carte (mur de rochers sur fond noir) est traité par un autre agent (`MapSurroundings.cs`) : à vérifier ensemble après fusion.
4. Faut-il un type de carte « aléatoire » qui tire l'un des neuf ?
5. `Main.cs`, hors de mon périmètre, liste encore `continent|lakes|highlands` dans son aide, alors que `--map` accepte déjà les neuf noms.

## Vérification

La ligne `VERIFY full` de la pointe de la branche est dans la copie de ce rapport du dossier de session.
Revue adverse : `_sessions/2026-12-07-rts-futuriste-mvp/revue-biomes.md` ; corrigé : tir à travers une crête, marches trop raides aux cols à 3 joueurs et plus, lacs gelés dessinés en terre après un chargement en hiver, textes du dégel, mesure du centre, code mort.
Écarté : portée des tours en hauteur (question 2), ralenti de pente qui ne porte que sur la moitié du pas (effet faible, mesures des bots inchangées), poussée en diagonale par un coin de falaise (non reproduite), coût du brouillard (mesuré dans le temps par image ci-dessus).
