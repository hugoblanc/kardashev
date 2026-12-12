# Ressources 3D tierces

Tout ce dossier vient de ressources libres de droits, sous licence Creative Commons Zero (CC0 1.0, domaine public) : https://creativecommons.org/publicdomain/zero/1.0/
Les scripts de ce dossier (`*.py`, `fetch.sh`) sont les nôtres ; les fichiers téléchargés ne sont jamais exécutés, seulement importés comme glTF par Blender.
La mention de l'auteur n'est pas obligatoire ; elle est faite ici par courtoisie et pour la traçabilité.
Aucun compte ni paiement n'a été nécessaire : ce sont les versions gratuites « Standard » des packs.

## Quaternius, personnages squelettés (`quaternius/`)

Licence vérifiée le 2026-12-11 trois fois : sur la page officielle de chaque pack (quaternius.com, mention « License CC0 » avec lien vers la CC0 1.0), sur la page itch.io (« Asset license : Creative Commons Zero v1.0 Universal ») et dans le fichier `License.txt` de chaque archive (« CC0 1.0 Universal (CC0 1.0) Public Domain Dedication »).

| Fichier du dépôt | Pack (version) | Auteur | Licence | Source |
| --- | --- | --- | --- | --- |
| `quaternius/ual_humanoid.glb` : mannequin, squelette de 65 os, clips `Idle_Loop`, `Walk_Loop`, `Walk_Carry_Loop`, `Jog_Fwd_Loop`, `Sprint_Loop`, `Sword_Attack`, `Fixing_Kneeling`, `Death01`, `Hit_Chest`, `Interact`, `PickUp_Table`, `Crouch_Idle_Loop`, `Idle_Talking_Loop`, `Driving_Loop` | Universal Animation Library, version gratuite Standard (v3.0 du 16/6/2026), fichier `Unreal-Godot/UAL1_Standard.glb` | Quaternius, animations avec Gonzalo Furnier | CC0 1.0 | https://quaternius.com/packs/universalanimationlibrary.html et https://quaternius.itch.io/universal-animation-library |
| `quaternius/ual_humanoid.glb` : clips `TreeChopping_Loop`, `Farm_Harvest`, `Farm_PlantSeed`, `Farm_Watering`, `Idle_FoldArms_Loop` | Universal Animation Library 2, version gratuite Standard, fichier `Unreal-Godot/UAL2_Standard.glb` | Quaternius | CC0 1.0 | https://quaternius.com/packs/universalanimationlibrary2.html et https://quaternius.itch.io/universal-animation-library-2 |

`ual_humanoid.glb` n'est pas l'archive d'origine : `quaternius/trim.py` en extrait le mannequin et les seuls clips utilisés (2 Mo au lieu de 48 Mo pour les deux bibliothèques).
`quaternius/fetch.sh DOSSIER_NEUF` retélécharge les archives d'origine et vérifie leurs empreintes SHA-256 (relevées le 2026-12-11) ; la marche à suivre pour ajouter un clip est en tête de ce script.

Les modèles du jeu qui en dérivent sont générés par `art/build.sh` : les `art/models/<rôle>_<nation>.py` bâtis sur `art/lib/humanoid.py` (figurines), et le squelette des tenues de `art/lib/outfit.py` (section suivante) qui reprend les orientations d'os de ce mannequin.
Les clips de visée, de tir, de rechargement, de pioche, de charge, de soin, de pancarte et de geste sont composés par nos scripts (`art/lib/anim.py`) par-dessus ces clips CC0.

## Quaternius, tenues des personnages (`quaternius/umm_men.glb`)

Licence vérifiée le 2026-12-12 : page officielle du pack (mention « CC0 »), et fichier `License.txt` de l'archive (« CC0 1.0 Universal », SHA-256 `e8dbf915a2b82229913e301a0787696611241bdefec4832bc084f54161db1efe`).

| Fichier du dépôt | Pack | Auteur | Licence | Source |
| --- | --- | --- | --- | --- |
| `quaternius/umm_men.glb` : mailles `Worker_Body`, `Worker_Legs`, `Worker_Feet`, `Worker_Head` (tenue `Worker.gltf`, SHA-256 `e49f8ec0f8a7de72dd26b1c01e6413c9a87a9116eeee21f9364ccd36bc286335`) et `Swat_Body`, `Swat_Legs`, `Swat_Feet` (tenue `Swat.gltf`, SHA-256 `622b3f36fcac90539ef8f7121ec1f11b5e1ae603a085019b3fa96eba20dddfd3`), sur leur squelette commun de 62 os | Ultimate Modular Men, version gratuite, dossier `Individual Characters/glTF` | Quaternius | CC0 1.0 | https://quaternius.com/packs/ultimatemodularcharacters.html (lien de téléchargement de la page : dossier Google Drive `1USAAquX2JJWuA2m6zol0KUkFe3UkZ8zX`) |

`umm_men.glb` n'est pas l'archive d'origine : `quaternius/umm_trim.py` garde les seules mailles listées, sans les clips du pack, soude les sommets et limite les poids à quatre os (289 Ko).
Le pack se télécharge depuis un dossier Google Drive, sans script de retéléchargement : vérifier les deux empreintes ci-dessus avant de relancer `umm_trim.py`.

## Mesh2Motion, clips d'animation (`mesh2motion/m2m_human.glb`)

Licence vérifiée le 2026-12-12 dans le dépôt officiel, au commit épinglé : `LICENSE-CC0.MD` (première ligne « All 3d models, blend files, rigs, animations », puis « CC0 1.0 Universal ») et `README.md` (« The art assets (3d models, rigs, animations) are all licensed under CC0 »).
Le même dépôt propose des variantes de modèles sous d'autres licences (CC-BY, CC-BY-SA, `src/lib/VariationLicenseInfo.ts`) : nous ne prenons aucune maille, seulement le squelette humain et ses clips, tous CC0.
Le code de Mesh2Motion est sous licence MIT ; nous n'en reprenons aucun.

| Fichier du dépôt | Source | Auteur | Licence | Origine |
| --- | --- | --- | --- | --- |
| `mesh2motion/m2m_human.glb` : squelette humain (`rest-pose.glb`) et clips `Idle_A`, `Walk`, `Jog`, `Chop_Tree`, `Mining`, `Hammering`, `Farm_Harvest`, `Rifle_Idle`, `Rifle_Fire`, `Rifle_Reload`, `Rifle_Walk`, `Rifle_Run`, `Death_A` | `static/assets/human/animations/*.glb` du dépôt `Mesh2Motion/mesh2motion-app`, commit `342da14956893dab0d2a4687588c2ce09f423e01` | Projet Mesh2Motion (organisation GitHub `Mesh2Motion`) et ses contributeurs | CC0 1.0 | https://github.com/Mesh2Motion/mesh2motion-app |

`m2m_human.glb` n'est pas la source d'origine : `mesh2motion/trim.py` réunit ces clips sur un seul squelette, sans les os des doigts et des orteils, et ne garde que les rotations et la translation du bassin (232 Ko).
`mesh2motion/fetch.sh DOSSIER_NEUF` retélécharge les fichiers d'origine et `LICENSE-CC0.MD` au commit épinglé et vérifie leurs empreintes SHA-256 (relevées le 2026-12-12).

Les modèles du jeu qui en dérivent (`art/models/worker_usa.py`, `art/models/infantry_usa.py`) sont générés par `art/build.sh` sur `art/lib/outfit.py` : les tenues UMM sur notre squelette, les clips reciblés depuis la UAL et Mesh2Motion.
Aucun autre pack n'est utilisé.

Pour ajouter une ressource tierce : vérifier la licence sur la page officielle et dans l'archive, ranger la source dans un sous-dossier d'ici, l'ajouter à ce tableau avec l'URL et la date de vérification.
