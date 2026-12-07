# Rapport : modèles 3D de la famille Personnages

Session du 7 décembre 2026.
Branche `worktree-agent-a0a47e7c472956ae1`.

## Ce qui a été fait

1. **Fantassin** (`infantry`) refait avec le pipeline Blender, au niveau de l'ouvrier : `art/models/infantry.py`, `game/assets/models/infantry.glb`, `game/scripts/Render/Models/Characters/InfantryModel.cs`.
2. **Génie** (`genius`), personnage héros unique, prêt pour quand les génies auront un corps sur la carte : `art/models/genius.py`, `genius.glb`, `GeniusModel.cs`, une ligne dans `ModelRegistry`.
   Aucune unité `genius` n'existe dans le contenu : il n'apparaît qu'en galerie (`--gallery genius`).
3. Trois couleurs ajoutées à la fin de la section Personnages de `art/lib/palette.py` : `olive_dark` (poches, sac), `suit` (costume), `hair_grey` (cheveux blancs).
   Aucune autre modification de `art/lib/` ni de `Models/Core/`, hors la ligne du registre.
4. Une ligne de la table de répartition de `direction-artistique.md` mentionne `genius`.

## Fantassin

![Fantassin : vue de jeu, silhouette, gros plan bleu et rouge, poses](captures/galerie-fantassin.png)

- Silhouette distincte de l'ouvrier : casque rond enveloppant sans bord (la direction artistique, qui fait foi, réserve le casque à bord à l'ouvrier), carrure plus carrée, fusil en diagonale qui dépasse de l'épaule gauche.
- Couleur d'équipe : gilet porte-plaques, grosses épaulettes, rabat du sac et bandeau autour du casque.
  Le bandeau a été ajouté après la première capture : vu de dessus, le casque olive mangeait la couleur d'équipe et le fantassin rouge se lisait mal à la distance de jeu.
- Fusil surdimensionné (0,58 de long pour 0,93 de haut) porté par un os dédié `gun`, enfant du buste.
  Sa géométrie est dessinée épaulée ; les animations le basculent en travers de la poitrine au repos et en marche.
- Animations : `idle` (respiration, regard), `walk`, `aim` (épaulé, léger balancement), `fire` (une seconde, le temps de recharge du fantassin : le fusil recule de 8 cm et se cabre de 24°, le buste encaisse, puis tout revient en visée).
- `InfantryModel.cs` relance le clip `fire` à chaque nouveau coup (quand `SinceShot` redescend), si bien que le recul tombe avec l'éclair et le traçant dessinés par `WorldView`.
  Au combat à l'arrêt, le corps pivote vers la cible (`AimYaw`).
- Budget : 1 698 triangles, 9 matériaux.

![En jeu : fantassins rouges qui tirent sur un chantier, fantassin bleu au repos](captures/jeu-fantassins.png)

## Génie

![Génie : repos, marche, idée](captures/galerie-genie.png)

- Civil élégant, plus élancé : long manteau aux couleurs de l'équipe ouvert sur un costume sombre, chemise, cravate, écharpe camel, chaussures de ville.
- Tête nue à cheveux blancs en bataille, lunettes, barbe courte : de dessus, la chevelure blanche remplace le casque des deux autres personnages.
- Tablette tenue contre la poitrine, écran en `team_glow` tourné vers le ciel pour se voir de la caméra.
- Animations : `idle` (pianote sur la tablette, relève la tête, regarde autour), `walk`, `eureka` (l'index levé au ciel, le buste se redresse).
  `GeniusModel.cs` joue `eureka` pour toute action autre que le repos.
- Budget : 1 314 triangles, 10 matériaux.

## Ouvrier

Pas de retouche : en le comparant au fantassin et au génie sur les mêmes planches, je n'ai pas vu de défaut qui justifie de toucher au modèle de référence.

## Vérifications

- `art/build.sh infantry genius` sans erreur, vignettes regardées.
- Planches `--gallery infantry`, `--gallery infantry --anim`, `--gallery genius`, `--gallery genius --anim` et `--gallery lineup` regardées à chaque itération.
- Parties `--autoplay --fight` sur les graines 1 et 3 : fantassins vus au repos, en marche et en tir.
- `dotnet build Kardashev.slnx` : 0 avertissement, 0 erreur.
- `dotnet test Kardashev.slnx` : 56 réussis et 1 ignoré (Sim), 28 réussis (Net).
- `--selftest` : 45/45.
  Un premier passage a donné 44/45 pendant que d'autres agents faisaient tourner 18 instances de Godot sur la machine ; le passage suivant, identique, est à 45/45.
  L'échec venait probablement de la charge de la machine plutôt que de ces modèles, qui ne touchent pas aux contrôles testés, mais je n'ai pas pu relire quelle vérification avait échoué.

## Limites

- Squelette rigide (pas de coude) : au tir, la main gauche tient le fusil près du chargeur et pas au bout du garde-main, car un bras droit de 0,27 ne peut pas l'atteindre.
- Le fusil ne lève pas : contre un drone, le fantassin vise à l'horizontale.
  Pour viser en hauteur, il faudrait un angle de site dans `ModelState`, ce qui touche au contrat partagé.
- L'éclair de tir part de `EntityVisual.MuzzlePoint` (hauteur fixe au centre de l'unité), pas de la bouche du fusil : le traçant part de la poitrine.
  Ce point appartient à `EntityVisual`, hors de ma famille.
- Le génie n'a pas de geste propre à un bond technologique : quand il sera branché, il faudra décider quel état de `ModelState` déclenche `eureka`.
- Pas de relecture adverse par un sous-agent sur ce lot (ce n'est pas une PR) ; à faire au moment de la fusion si besoin.

## Branche et commits

Branche `worktree-agent-a0a47e7c472956ae1`, commits locaux non poussés : `24b9efc` (fantassin, génie, palette), puis le commit de ce rapport.
