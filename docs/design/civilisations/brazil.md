# Brésil (`brazil`)

Réalisé le 12/12/2026 dans le cadre de `GABARIT.md` ; contenu dans `src/Sim/Content/GameContent.Nation.Brazil.cs`.
Conception d'origine : `_sessions/2026-12-07-rts-futuriste-mvp/civilisations/brazil.md`.
Le ton reste celui de la conception : l'humour vise les sommets internationaux, leurs déclarations non contraignantes et les communiqués officiels, jamais la personne qui inspire le génie ni les Brésiliens.

## Identité

Agro-puissance : des fermes qui nourrissent une infanterie nombreuse et mobile, cachée dans les forêts, et un choix entre la forêt debout et la forêt rasée.
Forces : Fermes +10 % et un fantassin payé surtout en nourriture ; une infanterie invisible à plus de 4 cases quand elle attend près des arbres ; des unités des âges 3 et 4 qui se réparent hors du feu.
Faiblesses : Centres d'affaires -10 %, donc moins de Crédits tardifs ; aucun avantage de recherche ni de construction ; le camouflage ne sert à rien sans arbres (Désert).
Il se joue autrement parce qu'il a un choix propre, visible sur la carte : garder la forêt autour de son Centre de gouvernement pour son génie, ou la raser avec le Front pionnier, qui ferme la porte au génie : le Projet planétaire attend alors la jauge d'émergence pleine, sans les revenus du génie.

## Bonus

| Source | Effet |
| --- | --- |
| Nation | Fermes +10 % ; Centrales thermiques : combustible -20 %, émissions -10 % ; Centres d'affaires -10 %. |
| Génie (Marina Silva, l'Écologue des forêts) | +1 Crédit/s (+1,5 avant l'équilibrage d'ensemble du 12/12), Cohésion +5, pertes agricoles dues au climat -50 %. Accueil 250 Crédits ; accéléré tant que 60 % des arbres présents au départ à 16 cases du Centre de gouvernement sont debout. |
| Signature (dès l'âge 2) | « Sommet de la forêt debout » : +1 Crédit/s, et émissions de tous les joueurs -5 % (la plus forte seulement, jamais cumulée) ; ses engagements divisent : Cohésion -2 (depuis le 14/12). |
| Âge 3 | Biosphères embarquées : Anneaux d'habitat -20 %. |
| Technologie propre | Front pionnier (Centre de gouvernement, touche D, prédatrice, 150 Crédits, 30 s) : matériaux récoltés +20 %, Fermes +10 %, émissions +15 %, Cohésion -5 ; exclut le génie dans les deux sens ; le Projet planétaire demande alors la jauge pleine au lieu du génie. |

## Unités propres

| Âge | Bâtiment | Unité | Remplace | Chiffres | Contres |
| --- | --- | --- | --- | --- | --- |
| 1 | Base militaire | Combattant de selva (`jungle_fighter`) | le Fantassin | 55 Nourriture, 15 Crédits ; 63 PV ; 2,42 cases/s ; vue 9 ; armes du Fantassin ; 15 s ; camouflage : immobile à 2 cases d'un arbre, vu seulement à 4 cases, 3 s à découvert après un tir | Blindé, Tireur d'élite, Artillerie, Tourelle |
| 2 | Dock orbital | Chasseur équatorial (`equatorial_fighter`) | le Chasseur orbital | 40 Matériaux avancés, 70 Masse orbitale ; 81 PV ; 16 s ; le reste du Chasseur | Frégate laser, Plateforme de défense |
| 3 | Chantier stellaire | Nuée symbiotique (`symbiotic_swarm`) | la Nuée de drones | 30 Calcul, 30 Matériaux avancés, 40 Flux ; 100 PV ; 4,05 cases/s ; régénère 2 PV/s après 4 s sans dégât ; 22 s | Corvette |
| 4 | Chantier galactique | Vaisseau-forêt (`forest_ship`) | le Vaisseau-monde | 240 Flux, 64 Matière exotique ; 935 PV ; régénère 3 PV/s après 6 s sans dégât ; 52 s | Brise-coque, Lanceur relativiste |


Écarts à la conception :
- Fermes +10 % (+15 % prévu) et Combattant de selva à 55 Nourriture, 15 Crédits et 63 PV (60, 10 et 66 prévus) : la première mesure donnait 66 % en Normale et 70 % en Difficile (section Équilibre).
- Chasseur équatorial à 70 de Masse orbitale (60 prévus) : à -25 % de masse, on en a 1,2 fois plus pour le même prix, soit environ 1,3 fois la force d'un Chasseur (calcul de Lanchester, nombre au carré fois PV, non mesuré) ; à 70, environ 1,07.
- Le Front pionnier ne fermait pas seulement le génie : le Projet planétaire, qui ouvre l'âge 2, exige un génie accueilli, donc la technologie enfermait le Brésil à l'âge 1. Un joueur qui a écarté son génie par une technologie remplit cette condition avec la jauge d'émergence pleine (`Simulation.GeniusRequirementMet`), sans les effets du génie.
- Le Front pionnier ne fait pas démissionner le génie (règle de départ absente) : repli de la conception, les deux s'excluent (`TechDef.ExcludesGenius`). Il est refusé tant que le génie est accueilli, et une fois recherché ou en file, le génie ne peut plus être accueilli.
- Le camouflage, la régénération, la condition de forêt et les émissions de tous sont réalisés comme règles génériques, sans repli.

## Règles génériques ajoutées par le Brésil

- `GeniusCondition.ForestStanding` : `AcceleratorCount` en pour cent des arbres debout dans `AcceleratorRadiusTiles` cases du Centre de gouvernement, rapportés au compte fait dès que le joueur a un Centre (`PlayerState.StartForest`, sauvé dans l'instantané, haché seulement s'il est compté). Sans arbre au départ, la condition n'est jamais remplie.
- `Stat.AllEmissions` : ajoutée aux émissions de chaque joueur encore en jeu, le porteur compris, la plus forte seulement.
- `TechDef.ExcludesGenius` : la technologie et le génie de la nation s'excluent ; la jauge continue de monter sans annoncer de génie, et pleine elle remplace le génie pour le Projet planétaire ; les bots ne la recherchent qu'avec le profil prédateur, et jamais génie accueilli.

Bornes du gabarit : la nation a quatre modificateurs (trois au plus) parce que le bioéthanol en porte deux, combustible et émissions, sur les seules centrales thermiques ; le génie n'a pas de défaut chiffré, son travers est le Front pionnier, qui le ferme pour toute la partie.

## Profil d'IA

`NationAi(Rush: 60, Harass: 140, Timing: 80, Boom: 120)` (poids 15, 35, 20, 30 multipliés par 4) : une infanterie mobile et camouflée sert le harcèlement, les fermes servent le développement ; peu de ruée, le Combattant de selva n'est pas plus fort qu'un Fantassin à coût égal.
Les comportements propres de la conception (escouades en embuscade aux lisières, ratio de fermes, retraite de flotte à 70 % de PV moyens) ne sont pas réalisés : le cadre joue seulement l'attente sous les arbres des unités camouflées et la retraite pour régénérer.

## Modèles et voix

- Les quatre unités se dessinent avec le modèle de leur famille, plus grand et au bouton doré (repli du cadre) ; modèles propres à faire selon les silhouettes de la conception (chapeau de brousse et feuillage ; anneau de réservoir largable ; graines ailées vert-bronze ; trois dômes de forêt).
- Voix : les voix françaises (repli du cadre), aucune génération ElevenLabs.
- Ton de l'annonceur : service de communication gouvernemental qui annonce chaque chantier comme un plan national historique. Exemples : Combattant de selva, « Compris. On passe par les arbres. » ; Front pionnier, « Le gouvernement annonce un plan de développement durable de la forêt. Il en restera. » ; signature, « Le Sommet de la forêt debout s'achève sur une déclaration ambitieuse. Elle n'engage personne. »

## Équilibre

Banc à coût égal du Combattant de selva (`--nation-bench brazil`, valeur adverse battue par unité de valeur) : contre le Fantassin 1,00 (famille, borne 0,67 à 1,5) ; le Blindé le bat de 2,04, le Tireur d'élite de 1,55 ; il bat le drone de 2,20.
Le banc ne voit pas le camouflage (combat en plaine).
Les unités des âges 2 à 4 sont ajoutées aux triangles de leur carte (`OrbitFleetTests`, `SolarFleetTests`, `GalaxyFleetTests`).

`tools/check-nation.sh brazil`, première version (chiffres de la conception) : 215 parties sur 400 (54 %), mais 38 % en Très facile, 41 % en Facile, 66 % en Normale et 70 % en Difficile.
Sans camouflage, la Normale et la Difficile restaient à 70 % : la force venait de l'économie (nourriture et fantassin presque sans Crédits), pas du camouflage.
Version finale (12/12/2026) : `NATION-CHECK brazil : OK`, 191 parties gagnées sur 399 décidées (48 %) ; Très facile 41 %, Facile 36 % (2,8 écarts types), Normale 58 %, Difficile 57 %.
À surveiller : la faiblesse en Facile ; si une nouvelle mesure met le Brésil sous 40 % au total, remonter les Fermes à +12 % d'abord.

Équilibrage d'ensemble à dix nations (12/12/2026) : génie à +1 Crédit/s au lieu de +1,5.
En Normale, sans génie le Brésil tombait de 68 à 59 %, sans bonus de nation à 57 % ; un profil d'IA neutre n'y changeait rien (67 %), le Combattant de selva à 20 Crédits non plus (67 et 66 % aux deux graines).
Avant : 52 % au total ; Très facile 35 %, Facile 41 %, Normale 69 % (246 sur 358), Difficile 64 %.
Après : 50 % au total ; Très facile 36 %, Facile 40 %, Normale 64 % (230 sur 358), Difficile 60 %.
En Normale, 4,5 points de baisse, à 1,3 écart type de différence : la direction est celle du diagnostic sans génie, l'amplitude reste dans le bruit.
Mesure : `--nation-table --games 20` à `--seed 1` et `--seed 2`, chaque paire sur ses propres graines, 1 440 parties par nation (écart type 1,3 point au total, 2,6 par niveau) ; rapport `rapport-equilibrage-nations.md` du dossier de session.
À surveiller : l'écart entre les niveaux (36 % en Très facile, 64 % en Normale), qui vient du jeu des bots plutôt que d'un bonus.


### Départ à un âge avancé (12/12/2026)

Mesure : `--nation-table --start-age N --games 8 --seed 1`, quatre niveaux, 288 parties par nation et par âge (écart type ~3 points).
Avant sur `main` d41825a (âge 1 : la mesure finale de `rapport-equilibrage-nations.md`), après sur `main` bd539d4 (murs et portes) avec le levier ; le détail est dans `rapport-depart-age.md` du dossier de session.

Levier : signature de l'âge 2 (« Sommet de la forêt debout ») de +2 à +1 Crédit/s.

| Départ | Avant | Après |
| --- | --- | --- |
| Âge 2 | 66 % | 60 % |
| Âge 3 | 54 % | 42 % |
| Âge 1 (graines 1 et 2) | 50 % | 50,5 % |

La signature ne joue qu'à partir de l'âge 2 : l'âge 1 ne bouge que par les autres nations.
L'âge 3 a perdu douze points : le levier est sans doute trop fort pour lui, à revoir avec l'âge 3 seul.

### Équilibrage des âges 2 à 4 (14/12/2026)

Levier retenu : signature (âge 2) Cohésion -2 (« ses engagements divisent »).
Diagnostic : même mécanique que l'Inde, une fois l'Inde corrigée : 90 % en Très facile et Facile à l'âge 2 (Cohésion 65 de départ, +5 du génie, au-dessus du seuil de 70).
Essais (deux graines de 144 parties) : Cohésion -5, 33 % ; -5 avec +2 Crédits/s, 35 % ; -3, 57 et 55 % ; -2, 45 et 45 %.
L'effet n'est pas monotone, à cause du seuil de 70 : à revoir si la Cohésion change.

| Départ | Avant | Après | Après par niveau (TF / F / N / D) |
| --- | --- | --- | --- |
| Âge 2 | 60,0 % | 44,3 % | 45 / 62 / 34 / 36 |
| Âge 3 | 43,4 % | 43,0 % | 54 / 47 / 45 / 26 |
| Âge 4 | 49,3 % | 52,3 % | 52 / 54 / 50 / 53 |
| Âge 1 (`--games 20`) | 52,2 % | 52,0 % | 41 / 44 / 67 / 56 |

Mesure : `--nation-table veryeasy,easy,normal,hard --start-age N --games 8` à `--seed 1` et `--seed 2`, 576 parties par nation et par âge (écart type ~2 points au total, ~4 par niveau).
Avant : `main` 5fa1e41 ; après : les leviers du 14/12 sur les sept nations ensemble.
Âge 1 : avant, l'après de l'équilibrage de l'âge 1 ; après, mesuré sans les deux derniers leviers (Russie +15 au lieu de +10, Brésil), qui ne jouent pas avant la toute fin de l'âge 1.
Détail : `rapport-equilibrage-ages-2-4.md` du dossier de session `_sessions/2026-12-13-equilibrage-ages-2-4/` du worktree.

## Risques

- Ruée d'infanterie nourrie par les fermes : surveiller les paires dans `--nation-table` ; si le Brésil dépasse 60 % au total, regarder d'abord le génie, dont le retrait complet faisait tomber la Normale de 68 à 59 % (12/12).
- Camouflage frustrant pour un humain : révélé dès qu'il tire, et seulement à l'arrêt ; l'éclaireur et la Tourelle le trouvent à 4 cases.
- Régénération aux âges 3 et 4 : rien ne régénère sous le feu ; les triangles de `SolarFleetTests` et `GalaxyFleetTests` gardent le contre.
- Front pionnier : il ferme le génie mais pas le Projet planétaire ; la part de parties où les bots prédateurs le prennent n'est pas mesurée.
