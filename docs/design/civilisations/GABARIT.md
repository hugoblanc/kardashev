# Gabarit d'une civilisation

Ce document est le contrat d'une civilisation de Kardashev : ce qu'elle doit définir, dans quelles bornes, et comment on la vérifie.
Une civilisation se conçoit d'abord dans un document `docs/design/civilisations/<clé>.md` qui suit ce gabarit section par section, puis se réalise dans un seul fichier de contenu, `src/Sim/Content/GameContent.Nation.<Clé>.cs`.
Les sections 2 à 9 suivent l'ordre du brief de conception des civilisations (`_sessions/2026-12-07-rts-futuriste-mvp/civilisations/BRIEF.md`) : un document écrit selon ce brief se réalise directement, avec les conversions de cette page.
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
| Bonus permanent de nation (`NationDef.Modifiers`) | Deux ou trois modificateurs, chacun entre 5 et 20 %, avec une faiblesse compensatoire si le total paraît fort ; jamais sur le combat direct (dégâts, points de vie) : celui-là passe par les unités. Un bonus doit exister comme `Stat` (liste dans `SystemDefs.cs`) ; sinon c'est une règle générique nouvelle, avec son test. |
| Génie (`GeniusDef.Modifiers`) | Trois modificateurs au plus, dont de préférence un défaut (l'« ego » américain) ; somme des avantages comparable aux deux génies existants (environ +25 % sur deux postes). |
| Signature du génie | Un seuil atteignable vers 20 minutes, un effet de l'ordre de +2 à +3 Crédits/s ou -20 % sur un coût de projet. |
| Effets d'âge 3 du génie | Un poste, -15 à -25 %. |
| Départ (`ExtraStartingWorkers`) | 0 ou 1. |

Toute valeur hors de ces bornes se justifie dans le document de la nation, avec la mesure qui la soutient.

## 4. Unités propres, bâtiment ou technologie unique

- **Au moins une par âge**, dont **une à la Base militaire dès l'âge 1** ; les suivantes dans le Complexe industriel, le Dock orbital, le Chantier stellaire, le Chantier galactique.
- Pour chacune : son rôle en une phrase, ce qu'elle remplace ou complète, ses chiffres relatifs à son unité commune (« Fantassin, PV +20 %, coût +25 % », que la réalisation convertit en valeurs), ses contres.
- **Famille de paliers d'armée** : elle n'est pas déclarée, elle se déduit de `BaseUnit`. Une version d'une unité de la Base militaire reçoit les paliers d'infanterie, une version d'une unité du Complexe industriel ceux des véhicules (test `Army_tiers_of_the_family_reach_its_nation_versions`). Les paliers n'existent qu'à l'âge 1 : une unité propre des âges 2 à 4 (Dock, Chantiers) n'en reçoit pas, comme les vaisseaux communs.
- **À coût égal, à 15 % près de sa famille** sur le banc de combat (`--fight "<clé> 8-16 <famille> 12"`) ; elle peut être nettement meilleure contre une cible, à condition d'être moins bonne ailleurs.
- **Toujours contrable** : au moins une unité commune la bat à coût égal (`Faible contre` de son infobulle non vide).
- Un remplacement change le jeu de toute la partie (la nation n'a plus l'unité commune) ; un ajout est plus prudent : préférer l'ajout quand l'unité commune joue un rôle de contre indispensable.
- Ne jamais introduire de nouvelle mécanique de simulation pour une seule nation : une capacité nouvelle passe par une règle générique avec son test, utilisable par toutes.
- Un bâtiment ou une technologie unique, un au plus, optionnel : `Nation` sur la `BuildingDef` ou la `TechDef`, ajouté dans `Add<Clé>Unique`. Il lui faut aussi sa touche dans `CommandGrid.SlotOf` ou `TechSlotOf` (pas encore de repli automatique, contrairement aux unités).

## 5. Génie parodique

- Un nom parodique d'une figure réelle, un titre, une inspiration en une phrase : tout dans `src/Sim/Content/RealWorldNames.cs`, jamais ailleurs.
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

## 8. Risques d'équilibre

- Ce qui pourrait rendre la nation trop forte (un bonus qui se cumule avec un génie, une unité sans contre à un âge donné), et la mesure qui le surveille.
- La garde : aucune nation au-dessus de 60 % de victoires sur la série fixe du test `NationBalanceTests` (Très facile et Facile, chaque paire, sièges alternés).
- La mesure large : `dotnet run --project src/Headless -c Release -- --nation-table` (toutes les paires, quatre niveaux, 20 parties par paire et par niveau), à recopier dans le document de la nation avant et après.

## 9. Règles de ton

- Aucune caricature d'un peuple : on distingue une nation par ses institutions, son industrie, ses uniformes réglementaires, jamais par des traits physiques ou des clichés folkloriques.
- L'humour vise les puissants et les institutions (magnats, ministères, lobbies, bureaucraties), jamais les gens.
- Les noms de personnes et de pays réels vivent seulement dans `RealWorldNames.cs`.
- Pas de symbole politique ou religieux réel sensible : ni drapeau de parti, ni emblème religieux, ni référence à un conflit en cours, ni carte de frontières disputées.
- Les textes au joueur sont en français, sans tiret long.

## 10. Étapes pour réaliser une civilisation

1. Lire ce gabarit, `usa.md` et `chine.md`, `GameContent.Nation.Usa.cs` et `GameContent.Nation.China.cs`.
2. Écrire `docs/design/civilisations/<clé>.md` en suivant les sections 2 à 9, avec les chiffres.
3. Ajouter les noms réels dans `RealWorldNames.cs`, puis créer `GameContent.Nation.<Clé>.cs` avec `Define<Clé>` et `Add<Clé>Unique` sur le modèle des deux existants.
4. Ajouter la ligne de la nation à la fin du tableau `Civilisations` (jamais au milieu : l'ordre des index fait partie du protocole réseau).
5. Ajouter un test de scénario dans `src/Sim.Tests/NationTests.cs` ou un fichier `Nation<Clé>Tests.cs` : ce que ses bâtiments forment (`TrainsFor`), et chaque capacité qui n'existait pas.
6. Régler chaque unité propre sur le banc (`--fight`), puis mesurer avec `--nation-table` ; corriger jusqu'à passer `NationBalanceTests`.
7. Si les parties de référence changent (`ReferenceReplayTests`), les réenregistrer (`KARDASHEV_RECORD_REFERENCE=1`) et le dire : l'empreinte du contenu change à chaque nation ajoutée.
8. Vérifier l'image : `tools/verify.sh quick age1`, la capture du menu (`--menu setup --screenshot`) et une partie avec la nation (`--autostart --nation <clé>`).
