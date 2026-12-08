# Rapport : lots 7b et 8 de l'âge 2 (les bots en orbite, les outils headless)

Rapport du 8 décembre 2026, branche de l'agent, sur `main` au commit `50ddc0d` (lots 0 à 5a et 7a fusionnés).
Le plan suivi est `plan-technique-age2.md`, section 12, lots 7b et 8, avec les sections 3.7, 3.8, 8 et 9.

## En bref

- Les bots jouent l'orbite dès qu'elle est ouverte : Cargos qui récoltent, Docks en plus pour la population, Frégates et Chasseurs, défense de leurs Docks, frappe du Dock adverse.
- Ils reviennent sur une carte perdue : Capsule de retour depuis le Dock quand la Terre est perdue, Pas de tir puis Module de station quand l'orbite est perdue.
- Ils poursuivent l'adversaire : quand il ne tient plus que l'orbite, la flotte n'a plus de plafond et deux Docks de plus sont permis, et l'armée terrestre s'arrête à une garde de 30 de population pour laisser les crédits à la flotte.
- Sur le départ « Orbite », deux bots Difficile se départagent maintenant 10 fois sur 10 (21,9 min en moyenne), contre 0 sur 6 avant.
- Une décision de simulation, prise par le coordinateur sur ma proposition : un bouclier d'arrivée de 90 s protège ce que livrent le Module et la Capsule ; sans lui, deux joueurs qui tiennent chacun une carte différente s'échangeaient des retours sans fin.
- `--series` dit qui tenait quelle carte et comment chaque partie a fini ; `--perf` gagne un cas « deux cartes pleines » ; `--max-age 2` marche dans chaque mode et refuse proprement plus de deux joueurs.
- Une partie d'âge 1 ne change pas : séries, équipes et perf donnent les mêmes empreintes qu'avant, et les replays de référence passent.
- Reste : Facile contre Facile ne se termine pas sur les départs d'âge 2 (la victoire planétaire n'existe plus et ses vagues terrestres sont trop petites).

## Le module de l'orbite (`src/Bots/Skirmish/OrbitModule.cs`)

Il tient ses propres listes de la carte orbitale (Cargos, flotte, Docks, flotte et Docks ennemis, gisements), reconstruites à chaque réflexion, comme `BotContext` le fait pour la Terre.
Chaque ordre qu'il donne ne nomme que des entités de l'orbite, sauf la construction du Pas de tir, donnée à un ouvrier terrestre.
Sans carte orbitale (âge 1), il ne lit rien et n'ordonne rien.
Sans Projet achevé (`PlanetaryDone`), il ne fait rien non plus : l'orbite n'est pas encore à lui.

| Rôle | Ce que fait le bot |
| --- | --- |
| Économie | Forme des Cargos jusqu'au nombre du niveau tant qu'il reste du minerai ; envoie chaque Cargo inactif sur le gisement au plus court aller-retour vers un Dock, pas plein, loin des vaisseaux et des Docks ennemis. |
| Population | Bâtit un Dock de plus avec un Cargo quand il reste 3 places ou moins sur l'orbite, jusqu'au maximum du niveau ; complète un chantier abandonné. |
| Flotte | Forme Frégates et Chasseurs selon une part de valeur en Frégates fixée par niveau, jusqu'à la population de flotte du niveau. |
| Défense | Toute la flotte attaque les vaisseaux ennemis à moins de 18 cases d'un Dock ou de 8 cases d'un Cargo. |
| Frappe | Vers le Dock ennemi le plus proche quand la flotte vaut assez, après la minute du niveau, et avec l'avantage demandé ; repli si la force locale tombe sous le seuil du niveau. Un Dock protégé par son bouclier n'est pas visé. |
| Retour sur Terre | Capsule de retour au premier Dock achevé ; son prix est réservé avant tout vaisseau. |
| Retour en orbite | Centre spatial s'il manque, Pas de tir, puis Module de station ; prix réservé avant l'armée terrestre. |
| Poursuite | Quand un ennemi n'a plus de Centre de gouvernement achevé sur Terre : plus de plafond de flotte, deux Docks de plus, frappe dès la moitié de la valeur demandée et à forces égales. |
| Débordé | Quand la flotte ennemie est plus forte, les vaisseaux passent avant les Cargos. |

Les forces se comparent en valeur pondérée par les points de vie : l'orbite n'a pas encore de triangle de vaisseaux (lot 6b), donc pas de table de contres comme `CombatModel` sur Terre.

### Les niveaux en orbite (`OrbitProfile.cs`)

| Niveau | Cargos | Docks | Flotte (pop) | Part de Frégates | 1re frappe | Valeur pour frapper | Avantage | Repli |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Facile | 3 | 1 | 6 | 50 % | minute 12 | 700 | aucun | jamais |
| Normal | 4 | 2 | 14 | 60 % | minute 8 | 1 400 | 1,1 | 0,5 |
| Difficile | 6 | 3 | 24 | 70 % | minute 5 | 1 700 | 1,25 | 0,7 |
| Basique | 3 | 1 | 6 | 50 % | dès le départ | 900 | aucun | jamais |

Comme sur Terre, aucun niveau ne reçoit de ressource en plus.
Le bot Basique, scripté, n'avait aucun module : il réutilise celui de l'escarmouche avec son propre profil, par un `BotContext` construit seulement quand la partie a une orbite.

### Les changements autour

- `SkirmishBot.Think` : sans Centre de gouvernement sur Terre, le bot joue encore l'orbite au lieu de ne plus rien faire ; avec, le module passe après l'économie et avant l'armée terrestre, pour que ses réserves (retour, Pas de tir) ne soient pas mangées par les unités.
- `ArmyModule` et `BasicBot.TrainArmy` ignorent les unités de livraison (Module, Capsule) : un retour est la décision du module de l'orbite.
- `ArmyModule` : sans ennemi sur Terre dans une partie à orbite, l'armée terrestre s'arrête à 30 de population.
  Sans cela, un bot Normal qui avait gagné la Terre reconstruisait son armée sans fin, n'avait plus de crédits pour sa flotte, et ne reprenait jamais l'orbite.
- Les achats du module passent par `PlayerState.CanAfford` (tous les stocks) en plus de la réserve du bot : quand le lot 6a ajoutera les ressources de l'orbite, le bot n'émettra pas d'ordre qu'il ne peut pas payer.

## Le bouclier d'arrivée (simulation, décision du coordinateur)

Le problème : quand un joueur A ne tient plus que l'orbite avec sa flotte et B ne tient plus que la Terre avec son armée, A revient par Capsule et l'armée de B tue le chantier ; B revient par Module et la flotte de A tue le Dock nu en une quarantaine de secondes.
Aucun réglage de bot ne casse la boucle : celui qui revient part toujours de zéro face à une force intacte.
Mesuré avant le bouclier : 3 parties sur 36 tournaient ainsi jusqu'à la fin des 45 minutes (graine 2 Normal contre Difficile : 15 retours de chaque côté).

Décision du coordinateur (option 2 de ma proposition), écrite dans `src/Sim/Simulation.ArrivalShield.cs` :

- Le Dock livré par un Module de station et le chantier de Centre de gouvernement livré par une Capsule ne prennent aucun dégât pendant 90 s (`Simulation.ArrivalShieldTicks`).
- Le bouclier tombe dès que le protégé attaque.
  Le Dock n'a pas d'arme, mais le Centre de gouvernement de la Capsule en a une : achevé vers 30 s par ses trois ouvriers, il tire seul sur le premier ennemi à 7 cases et perd alors son bouclier (test `A_finished_government_loses_its_shield_at_its_first_shot`).
- Une unité ne prend jamais une entité protégée pour cible et cesse de tirer sur elle (`FindNearestEnemy` et `EngageTarget`) : sans cela, des vaisseaux posés près d'un Dock protégé tiraient 90 s dans le vide.
- Le Dock d'ouverture par le Projet planétaire n'en a pas : les deux joueurs arrivent de la même façon.
- `Entity.ShieldUntilTick` entre dans l'empreinte d'état, seulement quand la partie compte plus d'une carte, comme les autres champs de l'âge 2 : l'empreinte d'une partie d'âge 1 ne change pas.
- Crochet unique : la première ligne de `DealDamage`.
  Les inondations ne touchent ni les Centres de gouvernement ni l'orbite, et la suppression par son propriétaire reste possible.

Côté bots, une frappe ne vise pas un Dock protégé : tirer dessus ne fait rien et garerait la flotte devant la porte adverse.

### Mesure des boucles, départ « Orbite », 36 parties de 45 min (6 graines par affrontement)

| Version | Parties sans fin hors Facile contre Facile | Dont boucles de retours entre deux cartes |
| --- | --- | --- |
| Module des bots seul, sans bouclier | 3 sur 30 | 3 |
| Avec le bouclier | 2 sur 30 | 2 (Normal contre Difficile) |
| Plus la garde terrestre de 30 pop | 2 sur 30 | 2 |
| Plus « pas de frappe sur un Dock protégé », « vaisseaux avant Cargos quand débordé » et la poursuite reconnue dès que l'ennemi n'a plus qu'un chantier sur Terre | 0 sur 30 | 0 |

Le bouclier seul ne suffisait pas : il fallait aussi que le bot qui revient s'en serve pour former des vaisseaux, et que le plus riche y mette ses crédits.

## Mesures finales

Toutes avec `dotnet run --project src/Headless -c Release -- --series easy,normal,hard --games 10`, nations `usa` contre `china`, côtés alternés d'une graine à l'autre.
Sorties complètes dans `/private/tmp/claude-501/s/587528500821/scratchpad/lot7b/final-*.txt` (dossier temporaire de l'agent).

### Départ « Orbite » (`--scenario orbite --max-age 2 --minutes 45`)

| Affrontement | Victoires A / B / nuls | Durée moyenne [min, max] | Victoires du siège 0 | Dernière carte du vaincu |
| --- | --- | --- | --- | --- |
| Facile contre Facile | 0 / 0 / 10 | - | - | - |
| Facile contre Normal | 0 / 10 / 0 | 15,1 [14,2 ; 15,6] | 5/10 | Orbite 9, Terre 1 |
| Facile contre Difficile | 0 / 10 / 0 | 14,2 [13,4 ; 16,0] | 5/10 | Orbite 7, Terre 2, les deux 1 |
| Normal contre Normal | 5 / 4 / 1 | 25,6 [17,2 ; 42,3] | 5/9 | Orbite 6, Terre 3 |
| Normal contre Difficile | 2 / 8 / 0 | 19,3 [14,3 ; 35,7] | 3/10 | Orbite 4, Terre 6 |
| Difficile contre Difficile | 7 / 3 / 0 | 21,9 [12,0 ; 44,8] | 6/10 | Orbite 4, Terre 6 |

- Taux de fin de partie : 49 sur 60, et 49 sur 50 hors Facile contre Facile.
- « Dernière carte du vaincu » : la carte qu'il tenait encore juste avant sa défaite ; « Orbite » veut dire que la partie s'est jouée sur les deux cartes, la Terre étant tombée d'abord.
- Le nul de Normal contre Normal (graine 10) : chacun tient encore ses deux cartes à 45 minutes, pas une boucle.
- Le plus long Difficile contre Difficile (44,8 min, graine 6) a fini : trois pertes et reprises de l'orbite avant que le bouclier ne permette au plus riche de s'y installer.

### Fin de l'âge 1 avec l'âge 2 ouvert (`--scenario fin-age1 --max-age 2 --minutes 60`)

| Affrontement | Victoires A / B / nuls | Durée moyenne [min, max] | Victoires du siège 0 |
| --- | --- | --- | --- |
| Facile contre Facile | 0 / 1 / 9 | 55,2 | 1/1 |
| Facile contre Normal | 0 / 10 / 0 | 14,4 [13,8 ; 15,2] | 5/10 |
| Facile contre Difficile | 0 / 10 / 0 | 13,0 [12,8 ; 13,4] | 5/10 |
| Normal contre Normal | 7 / 3 / 0 | 17,0 [16,3 ; 19,3] | 6/10 |
| Normal contre Difficile | 2 / 8 / 0 | 9,4 [4,9 ; 17,9] | 5/10 |
| Difficile contre Difficile | 10 / 0 / 0 | 9,7 [5,2 ; 15,1] | 5/10 |

- Le Projet de « fin-age1 » s'achève à 3 minutes ; Normal et Difficile abattent souvent le Centre spatial adverse avant, et celui qui n'a pas ouvert l'orbite tombe avec la Terre (« Terre » 10 fois sur 10 dans ces affrontements).
- Les « 10 / 0 » de Difficile contre Difficile viennent de la graine paire, qui donne le même côté au même siège : le siège 0 gagne 5 fois sur 10, l'équité des coins tient.

### Profils éthiques sur le départ « Orbite » (6 graines, 45 min)

Toutes les combinaisons de Normal et Difficile, vertueux et prédateur, finissent 54 fois sur 60.
Les nuls : 3 sur 6 en Normal vertueux contre lui-même, 1 en Normal prédateur contre Difficile prédateur, 1 en Difficile vertueux contre lui-même.
Normal vertueux bat Normal prédateur 6 fois sur 6 et Difficile prédateur 6 fois sur 6 : l'écart vertueux-prédateur déjà vu à l'âge 1 (`rapport-ia-2.md`, section 6) se retrouve ici, plus marqué ; à regarder avec les ressources du lot 6a.

### Facile contre Facile

- Il ne finit pas sur les départs d'âge 2 : 0 sur 10 sur « Orbite » en 45 min, 0 sur 4 en 80 min, 1 sur 10 sur « fin-age1 » en 60 min.
- À l'âge 1, ce duel finissait surtout par un Projet planétaire (`rapport-ia-2.md`) ; à l'âge 2, le Projet ouvre l'orbite au lieu de gagner, et la victoire de l'âge 2 (Premier Pétale, lot 6c) n'existe pas encore.
- Ses vagues terrestres restent petites, c'est ce qui le garde battable : je ne les ai pas grossies.
- En orbite, Facile frappe et perd des Docks des deux côtés (156 frappes sur 10 parties), sans jamais enlever la Terre.

## Une partie d'âge 1 ne change pas

Les mesures ont été faites avec un binaire de `main` figé avant toute modification, puis avec la branche.

| Commande | Résultat |
| --- | --- |
| `--series easy,normal,hard --games 10 --minutes 45` | sortie identique ligne à ligne, hors lignes de temps de calcul (60 empreintes) |
| `--series easy,normal,hard --games 6 --minutes 45 --seed 100` | identique (36 empreintes) |
| `--teams 2v2 --games 4 --minutes 40` | identique |
| `--perf --seed 1 --minutes 30` | match `ab62eadf1b09ae74`, mêlée `7b6e9a3076db61db`, inchangés |
| `ReferenceReplayTests` | passent sans régénération |

Le module de l'orbite ne fait rien sans carte orbitale, les deux filtres d'unités de livraison ne touchent que des bâtiments qu'un bot d'âge 1 ne bâtit pas, et le bouclier n'entre dans l'empreinte qu'à partir de deux cartes.

## Lot 8 : outils headless

- `--max-age 2` passe partout : `--series`, `--bots`, le mode par défaut, `--save-bench`, `--perf`.
  Au-delà de l'âge 1, une partie prend deux joueurs (l'orbite a deux départs) : `--teams` et `--bots` à plus de deux sièges s'arrêtent avec un message (« --max-age 2 : 2 joueurs au plus (4 demandés) ») au lieu d'une trace d'appel.
- `--series` : deux sections nouvelles quand la partie a plusieurs cartes.
  - Par affrontement : fins (conquête, planétaire, temps écoulé), dernière carte du vaincu, pertes et reprises de chaque carte, frappes sur un Dock.
  - Par partie : le vainqueur et la durée, les cartes tenues par chacun à la fin, et chaque perte ou entrée de carte avec son heure (« -Terre 15m14 +Terre 19m48 »).
  - Une partie d'âge 1 n'affiche rien de plus.
- `--perf` : avec `--max-age 2`, le match se joue à deux bots Difficile depuis le `--scenario` donné ; un troisième cas, « deux cartes pleines », lance en même temps une mêlée de 2 x 120 de population sur Terre et deux flottes de 40 Frégates et 40 Chasseurs qui se cherchent autour du globe, avec l'empreinte finale.

| Cas `--perf` | Moyenne par tick | p99 | Pire tick | Empreinte |
| --- | --- | --- | --- | --- |
| Match 4 x Difficile, âge 1 (inchangé) | 0,109 ms | 0,39 ms | 7,95 ms | `ab62eadf1b09ae74` |
| Match 2 x Difficile, départ « Orbite », 22 min 35 | 0,075 ms (bots 0,025) | 0,39 ms | 5,79 ms | `a9d41ddce95c6202` |
| Deux cartes pleines, 120 s | 0,037 ms | 0,15 ms | 12,87 ms | `4aee25c0956307c6` |

- La deuxième carte ne coûte rien de mesurable en moyenne ; le pire tick des deux cartes pleines est le premier ordre, 160 vaisseaux qui cherchent un chemin autour du globe au même tick.
- La première version du module donnait un pire tick de 36 ms et 131 ticks au-delà de 5 ms sur une partie Difficile contre Difficile (`--bots hard,hard`, graine 1) ; la version finale, mesurée par `--perf`, n'en a plus qu'un. Je n'ai pas isolé laquelle des corrections suivantes l'explique (hypothèse : moins de frappes vers un Dock à l'autre bout du globe).

## Tests

- `src/Sim.Tests/ArrivalShieldTests.cs` (6 cas) : le Dock d'un Module et le chantier d'une Capsule ne prennent aucun dégât ; le Dock d'ouverture en prend ; le bouclier tombe après 90 s, et dès que le protégé attaque ; il entre dans l'empreinte.
- `src/Sim.Tests/SkirmishBotTests.cs`, départ « Orbite » :
  - Difficile contre Difficile se termine avant 35 minutes, après la chute d'une première carte (graine 3, fin à 17 min) ;
  - Difficile bat Facile ;
  - un bot qui perd son Dock bâtit un Pas de tir et revient en orbite par un Module ;
  - un bot qui perd la Terre revient par une Capsule et y rebâtit un Centre de gouvernement achevé.
- `src/Sim.Tests/BotOrbitTests.cs`, les quatre niveaux : chaque ordre ne porte que des entités d'une seule carte, sa cible est sur cette carte, un chantier est sur la carte de son bâtisseur, et les bots donnent bien des ordres en orbite.

## Vérifications de « fini »

- `dotnet build Kardashev.slnx` (Debug et Release) et `dotnet build game/Game.csproj` : 0 avertissement, 0 erreur.
- `dotnet test Kardashev.slnx` : Sim 274 réussis et 2 ignorés, Net 63 réussis.
- `--selftest` : 170/170 en 1600 x 900 et en 1280 x 720 ; capture regardée (le client n'est pas modifié).
- Revue adverse : voir la section suivante.

## Revue adverse

Rapport du sous-agent : `_sessions/2026-12-07-rts-futuriste-mvp/revue-age2-lot7b.md`, sur le commit `b5bf5fc`.
Aucun constat bloquant ; quatre importants, tous traités.

### Corrigés

- Unités bloquées sur une entité protégée : `FindNearestEnemy` l'ignore et `EngageTarget` renvoie faux, donc l'unité reprend sa route ou une autre cible.
  Test `Units_ignore_a_shielded_dock_until_the_shield_falls` : une Frégate posée près d'un Dock protégé ne le vise pas, puis l'attaque à la chute du bouclier.
  Rien n'est jamais protégé à l'âge 1, les empreintes d'âge 1 restent identiques (voir plus bas).
- Le Centre de gouvernement de la Capsule perd son bouclier à son premier tir : je garde la règle telle que décidée (« tombe dès que le protégé attaque »), je corrige le commentaire et ce rapport, et j'ajoute le test du vrai cas.
  C'est une décision à confirmer par Hugo (voir « Décisions »).
- Filtre « pas de frappe sur un Dock protégé » et garde terrestre de 30 de population : chacun a maintenant son test de scénario, et chaque test échoue quand on retire le réglage (mutation vérifiée pour la garde : 62 de population au lieu de 20 à 50).
  `The_fleet_does_not_strike_a_shielded_dock` (protégé : 0 frappe ; non protégé : au moins une) et `Without_an_enemy_on_the_earth_the_land_army_stops_at_a_guard` (sans ennemi sur Terre : 20 à 50 ; avec : plus de 60).
- Documentation : ce rapport est commité et `plan-technique-age2.md` section 3.7 décrit le bouclier comme seule règle d'arrivée.
- Mineurs corrigés : `BasicBot.OrbitDifficulty` retiré (inutilisé) ; `ReturnToEarth` prend le premier Dock achevé et libre ; la base de la flotte, de l'expansion et du dépôt des Cargos est le premier Dock achevé (jamais un chantier) ; commentaires d'`Expand` et de `FrigateShare` corrigés ; la ligne `--max-age` de `SkirmishTools.cs` remise à la fin de la description.

### Écartés, avec la raison

- `StateDump` ne montre pas le bouclier : `src/Net` est hors de mon périmètre, à faire au lot 5b ou par l'intégrateur (une ligne).
- `BasicBot` dépense avant le module d'orbite et ignore ses réserves : la sonde du relecteur montre que ses retours aboutissent quand même ; le niveau Basique n'a pas d'enjeu d'équilibrage.
- `IsWarship` ignorera les Plateformes de défense immobiles et `BotContext.Value` ne compte pas les ressources d'âge 2 : à reprendre aux lots 6a et 6b, quand ces contenus existent.
- `DockSpot` peut tester environ 2 300 cases quand il n'y a plus de place : négligeable mesuré (0,08 ms par pas en moyenne sur une partie d'orbite).
- `--perf --scenario X` suit maintenant le scénario aussi à l'âge 1 : voulu, c'est ce que demande l'option ; sans effet par défaut.
- `PrintMaps` suppose un joueur par équipe : vrai tant que l'âge 2 refuse plus de deux joueurs (`SeatsError`).

### Mesures après corrections

- Âge 1 : séries (60 et 36 parties), `--teams 2v2` et `--perf` identiques à `main` à l'empreinte près.
- Départ « Orbite » : mêmes résultats à une partie près (Normal contre Normal : une reprise d'orbite de moins) ; 0 boucle infinie.
- fin-age1 avec `--max-age 2` : identique ; profils : identiques sauf une durée.
- `--selftest` 170/170 en 1600x900 et 1280x720.

## Ce qui reste

- Lot 5b : afficher le bouclier d'arrivée (une bulle sur le Dock ou le chantier, et le temps restant dans le panneau de sélection) ; `Simulation.IsShielded` et `Entity.ShieldUntilTick` donnent tout.
- `StateDump` (`src/Net/Diagnostics`) ne montre pas encore `ShieldUntilTick` : hors de mon périmètre, une ligne à ajouter.
- Après la fusion du lot 6a : `EnergyPlanner.PowerPlant` prendra l'Étoile captive, qui se paie en ressources de l'âge 2 ; la filtrer dans les bots (convenu avec le coordinateur), et recaler les coûts de l'orbite dans `OrbitProfile` (valeurs pour frapper) puisque Cargos, Frégates et Docks changent de ressources.
- Lot 6b : quand le triangle de vaisseaux existe, donner à l'orbite une table de contres comme `CombatModel`.
- Lot 6c : la victoire de l'âge 2 donnera une fin à Facile contre Facile.

## Décisions à remonter à Hugo

- Le bouclier d'arrivée de 90 s, décidé par le coordinateur pour casser les boucles de retours : à confirmer, et à rendre visible au lot 5b.
- Le Centre de gouvernement livré par Capsule tire seul une fois achevé (vers 30 s) et perd alors son bouclier : garder la règle telle quelle (le bouclier couvre surtout le chantier), ou ne faire tomber le bouclier que sur une attaque d'unité ?
- Facile contre Facile ne finit pas à l'âge 2 tant que la victoire du lot 6c n'existe pas : acceptable, ou faut-il un garde-fou de durée ?
- L'écart vertueux-prédateur se creuse sur le départ « Orbite » (Normal vertueux gagne 12 parties sur 12 contre un prédateur) : à revoir avec le contenu de l'âge 2.
