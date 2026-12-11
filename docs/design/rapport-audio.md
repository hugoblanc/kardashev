# Rapport audio : bruitages, musique, réglages de volume

> Mise à jour de décembre 2026 : les bruitages synthétisés (`sfx.py`) et les sons CC0 décrits plus bas ont été remplacés par des effets, ambiances et voix générés avec ElevenLabs.
> Le script est `tools/gen-sfx.py`, la provenance de chaque fichier est dans `game/assets/audio/PROVENANCE.md`.
> Depuis la seconde passe du son (11/12), la musique est elle aussi générée par ElevenLabs (une piste calme et une tendue par âge, `MusicPlayer`) : `art/audio/build.sh`, `music.py` et `dsp.py` sont supprimés.
> Ce rapport reste juste pour les bus et `check_levels.py` ; sa partie musique décrit la version synthétique retirée.

Le jeu n'avait aucun son.
Il a maintenant des bruitages pour l'interface, les ordres, la construction, la récolte, le combat et les alertes, une musique de menu, trois pistes de partie qui montent en tension pendant les combats, et des jingles de victoire et de défaite.
Décision d'Hugo appliquée : synthèse par code et sons CC0 téléchargés, licence notée, aucun service payant ni compte.

## Pipeline

Il fonctionne comme celui des modèles 3D (`art/build.sh`) : des scripts commités génèrent des fichiers commités.

- `art/audio/build.sh [nom...]` régénère les sons et musiques synthétisés, puis vérifie les niveaux de tous les fichiers audio.
- `art/audio/dsp.py` : petite boîte à outils numpy (oscillateurs sans repliement, enveloppes, filtres dans le domaine fréquentiel, réverbération par convolution).
- `art/audio/sfx.py` : un générateur par bruitage, 23 sons et 46 fichiers avec leurs variantes.
- `art/audio/music.py` : la musique, rendue « en cercle » : les notes et la réverbération qui dépassent la fin de la boucle reviennent au début, donc la boucle n'a aucun raccord.
- `art/audio/check_levels.py` : décode chaque `.ogg` comme le jeu le lira et échoue sur saturation, crête vraie (suréchantillonnée 4 fois) au-dessus de -0,5 dBFS, fichier muet, composante continue, raccord de boucle audible, pistes d'une même musique de longueurs différentes, ou somme calme + tension qui sature.
- Tout est déterministe (générateurs aléatoires à graine fixe) : relancer le script redonne les mêmes échantillons.
- L'encodeur Vorbis peut dépasser la crête sur les transitoires : `build.py` décode chaque fichier écrit et le réencode plus bas si sa crête vraie dépasse -1 dBFS.
- Prérequis : `numpy` (déjà installé) et `soundfile`, installé avec `python3 -m pip install --user --break-system-packages soundfile`.
  Le `--break-system-packages` est nécessaire parce que le Python de Homebrew refuse `pip --user` sans lui (PEP 668) ; il n'installe que dans `~/Library/Python`, pas dans le Python système.
  `soundfile` est nécessaire parce que le ffmpeg installé n'a que l'encodeur Vorbis expérimental de ffmpeg, de moins bonne qualité, et que Godot ne lit pas l'Opus.
- Les fichiers sont lus à l'exécution par `AudioStreamOggVorbis.LoadFromFile`, comme les `.glb` des modèles : pas d'étape d'import Godot à garder synchronisée.
  Les `.ogg` sont ajoutés au filtre d'export (`export_presets.cfg`, `assets/audio/*.ogg`) comme les `.glb` ; à vérifier sur un vrai export.

Poids : musique 6,6 Mo (9 fichiers), bruitages synthétisés 0,75 Mo, sons CC0 0,55 Mo.

## Sons CC0

Trois packs de Kenney (Interface Sounds, Impact Sounds, Sci-Fi Sounds), CC0 1.0.
La licence a été vérifiée sur la page de chaque pack et dans le `License.txt` de chaque archive.
Chaque fichier a été vérifié comme Ogg Vorbis par ffprobe, puis copié sans modification.
Le détail (fichiers, pack, auteur, licence, URL, usage) est dans `game/assets/audio/cc0/CREDITS.md`.
Deux clics du pack ont été écartés parce que `check_levels.py` y mesurait une crête vraie au-dessus de 0 dBFS.

## Ce qu'on entend

| Moment | Son | Où |
| --- | --- | --- |
| Clic sur n'importe quel bouton (menu, HUD, écran de fin, futur écran Réglages) | clic CC0 | partout |
| Ordre donné (déplacer, attaquer, patrouiller, récolter) | accusé propre au type de l'unité la plus lourde du groupe : marimba (ouvrier), radio (fantassin), vérin hydraulique (blindé), trille numérique (drone), culasse (artillerie) | partout |
| Chantier posé, bâtiment terminé, unité formée, recherche terminée | coups sourds et bip, arpège de cloche, carillon de deux notes, scintillement | partout, nos événements seulement |
| Récolte | hache sur le bois, pioche sur le minerai (CC0), binette sur la ferme | sur la carte |
| Tirs | fusil, canon de blindé, obusier, éclair de drone, coup de poing d'ouvrier, laser des bâtiments | sur la carte |
| Impacts | ricochets de balles, obus | sur la carte |
| Morts | chute (fantassin, ouvrier), explosion de véhicule (CC0), effondrement de bâtiment | sur la carte |
| Alertes | sirène (attaque, au plus une fois par 20 s comme le message du HUD), buzz (ressources ou population), harpe (génie prêt ou arrivé), cloche grave (projet planétaire adverse), accord de cuivres (notre projet), tierce descendante (émeutes, grève, inondation, palier climatique) | partout |
| Fin de partie | jingle de victoire ou de défaite, la musique s'efface (rien en cas de match nul) | partout |

### Brouillard de guerre

Un son sur la carte ne joue que si ce qui le produit est à nous, à un allié, ou si sa position réelle est en vue maintenant (`FogOfWar.InSight`, la règle de l'image pour l'état vivant).
La position dessinée ne compte pas : une unité ennemie sortie de notre vue reste dessinée là où on l'a vue en dernier, et ses tirs ou sa récolte ne doivent pas s'entendre.
Un bâtiment ennemi mémorisé mais hors de vue reste muet, contrairement à son image qui reste affichée.
Un tireur caché dans le brouillard ne s'entend pas ; seul l'impact sur notre unité visible s'entend.
Les accusés, les alertes et la musique ne parlent que de ce que le joueur sait déjà (ses ordres, ses unités attaquées, les annonces de la simulation à tous les joueurs).

### Spatialisation

Les sons de la carte sont des `AudioStreamPlayer3D` à atténuation en inverse de la distance, coupés au-delà d'une portée par son (30 tuiles pour la récolte, 70 pour l'artillerie).
L'oreille (`AudioListener3D`) est au-dessus du point que regarde la caméra, tournée comme elle, et monte quand on dézoome : un combat à l'écran s'entend, un combat loin de la caméra s'éteint, la gauche de l'écran sort à gauche.
La récolte ne se fait entendre qu'à moins de 30 tuiles du centre de l'écran, et seulement quand la charge d'un ouvrier a réellement augmenté, avec un délai aléatoire de 0,9 à 1,5 s par ouvrier pour qu'une équipe ne frappe jamais à l'unisson.

### Contre la cacophonie

- Chaque son a un nombre maximal de voix simultanées (4 fusils, 3 canons, 2 effondrements, 1 accusé) et un intervalle minimal entre deux départs, pour que des coups identiques ne s'empilent jamais en phase.
- Chaque départ varie légèrement en hauteur (jusqu'à 10 % selon le son) et en volume (±0,75 dB), et tire une variante au hasard (2 à 5 par son).
- Un limiteur dur (`AudioEffectHardLimiter`, plafond -0,5 dB) sur Master est le filet de sécurité du pire empilement.

## Musique

Ambient électronique sobre : nappes de dents de scie désaccordées et filtrées, basse douce, arpèges feutrés, cloches FM rares, réverbération longue, tonalités mineures avec septièmes majeures.

- `menu` : la mineur, 66 BPM, 58 s, sans rythme.
- `match_aube` (ré mineur, 78 BPM, 74 s), `match_reseau` (mi mineur, 86 BPM, 67 s), `match_horizon` (fa dièse mineur, 72 BPM, 67 s).
- Chaque piste de partie a deux pistes de même longueur, jouées ensemble sur deux lecteurs lancés à la même image, donc calées à l'échantillon : « calme » toujours, « tension » (ostinato de basse, grosse caisse, charleston, quinte grave) dosée selon l'intensité du combat.
- Intensité : coups échangés par nos unités dans les 6 dernières secondes de jeu, pleine à 14 coups ; elle monte en une seconde et redescend en huit.
- Une partie commence sur une piste choisie par la graine, chaque piste joue deux boucles puis passe à la suivante en fondu de 4 s.
- Victoire et défaite : un jingle de 13 à 15 s, la musique s'efface dessous.

## API pour l'écran Réglages

```csharp
using Kardashev.Client.Audio;

float v = AudioSettings.GetVolume(AudioBus.Music);   // valeur linéaire 0..1 pour placer le curseur
AudioSettings.SetVolume(AudioBus.Music, 0.5f);         // appliquée et enregistrée tout de suite
AudioSettings.VolumeChanged += (bus, value) => { };     // facultatif
```

- Trois bus : `AudioBus.Master`, `AudioBus.Music`, `AudioBus.Effects` ; Musique et Effets passent par Master.
- `SetVolume` borne la valeur entre 0 et 1, 0 coupe le bus ; le gain appliqué est le carré de la valeur pour qu'un curseur paraisse régulier.
- Les volumes sont enregistrés dans `user://audio.cfg` et relus au lancement.
- Valeurs par défaut : Master 0,8, Musique 0,55, Effets 0,85.
- L'écran n'a rien d'autre à faire : `AudioManager` est créé par `Main` avant le menu.

## Code client

- `game/scripts/Audio/AudioSettings.cs` : bus, limiteur, volumes.
- `game/scripts/Audio/AudioCatalog.cs` : la table des 31 sons (fichiers, bus, volume relatif, voix max, intervalle, variation, portée), et le chargement des variantes `<préfixe>_<n>.ogg`.
- `game/scripts/Audio/AudioManager.cs` : les lecteurs (12 sans position, 32 positionnés), les limites, le clic de chaque bouton (signal `NodeAdded` de l'arbre), la mesure des crêtes par bus.
- `game/scripts/Audio/MusicPlayer.cs` : menu, rotation des pistes, tension, jingles.
- `game/scripts/Audio/MatchAudio.cs` : une partie, des `SimEvent`, des ordres et de la récolte vers les sons, avec la règle du brouillard ; place l'oreille.
- Ajouts localisés dans le code partagé : `Main.cs` (création de l'`AudioManager`, musique du menu), `MatchScene.cs` (création de `MatchAudio`, transmission des événements avant que la vue ne retire les morts), `MatchDriver.cs` (événement `Submitted` sur les ordres du joueur local ; les bots passent par le canal et ne le déclenchent pas), `SelfTest.cs` (une ligne qui appelle `SelfTest.Audio.cs`).
- Rien dans `src/Sim` : le son est purement côté client et ne touche pas au déterminisme.

## Vérifications

- `dotnet build Kardashev.slnx` sans avertissement ; `dotnet test Kardashev.slnx` vert (Sim 94 + 1 ignoré, Net 28).
- `--selftest` vert en 1600x900 (104/104), en `--resolution 1280x720` (106/106) et sans carte son, `--audio-driver Dummy` (106/106 ; le nombre de vérifications varie d'un tour à l'autre selon la partie).
- Le selftest vérifie le son en fin de partie : bus et limiteur, chaque son et chaque musique se chargent, `SetVolume` règle et coupe le bus, la partie s'est entendue (clics, accusés, chantier, bâtiment terminé, unité formée, recherche, récolte, génie, projets planétaires des deux camps), jingle de victoire, explosion cachée muette et la nôtre audible, tir d'une unité adverse cachée muet, au plus 4 fusils simultanés sous une rafale, et la sortie Master sous 0 dBFS pendant un barrage (mesuré : -5,4 à -7,4 dBFS, Effets avant limiteur -0,6 à -3,5 dBFS).
  Avec le pilote Dummy, Godot mixe quand même : les crêtes y sont mesurées aussi.
- `art/audio/check_levels.py` : 87 fichiers, aucune saturation, crêtes vraies sous -0,5 dBFS (sous 0 pour les CC0), boucles sans raccord, pistes calme et tension de même longueur, musique autour de -19 à -22 dBFS RMS.
- Spectrogrammes regardés pour les musiques et plusieurs bruitages : ils ont permis de trouver et corriger des notes coupées net (clics) et un bruit de fond trop fort dans la musique.
- L'avertissement « 1 ObjectDB instance was leaked at exit » existe déjà avant ce travail (vérifié sur le commit précédent) : c'est un `Node3D`, pas un objet audio.

## Ce qui n'a pas pu être écouté

Rien n'a été écouté : un agent n'a pas d'oreilles.
Les niveaux, la saturation, les raccords et la structure fréquentielle sont vérifiés par mesure ; le goût, non.
À écouter en priorité :

- La musique : est-elle assez « futuriste et mélancolique », la tension monte-t-elle de façon naturelle, le volume par défaut de 0,55 est-il juste face aux bruitages ?
- Les accusés de réception : le caractère de chaque type d'unité se reconnaît-il, sont-ils agaçants à la vingtième fois ?
- Les tirs de fusil et de canon synthétisés : crédibles ou « jouet » ? Ce sont les premiers candidats à remplacer par des sons CC0 si besoin.
- L'équilibre des volumes relatifs dans `AudioCatalog.cs` (colonne `db`) : réglé à la mesure, pas à l'oreille.
- La spatialisation : la distance où un combat hors écran disparaît (portée et `UnitSize` de 9 dans `AudioManager.cs`).

## Reste à faire

- Écran Réglages avec trois curseurs : un autre agent, sur l'API ci-dessus.
- Vérifier le son dans un vrai export (filtre ajouté, jamais exporté).
- Si Hugo veut des voix parlées pour les accusés (« À vos ordres »), il faudrait des enregistrements ou une synthèse vocale libre : pas fait.
- Les âges suivants (planétaire, stellaire) appelleront d'autres pistes et d'autres armes : ajouter un générateur dans `music.py` ou `sfx.py` et une ligne dans `AudioCatalog.cs`.

## Revue adverse

Rapport : `_sessions/2026-12-07-rts-futuriste-mvp/revue-audio.md`.

Corrigé :

- Bloquant : le son trahissait une unité ennemie cachée (tirs, mort, récolte), parce que l'audibilité se jugeait sur la position dessinée, figée au dernier endroit vu.
  `MatchAudio.CanHear` suit maintenant la position réelle (`Fog.InSight`), et le selftest vérifie qu'un tir d'unité cachée reste muet.
- Jeu exporté muet : les `.ogg` sont ajoutés au filtre d'export.
- `ui_back` n'était jamais joué : supprimé avec ses deux fichiers CC0.
- Un son refusé faute de lecteur libre bloquait quand même son intervalle minimal : l'intervalle part maintenant du vrai départ.
- La variation de volume était divisée par deux sans le dire : valeur directe (±0,75 dB).
- `build.sh` lançait la vérification deux fois ; `build.py` laissait d'anciennes variantes si leur nombre baissait.

Écarté :

- Remplacer les deux lecteurs calme et tension par `AudioStreamSynchronized` : deux lecteurs lancés à la même image démarrent au même bloc de mixage et lisent des fichiers de même longueur à la même fréquence, ils ne dérivent pas ; le réglage en direct du volume d'une sous-piste d'`AudioStreamSynchronized` n'est pas documenté. À réécouter tout de même.
- Priorité entre sons quand les 32 lecteurs sont pris : la limite par son rend le cas rare ; à reprendre si une explosion manque à l'oreille.
- Reconstruire réécrit des `.ogg` au son identique au bit près mais aux octets différents : ne relancer que les sons modifiés (`art/audio/build.sh <nom>`), ou restaurer les fichiers inchangés avant de commiter.
- Versions de `numpy` et `soundfile` non épinglées : pas de fichier de dépendances pour un script d'artiste, versions notées ici (numpy 2.5.3, soundfile 0.14.0, libsndfile 1.2.2).
- Hors périmètre, à signaler : la musique de menu n'est relancée que par `Main.ShowMenu` (à garder si l'agent du menu multijoueur ajoute un autre chemin vers le menu) ; à l'image, un bâtiment ennemi mémorisé disparaît quand il est détruit hors de vue.
