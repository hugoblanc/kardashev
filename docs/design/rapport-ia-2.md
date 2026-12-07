# Rapport : IA adverse, deuxième passe (systèmes de l'âge 1, Projet planétaire, fin des parties)

Branche : `worktree-agent-a988566380720aef0`, partie de `main` à `f11b7af`.
Rapport précédent : `_sessions/2026-12-07-rts-futuriste-mvp/rapport-ia-equilibrage.md`.
Mesures brutes avant et après : `_sessions/2026-12-07-rts-futuriste-mvp/mesures-ia-2/`.
Toutes les mesures : `dotnet run --project src/Headless -c Release -- --series ... --games 10 --minutes 45`, carte de 96, nations `usa` contre `china`, côtés alternés d'une graine à l'autre.

## 1. En bref

- Le bot utilise maintenant les systèmes de l'âge 1 dans tous les profils, y compris le profil Équilibré du menu (avant, il ne faisait rien : 0 technologie, 0 décret, 0 génie, 0 projet).
- Il lance des Projets planétaires : 29 projets sur 60 parties de la série par niveaux, contre 0 avant ; l'alerte « l'adversaire lance son projet » arrive donc en jeu.
- Facile contre Facile se termine toujours, en 31,7 minutes en moyenne (avant : 10 nuls sur 10 à 45 minutes), par un Projet planétaire lancé vers 29 minutes.
- Facile reste battable : première vague à 12 min 00 exactement, vagues de 19 de population en moyenne, comme avant.
- Difficile bat toujours Normal 10 fois sur 10 ; Normal contre Normal dure 27,5 minutes au lieu de 19,5 et se termine souvent par un projet (une partie sur 10 va au bout des 45 minutes).
- La part de véhicules est mesurée : 36 à 38 % des unités produites, 54 à 55 % de la valeur, à tous les niveaux.
- Le choix des technologies, des décrets et des centrales est générique : il lit le contenu, aucune clé de technologie n'est écrite dans le bot.

## 2. Mesures avant et après (profil Équilibré, celui du menu)

### Taux de victoire

| Affrontement | Avant : A / B / nuls, durée | Après : A / B / nuls, durée |
| --- | --- | --- |
| Facile contre Facile | 0 / 0 / 10, 45 min | 6 / 4 / 0, 31,7 min [30,9 ; 32,4] |
| Facile contre Normal | 0 / 10 / 0, 14,1 min | 0 / 10 / 0, 14,1 min |
| Facile contre Difficile | 0 / 10 / 0, 13,0 min | 0 / 10 / 0, 13,0 min |
| Normal contre Normal | 5 / 5 / 0, 19,5 min | 6 / 3 / 1, 27,5 min [19,3 ; 33,2] |
| Normal contre Difficile | 0 / 10 / 0, 16,6 min | 0 / 10 / 0, 19,0 min [15,9 ; 23,9] |
| Difficile contre Difficile | 6 / 4 / 0, 15,1 min | 6 / 4 / 0, 17,8 min [14,7 ; 34,3] |

### Pression ressentie (ce qu'un joueur humain subit)

| Niveau | 1re vague avant (moy. / plus tôt) | 1re vague après | Population par vague avant / après |
| --- | --- | --- | --- |
| Facile | 12m00 / 12m00 | 12m00 / 12m00 | 26 / 19 |
| Normal | 12m46 / 11m59 | 12m47 / 11m47 | 69 / 50 |
| Difficile | 11m00 / 11m00 | 11m00 / 11m00 | 76 / 65 |

### Systèmes de l'âge 1 (moyennes par partie, 40 parties par niveau)

| Niveau | Technologies | Décrets changés | Génie accueilli | Lancements | Projets lancés (heure moy.) | Victoires planétaires |
| --- | --- | --- | --- | --- | --- | --- |
| Facile avant | 0 | 0 | 0/40 | 0 | 0/40 | 0 |
| Facile après | 3,0 | 1,3 | 20/40 à 16m43 | 1,5 | 19/40 à 29m14 | 10 |
| Normal avant | 0 | 0 | 0/40 | 0 | 0/40 | 0 |
| Normal après | 3,2 | 3,1 | 28/40 à 16m13 | 1,6 | 8/40 à 25m37 | 6 |
| Difficile avant | 0 | 0 | 0/40 | 0 | 0/40 | 0 |
| Difficile après | 3,1 | 2,9 | 8/40 à 17m04 | 0,4 | 2/40 à 25m54 | 1 |

Difficile accueille peu son génie et lance peu de projets parce que ses parties se finissent par conquête vers 13 à 19 minutes, avant que la jauge du génie soit pleine (vers 16 à 17 minutes).

### Composition des armées produites (nouvelle mesure)

| Niveau | Fantassins | Blindés | Drones | Artillerie | Véhicules : valeur / unités |
| --- | --- | --- | --- | --- | --- |
| Facile avant | 43 % | 26 % | 24 % | 7 % | 57 % / 39 % |
| Facile après | 46 % | 25 % | 22 % | 7 % | 54 % / 36 % |
| Normal avant | 47 % | 27 % | 23 % | 3 % | 53 % / 36 % |
| Normal après | 45 % | 27 % | 25 % | 3 % | 55 % / 38 % |
| Difficile avant | 49 % | 26 % | 22 % | 3 % | 51 % / 34 % |
| Difficile après | 46 % | 26 % | 24 % | 4 % | 54 % / 37 % |

Les pourcentages des quatre premières colonnes sont des parts de la valeur produite (nourriture + matériaux + crédits).
Les armées sont déjà mixtes : environ un quart de blindés, un quart de drones, et la contre-composition existante (fantassins contre drones, blindés contre fantassins, drones contre blindés et artillerie) tourne.
Le constat de l'agent véhicules (« les bots ne construisent presque jamais de véhicules ») ne se vérifie plus sur `main` : il datait d'avant le Centre d'affaires à 3 Crédits/s.
Seule l'artillerie reste rare (3 à 7 %), ce qui est cohérent avec son rôle de siège ; je ne l'ai pas forcée.

### Profils éthiques (`--series easy:virtuous,easy:predator,normal:virtuous,...`)

| Affrontement | Avant (vertueux / prédateur / nuls) | Après |
| --- | --- | --- |
| Facile vertueux contre Facile prédateur | 0 / 0 / 10 | 10 / 0 / 0 |
| Normal vertueux contre Normal prédateur | 2 / 8 / 0 | 8 / 2 / 0 |
| Difficile vertueux contre Difficile prédateur | 3 / 7 / 0 | 7 / 3 / 0 |

Avant, les profils vertueux et prédateur utilisaient déjà quelques systèmes (2 à 3 technologies, quasiment jamais de projet : 2 sur 420 parties).
Après, ils lancent des projets (Facile vertueux 30 sur 70, Facile prédateur 26 sur 70).
Le prédateur perd plus souvent qu'avant en Normal ; voir la section 6.

## 3. Ce que fait le bot maintenant

Fichiers : `src/Bots/Skirmish/`.

- `SystemValuation.cs` donne une valeur en ressources par minute à n'importe quel ensemble de modificateurs (`Modifier[]`) : chaque `Stat` est rapporté à l'économie du bot (ouvriers, fermes, Centres d'affaires, bâtiments de production, centrales).
  Un `Stat` ajouté plus tard sans être connu du bot compte comme un petit bonus positif.
  La Cohésion est valorisée par les seuils des règles (`SystemRules` : bonus au-dessus de 70, malus sous 40, grèves sous 30, émeutes sous 15, fuite des cerveaux), avec une bande de 10 points autour de chaque seuil pour éviter les décisions en dents de scie.
- `EnergyPlanner.cs` choisit la centrale parmi tous les bâtiments qui produisent des MW : prix, combustible sur 10 minutes et temps de construction par MW effectif.
  Le vertueux ne brûle jamais de fossile, le prédateur préfère le fossile, et une fois engagé vers le projet, une centrale fossile coûte l'écart entre les deux voies (Puissance et Transition) tant que la Transition reste possible.
- `SystemsModule.cs` : à chaque décision, les décrets (une seule modification par revue, pour juger chaque changement sur l'effet du précédent), le génie dès qu'il peut être accueilli, les étapes du projet, puis la technologie au meilleur délai de remboursement.
  Une technologie est achetée si elle se rembourse dans l'horizon du niveau (6, 9, 12 minutes) et peut démarrer tout de suite ; le bot n'épargne jamais pour une technologie, car il ne sait pas distinguer un prix trop haut d'un prérequis manquant.
  Le profil filtre par étiquette : le vertueux ne prend jamais une option prédatrice, le prédateur jamais une option vertueuse, l'Équilibré ne regarde que les chiffres.
  Le prédateur ignore le malus et le bonus de Cohésion ; il ne craint que les grèves, les émeutes et la fuite des cerveaux.
- `PlanetaryPlan.cs` : préparation (Centre spatial, technologie requise, satellites si les ressources dorment), puis engagement (centrales jusqu'à 400 MW, épargne pour chaque étape, chantiers en parallèle).
  Facile s'engage à la minute 24 sans calcul ; Normal à partir de 18 et Difficile à partir de 16, seulement si le temps estimé jusqu'à la victoire planétaire est plus court que le temps estimé jusqu'à une conquête, et si son armée n'est pas la plus faible.
  Les deux estimations sont des heuristiques documentées dans le code (matériaux et crédits à réunir, chacun sur 70 % de son revenu, chaîne de construction et de recherche, centrales construites deux par deux, jauge du génie, compte à rebours de 3 minutes ; rapport de force des armées et des économies, QG ennemi compté comme une armée de 1500).
- Le module des systèmes tourne maintenant avant la production d'unités, pour que l'armée ne mange pas son budget ; chaque achat (bâtiment, recherche, génie, étape du projet) est réservé (`BotContext.Reserve`) pour les modules suivants.
- Pendant notre propre projet, l'armée garde le Centre spatial et n'attaque plus.

### Réglages par niveau (`Difficulty.cs`)

| | Facile | Normal | Difficile |
| --- | --- | --- | --- |
| Systèmes à partir de | 6 min | 3 min | 2 min |
| Revue des décrets | 2 min | 30 s | 10 s |
| Horizon de remboursement d'une technologie | 6 min | 9 min | 12 min |
| Préparation du projet | 18 min | 13 min | 12 min |
| Engagement vers le projet | 24 min, toujours | 18 min, si plus rapide que la conquête | 16 min, si plus rapide que la conquête |

### Pourquoi ces minutes : l'engagement trop tôt affaiblissait Difficile

Premier essai : Difficile préparait et s'engageait dès la minute 9.
Il ne battait plus Normal que 5 fois sur 10 : épargner pour le projet pendant la première grande bataille (11 à 13 minutes) affame l'armée.
Mesures sur 40 parties Normal contre Difficile (20 de chaque côté), en ne changeant que ce réglage :

| Difficile : préparation / engagement | Victoires de Difficile sur 40 |
| --- | --- |
| Aucun projet | 36 |
| 9 / 9 | 20 |
| 9 / 14 | 28 |
| 9 / 16 | 32 |
| 9 / 12, satellites seulement si les ressources dorment | 24 |
| 9 / 16, satellites seulement si les ressources dorment | 30 |
| 12 / 16, satellites seulement si les ressources dorment (retenu) | 36 |

À 20 parties par côté, l'écart d'un réglage à l'autre est de l'ordre de 4 victoires : seule la tendance compte.

## 4. Mesures ajoutées à l'outil headless

- `--series` et `--bots ... --games G` affichent deux nouveaux tableaux : « Systèmes de l'âge 1 » (technologies, décrets changés, génie, lancements, projets lancés et annulés, victoires planétaires) et « Composition des armées produites » (part de la valeur par type, véhicules en valeur et en nombre d'unités).
- Chaque partie affiche une ligne de plus : technologies, décrets, heure du génie, lancements, heure du projet, unités produites par type ; le vainqueur indique le type de victoire.
- Un bot peut se voir interdire des technologies pour mesurer ce qu'elles valent : `--bots normal,normal-housing_raise` (tout ce qui suit un tiret est interdit à ce bot ; `SkirmishBot.ForbiddenTechs`).
- Une partie commentée (`--bots normal,hard --seed 4`) affiche chaque minute la Cohésion, les décrets, la jauge du génie, l'état du projet et le plan (engagé ou non, temps estimés).

## 5. Pour l'agent des améliorations de bâtiments

Rien à faire côté bot pour qu'une nouvelle technologie soit utilisée, à condition de rester dans le modèle actuel :

- `TechDef.Building` désigne le bâtiment où elle se recherche ; le bot regarde chaque bâtiment terminé dont la file de recherche est vide.
- L'effet passe par `Modifiers` (des `Stat` existants de préférence ; un nouveau `Stat` est compté comme un petit bonus tant que `SystemValuation.StatValue` ne le connaît pas).
- `Tag` règle qui la prend (vertueux, prédateur, tout le monde si neutre).
- Une technologie qui débloque un bâtiment (`BuildingDef.RequiresTech`) est valorisée : centrale par les MW qu'elle fait économiser, autre bâtiment par un forfait.
- Un prérequis ajouté dans `ResearchBlocker` est respecté : une technologie bloquée pour une autre raison que le prix n'est pas candidate.
- Le test `A_technology_added_to_the_content_is_researched_without_bot_changes` ajoute une technologie de ferme au contenu et vérifie que Normal et Facile la recherchent.

## 6. Limites et points à remonter à Hugo

1. **Facile lance un Projet planétaire vers 29 minutes.**
   C'est ce qui termine Facile contre Facile, et c'est ce qui fait voir l'alerte au joueur.
   Un débutant qui ne fait que se défendre perdra donc vers 32 minutes s'il ne détruit pas le Centre spatial pendant le compte à rebours de 3 minutes.
   À trancher : garder (ma recommandation, c'est la mécanique à découvrir), repousser l'engagement de Facile (réglage `PlanetaryCommitMinute`), ou l'interdire en Facile.
2. **Facile contre Facile est une course au projet, gagnée par la nation** (décision laissée à Hugo, comportement actuel gardé).
   Facile n'attaque jamais le Centre spatial d'un adversaire qui lance son projet, donc le premier projet lancé gagne.
   Le joueur 0 (États-Unis) gagne 9 fois sur 10 : sa Fracturation et ses centrales thermiques l'amènent aux 400 MW environ 2 minutes avant la Chine, qui construit du solaire, et le Centre spatial accélère le génie américain.
   Avec la même nation des deux côtés, la revue mesure 2 contre 4 sur 6 parties : l'écart vient de la nation, pas du côté.
   Deux options : faire contre-attaquer le Centre spatial par Facile aussi (une ligne dans `SystemsModule.EnemyPlanetarySpaceport`, mais Facile devient alors moins passif face à un débutant qui lance son projet), ou garder la course et laisser l'équilibrage des nations la corriger.
   Le même biais existe en Normal contre Normal (le joueur 0 gagne 8 parties sur 9), plus faiblement.
3. **Vertueux contre prédateur** : le vertueux gagne maintenant 8 fois sur 10 en Normal et 7 fois sur 10 en Difficile (le prédateur gagnait 8 fois sur 10 avant).
   Le prédateur suivait une règle fixe (Dérégulation au-dessus de 32 de Cohésion) ; il pèse maintenant les grèves, et le bonus de Cohésion du vertueux (défense +35 % près du QG) pèse lourd.
   Déjà avant mon travail, Normal vertueux battait Difficile prédateur 7 fois sur 10 : le bonus de défense de la Cohésion haute me semble à revoir par l'agent des systèmes.
4. Difficile va rarement au projet (3 parties sur 40) : contre les autres bots, la conquête est presque toujours plus rapide, ce que demande le cahier des charges.
   Contre un humain qui tient bien sa base, l'estimation de conquête s'allonge et Difficile bascule vers le projet ; je ne l'ai pas mesuré faute de bot « tortue ».
5. Facile n'attaque pas le Centre spatial d'un adversaire qui lance son projet (inchangé, voulu pour un débutant) ; Normal et Difficile y envoient toute leur armée.
6. Fusion avec l'agent menu et multijoueur : il a changé le choix de cible dans `BotContext` (`PickTarget`, `TargetArmy`).
   `PlanetaryPlan` estime la conquête avec `EnemyArmy` (tous les ennemis) ; après fusion, `TargetArmy` serait plus juste en chacun pour soi.

## 7. Après la fusion des améliorations de bâtiments

`main` (27 améliorations avec prérequis et rivales, `GameContent.Upgrades.cs`) est fusionné dans la branche sans conflit.
Le bot les achète sans retouche de sa logique de choix : il ne considère que ce que `ResearchBlocker` accepte, donc prérequis et rivales sont respectés.
J'ai seulement appris à `SystemValuation` les nouveaux `Stat` (récolte de matériaux, combustible fossile, fusion, production militaire, blindage de l'infanterie et des véhicules, énergie et population par bâtiment), qui sinon comptaient comme un petit bonus par défaut.
Le test `Bots_buy_building_upgrades_within_their_prerequisites_and_rivals` vérifie sur un match de 20 minutes que chaque bot en achète (13 et 11 ici) et qu'aucun ne viole un prérequis ou une rivalité.

### Série après fusion (profil Équilibré, 10 graines)

| Affrontement | Victoires A / B / nuls | Durée moyenne [min, max] |
| --- | --- | --- |
| Facile contre Facile | 6 / 4 / 0 | 31,5 min [30,4 ; 32,6] |
| Facile contre Normal | 0 / 10 / 0 | 14,1 min |
| Facile contre Difficile | 0 / 10 / 0 | 12,8 min |
| Normal contre Normal | 7 / 3 / 0 | 20,9 min [16,7 ; 43,5] |
| Normal contre Difficile | 4 / 6 / 0 | 16,8 min |
| Difficile contre Difficile | 5 / 4 / 1 | 17,4 min |

Technologies achetées par partie : Facile 10,5, Normal 15,1, Difficile 15,4 (3 avant la fusion).
Facile attaque toujours à 12 min 00 pile.
Normal contre Difficile à 6 contre 4 sur 10 graines m'a inquiété : sur 40 parties (`--bots`, 20 de chaque côté) Difficile gagne 32 fois, contre 36 avant la fusion.
Raccourcir l'horizon de remboursement de Difficile n'aide pas (horizon 8 min : 31 sur 40 ; 6 min : 22 sur 40), je garde 12.
Les projets planétaires deviennent plus rares en Normal (4 sur 40) : les améliorations prennent les ressources que le bot épargnait.

Profils (10 graines) : vertueux contre prédateur 10/0 en Facile, 9/1 en Normal, 4/6 en Difficile.

### Surélévation et Barrage de résidus : ce qu'ils valent

Mesure : le même bot contre lui-même privé d'une amélioration, 20 parties de chaque côté (40 au total), nations États-Unis et Chine.

| Bot | Avec l'amélioration | Sans | Nuls |
| --- | --- | --- | --- |
| Normal, Surélévation | 26 | 13 | 1 |
| Difficile, Surélévation | 21 | 17 | 2 |
| Normal prédateur, Barrage de résidus | 24 | 16 | 0 |
| Difficile prédateur, Barrage de résidus | 31 | 9 | 0 |
| Normal Équilibré, Barrage de résidus | 11 | 29 | 0 |

Lecture :

- La revue des améliorations a raison : la Surélévation (150 de coût, +5 de population par Quartier, donc l'équivalent de plusieurs Quartiers gratuits) fait gagner Normal deux fois plus souvent ; l'effet est plus faible en Difficile, qui construit ses Quartiers en avance.
- Le Barrage de résidus (50 Matériaux, +20 % de matériaux) est décisif pour le prédateur Difficile : 31 contre 9.
- Pour le bot Équilibré, il est au contraire perdant (11 contre 29) : sa Cohésion -5 s'ajoute à celle du Paradis fiscal et fait passer le pays sous le seuil du malus.
  Le bot Équilibré se trompe donc en l'achetant ; ma valorisation de la Cohésion, prise amélioration par amélioration, sous-estime l'effet cumulé.
  À corriger dans un prochain passage (par exemple un biais contre les options prédatrices pour l'Équilibré), ou à régler côté contenu si le Barrage est jugé trop fort.

## 8. Vérifications

- `dotnet build Kardashev.slnx` : 0 avertissement, 0 erreur.
- `dotnet test Kardashev.slnx` : Sim 113 réussis et 1 ignoré (déjà ignoré sur `main`), Net 28 réussis, après la fusion de `main`.
- `--selftest` après la fusion de `main` : 104/104 en 1600x900 et 102/102 en 1280x720, captures regardées (je ne touche pas au client).
- Tests ajoutés (`src/Sim.Tests/SkirmishSystemsTests.cs`) : Facile contre Facile se termine avant 45 minutes avec un projet lancé après la minute 24 ; le bot Équilibré recherche, change un décret et accueille son génie ; vertueux et prédateur respectent leurs étiquettes ; une technologie ajoutée au contenu est recherchée sans toucher au bot.
- Revue adverse : voir la section 9.

## 9. Revue adverse

Un sous-agent a relu le diff sans modifier le code ; rapport : `_sessions/2026-12-07-rts-futuriste-mvp/revue-ia-2.md`.
Rien de bloquant, 5 points à corriger, une dizaine de mineurs.

Corrigés :

- Le signe de `Stat.VehicleUpkeep` était inversé : une baisse de consommation des véhicules comptait comme une perte.
- Le bot pouvait épargner pour une technologie bloquée par un futur prérequis : il n'épargne plus du tout pour une technologie, il n'achète que ce qui peut démarrer.
- L'estimation du temps jusqu'au projet additionnait matériaux et crédits, si bien qu'un gros stock de crédits masquait le manque de matériaux ; elle compte maintenant chaque ressource à part, et ajoute le temps de construction des centrales.
- La construction d'un bâtiment et l'accueil du génie ne réservaient pas leur coût : une recherche pouvait partir avec les mêmes ressources ; les deux sont réservés.
- Mineurs : la valorisation de l'énergie est calculée une fois par ensemble de modificateurs au lieu d'une fois par modificateur, le commentaire sur les centrales du vertueux est juste (il ne brûle du fossile que s'il n'a aucune centrale propre), l'espace manquante dans « == Perf : ».

Écartés pour l'instant :

- Facile contre Facile se joue à la nation (point 2 de la section 6) : décision laissée à Hugo.
- L'outil headless écrit les clés d'unités en dur dans le tableau de composition, et compte les victoires planétaires par indice de joueur : juste en un contre un, à revoir pour les parties par équipes.
- Facile engagé peut épargner longtemps si la fuite des cerveaux bloque son génie : rare (Cohésion sous 30 en Facile), et l'épargne se libère dès que le génie arrive.
- À 4 joueurs, l'estimation de la conquête additionne toutes les armées ennemies ; à corriger avec `TargetArmy` après la fusion de l'agent menu et multijoueur (section 6, point 6).
- Les tests sont plus étroits que leurs noms (une graine chacun, pas de `Stat` inconnu testé) : les séries headless ci-dessus couvrent le reste.

Mesures après corrections : les tableaux de la section 2 ; fichiers `apres2-series.txt` et `apres2-profils.txt` dans `mesures-ia-2/`.
Build sans avertissement, Sim 98 réussis et 1 ignoré, Net 28 réussis.
