# Rapport du lot 7a de l'âge 2 : les bots restent sur Terre

Lot 7a de `plan-technique-age2.md` (section 8 et section 12) : `BotContext` et tous les modules de `src/Bots` ne lisent que les entités de la Terre et ne donnent d'ordres qu'à elles.

## Ce que le lot 1 avait déjà fait

- `BotContext.Refresh`, qui construit à chaque réflexion les listes du bot (ouvriers, armée, bâtiments, ennemis, gisements), saute les entités hors de la Terre (`e.Theatre != Simulation.Ground`).
  Tous les modules (construction, économie, armée, tactique, systèmes, plan planétaire) ne travaillent que sur ces listes : toutes leurs recherches d'ennemi le plus proche restent donc sur la Terre.
- `BasicBot`, le bot scripté de référence, filtre ses propres entités, ses gisements, ses fermes et le QG ennemi visé sur la Terre.
- `Placement` et `TacticsModule.Slot` lisent la carte de la Terre (`Theatres[Simulation.Ground].Map`).

## Ce qui restait, corrigé ici

Les modules retrouvaient encore des entités par identifiant avec `Simulation.Get`, qui rend une entité de n'importe quelle carte.
Une entité ne change jamais de carte et un ordre ne vise jamais une autre carte : le seul identifiant lu par un bot qui peut déjà désigner une autre carte est celui du Centre spatial d'un Projet planétaire (`PlayerState.PlanetarySpaceportId`), car la simulation accepte de lancer le Projet depuis un Centre spatial de n'importe quelle carte.

- Nouveau `BotContext.OnEarth(id)` : l'entité vivante de cet identifiant si elle est sur la Terre, sinon rien.
- Il remplace `Sim.Get` partout dans `src/Bots/Skirmish` : escouades mémorisées de la tactique (harcèlement, blessés au repos, vague en cours, purgées à chaque réflexion), cible courante d'une unité (`Engaged`, `FocusFire`), Centre spatial du joueur (point de rassemblement) et Centre spatial ennemi à abattre (`SystemsModule.EnemyPlanetarySpaceport`), source d'un ouvrier (`EconomyModule.GathersFood`).
  Pour les autres recherches, c'est une garde uniforme, sans effet aujourd'hui.
- `BasicBot.StrikeEnemyPlanetaryProject` cherche le premier Projet ennemi dont le Centre spatial est sur la Terre (et non le premier Projet ennemi, écarté ensuite s'il est ailleurs, ce qui aurait ignoré un second ennemi à plus de deux joueurs).
- `BasicBot.MoveFarmersToMaterials` ne prend pour fermier qu'un ouvrier dont la ferme est sur la Terre.
- Restent volontairement sur toutes les cartes les règles de la simulation que le bot interroge (`HasCompletedBuilding`, `MeetsRequirements`, `PlanetaryBlocker`) : ce sont les règles du jeu, pas une lecture du bot, et le lot 4 décidera si elles deviennent par carte.
- `src/Bots/Balance/CombatBench.cs` (banc d'équilibrage en bac à sable, une seule carte) n'est pas un bot de partie : inchangé.

## Tests

### Aucun ordre ni aucune cible hors de la Terre

`src/Sim.Tests/BotTheatreTests.cs`, deux théories, 10 cas, 10 s en tout.

Première théorie, jouée pour les quatre niveaux (Facile, Normal, Difficile, Basique), 14 minutes de jeu, 1 à 3 s par niveau.

- Bac à sable de 64 cases, plus un second théâtre (`SandboxAddTheatre`).
- Sur la Terre : pour chaque joueur, six ouvriers, un gisement de minerai et une forêt ; une armée de 40 unités pour le joueur 0 (pour qu'il attaque pendant le test), 4 pour le joueur 1.
- Sur l'autre carte, aux mêmes coordonnées que la base terrestre de chaque joueur : ses propres ouvriers, fantassins, une caserne et une ferme, des soldats ennemis au milieu, des gisements, et un QG ennemi leurre plus proche que le vrai QG ennemi, dans un coin où rien de terrestre ne va.
- Vérifié à chaque ordre de chaque bot : toutes les unités commandées sont sur la Terre ; la cible d'un ordre sur une entité (`Interact`) est sur la Terre ; aucun déplacement, attaque, patrouille ni point de ralliement ne vise le QG leurre.
- Garde-fou contre un test vide : les bots donnent des ordres sur des entités (40 à 618 selon le niveau) et le joueur 0 lance des attaques vers le vrai QG ennemi (de 11 ordres pour Facile à 714 pour Difficile ; Basique n'en donne qu'un, donc l'attaque n'est pas exigée pour lui, pour qu'un réglage d'équilibrage ne casse pas ce test).
- Le test échoue bien quand on retire les filtres (vérifié par mutation) :
  - filtre de `BotContext.Refresh` retiré : Facile, Normal et Difficile échouent au premier tick (un ouvrier envoyé sur un gisement de l'autre carte) ;
  - seuls les bâtiments ennemis de l'autre carte laissés visibles : Facile, Normal et Difficile échouent à leur première attaque (marche vers le QG leurre) ;
  - filtres de `BasicBot` retirés : Basique échoue au premier tick.

Seconde théorie, pour Normal, Difficile et Basique (Facile ignore le Projet ennemi), 20 s de jeu : un Centre spatial ennemi dont le Projet planétaire est en cours, posé sur la Terre ou sur l'autre carte.
- Sur la Terre, le bot l'attaque (témoin positif) ; sur l'autre carte, aucun ordre ne le vise.
- Mutation : `OnEarth` ramené à `Sim.Get` et le filtre de `BasicBot` retiré, les trois cas « autre carte » échouent ; filtre des fermes de `BasicBot` retiré, Basique échoue dans la première théorie.

### Mêmes résultats qu'avant à graine égale

`--series` affiche désormais toutes les empreintes finales (section « Empreintes finales »), pas seulement celle de la première graine de chaque affrontement, pour comparer deux versions sans ambiguïté.
Ce changement de `src/Headless/SeriesMode.cs` a été fait en premier, puis la référence enregistrée sur `main` avant toute modification des bots.

| Commande | Avant (`main`) | Après |
| --- | --- | --- |
| `--series easy,normal,hard --games 10 --minutes 45` | 60 parties | sortie identique à l'octet près (hors ligne de temps de calcul), 60 empreintes égales |
| `--series easy,normal,hard --games 6 --minutes 45 --seed 100` | 36 parties | 36 empreintes égales |
| `--teams 2v2 --games 4 --minutes 40` | 4 parties | sortie identique |
| `--perf --seed 1 --minutes 30` | `ab62eadf1b09ae74`, mêlée `7b6e9a3076db61db` | mêmes empreintes |

Résultats de la série de référence (graines 1 à 10, inchangés) :

| Affrontement | Victoires A / B | Durée moyenne |
| --- | --- | --- |
| Facile contre Facile | 4 / 6 | 33,7 min |
| Facile contre Normal | 0 / 10 | 14,2 min |
| Facile contre Difficile | 0 / 10 | 12,9 min |
| Normal contre Normal | 8 / 2 | 20,5 min |
| Normal contre Difficile | 2 / 8 | 18,8 min |
| Difficile contre Difficile | 3 / 7 | 16,5 min |

## Coût de la recherche de l'ennemi le plus proche

Mesure faite par instrumentation temporaire (chronomètres autour de chaque module de `SkirmishBot.Think` et de `Simulation.FindNearestEnemy`), retirée ensuite, sur `--perf --seed 1 --minutes 30` en Release : match à 4 bots Difficile, fini à 21 min 27, 424 unités au pic, deux mesures concordantes.

| Poste | ms par tick (moyenne sur 25 742 ticks) |
| --- | --- |
| Simulation entière (`Step`) | 0,110 à 0,127 |
| dont `FindNearestEnemy` (simulation : acquisition de cible des soldats inactifs et des tourelles, 9,7 appels par tick) | 0,016 |
| 4 bots entiers | 0,031 à 0,034 |
| dont tactique (toutes les recherches d'ennemi proche des bots : défense, tir concentré, harcèlement, siège, repli) | 0,004 |
| dont économie | 0,016 |
| dont systèmes | 0,009 |
| dont rafraîchissement de `BotContext` | 0,003 |

- Côté bots, toutes les recherches d'ennemi proche réunies coûtent 0,004 ms par tick pour quatre bots, soit 3 % du tick.
  Un index ne peut rien gagner de mesurable : je n'en ai pas fait.
- Côté simulation, `FindNearestEnemy` coûte 0,016 ms par tick, 13 % de `Step`.
  Un index y serait une modification de `src/Sim`, hors du périmètre de ce lot (le lot 3 y travaille) ; à 13 % il ne presse pas non plus.
- Écart avec la critique du code (`critique-code-age1.md` : 1,2 ms par tick à 4 bots Difficile, la moitié dans `FindNearestEnemy`) : je ne le retrouve pas.
  Le scénario militaire à 2 bots Difficile, mesuré à 0,87 ms par la critique, donne aujourd'hui 0,14 ms par tick bots compris (`--scenario militaire --minutes 5`).
  Hypothèse, non vérifiée : la critique a mesuré une compilation Debug, ou avant une optimisation fusionnée depuis ; le lot 1 mesurait déjà 0,115 ms sur le même match.
- À refaire au lot 8 : le cas « deux théâtres pleins » de `--perf`, où la simulation parcourt toutes les entités des deux cartes à chaque recherche (le filtre de carte de `FindNearestEnemy` élimine vite les autres, mais le parcours reste linéaire).

## Vérifications de « fini »

- `dotnet build Kardashev.slnx` : 0 avertissement, 0 erreur.
- `dotnet test Kardashev.slnx` : Sim 221 réussis et 1 ignoré (dont les 10 nouveaux), Net 39 réussis.
- `--series easy,normal,hard --games 10 --minutes 45` relancé après les corrections de la revue : toujours identique à `main`.
- `--selftest` : 127/127 en 1600 x 900 et en 1280 x 720 ; captures principales regardées, rien d'anormal (le client n'est pas touché par ce lot).
- Revue adverse par un sous-agent : voir la section suivante.

## Revue adverse

Un sous-agent a relu le commit et tout `src/Bots`, et fait ses propres mutations dans une copie : rien de bloquant.

| Constat | Suite |
| --- | --- |
| Le seul cas réel (Centre spatial d'un Projet sur une autre carte) n'était pas testé : remettre `Sim.Get` partout laissait les tests verts | Corrigé : seconde théorie, qui échoue avec `Sim.Get` |
| Commentaire de `OnEarth` trop large (« n'importe quel identifiant ») | Corrigé : il nomme le seul cas réel et dit que le reste est une garde uniforme |
| `BasicBot` écartait le Centre spatial après avoir choisi l'ennemi, et pouvait rater un second ennemi | Corrigé : filtre dans la recherche |
| `BasicBot.MoveFarmersToMaterials` lisait encore `sim.Get` sans filtre | Corrigé |
| Filtre des fermes de `BasicBot` non couvert | Corrigé : une ferme sur l'autre carte, le test échoue sans le filtre |
| Attaque exigée de Basique, qui n'en lance qu'une en 14 minutes : fragile | Corrigé : exigée seulement des trois niveaux du bot d'escarmouche |
| `HasCompletedBuilding(spaceport)`, toutes cartes, sert des choix du bot (recherche Fusion, estimation du Projet) ; population et énergie encore nationales | Écarté pour ce lot : sans effet tant que le Centre spatial n'existe que sur Terre ; à reprendre au lot 4 avec le réseau électrique et la population par carte (section 3.6 du plan) |

## Ce qui reste

- Lot 4 : `PlanetaryPlan` et `TacticsModule` doivent lire `PlanetaryDone` ; les appels de bot à `HasCompletedBuilding` et les compteurs nationaux (population, énergie) à revoir quand ils deviendront par carte.
- Lot 7b : le module de l'orbite, qui lira l'autre carte avec ses propres listes.
