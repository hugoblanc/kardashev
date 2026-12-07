# Rapport : modèles de la famille militaire et spatiale

Session du 7 décembre 2026.
Branche `worktree-agent-a8c3235792694bbe3`, commits listés en fin de document.

## Ce qui a été fait

Les trois bâtiments de la famille passent des primitives C# au pipeline Blender de l'ouvrier : un script par modèle dans `art/models/`, un `.glb` commité dans `game/assets/models/`, un modèle C# `GlbModel` par fichier dans `game/scripts/Render/Models/Military/`.
Le registre (`ModelRegistry.cs`) n'a pas changé : les trois `Spec` gardent leur nom.

| Modèle | Script | Triangles | Hauteur | Animations |
| --- | --- | --- | --- | --- |
| Base militaire (3x3) | `art/models/barracks.py` | 5 358 | 2,2 | drapeau qui flotte ; en production, vantaux qui coulissent, barrière qui se lève, gyrophare du poste de garde |
| Complexe industriel (4x4) | `art/models/factory.py` | 4 282 | 3,0 | fumée des cheminées ; en production, rideau qui s'enroule, pont roulant qui promène une caisse de blindé, drone qui décolle et tourne au-dessus de l'aire, gyrophares |
| Centre spatial (4x4) | `art/models/spaceport.py` | 5 844 (6 140 en projet) | 4,0 | feu de tour, dégazage de la fusée, vapeur du carneau ; Projet planétaire plus intense |

Tous restent dans le budget de la charte (3x3 : 6 000, 4x4 : 9 000) et sous 16 matériaux.

### Base militaire

Casernement de deux niveaux au fond, toit-terrasse d'équipe, hall d'entrée à auvent d'équipe, hangar en demi-lune olive avec bandeau d'équipe, cour d'appel en enrobé, mirador au coin avant gauche, poste de garde et portail coulissant au centre de la façade.
Le drapeau d'équipe est planté au coin avant droit : vu de la caméra de jeu, il se détache sur le hangar olive et pas sur un toit bleu (placé au centre de la cour, il disparaissait dans le toit).

### Complexe industriel

Hangar bardé clair à toiture en sheds : les pans inclinés d'équipe regardent la caméra, les verrières sont au nord, ce qui donne la grosse surface d'équipe et la silhouette en dents de scie.
Grand portail à montants rayés, pont roulant orange sur rails, aire de drones avec H et balises, deux cheminées baguées aux couleurs de l'équipe, bureaux en avancée.

### Centre spatial

La fusée réutilisable est le point focal : blanche, 3,5 de haut sur son pas de tir octogonal, coiffe et bagues d'équipe, interétage noir, ailerons en grille, pieds repliés.
Elle se détache sur la tour d'ombilicaux en treillis sombre placée derrière elle ; le chemin de roulement mène l'œil du bord de l'emprise jusqu'au pas de tir.
Autour : réservoirs sphériques, réservoir horizontal, hall d'assemblage bardé gris (blanc, il se confondait avec la fusée), salle de contrôle, parabole, mâts d'éclairage, carneau de déflexion d'où sort la vapeur.

Point d'accroche du Projet planétaire : `SpaceportModel.ProjectTarget` (`"planetary_project"`).
Quand `ModelState.TargetKey` vaut cette valeur, le modèle passe en compte à rebours : anneau du pas de tir, bagues de la fusée et ceintures de la tour en `team_glow`, lueur des moteurs qui vacille, bras d'accès qui s'écarte, nuage de vapeur autour du pas de tir, feu de tour rapide.
Les pièces sont nommées `ProjectFx` et `ProjectEngines` dans le `.glb`.
Il reste à brancher la ligne côté `EntityVisual` (hors de ma famille) : `s.TargetKey = SpaceportModel.ProjectTarget` pour le centre spatial dont l'Id est `PlanetarySpaceportId` de son joueur.
La galerie montre déjà cet état (pose « Projet planétaire »).

![Centre spatial : chaque état à quatre instants, dont le Projet planétaire en bas](captures/galerie-centre-spatial-anim.png)

![Les trois bâtiments parmi tous les modèles, caméra de jeu](captures/galerie-militaire-echelle.png)

Autres captures : `captures/galerie-centre-spatial.png` (planche complète), `captures/jeu-base-militaire.png` (partie automatique à 7 min, base militaire en haut à gauche).

## Ajouts aux fichiers partagés (additifs)

- `art/lib/kit.py` : primitive `hull(name, points, at, mat, ...)`, un volume convexe passant par des points (sheds, coins), refondu en faces planes puis biseauté comme un pavé.
  L'ouvrier n'utilise rien de modifié ; son `.glb` n'a pas été régénéré.
- `art/lib/palette.py`, à la fin de la section construction : `paint_white` (fusée, réservoirs), `beacon` (gyrophare ambre émissif), `lamp` (projecteurs blancs émissifs), `cladding` (bardage clair non métallique).
  `metal_light` paraissait sombre sur les grandes façades, qui sont à contre-jour face à la caméra.
  Aucune n'est utilisée côté C#, donc `Palette.cs` est inchangé.
- Rien dans `Models/Core/`, ni dans le registre, ni ailleurs.

## Vérifications

- `art/build.sh barracks factory spaceport` sans erreur, vignettes Blender regardées.
- Planches `--gallery <clé>` et `--gallery <clé> --anim` regardées pour les trois, `--gallery lineup` regardée.
- Partie `--autostart --autoplay --fast 12 --sim-seconds 420 --zoom 22` : base militaire et complexe industriel en situation.
- `dotnet build Kardashev.slnx` : 0 avertissement, 0 erreur.
- `dotnet test` : 56 réussis et 1 ignoré (simulation), 28 réussis (réseau).
- `--selftest` : 45/45.

## Limites

- Le centre spatial n'a pas été vu en partie : en partie automatique, le joueur perd vers 10 minutes avant d'en construire un ; il n'est vérifié qu'en galerie.
- La silhouette vue de dessus reste un carré pour la base militaire (l'enceinte suit l'emprise) ; le trait distinctif tient au mirador, au hangar en demi-lune et au drapeau, pas au contour.
- Les vapeurs et fumées sont des particules en temps réel : sur une capture, leur densité dépend de l'instant.
- Le projet planétaire n'est visible en jeu qu'une fois la ligne `EntityVisual` ajoutée (voir plus haut).
- Pas de revue adverse par un sous-agent : le travail reste en commits locaux, sans PR.

## Branche et commits

Branche `worktree-agent-a8c3235792694bbe3`, commits locaux non poussés : `591d005` (modèles, `.glb`, C# et ajouts à `art/lib`), puis ce rapport.
