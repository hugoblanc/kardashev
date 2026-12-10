# Maquette : passer dans l'espace aux âges 2 à 4

Rapport de la maquette du 7 décembre 2026, à lire avec les captures de `docs/design/captures/espace-plateau-*.png`.
La maquette se lance avec `--proto space-board` (voir « Rejouer la maquette » en fin de document).

## En bref

Chaque âge est un plateau RTS vu du dessus, joué avec la caméra RTS du jeu.
C'est le cadre posé par Hugo le 7 décembre après avoir vu la première maquette, et cette maquette montre qu'il tient visuellement aux quatre échelles.
Des gestes de l'âge 1, la maquette joue la sélection au cadre et l'ordre de déplacement ; la récolte et le combat y tournent seuls, la construction et l'ordre d'attaque ne sont pas maquettés.
Les quatre cartes vivent en même temps : on descend dans une planète, on remonte en dézoomant, et la Chine a des positions sur chaque carte.

Recommandation : retenir les plateaux par âge, une simulation par carte dans le même moteur lockstep, et mettre à jour le GDD qui prévoit encore la carte gigogne et un graphe galactique (détail en fin de rapport).

## Le cadre posé par Hugo

- Pas de changement de genre : pas de galaxie en graphe à la Stellaris, pas de caméra libre autour d'un globe.
- Chaque âge reste un RTS sur un plateau vu du dessus, avec la même caméra et les mêmes actions qu'à l'âge 1 : sélection au cadre, récolte, construction, combat.
- Seuls l'échelle, les ressources et les unités changent.
  Références : Sins of a Solar Empire, Homeworld.
- Les cartes des âges précédents restent jouables : on peut retourner sur Terre.
- Pour éliminer une civilisation, il faut la battre sur toutes les cartes qu'elle occupe.

## Ce que montre la maquette

La maquette joue une visite commentée de 46 secondes (horloge de la maquette à pas fixe de 1/60 s, moteur lancé avec `--fixed-fps 60`), puis rend la main au joueur.
Toutes les images viennent de cette visite (`--screenshot-series`), dans l'ordre.

### Âge 3, le système solaire en plateau (la priorité)

| Capture | Ce qu'elle montre |
| --- | --- |
| `espace-plateau-01-3-systeme.png` | Le cœur du plateau de 240 sur 240 unités : Soleil au centre, planètes immobiles, territoires bleus (vous) et rouges (Chine), ceinture d'astéroïdes, premier pétale de l'essaim de Dyson. Saturne et Uranus sont aux bords de la carte, hors de l'image. |
| `espace-plateau-02-3-selection-au-cadre.png` | Neuf frégates prises d'un cadre, anneaux verts, panneau de sélection en bas (ses boutons d'ordres sont des leurres), minimap à gauche. |
| `espace-plateau-03-3-ordre-de-mouvement.png` | La flotte part vers Jupiter sur un clic droit, en formation et en ligne droite, sans couloir. |
| `espace-plateau-04-3-combat-jupiter.png` | Combat devant Jupiter : les vaisseaux tirent seuls dès qu'un ennemi est à portée, l'onglet « Système solaire » est marqué « combat ». |
| `espace-plateau-05-3-recolte-ceinture.png` | Récolteurs qui font la navette entre un gisement de la ceinture (lueur orange) et la station de Mars. |

Le plateau reprend un choix de Sins of a Solar Empire : les planètes ne tournent pas, parce qu'une carte qui bouge se joue mal, et les distances sont compressées.
Au dézoom maximal, l'écran tient du Soleil à Jupiter ; Saturne et Uranus restent aux bords de la carte.
Les bases sur les planètes sont les vrais modèles de bâtiments du jeu (centre spatial, mine, panneaux solaires, fusion), posés sur la sphère à l'échelle réduite.
Les stations en orbite remplacent le QG comme point de dépôt.

### Âge 2, la Terre et son orbite en plateau

| Capture | Ce qu'elle montre |
| --- | --- |
| `espace-plateau-07-2-orbite-terrestre.png` | Le globe posé au milieu du plateau comme un relief, trois orbites où l'on construit, l'ascenseur spatial, l'anneau de débris, la Lune et sa base, le point L1 disputé. |
| `espace-plateau-08-2-cargos-vers-la-lune.png` | Les cargos font la navette entre le régolithe à hélium-3 près de la Lune et le dock en orbite basse ; au fond, les flottes se battent à L1. |

Le globe est la Terre de la maquette précédente, tournée pour que les États-Unis fassent face à la caméra.
La région du joueur (cercle bleu) et celle de la Chine restent visibles sur le globe : c'est là qu'on redescend sur l'âge 1.

### Âge 4, un bras galactique en plateau

| Capture | Ce qu'elle montre |
| --- | --- |
| `espace-plateau-13-4-bras-orion.png` | Une portion du bras d'Orion sur 300 sur 240 unités : douze étoiles proches, quatre à vous, trois à la Chine, deux nébuleuses, une source de matière exotique. |
| `espace-plateau-14-4-assaut-sirius.png` | Douze croiseurs envoyés d'un clic droit sur Sirius ; il en reste neuf au moment de l'image, en plein combat dans le territoire chinois. |

Il n'y a ni graphe ni couloir : les flottes traversent le vide comme les unités traversent la carte de l'âge 1.
Les étoiles sont les sites de construction (la base de cet âge est un essaim de Dyson autour de l'étoile), les nébuleuses sont les champs de récolte.

### Âge 1, toujours en jeu

`espace-plateau-10-1-terre-toujours-en-jeu.png` est la vraie simulation de l'âge 1, jouée par deux IA de niveau Normal depuis le début de la maquette, rendue par le `WorldView` du jeu (le composant qui dessine une partie) et vue par la même caméra qu'en match.
Elle a continué de tourner pendant que la maquette montrait les autres cartes.
Les commandes du joueur n'y sont pas branchées : sur cette carte, la maquette ne fait que regarder la partie des IA.

### Passer d'une carte à l'autre, aller et retour

| Capture | Ce qu'elle montre |
| --- | --- |
| `espace-plateau-06-raccord-descente-vers-orbite.png` | Descente du système vers l'orbite : la dernière image du système grossit et s'efface sur la carte de l'orbite, qui s'ouvre centrée sur la Terre. |
| `espace-plateau-09-raccord-descente-vers-sol.png` | Descente de l'orbite vers le sol, par le cercle doré posé sur les États-Unis. |
| `espace-plateau-11-raccord-remontee-vers-orbite.png` | Remontée du sol vers l'orbite : l'image de la base rétrécit dans le globe pendant que la caméra recule. |
| `espace-plateau-12-raccord-remontee-vers-bras.png` | Remontée du système vers le bras galactique : le système entier rétrécit dans l'étoile « Soleil ». |

Les gestes :

- **Descendre** : double-clic sur un cercle doré (Terre sur le système, États-Unis sur le globe, Soleil sur le bras), ou clic sur l'onglet de la carte.
- **Remonter** : molette arrière en butée de dézoom, ou clic sur l'onglet.
  On ouvre alors la carte du dessus centrée sur l'endroit qu'on quitte.
- **Le raccord** : l'image figée de la carte quittée reste sous le HUD, grossit (descente) ou rétrécit (remontée) en s'effaçant en 1,1 seconde, pendant que la caméra de la nouvelle carte part du zoom correspondant et se pose en 1,5 seconde.
  Mon avis, à confirmer en jouant : c'est assez rapide pour ne pas casser le rythme, et cela se lit comme un zoom sans en avoir le coût.

### Le HUD multi-cartes

À droite, un onglet par carte de la partie, avec une pastille par civilisation présente et un signal « combat » quand les vaisseaux jouets s'y battent (pas pour les combats de l'âge 1).
En haut, les ressources de la carte affichée (elles changent d'un âge à l'autre) et la règle d'élimination : « Chine : présente sur 4 cartes - pour l'éliminer, la battre sur chacune ».
Ce compteur montre l'idée mais ne bouge pas : les présences viennent des territoires posés au départ et ne sont jamais retirées.
Ce HUD est propre à la maquette, le HUD du jeu n'a pas été touché.

## Ce que la maquette fait, et ce qu'elle simule pour de faux

- **Vrai** : la caméra est la `RtsCamera` du jeu (inclinaison 55°, molette, bords d'écran, touches ZQSD) ; par plateau ne changent que la taille de carte, les bornes de zoom, le plan lointain et la compensation du HUD.
- **Vrai** : l'âge 1 est la simulation du jeu, jouée par les IA, et elle tourne pendant qu'on regarde ailleurs.
- **Vrai** : les quatre cartes avancent à chaque image, même cachées, et l'onglet signale un combat de vaisseaux sur une carte qu'on ne regarde pas.
- **Vrai** : en jeu libre, sélection au cadre et clic droit de déplacement sur les plateaux 2 à 4, double-clic sur un cercle doré pour descendre, molette en butée pour remonter.
- **Factice** : les vaisseaux des âges 2 à 4 sont des unités jouets du client, pas des entités de la simulation.
  Règles jouets : déplacement en ligne droite, tir à 13 unités toutes les 0,9 seconde, 12 % de coque par tir, navette de récolte avec 1,5 seconde de chargement.
  Les vaisseaux de guerre ne tirent que sur les vaisseaux de guerre, pour que les boucles de récolte restent visibles sur les images.
- **Factice** : pas d'ordre de récolte ni d'attaque. Le combat se déclenche seul à portée, et un clic droit sur des récolteurs les envoie à l'endroit cliqué, gisement ou non.
- **Factice** : les bâtiments des planètes sont décoratifs, on ne construit rien. Les cinq boutons du panneau de sélection sont des leurres.
- **Factice** : le compteur d'élimination est figé (voir le HUD multi-cartes).
- **Factice** : l'âge 1 n'accepte aucune commande du joueur dans la maquette.
- **Factice** : pas de brouillard de guerre sur les cartes spatiales.

## Comparaison des trois pistes essayées

La première maquette (A, une carte par âge reliée par un dézoom cinématique, avec un globe en caméra libre et une galaxie en graphe) a été écartée par Hugo parce qu'on cessait de jouer à un RTS.
La piste B (une carte unique qui s'étend en zoom continu jusqu'au système solaire) est résumée plus bas.

| Critère | Plateaux par âge (retenue) | A : dézoom cinématique, globe et graphe | B : carte unique, zoom continu |
| --- | --- | --- | --- |
| Spectacle | Bon : quatre plateaux lisibles, raccords zoomés en 1 seconde. Moins grandiose qu'un vrai zoom continu. | Le plus cinématique, mais le spectacle est une cinématique, pas du jeu. | Fort sur le papier ; en pratique, de 30 km au système solaire on ne voit plus rien sans icônes. |
| Lisibilité en jeu (jugement sur captures, pas joué) | La meilleure : même caméra, même grammaire de sélection et d'ordres à chaque âge. | Faible aux âges 2 et 4 : caméra orbitale et graphe abstrait changent le genre. | Faible : planètes et unités sous le pixel, tout passe par des icônes d'écran. |
| Coût de développement | Moyen : une simulation par carte, un HUD multi-cartes, des raccords simples. | Moyen pour la cinématique, élevé pour faire du globe et du graphe des jeux à part entière. | Très élevé : terrain planétaire à niveaux de détail, origine flottante, pathfinding multi-échelle. |
| Risques techniques | Coût CPU de quatre cartes simulées ensemble ; règles de transfert d'unités entre cartes. | Deux ou trois jeux à équilibrer au lieu d'un. | Précision float32, ombres et shaders de terrain qui supposent une carte plate à l'origine. |
| Compatibilité lockstep (Fix 48.16) | Bonne : chaque carte a ses coordonnées propres, au plus 300 unités, très loin de la limite. | Bonne pour les cartes, sans objet pour la cinématique. | Mauvaise : les distances débordent dès 46 341 unités. |

## La piste B en un paragraphe

La piste B a été maquettée puis abandonnée, mais deux mesures restent utiles.
Côté simulation, `Fix` est en virgule fixe 48.16 et un produit déborde dès que le résultat dépasse 2^31 : mesuré, `FixVec2.Distance` est juste jusqu'à 46 340 unités et renvoie 0 dès 46 341 ; une carte unique en mètres réels déborde donc dès 46 km, avant même l'orbite basse.
Côté rendu, le float32 de Godot avance par pas de 0,5 m à 6 371 km du centre (le rayon terrestre) et de 16 km à 150 millions de km (la distance Terre-Soleil) ; avec l'origine de rendu au Soleil, la caméra et le point qu'elle vise tombaient sur le même nombre et la vue devenait inutilisable, il fallait donc une origine flottante.
Enfin, un plan lointain de caméra à 1e13 faisait échouer le découpage des lumières de Godot (erreurs `create_frustum_points`), et les shaders de terrain et de brouillard du jeu supposent une carte plate posée à l'origine.

## Recommandation

Retenir les plateaux par âge, pour trois raisons.

1. **C'est le cadre d'Hugo et il tient visuellement** : les quatre plateaux se lisent avec la même caméra et la même sélection, sans changement de genre (jugé sur les captures).
2. **C'est le moins risqué techniquement** : chaque carte reste petite en coordonnées, donc `Fix` et le float32 restent loin de leurs limites, et le moteur lockstep n'a pas à changer de nature.
3. **L'architecture est déjà prévue** : `design-age3-4-stellaire-galactique.md` (section 3.3) demande que la carte soit une instance d'un « Théâtre » et pas un singleton, avec l'échelle en paramètre.
   Les plateaux sont exactement cela, avec plusieurs Théâtres actifs en même temps au lieu d'un seul.

Ce que cela implique pour la simulation, à concevoir avant d'écrire du code (inférence, non maquettée) :

- `Simulation.Step` fait avancer tous les Théâtres d'une partie au même tick, dans un ordre fixe, pour rester déterministe.
- Chaque entité porte l'identifiant de son Théâtre ; un passage de carte (lancement depuis un centre spatial, atterrissage) est une commande comme une autre.
- Le coût CPU croît avec le nombre de cartes actives : à mesurer avec `--perf` dès le deuxième Théâtre.
- La victoire par élimination compte les Théâtres où une civilisation garde des bâtiments ou des unités.

## Ce qui contredit le GDD et reste à trancher

- `GDD.md` (ligne 114) et `design-age3-4-stellaire-galactique.md` (section 3.2) retiennent la carte gigogne, où la carte d'un âge devient une tuile simulée en mode agrégé, et ne permettent de redescendre que « rarement ».
  Le cadre d'Hugo dit l'inverse : les cartes précédentes restent jouables en plein.
- `GDD.md` (ligne 112) et `design-age3-4-stellaire-galactique.md` (ligne 128) décrivent l'âge 4 comme un graphe de systèmes ; Hugo l'a écarté.
- `design-age2-planetaire.md` (ligne 68) fait de l'orbite une deuxième couche de la carte de l'âge 2, affichée par un bouton, où les unités tournent seules sur six orbites.
  La maquette en fait une carte séparée où les flottes vont librement.
- `GDD.md` (ligne 111) et `design-age3-4-stellaire-galactique.md` (lignes 41 à 44) prévoient un retard des ordres à la vitesse de la lumière à l'âge 3 ; dans la maquette, les ordres sont instantanés.
- À trancher : combien de cartes un joueur peut-il gérer en même temps sans que le jeu devienne de la micro-gestion à quatre écrans ?
  Pistes : automatiser les cartes anciennes (gouverneur), ou limiter le nombre de cartes actives par âge.
- À trancher : la taille des plateaux et la vitesse des flottes, qui décident du tempo de chaque âge.

Le présent rapport ne modifie pas ces documents ; il faut les mettre à jour une fois ces questions tranchées.

## Ce qui n'a pas été vérifié

- Les commandes en jeu libre (cadre, clic droit, double-clic sur un cercle doré, molette en butée, onglets) ont été écrites mais pas jouées à la souris : seule la visite automatique a été capturée.
- Aucune mesure de performance avec quatre cartes actives : la maquette ne simule pour de vrai que l'âge 1.
- Le démarrage simule 9 minutes de partie de l'âge 1 avant la première image ; ce temps n'a pas été mesuré.
- Le HUD de la maquette a été regardé en 1600 x 900 et en 1280 x 720 sur la visite automatique ; les captures du dossier sont réduites à 1280 pixels de large.
- La lisibilité des cartes spatiales sans les légendes de la maquette n'a pas été évaluée.

## Rejouer la maquette

```sh
dotnet build game/Game.csproj
GODOT=tools/godot.sh   # sans prendre le focus (CLAUDE.md)
$GODOT --path game --proto space-board                                      # visite commentée, puis jeu libre
$GODOT --path game --proto space-board --board 3                            # directement sur le système solaire, en jeu libre
$GODOT --path game --fixed-fps 60 --proto space-board --screenshot-series /tmp/plateaux   # rejoue la visite à pas fixe et enregistre les 14 images
```

Le code est dans `game/prototypes/space/` : `Boards/Board.cs` (un plateau et ses règles jouets), un fichier par carte (`GroundBoard`, `OrbitBoard`, `SolarBoard`, `ArmBoard`), et le globe dans `Earth.cs`, `Boards/BoardProto.cs` (la visite, les entrées et les raccords) et `Boards/BoardHud.cs` (le HUD multi-cartes).
