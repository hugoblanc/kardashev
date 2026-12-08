# Rapport des finitions de l'âge 2

Les restes des lots 3 à 6c (`rapport-age2-lot*.md`, sections « Ce qui reste ») qui empêchaient l'âge 2 de satisfaire la définition de « fini » de `CLAUDE.md`.

## Ce qui est livré

### L'orbite de 2 à 8 joueurs

La carte orbitale n'avait que deux départs et deux emplacements de Pétale, et `MatchSetup.Validate` refusait l'âge 2 au-delà de deux joueurs.
`OrbitMapGenerator.Generate(teams)` choisit maintenant la carte selon le nombre de joueurs :
- à deux, la carte duel du lot 3, strictement inchangée (même terrain, mêmes nœuds, mêmes sites, mêmes zones : test `Two_players_keep_the_duel_map`) ;
- de trois à huit, un anneau (`GenerateRing`), carré de 240 cases, symétrique par rotation comme la carte terrestre à N joueurs.

L'anneau :
- le globe au centre, avec les mêmes rayons d'orbite que le duel (basse, moyenne, géostationnaire) ;
- un Dock par siège dans l'orbite basse, à 32 cases du centre, le premier au nord comme le joueur 0 du duel, les suivants régulièrement espacés ;
- les sièges sont attribués par équipe (`MapGenerator.SeatsByTeam`, la règle de la Terre) : les alliés sont voisins ;
- entre deux Docks voisins, une Lune à 100 cases du centre, avec son L1 à 75 cases : le carré du Pare-soleil sur la ligne, et le Pétale du premier des deux sièges à 10 cases sur son côté, comme le Pétale du joueur 0 à côté du L1 du duel ;
- chaque siège a quatre emplacements géostationnaires autour de son Dock, le champ de régolithe de la face visible de « sa » Lune, la moitié du champ de la face cachée (partagé avec le voisin) et deux amas d'astéroïdes ;
- les positions sont calculées en virgule fixe (`FixTrig`) et arrondies une seule fois, au placement de chaque empreinte : la rotation est exacte à une case près.

En 2v2, un des deux alliés a son Pétale entre les deux alliés, l'autre face à l'équipe adverse : chaque équipe a exactement la même situation (rotation d'un demi-tour).

Le centre de la zone dense de débris venait de constantes du contenu (`DenseDebrisX`, `DenseDebrisY`), justes pour le duel seulement : il est maintenant lu sur la carte (`TheatreLayout.Hub`, `Theatre.Hub`), et le rayon reste dans le contenu.

La limite `MaxPlayersBeyondFirstAge` disparaît de `MatchSetup`, de l'outil headless (`SeatsError`) et du menu de partie.

### Le guide « Prochaine étape » et le Pétale

Une fois l'orbite ouverte, après les cartes perdues (Module, Capsule) :
- un Pétale adverse en décompte passe avant tout : « Détruisez le Premier Pétale de … », avec le temps restant ;
- puis le nôtre : « Défendez votre Premier Pétale », ou « Premier Pétale en construction : x % » ;
- puis, sur Terre comme sur l'orbite, « Bâtissez le Premier Pétale à L1 » quand il est payable, ou « Réunissez le coût du Premier Pétale » ;
- sur l'orbite, le Pétale payable passe avant les Cargos inactifs et la flotte (constat de la revue) ;
- un clic sur l'étape montre l'orbite et envoie les Cargos inactifs de la carte sur l'emplacement de L1 (`PlayerInput.BuildPetal`), sans empreinte à viser.

### Contrôles du client

`SelfTest.Age2Finish.cs`, joué par `--selftest` après la partie d'âge 2 du lot 5b :
- départ direct « orbite » : deux cartes, onglet de l'orbite ouvert, le guide mène au Pétale ;
- F5 puis F9 sur une partie à deux cartes : la sauvegarde rejouée donne le même tick et la même empreinte, la partie reprise a ses deux vues, ses onglets et les Docks ;
- le guide sur Terre puis sur l'orbite propose le Pétale, un clic envoie les Cargos, le Pétale s'achève, le décompte s'affiche, le guide dit de le défendre ;
- la partie va jusqu'à la victoire par le Pétale, et l'écran de fin dit « Votre Premier Pétale a tenu : l'essaim de Dyson est lancé. » (frise : chantier, achèvement, victoire).

### Infobulle de l'Étoile captive

`Simulation.BuildingEnergy` compte maintenant les améliorations de production (`BuildingOutput`) d'une centrale, que `AddBuildingEnergy` appliquait seul : le calcul de la simulation est le même (même arrondi, appliqué une fois), et l'infobulle de construction comme le panneau de sélection affichent 480 MW pour une Étoile captive avec « Aimants à haute température ».

### Carré central de L1

Le carré du Pare-soleil, sans rien à bâtir encore, passe d'un or clair que la lueur du ciel spatial rendait presque opaque à un brun sombre à 10 % d'opacité.

### Robustesse du selftest sous charge

Sous forte charge, le selftest est tombé sur « KeyNotFoundException : The given key '138' » dans la partie d'âge 2.
La seule lecture non protégée d'un dictionnaire indexé par Id dans le client était celle du selftest lui-même (`SelfTest.Screen`, `_match.World.Visuals[e.Id]`), appelée sur le régolithe dès qu'il était vu, avant que sa vue n'existe forcément.
`Screen` lit maintenant la vue par `TryGetValue` et retombe sur la position au sol ; `UntilShown` attend que la vue existe et soit affichée avant le clic.
Les attentes à nombre d'images fixe de `SelfTest.Age2.cs` qui précédaient un contrôle d'alerte ou d'onglet attendent maintenant leur condition avec un délai.

## Chiffres

- `dotnet build Kardashev.slnx` et `dotnet build game/Game.csproj` : 0 avertissement.
- `dotnet test` : Net 63/63 ; Sim 365 verts, 2 ignorés, 3 rouges, tous dans `SkirmishBotTests` d'orbite (connus, confiés à l'agent des bots).
- `OrbitRingTests` (29 cas) : symétrie, sites libres et sans chevauchement, zones de départ disjointes, budget de recherche de chemin, ouverture de l'orbite, Module et Capsule, victoire par le Pétale à 3, 4 et 2v2, déterminisme d'une partie à quatre.
- Marche (chercheur de chemin) d'un Dock à son Pétale : égale à 3 % près à 4 et 8 joueurs ; à 14 % près à 3, 5, 6 et 7, à cause des huit directions de la grille (une marche à 22,5 degrés est 8 % plus longue que le long d'un axe), comme la carte terrestre au-delà de trois joueurs.
- Selftest : 228/228 en 1600x900, 228/228 en 1280x720 ; ENDCHECK OK ; TEAMCHECK OK.
- Sous forte charge (charge moyenne 10 à 12, plusieurs agents), deux passages en 1280x720 sont tombés à 217/228 : la caméra avait quitté le Centre de gouvernement entre le bouton des ouvriers inactifs et les contrôles de sélection de l'âge 1, partie que ce lot ne touche pas ; le passage suivant a fait 228/228.
  Cause non trouvée : le défilement par le bord est déjà coupé à ce moment-là ; à suivre si cela se reproduit.
- Headless : `--teams 2v2 --max-age 2 --scenario orbite --games 2 --minutes 20` se joue sans erreur (nuls à 20 minutes).

Captures regardées, copiées dans `_sessions/2026-12-07-rts-futuriste-mvp/captures/` : `finitions-orbite-2v2.png`, `finitions-orbite-3j.png`, `finitions-st1600-age2-depart-orbite.png`, `finitions-st1600-age2-petale-decompte.png`, `finitions-st1600-age2-fin-petale.png` et leurs versions 1280x720.

## Décisions prises

- À deux joueurs, la carte duel est gardée telle quelle : aucune partie 1v1 d'âge 2 ni aucun replay ne change.
- À partir de trois, une Lune par paire de voisins (« plusieurs Lunes », option du design) plutôt qu'une Lune unique, impossible à placer à égale distance de N Docks.
- Un seul emplacement de Pétale par siège, sur la Lune qui le suit dans l'anneau.
- Les champs de régolithe de la face cachée ont trois nœuds au lieu de six, puisque chaque Lune n'est partagée que par deux voisins : chaque siège garde 5 nœuds proches et l'équivalent de 3 nœuds partagés, comme au duel.
- L'inégalité de marche due à la grille n'est pas compensée : la carte terrestre a mesuré qu'une compensation au-delà de trois joueurs rendait les parties de bots moins égales.

## Revue adverse

Rapport : `_sessions/2026-12-07-rts-futuriste-mvp/revue-age2-finitions.md`, aucun constat bloquant.
- Corrigé : sur l'orbite, le guide faisait passer les Cargos inactifs et la flotte avant le Pétale ; le selftest le vérifie maintenant sur les deux cartes.
- Corrigé : `BuildPetal` vérifiait le coût de base du Pétale, le guide affichait le coût modifié ; les deux lisent `BuildingCost`.
- Corrigé : l'infobulle du guide ne parle plus de Cargos « inactifs » (sans Cargo inactif, le clic en envoie un).
- Écarté : `Theatre.Hub` vaut (0, 0) sur Terre, sans effet puisque la Terre n'a pas de zone dense.
- Écarté : la tolérance de 14 % du test de marche, qui mesure le chercheur de chemin (la revue mesurait à vol d'oiseau, 3 %).
- Écarté : le repli de `Screen` au sol, qui ne sert que si la vue manque encore après `UntilShown`.
- Reste ouvert, ci-dessous : l'anneau est plus serré que le duel.

## Ce qui reste

- L'anneau est plus serré que le duel : à 4 joueurs, 46 cases d'un Dock au Dock ennemi le plus proche (63 au duel) et 53 jusqu'à son Pétale (83) ; à 8 joueurs, 25 et 45.
  Le prix du Pétale et son décompte ont été réglés sur le duel : à mesurer en parties de bots (`--teams 2v2 --max-age 2`, `--players 3 --max-age 2`) dès que les bots d'orbite seront verts.
- Les 3 tests `SkirmishBotTests` d'orbite rouges (agent des bots).
- Le Pare-soleil n'existe pas encore : son carré est réservé, un par L1 sur l'anneau.
- Le modèle définitif du Pétale attend le go d'Hugo (lot 9).
