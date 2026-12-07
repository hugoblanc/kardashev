# Rapport : modèles de la famille Nature et terrain

Session du 7 décembre 2026.
Branche `worktree-agent-a6ca749107050b155`, commits listés en fin de document.

## Ce qui a été fait

1. **Forêt** (`art/models/forest.py`, `Models/Nature/ForestModel.cs`) : six essences en facettes plates dans un seul `.glb`, plus une souche.
   - Chêne et hêtre (houppier en six masses de feuillage), bouleau (tronc blanc marqué de noir, feuillage clair), sapin et épicéa (étages de cônes, les deux du haut plus clairs), pin sylvestre (long fût roux, couronne plate).
   - La graine de l'entité choisit l'essence, la taille (0,86 à 1,14), le cap, un léger décalage dans la case et une nuance de feuillage parmi quatre : deux arbres voisins ne sont jamais identiques.
   - Balancement au vent (deux sinus par axe, déphasés d'un arbre à l'autre), secousse brève quand la ressource baisse (un coup de hache), léger amaigrissement avec `Progress`, puis souche avec une bille de bois et des copeaux sous 20 %.
   - 144 à 560 triangles selon l'essence (souche : 432), 3 matériaux par arbre, 4 pour le bouleau (écorce, marques, deux verts).
2. **Gisement de métaux** (`art/models/ore.py`, `Models/Nature/OreModel.cs`) : trois dispositions de rochers gris veinés de métal orange, d'où sortent quatre à cinq cristaux hexagonaux qui luisent (`ore_crystal`, émission 0,9).
   - À l'épuisement, les cristaux rentrent dans la roche d'abord, puis les rochers s'affaissent ; il reste des éclats.
   - 420 à 450 triangles, 4 matériaux (`rock`, `rock_dark`, `ore`, `ore_crystal`).
3. **Terrain** (`Render/TerrainBuilder.cs`) :
   - Herbe : grandes zones plus grasses ou plus sèches, taches de trèfle plus sombres, et un léger frémissement de teinte par sommet pour que deux facettes voisines ne soient jamais identiques.
   - Rivages : les sommets intérieurs bougent un peu de côté et la hauteur des berges varie, donc la ligne d'eau serpente au lieu de suivre la grille ; plage étroite de sable mouillé puis sec, fond de lac qui descend vers le milieu.
   - Eau : couleur selon la profondeur réelle sous chaque pixel (turquoise sur les hauts-fonds, bleu profond au milieu), écume brisée au bord avec de lentes rides, vaguelettes qui accrochent le soleil ; la surface ne couvre plus que les lacs et leurs berges.
   - Roches : blocs arrondis à facettes au lieu des aiguilles, mousse sur les faces tournées vers le ciel, pied assombri, dalles basses de temps en temps ; la bordure de carte est une crête de gros blocs avec de plus petits à leur pied.
   - Détails de sol en instanciation (MultiMesh par tranches de 16 x 16 cases) : touffes d'herbe teintées comme le sol, fleurs par prairies d'une même couleur (blanc, jaune, lilas, abricot), cailloux près des rochers, roseaux et massettes sur les berges et dans les hauts-fonds ; tout ondule au vent dans le shader.
   - Les détails disparaissent sous les bâtiments et les ressources (texture d'occupation rafraîchie quatre fois par seconde, seulement sur les cases que le joueur voit, pour ne rien trahir de l'ennemi sous le brouillard) : un champ ou un bâtiment n'est jamais traversé par une touffe, et l'herbe repousse quand un arbre est abattu.
4. **Brouillard de guerre** : la correction précédente est conservée (les rochers lisent la visibilité à l'origine de chaque instance et ne sont pas dessinés tant que leur case n'a jamais été explorée), et les détails de sol suivent la même règle.

![Début de partie, carte révélée : bosquets mixtes, gisement, crête de bordure](captures/nature-jeu.png)

![Lac : profondeur, écume, roseaux, rivage qui serpente, blocs moussus](captures/nature-lac.png)

## Ajouts aux fichiers partagés (signalés)

- `art/lib/kit.py` : une primitive `blob` (icosphère déformée, avec option de base plate et d'un second matériau sur certaines faces, pour les veines), et un paramètre `extra` interne à `_finish_part` pour ce second matériau.
  Rien de changé pour les primitives existantes : l'ouvrier se régénère à l'identique.
- `art/lib/palette.py` : quatre couleurs ajoutées à la fin de la section Nature, `leaves_light`, `bark_birch`, `rock_dark`, `ore_crystal` ; la charte (`direction-artistique.md`, tableau de palette) les cite.
- `Render/WorldView.cs`, une ligne : `TerrainBuilder.Build` reçoit le `FogOfWar` au lieu de sa seule texture, pour ne rafraîchir l'occupation que sur les cases visibles.
- Rien dans `Models/Core/`, `FogOfWar.cs` ni le registre (les deux clés y étaient déjà).

## Performance

Les mesures comparent la branche à une copie exacte du commit de départ, lancées en alternance (avant, après, avant, après...) pour lisser la charge de la machine, sur 18 secondes chacune, en médiane du temps par image.
Le jeu est plafonné à 60 images par seconde ; les mesures lèvent le plafond (`--max-fps 0 --disable-vsync --print-fps`).
À 1600 x 900, l'écran Retina plafonne de lui-même à 120 images par seconde, d'où une mesure supplémentaire à 3200 x 1800 où la carte graphique est vraiment chargée.

| Vue | Avant | Après |
| --- | --- | --- |
| 3200 x 1800, zoom maximal (40), carte révélée : 46 arbres, 11 gisements, crête de bordure | 11,8 ms | 12,5 ms |
| 1600 x 900, vue de départ du jeu | 11,2 ms | 11,5 ms |

Le surcoût est d'environ 0,3 à 0,6 ms par image, très loin des 16,7 ms du plafond à 60 images par seconde.
Les détails de sol en représentent environ 0,4 ms ; un arbre caché par le brouillard ne s'anime pas ; limiter la surface d'eau aux lacs et à leurs berges a compensé une partie du reste (le shader d'eau lit la profondeur, et l'ancien plan couvrait toute la carte).
Un arbre reste un nœud par entité, avec 3 surfaces (4 pour le bouleau) : le contrat de modèle (un nœud par entité, animé par `ModelState`) ne permet pas de MultiMesh pour les arbres sans toucher à `WorldView`, et la mesure ne le justifie pas aujourd'hui.

## Limites

- Les essences sont tirées au hasard arbre par arbre : un bosquet est toujours mixte.
  Des bosquets d'une seule essence demanderaient de connaître la position au moment de construire le modèle, que le contrat ne donne pas.
- La souche n'apparaît que sous 20 % de la ressource : quand l'entité atteint zéro, la simulation la retire et la souche disparaît avec elle.
- L'eau ne réfracte pas le fond (pas de lecture de l'écran) : la transparence suffit à montrer la plage immergée.
- Les détails de sol et la crête de bordure sont générés à partir de la carte au lancement ; ils suivent la grille de la simulation à quelques dizaines de centimètres près.
- Le gros des forêts (bosquets de départ) est mesuré ; une carte bien plus boisée resterait à mesurer, et c'est alors qu'un MultiMesh par essence vaudrait le changement de `WorldView`.

## Vérifications

- `dotnet build Kardashev.slnx` : 0 avertissement, 0 erreur.
- `dotnet test` : 84 tests réussis, 1 ignoré (déjà ignoré avant).
- `--selftest` : 45/45.
- Galeries `forest`, `forest --anim`, `ore`, `all`, `lineup` et parties (`--autostart`, `--autoplay --fast 12` à 3 et 7 minutes) regardées image par image.

## Revue adverse

Un sous-agent a relu le diff sans connaître mes conclusions (rapport dans le dossier de session, hors dépôt) : un constat bloquant, trois importants, douze mineurs.

Corrigés :

- Bloquant : la texture d'occupation lisait la simulation sans tenir compte du brouillard, donc l'herbe disparaissait sur une case explorée hors de vue quand un ennemi y construisait.
  Elle n'est plus mise à jour que sur les cases visibles.
- Les rochers du gisement flottaient de 2 à 4 cm (base coupée avant l'aplatissement) : ils sont abaissés d'autant.
- Les détails de sol prenaient la hauteur sur la grille régulière alors que les sommets sont décalés : ils sont posés sur la surface réelle de la case.
- Chaque arbre réécrivait son échelle à chaque image, même caché : il ne s'anime plus sous le brouillard, et l'échelle ne change que quand la ressource baisse.
- Mineurs : essences et dispositions inutiles libérées sans passer par le cache de `Part()`, repli sans `.glb` qui ne balance plus la scène, cache des teintes indexé par nom de matériau, hachage de la graine partagé entre forêt et gisement, données personnalisées seulement sur les fleurs, rochers de terrain dont le fond ne peut plus sortir du sol, marques du bouleau portées à 3 cm, couleurs ajoutées à la charte, commentaire et nom de variable corrigés.

Écartés : l'ajout des quatre couleurs dans `Palette.cs` (aucun code C# ne s'en sert), la hauteur de certains arbres hors de 1,2 à 1,6 (sapin bas à 1,3 fois 0,86, voulu pour varier le bosquet), et le couplage d'ordre de `Field.Heights` (deux appels voisins dans `Build`, commentés).

## Branche et commits

Branche `worktree-agent-a6ca749107050b155`, commits locaux non poussés : `6c86b1f` (modèles et terrain), puis ce rapport avec ses deux captures.
