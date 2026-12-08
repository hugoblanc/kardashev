# Critique du gameplay et de l'interface de l'âge 2

Critique faite le 8 décembre 2026, partie de `main` à `647b774` (tous les lots de l'âge 2 fusionnés, bots 7c compris).
Périmètre : jouer l'âge 2 comme un joueur, par captures du client et parties de bots, et corriger ce qui est sûr ; un autre critique relit le code.
Non touché : `src/Net` et le menu de partie (`MatchSetupPanel.cs`), où travaille l'agent réseau.
Mesures brutes : `_sessions/2026-12-07-rts-futuriste-mvp/mesures-critique-gameplay-age2/` ; `final/` est cette branche, `exp-*`, `n40-*`, `normal-40-*` et `hard-40-*` sont les réglages essayés.
Les `avant-*` en duel et à l'âge 1 viennent de `main` ; les `avant-3j-*`, `avant-4j-*` et `avant-2v2-*` viennent d'une étape intermédiaire (outil headless corrigé pour partir de l'orbite, sans le bonus chinois), car `main` ignorait `--scenario` à plusieurs joueurs.
Captures : `_sessions/2026-12-07-rts-futuriste-mvp/captures/critique-age2-*.png` (`avant` et `apres` pour chaque correction visible).
Sauf mention contraire, les parties partent du départ « orbite » (`--scenario orbite --max-age 2`), carte 96, 45 minutes au plus, États-Unis au siège 0 et Chine au siège 1 ; à 40 parties, l'écart type dû au hasard est d'environ 3 victoires, et un écart n'est significatif qu'au-delà de 6 (à 80 parties, au-delà d'environ 11 points de pourcentage).

## 1. En bref

- **L'avantage du siège 0 n'en est pas un : c'est un avantage des États-Unis à l'âge 2.**
  En miroir (même pays aux deux sièges), le siège 0 gagne 44 parties Difficile sur 80 ; nations inversées, ce sont toujours les États-Unis qui gagnent.
  Cause, vérifiée en la retirant : la Constellation du génie américain (+3 Crédits/s) ; à l'âge 2, les Crédits deviennent des Matériaux avancés par la Nanofabrique, donc des vaisseaux, et le génie chinois n'a rien d'utile après l'âge 1.
  Corrigé : le génie chinois exporte ses batteries dès l'orbite ouverte, +2 Crédits/s.
  Les États-Unis gagnaient 78 % des parties Difficile et 70 % des Normal ; maintenant 59 % et 40 %.
  Ce n'est pas un équilibre parfait : le Difficile penche encore vers les États-Unis, le Normal penche maintenant vers la Chine (intervalle à 95 % d'environ 32 à 48 %).
  En chacun pour soi Difficile, les sièges américains gagnaient 24 parties sur 24 ; maintenant chaque siège gagne.
- **Le guide « Prochaine étape » laissait le joueur sans piste** au début de l'âge 2 : « Réunissez le coût du Premier Pétale », sans dire d'où viennent le Calcul, les Matériaux avancés ni la Masse orbitale.
  Il mène maintenant à la Nanofabrique, au Pas de tir et à la Datacité qui manquent.
- **Le coût du Premier Pétale était coupé dans la grille du Cargo** (« 00 1200 60 » pour 400, 1 200, 600) : un coût trop long passe sur deux lignes.
- **Matériaux avancés et Masse orbitale** avaient presque la même couleur dans les coûts (« 30 40 » d'un Cargo) : violet et azur.
- Textes faux ou manquants corrigés : le régolithe donne de l'Hélium-3 (pas des « matériaux »), le Gouvernement ne citait pas la victoire par le Pétale, la Nanofabrique, la Datacité, l'Étoile captive, le Torpilleur et la Plateforme n'avaient pas de rôle écrit.
- L'outil headless ignorait `--scenario` avec `--teams` et `--players` : les mesures 2v2 « depuis l'orbite » des finitions partaient en réalité du début de l'âge 1.
- Reste ouvert, le plus important : en chacun pour soi et en 2v2, presque toutes les parties finissent par le Pétale, et un joueur qui a perdu la Terre et ses astéroïdes reste coincé en orbite sans aucun moyen de revenir (section 5).

## 2. Constats classés

### Bloquant

Aucun constat ne bloque la partie : toutes les parties de bots finissent, le client passe ses 227 contrôles dans les deux résolutions.
Le déséquilibre des nations était le plus proche du bloquant (un joueur qui choisit la Chine perdait 4 parties Difficile sur 5 contre la même IA américaine) ; il est corrigé (section 3).

### Important

| Constat | État |
| --- | --- |
| Les États-Unis gagnent 70 à 80 % des parties d'âge 2 contre la Chine, à niveau égal | réduit à 59 % (Difficile) et 40 % (Normal), section 3 |
| Le guide dit « Réunissez le coût du Premier Pétale » sans dire quoi construire | corrigé, section 4.1 |
| Le coût du Pétale est coupé aux deux bouts dans la grille du Cargo | corrigé, section 4.2 |
| Orbite perdue après une Capsule : le guide demande un Centre spatial alors que ses prérequis (Base militaire, Complexe industriel) et le Centre de gouvernement manquent | corrigé, section 4.1 |
| `--teams` et `--players` ignorent `--scenario` dans l'outil headless | corrigé |
| En chacun pour soi et en 2v2, le Pétale décide presque toutes les parties | signalé, section 5 |
| Un joueur réduit à l'orbite sans astéroïdes ne peut plus jamais revenir | signalé, section 5 |
| L'indice Kardashev reste à 0,80 après le Projet planétaire, alors que le jeu annonce « le pays passe au type I » | signalé, section 7 |

### Mineur

| Constat | État |
| --- | --- |
| Régolithe « matériaux à récolter », astéroïde « matériaux » | corrigé : Hélium-3, matériaux avancés |
| Le Gouvernement, projet achevé : « Gagnez en éliminant chaque adversaire », sans le Pétale | corrigé |
| Nanofabrique, Datacité, Étoile captive, Torpilleur, Plateforme sans rôle écrit ; Pas de tir présenté seulement comme le retour en orbite | corrigé |
| Chasseur et Frégate ne disent pas ce qu'ils contrent | corrigé (le triangle du contenu) |
| Dock orbital : « les ouvriers iront la récolter » | corrigé : « les Cargos » |
| Guide : « onglet Orbite », alors que l'onglet s'appelle « Orbite terrestre » | corrigé |
| Bots en chacun pour soi : le Pétale ennemi visé était le premier dans l'ordre des sièges, pas celui qui gagne le premier | corrigé (`PetalModule.EnemyPetal`), sans effet mesurable |
| Le menu de partie (bulle de l'âge maximal) ne cite pas non plus le Pétale | signalé : menu de l'agent réseau |
| Cohésion et Matériaux avancés ont la même pastille violette dans la barre du haut | signalé, les libellés suffisent |
| Facile contre Facile est une course au Pétale déterministe, gagnée par les États-Unis 17 fois sur 20 nations inversées | signalé, section 6 |
| Les bâtiments d'âge 2 sur Terre restent des cubes bleus | connu, lot 9 (modèles), attend Hugo |

## 3. L'avantage du siège 0, instruit

Le lot 7c avait mesuré que le siège 0 gagnait 23 parties Difficile sur 30 sans en trouver la cause.

### 3.1 Siège ou nation ?

Difficile contre Difficile, graines 101 à 140, 40 parties par ligne (`avant-hard-orbite-40*.txt`) :

| Nations (siège 0, siège 1) | Victoires du siège 0 |
| --- | --- |
| États-Unis, Chine (par défaut) | 34 |
| Chine, États-Unis | 10 |
| États-Unis, États-Unis | 25 |
| Chine, Chine | 19 |

En miroir, le siège 0 gagne 44 parties sur 80 : pas d'avantage de siège net.
Les États-Unis gagnent 64 parties sur 80, quel que soit leur siège.
À l'âge 1, les mêmes graines donnent 18 victoires des États-Unis sur 38 (`avant-hard-age1-40.txt`) : le déséquilibre naît à l'âge 2.

### 3.2 La cause

Au départ « orbite », chaque pays a accueilli son génie et fait 3 lancements.
Le génie américain a sa « signature » : la Constellation, +3 Crédits/s, Projet planétaire -20 %.
Le génie chinois ne fait que des Parcs solaires et des véhicules moins chers, dont l'âge 2 n'a presque plus besoin.
Or depuis le lot 7c, la Nanofabrique change 240 Crédits par minute en 120 Matériaux avancés : chaque Crédit d'avance devient de la flotte.
Partie commentée, graine 101 : à la 5e minute, l'armée terrestre américaine compte 41 unités contre 27, la Chine perd la Terre à la 10e.

Preuve : la même série sans les +3 Crédits/s de la Constellation donne 21 victoires américaines sur 40 au lieu de 34 (`exp-sans-constellation-hard-orbite-40.txt`, binaire de travail où la signature américaine est retirée, relancé et gardé après la revue).
Un bonus de Nanofabrique pour la Chine (+30 %, +50 % de production) ne suffisait pas (`exp-cn30-*`, `exp-cn50-*`) : la guerre se décide d'abord sur Terre, en Crédits.

### 3.3 La correction

Le génie chinois gagne une signature d'âge : dès que l'orbite est ouverte, « ses batteries s'exportent : +2 Crédits/s ».
`GeniusDef.SignatureAge` (nouveau) met la signature en service à partir d'un âge, comme `SignatureLaunches` le fait à partir d'un nombre de lancements ; la simulation et l'infobulle de Cohésion lisent la même règle (`GeniusDef.SignatureInService`).
Test : `GeniusTests.China_genius_exports_batteries_for_credits_once_the_orbit_is_open` (départ fin-age1 : rien à l'âge 1, le bonus après le Projet planétaire).
Le GDD (tableau des nations) est à jour.

Le niveau Normal réagit beaucoup plus fort que le Difficile aux Crédits : le choix du montant est un compromis.
Part des victoires américaines, 80 parties par case (40 dans chaque ordre des nations, graines 101) :

| Bonus chinois | Difficile | Normal |
| --- | --- | --- |
| aucun (`main`) | 80 % | 70 % |
| +1,5 Crédits/s | 63 % | 44 % |
| **+2 Crédits/s (retenu)** | **64 %** | **35 %** |
| +2,25 Crédits/s | 60 % | 46 % |
| +3 Crédits/s | 65 % | 20 % |
| +4,5 Crédits/s | 52 % | 14 % |

Confirmation sur les graines 201 à 240 (`final/*-201*.txt`, `n40-base-s201*.txt`, `avant-hard-orbite-40-s201*.txt`) :

| | `main` | +2 Crédits/s |
| --- | --- | --- |
| Difficile, 160 parties | États-Unis 125 (78 %) | États-Unis 95 (59 %) |
| Normal, 159 et 160 parties | États-Unis 111 (70 %) | États-Unis 64 (40 %) |

Le Difficile penche encore vers les États-Unis (59 %) et le Normal maintenant vers la Chine (40 % pour les États-Unis) : le réglage resserre les deux niveaux, il ne les équilibre pas chacun.
Entre 1,5, 2 et 2,25 Crédits/s, les écarts restent dans le bruit à 80 parties : 2 n'est pas un optimum mesuré, seulement une valeur du palier où aucun niveau ne dépasse 2 parties sur 3.
Au-delà de 3 Crédits/s, la Chine écrase le Normal ; sans bonus, les États-Unis écrasent les deux.
Limite : tout le calibrage part du départ « orbite », où les États-Unis ont déjà leurs 3 lancements ; dans une partie jouée depuis le début, la Constellation peut arriver plus tard que le bonus chinois (décision 1).

### 3.4 Chacun pour soi et équipes

Sièges : États-Unis aux sièges pairs, Chine aux impairs ; 12 parties par ligne, graines 101 à 112.

| Partie | Sans le bonus (victoires par siège) | Cette branche |
| --- | --- | --- |
| 3 joueurs, Difficile | 3 / 0 / 9 | 4 / 5 / 3 |
| 4 joueurs, Difficile | 4 / 0 / 8 / 0 | 2 / 2 / 2 / 5, 1 nulle |
| 3 joueurs, Normal | 0 / 5 / 7 | 5 / 4 / 3 |
| 4 joueurs, Normal | 2 / 2 / 3 / 4, 1 nulle | 5 / 1 / 2 / 4 |
| 2v2 Difficile, 30 parties (graines 301) | 17 / 13 | 18 / 12 |
| 2v2 Normal, 30 parties | non mesuré | 17 / 13 |

Avant, en Difficile, seuls les sièges américains gagnaient (24 parties sur 24).
Les équipes 2v2 mêlent un pays de chaque côté : elles étaient déjà équilibrées.
L'anneau orbital à 3 et 4 joueurs ne montre pas d'avantage de siège.
À 12 parties par ligne, ces séries ne mesurent pas un équilibre : elles montrent seulement que le 24 sur 24 américain a disparu.

### 3.5 Âge 1 inchangé

- Les 4 replays de référence (`ReferenceReplayTests`) passent sans réenregistrement.
- Séries `--series easy,normal,hard --games 10` et `--teams 2v2 --games 4 --seed 3` : empreintes finales identiques à `main` (`avant-series-age1.txt`, `final/series-age1.txt`, `avant-2v2-age1.txt`, `final/2v2-age1.txt`).
- Le bonus ne vit que sur `PlayerState.Age >= 2`, donc après le Projet planétaire.

## 4. Le parcours d'un joueur

### 4.1 Passer de l'âge 1 à l'âge 2

Capture au moment où le Projet planétaire s'achève (départ fin-age1, 3 minutes) : l'alerte « Orbite ouverte : votre Dock orbital et deux Cargos vous attendent. Clic ou F6 : y aller » et l'onglet « Orbite terrestre » apparaissent ; c'est clair.
La barre du haut gagne une troisième ligne (Calcul, Mat. avancés, Masse orbitale, Hélium-3), chaque stock avec une infobulle qui dit d'où il vient.

Le défaut était la suite.
Le guide passait directement à « Réunissez le coût du Premier Pétale (il manque 400 calcul, 1 100 matériaux avancés, 400 masse orbitale) », avec un clic qui ne fait rien.
Un joueur qui n'a pas lu le design ne sait pas qu'il faut une Nanofabrique, un Pas de tir et une Datacité, ni où ils sont (page 2 de la grille de l'ouvrier, touche N).
Les bots, eux, suivent cette chaîne (`OrbitModule.EarthWish`, `PetalModule`).

Corrigé (`ProgressionGuide.MissingProducer`) : tant qu'il manque au Pétale un stock dont le joueur n'a aucun producteur, le guide dit « Construisez : Nanofabrique », puis le Pas de tir, puis la Datacité, avec ce que fait le bâtiment et son coût ; un clic montre la Terre et pose le bâtiment.
Sur l'orbite, le guide garde ses étapes (Cargos au travail, flotte) avant de revenir à la chaîne.
Captures : `critique-age2-avant-depart-orbite-*.png`, `critique-age2-apres-depart-orbite-1280.png`, `critique-age2-apres-passage-age2-*.png`.

Retour en orbite après une Capsule (Terre et orbite perdues l'une après l'autre) : le guide disait « Orbite perdue : reconstruisez un Centre spatial » alors que le Centre de gouvernement n'est qu'un chantier et que la Base militaire et le Complexe industriel manquent ; le bouton aurait été grisé.
Corrigé : « Orbite perdue : achevez d'abord votre Centre de gouvernement (6 %) », puis chaque maillon de la chaîne jusqu'au Pas de tir, dans l'ordre des prérequis du contenu.
Captures : `critique-age2-avant-orbite-perdue-1280.png`, `critique-age2-apres-orbite-perdue-*.png`.

### 4.2 Lisibilité de l'orbite et des coûts

- La vue orbitale se lit bien : le Dock au centre, le globe en bas, les orbites en arcs, la Lune en gris sur la minicarte, le compteur « Débris 0/100 » sous la minicarte.
- Le Premier Pétale (400 Calcul, 1 200 Matériaux avancés, 600 Masse orbitale) dépassait la largeur du bouton (66 pixels) à la taille minimale de texte (13) ; il s'affichait « 00 1200 60 ».
  `CommandButton.FitCost` passe un coût de plus de 10 caractères sur deux lignes et réduit l'icône d'autant ; les autres coûts ne changent pas.
- Dans « 30 40 » (un Cargo), le lavande des Matériaux avancés et le pervenche de la Masse orbitale se confondaient ; ils passent au violet (0,80 ; 0,58 ; 1,00) et à l'azur (0,42 ; 0,70 ; 1,00).
- Captures zoomées : `critique-age2-avant-grilles-zoom.png`, `critique-age2-apres-grille-cargo-zoom.png`, `critique-age2-apres-grille-dock-zoom.png`.

### 4.3 Comprend-on comment gagner ?

Oui par le guide et les alertes (Pétale à bâtir, décompte du nôtre, décompte adverse en bandeau rouge, « Éliminez X sur chacune de ses cartes » sinon), et l'écran de fin dit pourquoi on a gagné (« Votre Premier Pétale a tenu : l'essaim de Dyson est lancé. »).
Le panneau du Gouvernement, lui, ne citait que l'élimination : corrigé, il cite les deux victoires.
La bulle « Âge maximal » du menu de partie ne cite que l'élimination : non touchée (menu de l'agent réseau).

### 4.4 Retour sur Terre

Le chemin est complet et guidé : alerte « Carte Terre perdue … une Capsule de retour, produite au Dock orbital », onglet « perdue », guide « Terre perdue : lancez une Capsule de retour au Dock », puis « Retour sur Terre : vos ouvriers bâtissent un Centre de gouvernement ».
Il faut 400 Matériaux avancés et 100 Hélium-3 en orbite : c'est la limite de la section 5.

## 5. Rythme et fins de partie

Départ « orbite », 20 graines par affrontement (`final/series-orbite.txt`) :

| Affrontement | Durée moyenne | Conquête / Pétale |
| --- | --- | --- |
| Facile contre Facile | 20,2 min | 0 / 20 |
| Normal contre Normal | 24,2 min | 10 / 10 |
| Difficile contre Difficile | 24,7 min | 12 / 8 |
| Facile contre Normal ou Difficile | 16,3 à 16,5 min | 20 / 0 |

Depuis fin-age1 (`final/series-finage1.txt`), Normal et Difficile se décident sur Terre avant que l'orbite ne s'ouvre (9 à 17 minutes) : le Centre spatial pris pendant les 3 minutes du projet.

### 5.1 Le Pétale finit presque toutes les parties à plusieurs

| Partie (12 graines) | Fins par le Pétale |
| --- | --- |
| 3 et 4 joueurs, Difficile | 23 sur 23 finies |
| 3 et 4 joueurs, Normal | 23 sur 24 |
| 2v2 Difficile, 30 parties | 28 sur 30 |
| 2v2 Normal, 30 parties | 20 sur 30 |

Partie commentée à 4 joueurs Difficile (graine 101) : entre la 15e et la 20e minute, trois joueurs perdent la Terre ; à la 20e, ils n'ont plus qu'un Dock, deux Plateformes et quelques vaisseaux.
Le dernier joueur entier pose son Pétale à la 22e minute et gagne à la 27e ; personne ne peut l'en empêcher.
J'ai corrigé un défaut des bots (ils visaient le Pétale du premier ennemi dans l'ordre des sièges, plus celui qui gagne le premier), sans changement mesurable : ce n'est pas la cause.

### 5.2 Le joueur coincé en orbite

Dans la même partie, les trois vaincus restent sept minutes sans rien pouvoir faire : 80 à 244 Matériaux avancés, les astéroïdes vidés, 3 000 à 5 000 Crédits qui montent (Constellation) sans emploi, car la Nanofabrique est sur Terre.
La Capsule de retour coûte 400 Matériaux avancés : ils ne la paieront jamais.
Pour un humain, c'est un temps mort complet : ni défaite, ni retour, jusqu'au Pétale du vainqueur.
C'est un choix de règle (section 7).

### 5.3 Temps morts au départ « orbite »

Les deux premières minutes, un joueur n'a que deux Cargos à envoyer et une Nanofabrique à poser ; le Calcul ne vient qu'avec la Datacité, qui demande 300 Matériaux avancés.
Le guide occupe désormais ce temps (section 4.1) ; la partie commence vraiment vers la 5e minute, quand les premières Frégates sortent.

## 6. Facile contre Facile

Facile ne se bat pas en orbite : c'est une course au Pétale, déterministe, gagnée par les États-Unis 18 fois sur 20 au siège 0 et 17 fois sur 20 au siège 1 (`easy-inv.txt`), 8 sur 20 en miroir.
Le bonus chinois n'y change rien (les mêmes durées à la seconde) : la course ne dépend pas des Crédits.
Hypothèse non vérifiée : la recherche +10 % des États-Unis achève plus tôt une amélioration d'âge 2 de la Nanofabrique ou de la Datacité.
Sans enjeu pour un joueur humain (il joue contre Facile, pas Facile contre Facile) ; à revoir si Facile doit défendre son orbite.

## 7. Décisions à soumettre à Hugo

1. **Le bonus d'âge 2 du génie chinois, +2 Crédits/s** (section 3).
   Alternatives : retirer la Constellation américaine à l'âge 2, ou donner à chaque nation un bonus d'âge 2 propre et thématique.
   Le niveau Normal est très sensible aux Crédits (de 2,25 à 3 Crédits/s, la Chine passe de 54 % à 80 % des parties Normal) : tout futur bonus de Crédits demande la même série.
   Non mesuré : une partie jouée depuis le début (`--scenario debut --max-age 2 --games 40`, dans les deux ordres de nations), où la Constellation dépend de 3 lancements et le bonus chinois tombe dès le Projet planétaire.
2. **Un joueur réduit à l'orbite sans astéroïdes n'a plus de retour** (section 5.2).
   Pistes : un petit débit de Matériaux avancés au Dock (déjà proposé au lot 7c), une Capsule payable en partie en Crédits, ou une défaite quand plus aucun retour n'est possible.
3. **Le Pétale décide presque toutes les parties à plusieurs** (section 5.1).
   C'est peut-être voulu (une fin pour les parties où personne ne peut plus conquérir), mais la conquête ne gagne presque jamais à 3 ou 4.
   Pistes : un décompte plus long avec plus de joueurs, ou un Pétale que chaque adversaire voit dès le chantier.
4. **L'indice Kardashev après le Projet planétaire** : le jeu annonce « le pays passe au type I », la barre du haut affiche toujours 0,80 (le type I vaut 40 000 MW dans la formule de Sagan).
   Pistes : afficher le type atteint à côté de l'indice, ou dire « en route vers le type I ».
5. **La bulle « Âge maximal » du menu de partie** devrait citer la victoire par le Pétale ; à faire avec l'agent réseau, qui tient ce fichier.

## 8. Revue adverse

Un sous-agent a relu le commit sans ma conclusion ; rapport : `_sessions/2026-12-07-rts-futuriste-mvp/revue-critique-gameplay-age2.md`.
Il a recompté les pourcentages, vérifié les binaires des mesures, l'âge 1 inchangé et le déterminisme ; aucun constat bloquant, aucun constat de sécurité.

Corrigés :

- I1 : en vue orbite, le guide montrait toujours la chaîne Nanofabrique et sautait « Mettez vos Cargos au travail » et « Formez une flotte » ; seul le chantier du Pétale passe maintenant devant (capture `critique-age2-apres-guide-vue-orbite.png`).
- I2 : ce rapport est commité.
- I3 : le rapport dit que le Normal penche maintenant vers la Chine et que 2 Crédits/s est dans le bruit face à 1,5 et 2,25 ; le total « 159 sur 320 », qui masquait deux déséquilibres opposés, est retiré.
- M1 : le panneau du génie affiche « Signature : à l'âge 2 » puis « en service ».
- M3 : les pourcentages ne sont plus figés dans le commentaire du contenu, qui renvoie à ce rapport.
- M4 : l'écart dû au hasard est corrigé (écart type 3, significatif au-delà de 6 sur 40).
- M5 : l'expérience sans la Constellation est relancée et gardée (21 sur 40, identique).
- M6 : la provenance des fichiers `avant-*` à plusieurs joueurs est écrite, la colonne s'appelle « Sans le bonus ».
- M7 : la capture 1280 du départ orbite est refaite avec le texte final.
- M8 : la limite du calibrage (départ orbite seulement) est écrite en section 3.3 et dans la décision 1.
- M9 : `FitCost` ne coupe plus un coût d'un seul bloc.
- M10 : la Frégate est « portée moyenne », le Torpilleur reste « longue portée ».

Écartés :

- M2 (la description chinoise cite l'âge 2 même dans une partie limitée à l'âge 1) : la description est du contenu partagé, et la conditionner au réglage de partie ajouterait une logique client pour une phrase qui reste vraie.
- M10, test du ciblage du Pétale ennemi par les bots : changement sans effet mesurable sur 24 parties, un scénario à 3 joueurs coûterait plus qu'il ne protège.
- M11 (Difficile ne bat Normal que 11 fois sur 20 depuis l'orbite) : hors périmètre, signalé à l'agent des bots via ce rapport.

Vu en refaisant les captures, non corrigé : en vue orbite, le bouton du haut à gauche dit « 2 ouvriers inactifs » pour des Cargos (`Hud.cs`, fichier partagé).

## 9. Vérifications

- `dotnet build Kardashev.slnx` et `dotnet build game/Game.csproj` : 0 avertissement.
- `dotnet test Kardashev.slnx` : Sim 372 réussis et 2 ignorés, Net 63 réussis.
- `--selftest` : 227/227 en 1600x900 et en 1280x720, après toutes les corrections ; captures de l'âge 2 regardées (départ orbite, orbite perdue, grille du Cargo, décompte et fin par le Pétale).
- Âge 1 identique : replays de référence et empreintes des séries (section 3.5).
