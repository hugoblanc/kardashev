# Direction artistique 3D et pipeline des modèles

Version 1, 7 décembre 2026.
Ce document fixe le style des modèles 3D et la façon de les produire, pour que plusieurs personnes (ou agents) dessinent chacune une famille en parallèle et que le tout reste cohérent.
Le modèle de référence est l'**Ouvrier** (`art/models/worker.py`) : chaque nouveau modèle doit atteindre son niveau de finition.

![Planche de l'ouvrier](captures/galerie-ouvrier.png)

## 1. Style : un diorama low-poly lisible de haut

- **Facettes plates et biseaux.** Les pièces sont des volumes simples (pavés, cylindres, dômes) en ombrage plat, avec un biseau de 1 à 2 cm sur les arêtes qui accroche la lumière et donne l'aspect « figurine peinte ».
  Seules les têtes sont lissées.
- **Proportions de figurine.** La caméra est haute (55°, 24 m) : on exagère ce qui se lit de dessus.
  Têtes et casques gros (la tête fait environ un quart de la hauteur d'un personnage), outils, canons et antennes surdimensionnés, détails fins supprimés.
- **Rien sous 3 cm.** À la distance de jeu une case fait environ 40 pixels : un détail de 3 cm fait 1 pixel et devient du bruit.
  Un détail qui compte (yeux, moustache, gyrophare) se grossit, les autres disparaissent.
- **Pas de texture.** Une couleur unie par matériau, tirée de la palette.
  La lumière, les biseaux et l'occlusion ambiante font le travail.
- **Contemporain simplifié, pas cartoon.** Les objets sont crédibles en 2025 (béton, verre, acier, gilets haute visibilité) ; seule la forme est exagérée, jamais l'univers.

## 2. Palette

Les couleurs vivent dans `art/lib/palette.py`, avec les mêmes valeurs que `game/scripts/Render/Palette.cs`.
Un nom de palette devient un matériau du même nom dans le `.glb` : réutiliser un nom existant plutôt que d'inventer une teinte voisine.

| Rôle | Matériaux | Règle |
| --- | --- | --- |
| Structure | `concrete`, `concrete_dark`, `asphalt`, `metal`, `metal_light`, `steel_edge`, `rubber`, `cladding`, `paint_white`, `plaster`, `pearl`, `soot`, `coal` | Gris neutres et désaturés : ils servent de fond à la couleur d'équipe. |
| Vitrages et énergie | `glass`, `solar`, `window_lit`, `lamp`, `beacon`, `plasma` | Bleus sombres, brillants, jamais confondables avec le bleu d'équipe (plus foncés, plus métalliques). |
| Personnages | `skin`, `skin_dark`, `hair`, `hair_grey`, `eye`, `denim`, `shirt`, `boot`, `olive`, `olive_dark`, `suit` | Tons chauds et terreux ; l'uniforme militaire est `olive`. |
| Signalisation | `hardhat`, `safety_orange`, `reflective` | Jaune et orange réservés aux civils, aux chantiers et à la sécurité : un casque jaune veut dire « ouvrier ». |
| Nature et ressources | `wood`, `wood_light`, `leaves`, `leaves_dark`, `leaves_light`, `bark_birch`, `crop`, `crop_green`, `hay`, `soil`, `rock`, `rock_dark`, `ore`, `ore_crystal` | Couleurs naturelles ; le minerai (`ore`, orange légèrement émissif, et ses cristaux `ore_crystal`, émission 0,9) doit se repérer de loin. |
| Équipe | `team`, `team_glow` | Seules couleurs saturées bleu ou rouge du monde (voir ci-dessous). |
| Effets | `muzzle_flash` | Émissifs, visibles un instant seulement (flamme de bouche au tir). |
| Âge 3, système solaire | `ceramic`, `anodized`, `gold_foil`, `mirror`, `flux`, `helium3`, `ice`, `data_glow` | Coques en céramique claire pour se lire sur le fond presque noir du plateau, structures en métal anodisé bronze (jamais bleu) ; la lumière captée (`mirror`, `flux`, or chaud) est la seule couleur vive avec l'équipe, l'Hélium-3 est rose comme sur la carte, le Calcul vert. L'âge 2 emprunte déjà `mirror`, `flux`, `helium3` et `data_glow` pour annoncer ces ressources (Pétale, Étoile captive, Datacité). Les sièges 3 à 8 jouent aussi en vert, jaune, rose ou cyan : ces teintes restent sur de petites pièces (cerclages, voyants), jamais sur une surface plus grande que celle de l'équipe. |

## 3. Couleur d'équipe

Le matériau nommé `team` est remplacé en jeu par la couleur du propriétaire (bleu, rouge, puis vert et jaune), `team_glow` par sa version émissive pour les petites lumières.
Dans Blender, `team` est bleu pour les vignettes.
La couleur d'équipe doit se lire en un coup d'œil à la distance de jeu, donc couvrir une surface vue **de dessus** :

| Famille | Où mettre `team` | Surface visée vue de dessus |
| --- | --- | --- |
| Personnages | Gilet, veste ou plastron, épaulettes | 25 % au moins |
| Véhicules | Caisse ou capot, plus un liseré sur la tourelle | 40 % au moins |
| Bâtiments | Toiture, acrotère ou bandeau, plus un élément vertical (drapeau, enseigne) | 15 % au moins |
| Nature et ressources | Jamais | 0 |

Rien d'autre dans le monde n'est bleu ou rouge saturé : un toit rouge « décoratif » mentirait sur le propriétaire.

## 4. Éclairage

Les modèles sont jugés sous l'éclairage du jeu, partagé par la partie et la galerie dans `game/scripts/Render/SceneLighting.cs` : soleil chaud à 52° (ombres douces), ciel procédural, occlusion ambiante, tonemapping Filmic, léger bloom.
On ne règle jamais la lumière pour un modèle : si un modèle est trop sombre, on éclaircit ses matériaux.
L'émission est réservée aux lumières réelles (fenêtres la nuit plus tard, gyrophares, écrans, `team_glow`), avec une intensité de 1 à 2.

## 5. Budget

La galerie affiche le nombre de triangles de chaque modèle (pièces visibles seulement).

| Type | Triangles | Matériaux (surfaces) |
| --- | --- | --- |
| Personnage figé (pièces rigides) | 800 à 1 800 (ouvrier : 1 590) | 14 au plus |
| Personnage squeletté (`<rôle>_<nation>`) | 3 200 au plus, pièces montrées selon l'état comprises (fantassin : 2 730) | 12 au plus |
| Véhicule | 800 à 2 500 | 10 au plus |
| Bâtiment 2x2 | 1 500 à 4 000 | 12 au plus |
| Bâtiment 3x3 | 2 500 à 6 000 | 14 au plus |
| Bâtiment 4x4 | 4 000 à 9 000 | 16 au plus |
| Arbre, rocher, gisement | 100 à 600 | 4 au plus |

Chaque matériau d'un modèle coûte un appel de dessin par instance : avec 120 unités à l'écran, c'est le nombre de matériaux qui limite, pas les triangles.
Si les mesures de performance l'imposent, la bibliothèque passera à une palette en texture (un seul matériau par modèle) sans toucher aux scripts des modèles.

## 6. Silhouettes

Chaque type doit être reconnaissable en ombre chinoise à la distance de jeu : la galerie a une case « Silhouette » pour le vérifier.
Règles :

- Un trait distinctif par type, visible de dessus : le casque à large bord de l'ouvrier, le canon du blindé, le tube incliné de l'artillerie, les quatre rotors du drone, le dôme du Centre de gouvernement, les tours de refroidissement de la centrale, la fusée du Centre spatial.
- Deux modèles d'une même famille ne partagent pas leur trait principal (l'ouvrier et le fantassin se distinguent par le casque rond contre le casque à bord, et par l'arme tenue en travers).
- Les bâtiments ne sont pas des boîtes : au moins deux volumes de hauteurs différentes et un élément qui dépasse.

## 7. Échelle

Une case vaut 1 m de jeu et 1 unité dans Blender comme dans Godot.
Les unités sont dessinées à leur taille « modèle » puis agrandies de 1,35 en jeu (`EntityVisual.UnitScale`) pour rester lisibles.

| Objet | Taille modèle | Taille à l'écran |
| --- | --- | --- |
| Ouvrier, fantassin | 0,85 à 0,95 de haut | 1,15 à 1,3 case |
| Blindé, artillerie | 1,0 à 1,1 de long, 0,6 de large | environ 1,4 case de long |
| Drone | 0,7 d'envergure, vole à 1,5 | survole les toits bas |
| Bâtiment NxN | emprise N - 0,1 de côté, centré | hauteur 2x2 : 1,2 à 2,2 ; 3x3 : 0,8 à 3,5 ; 4x4 : 2,5 à 3,5 (le Centre spatial peut monter à 4) |
| Arbre | 1,2 à 1,6 de haut | dépasse l'ouvrier |

![Toutes les tailles côte à côte, caméra de jeu](captures/galerie-echelle.png)

## 8. Animations attendues

| Famille | Animations | Source |
| --- | --- | --- |
| Personnages | repos (respiration, regard), marche, récolte par ressource (bois, minerai, ferme), chantier, tir ou frappe, transport (charge visible sur le dos) | Actions Blender exportées dans le `.glb` |
| Véhicules | roulement (chenilles, roues), tourelle qui vise (`Turrets.Aim`), recul au tir (`SinceShot`), rotors du drone | Procédural en C# sur des pièces nommées, ou actions Blender |
| Bâtiments | croissance pendant le chantier (fournie par `BuildingModel`), en marche (fumée, pales, roue de mine, lumières), en production (`Producing` : portail ouvert, gyrophare), grève (`OnStrike` : tout s'arrête) | Procédural sur des pièces nommées, ou actions Blender |
| Nature | balancement léger, rétrécissement à l'épuisement (`Progress`) | Procédural |

Les animations restent courtes (12 à 48 images à 24 par seconde), bouclent proprement (la dernière clé égale la première) et lisent le geste de loin : on exagère l'amplitude, on accélère la frappe et on marque l'impact.
Toutes bouclent en jeu, sauf une action Blender dont le nom finit par `_once` (geste joué une fois).
Il n'y a pas d'animation de mort dans les modèles figés : quand une entité disparaît, `WorldView` joue l'éclair et les débris, puis `WorldView.Deaths.cs` garde le modèle comme dépouille.
Un personnage squeletté joue son clip `death_once` à la place de la bascule (`docs/design/personnages-kit.md`).
Un fantassin ou un ouvrier bascule sur le côté et reste couché, une épave fume, un drone tombe en vrille, un bâtiment s'affaisse ; puis tout s'enfonce dans le sol et le nœud est libéré.
La grève (piquet devant le bâtiment) et les dégâts (fumée sous 60 % de vie, feu sous 30 %) sont communs à tous les bâtiments et aux véhicules marqués `Machine` : `ModelDressing` les ajoute, aucun modèle n'a à les gérer.
Les améliorations achetées se voient : un groupe Blender `upg_neutral`, `upg_virtuous` ou `upg_predatory` n'apparaît que lorsque le propriétaire possède une amélioration de cette orientation pour ce type de bâtiment.

## 9. Évolution au fil des âges

La règle de couleur d'équipe, l'échelle et la lisibilité restent les mêmes ; seuls les matériaux et les formes évoluent.

| Âge | Matériaux | Formes | Lumière |
| --- | --- | --- | --- |
| 1 Contemporain | Béton, verre, acier, peinture | Orthogonales, industrielles, visibles et réparées | Presque aucune émission |
| 2 Planétaire | Blancs nacrés, composites, verre teinté, toitures végétalisées | Courbes douces, modules empilés, panneaux et éoliennes intégrés | Bandeaux `team_glow` fins |
| 3 Stellaire | Métaux sombres anodisés, céramiques | Structures orbitales, anneaux, câbles tendus | Émission forte, halos |
| 4 Galactique | Matières cristallines ou organiques | Formes fluides, flottantes | La lumière devient la matière |

Un modèle d'un âge suivant est un nouveau script et une nouvelle clé de contenu ; la palette s'enrichit d'une section par âge.

## 10. Le pipeline

```
art/lib/palette.py        couleurs et matériaux partagés
art/lib/kit.py            primitives biseautées, squelette, animations, export glTF, vignette
art/models/<clé>.py       un script par modèle
art/build.sh [clé...]     lance Blender en headless sur les scripts
game/assets/models/       les .glb générés, commités (le jeu se lance sans Blender)
art/renders/<clé>.png     vignette de contrôle rendue par Blender (non commitée)
game/scripts/Render/Models/<famille>/<Clé>Model.cs   le modèle côté jeu
game/scripts/Render/Models/Core/ModelRegistry.cs     une ligne par modèle
```

Commandes, depuis la racine du dépôt :

```sh
art/build.sh worker                                   # régénère worker.glb et art/renders/worker.png
export DOTNET_ROOT="$HOME/.dotnet"; dotnet build game/Game.csproj
GODOT=tools/godot.sh   # sans prendre le focus (CLAUDE.md)
$GODOT --path game --gallery worker --screenshot /tmp/worker.png          # planche : vue de jeu, silhouette, gros plan, poses
$GODOT --path game --gallery worker --anim --screenshot /tmp/anim.png     # chaque pose à 4 instants de son cycle
$GODOT --path game --gallery all --screenshot /tmp/tous.png               # tous les modèles, triangles
$GODOT --path game --gallery lineup --screenshot /tmp/echelle.png         # toutes les tailles, caméra de jeu
$GODOT --path game --gallery worker                                       # fenêtre animée en temps réel
```

Avec `--screenshot`, les modèles sont figés à l'instant écrit sur chaque case : deux lancements donnent la même image (aux fumées près, qui restent des particules en temps réel), ce qui permet de comparer avant et après une retouche.
Sans `--screenshot`, la fenêtre reste ouverte et les modèles s'animent en temps réel.

### Écrire un modèle Blender

Conventions de `kit.py` : Z vers le haut, le modèle regarde vers +X, pose sur z = 0, centré sur son emprise.
Une `Pose` s'exprime dans les axes du modèle : `pitch` envoie l'extrémité de l'os vers l'avant, `roll` vers la gauche, `yaw` tourne autour de la verticale.
Les pièces liées à un os (`bone=`) forment une seule maille à poids rigides ; une pièce avec `group=` devient un objet nommé, que le jeu peut cacher ou animer.

```python
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit

k = Kit("mine")
k.box("socle", (1.9, 1.9, 0.08), (0, 0, 0.04), "asphalt")
k.box("toit", (0.8, 0.7, 0.1), (0.5, -0.45, 0.6), "team")
k.cyl("roue", 0.3, 0.07, (-0.3, 0.4, 1.7), "metal_light", rot=(90, 0, 0), group="Wheel")
k.pivot("Wheel", (-0.3, 0.4, 1.7))   # la roue tournera autour de son axe
k.build()
```

Pour un personnage, voir `art/models/worker.py` : `k.rig([...])` crée les os, `bone=` attache chaque pièce, `k.action("walk", 12, {...})` crée une animation.

### Brancher le modèle dans le jeu

```csharp
using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>Mine (2x2): built by art/models/mine.py.</summary>
public sealed class MineModel : GlbModel
{
    public static readonly ModelSpec Spec = new("mine", ModelKind.Building, 1.9f, 2, (owner, seed) => new MineModel(owner, seed));

    private MineModel(int owner, int seed) : base("mine", owner, seed) { }

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);                                              // sort de terre pendant le chantier
        if (s.Complete && !s.OnStrike) Part("Wheel")?.RotateZ(s.Dt * 2.5f);  // l'axe Y de Blender est l'axe Z de Godot
    }
}
```

Puis une ligne `MineModel.Spec` dans `ModelRegistry.All`, dans le bloc de sa famille.
Un modèle encore en primitives C# (`BuildingModel`, `ModelKit.Box`...) reste valable : les deux voies respectent le même contrat.

Le contrat (`Render/Models/Core/Model.cs`) :

- `Model` construit son nœud dans le constructeur, à partir du propriétaire (couleur d'équipe) et d'une graine (variation, décalage d'animation).
- `Animate(in ModelState s)` est appelé à chaque image par `Model.Update`, qui ajoute ensuite l'habillage commun (`ModelDressing` : piquet de grève, fumée et feu) ; `ModelState` contient tout ce qu'un modèle peut afficher : `Time`, `Dt`, `Speed`, `Action` (repos, récolte, chantier, attaque), `TargetKey`, `Cargo`, `SinceShot`, `Aiming`, `AimYaw`, `Progress`, `Producing`, `OnStrike`, `Health`, `Upgrades` (orientations des améliorations achetées pour ce type de bâtiment) et `Screening` (un ouvrier travaille derrière cette ressource, l'arbre s'estompe).
  Un modèle ne lit jamais la simulation.
- Un bâtiment montre ses améliorations en appelant `ShowUpgrades(s)` de `GlbModel` (déjà fait par `ProductionBuilding`), et le script Blender finit par `k.build(hide=("upg_",))` pour que la vignette les cache.
  `UpgradePoses(période)` ajoute à la galerie les poses « Neutre + vertueuse » et « Neutre + prédatrice ».
- `ModelSpec` donne la clé de contenu, le type, la hauteur (barres de vie, icônes), l'emprise et, en option, les poses montrées par la galerie.
- `GlbModel` charge le `.glb`, peint `team` et `team_glow`, et offre `Play(clip, dt, speed)`, `Show(pièce, visible)` et `Part(nom)`.

### Styles régionaux des bâtiments (essai du 12/12/2026)

Quelques bâtiments ont une variante par style régional, partagé entre nations comme dans Age of Empires : même emprise, même silhouette, mêmes pièces animées, d'autres toits, façades et détails.
Le modèle commun est le style Europe ; `art/models/<clé>.py` prend un style (`build(style)`), `art/models/<clé>_<style>.py` produit la variante, couleurs et arbres des styles dans `art/lib/architecture.py`.
La table nation vers style et le choix de la variante sont côté client (`Models/Core/ArchitectureStyles.cs`, `ModelFactory.ModelKey(clé, nation)`) ; planche : `--gallery styles`.

### Répartition entre les familles

| Famille | Scripts Blender | Fichiers C# |
| --- | --- | --- |
| Personnages | `worker`, `infantry`, `genius` (galerie seulement) | `Models/Characters/` |
| Véhicules | `tank`, `drone`, `artillery` | `Models/Vehicles/` |
| Bâtiments civils | `hq`, `housing`, `business` | `Models/Civil/` |
| Énergie et ressources | `farm`, `mine`, `thermal`, `solar`, `fusion` | `Models/Production/` |
| Militaire et spatial | `barracks`, `factory`, `spaceport` | `Models/Military/` |
| Terre, âge 2 | `nanofactory`, `datacity`, `captive_star`, `launch_pad` | `Models/Planetary/` (sur `ProductionBuilding`) |
| Orbite (âge 2) | `orbital_dock`, `defense_platform`, `first_petal` ; `cargo`, `fighter`, `frigate`, `torpedo`, `constellation` ; `station_module`, `return_capsule`, `swarm_seed` (icônes) | `Models/Space/` (clés listées dans `OrbitModels.cs`, vaisseaux sur `StellarShip`) ; coques nacrées et blanches, feuille d'or et panneaux solaires, pour se distinguer de la céramique et du bronze de l'âge 3 |
| Système solaire (âge 3) | `stellar_forge`, `swarm_segment`, `stellar_yard`, `scoop_station`, `compute_substrate`, `beam_lance`, `great_beam` ; `construction_swarm`, `corvette`, `drone_swarm`, `stellar_frigate`, `solar_sail`, `tug`, `return_shuttle` (icône) | `Models/Stellar/` (clés dans `StellarModels.cs`, vaisseaux sur `StellarShip`) ; la galerie les montre sur le fond et sous la lumière des plateaux spatiaux |
| Nature et terrain | `forest`, `ore`, rochers et sol (`TerrainBuilder.cs`) | `Models/Nature/` |

Chacun ne touche que ses fichiers ; les fichiers partagés (`art/lib/*`, `Models/Core/*`, `ModelRegistry.cs`, `SceneLighting.cs`, `Palette.cs`) changent par petites modifications isolées, en ajoutant plutôt qu'en modifiant.
Une couleur manquante s'ajoute à la fin de sa section dans `palette.py` (et dans `Palette.cs` si le code C# s'en sert).

### Avant de commiter un modèle

1. `art/build.sh <clé>` sans erreur, vignette `art/renders/<clé>.png` regardée.
2. Planche `--gallery <clé>` et `--gallery <clé> --anim` regardées : silhouette distincte, couleur d'équipe lisible dans la vue de jeu, rien ne flotte ni ne traverse le sol, budget respecté.
3. `--gallery lineup` : la taille est juste à côté des autres.
4. Une partie `--autoplay --fast 12 --sim-seconds 180 --zoom 12 --screenshot` : le modèle en situation.
5. Le `.glb` régénéré est commité avec son script.

## 11. Limites connues

- Le squelette scripté des modèles figés est rigide (pas de pliage de genou ni de coude) : c'est voulu pour le style figurine et cela reste robuste à générer.
  Les personnages à déformations souples partent du mannequin CC0 de Quaternius, repeint à notre palette : `docs/design/personnages-kit.md` et `docs/design/personnages-nations.md`.
  Prototype de décembre 2026 : l'ouvrier et le fantassin américains portent des tenues Quaternius Ultimate Modular Men (CC0) et des clips Mesh2Motion (CC0) sur notre squelette, une unité de haut et environ 3000 triangles (`art/lib/outfit.py`, `docs/design/personnages-kit.md` section 1).
- Les `.glb` sont lus à l'exécution par `GltfDocument`, sans l'import de l'éditeur ; pour un export du jeu, il faudra inclure `assets/models/*.glb` dans le filtre d'export.
- Les icônes du HUD (`Ui/IconFactory.cs`) cadrent le modèle entier : l'ouvrier y paraît petit, un cadrage en buste serait plus lisible.
