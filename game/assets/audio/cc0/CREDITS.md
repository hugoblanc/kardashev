# Sons CC0 téléchargés

Tous les fichiers de ce dossier viennent de packs de Kenney (www.kenney.nl), sous licence Creative Commons Zero (CC0 1.0, domaine public) : https://creativecommons.org/publicdomain/zero/1.0/
La mention de l'auteur n'est pas obligatoire ; elle est faite ici par courtoisie et pour la traçabilité.
Licence vérifiée le 2026-12-07 deux fois : sur la page de chaque pack (lien « CC0 License ») et dans le fichier `License.txt` livré dans chaque archive (« License: (Creative Commons Zero, CC0) »).
Chaque fichier a été vérifié comme Ogg Vorbis 44,1 kHz (ffprobe) et copié sans modification, nom d'origine conservé.
Deux clics du pack (`click_004`, `click_005`) ont été écartés : `art/audio/check_levels.py` y mesure une crête vraie au-dessus de 0 dBFS ou une composante continue.

| Fichiers | Pack (version, date de création) | Auteur | Licence | Source |
| --- | --- | --- | --- | --- |
| `click_001` à `click_003`, `back_001`, `back_002` | Interface Sounds (1.0, 11-02-2020) | Kenney | CC0 1.0 | https://kenney.nl/assets/interface-sounds |
| `impactWood_light_000` à `_004`, `impactMining_000` à `_004`, `impactPunch_medium_000` à `_004`, `impactSoft_heavy_000` à `_004` | Impact Sounds (1.0, 19-12-2019) | Kenney | CC0 1.0 | https://kenney.nl/assets/impact-sounds |
| `explosionCrunch_000` à `_004`, `laserSmall_000` à `_004` | Sci-Fi Sounds (1.0, 11-10-2020) | Kenney | CC0 1.0 | https://kenney.nl/assets/sci-fi-sounds |

Usage dans le jeu (voir `game/scripts/Audio/AudioCatalog.cs`) :

- `click` : clic d'interface ; `back` : annulation et retour.
- `impactWood_light` : récolte du bois ; `impactMining` : récolte du minerai.
- `impactPunch_medium` : coup d'un ouvrier ; `impactSoft_heavy` : chute d'un fantassin ou d'un ouvrier.
- `explosionCrunch` : destruction d'un véhicule ou d'un drone ; `laserSmall` : tir d'un bâtiment défensif.

Pour ajouter un son CC0 : vérifier la licence sur la page et dans l'archive, le copier ici sans le renommer, l'ajouter à ce tableau, puis lancer `python3 art/audio/check_levels.py`.
