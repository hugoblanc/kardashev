# Rapport du lot 7c de l'âge 2 : les bots jouent l'économie et la guerre de l'âge 2

Suite du lot 7b, après la fusion des lots 6a (ressources de l'âge 2), 6b (guerre orbitale) et 6c (Premier Pétale).
Les bots du lot 7b savaient jouer l'orbite avec des coûts provisoires en Matériaux et Crédits.
Le lot 6a a fait payer toute l'orbite en Masse orbitale, Matériaux avancés et Hélium-3.
Juste après cette fusion, aucune partie d'âge 2 ne finissait : depuis le départ « Orbite », Difficile contre Difficile donnait 0 partie finie sur 10, sans aucune frappe sur un Dock.

## Ce qui est livré

### Le budget des bots sur les sept stocks

- `BotContext.CanAfford`, `Reserve` et `Value` parcourent les sept stocks (`src/Bots/Skirmish/BotContext.cs`).
  `SystemValuation.Value` aussi : une amélioration d'âge 2 du lot 6c, payée en Calcul ou en Matériaux avancés, n'a plus l'air gratuite.
  `Age2EconomyBotTests` n'interdit donc plus ces améliorations aux bots.
- Les stocks de l'âge 1 et ceux de l'âge 2 forment deux budgets : une réserve dans l'un ne bloque pas un prix payé seulement dans l'autre.
  Sans cette règle, des Matériaux mis de côté pour une maison empêchaient d'acheter un Dock payé en Masse et Matériaux avancés.
  Les deux bots restaient alors bloqués à deux Docks, la population orbitale pleine, la flotte juste sous le seuil de frappe.
- À l'intérieur d'un même budget, la réserve retient tous les stocks, comme à l'âge 1.
  Un prix nul respecte la réserve de l'âge 1, comme avant : un prix d'âge 1 se lit donc exactement comme avant.
- `SystemsModule.Floating` passe par `Cost.Percent(300)` au lieu de recopier trois stocks.

### L'Étoile captive hors du planificateur d'énergie

`EnergyPlanner.PowerPlant` écarte tout bâtiment d'âge supérieur à 1 (`BuildingDef.Age`).
L'Étoile captive se paie en Matériaux avancés et brûle de l'Hélium-3.
Le planificateur de l'âge 1 la prenait dès l'âge 2 et lui réservait les Matériaux avancés de la flotte.

### La chaîne de l'âge 2 sur la Terre

`OrbitModule.EarthWish` donne le prochain bâtiment d'âge 2 à poser.
`ConstructionModule` et `BasicBot` l'appellent comme n'importe quel souhait de construction.

- D'abord une Nanofabrique, le Centre spatial s'il a été perdu, puis un Pas de tir.
- La Datacité, dont le Torpilleur tire son Calcul, est bâtie par `PetalModule` (lot 6c), qui la demande aussi pour le Pétale.
- Ensuite, jusqu'au nombre prévu pour le niveau, on ajoute ce qui manque :
  - un Pas de tir quand la Masse est sous les Matériaux avancés ;
  - sinon une Nanofabrique, seulement avec 1 500 Crédits en stock, car elle consomme 240 Crédits par minute quoi qu'il arrive.
- `FeedConverters` met de côté trente secondes de ce que consomment Nanofabriques et Pas de tir.
  Sans ses intrants, un convertisseur s'arrête, et toute l'orbite avec lui.
- Le retour en orbite (`ReturnToOrbit`) ne construit plus rien lui-même : il forme le Module au Pas de tir que la chaîne a bâti.

| Niveau | Nanofabriques | Pas de tir | Cargos | Docks | Plateformes | Contre la flotte adverse |
| --- | --- | --- | --- | --- | --- | --- |
| Facile | 1 | 1 | 3 | 1 | 0 | non |
| Normal | 2 | 2 | 4 | 2 | 1 | oui |
| Difficile | 2 | 3 | 6 | 3 | 2 | oui |

Un premier essai supprimait le Pas de tir le plus récent quand la Masse s'entassait (`DropSurplusPad`).
La revue adverse a mesuré 40 suppressions et 20 reconstructions sur 10 parties, sans remboursement (300 Crédits et 300 Matériaux avancés perdus à chaque fois).
Les parties finissaient aussi bien sans cette règle, et plus vite : elle est retirée.

### Les Cargos

Les Cargos ramènent des Matériaux avancés des astéroïdes.
Un seul Cargo part sur l'Hélium-3 de la Lune, tant que le stock ne suffit pas à payer une Capsule (100).
Une fois la Capsule payable, ce Cargo retourne aux astéroïdes.
Sans la Terre, le bot mine avant de mettre de côté le prix de la Capsule : la Masse qui lui reste n'achète plus que des Cargos, qui accélèrent le retour.
Mesure : un bot Normal qui perd la Terre la reprend en 7 minutes environ, contre 13 avant ce changement.

### La guerre orbitale (lot 6b)

- **Composition de flotte.** Pour chaque vaisseau adverse, le bot veut le vaisseau qui lui fait le plus de dégâts (`WantedShares`, lu dans les bonus du contenu) :
  - une Frégate contre un Chasseur ;
  - un Torpilleur contre une Frégate ou une Plateforme ;
  - un Chasseur contre un Torpilleur.

  Chaque nouveau vaisseau est celui dont la part dans la valeur de la flotte est le plus en dessous de la part voulue.
  Quand le seul vaisseau voulu est un Torpilleur et que le Calcul manque, le bot forme le meilleur des autres plutôt que rien.
  Facile reste aveugle : Frégates et Chasseurs, selon sa part fixe.
- **Force d'une flotte.** Pour décider d'une frappe ou d'un repli, chaque vaisseau compte avec son bonus contre la flotte qu'il affronte, pondéré par la valeur de chaque vaisseau adverse.
  Une Plateforme qui garde le Dock visé compte dans la force adverse.
- **Plateformes de défense.** Un Cargo les pose à 6 cases du Dock principal, du côté de l'ennemi (`Fortify`).
  Il ne le fait qu'une fois que deux vaisseaux gardent le Dock et que tous les Docks sont achevés.
- **Champs de débris.** Un Cargo ne va pas miner dans un champ, et la flotte ne l'attend pas dans un champ.
  Si le point d'attente tombe dans un champ, elle attend plus près du Dock, ou plus loin.
  En frappe, la flotte traverse les champs.

Test : `The_fleet_counters_what_the_enemy_fields`.
Face à trois Frégates, un bot Difficile forme 12 Torpilleurs ; face à trois Torpilleurs, 14 Chasseurs.
Test : `Without_compute_the_fleet_trains_the_next_best_ship`, le même face à des Frégates, mais sans Calcul.

### Le Premier Pétale (lot 6c)

`PetalModule` mettait de côté le prix du Pétale (1 200 Matériaux avancés, 600 Masse, 400 Calcul) dès que la chaîne était bâtie.
Cette réserve passait avant la flotte, qui ne se formait plus.
Sur la graine 1 en Normal, aucun bot n'avait une seule Frégate à la 15e minute, avec 1 300 Matériaux avancés et 1 300 Masse en stock.
Ni un Pétale ennemi ni un Dock ne pouvait alors être attaqué.
Le Pétale n'est plus épargné que lorsque la flotte vaut au moins la moitié du seuil de frappe du niveau (`AttackValue / 2`).
Une fois le Pétale posé, la flotte qui ne frappe pas attend à côté de lui, là où `PetalModule` la veut, et non plus près du Dock.
Avant, les deux modules se renvoyaient le même vaisseau toutes les deux secondes.

### Une Capsule seule sur la Terre

`TacticsModule.ReadyToAttack` envoie l'armée dès que l'ennemi n'a plus d'armée sur la Terre, dans une partie à orbite où le Projet planétaire est achevé.
Sinon, un Centre de gouvernement rapporté par une Capsule restait debout vingt minutes devant 46 unités.
Le seuil d'attaque grandit avec les minutes, et les Matériaux nécessaires pour l'atteindre avaient disparu de la carte.
Dans une partie d'âge 1, la règle ne s'applique jamais.

### La Nanofabrique en Crédits (décision du coordinateur, option a)

Les mesures ont montré que, sur la carte 96 depuis le départ « Orbite », les gisements de Matériaux de toute la carte (36 780) sont vides vers la 21e minute.
Les astéroïdes (4 690) le sont vers la 27e.
Après, plus aucun Matériau avancé ne se fabrique : plus de Frégate, de Dock ni de Capsule.
Le vaincu qui tient encore l'orbite avec quatre ou cinq Frégates ne peut plus être battu.
Avant le lot 6a, les vaisseaux se payaient en partie en Crédits, sans limite, et les parties finissaient.

La Nanofabrique transforme donc 240 Crédits par minute en 120 Matériaux avancés, au lieu de 240 Matériaux (`GameContent.Age2Economy.cs`).
Deux Crédits par Matériau avancé gardent l'orbite plus chère qu'avant le lot 6a.
Une Frégate coûtait 120 Matériaux et 120 Crédits ; elle coûte maintenant l'équivalent de 480 Crédits, en passant par le Pas de tir.
Tests :
- `Age2EconomyTests.A_nanofactory_turns_credits_into_advanced_materials` : 120 Matériaux avancés par minute, 240 Crédits pris par rapport à un jumeau sans Nanofabrique, aucun Matériau, presque rien sans Crédits ;
- `Age2TechsTests.Nanofactory_upgrades_change_what_it_makes_and_what_it_takes` : l'Économie circulaire réduit maintenant la consommation de Crédits.

La barre du haut (`Hud.Age2Stocks.cs`) dit maintenant que les Nanofabriques tirent les Matériaux avancés des Crédits.
La description de l'amélioration « Assemblage moléculaire » dit « pour les mêmes Crédits ».

### Outils headless

Le récit minute par minute (`--bots`) affiche une ligne « âge 2 » par joueur : stocks d'âge 2, convertisseurs sur la Terre, Cargos, vaisseaux, Plateformes et Docks.
La ligne du Pétale du lot 6c est gardée à part.

## Mesures

Binaire Release, `--max-age 2`, graines 1 à 10.
Nations par défaut : États-Unis au siège 0, Chine au siège 1.
Fins : conquête / Pétale / temps écoulé.

### Départ « Orbite », 45 minutes

| Affrontement | Après la fusion de 6a (A / B / nuls) | Lot 7c (A / B / nuls) | Fins (conquête / Pétale / temps) | Durée moyenne |
| --- | --- | --- | --- | --- |
| Facile contre Facile | 0 / 0 / 10 | 4 / 6 / 0 | 0 / 10 / 0 | 20,2 min |
| Facile contre Normal | - | 0 / 10 / 0 | 10 / 0 / 0 | 17,6 min |
| Facile contre Difficile | 0 / 0 / 10 | 0 / 10 / 0 | 10 / 0 / 0 | 17,2 min |
| Normal contre Normal | - | 5 / 5 / 0 | 6 / 4 / 0 | 25,5 min |
| Normal contre Difficile | - | 4 / 6 / 0 | 6 / 4 / 0 | 24,5 min |
| Difficile contre Difficile | 0 / 0 / 10 | 5 / 5 / 0 | 10 / 0 / 0 | 21,6 min |

Les 60 parties finissent ; Difficile contre Difficile 10 fois sur 10 (objectif : 9 sur 10), toutes avant 26 minutes.
Avant les lots 6b et 6c, le même code finissait aussi 10 parties sur 10, en 19,6 minutes en moyenne : les Plateformes allongent les parties.
Le vaincu perd la Terre d'abord, puis son Dock : sa dernière carte est l'orbite dans 9 parties sur 10.

### Nations en miroir et inversées (départ « Orbite »)

| Affrontement | États-Unis contre États-Unis | Chine contre États-Unis |
| --- | --- | --- |
| Normal contre Normal | 8 / 2 / 0, siège 0 : 5 sur 10 | 7 / 3 / 0, siège 0 : 4 sur 10 |
| Normal contre Difficile | 0 / 10 / 0 | 2 / 8 / 0 |
| Difficile contre Difficile | 10 / 0 / 0, siège 0 : 5 sur 10 | 7 / 3 / 0, siège 0 : 8 sur 10 |

Toutes ces parties finissent aussi.
En Difficile contre Difficile, le siège 0 gagne 10 parties sur 10 avec les nations par défaut, 8 sur 10 nations inversées, et 5 sur 10 en miroir.
Avant les corrections de la deuxième revue, c'étaient les États-Unis qui gagnaient toutes les parties, quel que soit leur siège.
Ni la nation ni le siège n'expliquent donc seuls ces écarts : sur 30 parties Difficile, le siège 0 en gagne 23.
Je n'en ai pas trouvé la cause ; c'est un point ouvert (voir « Décisions à remonter »).

### Départ fin-age1, 60 minutes

| Affrontement | Lot 7c (A / B / nuls) | Durée moyenne |
| --- | --- | --- |
| Facile contre Facile | 5 / 5 / 0 (10 par le Pétale) | 23,2 min |
| Facile contre Normal | 0 / 10 / 0 | 17,3 min |
| Facile contre Difficile | 0 / 10 / 0 | 16,8 min |
| Normal contre Normal | 7 / 3 / 0 | 17,1 min |
| Normal contre Difficile | 2 / 8 / 0 | 9,4 min |
| Difficile contre Difficile | 10 / 0 / 0 | 9,7 min |

Depuis fin-age1, Normal et Difficile se décident sur la Terre avant l'orbite, comme au lot 7b.

### Profils vertueux et prédateur (départ « Orbite », 6 graines)

Les 60 parties finissent (54 sur 60 au lot 7b), dont 16 par le Pétale.

### Les niveaux restent distincts

Facile perd toutes ses parties contre Normal et Difficile.
Difficile bat Normal 6 fois sur 10 avec les nations par défaut, 10 fois sur 10 en miroir, 8 fois sur 10 nations inversées.
Avec trois Nanofabriques au lieu de deux, Difficile prenait trop sur son économie terrestre et perdait la Terre contre Normal.
C'est pourquoi il en a 2, avec la condition des 1 500 Crédits.

### Âge 1 inchangé

Comparaison avec `main` à graine égale :
- séries `--series easy,normal,hard` (60 parties, puis 36 à la graine 100) ;
- `--teams 2v2` ;
- `--perf` : mêmes empreintes, `ab62eadf1b09ae74` et `7b6e9a3076db61db`.

Résultat : sorties identiques.
L'empreinte du banc à deux cartes (`--perf`, orbite en bac à sable, sans bot) change avec le contenu des lots 6b et 6c, pas avec ce lot : le seul changement de `src/Sim` est le coût de la Nanofabrique, absente de ce banc.
`ReferenceReplayTests` passe sans régénération.
La revue rappelle que ce test rejoue des ordres enregistrés, sans faire tourner les bots : ce sont les séries ci-dessus qui prouvent que les bots d'âge 1 n'ont pas changé.

### Performance

`--perf --max-age 2 --scenario orbite` : 0,080 ms par pas en moyenne, p99 0,37 ms, un pas au-dessus de 5 ms sur 24 600.

## Tests

- `Hard_against_hard_ends_on_the_orbit_start` joue la graine par défaut du headless (1), pas une graine choisie pour passer.
  Sur les graines 1 à 10, aucune partie nulle (ci-dessus).
- `The_fleet_counters_what_the_enemy_fields` : le bot construit ce qui contre la flotte adverse.
- `The_fleet_does_not_strike_a_shielded_dock` et `Without_an_enemy_on_the_earth_the_land_army_stops_at_a_guard` donnent les sept stocks (`SystemsTestUtil.Each`).
- `A_bot_that_loses_the_earth_comes_back_to_it` écrit les stocks minute par minute et laisse 10 minutes au retour.
  La Capsule coûte maintenant 400 Matériaux avancés et 100 Hélium-3, tirés de l'orbite.
- `A_bot_that_loses_its_dock_comes_back_to_the_orbit` laisse 15 minutes au retour, tout payé depuis la Terre : Pas de tir, 400 Masse à 60 par minute, deux minutes pour le Module.
- `Age2EconomyBotTests.The_bots_run_the_age_2_economy` remplace le script du lot 6a et l'interdiction des améliorations d'âge 2 du lot 6c : les bots jouent eux-mêmes toute la chaîne.
  Le test vérifie :
  - Nanofabrique et Pas de tir, et un deuxième Pas de tir ;
  - l'Hélium-3 rapporté ;
  - au moins deux Frégates ;
  - aucune Étoile captive.
- `Age2EconomyTests.A_nanofactory_turns_credits_into_advanced_materials` remplace le test de la Nanofabrique en Matériaux.

## Revue adverse

Première revue : `_sessions/2026-12-07-rts-futuriste-mvp/revue-age2-lot7c.md`.

Corrigé :
- la boucle de suppression et de reconstruction des Pas de tir : `DropSurplusPad` retiré ;
- un Cargo d'Hélium-3 qui n'en repartait jamais : il retourne aux astéroïdes ;
- la règle de `ReadyToAttack` qui s'appliquait aussi pendant l'âge 1 d'une partie `--max-age 2` : elle demande `PlanetaryDone` ;
- un prix nul qui ignorait la réserve : il la respecte de nouveau ;
- aucune assertion sur l'Étoile captive : ajoutée à `Age2EconomyBotTests`.

Écarté :
- **Des règles qui survivent à leur suppression** (deux budgets, `FeedConverters`) : elles ne changent pas l'issue des tests de 15 minutes.
  Elles comptent sur des parties entières, mesurées par les séries ; un test de série entière coûterait plusieurs minutes de `dotnet test`.
- **Une réserve qui bloquerait la construction terrestre** si une Nanofabrique est rasée après l'épuisement des Matériaux de la carte : c'est une lecture du code, jamais observée dans les séries.
  Elle est notée dans « Ce qui reste ».
- **L'avantage des États-Unis** : ce n'est pas un défaut du lot, il est mesuré ci-dessus et remonté à Hugo.

Deuxième revue, sur l'intégration des lots 6b et 6c : `_sessions/2026-12-07-rts-futuriste-mvp/revue-age2-lot7c-2.md`.

Corrigé :
- `PetalModule` et `OrbitModule` se renvoyaient le même vaisseau : la flotte attend maintenant près du Pétale quand il existe ;
- sans Calcul, la flotte ne se formait plus face à des Frégates seules : le bot forme le meilleur des autres vaisseaux, avec un test ;
- la Datacité était demandée à la fois par `EarthWish` et par `PetalModule` : seul `PetalModule` la demande ;
- deux commentaires trop larges (`BestAgainst`, la règle « plus d'armée ennemie » de `TacticsModule`).

Écarté :
- **Les règles qui survivent à leur suppression** (Plateformes, débris, pondération par le triangle) : ce sont des réglages de comportement, mesurés par les séries ci-dessus ; le triangle lui-même a son test.
- **Une Plateforme posée sur l'axe d'attente de la flotte** : un vaisseau vise alors une case occupée, sans effet mesuré sur les séries ; à reprendre avec le placement.
- **Débris lus seulement au choix d'un gisement** : un Cargo qui mine déjà dans un champ né après y reste ; rare, et le champ s'efface en deux à quatre minutes.
- **`Age2EconomyBotTests` compte les Frégates** : la composition dépend maintenant de l'adversaire, mais sur ces deux graines il y a toujours des Frégates ; le test reste un test de l'économie, qui finit en vaisseaux.
- **Les Plateformes allongent les parties** (21,6 min au lieu de 19,6 en Difficile) : c'est un choix d'équilibre, signalé à Hugo.

## Ce qui reste

- Le seuil de 60 du compteur de débris (coûts orbitaux doublés) n'est pas branché (lot 6b) : `OrbitModule` lit les prix du contenu.
- Si une Nanofabrique est rasée après l'épuisement des Matériaux de la carte, `EarthWish` la redemande en premier et sa réserve de 400 Matériaux peut bloquer les autres constructions terrestres.
- Les bâtiments d'âge 2 que les bots posent sur la Terre s'affichent en cubes bleus dans le client (capture `--scenario orbite --max-age 2 --autoplay`) : pas encore de modèle 3D pour la Nanofabrique, le Pas de tir et la Datacité.

## Décisions à remonter à Hugo

- **La Nanofabrique en Crédits** (option a du coordinateur) : les Matériaux de la carte ne suffisent pas à l'âge 2.
  À confirmer, ou préférer des astéroïdes plus riches, ou un petit débit de Matériaux avancés par Dock.
- **Le siège 0 gagne 23 parties Difficile sur 30** au départ « Orbite » (10 sur 10 nations par défaut, 8 sur 10 inversées, 5 sur 10 en miroir).
  Le coordinateur avait vu l'inverse (le siège 1 gagnait tout) avant ce lot : l'écart bouge avec chaque changement de bot, et je n'en ai pas trouvé la cause.
  À instruire dans un lot d'équilibrage, sur plus de graines.
- **Les Plateformes de défense** allongent les parties de deux minutes en Difficile et donnent plus de victoires par le Pétale : à garder ou à alléger.
- **Mettre un bâtiment en pause** : un convertisseur (Pas de tir, Nanofabrique) tourne tant qu'il a ses intrants, et seule sa suppression l'arrête.
  Un ordre de pause servirait aux bots et au joueur.
