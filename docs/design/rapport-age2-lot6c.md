# Rapport du lot 6c de l'âge 2 : le Premier Pétale et les améliorations d'âge 2

Lot 6c de `plan-technique-age2.md` : la merveille de l'âge 2, qui termine une partie dont l'âge maximal est 2, et les améliorations des bâtiments d'âge 2.

## Ce qui est livré

### Les emplacements de L1

La carte orbitale du lot 3 (`OrbitMapGenerator`) portait déjà les emplacements de L1 : un carré central réservé au Pare-soleil (lot 8) et un emplacement de 3 cases par siège, à 10 cases de part et d'autre de l'axe, à égale distance des deux Docks.
Le lot 6c leur donne une règle (`Simulation.Petal.cs`, `SiteAllows`, appelé par `CanBuildAt`) :
- un Premier Pétale ne se pose que sur l'emplacement de son joueur, exactement ;
- aucun autre bâtiment ne peut recouvrir un emplacement de L1, ni celui du Pétale ni le carré central, pour qu'on ne puisse pas murer l'emplacement de l'adversaire.

Les deux emplacements se font face au milieu de la carte : c'est là que les flottes se croisent.

### Le Premier Pétale

`GameContent.Age2Techs.cs` le définit : bâtiment d'orbite d'âge 2, 400 Calcul, 1 200 Matériaux avancés et 600 Masse orbitale, 6 000 points de vie, 3 minutes de travail d'un Cargo (plusieurs Cargos vont plus vite).
Le prix du design (3 000 Matériaux avancés, 1 500 Calcul) est ramené à l'économie du lot 6a, où une Nanofabrique fait 120 Matériaux avancés par minute et une Datacité 60 Calcul.
`PetalBlocker` dit en français pourquoi il est refusé : pas d'orbite, Projet planétaire pas achevé, orbite perdue, Pétale déjà en chantier ou achevé, emplacement occupé.

`UpdatePetals`, à chaque tick après le Projet planétaire :
- un Pétale achevé lance un décompte de 4 minutes (`PetalCountdownTicks`), vu de tous comme une merveille d'Age of Empires ;
- une grève sur le Pétale met le décompte en pause ;
- un Pétale détruit, ou perdu avec l'orbite, annule le décompte, et l'emplacement se libère pour recommencer au prix plein ;
- au bout du décompte, la partie est gagnée par l'équipe du joueur (`VictoryKind.Petal`), puisque l'âge 2 est le dernier âge jouable.

Quatre événements accompagnent chaque étape : `PetalStarted`, `PetalCountdownStarted`, `PetalCancelled`, `PetalCompleted`.

### Les améliorations d'âge 2

Quinze améliorations, trois par bâtiment, sur le modèle de l'âge 1 : une neutre, puis un choix exclusif entre une vertueuse et une prédatrice.

| Bâtiment | Neutre | Vertueuse | Prédatrice |
| --- | --- | --- | --- |
| Dock orbital | Bras robotisés : récolte des Cargos +20 % | Traité de l'espace : +10 %, Cohésion +3 | Ruée minière : +25 %, Cohésion -5 |
| Nanofabrique | Assemblage moléculaire : production +20 % | Économie circulaire : consommation -30 %, Cohésion +2 | Minerais de conflit : production +35 %, Cohésion -5 |
| Datacité | Puces neuromorphiques : Calcul +20 % | Calcul réversible : sans émission, 20 MW de moins, Cohésion +2 | Collecte massive de données : Calcul +35 %, Cohésion -6 |
| Étoile captive | Aimants à haute température : MW +20 % | Combustion sobre : Hélium-3 brûlé -40 %, Cohésion +2 | Dérogations de sûreté : MW +35 %, Cohésion -5 |
| Pas de tir | Premiers étages récupérés : Masse +25 % | Ergols de synthèse : Masse +10 %, Cohésion +3 | Cadence infernale : Masse +40 %, Cohésion -5 |

Elles se paient dans les stocks d'âge 2 seulement, ce qui donne enfin un usage au Calcul en dehors du Pétale.
Elles demandent le Projet planétaire achevé (`TechDef.Age`, refus « Projet planétaire achevé requis »).
Trois statistiques nouvelles, toutes limitées à un bâtiment : `OrbitalGather` (récolte en orbite), `BuildingOutput` (production ou MW) et `BuildingInput` (consommation).
`Emissions` peut maintenant être limitée à un bâtiment, pour le Calcul réversible.

### Hash, sauvegarde, journal

`PetalId` et `PetalTicksDone` sont hachés dans le bloc des parties à plusieurs cartes, et déclarés dans `StateHashCoverageTests`.
Les états de recherche des technologies d'âge 2 ne sont hachés que dans une partie avec orbite : le hash d'une partie d'âge 1 ne voit que les technologies d'âge 1, donc les replays de référence d'âge 1 restent identiques.
La sauvegarde est un journal d'ordres : rien à ajouter.
`StateDump` écrit `petal=Id:ticks` sur la ligne de chaque joueur.
Le match commenté du headless affiche une ligne « âge 2 » par joueur (stocks d'âge 2 et état du Pétale), et `--series` compte les victoires par le Pétale dans une colonne à part.

### Le client

- Le Cargo a un bouton « Premier Pétale » en case E (case 2) de son menu de construction, jamais en H (touche du Centre de gouvernement) ni sur une touche de caméra.
- Le bouton dit ce qui manque (le texte de `PetalBlocker`), et un clic envoie tous les Cargos sélectionnés sur l'emplacement du joueur, sans fantôme à placer, puisqu'il n'y a qu'une place possible (`PlayerInput.BuildPetal`).
- `Hud.Petal.cs` : un bandeau par décompte, le nôtre aux couleurs du joueur, celui de l'adversaire en rouge, comme le Projet planétaire ; une alerte cliquable à l'ouverture du chantier adverse et à son achèvement.
- Le brouillard (`FogOfWar`) montre à tous un Pétale ennemi et ses abords immédiats, en direct.
- Le modèle provisoire (`PetalModel`, primitives seulement) : socle hexagonal aux couleurs du joueur, mât, et trois voiles dorées qui se déplient avec le chantier puis tournent pendant le décompte.
- L'écran de fin a ses phrases pour cette victoire, et la frise de `MatchStats` marque l'ouverture du chantier, l'achèvement et la destruction d'un Pétale.

### Les bots

Le lot 7c (agent des bots) réécrit les bots en parallèle : j'ai ajouté un module à part, `src/Bots/Skirmish/PetalModule.cs`, branché par deux lignes dans `SkirmishBot` (un champ, un appel avant `_orbit.Think`).
Il bâtit sur Terre ce qui manque de la chaîne (Nanofabrique, Pas de tir, Datacité, un de chaque), réserve le prix du Pétale, envoie les Cargos sur l'emplacement, et règle la flotte :
- elle attaque le Pétale ennemi s'il gagnerait avant le sien ;
- sinon elle garde le sien.

Sans cette seconde règle, deux bots symétriques détruisaient chacun le Pétale de l'autre et recommençaient sans fin.
`PetalModule.EnemyPetal` est public pour que l'agent des bots puisse le reprendre dans son pilotage de la flotte.

## Mesures

Parties de bots depuis le départ orbite, âge maximal 2, 4 parties de 60 minutes par affrontement (`--bots X,Y --scenario orbite --max-age 2`).

| Affrontement | Avant le lot | Après le lot |
| --- | --- | --- |
| Facile contre Facile | 3 nulles sur 3 (45 min) | 4 victoires par le Pétale sur 4, en 23 min |
| Normal contre Normal | non mesuré | 2 par le Pétale (28 min), 2 par conquête (30 et 42 min) |
| Difficile contre Difficile | 4 nulles sur 4 | 3 conquêtes (27 à 46 min), 1 nulle |
| Facile contre Difficile | non mesuré | 4 conquêtes par Difficile (23 à 35 min, avant la fusion du lot 6b) |

Mesures faites après la fusion des lots 5b et 6b dans la branche.

Sur 6 parties Facile contre Facile mesurées avant la fusion de `main`, les 6 se terminent par le Pétale en 23 à 28 minutes.
Le siège 1 gagne toutes les parties Normal et Difficile : à vérifier par l'agent des bots, la carte et les emplacements étant symétriques.

Tests : `dotnet test Kardashev.slnx` donne 63 sur 63 en réseau et 336 réussis sur 341 en simulation, dont 2 ignorés et 3 échecs.
Les 3 échecs sont les `SkirmishBotTests` d'orbite déjà rouges dans `main`, confiés à l'agent des bots ; ils étaient 5 avant le lot.
Nouveaux tests : `PetalTests` (8) et `Age2TechsTests` (13).
Self-test du client : 215 sur 215 en 1600x900 et en 1280x720 ; `--theatre orbit-test` : 31 sur 31, dont 6 contrôles du Pétale et deux captures (`-petale-chantier`, `-petale-adverse`).

## Revue adverse

Le rapport est dans `_sessions/2026-12-07-rts-futuriste-mvp/revue-lot6c.md` : aucun constat bloquant, trois importants.

Corrigés :
- le brouillard montrait quatre cases autour d'un Pétale ennemi, donc la flotte qui le garde : il ne montre plus que le Pétale ;
- la branche était en retard sur `main` (lot 6b) : fusionnée, tests et self-tests repassés ;
- une grève qui met le décompte en pause a son test ;
- `UpdatePetals` ne parcourt plus toutes les entités à chaque tick tant que l'emplacement est vide ;
- le Pétale adverse sonne l'alerte du Projet planétaire ;
- le texte du Calcul réversible dit « -100 % d'émissions » au lieu de « sans émission », puisque le pourcentage s'ajoute aux modificateurs nationaux ;
- un commentaire faux dans `PetalModule`, et une ligne dans `plan-technique-age2.md` sur les écarts au design.

Écartés ou laissés à d'autres :
- les améliorations d'âge 2 vues comme gratuites par les bots : corrigé par l'agent des bots dans le lot 7c (évaluation sur les sept stocks), d'où l'interdiction provisoire dans `Age2EconomyBotTests` seulement ;
- l'infobulle de l'Étoile captive qui ignore son bonus de MW, l'égalité de deux décomptes au même tick et l'écran de fin d'une victoire par le Pétale dans le client : non testés, notés plus bas ;
- les « 4 minutes » écrites en dur dans le texte du bâtiment : les textes du client sont statiques, à revoir si la durée change.

## Décisions prises dans ce lot

- Le Pétale gagne au bout de 4 minutes sur pied, comme le dit le design, et non dès son achèvement : l'adversaire a sa fenêtre pour le détruire.
- Son prix est ramené à l'économie du lot 6a ; avec le prix du design, aucune partie de bots ne l'atteignait.
- Le bouton n'a pas de fantôme : un seul emplacement possible par joueur.
- Les améliorations d'âge 2 se paient en stocks d'âge 2 seulement.
- `Age2EconomyBotTests` interdit les technologies d'âge 2 aux bots : leur évaluation des coûts ne comptait que les trois stocks de l'âge 1, donc elles leur paraissaient gratuites ; le lot 7c corrige cette évaluation et réécrit ce test, sa version doit primer à la fusion.

## Ce qui reste

- Les parties à plus de deux joueurs : la carte orbitale n'a que deux départs et deux emplacements de L1, donc pas de Pétale pour les sièges 2 et suivants.
- Le guide « Prochaine étape » ne parle pas encore du Pétale une fois l'orbite ouverte.
- Le modèle définitif du Pétale attend le go d'Hugo (lot 9).
- Le carré central de L1 se dessine presque opaque sur le plateau spatial (`SpaceBoard.Site`, lot 3), alors qu'il est voulu discret.
- L'équilibrage du prix et du décompte sera à reprendre avec les bots du lot 7c ; dans les mesures, aucun bot n'a encore détruit un Pétale adverse.
- L'infobulle de l'Étoile captive n'affiche pas ses MW améliorés (`Simulation.BuildingEnergy` ignore `BuildingOutput`).
- Aucun contrôle du client ne joue une partie jusqu'à une victoire par le Pétale (écran de fin, frise).
