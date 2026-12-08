# Rapport du lot 6b de l'âge 2 : la guerre en orbite

Lot 6b de `plan-technique-age2.md` (section 12), sur le contenu de `design-age2-planetaire.md` (sections 1 et 3).
Rapport du 8 décembre 2026, branche de l'agent, sur `main` au commit `a88a9c6` (lot 6a fusionné).

## En bref

- Triangle de l'orbite : Chasseur > Torpilleur > Frégate > Chasseur, chaque vaisseau avec sa propre classe d'armure, et des bonus qui ne touchent que leur cible.
- Le Torpilleur cinétique est nouveau : il se produit au Dock et coûte du Calcul.
- La Plateforme de défense est un bâtiment orbital construit par les Cargos, qui tire à 10 cases.
- Tout vaisseau ou bâtiment orbital détruit au combat laisse un champ de débris, qui abîme les unités qui s'y trouvent et s'efface en deux à quatre minutes.
- Chaque carte a un compteur de débris de 0 à 100, affiché sous la minicarte de l'orbite ; à 100, une perte ne laisse plus rien : pas de cascade.
- Chaque Constellation montre au joueur un sixième de la carte terrestre, le plus proche de son départ d'abord.
- Une partie d'âge 1 ne change pas : les replays de référence passent sans régénération.

## Le triangle

| Vaisseau | Coût | PV | Dégâts | Portée | Vitesse | Bonus |
| --- | --- | --- | --- | --- | --- | --- |
| Chasseur orbital | 60 Masse, 60 Mat. av. | 90 | 8 toutes les 0,75 s | 4 | 6 cases/s | +100 % contre Cargos et Constellations, +100 % contre Torpilleur |
| Frégate laser | 120 Masse, 120 Mat. av. | 320 | 20 toutes les 1,25 s | 6 | 3 cases/s | +50 % contre Chasseur |
| Torpilleur cinétique | 100 Masse, 80 Mat. av., 20 Calcul | 200 | 45 toutes les 2,5 s | 8 | 2,2 cases/s | +75 % contre Frégate et bâtiments, -50 % contre Chasseur |

Les coûts sont ceux du design ; les bonus s'en écartent volontairement.
Le design dit x1,5 partout : à x1,5, un Chasseur contre un Torpilleur à coût égal se jouait à quelques PV près, d'où +100 % pour le Chasseur, +75 % pour le Torpilleur et son malus de -50 % contre le Chasseur.
`ArmorClass` gagne `Fighter` et `Torpedo` en fin d'énumération ; la Frégate garde `Ship`.
Sans classe propre, un bonus contre « vaisseau » aurait touché les trois vaisseaux à la fois.
Le malus du Torpilleur contre le Chasseur passe par un bonus négatif, que `DealDamage` accepte déjà.

Mesure à coût égal (1 200 de Masse, Mat. av. et Calcul de chaque côté, en espace libre, les deux camps essayés) : le gagnant garde de 960 à 1 200 de sa flotte et le perdant n'a plus rien.
Les contres sont donc durs, comme les bonus de l'âge 1 ; c'est le sens de « bonus croisés clairs », et un réglage plus fin attendra des parties de bots qui jouent l'orbite.

## La Plateforme de défense

150 Masse et 150 Mat. av., 40 s de construction, 1 500 PV, 3 cases, un tir de 25 toutes les 1,25 s à 10 cases de son bord.
Elle passe par `UpdateBuildingDefense`, comme les défenses de l'âge 1, et ne tire que sur des unités.
Sa portée dépasse celle de tous les vaisseaux, Torpilleur compris ; le Torpilleur reste son contre grâce à son bonus contre les bâtiments.
Elle demande l'âge 2 et se construit partout en orbite, sauf dans la zone de départ adverse et sur les emplacements de L1 (règle du lot 6c).

## Les champs de débris

`src/Sim/Simulation.Debris.cs`.
Un champ n'est pas une entité : c'est un `DebrisField` (identifiant, carte, position, masse, tick de naissance, tick de fin) dans la liste `Simulation.Debris`.
Le plan proposait `EntityKind.Hazard` ; une liste à part évite de toucher les quelque 280 lectures de `EntityKind` dans la simulation, les bots et le client, qui prennent tout ce qui n'est ni unité ni bâtiment pour un gisement, et un champ n'est ni sélectionnable ni attaquable.
Son identifiant vient du compteur des entités, pour que le client distingue deux champs.

- Seules les cartes marquées `TheatreDef.LeavesDebris` (l'orbite) en reçoivent.
- Une unité ou un bâtiment détruit au combat (`DealDamage`) laisse un champ là où il meurt.
- Sa masse vaut ses PV pleins divisés par 40, entre 2 et 20 : 2 pour un Chasseur ou une Constellation, 8 pour une Frégate, 20 pour un Dock ou une Plateforme.
- Dans l'orbite basse (jusqu'à mi-chemin de l'orbite moyenne autour du globe), la masse est multipliée par 1,5 et le champ dure 4 minutes au lieu de 2 : se battre près des Docks salit l'orbite plus longtemps.
- Le champ s'amincit linéairement jusqu'à sa fin ; son rayon vaut 2 cases plus une par 8 de masse restante, et il rétrécit avec elle.
- Une perte à l'intérieur d'un champ existant s'y ajoute (30 au plus par champ) et le prolonge, au lieu d'empiler des champs.
- Chaque seconde, une unité dans un champ perd 1 PV plus 1 par 5 de masse restante (2 par seconde dans un champ frais de Frégate, 7 dans un champ plein) ; si plusieurs champs se recouvrent, seul le plus dense compte.
- Les bâtiments ne sont pas touchés : des débris ne doivent pas abattre seuls un Dock, l'ancre de la carte.
- Les unités immobiles non plus : une Constellation, fixe dans l'orbite basse, ne pourrait jamais sortir d'un champ laissé par la bataille d'un autre (constat de la revue).
- Les unités sous bouclier d'arrivée ne sont pas touchées non plus.
- Une unité tuée par les débris n'en laisse pas : un champ n'en engendre jamais un autre.

Pas de champ non plus pour ce qui disparaît sans combat : suppression par le joueur, carte perdue avec son ancre, élimination ; c'est un choix, pour qu'un joueur ne pollue pas l'orbite en détruisant ses propres vaisseaux et qu'une carte perdue ne se couvre pas d'un coup de débris.
Un bâtiment abattu en chantier laisse autant de débris qu'un bâtiment achevé : simple, et rare.

### Le compteur

`Simulation.DebrisCounter(carte)` est la somme des masses restantes, plafonnée à `DebrisCounterMax` (100).
Une nouvelle perte n'ajoute que ce qui reste sous le plafond : à 100, elle ne laisse plus rien.
C'est le « sans cascade » du MVP ; la cascade de Kessler et le Remorqueur sont en V2.
Le seuil de 60 du design (« les coûts orbitaux doublent pour tous ») n'est pas branché, voir « Ce qui reste ».

### Le hash et l'âge 1

La liste des champs entre dans `ComputeHash` seulement si elle n'est pas vide, ce qui n'arrive jamais à l'âge 1.
`StateHashCoverageTests` sait désormais changer un `DebrisField`.
`StateDump` écrit une ligne par champ.
La sauvegarde est un journal d'ordres : elle n'a rien à ajouter.

## La vision des Constellations

`src/Sim/Simulation.Constellations.cs`.
La carte terrestre est découpée en 3 colonnes et 2 rangées (`ConstellationSectorColumns`, `ConstellationSectorRows`).
`Simulation.ConstellationSectors(joueur)` rend un secteur par Constellation vivante du joueur, triés par distance de leur centre à son départ terrestre : le premier contient sa base, le sixième celle de l'adversaire.
Une Constellation abattue emporte son secteur, le dernier de la liste.
Ce n'est qu'une requête : la simulation n'a pas de brouillard, elle ne change ni l'état ni le hash.
`FogOfWar` (client, Terre seulement) rend visibles les secteurs du joueur et de ses alliés à chaque recalcul.

Choix de design : le design dit « un sixième de la carte terrestre » sans dire lequel ; commencer près de chez soi fait de la sixième Constellation, et non de la première, celle qui découvre la base adverse.
Le « +10 % Calcul » de la Constellation n'est pas fait.

## Le client

- `game/scripts/Render/DebrisView.cs` (nouveau) : sur une carte à débris, un nuage d'éclats de métal qui tournoient au-dessus d'un disque orangé léger bordé d'un anneau, qui rétrécit et pâlit avec le champ ; dessiné une fois vu en vue directe, puis gardé comme une ruine, pour ne jamais trahir un combat hors de vue.
- `WorldView` crée cette vue pour les cartes `LeavesDebris` et l'expose (`WorldView.Debris`).
- `Minimap` : les champs déjà vus en halo orangé, et le compteur « Débris N/100 » en bas à gauche, sur l'orbite seulement.
  Le design le met sur l'onglet de la carte ; l'onglet est au lot 5b, la minicarte était dans ce lot.
- `FogOfWar` : les secteurs des Constellations sur la Terre.
- `EntityVisual` : un bâtiment qui tire (la Plateforme) tourne sa tourelle vers sa cible et allume sa bouche.
- Modèles provisoires en formes simples (le lot 9 attend Hugo) : `ShipShape.Torpedo` (coque longue, deux tubes) et `PlatformModel` (plateau hexagonal, tourelle laser).
- `CommandGrid` : le Torpilleur en case 6 au Dock (les cases 3 à 5 sont aux améliorations du lot 6c, la Capsule de retour passe en case 8 avec le lot 5b), la Plateforme en case 7 dans la grille du Cargo.
- `SelfTest.Fleet.cs` (nouveau), appelé après le contenu de l'orbite du test des cartes : modèles, boutons du Dock et du Cargo, une Frégate ennemie abattue par trois Torpilleurs qui laisse un champ dessiné, capture `-orbite-debris`, puis une Constellation qui ouvre un sixième de la Terre.

## Les tests

`src/Sim.Tests/OrbitFleetTests.cs` :

- chaque vaisseau bat le suivant du triangle à coût égal, des deux côtés de la carte ;
- chaque vaisseau a sa propre armure et chaque bonus vise la bonne ;
- le Dock produit un Torpilleur payé en Calcul ;
- un Cargo construit une Plateforme en orbite ;
- une Plateforme abat un Cargo à 9 cases de son bord et bat un Chasseur seul ;
- chaque Constellation montre un sixième de plus, le plus proche d'abord, et une Constellation abattue emporte le sien.

`src/Sim.Tests/DebrisTests.cs` :

- une Plateforme abattue laisse un champ de 20, le plus lourd ;
- les unités sous bouclier d'arrivée et les Constellations immobiles ne sont pas touchées ;
- une Frégate abattue laisse un champ de 8 là où elle meurt, qui s'amincit et disparaît en 2 minutes ;
- le champ use les unités dedans (15 à 20 PV en 10 s), pas celles d'à côté ni les bâtiments, et une unité qu'il tue ne laisse pas de champ ;
- l'orbite basse donne des champs plus lourds et plus longs ;
- six pertes au même endroit font un seul champ, plafonné à 30 ;
- seize Frégates abattues arrêtent le compteur à 100 ;
- rien ne laisse de débris sur la Terre ;
- une bataille avec débris rejouée deux fois donne la même empreinte.

## La revue adverse

Rapport : `_sessions/2026-12-07-rts-futuriste-mvp/revue-lot6b.md`.
Aucun constat bloquant ; cinq importants.

- Constellations tuées par des débris qu'elles ne peuvent fuir : corrigé (unités immobiles épargnées, testé).
- Débris visibles à travers le brouillard dès que la case était explorée : corrigé (dessinés une fois vus en vue directe).
- Bonus du triangle différents du design : gardés, justifiés ci-dessus.
- Seuil de 60 non branché : reporté, voir plus bas.
- Débris d'un bâtiment et bouclier non testés : tests ajoutés.
- Mineurs corrigés : une assertion toujours vraie retirée, les écarts au plan notés ici (liste à part au lieu de `EntityKind.Hazard`, compteur sur la minicarte), le choix des pertes sans combat écrit.
- Mineurs écartés : petites allocations du client (une liste par seconde, une chaîne par image) et de `RemoveAll`, sans effet mesurable ; la visée de tourelle calculée pour tout bâtiment qui tire, sans effet visible.

## Ce qui reste

- Le seuil de 60 du compteur (coûts orbitaux doublés pour tous) : il change les prix lus par les bots (`OrbitModule`) et par l'interface (`ShortCost`, infobulles), donc il demande un `Simulation.UnitCost` partagé, à faire avec l'agent des bots.
- Les bots ne produisent ni Torpilleur ni Plateforme : `OrbitModule` (lot 7b) ne connaît que la Frégate et le Chasseur.
- Le « +10 % Calcul » des Constellations, et la Constellation à 40 Masse au Dock.
- Les bonus du triangle sont durs ; à revoir sur des parties de bots en orbite.
- Les modèles définitifs du Torpilleur, de la Plateforme et des débris (lot 9).
