# Rapport - améliorations de bâtiments façon Age of Empires

Décision d'Hugo (7 décembre 2026) : 2 à 3 améliorations par bâtiment, achetées sur le bâtiment lui-même, et pas seulement au Centre de gouvernement.

## Règle retenue

Chaque bâtiment propose trois améliorations : une neutre, et un choix exclusif entre une vertueuse et une prédatrice.
On peut donc en avoir deux par bâtiment au plus, la neutre et l'une des deux voies.
La prédatrice rapporte plus tout de suite et coûte moins cher ; la facture arrive en Cohésion ou en climat, comme pour les décrets.
Une amélioration s'achète sur n'importe quel bâtiment du type et vaut pour tous ceux du joueur, présents et futurs, comme dans Age of Empires.
Elle passe par la file de recherche du bâtiment (une à la fois, file de 5, ralentie par le déficit d'énergie, annulable et remboursée).

## Les 27 améliorations

| Bâtiment | Neutre | Vertueuse | Prédatrice |
| --- | --- | --- | --- |
| Ferme | Moissonneuses autonomes : Fermes +15%, +1 MW consommé par Ferme (100 Mat + 75 Cr, 35 s) | Irrigation goutte-à-goutte : Fermes +5%, pertes climatiques -25%, Cohésion +2 (75 Mat + 50 Cr, 30 s) | Méga-bassines : Fermes +10%, pertes climatiques -50%, Cohésion -5 (100 Mat + 25 Cr, 25 s) |
| Mine | Engins électriques : Matériaux +15%, +2 MW par Mine (100 Mat + 50 Cr, 30 s) | Normes de sûreté indépendantes : Matériaux +10%, Cohésion +3 (50 Mat + 100 Cr, 30 s) | Barrage de résidus économique : Matériaux +20%, Cohésion -5 (50 Mat, 20 s) |
| Centrale thermique | Turbines à cycle combiné : +15% de MW, émissions -10% (150 Mat + 100 Cr, 40 s) | Captage de carbone : émissions -50%, -15% de MW, Cohésion +2, prérequis cycle combiné (200 Mat + 150 Cr, 50 s) | Normes d'émission assouplies : combustible -40%, émissions +25%, Cohésion -3 (75 Cr, 20 s) |
| Parc solaire | Panneaux bifaciaux : +15% de MW (100 Mat + 100 Cr, 40 s) | Recyclage des panneaux : coût -15%, Cohésion +3 (75 Mat + 75 Cr, 30 s) | Silicium au rabais : coût -20%, Cohésion -5 (100 Cr, 20 s) |
| Centrale à fusion | Aimants supraconducteurs : +25% de MW (200 Mat + 200 Cr, 45 s) | Science ouverte : +10% de MW, recherche +10%, Cohésion +2 (200 Mat + 200 Cr, 45 s) | Sûreté allégée : +30% de MW, Cohésion -6 (200 Cr, 30 s) |
| Centre d'affaires | Trading haute fréquence : +25%, +2 MW consommés par Centre (150 Mat + 100 Cr, 40 s) | Économie sociale et solidaire : +10%, Cohésion +5 (100 Mat + 100 Cr, 35 s) | Optimisation fiscale agressive : +30%, Cohésion -6 (150 Cr, 25 s) |
| Quartier résidentiel | Surélévation : +5 de population par Quartier (100 Mat + 50 Cr, 30 s) | Rénovation thermique : 1 MW au lieu de 2, Cohésion +4 (100 Mat + 75 Cr, 35 s) | Rénovation à bas coût : même gain d'énergie pour sept fois moins cher, Cohésion -5 (25 Mat, 15 s) |
| Base militaire | Gilets pare-balles : Fantassins -20% de dégâts subis (100 Mat + 75 Cr, 35 s) | Réservistes citoyens : près du Centre de gouvernement +15% de dégâts infligés et -15% subis, Cohésion +3 (100 Nou + 75 Cr, 35 s) | Sociétés militaires privées : unités de combat produites 25% plus vite, Cohésion -6 (200 Cr, 30 s) |
| Complexe industriel | Blindage réactif : Blindés -20% de dégâts subis (150 Mat + 100 Cr, 45 s) | Motorisation électrique : Blindés -25% de consommation, Cohésion +2 (150 Mat + 100 Cr, 40 s) | Calibrage optimisé : Blindés -40% de consommation, Cohésion -4 (100 Cr, 25 s) |

Le Centre spatial n'en a pas : il a déjà deux recherches (Lanceurs réutilisables, lancements) et le Projet planétaire, sa grille est pleine de sens.
Les cas réels qui inspirent les prédatrices viennent de `design-critique-sociale.md` (Brumadinho pour le barrage de résidus, Grenfell pour la rénovation à bas coût, les moteurs diesel truqués pour le calibrage), avec des noms génériques à l'écran.
Méga-bassines, sociétés militaires privées et silicium au rabais sont ajoutés dans le même esprit, sans nom d'entreprise.

## Code

- `src/Sim/Content/GameContent.Upgrades.cs` : le contenu, une fonction par bâtiment.
- `TechDef` gagne `IsUpgrade`, `Requires` (prérequis) et `Excludes` (exclusivité, vérifiée dans les deux sens, y compris quand l'autre est seulement en file).
- `Simulation.ResearchBlocker` renvoie « Nécessite X » ou « Incompatible avec X » ; un bot qui passe par lui reste dans les règles.
- `Modifier` peut viser un type de bâtiment (`Building`) : `Stat.BuildingEnergy` et `Stat.BuildingPop` modifient l'énergie et la population de ce type seulement (`Simulation.BuildingEnergy`, `Simulation.BuildingPop`).
- Nouveaux leviers globaux : `MaterialsGather`, `FossilFuel`, `FusionOutput`, `MilitaryProductionSpeed` (pas les ouvriers), `InfantryArmor`, `VehicleArmor` (réduction plafonnée à 50%).
- Tout reste en entiers, les stats sont ajoutées en fin d'enum et les techs en fin de registre : les index existants ne bougent pas.
- Tests : `src/Sim.Tests/UpgradeTests.cs`, un scénario par effet nouveau, plus prérequis, exclusivité et la structure du contenu.

## Interface

- Les améliorations occupent les trois dernières cases de la première ligne de la grille du bâtiment (touches R T Y), avec un trait de couleur selon la voie.
  Ces touches ne déplacent jamais la caméra : la première version, sur Q S D, achetait une amélioration quand on voulait faire défiler la carte.
- Infobulle : nom et touche, voie et effet, portée (« s'applique à chaque Ferme »), coût et durée, prérequis coché ou manquant, l'amélioration rivale, puis l'état (en cours, acquise, raison du blocage).
- Une amélioration acquise reste dans la grille, cadre et coche verts ; la rivale est grisée avec « Incompatible avec ... ».
- Le panneau du bâtiment liste les améliorations acquises, ou indique les touches de la grille ; l'énergie et la population affichées tiennent compte des améliorations (pour ses propres bâtiments seulement).
- Message « Amélioration acquise : X (s'applique à chaque Ferme) ».
- La jauge climat liste les améliorations qui réduisent les pertes agricoles et que le joueur peut encore avoir, plus seulement l'Agroécologie.
- L'infobulle des Crédits tient compte des Normes d'émission assouplies (combustible), celle de la Population de la Surélévation.
- Le verdict éthique de l'écran de fin ne compte pas les améliorations : neuf choix de bâtiment noieraient les décrets et le climat ; elles pèsent déjà par la Cohésion.

## Vérifications

- `dotnet build` sans avertissement, `dotnet test Kardashev.slnx` vert (Sim 106 + 1 ignoré, Net 28).
- `--selftest` 102/102 en 1600x900 et en 1280x720 après les corrections de la revue, captures `-ameliorations.png` regardées : la Ferme achète l'Irrigation par sa touche, l'effet est vérifié dans la simulation (Fermes +5, résilience +25), le bouton reste coché, les Méga-bassines sont grisées avec la raison, et la Centrale thermique montre le prérequis manquant du Captage de carbone.
- Une première exécution à 1600x900 a échoué sur 6 contrôles souris (défilement aux bords, minicarte, génie) : la fenêtre a changé de taille en cours de test (captures passées de 1600 à 3456 px de large), cause extérieure ; la seconde exécution est passée entière.
- Série `--series normal,normal --games 10` avant et après : sortie identique ligne à ligne (5/5, 19,5 min, mêmes jalons), puisque les bots n'achètent pas encore d'améliorations ; seul le hash d'état change, parce qu'il inclut le tableau des technologies, plus long.

## Revue adverse

Rapport complet : `_sessions/2026-12-07-rts-futuriste-mvp/revue-ameliorations.md`.
Rien de bloquant ; la simulation est juste et déterministe.
Corrigés : touches de la grille (R T Y au lieu de Q S D), infobulles Crédits et Population, verdict éthique, textes (« Blindés », « sept fois »), liste de la jauge climat, vérification des modificateurs ciblés dans le test de structure, test du plancher d'énergie d'un consommateur.
Équilibrage retouché d'après la revue : Aimants moins chers, Trading haute fréquence à 2 MW, Recyclage -15%, Captage de carbone avec Cohésion +2.
Écartés : la duplication de la règle d'exclusivité dans l'infobulle (quatre lignes), l'impossibilité de mettre le Captage en file derrière son prérequis (la raison est affichée), la perte d'une amélioration payée si le bâtiment tombe en cours de recherche (déjà le cas au Centre de gouvernement), l'énergie de base dans l'infobulle de construction.
Un échec isolé « V : mode réparation » en 1600x900, étape antérieure aux améliorations, n'est pas revenu à la relance.

## Reste à faire et décisions pour Hugo

- Le bot ne les utilise pas : l'agent IA s'en charge de façon générique (`TechDef.IsUpgrade`, `ResearchBlocker`).
- Équilibrage à mesurer quand le bot les achète : la voie prédatrice est volontairement plus forte en chiffres bruts ; la revue signale Surélévation et Barrage de résidus comme très rentables tôt.
- À trancher : les améliorations doivent-elles compter dans le verdict éthique de fin (aujourd'hui non) ?
- Les catastrophes prévues par le doc critique sociale (rupture du barrage, incendie des quartiers rénovés à bas coût) ne sont pas faites : elles demandent le système de scandales et l'Autocertification.
- Les boutons d'une même ferme ont la même icône (celle du bâtiment) ; des icônes propres à chaque amélioration seraient plus lisibles.
- À trancher : garder « Méga-bassines » (référence française très politique) ou un nom plus neutre comme « Réserves d'eau privatisées ».
