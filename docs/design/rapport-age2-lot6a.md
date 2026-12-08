# Rapport du lot 6a de l'âge 2 : les ressources

Lot 6a de `plan-technique-age2.md` : les quatre stocks de l'âge 2, les bâtiments qui les produisent, la charge thermique et les coûts définitifs de l'orbite.

## Ce qui est livré

### Les stocks

`Cost` (`src/Sim/Content/Defs.cs`) porte sept montants : Nourriture, Matériaux, Crédits, puis Calcul, Matériaux avancés, Masse orbitale et Hélium-3.
Les quatre nouveaux ont des valeurs par défaut à zéro, donc toutes les définitions de l'âge 1 s'écrivent et se lisent comme avant.
`Cost.Kinds` liste les sept, et `PlayerState.CanAfford`, `Pay` et `Refund` les parcourent ; `Pay` et `Refund` sautent les montants nuls.
`PlayerState` porte les quatre stocks, nationaux comme les trois premiers : l'énergie et la population restent par carte (lot 4).
`PlayerState.Age` vaut 2 dès que le Projet planétaire est achevé.

### Les bâtiments

`BuildingDef` gagne `Age`, `ConsumesPerMinute`, `ProducesPerMinute` et `UnfueledEnergyPercent`.
`Simulation.MeetsRequirements` refuse un bâtiment dont l'âge dépasse celui du joueur, : c'est le contrôle de tout ordre de construction.
Les convertisseurs tournent à chaque tick, au rythme du réseau de leur carte (`EnergyRatio`), et seulement si tous leurs intrants sont là (`Simulation.Age2Economy.cs`).
Une centrale qui brûle un combustible tourne à plein régime, quel que soit le réseau.

| Bâtiment | Coût | Énergie | Flux par minute à plein régime |
| --- | --- | --- | --- |
| Nanofabrique | 400 Matériaux, 200 Crédits | -20 MW | 240 Crédits en 120 Matériaux avancés (240 Matériaux avant le lot 7c : les Matériaux de la carte s'épuisaient, voir `rapport-age2-lot7c.md`) |
| Pas de tir | 300 Crédits, 300 Mat. avancés | -20 MW | 60 Mat. avancés en 60 Masse orbitale |
| Datacité | 200 Crédits, 300 Mat. avancés | -60 MW | 60 Calcul ; émet 3 millièmes de degré par minute |
| Étoile captive | 300 Crédits, 600 Mat. avancés | +400 MW | brûle 6 Hélium-3 ; sans lui, 200 MW seulement |

Les quatre sont des bâtiments terrestres d'âge 2 (`GameContent.Age2Economy.cs` ; le Pas de tir reste dans `GameContent.Age2Orbit.cs`, où le lot 4 l'avait posé).
Le Dock de l'orbite reçoit désormais les Matériaux avancés (astéroïdes) et l'Hélium-3 (régolithe lunaire), apportés par les Cargos.
Un bâtiment payé en Matériaux avancés se répare en Matériaux avancés, à moitié prix comme les Matériaux de l'âge 1.

### La charge thermique

À partir de l'âge 2, chaque tranche pleine de 100 MW produite sur la Terre ajoute 2 millièmes de degré par minute au Climat (`ThermalLoadMilliDegPer100Mw`).
Elle compte aussi dans les émissions du joueur, donc dans sa part de responsabilité climatique.
Les MW produits en orbite ne comptent pas : c'est la raison d'y mettre ses centrales, comme le dit le design.
`Simulation.ThermalLoad(joueur)` donne la valeur, lue par le client et par le headless.

### Les coûts de l'orbite

| Élément | Coût |
| --- | --- |
| Cargo | 40 Masse orbitale, 30 Mat. avancés |
| Chasseur | 60 Masse, 60 Mat. avancés |
| Frégate | 120 Masse, 120 Mat. avancés |
| Dock orbital | 600 Masse, 400 Mat. avancés |
| Module de station | 400 Masse, 300 Mat. avancés |
| Capsule de retour | 400 Mat. avancés, 100 Hélium-3 |

À l'ouverture de l'orbite, le joueur reçoit `OrbitArrivalStock` (100 Mat. avancés, 200 Masse orbitale), qui remplace `OrbitArrivalMaterials` du lot 4 : de quoi un premier Cargo et un Chasseur avant que le Pas de tir ne tourne.

### Le client

Ajouts localisés, pour ne pas croiser le lot 5b :

- `game/scripts/Ui/StockStyle.cs` (nouveau) : nom et couleur de chaque stock, partagés par les coûts, la barre du haut et les infobulles.
- `Texts.CostText`, `Hud.ShortCost`, `SystemsInfo.Missing` et `Texts.Resource` parcourent les sept stocks.
- `game/scripts/Ui/Hud.Age2Stocks.cs` (nouveau) : une troisième rangée de la barre du haut (Calcul, Mat. avancés, Masse orbitale, Hélium-3), visible seulement à l'âge 2 ; ce qui pend sous la barre suit sa vraie hauteur.
- Une deuxième page de construction : en âge 2, sur la Terre, la case 17 (touche N) ouvre la page « II » des quatre bâtiments d'âge 2, et la même case ramène à la première page.
  En âge 1, la grille ne change pas d'un pixel ; c'est voulu, car un bâtiment posé en case 11 prenait la touche H au Centre de gouvernement et cassait 16 vérifications du self-test.
- L'infobulle de construction dit ce que le bâtiment transforme ; les bâtiments d'âge 2 n'apparaissent qu'une fois l'âge 2 atteint.
- Le survol de réparation affiche aussi les Matériaux avancés.

Le headless affiche une ligne `age2:` par joueur dans son état minute par minute (`src/Headless/Program.cs`).

## L'âge 1 est inchangé

Les replays de référence (`ReferenceReplayTests`) passent sans régénération : même empreinte à chaque tick enregistré.
Deux raisons.
Les nouveaux états (quatre stocks, `Entity.Theatre`, les montants d'âge 2 de `ResearchPaid`) n'entrent dans l'empreinte que si la partie a plus d'une carte, ce qui n'arrive jamais à l'âge 1.
Les nouvelles définitions sont ajoutées en fin de contenu, donc aucun index de bâtiment ou d'unité ne bouge, et aucune technologie n'est ajoutée (chaque technologie entre dans l'empreinte, même à l'âge 1).
L'empreinte du contenu (`ContentFingerprint`) change, c'est attendu : deux clients de versions différentes ne doivent pas jouer ensemble.
Un test vérifie qu'une partie d'âge 1 ne voit jamais l'économie de l'âge 2 (stocks nuls, aucune charge thermique, bâtiments refusés).

## Les tests

`src/Sim.Tests/Age2EconomyTests.cs`, treize cas :

- chaque bâtiment d'âge 2 est refusé avant le Projet et constructible au départ orbite ;
- une partie d'âge 1 ne voit jamais l'économie de l'âge 2 ;
- la Nanofabrique convertit à son rythme et s'arrête sans Matériaux ;
- le Pas de tir lance la Masse à son rythme ;
- la Datacité calcule au rythme de son réseau (20 par minute à un tiers, 60 à plein) et réchauffe le Climat de son émission plus la charge thermique ;
- l'Étoile captive donne 400 MW avec Hélium-3, 200 sans, et brûle 1 Hélium-3 toutes les 10 secondes ;
- un Cargo rapporte l'Hélium-3 du régolithe au Dock ;
- la charge thermique est exacte (420 MW sur la Terre : 8 millièmes de degré par minute), ne compte pas l'orbite et vaut zéro avant l'âge 2 ;
- un Dock se répare en Matériaux avancés ;
- une partie d'âge 2 rejouée deux fois donne la même empreinte.

Les tests d'orbite des lots 3 et 4 sont adaptés aux nouveaux coûts.

## L'équilibre, mesuré avec les bots

Les bots ne jouent pas encore l'âge 2 (lot 7b, autre agent).
`src/Sim.Tests/Age2EconomyBotTests.cs` fait jouer de vrais bots, et par-dessus, pour chaque joueur, un petit script qui ne passe que par des `Command` : deux Nanofabriques, un Pas de tir, une Étoile captive, une Datacité, un Cargo sur un astéroïde et un sur la Lune, puis des Frégates.
Départ orbite, `MaxAge = 2`, quinze minutes, graine 1 en Normal et graine 4 en Difficile.

Graine 1, Normal, joueur 0 (le joueur 1 est très proche, la graine 4 en Difficile aussi) :

| Minute | Matériaux | Mat. av. | Masse | Hélium-3 | Calcul | MW Terre | Charge (m°/min) | Frégates | Climat |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 335 | 208 | 200 | 0 | 0 | 425 | 8 | 0 | 1,32 |
| 3 | 15 | 345 | 266 | 40 | 0 | 425 | 8 | 0 | 1,35 |
| 5 | 27 | 162 | 386 | 78 | 0 | 1053 | 20 | 0 | 1,39 |
| 7 | 165 | 108 | 386 | 107 | 44 | 1053 | 20 | 1 | 1,47 |
| 9 | 964 | 45 | 26 | 135 | 164 | 1243 | 24 | 4 | 1,58 |
| 11 | 1482 | 445 | 146 | 163 | 284 | 1243 | 24 | 4 | 1,68 |
| 13 | 2526 | 865 | 266 | 171 | 404 | 1243 | 24 | 4 | 1,79 |
| 15 | 2551 | 1286 | 386 | 199 | 524 | 1243 | 24 | 4 | 1,90 |

Ce que la mesure montre :

- La chaîne tourne de bout en bout : Matériaux, Matériaux avancés, Masse, Hélium-3 brûlé par l'Étoile, Calcul, puis Frégates payées en Masse et Matériaux avancés.
- Les premières minutes, les Nanofabriques manquent de Matériaux, car les bots dépensent tout ; elles rattrapent ensuite.
- L'Étoile captive est debout vers la minute 5, la Datacité vers la minute 7, et quatre Frégates par joueur sont payées à la minute 9.
- Les Frégates s'arrêtent à quatre par joueur, puis la Masse et les Matériaux avancés s'entassent ; le script de mesure ne fait rien d'autre, et la limite de quatre vient probablement de la population de l'orbite (déduction, non vérifiée).
- L'Étoile captive double le réseau terrestre (de 623 à 1 243 MW), et avec lui la charge thermique (24 millièmes de degré par minute et par joueur).
- Le Climat monte de 1,3 à 1,9 °C en quinze minutes ; sur les dernières minutes, presque toute la hausse (54 millièmes par minute) vient de la charge thermique des deux joueurs (48 millièmes).
- En Difficile, graine 4, les deux joueurs gardent leur base ; le test ne vérifie de toute façon les bâtiments d'âge 2 que des joueurs encore présents sur la Terre, car avec les premiers débits le joueur 0 perdait la sienne à la minute 14.

Deux réglages viennent de la mesure et de la revue.
Le Pas de tir lance 60 Masse par minute au lieu de 30 : à 30, la Masse restait le goulot de l'orbite.
La Nanofabrique produit 120 Matériaux avancés par minute au lieu de 60 : à 60, un Pas de tir mangeait exactement ce que faisait une Nanofabrique, et un joueur qui n'en avait qu'une ne pouvait plus jamais payer une Datacité ni une Étoile.
Un test le vérifie : une Nanofabrique et un Pas de tir mettent 60 Matériaux avancés de côté chaque minute.

## Écarts au design et pourquoi

- Les chiffres de `design-age2-planetaire.md` ont été écrits avant que l'économie du jeu existe ; ils sont ramenés à son échelle (coûts des bâtiments de l'âge 1, débit des récoltes).
- La Nanofabrique se paie en Matériaux et Crédits, sans Matériaux avancés : c'est la porte d'entrée de l'âge 2, il faut pouvoir la bâtir avec les stocks de l'âge 1.
- L'arrivée en orbite donne 100 Matériaux avancés et 200 Masse, de quoi bouger avant que le Pas de tir ne tourne.
- La Datacité consomme 60 MW et non une valeur proportionnelle au Calcul produit : c'est son réseau qui règle son rythme, ce qui suffit à lier Calcul et énergie.
- Les rythmes sont exprimés par minute, comme les émissions, et convertis par tick en virgule fixe.

## Ce qui reste

- Les bots ne construisent pas les bâtiments d'âge 2 et ne savent pas payer en stocks d'âge 2 (`BotContext.CanAfford`, `Reserve`, `Value` ne regardent que les trois premiers stocks).
  `EnergyPlanner.PowerPlant` choisit l'Étoile captive dès qu'elle est permise et peut bloquer la construction terrestre en lui réservant des Matériaux avancés : l'agent des bots en orbite (lot 7b) corrige après fusion de ce lot, à l'aide de `BuildingDef.Age`.
- La page « II » de construction n'est vue par aucune capture, car le self-test ne joue pas de partie d'âge 2 ; la rangée d'âge 2 de la barre du haut est vue en 1600x900 et 1280x720 (`--scenario orbite --max-age 2 --autoplay`).
- Le guide du lot 5b (« Bâtissez un Pas de tir ») ouvre le menu de construction : après fusion, il faudra qu'il ouvre la page « II ».
- Fusion avec le lot 5b : il met `["launch_pad"] = 17` dans `CommandGrid.SlotOf`, mais la case 17 porte ici le bouton de page ; garder `["launch_pad"] = 0` (page « II »).
  Son filtre `if (d.Key == GameContent.LaunchPadKey && !me.PlanetaryDone) continue;` dans `Hud.cs` fait doublon avec la pagination mais ne gêne pas.
- Le Calcul n'a pas encore d'usage (lot 6b et suivants : recherches d'âge 2).
- Écartés de la revue adverse (`_sessions/2026-12-07-rts-futuriste-mvp/revue-age2-lot6a.md`), car ils relèvent de réglages futurs plutôt que de bugs :
  la charge thermique ignore le modificateur d'émissions de la nation ;
  la Datacité émet même sans courant, comme toute émission de bâtiment de l'âge 1 ;
  un joueur qui ne tient que l'orbite ne peut plus payer de Cargo, puisque la Masse vient de la Terre ;
  les stocks de départ des scénarios ne portent pas de stock d'âge 2.

## Décisions pour Hugo

- **Charge thermique** : 2 millièmes de degré par minute par tranche de 100 MW donnent environ +1,4 °C en trente minutes pour deux joueurs à 1 200 MW chacun.
  C'est une vraie pression pour mettre les centrales en orbite, peut-être trop forte : à garder, ou à diviser par deux si les parties d'âge 2 virent à la catastrophe climatique.
- **Débits de l'âge 2** : avec la Nanofabrique à 120, la chaîne tourne vite (Étoile à la minute 5, Calcul à la minute 7), et la Masse et les Matériaux avancés s'entassent dès que les Frégates plafonnent.
  Je propose de garder ces chiffres jusqu'à ce que les bots jouent l'orbite (lot 7b) et que le Calcul ait un usage, puis de régler sur des parties complètes.
