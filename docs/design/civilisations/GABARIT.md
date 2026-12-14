# Gabarit d'une civilisation

Ce document est le contrat d'une civilisation de Kardashev : ce qu'elle doit définir, dans quelles bornes, et comment on la vérifie.
Une civilisation se conçoit d'abord dans un document `docs/design/civilisations/<clé>.md` qui suit ce gabarit section par section, puis se réalise dans un seul fichier de contenu, `src/Sim/Content/GameContent.Nation.<Clé>.cs`.
Les sections 2 à 9 suivent l'ordre du brief de conception des civilisations (`_sessions/2026-12-07-rts-futuriste-mvp/civilisations/BRIEF.md`) : un document écrit selon ce brief se réalise avec les conversions de cette page, sauf ce que la section 11 liste comme absent du cadre.
Les deux premières réalisées dans ce cadre sont les États-Unis (`usa.md`) et la Chine (`chine.md`) : elles servent d'exemples.

## 1. Le cadre dans le code

### Ce qu'une civilisation est

Une civilisation est une ligne du tableau `Civilisations` de `src/Sim/Content/GameContent.Nations.cs`, qui appelle deux fonctions de son fichier :

- `Define<Clé>` : son génie (`GeniusDef`) et sa nation (`NationDef`), appelés avec les systèmes de l'âge 1 pour que les index des génies ne bougent pas.
- `Add<Clé>Unique` : ses unités, bâtiments et technologies propres, ajoutés après tout le contenu commun, pour qu'aucun index commun ne bouge.

La `NationDef` porte :

| Champ | Rôle |
| --- | --- |
| `Key`, `Name` | Clé technique (anglais, minuscules) et nom affiché (dans `RealWorldNames.cs` s'il s'agit d'un pays réel). |
| `Identity` | Le style de jeu en une phrase, affiché dans le menu. |
| `Description`, `Modifiers` | Le bonus permanent de la nation, en texte et en chiffres (`Modifier(Stat, pourcentage)`). |
| `Genius` | La clé de son génie. |
| `UniqueUnits` | Ses unités propres : `NationUnit(unité, bâtiment, Replaces)`. |
| `Ai` | Son profil d'IA (`NationAi`, section 6). |

Une unité propre est une `UnitDef` ordinaire avec trois champs en plus :

- `Nation` : la clé de sa nation ; aucune autre nation ne peut la former (« Réservée à une autre nation »).
- `BaseUnit` : l'unité commune dont elle est une version (sa famille). Obligatoire.
- `Age` : l'âge à partir duquel elle se forme (0 ou 1 : dès le départ).

Un bâtiment ou une technologie propre porte seulement `Nation` : il n'apparaît que chez sa nation.

### Ce que le cadre fait seul, sans code par nation

- **Production** : `GameContent.TrainsFor(nation, bâtiment, âge)` dit ce qu'un bâtiment forme pour une nation.
  Avec `Replaces: true`, l'unité prend la place de son unité commune dès son âge (le Marine remplace le Fantassin) ; avec `Replaces: false`, elle s'ajoute à la liste (l'Exosoldat à côté du Fantassin).
  La simulation (`Simulation.Trains`, `TrainBlocker`), les bots et le HUD lisent tous cette liste.
- **Améliorations** : toute amélioration qui vise une unité commune (`Modifier(..., Unit: "infantry")`, recherches d'attaque et d'armure par famille) touche aussi ses versions (`GameContent.VersionsOf`).
  Une unité propre a l'armure de sa famille (`ArmorClass`) : elle reçoit les bonus d'armure par classe et se fait contrer comme elle.
- **Interface** : la touche de son unité commune quand elle la remplace, sinon la première libre de la deuxième rangée (`CommandGrid.TrainSlot`) ; une infobulle qui dit d'où elle vient (`NationCatalog.UnitOrigin`) et son rôle (`UnitDef.Description`) ; une page du guide « Les unités propres des nations », générée depuis le contenu ; les forces et faiblesses lues dans ses bonus.
- **Menus** : solo, multijoueur et spectateur listent les nations du contenu, avec leur description en infobulle et sous la liste des sièges (`NationCatalog`).
- **Modèles 3D** : sans modèle `<clé>` ni `<clé>_<nation>`, l'unité est dessinée avec le modèle de sa famille, à la couleur de sa nation (`ModelFactory.ModelKey`).
- **Sons et voix** : tirs et morts par famille (`ModelFactory.Family`) ; voix de la nation, sinon les voix françaises (`AudioCatalog.NationStreams`).
- **Bots** : ils forment l'unité propre comme une unité de sa famille (`CombatModel.TypeOf`) et préfèrent la version propre à égalité ; `NationAi.UniqueSharePercent` dit quelle part de la famille ils veulent en unités propres.
- **Contrôles** : `GameContent.CheckNations` refuse au démarrage une unité sans famille, une famille inconnue ou d'une autre carte, un remplacement d'une unité que le bâtiment ne forme pas, une unité propre oubliée dans `UniqueUnits`.

## 2. Identité

- Le style de jeu en une phrase (`Identity`), qui dit comment on gagne avec elle.
- Deux forces et deux faiblesses, chacune vérifiable en partie : « gagne les escarmouches de blindés », pas « est puissante ».
- Pourquoi elle se joue différemment des nations déjà faites : un ordre de construction, un moment fort, une unité qui change une décision.

## 3. Bonus chiffrés, dans des bornes

| Élément | Borne |
| --- | --- |
| Bonus permanent de nation (`NationDef.Modifiers`) | Un à trois modificateurs (deux ou trois selon le brief ; les États-Unis et la Chine n'en ont qu'un, leur génie portant le reste), chacun entre 5 et 20 %, avec une faiblesse compensatoire si le total paraît fort ; jamais sur le combat direct (dégâts, points de vie) : celui-là passe par les unités. Un bonus doit exister comme `Stat` (liste dans `SystemDefs.cs`) ; sinon c'est une règle générique nouvelle, avec son test. |
| Génie (`GeniusDef.Modifiers`) | Trois modificateurs au plus, dont de préférence un défaut (l'« ego » américain) ; somme des avantages comparable aux deux génies existants (environ +25 % sur deux postes). |
| Signature du génie | Un seuil atteignable vers 20 minutes, un effet de l'ordre de +2 à +3 Crédits/s ou -20 % sur un coût de projet. |
| Effets d'âge 3 du génie | Un poste, -15 à -25 %. |
| Départ (`ExtraStartingWorkers`) | 0 ou 1. |

Toute valeur hors de ces bornes se justifie dans le document de la nation, avec la mesure qui la soutient.

## 4. Unités propres, bâtiment ou technologie unique

- **Au moins une par âge**, dont **une à la Base militaire dès l'âge 1** ; les suivantes dans le Complexe industriel, le Dock orbital, le Chantier stellaire, le Chantier galactique.
- Pour chacune : son rôle en une phrase, ce qu'elle remplace ou complète, ses chiffres relatifs à son unité commune (« Fantassin, PV +20 %, coût +25 % », que la réalisation convertit en valeurs), ses contres.
- **Famille de paliers d'armée** : elle n'est pas déclarée, elle se déduit de `BaseUnit`. Une version d'une unité de la Base militaire reçoit les paliers d'infanterie, une version d'une unité du Complexe industriel ceux des véhicules (test `Army_tiers_of_the_family_reach_its_nation_versions`). Les paliers n'existent qu'à l'âge 1 : une unité propre des âges 2 à 4 (Dock, Chantiers) n'en reçoit pas, comme les vaisseaux communs.
- **Le banc à coût égal** (`--nation-bench <clé>`, test `Every_unique_unit_passes_its_bench_at_equal_cost`), sur la Terre : contre sa famille, elle bat entre 0,67 et 1,5 fois sa valeur ; contre chaque **cible** (une unité commune sur l'armure de laquelle elle a un bonus de dégâts), elle gagne (au moins 1,0) ; chaque **contre** (une unité commune qui a un bonus sur son armure, sans bonus en retour) la bat d'au moins 1,2 ; au moins un contre existe.
  Les unités des autres cartes n'ont pas encore de banc par nation : les régler avec `--bench-solar` et `--bench-galaxy`.
- Un remplacement change le jeu de toute la partie (la nation n'a plus l'unité commune) ; un ajout est plus prudent : préférer l'ajout quand l'unité commune joue un rôle de contre indispensable.
- Ne jamais introduire de nouvelle mécanique de simulation pour une seule nation : une capacité nouvelle passe par une règle générique avec son test, utilisable par toutes.
- Un bâtiment ou une technologie unique, un au plus, optionnel : `Nation` sur la `BuildingDef` ou la `TechDef`, ajouté dans `Add<Clé>Unique`. Il lui faut aussi sa touche dans `CommandGrid.SlotOf` ou `TechSlotOf` (pas encore de repli automatique, contrairement aux unités).

## 5. Génie

- Décision d'Hugo du 12/12/2026 : les vrais noms partout. Le génie porte le vrai nom de la personne publique, la nation son vrai nom ; un titre et une inspiration en une phrase.
- Tout dans `src/Sim/Content/RealWorldNames.cs`, jamais ailleurs, avec le nom parodique à côté dans `RealWorldNames.Parody` : l'interrupteur `UseParodyNames` rend les noms parodiques à tout le jeu.
- La satire vise le rôle public (le patron, le ministre, l'institution), jamais un crime ni un fait inventé ; les marques restent parodiques (`ConstellationName`).
- Il parodie un puissant ou une institution (un magnat, un ministère, une grande entreprise), jamais un peuple.
- Ses effets suivent la section 3.

## 6. Profil d'IA

`NationAi(Rush, Harass, Timing, Boom, UniqueSharePercent)` :

- Le document de conception donne quatre poids qui totalisent 100 (Rush, Harcèlement, Frappe, Développement) ; 25 partout est la nation neutre.
  La réalisation les convertit en multiplicateurs : multiplicateur = 4 × poids (20/25/32/23 donne `Rush: 80, Harass: 100, Timing: 128, Boom: 92`).
- Les quatre multiplicateurs pondèrent, en pour cent, les poids de stratégie du niveau (`StrategyPlan`) : `Boom: 130` rend le développement 1,3 fois plus probable.
  La stratégie reste tirée par la graine : une nation tirée vers le développement rushe quand même parfois.
- Chaque multiplicateur entre 50 et 150 (chaque poids du document entre 13 et 37), pour que toutes les stratégies restent possibles.
- `UniqueSharePercent` : la part de la famille que les bots veulent en unités propres quand elles s'ajoutent (40 à 100) ; sans effet sur un remplacement.
- Dire en une phrase pourquoi ce profil sert l'identité (une nation qui construit vite tire vers le développement).

## 7. Modèles 3D, voix et audio

- Un modèle par unité propre (`art/models/<clé>.py`, style de `docs/design/direction-artistique.md`, règles de `docs/design/personnages-nations.md`), en option : le cadre dessine la famille en attendant.
- Les voix de la nation (`tools/gen-sfx.py`), en option : les voix françaises jouent en attendant.
- Le ton de l'annonceur et des unités, la langue, trois répliques d'exemple en français.
- Lister ce qui est à produire et dans quel ordre ; aucune génération ElevenLabs sans accord d'Hugo.
- Un style d'architecture (obligatoire) : la clé de la nation dans une ligne de `ArchitectureStyles.All` (`game/scripts/Render/Models/Core/ArchitectureStyles.cs`), sinon l'autotest échoue (« Chaque nation bâtit dans un style régional ») ; la nation garde les modèles communs si elle rejoint le style Europe.

### Fiche du choix de nation (obligatoire)

L'écran de choix de nation du menu (`game/scripts/Ui/Menu/NationPicker.cs`) montre une fiche par nation.
Ses avantages, inconvénients et unités propres sont lus du contenu (`src/Sim/Content/NationSheet.cs`) : rien à écrire.
Le reste est à fournir, sinon les tests et l'autotest échouent :
- une entrée dans `src/Sim/Content/NationGuide.cs` : la difficulté de prise en main (Facile, Moyenne, Exigeante) et 3 à 5 conseils « Comment en tirer parti », sans chiffre, chaque unité, bâtiment ou technologie nommé par `{u:clé}`, `{b:clé}` ou `{t:clé}` et le génie par `{genie}` (`NationSheetTests` le vérifie) ;
- deux images dans `game/assets/ui/nations/` : `<clé>.jpg` (illustration 1200 x 500) et `<clé>-embleme.png` (emblème rond 192 x 192, fond transparent), avec leur fichier `.import` (`importer="keep"`) et leur ligne dans `PROVENANCE.md` (outil, modèle, date, consigne), dans le style des dix premières : pas de visage réel, pas de logo, pas de drapeau recopié.

## 8. Risques d'équilibre

- Ce qui pourrait rendre la nation trop forte (un bonus qui se cumule avec un génie, une unité sans contre à un âge donné), et la mesure qui le surveille.
- La garde : `NationBalanceTests` joue toutes les paires de nations aux quatre niveaux, deux graines par paire et par niveau, chaque graine une fois avec chaque nation à chaque siège (les parties de `--nation-table --games 4`, ~3 min à dix nations).
  Elle échoue si une nation sort de 35 à 65 % de victoires et s'écarte du hasard de plus de 3 écarts types (`NationBalance.IsImbalanced` avec `GuardThreshold`), soit 94 victoires sur 144.
  C'est un filet grossier : elle attrape une nation au-delà d'environ 68 % au total, pas un écart de quelques points ni un seul niveau.
  Le hasard seul la fait échouer environ une fois sur vingt changements de simulation : si elle échoue sur un changement sans rapport avec les nations, mesurer avant de toucher une nation.
  Elle se lit sur le Mac : les bots utilisent des fonctions trigonométriques en `double`, dont le dernier bit peut différer sous Linux ; si la CI échoue seule, regarder d'abord ce point.
  Chaque paire a ses propres graines, qui ne dépendent pas des autres nations : ajouter une nation équilibrée n'ajoute que ses parties au bilan des autres.
- La mesure de la nation : `tools/check-nation.sh <clé>` (ses parties contre chaque autre nation, quatre niveaux, 20 parties par paire), à recopier dans le document de la nation ; elle juge sur la bande de 40 à 60 %.
- La mesure d'équilibrage : `--nation-table --games 20` à `--seed 1` puis `--seed 2` (~13 min chacune à dix nations), dont on additionne les tableaux (1 440 parties par nation) ; un levier se juge en comparant cette mesure avec et sans lui.
- Les âges 2 à 4 (décision du 12/12) : `--nation-table --start-age N --games 8` part du départ de l'âge N (`ScenarioCatalog.ForAge` : la Terre et les cartes d'avant développées, les unités propres de la nation, le génie accueilli) et finit avec cet âge ; 288 parties par nation, ~15 min aux âges 2 et 3.
  À l'âge 4, aucun bot ne joue encore la galaxie (lot 7b) : les parties s'arrêtent à la limite (`--minutes 40`) et se décident aux points (`NationBalance.Adjudicate` : la valeur des bâtiments et unités debout gagnée depuis le départ, un dixième de la base de départ de plus que l'autre).
  Une nation se mesure à un âge avec `tools/check-nation.sh <clé> --start-age N`.
  La garde de l'âge 2 (`No_nation_is_far_from_even_from_the_age_2_start`, 360 parties, ~3 min) est écrite mais suspendue (`Skip`) : l'Inde et le Nigeria y sont hors de la bande (rapport du 12/12) ; la rétablir une fois l'écart corrigé.

## 9. Règles de ton

- Aucune caricature d'un peuple : on distingue une nation par ses institutions, son industrie, ses uniformes réglementaires, jamais par des traits physiques ou des clichés folkloriques.
- L'humour vise les puissants et les institutions (magnats, ministères, lobbies, bureaucraties), jamais les gens.
- Les noms de personnes et de pays réels vivent seulement dans `RealWorldNames.cs` (test `RealWorldNamesTests`).
- Pas de symbole politique ou religieux réel sensible : ni drapeau de parti, ni emblème religieux, ni référence à un conflit en cours, ni carte de frontières disputées.
- Les textes au joueur sont en français, sans tiret long.

## 10. Étapes pour réaliser une civilisation

1. Lire ce gabarit, `usa.md` et `chine.md`, `GameContent.Nation.Usa.cs` et `GameContent.Nation.China.cs`.
2. Écrire `docs/design/civilisations/<clé>.md` en suivant les sections 2 à 9, avec les chiffres.
3. Ajouter les noms réels dans `RealWorldNames.cs`, puis créer `GameContent.Nation.<Clé>.cs` avec `Define<Clé>` et `Add<Clé>Unique` sur le modèle des deux existants.
4. Ajouter la ligne de la nation à la fin du tableau `Civilisations` (jamais au milieu : l'ordre des index fait partie du protocole réseau).
5. Ajouter un test de scénario dans `src/Sim.Tests/NationTests.cs` ou un fichier `Nation<Clé>Tests.cs` : ce que ses bâtiments forment (`TrainsFor`), et chaque capacité qui n'existait pas.
6. Régler chaque unité propre avec `dotnet run --project src/Headless -c Release -- --nation-bench <clé>` (quelques secondes), puis lancer `tools/check-nation.sh <clé>` : il doit finir par `NATION-CHECK <clé> : OK` ; recopier son tableau dans le document de la nation.
7. Si les parties de référence changent (`ReferenceReplayTests`), les réenregistrer (`KARDASHEV_RECORD_REFERENCE=1`) et le dire : l'empreinte du contenu change à chaque nation ajoutée.
8. Vérifier l'image : `tools/verify.sh quick age1`, la capture du menu (`--menu setup --screenshot`), sa fiche (`--menu pays --nation <clé> --screenshot`) et une partie avec la nation (`--autostart --nation <clé>`).

## 11. Ce que le cadre ne fait pas encore

Un document de conception peut demander ce qui suit ; c'est alors une règle générique à écrire avec son test, ou un repli à prendre.

- Une unité propre qui n'est pas une unité de combat (ouvrier, cargo, essaim de construction) : refusée au démarrage (`CheckNations`), les bots ne forment pas les autres.
  Exception : une version sans arme d'une unité de combat qui répare (`RepairPerSecond`), comme le Vaisseau-atelier indien ; dans le système, le bot en forme une pour six vaisseaux qu'elle répare et la garde près de sa ligne.
- Une unité propre qui s'ajoute en orbite ou dans la galaxie : refusée, les bots y forment une flotte fixe ; un remplacement y marche (`UnitFor`).
- Un bâtiment propre : la simulation l'accepte, mais aucun bot ne le construit, sauf une centrale (le planificateur d'énergie lit toutes les centrales que le joueur peut bâtir, comme la Centrale nucléaire de la France) ; il lui faut un modèle de repli (`ModelFactory.StandIns`) et une touche (`CommandGrid.SlotOf`) ; sur Terre, il va sur la deuxième page de construction.
- Un comportement d'IA propre (garnisons, engagement sous condition) : le profil ne règle que les poids de stratégie et la part d'unités propres ; seules la retraite pour se régénérer (Terre et système) et l'attente sous les arbres d'une unité camouflée (Terre) sont jouées.
- Les âges 2 à 4 n'ont pas de banc par nation ; leurs parties se mesurent depuis le départ de chaque âge (`--start-age`, section 8).
- Un génie qui part en cours de partie : absent ; le Brésil a pris l'exclusion entre son génie et une technologie (`TechDef.ExcludesGenius`).
- Une unité de population 0 marche (`Pop = 0`), mais une unité propre ajoutée dans la galaxie reste refusée (ligne plus haut).

## 12. Règles génériques disponibles

Chacune se déclare par les données, avec son test dans `src/Sim.Tests/GenericRulesTests.cs`.

- Régénération hors combat : `UnitDef.RegenPerSecond`, `RegenDelayTicks` (ticks sans dégât avant de régénérer).
- Réparation : `UnitDef.RepairPerSecond`, `RepairRange`, `HealArmor` (classes réparées) ; l'unité la plus abîmée à portée, du joueur ou d'un allié, deux réparateurs au plus par cible, jamais soi-même ni un bâtiment ; sans arme, l'unité va d'elle-même vers les blessés. `HealArmor` sert aussi à l'infirmier (`Heal`).
- Commission du marché : `Stat.TradeFee` en points ajoutés à la commission (-6 : 30 % devient 24 %), plancher 10 %.
- Camouflage près des arbres : `UnitDef.CamouflageForestTiles`, `CamouflageSpotTiles`, `CamouflageRevealTicks` ; une unité au repos près d'un arbre n'est vue d'un ennemi qu'à la distance de repérage, ni par la simulation, ni par les bots, ni par le client.
- Catastrophes : `Stat.DisasterDamage` (points de pourcentage des dégâts et du risque de mort), `Stat.DisasterIncome` (crédits à chaque catastrophe).
- Génie : `GeniusCondition.ThreeMines` (trois Mines, Nigeria), `GeniusCondition.Buildings` (`AcceleratorCount` bâtiments de la clé `AcceleratorBuilding` ou de la source `AcceleratorSource`), `GeniusCondition.Workers` (`AcceleratorCount` ouvriers vivants), `SignatureWorkers` (record d'ouvriers), `SignatureTech` (technologie recherchée).
- Technologie liée au Climat : `TechDef.RequiresClimateTier` (1 Canicules, 2 Dérèglement).
- Choix prédateurs : `Stat.PredatoryCohesion` (+50 : les pénalités de cohésion des technologies et décrets prédateurs coûtent 50 % de plus).
- Forêt gardée : `GeniusCondition.ForestStanding` (`AcceleratorCount` pour cent des arbres présents au départ à `AcceleratorRadiusTiles` cases du Centre de gouvernement encore debout).
- Émissions de tous : `Stat.AllEmissions` (ajoutée aux émissions de chaque joueur encore en jeu, la plus forte seulement).
- Génie exclu : `TechDef.ExcludesGenius` (la technologie est refusée génie accueilli, et le génie ne vient plus une fois la technologie choisie ; le Projet planétaire demande alors la jauge d'émergence pleine au lieu du génie ; les bots ne la prennent qu'en profil prédateur).
