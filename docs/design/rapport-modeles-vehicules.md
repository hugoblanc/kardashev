# Rapport : modèles 3D de la famille Véhicules

Session du 7 décembre 2026.
Branche `worktree-agent-ae75a08b21a15197e`, commits listés en fin de document.

## Ce qui a été fait

Les trois véhicules (blindé `tank`, drone `drone`, artillerie `artillery`) étaient des assemblages de boîtes en C#.
Ils sont refaits dans le pipeline Blender de l'ouvrier : un script par modèle dans `art/models/`, un `.glb` commité dans `game/assets/models/`, un fichier C# par modèle dans `game/scripts/Render/Models/Vehicles/` qui anime les pièces nommées.
Le registre n'a pas changé : les trois lignes `TankModel.Spec`, `DroneModel.Spec`, `ArtilleryModel.Spec` y étaient déjà.

![Les trois véhicules en gros plan, bleu et rouge, puis une pose de tir ou de vol de chacun](captures/vehicules-galerie.png)

- **Blindé** : char contemporain stylisé, caisse basse et glacis aux couleurs de l'équipe, jupes d'équipe, chenilles larges à crampons clairs, tourelle en coin olive cerclée d'un liseré d'équipe, long canon à manchon thermique.
  En roulant, les crampons du brin supérieur défilent et les galets tournent au rythme de la vitesse réelle ; la caisse tangue légèrement.
  Au tir, la tourelle vise (`Turrets.Aim`), le tube recule de 11 cm puis revient, une flamme en étoile sort de la bouche, et la caisse bascule vers l'arrière du côté du tir puis se stabilise.
- **Drone** : quadricoptère d'attaque, coque en losange et quatre carénages d'hélice en couleur d'équipe (le trait de silhouette demandé par la charte), deux missiles sous les flancs, tourelle de menton qui vise.
  Il flotte, se penche en avançant, ses hélices voisines tournent en sens opposés, il recule d'un coup au tir.
  Son ombre est une tache sombre projetée juste dessous (un `Decal` Godot), qui se pose sur le sol, les toits bas et les unités survolées ; l'ombre du soleil est coupée pour lui, car elle tombait à 1,6 m de côté et se lisait comme un second drone.
- **Artillerie** : canon automoteur sur camion 6x6, cabine avancée et plateau en couleur d'équipe, tube très long.
  Trois postures : en route le tube est posé sur la cabine ; à l'arrêt il est dressé à 23 degrés (« garde », pour que le tube incliné reste sa silhouette) ; en batterie la bêche se plante, le tube monte à 43 degrés et l'affût pivote vers la cible.
  Elle reste en batterie 5 s après un tir, plus longtemps que son rechargement, pour ne pas se replier entre deux coups.
  Le recul est long (26 cm, retour en 0,8 s), avec flamme et bascule de tout le camion.

![En jeu : artillerie rouge en batterie au milieu d'un combat d'infanterie](captures/vehicules-jeu.png)

Budgets mesurés par la galerie : blindé 2 236 triangles, artillerie 2 252, drone 1 428, pour un plafond de 2 500 ; 7 matériaux par véhicule pour un plafond de 10.
La couleur d'équipe couvre environ 40 % de la surface vue de dessus du blindé, et plus pour le drone et l'artillerie (mesure de la revue, avant le passage du plateau de l'artillerie en couleur d'équipe qui l'a remontée).

## Fichiers partagés modifiés (ajouts seulement)

- `art/lib/kit.py` :
  - `extrude`, un profil fermé extrudé, pour les glacis, chenilles, cabines et tourelles en coin ;
  - `tube`, un anneau, pour les carénages ;
  - `parent`, une hiérarchie de groupes (tube sur berceau sur affût), réservée aux modèles sans squelette.
  La vignette ne compte plus les pièces cachées dans son cadrage.
  L'ouvrier régénéré est identique (vérifié par la revue : même JSON, seul du bruit d'exportation dans les flottants).
- `art/lib/palette.py` : une section « Effets » avec `muzzle_flash`, émissif, pour les flammes de bouche ; une ligne ajoutée au tableau de palette de la charte.
- `game/scripts/Render/Models/Vehicles/VehicleMotion.cs` (nouveau, dans la famille) : recul, bascule et remontée de caisse partagés, et une horloge de tir lissée (voir les limites).

## Vérifications

- `dotnet build Kardashev.slnx` : 0 avertissement, 0 erreur.
- `dotnet test` : 28 et 56 tests réussis, 1 ignoré (déjà ignoré avant).
- `--selftest` : 45/45.
- Galerie `--gallery <clé>` et `--anim` regardées pour chaque véhicule, `--gallery all` et `lineup` pour l'échelle.
- En jeu : parties `--autoplay --fight` regardées (graines 1, 3 et 7) ; drone en vol avec son ombre, blindé qui vise de l'infanterie, artillerie en batterie.

## Revue adverse

Un sous-agent a relu le diff sans mes conclusions : rien de bloquant, trois constats importants, onze mineurs.

Corrigés :

- Appels de dessin : chaque roue était un groupe à deux matériaux ; les pneus sont revenus dans la maille principale, seuls les moyeux tournent.
- Couleur d'équipe de l'artillerie à 30 % vue de dessus : le plateau est passé en couleur d'équipe.
- `SinceShot` n'avance que par tick de simulation (50 ms), plus long que le coup de recul : chaque véhicule complète maintenant cette valeur avec l'horloge d'image (`VehicleMotion.ShotClock`), seulement une fois qu'il l'a vue changer, pour ne pas fausser les poses figées de la galerie.
- La caisse qui bascule au tir entrait de 3 cm dans le sol : elle est remontée d'autant.
- Rotations des roues et rotors recalculées à partir d'un angle borné au lieu de s'accumuler dans la matrice.
- Période de galerie du roulement de l'artillerie, commentaire faux, paramètre mort, flamme rangée hors des matériaux de construction, garde-fou et doc de `Kit.parent`, détails sous 3 cm (mitrailleuse, canon du drone grossis, entretoises supprimées), cadrage de la vignette Blender.
- Icônes du HUD : l'artillerie prend sa posture de garde dès sa construction (les icônes n'animent jamais), le drone garde la hauteur 1,9 sur laquelle `Ui/IconFactory.cs` centre son icône.

Écartés :

- Corriger `SinceShot` à la source dans `EntityVisual.cs` (une ligne avec la fraction de tick) : c'est la meilleure correction, mais le fichier est hors de ma famille ; je la recommande à l'intégrateur, l'horloge locale fait le travail en attendant.
- L'artillerie mesure 1,17 de la bêche au pare-chocs pour 1,0 à 1,1 dans la charte : c'est la bêche repliée ; le surplus aide la silhouette longue voulue.

## Limites

- Les tirs partent de `EntityVisual.MuzzlePoint`, calculé depuis la hauteur du modèle : le trait de l'artillerie en batterie part vers 0,8 m alors que sa bouche est vers 1,8 m.
  Le corriger demande que le modèle expose sa bouche, hors du contrat actuel.
- En batterie, le tube de l'artillerie traverse sa barre de vie ; monter sa hauteur déclarée remonterait aussi la barre au repos.
- Les bots ne construisent presque jamais de véhicules : ils coûtent des crédits et les crédits restent sous 10 dans les parties automatiques.
  Pour les voir en jeu, j'ai mis leur coût en crédits à zéro le temps des captures, puis annulé ; ce n'est pas commité.
  C'est un sujet d'équilibrage à signaler.
- Le drone n'a pas de flou d'hélice : les pales tournent nettes, ce qui se lit bien en jeu mais peut scintiller à très grande vitesse de jeu.

## Branche et commits

Branche `worktree-agent-ae75a08b21a15197e`, commits locaux non poussés : `1b214f7` (les trois véhicules, kit et palette), puis ce rapport et ses captures.
