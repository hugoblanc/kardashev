# Rapport : lot 3 de l'âge 2 (la carte orbitale dans la simulation)

Rapport du 8 décembre 2026, branche de l'agent, sur `main` au commit `e7179fe` (lots 0, 1 et 2 fusionnés).
Le plan suivi est `plan-technique-age2.md`, section 12, lot 3, avec les sections 3.1, 3.8 et 6 ; le contenu vient de `design-age2-planetaire.md`, sections 0 et 3.

## En bref

- La simulation sait créer la carte orbitale de l'âge 2 : 220 x 200 cases, le globe à l'ouest, la Lune à l'est, symétrique par rapport à l'axe Terre-Lune, sans hasard.
- Le contenu gagne le Dock orbital (ancre de la carte), trois vaisseaux (Cargo, Chasseur orbital, Frégate laser) et deux gisements (régolithe lunaire, astéroïde), aux coûts provisoires en Matériaux et Crédits.
- Chaque bâtiment et chaque unité appartient à une carte : un Ouvrier ne bâtit pas de Dock sur Terre, un Cargo ne bâtit pas de Base militaire en orbite.
- Chaque joueur a en orbite une zone de départ où l'adversaire ne peut pas bâtir, et son Dock y est son « chez soi ».
- Rien n'est atteignable en partie normale : seule l'aide du bac à sable `SandboxAddOrbit` ouvre l'orbite, en attendant le Projet planétaire du lot 4.
- Une partie d'âge 1 ne change pas : les quatre parties de référence passent sans régénération, et leur réenregistrement par les bots donne des fichiers identiques à l'octet.

## La carte orbitale (`src/Sim/World/OrbitMapGenerator.cs`)

| Élément | Où (en cases) | Rôle |
| --- | --- | --- |
| Globe | Centre (70, 100), rayon 20, infranchissable | La Terre vue d'en haut |
| Lune | Centre (186, 100), rayon 8, infranchissable | Champs de régolithe autour |
| Orbites basse, moyenne, géostationnaire | Rayons 31, 43 et 56 autour du globe | Des zones, pas du terrain : constantes publiques pour le client (lot 5a) et les effets à venir |
| Docks | Un par joueur en orbite basse, au nord pour le joueur 0, en miroir au sud pour le joueur 1 | Ancre de la carte |
| Zones de départ | 22 x 18 cases autour de chaque Dock | L'adversaire ne peut pas y bâtir |
| Emplacements géostationnaires | 8, à 22,5° + 45° k sur l'anneau de 56 cases, taille 3 | Centrales solaires orbitales (lot 6a) |
| L1 | Un emplacement central de taille 4 sur l'axe (x = 150), un emplacement de chantier du Premier Pétale de chaque côté, attribué à chaque joueur | Pare-soleil et Premier Pétale (lot 6c) |
| Régolithe | 5 gisements sur la face de la Lune tournée vers chaque joueur, 6 sur la face cachée au bout de l'axe | Gisement disputé au milieu de partie |
| Astéroïdes | 3 dans chacun des quatre coins | Petits gisements |

- Le terrain se lit en termes d'espace : « herbe » veut dire vide franchissable, « roche » veut dire globe, Lune ou bord de carte.
- Les disques sont calculés en demi-cases et en entiers : la carte est exactement symétrique, ligne y contre ligne 199 - y, et ne touche pas au générateur aléatoire de la partie.
- Les emplacements sont marqués (`Theatre.Sites`, genre, case, taille, siège) mais rien ne les impose encore : c'est aux lots 6a et 6c de réserver les centrales aux emplacements géostationnaires et les merveilles à L1.
- Les chiffres (rayons, positions, quantités) sont provisoires et à régler quand des vaisseaux joueront dessus.

## Le modèle

- `TheatreDef` gagne le budget du chercheur de chemin et le rayon de recherche autour d'un but bloqué ; le contenu déclare maintenant `ground` et `orbit` (âge 2, ancre `orbital_dock`).
- La taille de l'orbite, ses zones, ses emplacements et ses gisements vivent dans le code du générateur, pas dans la `TheatreDef` comme l'imaginait le plan (section 3.1) : comme pour la carte terrestre, ils échappent donc à l'empreinte de contenu comparée par le salon.
- `Theatre` gagne ses zones de départ (`StartZones`, une par siège) et ses emplacements (`Sites`), vides sur la Terre ; tout est en lecture seule et issu du générateur, donc hors de l'empreinte d'état, comme le terrain.
- `Pathfinder` prend au constructeur son budget et le rayon de recherche autour d'un but bloqué (8 anneaux sur Terre, comme avant) ; ni l'un ni l'autre n'est modifiable après coup.
- `BuildingDef.Theatre` et `UnitDef.Theatre` nomment la carte où l'objet existe, la Terre par défaut.
- `Simulation.CanBuildAt(joueur, carte, bâtiment, x, y)` regroupe les règles d'un chantier : bâtiment de cette carte, cases libres, hors de la zone de départ d'un autre joueur ; un ordre `Build` qui y échoue est ignoré avant tout paiement.
  `CanPlaceBuilding` reste le seul test des cases libres.
- Un ordre `Train` d'une unité d'une autre carte que celle du bâtiment est ignoré.
- `Simulation.Theatres.cs` (nouveau) contient la création de l'orbite (`AddOrbitTheatre`), la pose de l'ancre d'un joueur dans sa zone (`SpawnStartAnchor`, que le lot 4 réutilisera à l'achèvement du Projet) et `TheatreIndex(clé)`.
- Le « chez soi » orbital n'a demandé aucun code : depuis le lot 1, le premier bâtiment-ancre achevé d'un joueur sur une carte est son chez-soi, et l'ancre de l'orbite est le Dock.
- Le théâtre de test du bac à sable (`SandboxAddTheatre`) prend la clé de la Terre, pour que les bâtiments et unités de l'âge 1 puissent y être bâtis et produits comme avant.
  Conséquence à garder en tête au lot 4 : l'index d'une carte dans la partie n'est pas toujours son index dans le contenu (un théâtre de test peut précéder l'orbite) ; `TheatreIndex(clé)` donne le premier.

## Le contenu (`src/Sim/Content/GameContent.Age2Orbit.cs`)

| Objet | Coût provisoire | Caractéristiques |
| --- | --- | --- |
| Dock orbital | 600 Matériaux, 400 Crédits, 90 s | 4 000 PV, 5 x 5 cases, population +10, produit les trois vaisseaux, dépôt de Matériaux |
| Cargo | 70 Matériaux, 15 s | 120 PV, récolte (20 par voyage, 2 par seconde) et construit, 4 cases/s |
| Chasseur orbital | 60 Matériaux, 60 Crédits, 18 s | 90 PV, 8 dégâts à 4 cases, +100 % contre les civils (Cargos), 6 cases/s |
| Frégate laser | 120 Matériaux, 120 Crédits, 30 s | 320 PV, 20 dégâts à 6 cases, population 2, 3 cases/s |
| Régolithe lunaire | | 800 Matériaux, 3 récolteurs au plus |
| Astéroïde | | 400 Matériaux, 2 récolteurs au plus |

- Les définitions sont ajoutées après toutes celles de l'âge 1, donc aucun index de l'âge 1 ne bouge.
- Le Dock ne produit aucun MW : le réseau électrique par carte est le lot 4, et un Dock à +20 MW aurait été pris par les bots pour une centrale (`EnergyPlanner.PowerPlant` parcourt tous les bâtiments qui produisent des MW).
- Le Dock fournit 10 places de population au plafond national : tant que la population n'est pas comptée par carte (lot 4), ouvrir l'orbite donne aussi 10 places sur Terre.
- Le Dock n'est pas un Centre de gouvernement (`IsHeadquarters` faux) : il n'hérite ni de la défaite à sa perte, ni des effets du Centre, comme le plan le demande ; l'élimination par carte est le lot 4.
- Nouvelle classe d'armure `Ship` pour les vaisseaux de guerre : en `Vehicle`, les améliorations de blindage du Complexe industriel les auraient renforcés ; le triangle de l'orbite est le lot 6b.
- Les Matériaux et les Crédits tiennent lieu de Masse orbitale et de Matériaux avancés jusqu'au lot 6a.

## Le budget du chercheur de chemin

- Sur la Terre, il reste de 8 000 cases explorées.
- Sur l'orbite, j'ai mesuré tous les couples de départ et d'arrivée d'une grille couvrant la carte (44 370 recherches) : au plus 10 742 cases explorées (d'un coin vers l'arrière de la Lune), et 424 recherches au-delà de 8 000.
- Le budget de l'orbite est de 22 000 cases, deux fois le pire cas.
- Un but posé dans le globe est d'abord ramené à la case libre la plus proche ; sur Terre, cette recherche s'arrête à 8 anneaux, ce qui ne suffit pas pour un globe de 20 cases de rayon : chaque vaisseau d'un ordre donné au centre du globe aurait exploré tout le budget (constat de la revue adverse, 14 à 22 ms par vaisseau avec un budget de toute la carte).
  L'orbite cherche donc sur 24 anneaux.
- La mesure est gardée en test ignoré (`Sweep_measures_the_worst_path_search_of_the_orbit`), à relancer à la main quand la carte change ; avec les buts dans le globe et la Lune, son pire cas reste sous les deux tiers du budget.

## Le moyen de test

- `Simulation.SandboxAddOrbit(cargos = 2)` ajoute à une partie du bac à sable la vraie carte orbitale, ses gisements, un Dock achevé par joueur dans sa zone et deux Cargos à côté, comme le lot 4 le fera à l'achèvement du Projet planétaire.
- Elle refuse une partie réelle (règle commune du bac à sable), une deuxième orbite, et plus de deux joueurs (la carte n'a que deux départs).
- Pas de point de départ `orbite` : il exige `MaxAge` 2, que `MatchSetup.Validate` refuse tant que le lot 4 n'existe pas (`MaxSupportedAge` vaut 1) ; le plan le place au lot 4.

## Tests (`src/Sim.Tests/OrbitTheatreTests.cs`, 20 cas et une mesure ignorée)

- La carte est son propre miroir : terrain, gisements, emplacements, zones et ancres.
- Le globe et la Lune coupent l'axe ; chaque emplacement et chaque départ est libre, hors des zones, sur le bon anneau ; tout le vide est d'un seul tenant (chaque gisement atteignable depuis un Dock).
- Le bac à sable pose un Dock et deux Cargos par joueur, le Dock est le chez-soi orbital, le chez-soi terrestre reste le Centre de gouvernement ; une partie réelle n'a jamais d'orbite.
- Un Cargo récolte un astéroïde et dépose au Dock, sans jamais quitter l'orbite ni entrer dans un astre.
- Une Frégate va du nord au sud du globe en le contournant.
- Cinq trajets (dont le pire cas mesuré) arrivent au but en restant sous les deux tiers du budget ; avec le budget de la Terre, le pire cas s'arrête en route.
- Un ordre vers le centre du globe ou de la Lune mène à leur bord pour moins de 8 000 cases explorées (échoue avec 8 anneaux, vérifié).
- Un bâtiment de la Terre dont le contenu listerait un vaisseau ne le produit pas, mais produit ses unités terrestres.
- Une flotte en attaque-déplacement combat la flotte ennemie qu'elle rencontre et la détruit.
- L'adversaire ne peut pas bâtir dans la zone de départ de l'autre, même en ne mordant que sur sa dernière ligne, et ne paie rien ; hors des zones, le même Cargo bâtit.
- Ni Dock sur Terre ni Base militaire en orbite ; le Dock produit une Frégate qui apparaît à côté de lui.
- Le contenu garde chaque production sur la carte de son bâtiment.
- Une partie avec l'orbite (récolte, combat, production) jouée deux fois donne la même empreinte.
- Les tests des zones et des cartes des bâtiments échouent si l'on retire leur garde-fou de `CanBuildAt` (vérifié).

## Une partie d'âge 1 ne change pas

- Les quatre parties de référence (`ReferenceReplayTests`) passent sans régénération : l'empreinte d'état d'une partie d'âge 1 ne contient rien du contenu, et l'ajout de définitions en fin de registre ne déplace aucun index.
- Les réenregistrer en faisant tourner les bots (`KARDASHEV_RECORD_REFERENCE=1`) redonne des fichiers identiques à l'octet : les bots, qui parcourent le contenu, prennent les mêmes décisions qu'avant.
- L'empreinte de contenu (`ContentFingerprint`, comparée dans le salon) change, ce qui est attendu : deux versions du jeu avec et sans ce lot ne jouent pas ensemble.

## Vérifications

- `dotnet build Kardashev.slnx` et `dotnet build game/Game.csproj` : 0 avertissement, 0 erreur ; `game/` n'est pas modifié.
- `dotnet test Kardashev.slnx` : Sim 231 réussis et 2 ignorés (celui de `main` et la mesure du budget), Net 39 réussis.
- `--selftest` : 127/127 en 1600 x 900 et en 1280 x 720 avant la revue, puis 125/125 et 127/127 après ses corrections (le nombre de contrôles du test client varie d'un lancement à l'autre, aucun échec) ; captures regardées : aucun Dock ni vaisseau dans la grille de commandes, rien de changé à l'écran.

## Revue adverse

Rapport complet : `_sessions/2026-12-07-rts-futuriste-mvp/revue-age2-lot3.md`. Aucun bloquant.

| Constat | Suite |
| --- | --- |
| Un ordre vers le centre du globe explore tout le budget pour chaque vaisseau (important) | Corrigé : 24 anneaux autour d'un but bloqué en orbite, budget ramené à 22 000, test ajouté |
| `TheatreDef.Width` et `Height` jamais lus | Corrigé : retirés |
| Zones, emplacements et gisements hors de la `TheatreDef`, donc hors de l'empreinte de contenu | Écarté : même situation que la carte terrestre ; noté ci-dessus |
| Aucun test du refus de produire une unité d'une autre carte | Corrigé : test avec un contenu volontairement faux |
| Théâtre de test à la clé de la Terre, index de partie différent de l'index de contenu | Documenté (code et rapport) pour le lot 4 |
| Le Dock ajoute 10 places au plafond national | Noté comme dette du lot 4 |
| Mesure du budget absente du dépôt et limitée aux buts libres | Corrigé : test de mesure ignoré, buts bloqués compris |

## Ce qui reste pour les lots suivants

- Lot 4 : créer l'orbite dans `Simulation.Create` quand `MaxAge` vaut 2 (`AddOrbitTheatre`), poser le Dock à l'achèvement du Projet (`SpawnStartAnchor`), réseau électrique et population par carte, élimination par carte, point de départ `orbite`.
- Lot 5a : rendu de la carte orbitale ; les constantes du générateur (centres, rayons, anneaux) et `Theatre.Sites` donnent tout ce qu'il faut dessiner ; le fantôme de placement doit utiliser `CanBuildAt` pour montrer en rouge la zone de l'adversaire.
- Lots 6a à 6c : coûts définitifs, réserver les emplacements, triangle des vaisseaux.

## Décisions à remonter à Hugo

- Aucune bloquante.
- Les coûts et tailles de ce lot sont provisoires ; ils seront à juger quand la carte sera jouable dans le client (lots 4 et 5a).
