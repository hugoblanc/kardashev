# Kit des personnages animés

Ce document permet à un agent qui ne connaît rien du projet de fabriquer un personnage humain animé propre : un rôle (ouvrier, fantassin, tireur d'élite...) pour une nation (États-Unis, Chine...).
À quoi il doit ressembler : `docs/design/personnages-nations.md`.
Le style général et les budgets : `docs/design/direction-artistique.md`.

## 1. Comment ça marche

- Tous les personnages partagent un mannequin CC0 (Quaternius, `art/third_party/quaternius/ual_humanoid.glb`, licence dans `art/third_party/LICENSES.md`) et son squelette de 23 os.
- `art/lib/humanoid.py` (classe `Humanoid`) en fait une figurine du jeu : grosse tête, grosses mains en moufles, jambes raccourcies, carrure épaissie.
  Le script d'un personnage ne fait que l'habiller (zones peintes, couvre-chef, accessoires) puis appelle l'équipement de son rôle.
- `art/lib/gear/<rôle>.py` porte ce qui est commun à toutes les nations d'un rôle : les clips (noms standard) et les objets tenus.
- `art/lib/anim.py` compose les clips qui n'existent pas en CC0 (visée, tir, rechargement, pioche, charge, soin, pancarte, geste du génie) par cinématique inverse sur les clips de Quaternius ; le résultat est cuit en clés à la génération.
- `art/build.sh <rôle>_<nation>` écrit `game/assets/models/<rôle>_<nation>.glb`.
- Côté jeu, rien à écrire : `RigCatalog` (`game/scripts/Render/Models/Characters/`) trouve seul tout fichier `<rôle>_<nation>.glb` dont le rôle est connu, `RigModel` joue le bon clip selon l'état de l'unité (déplacement, travail, combat, soin, mort), et une nation sans personnage garde le modèle commun du rôle.
  Le rôle doit être dans `RigCatalog.Roles` (ouvrier, fantassin, tireur d'élite, infirmier, génie, piquet de grève y sont déjà) et la nation dans le contenu du jeu (`usa`, `china`...) : un autre nom avec un tiret bas reste un modèle rigide.
  L'éclaireur est une voiture : il n'a pas de personnage pour l'instant.

### Personnages en tenue libre (prototype, décembre 2026)

L'ouvrier et le fantassin américains (`art/models/worker_usa.py`, `art/models/infantry_usa.py`) ne sont plus des figurines `Humanoid` : ce sont des tenues Quaternius Ultimate Modular Men (CC0, `art/third_party/quaternius/umm_men.glb`) portées par `art/lib/outfit.py` (classe `Outfit`).
- `Outfit(clé, mailles)` charge les mailles UMM choisies, ferme les doigts en poings, construit le squelette du jeu (les 21 os de `Humanoid` sans les orteils) sur les articulations UMM et y transfère les poids.
  Le personnage mesure une unité du jeu, environ 30 % de plus que la figurine, avec ses vraies proportions.
- `k.dress(paint)` repeint les matériaux UMM par zone (`paint(matériau, zone, point)` rend un nom de la palette, ou `None` pour retirer la face), puis réduit la maille à 2300 triangles.
  La couleur d'équipe ne va que sur le gilet et le couvre-casque ; l'uniforme garde la couleur de la nation.
- `k.animations(clips)` prend les clips Mesh2Motion (CC0, `art/third_party/mesh2motion/m2m_human.glb`) sous la forme `"m2m:<clip>"` ; un nom sans préfixe désigne un clip de la UAL (chemin prévu, aucun modèle ne s'en sert encore).
  Ils sont reciblés sur notre squelette par rotations du monde, puis la marche, la course et la charge sont recalées dans le temps à la foulée du client.
- Le fusil du fantassin se pose entre les deux poings d'un clip au fusil (`k.hold_between_hands`), et `k.level` réoriente la main droite image par image pour que le canon vise toujours le poing gauche : les clips Mesh2Motion tiennent une arme invisible, pas tous de la même façon.
- Les clips du rôle sont dans `CLIPS_M2M` (`art/lib/gear/worker.py`) et `gear_outfit` (`art/lib/gear/infantry.py`) ; les accessoires rigides (casque, fusil, outils, charges) restent faits maison et accrochés à un os.

## 2. Fichiers

Un agent de personnage **crée** :

- `art/models/<rôle>_<nation>.py` : son script (modèle en section 3) ;
- `game/assets/models/<rôle>_<nation>.glb` et `.glb.import` : générés par `art/build.sh`, commités avec le script.

Il **peut modifier**, seulement s'il est le propriétaire du rôle dans sa vague (section 8) :

- `art/lib/gear/<rôle>.py` : clips et objets du rôle, communs à toutes ses nations.

Il **ne touche pas** : `art/lib/humanoid.py`, `art/lib/anim.py`, `art/lib/nations.py`, `art/lib/kit.py`, `art/lib/palette.py`, ni aucun fichier de `game/scripts`.
Une couleur propre à son personnage se déclare dans son script : `k.color("usa_scrubs", (0.3, 0.5, 0.6))` (préfixe de la nation).
S'il lui manque quelque chose dans une bibliothèque commune (un point d'accroche, un clip composé, une fonction), il le note dans son rapport avec le besoin précis ; l'intégrateur le fera une fois pour tous.

## 3. Modèle de script

À copier dans `art/models/<rôle>_<nation>.py`, puis remplir.
Les deux fantassins (`art/models/infantry_usa.py`, `art/models/infantry_china.py`) et les deux ouvriers sont des exemples complets.

```python
"""<Rôle> <nation> d'aujourd'hui, squeletté (art/lib/humanoid.py ; fiche : docs/design/personnages-nations.md).

Brief : une phrase sur qui est ce personnage.
- Silhouette :
- Couvre-chef :
- Tenue :
- Palette :
- Accessoire distinctif :
- De loin : ce qui le distingue de la même unité d'une autre nation, et ce qui porte la couleur d'équipe vue de dessus.
"""

import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from gear.<rôle> import gear, hide  # noqa: E402
from humanoid import Humanoid  # noqa: E402
from nations import <NATION>  # noqa: E402

k = Humanoid("<rôle>_<nation>")
k.inflate({"chest": 0.04, "belly": 0.03, "upperarm": 0.015, "thigh": 0.015})  # épaisseur de la tenue, en mètres du mannequin

# Limites de tenue (mètres du mannequin, mesurées sur le corps) puis découpes de la peau à ces limites.
SHOULDER, WAIST, BOOT = k.mark("shoulder") - 0.01, k.mark("waist") - 0.05, k.mark("ankle") + 0.04
k.cut_x(SHOULDER)
k.cut_z(WAIST, BOOT)


def paint(zone, p):
    """Matériau de chaque face : zone (head, neck, chest, belly, hips, upperarm, forearm, hand, thigh, calf, foot)
    et p, le centre de la face en mètres du mannequin (x : vers sa gauche, z : vers le haut)."""
    if zone in ("head", "neck"):
        return "skin"
    if zone in ("chest", "belly") and p.z > WAIST and abs(p.x) < SHOULDER:
        return "team"
    return <NATION>["uniform"]


k.outfit(paint)
k.face(helmet=True)          # helmet=True : les cheveux ne dépassent qu'à la nuque ; moustache=, beard=, hair= au choix
k.collar("collar", <NATION>["uniform"], thick=0.016)   # cache la frontière entre la peau et la tenue au cou

# Couvre-chef : posé sur la boîte de la tête au repos (centre, largeur, hauteur, profondeur, en unités du jeu).
c, w, h, d = k.head_box()
r = w / 2
k.helmet("helmet", r * 1.3, (c.x, c.y, c.z + h * 0.1), <NATION>["helmet"], height=r * 1.25)  # coque + couvre-casque d'équipe

# Accessoires : dans un bloc attach, les pièces suivent l'os du point d'accroche (section 4).
with k.attach("back") as s:
    k.box("pack", s.size(0.15, 0.06, 0.13), s.p(-0.03, 0.028, 0.0), <NATION>["uniform"], bevel=0.016)

gear(k)                      # clips et objets du rôle (art/lib/gear/<rôle>.py), avec leurs contrôles
k.build(hide=hide())
```

Primitives (toutes en unités du jeu, le personnage regarde +X, Z vers le haut) : `box`, `cyl`, `dome`, `sphere`, `beam`, `torus` (`art/lib/kit.py`), plus `helmet`, `collar`, `face` (`art/lib/humanoid.py`).
Matériaux : ceux de `art/lib/palette.py` (`team` pour la couleur d'équipe, `skin`, `hair`, `metal`, `rubber`, `wood_light`, `paint_white`...), ceux de la nation (`art/lib/nations.py`) et ceux déclarés par `k.color`.

## 4. Points d'accroche

`k.socket(nom)` rend un repère au repos ; `s.p(a, b, c)` est le point à ces distances sur ses trois axes, `s.size(a, b, c)` des dimensions sur ces axes pour `box`.
`with k.attach(nom, group=...) as s:` fait suivre à toutes les pièces du bloc l'os du point d'accroche.

| Nom | Os | a | b | c |
| --- | --- | --- | --- | --- |
| `hand_r`, `hand_l` | main | le manche serré dans le poing (vers l'avant au repos) | le dos de la main (le côté qui frappe) | troisième axe |
| `back` | haut du dos | vers le haut | vers l'arrière | vers la droite |
| `chest` | haut du dos | vers le haut | vers l'avant | vers la droite |
| `head` | tête | vers le haut | vers l'avant | vers la droite |
| `hip_r`, `hip_l` | bassin | vers le bas | vers l'extérieur | vers l'avant |

Groupes (argument `group`), lus par le jeu sans code propre au rôle :

- `tool_<nom>__<clip>[__<clip>]` : montré seulement pendant ces clips (la hache pendant `chop`, le bandage pendant `heal`) ;
- `cargo_wood`, `cargo_food`, `cargo_ore` : montré selon ce que l'unité porte ;
- sans groupe : la pièce fait partie du corps et est toujours visible (fusil, sac, casque).

Fixer un outil ou une arme, c'est un bloc `attach("hand_r")` : le manche le long de `a`, le fer ou le canon du côté `b`.
Deux contrôles de génération s'y appliquent, pour tout outil et toute arme :

- `k.strikes("tool_axe", "chop", reach=0.28)` : au moment le plus rapide du geste, le fer avance du côté du tranchant (sinon : frappe du dos, la génération échoue) ;
- `k.aims("rifle", ["aim", "fire"], reach=0.36)` : à chaque image de ces clips, le canon pointe devant le personnage à 25° près.

Les deux contrôles lisent aussi l'objet lui-même au repos : le fer (les pièces du groupe `tool_axe...` au-delà de 60 % de `reach` le long du manche) doit être du côté `b`, et le canon, une pièce nommée obligatoirement `<arme>_barrel` (`rifle_barrel`), doit partir vers `b`.
Un outil ou une arme monté à l'envers fait échouer la génération, quel que soit le geste.

## 5. Clips

Un clip du jeu porte un nom standard ; `RigModel` le choisit selon l'état de l'unité, et retombe sur le suivant quand le personnage ne l'a pas.

| Nom | Joué quand | Repli |
| --- | --- | --- |
| `idle` | à l'arrêt, sans travail | (obligatoire) |
| `walk` | déplacement lent (moins de 1,25 unité par seconde) | `run` |
| `run` | déplacement normal | `walk` |
| `carry` | déplacement avec une charge | `run` |
| `chop`, `mine`, `farm` | récolte du bois, du minerai, de la ferme | `build` |
| `build` | chantier | `idle` |
| `aim` | en combat, entre deux tirs | `idle` |
| `fire` | un tir (recalé sur chaque coup, 1,4 s) | `aim` |
| `reload` | juste après la fenêtre de tir, quand l'unité n'attaque plus (pas entre deux cibles) | `idle` |
| `heal` | soin (l'unité « attaque » un allié) | `idle` |
| `talk`, `point` | geste demandé par `ModelState.Gesture` (aujourd'hui la galerie et les portraits seulement) | `idle` |
| `death_once` | mort, jouée une fois, la dépouille reste | bascule du modèle commun |

Un nom qui finit par `_once` ne boucle pas.
Dans `art/lib/gear/<rôle>.py`, un clip est soit le nom d'un clip source de Quaternius (liste dans `art/third_party/quaternius/trim.py`), soit `anim.Clip(source, composition, seconds=...)` : la source donne le corps et les jambes, la composition place les mains par cinématique inverse à chaque image.
Composer un nouveau geste se fait dans `art/lib/anim.py` (intégrateur) : une fonction `fn(rig, t)` qui appelle `rig.lean`, `rig.grip(côté, point, manche, dehors, pole)` ou `rig.reach`, sur le repère `rig.chest()` ou `rig.body()`.

La course et la marche ont une foulée fixe (`anim.RUN_STRIDE`, `anim.WALK_STRIDE`, recopiées dans `RigModel.cs`) : la génération vérifie que les jambes ne glissent pas, donc ne changez pas les proportions des jambes dans un script de personnage.

## 6. Commandes

Depuis la racine du dépôt ; Godot toujours par `tools/godot.sh` (jamais le binaire, jamais au premier plan) et par `tools/lock.sh godot` pour partager la machine.

```sh
art/build.sh <rôle>_<nation>                                                                   # génère le .glb, contrôles compris (~10 s)
dotnet build Kardashev.slnx                                                                    # rien à compiler pour un personnage, mais le jeu doit rester propre
tools/lock.sh godot tools/godot.sh --path game --gallery closeup:<rôle>_<nation> --screenshot /tmp/gros-plans.png   # 18 gros plans : repos et geste du rôle, cou, nuque, mains, visage, dessus
tools/lock.sh godot tools/godot.sh --path game --gallery <rôle>_<nation> --anim --screenshot /tmp/poses.png          # chaque clip du rôle à quatre instants
tools/lock.sh godot tools/godot.sh --path game --gallery nations:<rôle> --screenshot /tmp/nations.png                 # modèle commun et toutes les nations à la distance de jeu, en silhouette, en gros plan
tools/lock.sh godot tools/godot.sh --path game --gallery reel:<rôle> --fixed-fps 30 --write-movie /tmp/reel.avi      # vidéo de tous les clips, toutes nations (puis ffmpeg vers mp4)
tools/lock.sh godot tools/godot.sh --path game --theatre test --rigshots /tmp/partie                                  # en partie : ouvriers et fantassins seulement (les autres rôles : galeries ci-dessus)
tools/verify.sh quick age1                                                                     # build, tests, selftest (dont les contrôles des personnages)
```

## 7. Contrôle qualité avant de rendre

Chaque point se vérifie sur une capture regardée, pas sur la sortie d'une commande.

- [ ] `art/build.sh` passe sans `ÉCHEC` : peau (poids, os, faces retournées), frappe du tranchant, visée devant, foulée, budget (3 200 triangles au plus, pièces montrées selon l'état comprises ; 12 matériaux au plus sur la peau et les pièces toujours visibles).
- [ ] Gros plans : cou et nuque nets (pas de dents de scie à l'encolure ni aux manches), mains en moufles entières, visage lisible (yeux, sourcils, nez, bouche), rien ne traverse la peau (cheveux sous le casque, sac dans le dos), l'objet tenu dans le poing et dans le bon sens.
- [ ] Planche des poses : chaque clip lisible, l'objet du rôle visible là où il doit l'être, rien sous le sol.
- [ ] `--gallery nations:<rôle>` : à la distance de jeu, la couleur d'équipe se voit au moins autant que sur le modèle commun du rôle (première colonne) ; la nation se distingue de l'autre nation du même rôle ; la silhouette dit le rôle.
- [ ] Les invariants du rôle (`docs/design/personnages-nations.md`, section 3) sont tous là ; la règle anti-caricature (section 2) est respectée.
- [ ] `tools/verify.sh quick age1` rend une ligne `VERIFY quick OK`.
- [ ] Le script, le `.glb` et le `.glb.import` sont commités ensemble (et `art/lib/gear/<rôle>.py` si on en est propriétaire).

## 8. Travailler à plusieurs sans conflit

Un agent par personnage (rôle × nation), en deux vagues, pour qu'aucun fichier n'ait deux auteurs en même temps :

- **Vague 1**, une nation (États-Unis) : un agent par rôle, propriétaire de `art/lib/gear/<rôle>.py` (un point de départ y est déjà, cuit sans erreur mais jamais regardé en jeu : à mettre au point), qui crée `art/models/<rôle>_usa.py`.
- **Vague 2**, l'autre nation (Chine), après la fusion de la vague 1 : un agent par rôle, qui ne crée que `art/models/<rôle>_china.py` et lit `art/lib/gear/<rôle>.py` sans le changer.
- Les nations suivantes refont la vague 2, une fois leur fiche remplie et leurs couleurs ajoutées à `art/lib/nations.py` par l'intégrateur.

Les fichiers créés par deux agents différents ne se recouvrent jamais, et chaque `.glb` appartient à un seul script : la fusion est une simple réunion de fichiers.
Un rôle neuf (absent de `RigCatalog.Roles`) ou un geste neuf dans `art/lib/anim.py` passe par l'intégrateur avant la vague.

Les `.glb` sont générés : un changement de bibliothèque change le résultat de scripts qu'on n'a pas touchés.
D'où trois règles :

- qui modifie `art/lib/gear/<rôle>.py` régénère et commite tous les `<rôle>_*.glb` qui existent déjà (`art/build.sh <rôle>_usa <rôle>_china ...`) ; en vague 1, c'est le cas de l'ouvrier et du fantassin, faits pour les deux nations ;
- `art/lib/anim.py`, `art/lib/humanoid.py` et `art/lib/nations.py` ne changent qu'entre deux vagues, par l'intégrateur, suivis de `art/build.sh` sans argument et de la fusion des `.glb` régénérés ;
- deux agents ne régénèrent jamais le même `.glb` en même temps (un binaire ne se fusionne pas).
