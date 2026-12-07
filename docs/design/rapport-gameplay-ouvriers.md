# Rapport : ouvriers, formation, suppression et réparation (simulation)

Session du 7 décembre 2026, retours de Hugo après une vraie partie.
Branche `worktree-agent-af681718b3b267a52`, commits `8972749`, `aebcebd` et `a03cda5`.
Seule la simulation (`src/Sim`), un bot (`src/Bots/Skirmish/TacticsModule.cs`) et les tests ont changé ; `game/` n'est pas touché.

## Ce qui est corrigé

### 1. Les bûcherons passent à l'arbre suivant

Cause : quand un nœud était épuisé, `FindReplacementSource` cherchait l'ancien nœud dans l'index des entités pour savoir quel type de source chercher.
Or le nœud épuisé en est retiré en fin de tick (`CleanupDead`), donc la recherche ne trouvait jamais rien et l'ouvrier rapportait sa charge puis restait inactif.
Correctif : l'ouvrier mémorise le type et la position de sa dernière source (`GatherSourceDef`, `GatherSourceIsFarm`, `GatherSourcePos`) et cherche le nœud de même type le plus proche dans un rayon de 12 cases autour de l'ancien.
Test qui échouait avant : `A_lumberjack_moves_on_to_the_next_tree_when_his_tree_is_exhausted` (l'ouvrier finissait Idle après 4 de bois).

### 2. Récolte automatique après la construction d'un dépôt

Le bâtisseur d'un bâtiment `DropOff` (mine, QG) se met à récolter le nœud accepté le plus proche, à 6 cases au plus du bâtiment.
Le bâtisseur d'une ferme la cultive, comme avant.
Un bâtiment sans dépôt (logement, caserne) laisse le bâtisseur inactif, et un ordre en file (Maj) passe avant la récolte automatique.
Tests : `The_builder_of_a_mine_starts_mining_the_nearest_ore`, `The_builder_of_a_house_stays_idle_and_a_queued_order_wins_over_auto_gathering`.

### 3. Les ouvriers ne se superposent plus

Cause : tous les ouvriers visaient le centre de la cible, donc la même case libre la plus proche, et les ouvriers amis se traversent volontairement (pour éviter les bouchons sur les trajets).
Ils travaillaient donc tous sur le même point.
Correctif : chaque ouvrier qui récolte, construit ou répare prend sa propre place autour de la cible (une par case libre qui touche l'emprise, juste au bord, à portée), la plus proche qui n'est pas déjà prise par un ouvrier du même joueur.
Un ouvrier parti déposer sa charge garde sa place pour son retour.
Les ouvriers continuent de se traverser en marche, mais deux ouvriers inactifs se séparent.
Un ouvrier arrivé hors de portée (place devenue inaccessible) recalcule sa place régulièrement au lieu d'attendre.
Les égalités entre places ou entre sources sont départagées vers le QG, jamais par l'ordre de balayage, pour garder les deux coins de la carte équivalents.

Mesure, 4 ouvriers sur un même gisement pendant 120 s (`Workers_on_one_node_spread_around_it`) :

| | Avant | Après |
| --- | --- | --- |
| Ticks où 2 ouvriers ou plus travaillent | 1 601 | 1 669 |
| Dont ticks avec deux ouvriers à moins de 0,5 case | 1 601 (100 %) | 0 |
| Matériaux rapportés | 281,3 | 281,3 |

Le débit est identique : les places ne coûtent pas de temps de trajet.
Les bâtisseurs d'un même chantier se répartissent aussi (`Builders_spread_around_a_site`).

### 4. Formation au déplacement de groupe

Un ordre Move, AttackMove ou Patrol donné à plusieurs unités répartit chacune sur sa place d'une formation centrée sur le point cliqué.
Rangs perpendiculaires à la direction du mouvement, environ deux fois plus larges que profonds, espacés de deux rayons plus 0,4 case.
Les unités de courte portée vont devant, l'artillerie derrière ; dans un rang, chaque unité garde son côté pour éviter les croisements.
Une place sur une case bloquée, hors de la carte, ou derrière un mur ou une rivière (ligne droite depuis le point cliqué) glisse vers la place libre la plus proche du même réseau.
Une unité seule va exactement au point cliqué.
Avec Maj, la formation part de la fin de la file de chaque unité ; une patrouille garde la formation dans les deux sens.
Les identifiants en double d'une commande sont comptés une fois (une commande réseau gonflée ne peut plus geler le lockstep).
Le bot envoie maintenant ses retraites et le repli de son harcèlement en un seul ordre de groupe, donc en formation.
Tests : `FormationTests` (6 tests), et `A_crowd_ordered_to_one_point_does_not_jam_in_single_file` vérifie maintenant que chaque char atteint sa propre place.

### 5. Commande de suppression

Nouvelle commande `CommandType.Delete` (valeur 16, à la fin de l'énumération), fabrique `Command.Delete(player, ids)`.
La sérialisation binaire est générique, aucun changement de format n'était nécessaire ; l'aller-retour est testé.
Elle détruit immédiatement les unités, bâtiments et chantiers du joueur listés dans `Units`, sans rien rembourser (une file de production est perdue avec son bâtiment).
Elle émet `SimEventType.EntityDied` (A = entité, B = joueur) pour chaque entité détruite, le même événement qu'une mort au combat.
Ce qui n'appartient pas au joueur (unités ennemies, nœuds de ressources) est ignoré.
Supprimer son dernier QG fait perdre la partie, comme dans Age of Empires.
Tests : `DeleteTests` (4 tests, dont l'absence de remboursement comparée à une partie jumelle).

### 6. Réparation

La réparation existait déjà et marchait : clic droit (commande `Interact`) d'un ouvrier sur un bâtiment allié terminé et endommagé.
Vitesse : `PV max / temps de construction` par tick et par ouvrier, soit une réparation complète en un temps de construction pour un ouvrier.
Coût : une réparation complète coûte la moitié du coût en matériaux du bâtiment, payé au fil de l'eau ; sans matériaux, l'ouvrier s'arrête avec l'événement `NotEnoughResources`.
Un ouvrier chargé d'une ressource que le bâtiment accepte dépose sa charge au lieu de réparer (comportement existant, voulu).
Le cas qui ne marchait pas : une ferme endommagée ne pouvait pas être réparée, le clic droit la cultivait.
Maintenant une ferme endommagée est réparée puis cultivée, et faute de matériaux elle est cultivée directement.
Tests : `Worker_repairs_a_damaged_building_for_materials` (existant), `A_damaged_farm_is_repaired_then_farmed`, `A_damaged_farm_without_materials_to_repair_it_is_still_farmed`, `Repair_stops_when_materials_run_out`.

## Ce que le client doit brancher

- Touche Suppr : `Command.Delete(joueur, ids sélectionnés)` ; prévoir une confirmation au moins quand la sélection contient le dernier QG, sinon une touche malheureuse vaut un abandon.
- Effet de mort : déjà porté par `EntityDied`, rien de nouveau à écouter.
- Réparation : le clic droit d'ouvrier sur un bâtiment allié endommagé envoie déjà `Interact` (`PlayerInput.RightClick`) et le libellé « Réparation » existe déjà ; il manque sans doute un retour visible (curseur ou infobulle de réparation, coût affiché), ce qui explique que Hugo pense qu'on ne peut pas réparer.
- Formation : rien à brancher, un ordre de groupe suffit ; `Entity.TargetPos` donne la place de chaque unité si l'interface veut dessiner la formation.
- Places de travail : `Entity.WorkSpot` est public si le rendu veut orienter l'ouvrier.

## Effet sur l'IA et l'équilibrage

Séries headless `--series easy,normal,hard --games 6 --minutes 45`, avant et après :

| Affrontement | Avant : A / B, durée, victoires côté p0 | Après : A / B, durée, victoires côté p0 |
| --- | --- | --- |
| easy vs easy | 0 / 0 (6 nuls) | 0 / 0 (6 nuls) |
| easy vs normal | 0 / 6, 14,2 min, 3/6 | 0 / 6, 14,1 min, 3/6 |
| easy vs hard | 0 / 6, 13,0 min, 3/6 | 0 / 6, 13,1 min, 3/6 |
| normal vs normal | 4 / 2, 18,9 min, 5/6 | 4 / 2, 20,7 min, 5/6 |
| normal vs hard | 2 / 4, 17,6 min, 3/6 | 0 / 6, 16,9 min, 3/6 |
| hard vs hard | 2 / 4, 15,6 min, 5/6 | 4 / 2, 15,1 min, 3/6 |

Six graines par affrontement étant trop peu pour l'équité des coins, j'ai refait normal et hard sur 20 graines :

| Affrontement (20 graines) | Avant : A / B, victoires côté p0 | Après : A / B, victoires côté p0 |
| --- | --- | --- |
| normal vs normal | 10 / 10, 10/20 | 13 / 7, 13/20 |
| normal vs hard | 5 / 15, 11/20 | 3 / 17, 11/20 |
| hard vs hard | 9 / 11, 9/20 | 13 / 7, 11/20 |

Les coins restent équitables : 35 victoires côté p0 sur 60 après, contre 30 avant, sans sens constant d'un affrontement à l'autre.
Une version intermédiaire montait à 16/20 en normal contre normal ; une égalité tranchée par ordre de balayage dans le choix des places en était une cause possible, corrigée et couverte par `Work_spots_are_mirrored_between_the_two_corners`.
L'économie des bots est un peu plus rapide (20 ouvriers atteints vers 4 min 37 en difficile contre 4 min 42 à 4 min 58 avant), les durées de partie ne bougent pas, et difficile bat normal un peu plus nettement.
Performance : 0,056 ms par tick en moyenne contre 0,060 avant.
Les mesures brutes sont dans le dossier de session (`_sessions/2026-12-07-gameplay-ouvriers/`, non versionné).

## Vérifications

- `dotnet build Kardashev.slnx` : 0 avertissement.
- `dotnet test Kardashev.slnx` : 93 tests Sim réussis (1 ignoré, existant), 28 tests Net réussis, dont le garde-fou de déterminisme et le rejeu depuis des commandes sérialisées.
- Les nouveaux champs qui pilotent la simulation (`WorkSpot`, source mémorisée) sont dans `ComputeHash`.
- Client : `--selftest` 45/45 OK.
- Revue adverse par un sous-agent : deux bugs reproduits et corrigés (ouvrier bloqué devant un arbre muré par l'arbre qui venait de tomber, ferme abîmée sans matériaux qui laissait l'ouvrier inactif), un risque de gel du lockstep par identifiants répétés corrigé, des places de formation derrière un mur corrigées, des égalités de recherche rendues symétriques, des tests renforcés.
- Écarté : un léger empilement possible quand un ouvrier finit à portée sans atteindre sa place exacte, et plusieurs unités sur le point cliqué si six anneaux de places sont pleins (rare, la séparation rattrape).
- Les bancs `BasicBot` et `CombatBench` envoient des `AttackMove` de groupe, désormais en formation : leurs conditions de mesure changent légèrement.
