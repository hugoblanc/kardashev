# Rapport : direction artistique 3D, pipeline des modèles et ouvrier de référence

Session du 7 décembre 2026.
Branche `worktree-agent-a161d7f0d78baf88b`, commits listés en fin de document.

## Ce qui a été fait

1. Direction artistique écrite dans `docs/design/direction-artistique.md` : style, palette, couleur d'équipe, éclairage, budget, silhouettes, échelle, animations, évolution par âge, pipeline et contrat.
2. Code des modèles découpé pour le travail en parallèle : un fichier par modèle dans `game/scripts/Render/Models/<famille>/`, un contrat commun dans `Models/Core/`, un registre d'une ligne par modèle.
   Le rendu est resté identique au pixel près sur les captures de départ (comparaison automatique avant et après, différence nulle).
3. Pipeline Blender piloté en Python, à la demande de l'intégrateur : `art/lib/` (palette, primitives biseautées, squelette, animations, export glTF, vignette EEVEE), un script par modèle dans `art/models/`, `art/build.sh` qui génère les `.glb` commités dans `game/assets/models/`.
4. Galerie dans le client : `--gallery <clé|all|lineup> [--anim] --screenshot <png>`.
5. Ouvrier de référence refait par ce pipeline, montré en galerie et en jeu.
6. Bug de brouillard corrigé : les rochers de bordure de carte n'apparaissent plus sur les cases jamais explorées.

## La direction artistique en bref

- Diorama low-poly : volumes simples en facettes plates, biseaux de 1 à 2 cm qui accrochent la lumière, aucune texture.
- Proportions de figurine lisibles de haut : grosse tête, casque, outils et canons surdimensionnés, rien sous 3 cm.
- Matériaux neutres et désaturés ; le bleu ou rouge d'équipe est la seule couleur saturée du monde, sur 25 % de la surface vue de dessus d'un personnage, 40 % d'un véhicule, 15 % d'un bâtiment, jamais sur la nature.
- Éclairage unique, celui de la partie, partagé avec la galerie (`Render/SceneLighting.cs`).
- Budget : personnage 800 à 1 800 triangles, véhicule jusqu'à 2 500, bâtiment 4x4 jusqu'à 9 000 ; le nombre de matériaux par modèle est la vraie limite (un appel de dessin chacun).
- Chaque type a un trait distinctif visible en ombre chinoise ; la galerie a une case silhouette pour le vérifier.
- Échelle : 1 case = 1 m ; les unités sont agrandies de 1,35 en jeu ; l'ouvrier fait 1,15 case à l'écran.

![Ouvrier : vue de jeu, silhouette, gros plan bleu et rouge, poses](captures/galerie-ouvrier.png)

![Animations : chaque pose à quatre instants](captures/galerie-ouvrier-anim.png)

![En jeu, partie automatique à 2 min 30](captures/jeu-ouvriers.png)

![Toutes les tailles à la caméra de jeu](captures/galerie-echelle.png)

## Le contrat de modèle

Un modèle construit son nœud à partir du propriétaire et d'une graine, puis s'anime à partir d'un `ModelState` (vitesse, action, cible, chargement, tir et visée, chantier, production, grève, santé, temps).
Il ne lit jamais la simulation : `EntityVisual` traduit l'entité en `ModelState`, la galerie fabrique des `ModelState` de démonstration.

Ajouter un modèle produit par Blender :

```python
# art/models/mine.py
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from kit import Kit

k = Kit("mine")
k.box("socle", (1.9, 1.9, 0.08), (0, 0, 0.04), "asphalt")
k.box("toit", (0.8, 0.7, 0.1), (0.5, -0.45, 0.6), "team")
k.cyl("roue", 0.3, 0.07, (-0.3, 0.4, 1.7), "metal_light", rot=(90, 0, 0), group="Wheel")
k.pivot("Wheel", (-0.3, 0.4, 1.7))
k.build()
```

```csharp
// game/scripts/Render/Models/Production/MineModel.cs
public sealed class MineModel : GlbModel
{
    public static readonly ModelSpec Spec = new("mine", ModelKind.Building, 1.9f, 2, (owner, seed) => new MineModel(owner, seed));

    private MineModel(int owner, int seed) : base("mine", owner, seed) { }

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        if (s.Complete && !s.OnStrike) Part("Wheel")?.RotateZ(s.Dt * 2.5f);
    }
}
```

Puis `MineModel.Spec` dans `ModelRegistry.All`, et `art/build.sh mine`.
Pour un personnage animé, `art/models/worker.py` et `Models/Characters/WorkerModel.cs` servent d'exemple complet (squelette, actions, outils et chargements affichés selon l'action).

## Commandes

```sh
art/build.sh [clé...]                                                  # .glb + vignette art/renders/<clé>.png
GODOT=tools/godot.sh   # sans prendre le focus (CLAUDE.md)
$GODOT --path game --gallery worker --screenshot /tmp/worker.png       # planche d'un modèle
$GODOT --path game --gallery worker --anim --screenshot /tmp/anim.png  # poses à 4 instants
$GODOT --path game --gallery all --screenshot /tmp/tous.png            # tous les modèles et leurs triangles
$GODOT --path game --gallery lineup --screenshot /tmp/echelle.png      # toutes les tailles, caméra de jeu
```

Avec `--screenshot`, les modèles sont figés à l'instant annoncé : la même commande redonne la même image, aux fumées près.

## Brouillard de guerre

Le brouillard était déjà une passe plein écran qui lit la profondeur, pas un plan posé sur le terrain.
Le défaut venait de son bord flou : une case non explorée voisine d'une case vue reçoit un brouillard partiel, et les grands rochers de bordure (jusqu'à 1,7 m) y restaient visibles à 30 ou 40 %, ce qui les faisait « sortir » du noir.
Les rochers ont maintenant leur propre shader, qui lit la texture de visibilité à l'origine de chaque rocher et ne le dessine pas tant que sa case n'a jamais été explorée.

![Avant : rochers gris au bord du noir](captures/brouillard-avant.png)

![Après : rien ne dépasse](captures/brouillard-apres.png)

## Vérifications

- `dotnet build Kardashev.slnx` : 0 avertissement, 0 erreur.
- `dotnet test` : 73 tests réussis, 1 ignoré (déjà ignoré avant).
- `--selftest` : 15/15.
- Captures de départ, partie automatique et galerie regardées image par image.

## Revue adverse

Un sous-agent a relu le diff sans connaître mes conclusions (rapport dans le dossier de session, hors dépôt) : aucun constat bloquant, six importants.

Corrigés :

- La boucle des animations ne dépend plus d'une méthode virtuelle appelée dans un constructeur : toutes bouclent sauf les actions nommées `*_once`, et le paramètre `loop=` mort de `kit.py` a disparu.
- Un `.glb` manquant donne une boîte aux couleurs de l'équipe au lieu d'un ouvrier invisible.
- Le preset d'export inclut `assets/models/*.glb` (non vérifié par un export réel).
- La galerie fige les modèles à l'instant annoncé (avant, la capture ajoutait 2 s d'animation et un décalage aléatoire par graine) ; seules les fumées restent en temps réel.
- `IconFactory` lit le type d'unité dans `ModelRegistry` au lieu d'une liste codée en dur (une ligne dans un fichier du chantier des contrôles, nécessaire pour qu'une nouvelle unité ait une icône correcte).
- `CLAUDE.md` mentionne le pipeline, la galerie et le registre.
- Mineurs : remplaçant d'une clé inconnue qui n'écrase plus l'échelle des unités ni ne rétrécit les ressources, `Turrets` déplacé dans `Models/Core`, culling des faces arrière activé dans les matériaux Blender, `art/build.sh` qui ne s'arrête plus sur un script silencieux, code mort retiré.

Écartés : le délégué nommé pour `ModelSpec.Create` (l'ordre propriétaire puis graine est documenté et identique partout), la constante de hauteur de vol partagée (repris tel quel de l'ancien code, à traiter avec le drone), la déduction du chargement « minerai » (correcte tant que le seul gisement de Matériaux non forestier est `ore`).

## Points ouverts

- Le squelette scripté est rigide (pas de genoux ni de coudes) : robuste et conforme au style figurine.
  Si un personnage demande des déformations souples, l'alternative est un personnage CC0 déjà riggé (Quaternius, Kenney, licence à vérifier par pack) repeint à notre palette dans Blender.
- L'icône HUD de l'ouvrier paraît petite : `Ui/IconFactory.cs` cadre le modèle entier ; un cadrage en buste serait meilleur, mais ce fichier appartient au chantier des contrôles.
- Le bâtiment `fusion` n'a toujours pas de modèle (boîte d'équipe provisoire).
- Pour exporter le jeu, il faudra inclure `assets/models/*.glb` dans le filtre d'export, car ils sont lus à l'exécution.

## Branche et commits

Branche `worktree-agent-a161d7f0d78baf88b`, commits locaux non poussés : `af11b9a` (découpage des modèles), `e287e10` (pipeline Blender, galerie, ouvrier, brouillard), `4b5f5ff` (direction artistique et corrections de la revue), puis ce rapport.
