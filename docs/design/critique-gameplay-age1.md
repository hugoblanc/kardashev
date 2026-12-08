# Critique du gameplay de l'âge 1 : règles, chiffres et stratégie des bots

Critique faite le 8 décembre 2026, avant de passer à l'âge 2, sur `main` à `e5bb9a2`.
Périmètre : les règles et les chiffres (`src/Sim`, `src/Sim/Content`) et la stratégie des bots (`src/Bots`) ; l'interface est critiquée par un autre agent.
Non touché, parce que l'agent « ouvriers » y travaille : la récolte et le déplacement des ouvriers.
Mesures brutes, avant et après : `_sessions/2026-12-07-rts-futuriste-mvp/mesures-critique-gameplay/` (fichiers `avant-*` et `apres-*`).
Toutes les mesures viennent de l'outil headless (`--series`, `--bots`, `--players`), carte de 96, 45 minutes au plus ; dans une série, les deux niveaux changent de côté à chaque graine, et les pays sont fixés par siège (États-Unis au siège 0, Chine au siège 1).
À 20 parties, l'écart dû au hasard est de l'ordre de 3 victoires ; à 40 parties, de 4 ; seules les tendances nettes comptent.

## 1. En bref

- Le vertueux battait le prédateur 9 fois sur 10 en Normal surtout à cause d'une erreur du bot, pas d'une règle : le prédateur lançait toutes ses améliorations prédatrices en même temps, chacune jugée sur la même Cohésion, et tombait à 21 de Cohésion, en grève permanente et sans jamais accueillir son génie (0 sur 60 parties), donc sans jamais pouvoir lancer de Projet planétaire.
- Corrigé dans le bot : il planifie maintenant avec la Cohésion qui l'attend (recherches en cours, paliers climatiques à venir, ego du génie).
  Le prédateur accueille son génie 55 fois sur 60 et gagne 14 parties sur 40 en Normal (7 avant) et 27 sur 39 en Difficile (31 avant).
  Tous niveaux confondus, vertueux et prédateur sont à égalité : 38 victoires contre 41.
- Le bonus de défense de +35 % près du Centre de gouvernement est gardé : une fois le bot corrigé, le baisser fait gagner le prédateur presque partout (mesures en section 2.2).
  Le choix de la valeur revient à Hugo (section 6).
- Surélévation et Barrage de résidus coûtent plus cher : ils ne décident plus les parties (de 2 contre 1 à égalité).
- En chacun pour soi à 3, le siège 1 gagnait 19 parties sur 24 ; il en gagne 12 sur 24 (4, 12 et 6 pour les trois sièges).
  À 4, le siège 1 ne gagnait jamais (10, 0, 7, 3) ; c'est maintenant 5, 4, 5, 4.
  Le reste de l'écart à 3 vient de la carte (section 5).
- Textes corrigés : la Chine n'a plus « un Ouvrier de plus au départ » qu'elle n'avait pas, la Dérégulation dit jusqu'où elle descend, les Engrais disent qu'ils finissent à -30 %.
- L'outil headless jouait les sièges 2 et 3 avec des pays inexistants (« india », « eu »), donc sans génie ni bonus : les mesures à 3 et 4 joueurs étaient faussées.

## 2. Vertueux contre prédateur

### 2.1 Diagnostic

Partie commentée `--bots normal:predator,normal:virtuous --seed 2`, avant correction :

| Minute | 4 | 5 | 6 | 9 | 11 | 17 |
| --- | --- | --- | --- | --- | --- | --- |
| Cohésion du prédateur (actuelle / cible) | 55/40 | 50/20 | 45/21 | 30/21 | 21/21 | 21/21 |
| Jauge du génie | 23 | 29 | 35 | 53 | 53 | 53 |

À la minute 5, le prédateur a six améliorations prédatrices en recherche dans six bâtiments différents, chacune achetée parce qu'elle « ne coûtait que » 3 à 6 points de Cohésion par rapport à la même cible.
Ensemble, elles coûtent 25 points ; la cible passe de 40 à 20, la Cohésion suit à 5 points par minute, et la jauge du génie s'arrête à 53 pour toute la partie (fuite des cerveaux sous 30).
Comme le Projet planétaire demande le génie, le prédateur ne pouvait plus gagner que par la conquête, avec grèves et malus de production.
Deux autres erreurs du bot s'y ajoutaient : le prédateur ignorait le malus sous 40 et ne comptait la fuite des cerveaux qu'une fois engagé vers le projet, c'est-à-dire trop tard.

Correctif (`src/Bots/Skirmish/SystemValuation.cs`, `PlanningTarget`) : la cible de Cohésion avec laquelle le bot juge un décret ou une recherche inclut les recherches déjà en file (leur effet ne commence qu'à la fin), les malus des paliers climatiques pas encore franchis, et l'ego du génie tant qu'il n'est pas accueilli.
Le prédateur voit aussi le malus sous 40 et la fuite des cerveaux ; il ignore toujours le bonus au-dessus de 70, c'est son caractère.
Test : `Predator_bot_keeps_its_cohesion_above_strikes_and_hosts_its_genius` (`src/Sim.Tests/SkirmishSystemsTests.cs`) ; il échoue sur l'ancien code (Cohésion tombée à 21, génie jamais accueilli) et passe sur le nouveau.

Même partie après correction : la Cohésion du prédateur ne descend plus sous 33, il garde trois améliorations prédatrices de plus que le vertueux n'en a de vertueuses en moins, et accueille son génie.

### 2.2 Mesures

Graines 601 à 640, 40 parties par affrontement (`avant-vp-40.txt`, `apres-vp-40.txt`) :

| Affrontement | Avant : vertueux / prédateur / nuls | Après |
| --- | --- | --- |
| Normal | 32 / 7 / 1 | 26 / 14 / 0 |
| Difficile | 9 / 31 / 0 | 12 / 27 / 1 |

Graines 1 à 20 (`avant-profils-*.txt`, `apres-profils-*.txt`) :

| Affrontement | Avant | Après | Génie du prédateur avant / après | Projets du prédateur avant / après |
| --- | --- | --- | --- | --- |
| Facile | 20 / 0 / 0 | 20 / 0 / 0 | 60 / 60 | 31 / 33 sur 60 |
| Normal | 16 / 3 / 1 | 15 / 5 / 0 | 0 / 55 sur 60 | 0 / 2 sur 60 |
| Difficile | 8 / 12 / 0 | 8 / 12 / 0 | 21 sur 60 après | 0 / 0 |

Lecture : le prédateur est fort tôt (Difficile, parties finies avant 17 minutes), le vertueux tient sur la durée (Normal, parties de 17 à 25 minutes).
Sur 60 parties Normal et 60 Difficile commentées une à une, avant le réglage final du bot : en Normal, le vertueux gagne 41 des 56 parties qui durent plus de 17 minutes ; en Difficile, le prédateur gagne 32 des 46 parties finies avant 17 minutes.
C'est exactement la promesse du GDD : « la voie prédatrice est plus forte tôt, la voie vertueuse plus solide ensuite ; on peut gagner en étant une pourriture ».

Facile contre Facile reste à 20 contre 0 : ces parties sont une course au Projet planétaire (Facile n'attaque jamais le Centre spatial adverse), et la voie Puissance du prédateur coûte 5000 contre 3000 pour la Transition.
C'est la règle de Facile, laissée à Hugo (section 6).

### 2.3 Le bonus de défense de +35 %

Au-dessus de 70 de Cohésion, les unités à moins de 24 cases de leur Centre de gouvernement font 35 % de dégâts en plus et en subissent 35 % de moins : leur force effective au combat double (1,35 / 0,65 = 2,1).
Avec les Réservistes citoyens (+15 %), elle triple (1,5 / 0,5, la réduction de dégâts étant plafonnée à 50 %).
Le chiffre est fort, mais ce n'est pas lui qui faisait perdre le prédateur.
Balayage après correction du bot, graines 101 à 140, 40 parties par case (vertueux / prédateur) :

| Bonus de défense | Normal | Difficile | Total vertueux |
| --- | --- | --- | --- |
| 35 % (gardé) | 24 / 16 | 16 / 24 | 50 % |
| 25 % | 19 / 21 | 12 / 28 | 39 % |
| 20 % | 15 / 25 | 11 / 28 | 33 % |
| 15 % | 16 / 24 | 6 / 34 | 28 % |

Sur d'autres graines (601 à 640), 25 % donne 11 / 28 en Normal et 9 / 31 en Difficile : le prédateur domine.
Les Réservistes citoyens ne décident pas les parties : 21 contre 18 pour le vertueux qui les achète contre le même sans.
Je garde donc 35 %, et je remonte la question à Hugo : un joueur humain qui défend chez lui avec une Cohésion haute double sa force, ce qui fait de la voie vertueuse une voie « tortue ».

## 3. Équilibre des améliorations

Mesure : le même bot contre lui-même privé d'une amélioration (`--series normal,normal-housing_raise`), 40 parties, graines 301 à 340.

| Amélioration | Avant correction du bot (agent IA) | Bot corrigé, ancien prix | Nouveau prix |
| --- | --- | --- | --- |
| Surélévation, Normal | 26 / 13 | 23 / 15 | 20 / 20 |
| Surélévation, Difficile | 21 / 17 | 24 / 15 | 17 / 23 |
| Barrage de résidus, Difficile prédateur | 31 / 9 | 26 / 13 | 21 / 19 |
| Barrage de résidus, Normal prédateur | 24 / 16 | 21 / 19 | non mesuré |
| Barrage de résidus, Normal Équilibré | 11 / 29 | 17 / 22 | 19 / 21 |

- **Surélévation** : 100 Mat + 50 Cr en 30 s, passe à **150 Mat + 100 Cr en 40 s**.
  +5 de population par Quartier, c'est la moitié d'un Quartier gratuit par Quartier construit, sans les 2 MW qu'il consomme : à l'ancien prix, tous les bots l'achetaient dans toutes les parties.
- **Barrage de résidus économique** : 50 Mat en 20 s, passe à **75 Mat + 50 Cr en 25 s**.
  +20 % sur tous les matériaux pour 50 Matériaux, c'était l'achat le plus rentable du jeu ; il reste la moins chère des trois améliorations de la Mine (les deux autres coûtent 150).
- Le bot Équilibré ne se trompe plus en l'achetant (le problème remonté par l'agent IA) : il voit maintenant l'effet cumulé des malus de Cohésion (section 2.1).
- Engrais et Fracturation ne décident rien : 21 / 19 et 19 / 21 avec contre sans.

Fréquence d'achat sur 48 joueurs-bots (8 graines, Normal Équilibré, Normal vertueux et prédateur, Difficile ; 30 minutes) : jamais achetées, la Fusion compacte et les trois améliorations de la Centrale à fusion, le Captage de carbone, le Silicium au rabais, les Sociétés militaires privées, le Blindage réactif.
Ce n'est pas un défaut des règles : la fusion arrive après la fin des parties de bots (18 à 21 minutes), et les autres sont dominées dans le calcul du bot par des options moins chères.
À regarder quand les parties dureront plus longtemps (âge 2).

## 4. Équilibre des nations (pour information, la décision reste à Hugo)

Mesurer l'équilibre entre les États-Unis et la Chine avec des bots est fragile : la nation change les choix du bot Équilibré, et ces choix pèsent plus que les bonus des nations.
Avant correction, sur les graines 501 à 540, la Chine gagnait 28 des 39 Normal contre Normal et 25 des 37 Difficile contre Difficile.
Après la seule correction de la planification de Cohésion, les États-Unis gagnaient 30 sur 39 et 34 sur 38 : l'ego du génie américain (-5) faisait basculer le bot américain vers les décrets vertueux et le bonus au-dessus de 70, pas le bot chinois.
Le bot Équilibré sous-estimait ce bonus (sa part armée, la défense à domicile, valait l'armée divisée par 40) ; il la compte maintenant pour l'armée divisée par 10, et les nations reviennent près de l'égalité (`apres-nations-40.txt`) :

| Affrontement, graines 501 à 540 | Victoires des États-Unis avant | Après |
| --- | --- | --- |
| Facile contre Facile | 38 / 40 | 28 / 40 |
| Normal contre Normal | 11 / 39 | 24 / 39 |
| Difficile contre Difficile | 12 / 37 | 27 / 40 |

En profils fixes (vertueux contre vertueux, prédateur contre prédateur), les nations sont à égalité (9 à 13 sur 20 selon le cas) : l'écart vient du bot Équilibré, pas des bonus.
Facile contre Facile reste favorable aux États-Unis (28 sur 40) : c'est la course au projet signalée par l'agent IA.

## 5. Chacun pour soi

Le choix de cible des bots est cyclique : parmi les adversaires à peu près aussi proches, chacun vise le suivant dans l'ordre des joueurs.
Dans un sens fixe, le même siège n'était jamais attaqué en premier.
Le sens du cycle dépend maintenant de la parité de la graine (`BotContext.PickTarget`), et l'outil headless ne joue plus de pays inexistants.

| Normal, trois fois ou quatre fois les États-Unis, 24 parties | Avant (sièges 0 / 1 / 2 / 3, nuls) | Après |
| --- | --- | --- |
| 3 joueurs | 3 / 19 / 2, 0 nul | 4 / 12 / 6, 2 nuls |
| 4 joueurs | 10 / 0 / 7 / 3, 4 nuls | 5 / 4 / 5 / 4, 6 nuls |
| 3 joueurs, Difficile | non mesuré | 7 / 5 / 7, 5 nuls |

Reste à 3 joueurs : le siège 1 gagne encore la moitié des parties Normal et le siège 0 rarement.
La cause probable est la carte, pas la règle : les trois départs sont bien sur un cercle, mais le kit de départ (forêts) est orienté par quadrant et non selon la direction réelle du centre, si bien que la marche vers l'ennemi le plus proche fait 57 cases pour le siège 0 et 52 pour les sièges 1 et 2 (`--players 3 --fairness`).
`MapGenerator` est le domaine de l'agent menu et multijoueur : remonté au coordinateur.

## 6. Incohérences corrigées

| Où | Avant | Après |
| --- | --- | --- |
| Chine (`GameContent.Age1Systems.cs`) | « construction +15% plus rapide, un Ouvrier de plus au départ » alors que `ExtraStartingWorkers = 0` (GDD, arbitrage 12) | « construction +15% plus rapide » |
| Dérégulation | « Cohésion -10 puis -1 par minute » | « ... (jusqu'à -40) », comme le GDD |
| Engrais de synthèse (texte et GDD) | « -3% par minute (jusqu'à -60%) », qui se lit comme un rendement final de -60 % | « puis 3 points de moins par minute : nul après 10 min, -30% après 20 », ce que fait le code (+30 puis une dérive plafonnée à -60) |
| Barrage de résidus, Normes de sûreté | « Matériaux +X% » posé sur la Mine, alors que l'effet porte aussi sur les forêts | « Matériaux récoltés +X% (forêts et gisements) », comme les Engins électriques |
| GDD, section 4 | tableau de la feuille de route avec deux lignes d'en-tête | une seule |
| GDD, section 3 | les 27 améliorations de bâtiments absentes du document de référence | courte section « Améliorations de bâtiments », avec la somme de leurs malus de Cohésion (-45) |
| Outil headless | pays par défaut « india » et « eu », inconnus du contenu : sièges sans génie ni bonus | États-Unis et Chine en alternance |

## 7. Constats sans correction

- **Le climat va deux fois plus vite à 4 joueurs.** Les émissions s'additionnent : en un contre un, +1,5 °C vers 11 minutes, +2,0 °C vers 15, +2,5 °C vers 20 ; à 4 joueurs, +2,8 °C dès 15 minutes et +5,0 °C à 25, tous les paliers franchis vers 13 minutes.
  Le GDD annonce des paliers vers 15, 20 et 25 minutes, ce qui n'est déjà plus vrai en un contre un.
  À trancher par Hugo (section 8).
- **Une nation inconnue joue sans rien.** `Simulation` accepte un pays absent du contenu et le joue sans bonus ni génie ; le client ne propose que des pays du contenu, donc seul l'outil headless était touché.
- **La voie vertueuse cumule tout.** Elle atteint 100 de Cohésion sans effort (les options vertueuses rapportent plus de 50 points), ce qui donne +10 % partout et la défense doublée, alors que le prédateur dispose d'environ 25 points de marge avant le malus et les grèves pour une centaine de points d'options prédatrices.
  Le prédateur ne peut donc prendre qu'une partie de ses options ; c'est voulu, et après correction du bot l'équilibre tient, mais un prédateur humain n'a aucun moyen de « racheter » de la Cohésion sans renoncer à ses options.
- **Facile contre Facile est une course au projet** gagnée par la voie la moins chère (Transition), donc par le vertueux 20 fois sur 20 ; règle de Facile laissée à Hugo, comme demandé.
- **Difficile contre Normal** : Difficile gagne 24 à 31 parties sur 39 selon les graines et les pays (30 sur 39 avant) ; l'échelle des niveaux tient, un peu moins nettement sur certaines graines.

## 8. À trancher par Hugo

1. **Bonus de défense à domicile** : garder +35 % (force doublée chez soi, vertueux et prédateur à égalité sur l'ensemble des niveaux) ou descendre à +25 % (force multipliée par 1,7, le prédateur gagne alors 6 parties sur 10).
   Ma recommandation : garder 35 % tant que la voie vertueuse doit rester la plus solide, et revoir après des parties humaines.
2. **Un levier prédateur pour la Cohésion** : par exemple un décret « Médias aux ordres » (Cohésion +10 contre des Crédits, étiquette prédatrice), qui permettrait à une « pourriture » de tenir sa population autrement qu'en renonçant à ses options.
   Mécanique nouvelle, donc à décider.
3. **Climat à plusieurs joueurs** : garder l'addition des émissions (plus de pollueurs, plus vite la facture, c'est le message) ou diviser les émissions par le nombre de joueurs sur deux, pour que les paliers tombent aux mêmes minutes à 2 et à 4.
4. **Règle de Facile** (déjà remontée par l'agent IA) : Facile contre Facile est gagné par le projet le moins cher ; cette critique ne la change pas.

## 9. Vérifications

- `dotnet build Kardashev.slnx` : 0 avertissement.
- `dotnet test Kardashev.slnx` : Sim 167 réussis et 1 ignoré (déjà ignoré sur `main`), Net 34 réussis.
- `--selftest` : 125/125 en 1600x900, 123/123 en 1280x720 ; captures du Gouvernement et des recherches regardées (le texte de la Dérégulation tient dans sa carte).
- Revue adverse : section 10.
