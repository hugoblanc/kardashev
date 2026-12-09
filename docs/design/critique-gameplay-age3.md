# Critique du gameplay et de l'interface de l'âge 3

Critique faite le 9 décembre 2026, partie de `main` à `ba34395` (âge 3 complet, choisissable dans le menu), lot 11 de `plan-technique-age3.md`.
Périmètre : jouer l'âge 3 comme un joueur, par le vrai client (`--scenario systeme`, `--autoplay`, captures du selftest) et par des parties de bots en headless (`--max-age 3`), corriger ce qui est sûr, proposer le reste.
Un autre agent fait en parallèle la critique du code (`critique-code-age3.md`) : dans `src/Bots`, je me suis limité au profil du système (`SolarProfile.cs`), à un fichier neuf (`SolarModule.Upgrades.cs`) et à une ligne dans `SolarModule.Think` ; sous `src/Sim`, seulement deux constantes de clés (`GameContent.StationModuleKey`, `ReturnCapsuleKey`) que la critique du code m'a laissées pour `ProgressionGuide.cs` ; rien dans `src/Net`.
Mesures brutes : `_sessions/2026-12-07-rts-futuriste-mvp/mesures-critique-gameplay-age3/` ; `avant/` est `main`, `revue/` est cette branche après les corrections de la revue adverse, `flotte-seule/` la même avant ces corrections, les autres dossiers sont les réglages essayés puis écartés (section 6.3).
Captures : `_sessions/2026-12-07-rts-futuriste-mvp/captures/critique-age3-*.png`, `avant` et `apres` pour chaque correction visible.
Sauf mention contraire, les parties partent du départ « système » (`--scenario systeme --max-age 3`), 40 minutes au plus, États-Unis au siège 0 et Chine au siège 1, 12 graines par affrontement ; à 12 parties, un écart de 3 victoires n'est pas significatif.

## 1. En bref

- **Le Flux dort parce que tout ce qui le dépense demande aussi des Matériaux avancés**, et ce sont eux qui manquent : en fin de partie, chaque bot garde environ 19 000 Flux pour 250 à 900 Matériaux avancés.
  Ouvrir les plafonds des bots ne le change pas (mesuré, section 5) : c'est l'économie, pas l'IA.
  Par déduction, le Rideau de lumière ne sert à rien tant que c'est vrai : +40 % d'un stock qu'on ne dépense pas.
  C'est la première décision à prendre (section 8, point 1).
- **Les IA achètent maintenant les améliorations de l'âge 3** : environ 4 par joueur et par partie, la neutre de chaque bâtiment, puis la vertueuse pour un bot vertueux ; la prédatrice est permise à un bot prédateur mais presque toujours bloquée par le garde-fou des grèves.
  Leur flotte du système passe de 10 à 14 de population (Normal) et de 16 à 20 (Difficile).
  C'est la décision 69 appliquée en partie (améliorations et flotte oui, Forges et Essaims non), réversible par `SolarProfile.Upgrades` et `SolarProfile.FleetPop` : à confirmer (section 8, point 2).
  Effet mesuré : aucun effet net sur qui gagne ni comment, et rien ne se dégrade (niveaux, voies éthiques, sièges, perf restent dans le bruit, section 6) ; le gain est que les bots jouent les mêmes leviers qu'un joueur.
- **Deux réglages essayés ont été retirés parce qu'ils créaient un déséquilibre**, et la mesure le dit : plus de Forges et d'Essaims donnaient 8 victoires sur 15 au siège 3 en chacun pour soi à 4 ; un bot équilibré qui choisissait sa voie selon sa Cohésion faisait de même (section 6.3).
- **Interface** : les deux alertes presque identiques quand la Terre est attaquée n'en font plus qu'une ; les vingt « construction terminée, Segment d'essaim » ne s'empilent plus (« Segment d'essaim (x3) ») ; l'onglet du système s'accorde au masculin (« Système solaire, perdu ») ; les messages de carte perdue sont plus courts et ne recouvrent plus l'étiquette du Grand Faisceau en 1600x900.
- **Parcours du joueur** : de l'orbite au système, chaque étape a sa carte « Prochaine étape » qui dit quoi faire et où ; le seul trou est en amont, le briefing d'une partie d'âge 3 qui ne montre pas le Pétale (décision 72, déjà ouverte).
- **Ce qui ne bouge pas et reste à Hugo** : le Grand Faisceau finit encore 30 parties sur 34 en duel et couronne le plus souvent celui qui menait déjà (22 sur 30) ; le joueur réduit au système sans Matériaux avancés reste coincé ; les prédateurs perdent nettement contre les vertueux, comme avant.

## 2. Constats classés

### Bloquant

Aucun : toutes les parties de bots finissent ou vont au bout des 40 minutes, le client passe ses contrôles d'âge 3 dans les deux résolutions.

### Important

| Constat | État |
| --- | --- |
| Le Flux dort (≈19 000 par joueur en fin de partie) : tout ce qui le dépense demande aussi des Matériaux avancés, la vraie ressource qui manque | instruit, section 5 ; décision pour Hugo |
| Les IA n'achètent aucune amélioration de l'âge 3 | corrigé : neutres pour tous, voie vertueuse ou prédatrice selon la posture, garde-fou des grèves |
| Les IA plafonnent leur flotte du système | ouvert de 10 à 14 (Normal) et 16 à 20 (Difficile), mesuré sans effet de bord |
| Le Rideau de lumière ne rapporte rien tant que le Flux dort (déduction) ; il ne coûte que de la Cohésion | instruit ; aucun bot ne le prend, à cause du garde-fou des grèves ; décision pour Hugo |
| Deux alertes « Terre : nous sommes attaqués ! » presque identiques quand on change de carte pendant l'attaque | corrigé |
| Vingt Segments achevés font vingt messages « construction terminée » identiques, empilés | corrigé : un message qui compte (x3) |
| Grand Faisceau : il finit presque toutes les parties en duel et couronne celui qui menait déjà | mesuré, inchangé ; décision 70 ouverte |

### Mineur

| Constat | État |
| --- | --- |
| Onglet « Système solaire » et son infobulle accordés au féminin (« perdue, affichée », « verrouillée », « Vous la tenez ») | corrigé : « perdu, affiché », « verrouillé », « Vous le tenez » |
| Messages de carte perdue sur deux longues lignes, par-dessus l'étiquette « Votre Grand Faisceau » | raccourcis (« pour reprendre l'orbite » retiré) et coupés avant « puis » sur deux lignes, contrôlé en 1600x900 et 1280x720 ; la vraie correction est la largeur des messages (section 8, point 8) |
| Capture `age3-client-systeme-perdu` prise avant que l'onglet soit redessiné (rafraîchi 5 fois par seconde) : elle montrait « affiché » au lieu de « perdu, affiché » | corrigé : le selftest attend l'onglet, contrôle l'accord au masculin, puis deux images avant la capture |
| Aide en ligne de commande du client (`--max-age`, `--scenario`) muette sur l'âge 3 et le départ « systeme » | corrigé |
| « Décompte du Grand Faisceau arrêté » dit deux fois (bandeau et message) | laissé : le message sert de secours quand le panneau F4 cache le bandeau ; à rapprocher de la décision 74, ouverte |
| Écran de fin d'une partie d'âge 3 : le conseil « trésor qui dort » parle des Crédits et du Projet planétaire, jamais du Flux | proposé (section 8, point 7) |
| Barre du haut dans le système : « Énergie » montre le réseau de la Terre sans le dire | proposé : « Énergie (Terre) » dans l'infobulle ou le titre |
| Coûts écrits en minuscules (« 112 flux ») dans la carte « Prochaine étape », « Flux » partout ailleurs | laissé (déjà relevé par la revue du lot 10a, `Texts.CostText` touche tous les âges) |

## 3. Le parcours d'un joueur, de l'orbite au système

Joué au client depuis le départ « orbite » avec l'âge maximal 3 (`critique-age3-orbite-depart-1600.png`, `critique-age3-orbite-15min-1600.png`), puis depuis le départ « système » (`critique-age3-segments-*`, captures du selftest).

1. **En orbite.** L'onglet « Système solaire » est grisé et dit « verrouillé » ; son infobulle dit qu'on l'ouvre en achevant le Premier Pétale.
   La carte « Prochaine étape » mène au Pétale avec son vrai rôle dans une partie d'âge 3 : « il ouvre le système solaire après 4 minutes de décompte », et ce qui manque (« il manque 295 calcul, 373 matériaux avancés »).
   Le joueur sait quoi faire.
2. **À l'ouverture.** Un message vert « Système solaire ouvert : votre Forge stellaire et deux Essaims de construction vous attendent. Clic ou F6 : y aller ».
   Dans le système, le guide dit tout de suite « Posez un Segment d'essaim sur l'anneau », avec le gain (+60 Flux par minute, 1 % du Soleil) et le fait que 20 ouvrent le Grand Faisceau.
   Les emplacements de Segment sont dessinés à la couleur du joueur, l'emplacement du Grand Faisceau est nommé : on voit où construire.
3. **Pendant la montée.** Le guide enchaîne Essaims inactifs, Substrat de calcul, Chantier stellaire, puis « Bâtissez le Grand Faisceau » à 20 Segments, avec la voie et son prix.
   La barre du haut du système ne garde que ce qui s'y dépense (Flux, Matériaux avancés, Hélium-3, Calcul), plus la part du Soleil : elle se lit en un coup d'oeil.
4. **Ce qui manque au joueur.** Rien ne lui dit que le Flux s'accumule sans emploi, ni que la ressource qui le freine est le Matériau avancé : la barre affiche 2 000 puis 10 000 Flux et le guide continue de réclamer des Matériaux avancés.
   C'est le reflet à l'écran du constat de la section 5 : la correction est économique, pas de texte.
5. **Briefing.** Une partie d'âge 3 lancée du début montre les cartes « ressources, projet, faisceau », sans le Pétale qui ouvre le système (décision 72, déjà ouverte) ; je recommande de l'ajouter, c'est la marche que le joueur ne devine pas.

## 4. Lisibilité : barre du haut, alertes, messages

### 4.1 Les deux alertes d'une même attaque

Cause : une attaque sur la carte affichée et une attaque sur une autre carte donnaient deux textes différents (« Clic ou Origine : y aller » et « Clic : y aller »), chacun avec son propre délai de 20 s ; changer de carte pendant l'attaque faisait passer le même combat de l'un à l'autre, d'où deux messages empilés.
Correction (`Hud.cs`, `Hud.Theatres.cs`) : les deux formes partagent une clé par carte, et la seconde remplace la première encore à l'écran au lieu de s'empiler.
Le délai de 20 s reste compté par texte : en changeant de carte, la forme « autre carte », qui mène à la carte attaquée, apparaît tout de suite (la revue a relevé qu'un délai commun l'étouffait 18 s).
Le selftest contrôle qu'une seule alerte d'attaque est à l'écran.

Captures : `critique-age3-alerte-avant-1600.png` (deux messages rouges « Terre : nous sommes attaqués ! »), `critique-age3-alerte-apres-1600.png` (un seul).

### 4.2 Vingt Segments, vingt messages

Un bot qui joue pour le joueur (`--autoplay`, 9 minutes) pose ses Segments deux par deux : la Terre affichée recevait deux messages identiques « Système solaire : construction terminée, Segment d'essaim », et jusqu'à trois.
Correction : les messages « construction terminée » d'un même bâtiment sur une même carte ont une clé ; un nouveau remplace celui encore à l'écran et compte : « Segment d'essaim (x3) ».
Captures : `critique-age3-segments-avant-1600.png` et `-1280.png`, `critique-age3-segments-apres-1600.png` et `-1280.png`.

### 4.3 Messages par-dessus l'étiquette du Grand Faisceau

La caméra d'entrée dans le système place l'emplacement du Grand Faisceau en bas à droite, à la hauteur de la pile de messages.
Le message « Terre perdue » faisait 820 px de large en 1600x900 et recouvrait l'étiquette (`critique-age3-cartes-perdues-avant-1600.png`) ; raccourci (« pour reprendre l'orbite » retiré) et coupé avant « puis » (« Pour y revenir : une Navette de retour (Forge stellaire), » puis, à la ligne, « puis une Capsule de retour (Dock orbital). »), il s'arrête avant l'étiquette (`critique-age3-cartes-perdues-apres-1600.png`, `-1280.png`).
Le cas du système perdu (« un Module de station (Pas de tir, sur Terre), puis une Graine d'essaim (Dock orbital) ») est raccourci de la même façon.
Une vraie garantie demanderait de limiter la largeur des messages (retour à la ligne automatique) : `Hud.ShowMessage` est partagé par tous les âges, je ne l'ai pas fait sans le voir sur toutes les captures.

### 4.4 Flux et part du Soleil

- La barre du système commence par le Flux et place « Soleil capté » à côté de la population : le chiffre (1 % par Segment) et l'indice Kardashev qui saute de 0,80 à 1,86 au premier Segment sont expliqués dans leurs infobulles.
- Ce qui manque est un débit : la barre montre le stock, jamais « +1 230 par minute ».
  Tant que le Flux dort, un débit ne changerait aucune décision du joueur ; je propose de l'ajouter avec la correction économique (section 8, point 1).

## 5. Le Flux qui dort, instruit

Mesuré sur 36 parties par réglage (Normal et Difficile, les trois affrontements) :

| | `main` | cette branche |
| --- | --- | --- |
| Flux en stock à la fin, Normal / Difficile | 19 863 / 19 177 | 20 228 / 19 238 |
| Matériaux avancés en stock à la fin | 242 / 399 | 195 / 427 |

- Tout ce qui se dépense dans le système demande des Matériaux avancés (prix du lot 10b : la moitié en Flux, la moitié en Matériaux), sauf la Navette de retour.
  Les bots, comme un joueur, sont donc arrêtés par les Matériaux avancés, et le Flux s'accumule.
- Ouvrir les plafonds ne change rien au stock de Flux (essais `apres-2` et `apres-3` : 19 000 à 21 000 avec 3 ou 4 Forges, 10 à 12 Essaims et une flotte de 20 à 30) : il faut d'abord des Matériaux avancés pour bâtir les Forges et les Essaims.
- La flotte du système reste presque vide au moment décisif : au chantier du Grand Faisceau, la valeur médiane de la flotte du système est 0 avant comme après (une Corvette vaut 140) ; les bots dépensent leurs Matériaux avancés dans les 20 Segments d'abord.
  La guerre de l'âge 3 se joue donc encore sur Terre (armées de 3 000 à 8 000 au même moment).
- Sur Terre, Crédits (3 500 à 8 500) et Matériaux (7 500 à 9 100) dorment aussi : la Nanofabrique, qui change les Crédits en Matériaux avancés, est le goulot ; c'est le code de l'orbite des bots (`OrbitModule`), hors de mon périmètre.

Trois pistes, à trancher par Hugo (section 8, point 1) :
1. **Un débouché du Flux vers les Matériaux avancés**, à mauvais taux, comme la Nanofabrique change les Crédits : par exemple une production de la Forge stellaire.
   Une seule mécanique règle le Flux qui dort, rend le Rideau utile, et sort de l'impasse le joueur réduit au système (section 7.2).
   Le convertisseur existe déjà dans la simulation (`IsConverter`, utilisé par le Substrat de calcul).
2. **Repasser des prix en Flux seul** (Corvette, Voile, Lance-faisceau), au risque de rendre le Flux à nouveau inutile une fois l'armée faite.
3. **Plus de Matériaux avancés dans le système** (gisements plus riches) : simple, mais ne donne toujours rien à faire du Flux.
Je recommande la première.

## 6. Les IA d'âge 3

### 6.1 Ce qui a changé

- **Améliorations** (`src/Bots/Skirmish/SolarModule.Upgrades.cs`, nouveau) : une par réflexion, sur un bâtiment du système libre, une fois 4 Segments debout, payée avec ce que laissent le Chantier, les Lances et la flotte (appelée après eux dans `SolarModule.Think`).
  D'abord la neutre de chaque bâtiment ; puis, pour un bot vertueux ou prédateur, son côté du choix exclusif ; un bot équilibré (`Balanced`, l'adversaire par défaut du menu) s'en tient aux neutres.
  Aucun bot n'achète une amélioration dont la perte de Cohésion ferait passer sa cible de planification (`SystemValuation.PlanningTarget` : la cible, plus les recherches en cours et les paliers de climat à venir, la règle déjà suivie aux âges 1 et 2) sous le seuil des grèves (30).
  En pratique, un prédateur prend rarement son côté : sa cible reste vers 20 à 35, et chaque amélioration prédatrice coûte 3 à 5 points.
  Facile n'en achète pas.
- **Flotte du système** (`SolarProfile.FleetPop`) : Normal 10 vers 14, Difficile 16 vers 20 ; Forges et Essaims inchangés.

### 6.2 Avant et après

Duel, 12 graines, `--series normal,hard` (victoires A / B / nuls, puis victoires du siège 0) :

| Affrontement | `main` | cette branche |
| --- | --- | --- |
| Normal contre Normal | 4 / 7 / 1 (5 sur 11) | 4 / 7 / 1 (5 sur 11) |
| Normal contre Difficile | 3 / 8 / 1 (5 sur 11) | 3 / 9 / 0 (5 sur 12) |
| Difficile contre Difficile | 5 / 6 / 1 (8 sur 11) | 5 / 6 / 1 (8 sur 11) |
| Fins par conquête / Grand Faisceau | 2 / 31 | 4 / 30 |
| Le poseur du Grand Faisceau menait déjà | 24 sur 31 | 22 sur 30 |
| Chantiers du Grand Faisceau sans victoire (détruits, ou partie finie avant) | 6 sur 37 | 7 sur 37 |
| Technologies par joueur (toutes cartes) | 18,4 / 19,2 | 21,8 / 23,8 |

Lecture : à 12 graines, aucun de ces écarts n'est significatif, et presque chaque graine garde son vainqueur ; la conclusion honnête est « pas d'effet mesurable sur l'issue, rien ne se dégrade ».
Avant les corrections de la revue (`flotte-seule/`, améliorations achetées avant la flotte), la même série donnait 5 conquêtes et 14 chantiers sans victoire sur 43 : un peu plus de guerre, peut-être, mais dans le bruit, et payé par une flotte qui passait après les améliorations.

Voies éthiques, 12 graines par affrontement (vertueux contre prédateur, au même niveau) :

| Niveau | `main` | cette branche |
| --- | --- | --- |
| Normal | 8 / 2 / 2 | 9 / 2 / 1 |
| Difficile | 8 / 4 / 0 | 8 / 4 / 0 |

Aucun Rideau posé, ni sur `main` ni sur la branche (0 joueur sur 240).

Chacun pour soi à 4, 16 graines (`--players 4 --seed 11`), victoires par siège : `main` 2 / 2 / 6 / 4 (2 nuls), cette branche 5 / 1 / 0 / 5 (5 nuls).
Sur 16 autres graines (`--seed 31`, pas de mesure sur `main`), la branche donne 3 / 5 / 3 / 4 (1 nul).
Le siège qui gagne change d'une série à l'autre (siège 2 sur `main`, sièges 0 et 3 ici, siège 1 sur l'autre graine) : je n'y lis pas de biais de siège dû à la branche, seulement le bruit de 11 à 15 parties finies ; le biais de siège à plusieurs reste la décision 41.

Nations dans l'autre ordre (`--nations china,usa`, la Chine au siège 0, mesuré avant les corrections de la revue, `flotte-seule/`), victoires du siège 0 : Normal 7 sur 10, Difficile 5 sur 12, les mêmes avant et après (les parties diffèrent, leurs empreintes aussi, mais chaque graine garde son vainqueur).
En cumulant les deux ordres, la Chine gagne 13 duels Normal sur 21 et les États-Unis 15 duels Difficile sur 23 : un léger penchant par niveau, présent sur `main`, inchangé.

Perf (`--perf --max-age 3 --minutes 20`, 8 bots Difficile, départ « systeme », trois cartes, machine partagée) : simulation 0,660 puis 0,627 ms par tick, bots 0,202 puis 0,193 ms ; ticks de bots au-dessus de 5 ms : 4 puis 2 sur 24 000.

### 6.3 Ce que j'ai essayé et retiré

| Essai | Résultat | Retiré parce que |
| --- | --- | --- |
| Plafonds larges (Normal 10 Essaims, 3 Forges, flotte 20 ; Difficile 12, 4, 30) | conquêtes 2 vers 6 sur 22, Flux toujours ≈19 000 | Difficile perdait plus souvent contre Normal (1 victoire sur 6) |
| Plafonds moyens (8 Essaims, 3 Forges, flotte 14 ; 10, 3, 20) | conquêtes 2 vers 9 à 13 sur 34 ; à 4, le Grand Faisceau finissait 15 parties sur 15 | en chacun pour soi à 4, le siège 3 gagnait 8 parties sur 15 (contre 4 sur `main`) |
| Bot équilibré qui prend la voie vertueuse au-dessus de 50 de Cohésion, prédatrice en dessous | 7 à 12 Rideaux posés sur 64 joueurs à 4 | le siège 3 gagnait 8 à 9 parties sur 15 : la Cohésion dépend de la nation, donc la voie aussi ; neutres seules, la répartition revient à 3 / 4 / 2 / 3 |
| Prédateurs sans garde-fou des grèves | vertueux contre prédateur 12 / 0 en Normal et en Difficile ; 106 Rideaux posés sur 240 joueurs | les malus de Cohésion de l'âge 3 s'ajoutent à ceux des âges 1 et 2 : grèves |

Les plafonds moyens sont le meilleur réglage pour le duel (plus de guerre dans le système, moins de fins par merveille) ; ils restent à reprendre quand le biais de siège à plusieurs sera compris (décision 41), pas avant.

## 7. Merveille, joueur coincé, nations et voies éthiques

### 7.1 Le Grand Faisceau à plusieurs

- En duel il finit 29 parties sur 34 et, dans 23 de ces 29, le poseur menait déjà nettement (plus de cartes, armée 1,5 fois plus forte ou 5 Segments d'avance) : il couronne plus qu'il ne renverse.
- À 4 en chacun pour soi, il finit toutes les parties qui finissent (11 sur 11, 5 nuls, `--seed 11` ; 15 sur 15, 1 nul, `--seed 31`), et le poseur ne menait que dans 4 sur 11 et 3 sur 15 : là, il décide vraiment.
- Le chantier se pose vers 17 à 21 minutes en duel (moyenne 19), quand les 20 Segments sont debout ; les flottes du système sont alors presque vides (section 5), donc personne ne vient l'abattre dans le système, et c'est la règle « le décompte s'arrête si une carte tombe » qui fait le travail, depuis la Terre.
- Cela rejoint la décision 70 : si Hugo veut une merveille qui se défend dans le système, il faut d'abord que la guerre y ait lieu, donc que le Flux serve (section 5).

### 7.2 Le joueur coincé, réduit à une Forge

- Les stocks sont nationaux : tant que la Terre tient, ses Nanofabriques paient les Essaims du système (60 Matériaux avancés chacun, sans Flux).
- Le cas sans issue est donc celui d'un joueur qui n'a plus que le système, ni Matériau avancé ni Essaim : sa Forge donne 30 Flux par minute, la Navette de retour (150 Flux, 5 minutes de Forge) le ramène en orbite, mais rien ne le fait remonter si l'orbite n'a plus d'astéroïdes (décision 51, même impasse à l'âge 2).
- Un débouché Flux vers Matériaux avancés (section 5, piste 1) le règle sans règle de défaite nouvelle.

### 7.3 Nations et voies éthiques

- Aucune nation ne domine nettement à l'âge 3 au départ « système » dans les deux ordres (section 6.2 : la Chine 13 duels Normal sur 21, les États-Unis 15 Difficile sur 23, comme sur `main`) ; les génies d'âge 3 (Voiles et Navettes -25 % pour les États-Unis, Segments -15 % pour la Chine) ne font pas basculer.
- Le vertueux bat le prédateur 9 fois sur 11 parties finies (Normal) et 8 sur 12 (Difficile), avant comme après : c'est l'héritage de l'âge 1 (décisions 14 et 29), l'âge 3 ne l'aggrave pas.
- Le Rideau de lumière, seule amélioration qui touche les autres, n'est pris par aucun bot : le garde-fou des grèves l'interdit (-5 de Cohésion) ; sans garde-fou, les bots prédateurs en posaient 106 sur 240 joueurs, et perdaient tout (section 6.3).
  Par déduction, il sera un piège en partie humaine tant que le Flux n'a pas d'emploi : +40 % d'un stock qui dort.

## 8. Décisions pour Hugo

1. **Le Flux qui dort** (section 5) : ajouter un débouché Flux vers Matériaux avancés à mauvais taux (recommandé : il règle aussi le Rideau et le joueur coincé), repasser des prix en Flux seul, ou enrichir les gisements du système ?
2. **Décision 69, appliquée en partie, à confirmer** : les bots achètent les améliorations de l'âge 3 et leur flotte du système est ouverte de +4 de population ; Forges et Essaims restent plafonnés (les plafonds moyens donnaient plus de guerre dans le système en duel, mais un siège favori à 4 joueurs). Garder ainsi, et reprendre Forges et Essaims après la décision 41 ? Retour arrière : `SolarProfile.Upgrades = false` et `FleetPop` d'avant.
3. **Bot équilibré et voies éthiques à l'âge 3** : il ne prend que les améliorations neutres (une voie choisie par la Cohésion donnait un biais de nation). OK, ou lui donner une voie fixe ?
4. **Rideau de lumière** (décisions 62 et 69) : il ne rapporte rien tant que le Flux dort ; à revoir avec le point 1, pas avant.
5. **Grand Faisceau** (décision 70) : il couronne le meneur en duel (23 sur 29) et décide à plusieurs ; la guerre dans le système dépend du point 1.
6. **Briefing d'une partie d'âge 3 partie du début** (décision 72) : ajouter la carte du Pétale, recommandé.
7. **Écran de fin d'une partie d'âge 3** : le conseil « trésor qui dort » pourrait parler du Flux ; à faire avec le point 1, sinon il pointe un stock qui n'a aucun emploi.
8. **Largeur des messages** : passer tous les messages au retour à la ligne automatique (touche tous les âges), pour qu'aucun ne recouvre une étiquette du plateau.

## 9. Revue adverse

Rapport : `_sessions/2026-12-07-rts-futuriste-mvp/revue-critique-jeu-age3.md` (relecture du commit `8d1984f`, sans conclusion de ma part).
Rien de bloquant ; six constats importants et des mineurs, tous traités ainsi :

| Constat | Suite |
| --- | --- |
| I-1 : la clé d'alerte par carte servait aussi au délai de 20 s, et étouffait l'alerte cliquable de la carte qu'on vient de quitter | corrigé : délai par texte, clé seulement pour remplacer le message à l'écran ; contrôle ajouté au selftest (une seule alerte d'attaque à l'écran) |
| I-2 : les améliorations passaient avant le Chantier, les Lances et la flotte | corrigé : `Upgrade` appelé après `BuildFleet` ; séries remesurées (`revue/`) |
| I-3 : garde-fou des grèves sur la cible du moment, pas sur `SystemValuation.PlanningTarget` | corrigé (une ligne) ; test `A_predator_bot_buys_no_upgrade_that_brings_strikes` |
| I-4 : le Rideau n'est pas boudé « parce que le Flux dort », mais à cause du garde-fou | corrigé dans le document (sections 1, 2, 7.3) |
| I-5 : chiffres pris dans le mauvais dossier (merveille à 4, perf), flotte au chantier présentée comme un gain, conquêtes non significatives | corrigé : tous les chiffres viennent de `revue/` (ou du dossier cité), la ligne de flotte est retirée, la conclusion dit « pas d'effet mesurable » |
| I-6 : décision 69 appliquée en partie sans le dire | corrigé : sections 1 et 8 (point 2) ; la ligne 69 de `decisions-reveil.md` est à mettre à jour par l'intégrateur |
| M-1, M-2 : infobulle de l'onglet au féminin, accord par remplacement de chaînes | corrigé : une terminaison par carte (`TheatreTabs.Ending`), mots écrits en entier, infobulle comprise |
| M-3 : `ReturnHint` sans articles et en doublon des constantes | corrigé : constantes et articles rétablis ; avec eux, le message touchait de nouveau l'étiquette du Grand Faisceau en 1280x720, donc les deux indices en deux étapes passent à la ligne avant « puis » ; « pour reprendre l'orbite » reste retiré |
| M-4 : commentaire trompeur du selftest | corrigé (deux images avant la capture) |
| M-5 : pas de test des achats des bots ni de la déduplication | corrigé en partie : deux tests de bots et le contrôle d'alerte ; le « (x2) » des constructions reste vu sur capture seulement |
| M-6 : second passage inutile pour un bot équilibré, filtre non partagé, helpers dans `Hud.cs` | corrigé : un seul passage, `Keyed` partagé, helpers déplacés dans `Hud.Theatres.cs` ; le compteur « (x3) » ne compte que ce qui finit pendant la vie du message, c'est voulu |
| M-7 : petits écarts du document (17 minutes, décision 74, graine 31 sans point de comparaison) | corrigé |

## 10. Vérifications

- `tools/verify.sh full` sur la branche, `main` fusionné (`1d2e174`, rien à fusionner de plus) :
  `VERIFY full OK | build 0 avert. (0 min 1 s) | tests Net 83/83 Sim 576/578 (1 min 15 s) | selftest 1600x900 340/340 OK (3 min 8 s) | selftest 1280x720 340/340 OK (3 min 8 s) | 4 min 24 s | ca05984`
- Captures d'âge 3 regardées dans les deux résolutions : alerte unique, messages de carte perdue sur deux lignes avant l'étiquette du Grand Faisceau, onglet « perdu, affiché ».
- Tests ajoutés : `A_balanced_bot_buys_the_neutral_system_upgrades`, `A_predator_bot_buys_no_upgrade_that_brings_strikes` (`src/Sim.Tests/BotSolarTests.cs`) ; contrôle du selftest « une seule alerte d'attaque à l'écran ».
- Séries headless de la section 6 relancées après la revue : `mesures-critique-gameplay-age3/revue/`.
