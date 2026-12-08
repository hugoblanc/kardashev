# Rapport : guide « Comment jouer » et briefing de lancement

Demande d'Hugo du 8 décembre 2026 : « C'est quoi le Pétale ? Il faudrait un guide, court et très visuel, qui explique les différentes parties du jeu. »
Ce rapport dit ce qui a été fait, où cela vit dans le code, comment le vérifier et ce qui reste.

## Ce que voit le joueur

### Le guide « Comment jouer »

Il s'ouvre depuis le menu principal (bouton « Comment jouer », sous « Multijoueur ») et en partie par le bouton « ? » du coin de l'horloge.
Il compte 27 pages en 7 onglets : Le but, Comment gagner, Âge 1, Qui bat qui, Âge 2, Contrôles, Lexique.
Chaque page porte un titre, un visuel de 1180 x 480 et trois lignes au plus.
On tourne les pages avec Précédent et Suivant, les flèches ou Page préc. et Page suiv. ; Échap ferme.
Tant que le guide est ouvert, aucune touche n'atteint la partie : ni raccourci, ni pause, ni caméra.

- **Comment gagner** vient en premier après le but.
  - Une page montre les quatre fins : Projet planétaire, Premier Pétale, conquête et abandon.
  - Une page est consacrée au Pétale : la première voile d'un essaim de Dyson, bâtie par les Cargos sur L1, avec son coût et 4 minutes de décompte vues de tous.
  - Une page explique la conquête : battre un pays, c'est lui prendre toutes ses cartes.
- **Qui bat qui** montre les deux triangles avec les modèles 3D de la galerie.
  - Les flèches et les pourcentages sont lus dans `UnitDef.Bonuses` : la page dit ce que fait la simulation, quel que soit l'équilibrage futur.
  - Les bonus contre ce qui n'est pas dans le triangle (bâtiments, ouvriers, Cargos) sont dans une légende sous chaque triangle.
  - La Plateforme de défense figure avec sa portée réelle (10, contre 4, 6 et 8 pour les vaisseaux).
- **Climat et Cohésion** dessine les deux jauges en zones, avec les seuils et les effets lus dans le contenu (`ClimateTiers`, `SystemRules`) : canicules, inondations, sécheresses ; émeutes, grèves, ralenti, bonus.
- **Les ressources de l'âge 2** est un schéma de flux calculé depuis le contenu : ce que chaque bâtiment d'âge 2 consomme et produit par minute, et ce que récoltent les Cargos.
- **Le lexique** compte 23 termes, chacun avec une image (un modèle 3D, un recadrage ou un schéma de flux) et une phrase.
  On y trouve Pétale, L1, Dock, Cargo, Pas de tir, Module de station, Capsule de retour, Constellation, débris, génie, cohésion, climat, vertueux ou prédateur, Calcul, Matériaux avancés, Masse orbitale, Hélium-3, Étoile captive, Nanofabrique, Datacité, bouclier d'arrivée, Plateforme de défense et indice Kardashev.

### Le briefing de lancement

« Lancer la partie » affiche d'abord le briefing ; la partie se construit derrière lui, puis attend, gelée, le clic sur « Démarrer » ou la touche Entrée.
Le bouton reste grisé tant que la partie n'est pas prête (« Chargement de la partie… »).
Il porte une ligne « Pour gagner : … » propre à la partie, calculée d'après l'âge maximal, la victoire planétaire et le départ.
Il montre aussi trois cartes tirées du guide et choisies selon le départ : orbite, militaire, spatial, fin d'âge 1 ou les autres.
La case « Ne plus afficher avant une partie » est enregistrée dans `user://settings.cfg` (clé `guide/briefing`).
« Revoir le briefing », dans le guide, le rejoue à tout moment : depuis le menu pour la partie réglée, et en partie pour la partie en cours.
Seul le lancement depuis le menu passe par le briefing.
Les lancements en ligne de commande (`--autostart`, `--selftest`, `--endcheck`, etc.) et les parties en réseau (`StartNetMatch`) ne le voient jamais.

### Les infobulles des unités

L'infobulle de production de chaque unité de combat donne maintenant « Fort contre », « Faible contre » et « Peu efficace contre », avec les pourcentages lus dans `UnitDef.Bonuses` (`game/scripts/Ui/Matchups.cs`).

## Où vit le code

| Fichier | Rôle |
| --- | --- |
| `game/scripts/Ui/Guide/GuideBook.cs` | Le contenu : chapitres, pages, lexique ; chiffres lus dans `GameContent`. |
| `game/scripts/Ui/Guide/GuideVisuals.cs` | Les visuels : images, cartes, échelle de Kardashev, jauges, flux, triangles (`MatchupGraph`), lexique ; `GuideArt` charge les PNG. |
| `game/scripts/Ui/Guide/GuidePanel.cs` | L'écran du guide. |
| `game/scripts/Ui/Guide/BriefingScreen.cs` | Le briefing, sa ligne de victoire (`WinLine`) et ses cartes (`Cards`). |
| `game/scripts/Ui/Hud.Guide.cs` | Le bouton « ? » et le guide en partie. |
| `game/scripts/Game/MatchScene.Guide.cs` | `Freeze` : partie solo et caméra gelées sous un écran. |
| `game/scripts/Main.cs` | `StartFromMenu` : briefing, construction de la partie derrière, attente. |
| `game/scripts/Ui/Matchups.cs` | Fort contre et faible contre, pour les infobulles et le guide. |
| `game/assets/guide/` | 49 images (3,7 Mo), chargées sans import comme les `.glb`, ajoutées au filtre d'export. |
| `game/tools/guide_captures.sh` | Refait toutes les captures et lance `guide_images.py`. |
| `game/tools/guide_images.py` | Recadre, annote, réduit et quantifie les captures en images du guide. |
| `game/scripts/Game/GuideShots.cs` | `--guideshots` : vues de l'orbite sans HUD pour le guide. |

## Les images

Toutes les images sont de vraies captures du jeu, prises par ses propres modes (`--selftest`, `--autoplay --screenshot`, `--guideshots`, `--gallery`), puis recadrées et annotées par `guide_images.py`.
Elles sont réduites à leur taille d'affichage et quantifiées sur 256 couleurs : 3,7 Mo au lieu de 8,6 Mo, sans perte visible sur ces rendus en aplats.
Les recadrages sont réglés sur les captures actuelles : si l'interface bouge, relancer `game/tools/guide_captures.sh` et regarder chaque image produite.

## Vérification

- `--guidecheck DOSSIER` joue le guide et le briefing depuis le menu, avec de vrais clics et de vraies touches.
  - Il feuillette et capture chaque page, en vérifiant les textes trop petits, les trois lignes au plus, l'absence de tiret long, les débordements d'écran et les images manquantes.
  - Il teste les onglets, les flèches, Échap et le briefing rejoué.
  - Il vérifie que la partie attend sous le briefing jusqu'à Entrée, que le « ? » ouvre la bonne page sur Terre puis sur l'orbite et gèle la partie, et que « Ne plus afficher » est respecté au lancement suivant.
  - Il donne 146 contrôles OK en 1600x900 et en 1280x720.
- `--selftest` gagne sept contrôles : aucun briefing dans un lancement automatisé, le « ? » qui ouvre, tourne et ferme le guide en gelant puis relançant la partie, et le texte réel des infobulles du Fantassin et de l'Ouvrier.
  - Résultat : 234 sur 234 en 1600x900 et en 1280x720.
- Les contrôles ne lisent ni n'écrivent les réglages du joueur : `GameSettings.Persist` reste faux dans les lancements de test.

## Limites connues

- Le bouclier d'arrivée (90 secondes) n'a aucun rendu dans le client : la page du lexique le décrit avec la seule image de la Capsule qui arrive.
- En partie réseau, le guide ouvert par « ? » ne met pas la partie en pause : on ne peut pas arrêter les autres joueurs.
- Les orbites géostationnaires ne sont utilisées par aucun contenu : le guide ne les décrit pas.
- Le triangle au sol de « Qui bat qui » place ses unités par leur clé (`infantry`, `drone`, `tank`, `artillery`).
  Les quatre unités d'âge 1 de l'autre agent (`sniper`, `medic`, `recon`, `antiair`) ne sont pas encore dans `main`.
  Leurs infobulles auront « fort contre » et « faible contre » sans rien changer, mais la page devra être redessinée pour elles.
  La page « L'armée » nomme aussi les unités de la Base militaire et du Complexe industriel : sa première ligne sera à compléter.
- Doublon à l'intégration : la branche de l'autre agent ajoute les mêmes lignes aux infobulles avec `game/scripts/Ui/UnitMatchups.cs`.
  Convenu avec lui : on garde `Matchups.cs`, qui sert aussi au guide, et la seconde branche fusionnée retire `UnitMatchups.cs` et son appel dans `Hud.TrainTooltip`.
  Ses deux corrections sont reprises ici : une unité déjà « Fort contre » n'est pas aussi « Faible contre », et une unité ne se cite jamais elle-même.

## Revue adverse

Un sous-agent a relu le diff contre le contenu et les règles du jeu ; son rapport est dans `_sessions/2026-12-07-rts-futuriste-mvp/revue-guide.md`.
Il a rejeté une première version pour deux phrases fausses ; tout ce qui suit est corrigé, sauf les points écartés plus bas.

### Corrigé

- Briefing d'âge 1 : « achevez le Projet planétaire et tenez 3 minutes » devient « lancez le Projet planétaire au Centre spatial et tenez 3 minutes ». La victoire tombe à l'achèvement ; les 3 minutes sont la durée du projet.
- Bouclier d'arrivée : seule l'ancre est protégée (le Dock du Module, le chantier de la Capsule), pas les trois ouvriers ; la page « Revenir sur une carte perdue » et le lexique le disent.
- Départ « spatial » ou « fin-age1 » sans victoire planétaire : le briefing montre la conquête au lieu du Projet, qui ne peut pas être lancé.
- « Ne plus afficher » se défait maintenant dans les Réglages (« Briefing avant chaque partie »).
- L'échelle du Climat part de +1,3 °C, la valeur de départ de la simulation, et non de 0 : on voit qu'une partie commence tout près du premier palier.
- Les ouvriers déposent aussi aux Fermes et aux Mines, pas seulement au Centre de gouvernement.
- Le résumé du briefing prend le siège du joueur local, pas le siège 0 (« Revoir le briefing » d'un invité en réseau).
- `guide_captures.sh` s'arrête au premier lancement en échec ou à la première ligne « ÉCHEC », au lieu d'écrire des images fausses.
- Émeutes : « plus aucune unité formée » au lieu de « plus aucune production ».
- L'infobulle de l'Ouvrier n'a plus de lignes « contre » : seules les unités de combat en ont.
- Un contrôle du selftest vérifie le texte réel de l'infobulle du Fantassin et celle de l'Ouvrier.
- Un second clic sur « Lancer la partie » pendant le briefing ne lance plus rien ; `--menu guide` n'ouvre le guide qu'au lancement.

### Écarté

- Chiffres écrits en dur (2 Cargos, 3 ouvriers, durée des débris) : exacts aujourd'hui selon la revue, laissés tels quels faute de temps ; à lire dans le contenu si ces règles bougent.
- Malus internes au triangle (le Torpilleur -50 % contre les Chasseurs) : la flèche inverse dit déjà qui gagne, et la page reste lisible.
- Cartes du briefing à capture plein écran, jugées petites : elles se lisent comme des vignettes, le texte de la carte porte l'information, et le guide complet est à un clic.
- Jauge du génie bloquée sous 30 de Cohésion : vrai, mais la page des génies est à trois lignes ; à ajouter si le génie gagne une page.
- Objets non libérés à la fermeture de Godot (4 au contrôle du guide, 13 au selftest) : pas comparé à `main`, à suivre à part.
- Images de l'astéroïde et du régolithe proches : ce sont les vrais modèles, que la direction artistique pourra distinguer.
