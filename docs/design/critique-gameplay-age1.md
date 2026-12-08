# Critique du gameplay de l'âge 1 : règles, chiffres et stratégie des bots

Critique faite le 8 décembre 2026, avant de passer à l'âge 2, partie de `main` à `e5bb9a2`, puis `main` fusionné (ouvriers répartis, empreinte d'état complète, budget d'ordres).
Périmètre : les règles et les chiffres (`src/Sim`, `src/Sim/Content`) et la stratégie des bots (`src/Bots`) ; l'interface est critiquée par un autre agent.
Non touché, parce que l'agent « ouvriers » y travaillait : la récolte et le déplacement des ouvriers.
Mesures brutes : `_sessions/2026-12-07-rts-futuriste-mvp/mesures-critique-gameplay/` ; `main-*` est `main` après la fusion des ouvriers (la référence des chiffres finaux), `avant-*` est `e5bb9a2`, `final-*` et `apres-*` sont cette branche.
Toutes les mesures viennent de l'outil headless (`--series`, `--bots`, `--players`), carte de 96, 45 minutes au plus ; dans une série, les deux niveaux changent de côté à chaque graine, et les pays sont fixés par siège (États-Unis au siège 0, Chine au siège 1).
À 40 parties, l'écart dû au hasard est de l'ordre de 4 victoires ; seules les tendances nettes comptent.
Revue adverse : `_sessions/2026-12-07-rts-futuriste-mvp/revue-critique-gameplay-age1.md` (section 9).

## 1. En bref

- Le vertueux battait le prédateur 9 fois sur 10 en Normal surtout à cause d'une erreur du bot : le prédateur lançait toutes ses améliorations prédatrices en même temps, chacune jugée sur la même Cohésion, tombait à 21, en grève permanente, et n'accueillait jamais son génie (0 sur 200 parties sur `main`), donc ne pouvait jamais lancer de Projet planétaire.
  Corrigé : le bot planifie avec la Cohésion qui l'attend (recherches en cours, paliers climatiques à venir, ego du génie).
- Le bonus de défense à domicile d'une Cohésion haute passe de **+35 % à +25 %**.
  À 35 %, la force d'une armée chez elle doublait, et le prédateur ne battait plus le bot Équilibré du menu que 5 fois sur 39.
- Résultat contre le vertueux : en Normal, le prédateur gagne 35 parties sur 80 (44 %) au lieu de 26 sur 120 (22 %) sur `main` ; en Difficile, 51 sur 79 (65 %) au lieu de 42 sur 79 (53 %).
  Contre l'Équilibré, vertueux et prédateur font jeu égal (10 et 11 victoires sur 40) : un profil pur perd contre un joueur qui mélange, quelle que soit sa voie.
- Surélévation et Barrage de résidus coûtent plus cher : ils ne décident plus les parties.
- En chacun pour soi à 4, les quatre sièges gagnent (4, 6, 4, 6 sur 24 au lieu de 8, 0, 11, 3) ; à 3, un siège gagne encore la moitié des parties, à cause de la carte (section 5).
- Une recherche annulée est remboursée au prix payé, plus au prix du moment (constat de l'agent critique du code).
- Textes corrigés : la Chine n'a plus « un Ouvrier de plus au départ », la Dérégulation dit jusqu'où elle descend, les Engrais disent qu'ils finissent à -30 %, les améliorations de la Mine disent qu'elles valent aussi pour les forêts.
- L'outil headless jouait les sièges 2 et 3 avec des pays inexistants, donc sans génie ni bonus : les mesures à 3 et 4 joueurs étaient faussées ; un pays inconnu est maintenant refusé.

## 2. Vertueux contre prédateur

### 2.1 Diagnostic

Partie commentée `--bots normal:predator,normal:virtuous --seed 2`, avant correction :

| Minute | 4 | 5 | 6 | 9 | 11 | 17 |
| --- | --- | --- | --- | --- | --- | --- |
| Cohésion du prédateur (actuelle / cible) | 55/40 | 50/20 | 45/21 | 30/21 | 21/21 | 21/21 |
| Jauge du génie | 23 | 29 | 35 | 53 | 53 | 53 |

À la minute 5, le prédateur a six améliorations prédatrices en recherche dans six bâtiments différents, chacune achetée parce qu'elle « ne coûtait que » 3 à 6 points de Cohésion par rapport à la même cible.
Ensemble, elles coûtent 25 points ; la cible tombe de 40 à 20, la Cohésion suit à 5 points par minute, et la jauge du génie s'arrête à 53 pour toute la partie (fuite des cerveaux sous 30).
Deux erreurs s'y ajoutaient : le prédateur ignorait le malus sous 40, et ne comptait la fuite des cerveaux qu'une fois engagé vers le projet, trop tard.

Correctifs du bot :

- `SystemValuation.PlanningTarget` : la cible de Cohésion avec laquelle le bot juge un décret ou une recherche inclut les recherches déjà en file (leur effet ne commence qu'à la fin), les malus des paliers climatiques pas encore franchis, et l'ego du génie tant qu'il n'est pas accueilli.
- `SystemValuation.Cohesion` : le prédateur voit le malus sous 40 et la fuite des cerveaux ; il ignore toujours le bonus au-dessus de 70, c'est son caractère.
- Même fonction : l'Équilibré compte la défense à domicile du bonus au-dessus de 70 pour l'armée divisée par 10 (au lieu de 40).
  Sans cela, la seule planification faisait basculer le bot américain vers les décrets vertueux (l'ego de son génie le rapprochait du seuil) et pas le bot chinois, et les États-Unis gagnaient 34 Difficile contre Difficile sur 38.
  Après : 20 sur 36 (section 4).

Test : `Predator_bot_keeps_its_cohesion_above_strikes_and_hosts_its_genius` (`src/Sim.Tests/SkirmishSystemsTests.cs`) ; il échoue sur l'ancien code (Cohésion tombée à 21, génie jamais accueilli) et passe sur le nouveau.
La revue l'a confirmé sur 8 graines : Cohésion la plus basse du prédateur entre 31 et 37, génie toujours accueilli.

### 2.2 Le bonus de défense : de 35 % à 25 %

Au-dessus de 70 de Cohésion, les unités à moins de 24 cases de leur Centre de gouvernement font X % de dégâts en plus et en subissent X % de moins.
À 35 %, leur force effective double (1,35 / 0,65 = 2,1) ; à 25 %, elle est multipliée par 1,7.
Avec les Réservistes citoyens (+15 %), elle passait à 3 et passe à 2,3.

Graines 701 à 740, 40 parties par affrontement, bot corrigé, Normal (`apres-d*-profils-equilibre.txt`) :

| Bonus | Prédateur contre Équilibré | Prédateur contre vertueux | Équilibré contre vertueux | Vertueux Normal contre Équilibré Difficile |
| --- | --- | --- | --- | --- |
| 35 % | 5 / 34 | 17 / 23 | 22 / 18 | 11 / 27 |
| 25 % (retenu) | 11 / 29 | 22 / 18 | 29 / 10 | 15 / 23 |
| 20 % | 9 / 31 | 25 / 14 | 32 / 8 | 11 / 28 |
| 35 %, ancienne valeur du bot (armée / 40) | 16 / 24 | 17 / 23 | 25 / 14 | 24 / 16 |

Lecture :

- À 35 %, le prédateur ne bat presque jamais l'Équilibré, alors que le vertueux le bat 18 fois sur 40 : la défense doublée à domicile écrase la voie prédatrice, contraire à la décision « on peut gagner en étant une pourriture ».
- À 25 %, les deux profils purs font jeu égal contre l'Équilibré (11 et 10 victoires) et à peu près jeu égal entre eux.
- Avec l'ancienne valeur du bot, un vertueux Normal battait l'Équilibré Difficile 24 fois sur 40 : le niveau de difficulté pesait moins que la Cohésion.

Vertueux contre prédateur, 40 parties par graine de départ (`main-vp-*.txt`, `apres-d25-vp-*.txt`, `apres-fusion-vp-*.txt`) :

| | `main` (35 %, ancien bot) | Bot corrigé, 35 % | Bot corrigé, 25 % (retenu) |
| --- | --- | --- | --- |
| Normal, graines 601 | 26 / 14 | 30 / 10 | 24 / 16 |
| Normal, graines 101 | 37 / 3 | 26 / 14 | 21 / 19 |
| Normal, graines 201 | 31 / 9 | 26 / 14 | non mesuré |
| Difficile, graines 601 | 19 / 21 | 18 / 22 | 17 / 23 |
| Difficile, graines 101 | 18 / 21 | 17 / 23 | 11 / 28 |

Le prédateur est fort tôt (Difficile, parties finies vers 15 à 17 minutes), le vertueux tient sur la durée (Normal, parties de 18 à 25 minutes) : c'est la promesse du GDD.
Avant la fusion de `main`, sur 60 parties Normal commentées une à une, le vertueux gagnait 41 des 56 parties de plus de 17 minutes ; en Difficile, le prédateur gagnait 32 des 46 parties finies avant 17 minutes.

Facile contre Facile reste à 20 contre 0 pour le vertueux : ces parties sont une course au Projet planétaire (Facile n'attaque jamais le Centre spatial adverse), et la voie Puissance du prédateur coûte 5000 contre 3000 pour la Transition.
C'est la règle de Facile, laissée à Hugo.

## 3. Équilibre des améliorations

Mesure : le même bot contre lui-même privé d'une amélioration (`--series normal,normal-housing_raise`), 40 parties, graines 301 à 340, avant la fusion de `main`.

| Amélioration | Mesure de l'agent IA | Bot corrigé, ancien prix | Nouveau prix |
| --- | --- | --- | --- |
| Surélévation, Normal | 26 / 13 | 23 / 15 | 20 / 20 |
| Surélévation, Difficile | 21 / 17 | 24 / 15 | 17 / 23 |
| Barrage de résidus, Difficile prédateur | 31 / 9 | 26 / 13 | 21 / 19 |
| Barrage de résidus, Normal Équilibré | 11 / 29 | 17 / 22 | 19 / 21 |

- **Surélévation** : 100 Mat + 50 Cr en 30 s, passe à **150 Mat + 100 Cr en 40 s**.
  +5 de population par Quartier, c'est un demi-Quartier gratuit par Quartier, sans ses 2 MW : à l'ancien prix, tous les bots l'achetaient dans toutes les parties.
- **Barrage de résidus économique** : 50 Mat en 20 s, passe à **75 Mat + 50 Cr en 25 s**.
  +20 % sur tous les matériaux pour 50 Matériaux, c'était l'achat le plus rentable du jeu ; il reste la moins chère des trois améliorations de la Mine (les deux autres coûtent 150).
- Le bot Équilibré ne se trompe plus en l'achetant (problème remonté par l'agent IA) : il voit l'effet cumulé des malus de Cohésion.
- Engrais et Fracturation ne décident rien : 21 / 19 et 19 / 21 avec contre sans.

Jamais achetées par les bots en 30 minutes (48 joueurs-bots) : la Fusion compacte et les améliorations de la Centrale à fusion, le Captage de carbone, le Silicium au rabais, les Sociétés militaires privées, le Blindage réactif.
La fusion arrive après la fin des parties de bots (18 à 21 minutes) ; les autres sont dominées dans le calcul du bot par des options moins chères.
À revoir quand les parties dureront plus longtemps (âge 2).

## 4. Équilibre des nations et des niveaux

Graines 501 à 540, 40 parties (`main-series-40.txt`, `final-series-40.txt`) :

| Affrontement | `main` : A / B, victoires des États-Unis | Cette branche |
| --- | --- | --- |
| Facile contre Facile | 23 / 17, États-Unis 29 | 20 / 20, États-Unis 24 |
| Facile contre Normal | 0 / 40 | 0 / 40 |
| Facile contre Difficile | 0 / 40 | 0 / 40 |
| Normal contre Normal | 16 / 24, États-Unis 16 | 19 / 21, États-Unis 27 |
| Normal contre Difficile | 9 / 30 | 7 / 32 |
| Difficile contre Difficile | 20 / 18, États-Unis 24 | 17 / 19, États-Unis 20 |

L'échelle des niveaux tient (Difficile bat Normal 32 fois sur 39), Facile attaque toujours à 12 min 00.
Mesurer les nations avec des bots est fragile : la nation change les choix du bot Équilibré, et ces choix pèsent plus que les bonus des nations (section 2.1).
En profils fixes (vertueux contre vertueux, prédateur contre prédateur), les nations sont à égalité.

## 5. Chacun pour soi

Le choix de cible des bots est cyclique : parmi les adversaires à peu près aussi proches, chacun vise le suivant dans l'ordre des joueurs.
Le sens du cycle dépend maintenant de la parité de la graine (`BotContext.PickTarget`) ; l'équité vaut en moyenne sur les graines, pas pour une graine donnée.

| Normal, le même pays partout, 24 parties | `main` (sièges 0 / 1 / 2 / 3, nuls) | Cette branche |
| --- | --- | --- |
| 3 joueurs | 0 / 20 / 4, 0 nul | 1 / 13 / 8, 2 nuls |
| 4 joueurs | 8 / 0 / 11 / 3, 2 nuls | 4 / 6 / 4 / 6, 4 nuls |

Les parties nulles à 45 minutes augmentent un peu : quand personne n'est épargné, les sièges s'usent entre eux.
Reste à 3 joueurs : le siège 0 ne gagne presque jamais.
Cause probable, la carte : les trois départs sont sur un cercle, mais le kit de départ (forêts) est orienté par quadrant et non selon la direction réelle du centre, si bien que la marche vers l'ennemi le plus proche fait 57 cases pour le siège 0 et 52 pour les sièges 1 et 2 (`--players 3 --fairness`).
`MapGenerator` est le domaine de l'agent menu et multijoueur : remonté au coordinateur.

## 6. Incohérences corrigées

| Où | Avant | Après |
| --- | --- | --- |
| Chine | « construction +15 % plus rapide, un Ouvrier de plus au départ » alors que `ExtraStartingWorkers = 0` | « construction +15 % plus rapide » |
| Dérégulation | « Cohésion -10 puis -1 par minute » | « ... (jusqu'à -40) », comme le GDD |
| Engrais de synthèse (texte et GDD) | « -3 % par minute (jusqu'à -60 %) », qui se lit comme un rendement final de -60 % | « puis 3 points de moins par minute : nul après 10 min, -30 % après 20 », ce que fait le code |
| Barrage de résidus, Normes de sûreté | « Matériaux +X % » posé sur la Mine, alors que l'effet vaut aussi pour les forêts | « Matériaux récoltés +X % (forêts et gisements) » |
| Annulation d'une recherche | remboursée au prix du moment (`TechCost`) : un lancement mis en file à 250 puis annulé après les Lanceurs réutilisables rendait 150 | remboursée au prix payé, gardé par entrée de file (`Entity.ResearchPaid`, dans l'empreinte d'état et le dump de désynchronisation) ; test `A_cancelled_research_refunds_the_price_paid_not_the_price_of_the_moment` |
| GDD, section 4 | tableau de la feuille de route avec deux lignes d'en-tête | une seule |
| GDD, section 3 | les 27 améliorations de bâtiments absentes du document de référence | courte section, avec la somme de leurs malus de Cohésion (-45) |
| Outil headless | pays « india » et « eu » inconnus du contenu, joués sans génie ni bonus | États-Unis et Chine en alternance ; un pays inconnu dans `--nations` arrête l'outil |

Aujourd'hui les coûts ne font que baisser (Lanceurs réutilisables, génie américain) : l'ancien remboursement faisait perdre de l'argent au joueur, il ne permettait pas d'en gagner ; il l'aurait permis dès qu'un modificateur de coût augmente.

## 7. Constats sans correction

- **Le climat va deux fois plus vite à 4 joueurs.** Les émissions s'additionnent : en un contre un, +1,5 °C vers 11 minutes, +2,0 °C vers 15, +2,5 °C vers 20 ; à 4 joueurs, +2,8 °C dès 15 minutes et +5,0 °C à 25.
  Le GDD annonce des paliers vers 15, 20 et 25 minutes, ce qui n'est déjà plus vrai en un contre un.
- **La voie vertueuse monte à 100 sans effort** (les options vertueuses rapportent plus de 50 points), alors que le prédateur dispose d'environ 25 points avant le malus et les grèves pour une centaine de points d'options prédatrices.
  Un prédateur ne peut prendre qu'une partie de ses options et n'a aucun moyen de « racheter » de la Cohésion.
- **La dérive à venir de la Dérégulation en vigueur** n'est pas comptée par le bot : il la voit à sa valeur du moment, et le prédateur se tient à 31-33 de Cohésion, juste au-dessus des grèves (30).
- **Une nation inconnue joue sans rien** dans `Simulation` ; le client ne propose que des pays du contenu, seul l'outil headless était touché.

## 8. À trancher par Hugo

1. **Bonus de défense à domicile** : je l'ai baissé de 35 % à 25 % (section 2.2).
   Revenir à 35 % rend la voie vertueuse « tortue » quasi imbattable chez elle ; descendre à 20 % fait gagner le prédateur 6 fois sur 10 contre le vertueux.
2. **Un levier prédateur pour la Cohésion** : par exemple un décret « Médias aux ordres » (Cohésion +10 contre des Crédits, étiquette prédatrice), pour qu'une « pourriture » tienne sa population autrement qu'en renonçant à ses options.
   Mécanique nouvelle, donc à décider.
3. **Climat à plusieurs joueurs** : garder l'addition des émissions (plus de pollueurs, facture plus rapide, c'est le message) ou les diviser par le nombre de joueurs sur deux, pour que les paliers tombent aux mêmes minutes à 2 et à 4.
4. **Règle de Facile** (déjà remontée par l'agent IA) : Facile contre Facile est gagné par le projet le moins cher ; cette critique ne la change pas.

## 9. Revue adverse

Un sous-agent a relu les commits et ce rapport sans rien modifier ; rapport complet : `_sessions/2026-12-07-rts-futuriste-mvp/revue-critique-gameplay-age1.md`.
Rien de bloquant ; justesse de `PlanningTarget` (pas de double comptage), déterminisme et textes vérifiés.

Corrigés :

- Le test du remboursement passait aussi avec l'ancien code (les modificateurs sont recalculés après les ordres dans `Step`) : il avance d'un tick et vérifie le nouveau prix avant d'annuler ; il échoue maintenant sans le correctif.
- Le prédateur perdait beaucoup plus contre l'Équilibré (8 à 3 sur 20) à cause de la nouvelle valeur de la défense dans le bot : confirmé sur 40 parties (13 / 26 sur `main`, 5 / 34 avec le bot corrigé), d'où le bonus à 25 % (11 / 29) et la mesure ajoutée en section 2.2.
- Le commentaire du cycle de cibles citait une mesure faite avec un siège sans pays ; `PerfMode` jouait encore « india » et « eu » ; un pays inconnu est refusé ; le dump de désynchronisation écrit le prix payé ; le GDD dit « en général moins chère » (la prédatrice de la Base militaire coûte 200 contre 175) ; phrases du rapport.

Écartés :

- La dérive à venir de la Dérégulation (section 7) : la marge de 1 à 3 points au-dessus des grèves suffit dans les mesures, et la compter rendrait le prédateur plus timide encore.
- L'équité du cycle de cibles seulement en moyenne sur les graines, avec la graine 1 par défaut au menu : un joueur humain n'est visé que par un bot à la fois dans les deux sens.

## 10. Vérifications

- `dotnet build Kardashev.slnx` : 0 avertissement.
- `dotnet test Kardashev.slnx` : Sim 191 réussis et 1 ignoré (déjà ignoré sur `main`), Net 34 réussis.
- `--selftest` après fusion de `main` : 127/127 en 1600x900 et en 1280x720 ; captures du Gouvernement et des recherches regardées (le texte de la Dérégulation tient dans sa carte).
