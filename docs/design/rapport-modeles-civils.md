# Rapport : modèles 3D des Bâtiments civils

Session du 7 décembre 2026.
Branche `worktree-agent-a493996596d1f4853`, commit en fin de document.

## Ce qui a été fait

Les trois bâtiments civils passent par le pipeline Blender de la direction artistique (`docs/design/direction-artistique.md`), au niveau de l'ouvrier de référence.
Chacun a son script (`art/models/<clé>.py`), son `.glb` généré (`game/assets/models/`) et son fichier C# (`game/scripts/Render/Models/Civil/`), qui hérite maintenant de `GlbModel` au lieu des primitives de `BuildingModel`.
Les lignes du registre n'ont pas changé : les classes gardent leur nom et leur `Spec`.

![Gros plan 3/4 bleu et rouge : centre de gouvernement, quartier résidentiel, centre d'affaires](captures/civils-galerie.png)

### Centre de gouvernement (`hq`, 4x4, 5 150 triangles)

- Socle à emmarchement, corps bas vitré rythmé de lames de béton, portique sur colonnes fines avec bandeau d'équipe et filet lumineux.
- Au centre, une rotonde coiffée d'un dôme de verre à douze nervures : c'est le trait distinctif demandé par la charte.
- Une tour de transmission dépasse à l'arrière droite, avec une parabole qui tourne et une balise qui clignote (trois fois plus vite pendant une formation ou une recherche).
- Le drapeau de l'équipe flotte sur le parvis : quatre bandes posées bout à bout le long d'une onde, donc un tissu continu ; il n'est hissé qu'une fois le bâtiment terminé.
- Couleur d'équipe : toit-terrasse, dessus de l'auvent, anneau du dôme, chapeau de la tour, drapeau.

### Quartier résidentiel (`housing`, 2x2, 2 308 triangles)

- Un petit immeuble de quatre niveaux (enduit clair, bandeaux de plancher, balcons) et deux maisons de ville à pignon de hauteurs différentes, devant un jardin avec un arbre.
- Toits d'équipe : toit-terrasse et cage d'escalier de l'immeuble, toits à deux pans des maisons.
- En marche : les fenêtres s'allument et s'éteignent en deux groupes, décalés d'un quartier à l'autre par la graine, et le ventilateur de la pompe à chaleur tourne.

### Centre d'affaires (`business`, 3x3, 2 350 triangles)

- Tour de bureaux vitrée à planchers blancs et meneaux, étage supérieur en retrait couronné du bandeau d'équipe, enseigne lumineuse et flèche à balise.
- Socle commercial au toit d'équipe planté, totem d'enseigne sur le parvis.
- En marche : un ascenseur panoramique monte et descend sur la façade avant (pause en haut et en bas), la balise clignote, la vitrine est éclairée.

### Commun aux trois

- La croissance de chantier vient de `ModelKit.Grow` (même écrasement vertical que les autres bâtiments) ; elle rend correctement sous l'échafaudage, vérifiée à 30 % et 70 % dans la galerie.
- Pendant le chantier et en grève, tout s'arrête et les lumières s'éteignent (groupe `lit`, fenêtres, balise) ; le drapeau reste hissé mais ne flotte plus.
- Le devant des bâtiments est en -Y dans Blender, donc face à la caméra de jeu.
- Deux matériaux ajoutés à la fin de la section construction de `art/lib/palette.py` (modification additive) : `plaster` (enduit chaud) et `window_lit` (fenêtre éclairée, émission 1,2).
  Rien n'a été touché dans `Models/Core/` ni dans `kit.py`.

## En jeu

![Partie automatique à 3 min 20 : centre de gouvernement et trois quartiers résidentiels](captures/civils-jeu.png)

La base se lit bien : le dôme et le drapeau désignent le centre, les toits d'équipe des quartiers ressortent entre les fermes.
Le centre d'affaires n'était pas encore construit dans cette partie à 3 min 20 : il a été vérifié dans la galerie et dans la planche `lineup` (à côté des unités et des autres bâtiments).

## Vérifications

- `art/build.sh hq housing business` sans erreur, vignettes regardées.
- Planches `--gallery <clé>` et `--gallery <clé> --anim` regardées pour les trois, ainsi que `--gallery lineup`.
- `dotnet build Kardashev.slnx` : 0 avertissement, 0 erreur.
- `dotnet test` : 84 tests réussis, 1 ignoré (déjà ignoré avant).
- `--selftest` : 45/45.

## Revue adverse

Un sous-agent a relu le diff sans connaître mes conclusions (rapport dans le dossier de session, hors dépôt) : aucun constat bloquant, cinq importants.

Corrigés :

- Colonnes du portique du centre de gouvernement qui flottaient au-dessus du parvis : elles partent maintenant du sol.
- Auvent du centre d'affaires qui débordait sur la case voisine : le socle a reculé de 20 cm.
- Nombre de matériaux au-dessus du budget de la charte : bande blanche du drapeau retirée, parabole en un seul matériau, pelouse en `leaves`, `metal` remplacé par `metal_light` sur le quartier résidentiel ; le centre de gouvernement revient à 16 surfaces, le quartier à 11, le centre d'affaires est à 14.
- Lumières allumées pendant le chantier et la grève : regroupées et éteintes tant que le bâtiment ne tourne pas.
- Production non affichée par le centre de gouvernement : la balise clignote plus vite, et la case « En production » est revenue dans la galerie.
- Mineurs : hauteurs des `Spec` alignées sur le vrai sommet (barre de vie au-dessus du mât), flèche du centre d'affaires ramenée sous 3,5, angles du ventilateur, de la parabole et de l'ascenseur bornés, période de la galerie du centre égale à une onde du drapeau.

Écartés :

- Constantes recopiées entre Python et C# (bandes du drapeau, course de l'ascenseur) : commentées des deux côtés ; un fichier partagé serait plus lourd que le risque.
- Deux exports Blender du même script donnent des `.glb` différents à l'octet : défaut du pipeline existant, hors de cette famille.

## Limites

- Le drapeau en grève reste tendu à l'horizontale au lieu de pendre le long du mât.
- La silhouette du centre de gouvernement à la caméra de jeu est surtout un bloc : le dôme ne dépasse que de peu le bord arrière, le mât et le drapeau portent l'essentiel du contour.
- Tous les quartiers résidentiels sont identiques (seul l'éclairage est décalé) : une variante par graine (miroir, couleurs d'enduit) rendrait une ville plus vivante.
- Le verre de la palette, sombre et métallique, rend la tour de bureaux assez foncée ; c'est la teinte partagée par toutes les familles, je ne l'ai pas modifiée.
- Le centre d'affaires est à 2 350 triangles, sous la fourchette indicative de 2 500 à 6 000 : sa lisibilité ne demandait pas plus.

## Branche et commit

Branche `worktree-agent-a493996596d1f4853`, commit local non poussé : voir `git log` (message « Bâtiments civils : centre de gouvernement, quartier résidentiel et centre d'affaires en Blender »).
