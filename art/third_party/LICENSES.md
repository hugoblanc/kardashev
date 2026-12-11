# Ressources 3D tierces

Tout ce dossier vient de ressources libres de droits, sous licence Creative Commons Zero (CC0 1.0, domaine public) : https://creativecommons.org/publicdomain/zero/1.0/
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

Les modèles du jeu qui en dérivent sont générés par `art/build.sh` : tous les `art/models/<rôle>_<nation>.py` (ouvriers et fantassins pour commencer), sur `art/lib/humanoid.py`.
Les clips de visée, de tir, de rechargement, de pioche, de charge, de soin, de pancarte et de geste sont composés par nos scripts (`art/lib/anim.py`) par-dessus ces clips CC0 : aucun autre pack n'est utilisé.

Pour ajouter une ressource tierce : vérifier la licence sur la page officielle et dans l'archive, ranger la source dans un sous-dossier d'ici, l'ajouter à ce tableau avec l'URL et la date de vérification.
