# Rapport - finition des animations et des détails des modèles de l'âge 1

Objectif : que chaque objet raconte son état depuis la caméra RTS, sans lire le panneau du bas.
Chaque modèle a été regardé en planche (`--gallery <clé>`, `--anim`, `lineup`), puis en vraie partie.

## Ce que le joueur voit maintenant

### Améliorations achetées

Une amélioration s'applique à tous les bâtiments d'un type (`rapport-ameliorations.md`) : chaque bâtiment de ce type montre donc un indice de l'orientation achetée.
Chaque modèle Blender porte trois groupes cachés par défaut, `upg_neutral`, `upg_virtuous` et `upg_predatory`.
`EntityVisual` calcule pour chaque bâtiment les orientations possédées par son propriétaire (`ModelState.Upgrades`), et `GlbModel.ShowUpgrades` n'affiche un groupe qu'une fois le bâtiment achevé.

| Bâtiment | Neutre | Vertueuse | Prédatrice |
| --- | --- | --- | --- |
| Ferme | moissonneuse autonome qui balaie le blé rangée par rangée, demi-tour compris | goutte-à-goutte, cuve de pluie, haie | méga-bassine clôturée à la place du potager |
| Mine | poteau, ligne électrique et borne de recharge | garde-corps jaunes, panneau de certification | digue de résidus, boue, fissure et fuite ; les rails disparaissent |
| Quartier résidentiel | un étage de plus (le toit monte avec) | panneaux solaires sur les maisons | bardage bon marché et trace de suie |
| Complexe industriel | palettes de blindage réactif | conteneur de batteries et bornes | banc d'essai qui crache une fumée noire |
| Base militaire | caisses de gilets | tente d'accueil et banc | SUV noirs et conteneur de société militaire privée |
| Centrale thermique | turbine à gaz sous capot | colonne de captage : le panache noir devient un filet gris | suie au sol, filtres démontés, second panache noir sur la chaufferie |
| Parc solaire | sol blanc réfléchissant sous les rangées | conteneur de recyclage et vieux panneaux | tas de panneaux bon marché fendus |
| Centrale à fusion | quatre bobines supraconductrices givrées | radiotélescope de données ouvertes et kiosque | fûts de déchets jaunes, ruban de sécurité déchiré, gyrophares ambre |
| Centre d'affaires | mât hertzien du trading haute fréquence | étals de marché de l'économie solidaire | héliport et hélicoptère noir de l'actionnaire |

Le Centre de gouvernement n'a pas d'amélioration de bâtiment, donc pas d'indice.
Chaque planche de bâtiment montre deux poses de plus, « Neutre + vertueuse » et « Neutre + prédatrice ».

![Ferme : chantier, marche, grève, feu, améliorations](captures/animations-ferme.jpg)

![Thermique, solaire, fusion, affaires : les deux combinaisons d'améliorations](captures/animations-ameliorations-energie.jpg)

### Grève et dégâts, communs à tous

- Grève : un piquet se dresse devant le bâtiment, côté caméra : brasero aux flammes vacillantes, pancartes, banderole et un ouvrier de l'équipe (`art/models/picket.py`).
  Avant, une grève ne se voyait qu'à l'arrêt des animations.
- Dégâts : un bâtiment ou un véhicule (`Machine`) fume sous 60 % de vie, puis brûle sous 30 %.
- Les deux vivent dans `Models/Core/ModelDressing.cs`, créé à la première grève ou au premier dégât : une entité saine ne paie rien.

### Morts

Avant, toute entité disparaissait d'un coup dans un éclair et des cubes.
Maintenant le modèle reste un moment comme dépouille (`Render/WorldView.Deaths.cs`) :

- un fantassin ou un ouvrier bascule sur le côté et reste couché 2,5 s, sans cubes ;
- un char ou une artillerie s'immobilise, s'incline et fume ;
- un drone tombe en vrille ;
- un bâtiment s'affaisse dans sa poussière ;
- puis tout s'enfonce dans le sol et le nœud est libéré.

### Bûcherons cachés par les arbres

Quand un ouvrier récolte un arbre depuis le nord, le houppier le cachait à la caméra.
`WorldView.FindScreens` repère ces ressources (ouvrier en récolte à moins de 2 cases, au nord du nœud) et `ForestModel` estompe l'arbre à 55 % de transparence le temps de la récolte ; l'ombre reste pleine.
Vérifié avec `--workercheck`.

## Mesures

`--perf` (nouveau, `game/scripts/Main.Perf.cs`) mesure une partie chargée sur 20 s réelles : `--scenario militaire --players 4 --autoplay --fast 1 --perf 20 --perf-from 40 --zoom 28`, 384 entités à l'écran.

| Mesure | Avant | Après |
| --- | --- | --- |
| Mise à jour des modèles et effets, CPU | 0,67 à 0,71 ms (p95 0,82 à 0,89) | 0,57 à 0,58 ms (p95 0,75 à 0,76) |
| Rendu CPU | 0,82 ms (p95 1,0) | 0,71 à 0,72 ms (p95 0,90) |
| Appels de dessin | 1283 (max 1322) | 1323 (max 1346) |
| Triangles | 561 k | 561 k |

Le temps par image reste plafonné à 8,33 ms (120 Hz) même sans vsync sur ce Mac : il ne mesure rien, d'où les mesures CPU.
Le GPU Metal ne remonte pas son temps (0).
Les 40 appels de dessin de plus viennent des groupes d'améliorations visibles et des fumées ; les écarts de CPU restent dans le bruit d'une mesure à l'autre.

## Vérifications

- `dotnet build Kardashev.slnx` : 0 avertissement ; `dotnet test Kardashev.slnx` : 181 + 34 tests verts.
- `--selftest` en 1600x900 et en 1280x720 : 125/125 OK, captures regardées.
- Parties `--autoplay --fast 12 --sim-seconds 300` et `--scenario militaire` : les bots achètent des améliorations et elles se voient (héliport, cuve de pluie, moissonneuse, poteau de mine).

![Partie à 5 minutes : héliport sur le centre d'affaires, fermes et mines améliorées](captures/animations-partie-5min.jpg)

- Les 3 nœuds `Node3D` signalés comme fuités à la sortie de Godot existent déjà sur `main` (vérifié sur la base de fusion) : ce n'est pas cette branche.

## Revue adverse

Un sous-agent a relu la branche (rapport dans le dossier de session, `revue-animations.md`) : rien de bloquant.
Corrigé :

- la dépouille repart du dernier état affiché, et non d'un état par défaut : un chantier détruit ne grandit plus d'un coup, une tourelle garde son angle, les améliorations restent ;
- l'estompage d'un arbre ignore les ouvriers dans le brouillard, sinon il trahirait un ennemi caché ;
- le complexe industriel montre ses améliorations même en grève ;
- `--perf` lit ses arguments une seule fois.

Écarté : quelques factorisations de style (motif « dernier enfant » après `ModelKit.Smoke`, double recherche de spec), sans effet sur le comportement.
Signalé mais antérieur à la branche : un bâtiment ennemi détruit hors de vue joue quand même sa destruction, puisque son dernier état vu reste affiché.

## Ce qui reste

- Les dépouilles ne sont vues qu'en planche et par fragments en partie : les matchs automatiques montrent peu de morts groupées à l'écran au bon moment.
  Une capture dédiée (`--fight` avec pertes) serait utile.
- Fantassin : le fusil ne se lève pas vers une cible en hauteur (drone).
- Ouvrier : le repos est très discret depuis la caméra de jeu.
- Les chars se chevauchent beaucoup en groupe ; c'est l'évitement de la simulation, hors de ce périmètre.
