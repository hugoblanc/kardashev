# Rapport : lot 5a de l'âge 2 (le client voit plusieurs cartes)

Rapport du 8 décembre 2026, branche de l'agent, sur `main` au commit `e7179fe` (lots 0, 1 et 2 de l'âge 2 fusionnés).
Le plan suivi est `plan-technique-age2.md`, section 7 et lot 5a de la section 12.
Rien n'a été touché dans `src/Sim` ni dans `src/Bots`.

## En bref

- Le client crée une vue par théâtre (carte) au début de la partie, en affiche une seule et bascule de l'une à l'autre par la touche F6 ou par un bouton « Changer de carte (F6) », tous deux provisoires jusqu'aux onglets du lot 5b.
- Tout ce que le joueur voit, sélectionne ou ordonne passe par la carte affichée : rendu, brouillard, picking, sélection, groupes, mini-carte, sons de position, alertes.
- Chaque carte garde sa caméra (taille, zoom, plan lointain, dernière position) et sa sélection, retrouvées au retour.
- La bascule joue le raccord de la maquette : l'image figée de la carte quittée grossit ou rétrécit en s'effaçant en 1,1 s sous le HUD, pendant que la caméra de la nouvelle carte se pose en 1,5 s.
- `SpaceBoard` dessine une carte spatiale (plateau sombre quadrillé, ciel étoilé, globe et lunes trouvés sur la carte) ; `--theatre orbit` ouvre la partie dessus.
- Une partie d'âge 1 n'a qu'une carte : ni bouton ni bascule, et ses captures sont identiques à celles de `main` (mesure plus bas).

## Ce qui a été fait

### Une vue par théâtre

- `TheatreViews` (`game/scripts/Render/TheatreViews.cs`, nouveau) tient une `WorldView` par théâtre, toutes créées au départ, une seule visible ; `MatchScene.World` désigne la vue affichée, `MatchScene.Views` l'ensemble.
- `WorldView` dessine un seul théâtre (`Theatre`) : elle ne crée de modèle que pour les entités de sa carte, et choisit `TerrainBuilder` ou `SpaceBoard` pour le sol.
- Une vue cachée ne met plus ses modèles à jour à chaque image : elle se resynchronise à 2 Hz (mémoire des bâtiments ennemis vus, ruines), ne joue aucun effet de mort, et rattrape tout d'un coup quand elle redevient visible (`Resync`).
- Son brouillard (`FogOfWar`, un par théâtre) est recalculé à 2 Hz tant qu'elle est cachée, sans envoi de texture, puis remis à l'état exact au retour, sans fondu depuis l'ancien état.

### Le brouillard, le picking et la mini-carte suivent la carte affichée

- `FogOfWar.CanSee` et `InSight` répondent toujours non pour une entité d'une autre carte, même posée sur une case visible : c'est le filtre unique qui protège la sélection, l'audio, le directeur de caméra et les barres de vie.
- Le picking (`PlayerInput.EntityAt`, sélection au cadre, double-clic) passe par les modèles de la vue affichée : il ne peut trouver que des entités de cette carte.
- La mini-carte dessine le terrain de la carte affichée (image de terrain ou image spatiale, calculée une fois par carte), son brouillard, ses entités, et seulement les alertes posées sur cette carte.
- Le brouillard du sol se pose maintenant sur le plan y = 0 là où rien d'opaque n'est dessiné : le plateau spatial est translucide sur les étoiles et n'écrit pas de profondeur, et sans cela tout le plateau restait noir.
  Sur la Terre, ces pixels sont hors de la carte et restent noirs comme avant.

### Sélection et ordres limités à la carte affichée

- `PlayerInput` garde une sélection par carte : en partant, la sélection est rangée et les modes (construction, attaque-déplacement) s'arrêtent ; au retour, elle revient sans les morts.
- La sélection est purgée à chaque image de toute entité d'une autre carte, et les ordres ne prennent que les unités de la carte affichée (`OwnUnitIds`, `BuilderIds`) : un ordre ne peut pas mélanger deux cartes.
- Un groupe de contrôle peut couvrir deux cartes ; son rappel ne sélectionne que ses membres de la carte affichée (« Groupe N : sur une autre carte » s'il n'y en a aucun).
- Inactifs, « tous les militaires », Centre de gouvernement, cycle des bâtiments de production, Ctrl + clic : tous comptent sur la carte affichée.
- Le chantier se valide sur la carte affichée (`CanPlaceBuilding(Theatre, ...)`).
- La dernière alerte (touche Origine) n'est rappelée que sur la carte où elle a eu lieu ; une attaque sur une carte cachée donne un message « Nous sommes attaqués sur la carte « X » ! F6 : changer de carte », sans ping sur la mini-carte de la carte affichée.

### Caméra par théâtre et raccord

- `RtsCamera.SaveView` et `RestoreView` rangent tout ce qui dépend de la carte (`ViewState`).
- Terre et carte de test : les réglages de l'âge 1 (zoom 11 à 52, plan lointain 400), et le cadrage de départ exact d'une partie d'âge 1.
- Carte spatiale : zoom de 14 à 0,75 fois la taille de la carte (52 à 170), plan lointain 2 000, compensation du HUD de la maquette.
- Le raccord reprend `BoardProto.Cut` : le HUD est masqué une image pour prendre la photo de la carte quittée sans lui, puis la photo grossit (vers une carte d'un âge plus ancien) ou rétrécit (vers un âge plus récent) en s'effaçant.
- Le ciel change avec la carte : celui du jeu sur Terre, celui de la maquette (`SpaceKit.SpaceEnvironment`) sur un plateau spatial.

### SpaceBoard

- `game/scripts/Render/SpaceBoard.cs` (nouveau) : plateau translucide quadrillé tous les 10 cases, bordure lumineuse, ciel étoilé.
- Les corps célestes ne sont pas écrits en dur : `SpaceBoard.Bodies` cherche les plaques de terrain infranchissable qui ne touchent pas le bord, la plus grande devient la Terre de la maquette (`Earth`, nuages, atmosphère) avec trois anneaux d'orbite, les autres des lunes (`BoardKit.Planet`).
  Le globe est enfoncé dans le plateau de façon que sa coupe au niveau du plateau recouvre exactement les cases bloquées.
- Le plan (section 6) prévoit que le lot 3 marque le globe et la Lune en cases infranchissables ; si le générateur du lot 3 les représente autrement, seule `Bodies` est à adapter.
- Il réutilise `Earth`, `SpaceKit` et `BoardKit` de `game/prototypes/space/` sans les déplacer.

### Lancer une partie sur plusieurs cartes

- `--theatre ground|orbit|test` (nouveau, `Main.cs`) choisit la carte affichée au départ et lance la partie.
- `--theatre test` : bac à sable de la simulation (`CreateSandbox` et `SandboxAddTheatre`) avec une Terre de 64 cases et une carte de test de 96 x 80 cases, dessinée en terrain, un Centre de gouvernement et des unités de chaque côté.
- `--theatre orbit` : si le contenu a un théâtre `orbit` (lot 3), une vraie partie avec `MaxAge` relevé à l'âge de l'orbite ; sinon, le même bac à sable avec une carte de test de 160 x 140 cases dessinée en espace, et un avertissement dans la console.
- Une partie en bac à sable n'est pas sauvegardable (F5 répond « Sauvegarde impossible dans une partie de test des cartes ») : ses entités apparaissent hors des ordres, un replay ne pourrait pas la refaire.

## Tests dans le vrai client (`SelfTest.Theatres.cs`)

Ils tournent à la fin de `--selftest`, et seuls avec `--selftest F.png --theatre test`.

- Partie d'âge 1 : une seule carte, pas de bouton, F6 ne fait rien.
- Carte de test : la vue ne dessine que ses entités ; un ennemi de la Terre posé sur une case vue de la carte de test n'y apparaît pas ; les ennemis hors de vue restent cachés ; mise en page du HUD avec le bouton.
- Sélection au cadre de la flotte de la carte de test, clic droit : la flotte part, les troupes de la Terre ne bougent pas.
- F6 : la Terre est affichée, caméra à la taille de sa carte, sélection vide ; l'ennemi hors de vue reste caché ; Ctrl + virgule ne prend que les militaires de la Terre.
- Une sélection qui contiendrait des unités des deux cartes est purgée de l'autre carte ; clic droit : les troupes partent, la flotte garde son ordre.
- Bouton : retour sur la carte de test, même sélection, même position de caméra, modèles recalés sur la simulation.
- Tous les ordres envoyés pendant le test nomment des entités (unités et cible) d'une seule carte.
- `--theatre orbit` : plateau spatial, ciel de l'espace, plan lointain de l'espace ; mise en page ; clic droit sur la flotte ; F6 rend à la Terre son ciel et sa caméra.
- Captures : `carte-test`, `carte-terre`, `carte-orbite`, `carte-orbite-ordre`, dans les deux résolutions, prises après le raccord.

## Vérifications

- `dotnet build Kardashev.slnx` : 0 avertissement, 0 erreur.
- `dotnet test Kardashev.slnx` : 211 tests de simulation verts (1 ignoré, déjà ignoré sur `main`), 39 tests réseau verts.
- `--selftest` : 151/151 en 1600 x 900 et 151/151 en 1280 x 720 (127 et 125 sur `main`, l'écart vient des tests de ce lot).
- `--endcheck`, `--teamcheck`, `--workercheck` : OK.
- Captures regardées : les quatre captures des cartes dans les deux résolutions, et l'écran de fin.
- Âge 1 inchangé : les captures du selftest de `main` et de cette branche diffèrent de 0,01 à 3,6 % des pixels, autant que deux passages de cette branche entre eux (0,04 à 3,6 %) ; les plus forts écarts (`chantiers`, `placement`, `grille`) sont des ouvriers et des chantiers animés, à la même place.
  Le bouton de carte n'apparaît pas.

## Lecteurs de `Simulation.Entities` côté client

| Fichier | Traitement |
| --- | --- |
| `WorldView` (`Sync`, `FindScreens`) | Filtré sur son théâtre |
| `FogOfWar.Recompute`, `CanSee`, `InSight` | Filtré sur son théâtre |
| `PlayerInput` (picking, cadre, double-clic, inactifs, groupes, cycles) | Carte affichée, par les modèles de la vue ou par `OnShownMap` |
| `Minimap`, `WorldOverlay` | Par les modèles et le brouillard de la vue affichée |
| `MatchAudio` (récolte, sons de position) | Par le brouillard et les modèles de la vue affichée |
| `MatchScene` (directeur de caméra, cadrage de départ) | Carte affichée |
| `Hud.Systems` (ouvrier pour l'étape suivante, alerte du Projet adverse) | Carte affichée |
| `ClimateGauge`, `SystemsInfo`, `ResourceTips`, `MatchStats` | Non filtrés, voulu : émissions, recherches, récolteurs et statistiques sont nationaux (plan, section 3.6) |
| `MatchDriver.SnapshotPositions` | Non filtré, voulu : l'interpolation sert aussi les vues cachées quand elles reviennent |
| `SelfTest`, `TeamCheck`, `WorkerCheck`, `EndScreenCheck` | Parties d'une seule carte, la Terre |

## Revue adverse

Rapport complet : `_sessions/2026-12-07-rts-futuriste-mvp/revue-age2-lot5a.md` (aucun bloquant, trois importants, dix-neuf mineurs).

| Constat | Suite |
| --- | --- |
| Le guide de progression sélectionnait et centrait un bâtiment d'une autre carte | Corrigé : `PlayerInput.Select` n'accepte que la carte affichée, pour tous les appelants, et le guide ne centre plus hors de la carte |
| Le test « aucun ordre ne mélange deux cartes » passait sans le filtre des ordres | Corrigé : l'ordre est donné dans la même image qu'une sélection forcée qui contient la flotte, seul le filtre des ordres la protège |
| Le jeu dépend de classes de la maquette (`game/prototypes/space`) | Écarté pour ce lot : les déplacer touche la maquette, que d'autres agents utilisent ; à faire quand le lot 9 refera les modèles spatiaux |
| F6 actif sur l'écran de fin | Corrigé : pas de bascule une fois la partie finie |
| Événement `TheatreViews.Changed` sans abonné, commentaire vers `MatchScene.TheatreOption` qui n'existe pas | Corrigés |
| Pas de son d'alerte pour une attaque sur une carte cachée, pas de ping du Projet adverse hors de la carte, alerte d'une carte cachée non testée | Laissés au lot 5b, qui refait les alertes avec les onglets |
| Zoom bloqué 1,5 s pendant la pose de la caméra, `LastUpdateMs` gonflé par les vues cachées, coût du brouillard de mini-carte sur une grande orbite | Laissés : sans effet sur l'âge 1, à mesurer sur la vraie orbite du lot 3 |
| Bot adverse actif dans le bac à sable, tailles de carte en dur dans le test, `StartView` qui recopie les réglages par défaut de la caméra | Laissés : outil de test, pas de jeu réel |

## Ce qui reste

- Tester contre la carte orbitale du lot 3 quand elle sera fusionnée : `--theatre orbit` passera alors sur la vraie carte, et le globe de `SpaceBoard` sera vu pour la première fois sur une vraie carte (le bac à sable n'a pas de terrain bloqué au milieu).
- Lot 5b : onglets, alertes cliquables d'une carte cachée, barre du haut par carte, écran de fin par carte ; le bouton et la touche F6 de ce lot sont à retirer alors.
- Les modèles des unités sont ceux de l'âge 1 sur le plateau spatial tant que le lot 9 n'existe pas.
- La grille de commandes affiche tous les bâtiments, quelle que soit la carte : `BuildingDef` n'a pas encore de théâtre (lot 6).

## Décisions à remonter à Hugo

- La touche provisoire de bascule est F6 (les chiffres sont pris par les groupes, F5 et F9 par la sauvegarde) ; elle disparaîtra avec les onglets du lot 5b, sauf s'il veut la garder comme raccourci.
- Le rendu spatial du jeu réutilise directement le code de la maquette (`Earth`, `SpaceKit`, `BoardKit` dans `game/prototypes/space/`) : faut-il les déplacer dans `game/scripts/Render/` maintenant, ou attendre le lot 9 qui refera les modèles spatiaux ?
