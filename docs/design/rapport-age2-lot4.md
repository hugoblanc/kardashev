# Rapport : lot 4 de l'âge 2 (ouvrir l'orbite, la tenir, la perdre, y revenir)

Rapport du 8 décembre 2026, branche de l'agent, sur `main` au commit `316277b` (lots 0, 1, 2, 3 et 7a fusionnés).
Le plan suivi est `plan-technique-age2.md`, section 12, lot 4, avec les sections 3.6, 3.7, 3.8 et 4.1 ; le contenu vient de `design-age2-planetaire.md`.

## En bref

- Avec `MaxAge` 2, le Projet planétaire achevé n'est plus une victoire : il ouvre l'orbite au joueur, une seule fois, avec un Dock orbital, deux Cargos et 200 Matériaux.
- Avec `MaxAge` 1 (le défaut), le Projet gagne comme avant, et une partie d'âge 1 ne change pas : les replays de référence passent sans régénération et une série de 18 parties de bots donne exactement les mêmes résultats que `main`.
- Chaque joueur tient un ensemble de cartes (`EnteredTheatres`) ; perdre l'ancre d'une carte (Centre de gouvernement sur Terre, Dock en orbite) fait perdre cette carte et tout ce qu'on y avait, et seul celui qui perd toutes ses cartes est éliminé.
- Un joueur qui n'est jamais entré en orbite ne tient que la Terre : il est éliminé par la seule perte de son Centre de gouvernement, comme en âge 1.
- On revient sur une carte perdue en produisant depuis l'autre : un Module de station (depuis un nouveau Pas de tir sur Terre) rend un Dock, une Capsule de retour (depuis le Dock) rend un chantier de Centre de gouvernement et trois ouvriers.
- Un lancement de satellite réussi pose une Constellation en orbite si le joueur y est.
- La population et le réseau électrique se comptent carte par carte ; les stocks de ressources restent nationaux.
- Un ordre qui mélange des unités de deux cartes n'agit que sur la carte de l'unité au plus petit identifiant.
- Les événements de la simulation portent la carte où ils ont lieu (-1 pour un événement national).
- Nouveau point de départ « Orbite », qui exige l'âge 2 : les deux joueurs démarrent avec le Projet achevé et l'orbite ouverte.
- Les bots ne jouent pas en orbite (lot 7b), mais ils ne plantent pas, ne désynchronisent pas, et cessent d'épargner pour un Projet déjà achevé.
- Un seul changement dans `game/` : le menu garde l'âge 2 et le point de départ « Orbite » grisés tant que le client ne sait pas afficher l'orbite (lot 5a).

## Ouvrir l'orbite (section 3.8)

- `CompletePlanetary` émet `PlanetaryProjectCompleted` ; si `MaxAge` vaut 1, la partie est gagnée comme avant, sinon `PlanetaryDone` passe à vrai et `OpenOrbit` pose le Dock dans la zone de départ du joueur, deux Cargos et 200 Matériaux (`OrbitArrivalCargos`, `OrbitArrivalMaterials`, valeurs provisoires du contenu).
- `PlanetaryActive` vaut faux dès que le Projet est achevé : tous ses lecteurs (bots, HUD, guide de progression, rendu du Centre spatial) cessent donc d'attendre une fin qui ne viendra plus, sans changer leur code.
- Relancer le Projet est refusé avec « Projet déjà achevé ».
- La carte orbitale est créée au début de toute partie dont `MaxAge` dépasse 1, avant le point de départ, pour que les index de cartes soient fixés dès le tick 0.
- `MaxSupportedAge` passe à 2.
- Une partie au-delà de l'âge 1 accepte deux joueurs au plus, comme le demande le plan (l'orbite n'a que deux sièges) ; `MatchSetup.Validate` refuse aussi un point de départ qui exige un âge plus élevé que `MaxAge`.
- Le point de départ `orbite` exige aussi la victoire par le Projet planétaire, puisque c'est elle qui ouvre l'orbite ; il reprend `fin-age1` avec un stock de 1 000 Nourriture, 2 000 Matériaux et 1 500 Crédits, sans Projet en cours, et ouvre l'orbite des deux joueurs dès le tick 0.

## Tenir et perdre une carte

- `PlayerState.EnteredTheatres` est un masque de bits des cartes tenues (la Terre au départ) ; `InTheatre(index)` le lit.
- À chaque pas, `CheckVictory` calcule les cartes où le joueur a encore une ancre vivante (`TheatreDef.AnchorDef`) ; une carte tenue sans ancre est perdue.
- Si toutes les cartes tenues sont perdues au même pas, le joueur est éliminé (`Defeat`), comme avant.
- Sinon, `LeaveTheatre` retire la carte, émet `TheatreLost` et tue tout ce que le joueur y avait, avec un `EntityDied` par entité et les unités comptées comme perdues : une base sans ancre n'a plus de sens, et un vaisseau orphelin n'aurait plus de « chez soi ».
- La fin de partie (un seul camp restant) ne change pas.
- `MaxTheatres` vaut 31, la taille du masque ; `AddTheatre` le vérifie.
- Le masque et `PlanetaryDone` entrent dans l'empreinte d'état seulement quand la partie compte plus d'une carte, pour garder les empreintes de l'âge 1.

## Revenir (section 3.7)

| Production | Où | Coût provisoire | Durée | Effet |
| --- | --- | --- | --- | --- |
| Module de station | Pas de tir, sur Terre | 800 Matériaux, 600 Crédits | 120 s | Un Dock achevé dans la zone de départ orbitale |
| Capsule de retour | Dock orbital | 600 Matériaux, 400 Crédits | 90 s | Un chantier de Centre de gouvernement près du coin de départ terrestre, et trois ouvriers qui le bâtissent |

- Les deux sont des unités (`UnitDef.Delivers`) et non des technologies comme l'imaginait le plan : ajouter des technologies au contenu changerait l'empreinte de chaque partie d'âge 1, car les temps de recherche y sont hachés élément par élément.
- Une livraison ne crée pas d'unité : à la fin de la production, l'élément sort de la file et `Deliver` agit sur l'autre carte.
- Le Pas de tir est un nouveau bâtiment terrestre (400 Matériaux, 400 Crédits, 1 500 PV, exige le Centre spatial) : mettre le Module dans le Centre spatial l'aurait fait produire par les bots, qui lisent les productions de chaque bâtiment de façon générique.
- L'ordre est refusé avant tout paiement (`DeliveryBlocker`, public pour que le lot 5b l'affiche) si le Projet n'est pas achevé, si la carte cible n'est pas dans la partie, si le joueur tient déjà la carte cible, ou si la même livraison est déjà en production.
- Si la situation a changé pendant la production (carte reprise entre-temps, aucune place libre), la livraison est remboursée et `DeliveryFailed` est émis.
- Le site d'atterrissage est cherché en anneaux (24 au plus) autour du point visé, avec une case libre tout autour, pour qu'une base adverse construite sur l'ancien départ ne bloque pas le retour.
- La Capsule rend un chantier et non un Centre achevé : revenir sur Terre coûte encore le temps de le bâtir, pendant lequel la Terre est tenue (le chantier est une ancre).

## La Constellation

- Un lancement de satellite réussi pose une Constellation près du Dock si le joueur tient l'orbite ; sans orbite, rien n'apparaît.
- C'est une unité orbitale immobile et volante, de coût nul, de population nulle et de 80 PV, qui voit à 8 cases : une cible à défendre, pas une unité à commander.
- Les ordres ignorent les unités immobiles, donc une Constellation sélectionnée avec d'autres unités ne bloque rien.

## Population et énergie par carte (section 3.6)

- `PlayerState.Economies` tient une `MapEconomy` par carte : population utilisée et plafond, énergie produite et consommée par type.
- Les anciens champs du joueur (`PopUsed`, `PopCap`, `EnergyProduced`...) lisent maintenant la Terre, ce qui garde le client et les bots tels quels.
- Les revenus, la production et la recherche d'un bâtiment utilisent le ratio d'énergie de sa propre carte, et une unité ne sort que si la population de sa carte le permet.
- L'indice de Kardashev, l'exigence en MW du Projet et la part d'énergie propre font la somme sur toutes les cartes.
- Le Dock n'a pas encore de MW : `EnergyPlanner.PowerPlant` des bots choisirait sinon une centrale orbitale qu'ils ne savent pas bâtir.

## Ordres (section 4.1) et événements

- Un ordre portant des unités de plusieurs cartes ne garde que celles de la carte de l'unité au plus petit identifiant (les commandes sont triées) ; les autres sont ignorées, sans erreur.
- `SimEvent` gagne `Theatre` (-1 pour un événement national) et un troisième argument `C` ; l'aide `Emit` remplit la carte depuis l'entité, et tous les événements qui portent une entité passent par elle.
- Nouveaux événements : `TheatreOpened`, `TheatreLost`, `DeliveryFailed`.

## Les bots (suite du lot 7a)

- `PlanetaryPlan` traite un Projet achevé comme une partie sans victoire planétaire : ni épargne ni engagement, et l'armée reprend son rôle.
- Le reste tenait déjà : les bots ne lisent que la Terre (lot 7a), et `PlanetaryActive` faux après l'achèvement arrête la défense du Centre spatial.
- `BasicBot` n'est pas modifié : il ne thésaurise pas pour un Projet achevé.
- Une série Facile, Normal et Difficile de 18 parties donne les mêmes résultats avec et sans le lot, à l'âge 1.
- Sur le point de départ `orbite`, deux bots Difficile ne finissent pas la partie en 30 minutes, alors qu'ils se conquièrent en 15 minutes sur `fin-age1` : l'attaque détruit le Centre de gouvernement adverse, mais son Dock garde le joueur en vie, et les bots ne savent pas aller en orbite.
  C'est attendu tant que le lot 7b n'existe pas, mais une partie d'âge 2 contre un bot ne peut aujourd'hui être gagnée que si le joueur va détruire le Dock lui-même.

## Tests

`src/Sim.Tests/OrbitOpeningTests.cs` (18 cas) :

- le Projet gagne une partie d'âge 1 et ouvre l'orbite une seule fois au-delà (un seul Dock, `PlanetaryActive` faux, relance refusée) ;
- le point de départ `orbite` exige l'âge 2, et une partie au-delà de l'âge 1 refuse un troisième joueur ;
- perdre le Dock garde la Terre ; perdre la Terre garde l'orbite, et le Dock produit encore ;
- perdre les deux ancres élimine, au même pas comme l'une après l'autre ;
- un joueur jamais entré en orbite est éliminé par la seule perte de la Terre, et une partie d'âge 1 se perd comme avant ;
- un ordre mélangé n'agit que sur la carte de l'unité au plus petit identifiant, dans les deux sens ;
- population et énergie se comptent carte par carte ;
- le Module rend un Dock (refusé sans rien payer tant que le Dock tient, un seul à la fois, payé) ; la Capsule rend un chantier et trois ouvriers qui l'achèvent, même si le départ est occupé ;
- un retour sans place pour atterrir est remboursé ;
- perdre une carte compte les unités perdues et émet leur mort ;
- les retours exigent le Projet achevé ;
- un lancement pose une Constellation, qui ignore les ordres, et rien sans orbite ;
- les événements portent leur carte ;
- une partie avec ouverture, pertes et retours jouée deux fois donne la même empreinte.

`src/Sim.Tests/BotOrbitTests.cs` : les quatre niveaux de bot, sur le point de départ `orbite`, n'ordonnent et ne visent que la Terre, continuent de produire et de bâtir, et ne s'engagent pas pour un Projet achevé (Facile joue 26 minutes, au-delà de la minute 24 où il s'engagerait).

`src/Net.Tests/OrbitNetTests.cs` : deux machines en mémoire, réseau avec latence et désordre, jouent une partie d'âge 2 où un joueur ouvre l'orbite, donne un ordre mélangé, bâtit un Pas de tir, perd son Dock puis le reprend par un Module, perd sa Terre puis la reprend par une Capsule ; aucune désynchronisation, et le replay enregistré se vérifie jusqu'à la même empreinte.

Tests existants adaptés : `StateHashCoverageTests` (chaque champ du joueur vérifié en âge 1 et en âge 2, exemptions motivées, `MapEconomy` en lecture seule) et `ScenarioTests` (chaque point de départ démarre à son âge minimal).

## Une partie d'âge 1 ne change pas

- `ReferenceReplayTests` passe sans régénération.
- `--series easy,normal,hard --games 6 --minutes 45` donne une sortie identique ligne à ligne sur `main` et sur la branche, hors mesure de temps.
- La carte orbitale, le masque de cartes et `PlanetaryDone` n'existent dans l'empreinte que si la partie compte plus d'une carte.

## Vérifications

- `dotnet build Kardashev.slnx` et `dotnet build game/Game.csproj` : 0 avertissement, 0 erreur.
- `dotnet test Kardashev.slnx` : Sim.Tests 264 réussis et 2 ignorés (mesures), Net.Tests 63 réussis.
- `--selftest` : 127/127 en 1600x900 et en 1280x720 ; `--endcheck` et `--teamcheck` OK ; chaque capture regardée, rien d'anormal, y compris la page de menu avec l'âge 2 grisé.
- Mutations : sans le remboursement d'un retour, sans le comptage des pertes, ou sans l'arrêt de l'engagement des bots pour un Projet achevé, un test échoue.

## Changement dans le client

- `game/scripts/Ui/MatchSetupPanel.cs` : une constante `ClientMaxAge = 1` remplace `MatchSetup.MaxSupportedAge` dans le choix de l'âge, et grise les points de départ qui exigent un âge plus élevé (« Orbite ») ; le lot 5a n'a qu'à la passer à `MatchSetup.MaxSupportedAge`.
- Sans elle, le menu proposait l'âge 2 alors que `WorldView` dessine toutes les entités sur une seule carte : le Dock et les Cargos seraient apparus sur la Terre.
- Restent pour le lot 5b :
  - le panneau du gouvernement dit encore « victoire dans » pendant un Projet qui ouvrira l'orbite.
  - le Pas de tir, le Module, la Capsule et la Constellation n'ont pas de case dans `CommandGrid`.

## Revue adverse

Un sous-agent a relu le diff avec le plan, le design et les rapports des lots précédents ; son rapport est dans `_sessions/2026-12-07-rts-futuriste-mvp/revue-age2-lot4.md`.
Il ne trouve ni faille de déterminisme ni moyen de tricher par commande, et l'âge 1 ne change pas.

Corrigés :

- M1, le menu proposait l'âge 2 sans que le client sache l'afficher : âge 2 et « Orbite » grisés côté client.
- N1, perdre une carte ne laissait aucune trace : `EntityDied` et `UnitsLost` dans `LeaveTheatre`, avec un test.
- N2, le test de couverture de l'empreinte ne vérifiait plus l'âge 1 : il tourne en âge 1 et en âge 2.
- N3, le remboursement d'un retour sans place n'était pas testé : test ajouté, et vérifié par mutation.
- N4, un test lisait les Crédits sans les comparer : il compare maintenant les Matériaux, exactement.
- m2, « Orbite » avec la victoire planétaire désactivée : refusé par `MatchSetup.Validate`.
- m3, commentaire faux de `SandboxAddOrbit` : corrigé.
- m4, `StateDump` ne montrait que la Terre : population et énergie de chaque carte.
- m6, le mode console plantait sur `--scenario orbite` sans `--max-age 2` : message clair ; `CLAUDE.md` mentionne `orbite`.
- m7, tests lâches : comparaison exacte des bâtiments terrestres, assertion vide retirée.
- m8, instance statique partagée de `MapEconomy` : une nouvelle instance à chaque lecture d'une carte pas encore dimensionnée.

Écartés :

- m1, le Pas de tir constructible en âge 1 : il n'a pas de case dans le client, ne produit rien d'utile sans Projet achevé, et reste déterministe ; un client tricheur n'y gagne rien.
- m5, les textes « victoire » du panneau de gouvernement en âge 2 : invisibles tant que l'âge 2 est grisé, à reprendre au lot 5b.
- m7, test d'un lancement par un joueur qui a perdu son Dock : couvert par le cas « sans orbite, rien n'apparaît », qui passe par le même test `InTheatre`.
- m6, l'âge 2 avec des équipes en console : `MatchSetup.Validate` le refuse déjà avec un message ; seule la trace d'appel est en trop.

## Ce qui reste pour les lots suivants

- Lot 5a et 5b : afficher l'orbite puis lever `ClientMaxAge`, les cases des nouvelles productions, `DeliveryBlocker` dans les infobulles, le texte du Projet selon `MaxAge`.
- Lot 7b : les bots en orbite, sans quoi une partie d'âge 2 contre un bot ne se termine que si le joueur détruit le Dock adverse.
- Régler les coûts et durées provisoires du Pas de tir, du Module, de la Capsule et de l'arrivée en orbite.

## Décisions à remonter à Hugo

- Un garde-fou de durée pour les parties d'âge 2 contre des bots, tant qu'ils ne vont pas en orbite : un joueur qui ne garde que son Dock reste en vie sans fin.
- Le Module et la Capsule sont des productions et non des technologies, et le Module sort d'un nouveau bâtiment, le Pas de tir : à confirmer, ou à remplacer quand l'arbre technologique de l'âge 2 existera.
- Perdre une carte détruit tout ce qu'on y avait : c'est la lecture stricte du plan, plus dure qu'une simple perte de contrôle.
- L'âge 2 est grisé dans le menu par une constante du client (`ClientMaxAge`) : le lot 5a ou l'intégrateur la lève quand l'orbite s'affiche.
