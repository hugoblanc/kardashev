# Nigeria (`nigeria`)

Réalisée le 12/12/2026 dans le cadre de `GABARIT.md` ; contenu dans `src/Sim/Content/GameContent.Nation.Nigeria.cs`.
Conception d'origine : `civilisations/nigeria.md` du dossier de session `_sessions/2026-12-07-rts-futuriste-mvp/` (non versionné).

## Identité

Le nombre et le mouvement : un démarrage rapide sur des ouvriers bon marché, et une armée légère qui frappe partout à la fois.
Forces : des Ouvriers 20 % moins chers (40 Nourriture au lieu de 50) ; des Centrales thermiques qui donnent 10 % de MW en plus ; un Marché moins cher pour changer de composition en cours de partie ; le Voltigeur à moto, qui rattrape les ouvriers et l'artillerie.
Faiblesses : des unités propres rapides mais plus fragiles, qui perdent un combat frontal contre une ligne qui tient (Blindés, Tireurs d'élite) ; aucun bonus militaire ni de recherche ; un génie qui rend la voie fossile tentante.
Elle se joue différemment parce que son joueur se demande « que vendre au Marché » et « où frapper », pas « quoi rechercher » (États-Unis) ni « quoi bâtir » (Chine).

## Bonus

| Source | Effet |
| --- | --- |
| Nation | Ouvriers -20 % (`UnitCost`, `worker` ; -15 % avant l'équilibrage d'ensemble du 12/12) ; commission du Marché 24 % au lieu de 30 % (`TradeFee -6`, en points de commission) ; Centrales thermiques +10 % de MW (`FossilOutput`, ajouté le 13/12). |
| Génie (Baron du ciment) | Bâtiments -10 %, combustible des Centrales thermiques -30 %, Cohésion -4 (monopole). |
| Accélération du génie | 3 Mines achevées (`GeniusCondition.ThreeMines`, règle générique). |
| Signature (3 lancements) | +3 Crédits/s, Projet planétaire -10 %, Centres de données +15 % de Calcul (depuis le 14/12). |
| Âge 3 | Segments d'essaim +10 %, ce qui annule pour eux le ciment du génie (Forges stellaires -15 % avant le 14/12). |

`Stat.TradeFee` est branchée sur le Marché par un autre lot ; la nation la déclare seulement, en points ajoutés à `MarketRules.CommissionPercent` (30 - 6 = 24), comme le propose aussi le document de l'Arabie saoudite.

## Unités propres

| Âge | Bâtiment | Unité | Remplace ou ajoute | Chiffres | Contres |
| --- | --- | --- | --- | --- | --- |
| 1 | Base militaire | Voltigeur à moto (`moto_rifleman`) | En plus du Fantassin | 45 Nourriture, 30 Crédits ; 60 PV ; dégâts 6, portée 3,5, 1 tir/s ; 3,4 cases/s ; +50 % contre les drones, +100 % contre les civils, +50 % contre le siège, -40 % contre les véhicules, -50 % contre les bâtiments ; 17 s | Blindé, Tireur d'élite, Fantassin à coût égal |
| 2 | Dock orbital | Intercepteur Harmattan (`harmattan_fighter`) | Remplace le Chasseur orbital | 36 Matériaux avancés, 72 Masse orbitale ; 76 PV ; 8 dégâts toutes les 0,75 s, portée 4 ; 6,9 cases/s ; vue 12 ; +150 % contre les civils, +100 % contre les Torpilleurs ; 16 s | Frégate laser, Plateforme de défense |
| 3 | Chantier stellaire | Nuée de microdrones (`micro_swarm`) | Remplace la Nuée de drones | 35 Matériaux avancés, 55 Flux, aucun Calcul ; 85 PV ; 10 dégâts/s, portée 3 ; 4,95 cases/s ; +150 % contre les vaisseaux, -50 % contre les chasseurs ; 18 s ; population 2 | Corvette à laser |
| 4 | Chantier galactique | Coursière stellaire (`star_courier`) | Remplace la Sentinelle | 77 Flux, 7 Matière exotique ; 125 PV ; 10 dégâts toutes les 0,75 s, portée 4 ; 6,9 cases/s ; vue 13 ; +50 % contre les Brise-coque, +150 % contre le siège, +150 % contre les civils, -50 % contre les bâtiments ; 18 s | Vaisseau-monde, Bastion |

Banc à coût égal de la Terre (`--nation-bench nigeria`, valeur adverse battue par unité de valeur) : contre le Fantassin 0,89 (famille, et le Fantassin le bat à 1,07) ; contre le drone 1,87 et l'Artillerie 1,79 (ses cibles) ; le Blindé (2,08) et le Tireur d'élite (1,58) le battent.

Les vaisseaux n'ont pas de banc par nation : ils ont pris leur place dans les tests de triangle de leur carte (`OrbitFleetTests`, `SolarFleetTests`, `GalaxyFleetTests`).
- L'Intercepteur bat le Torpilleur et perd contre la Frégate à coût égal, des deux côtés du champ ; à 76 PV pour 90 % du prix, il vaut un peu moins par coût que le Chasseur et gagne en vitesse et en vue.
- La Corvette bat la Nuée de microdrones de 1,85 fois son prix (1,88 contre la Nuée commune), et la Nuée de microdrones bat la Frégate de 1,67 (1,62 pour la commune) ; le prix des tests compte le Calcul comme le Flux, donc son vrai avantage, ne demander aucun Calcul, n'y paraît pas.
- La Coursière bat le Brise-coque de 1,75 à 1,86 fois son prix (1,85 à 1,98 pour la Sentinelle) ; le Vaisseau-monde la bat de 1,50 à 1,80 (1,80 à 2,25 contre la Sentinelle).
  La mesure avance par marches : à 120 PV elle saute à 2,25 à 3,00, hors de la borne du test (2,5) ; 125 PV est le réglage le plus fragile qui reste dans les deux bornes.
  Le document la voulait en ajout ; le cadre refuse un ajout dans la galaxie, elle remplace donc la Sentinelle et garde son bonus contre le Brise-coque (+50 %).

## Profil d'IA

`NationAi(Rush: 100, Harass: 140, Timing: 72, Boom: 88, UniqueSharePercent: 45)` : une armée rapide et un peu fragile gagne en usant l'économie adverse, pas dans une grosse bataille à l'heure ; elle garde une part de ruée, parce que ses ouvriers bon marché libèrent tôt de la Nourriture pour l'armée.
45 % de l'infanterie en Voltigeurs, le reste en Fantassins ; les vaisseaux remplacent ceux de la flotte commune.

## Modèles et voix

- Modèles : à faire (`art/models/moto_rifleman.py` en premier) ; en attendant, chaque unité est dessinée avec le modèle de sa famille, 18 % plus grande, bouton doré.
- Voix : les voix françaises du cadre ; aucune génération ElevenLabs.
  Le document de conception prévoit un annonceur en français au ton de communiqué officiel, et des unités en anglais par de vrais comédiens nigérians, jamais en pidgin ni avec un accent de synthèse.

## Équilibre

`tools/check-nation.sh nigeria` (12/12/2026, pointe 6fbc4c3, `TradeFee` pas encore branchée) : banc OK, parties OK.

| Niveau | contre les États-Unis | contre la Chine | Total |
| --- | --- | --- | --- |
| Très facile | 8 / 20 | 9 / 20 | 17 / 40 (42 %) |
| Facile | 7 / 20 | 8 / 20 | 15 / 40 (38 %) |
| Normale | 12 / 20 | 6 / 20 | 18 / 40 (45 %) |
| Difficile | 9 / 20 | 7 / 20 | 16 / 40 (40 %) |
| Tous niveaux | 36 / 80 | 30 / 80 | 66 / 160 (41 %, 2,2 écarts types) |

Le Nigeria est dans la borne, mais près de son plancher (40 %) : le Marché à 24 % n'y joue pas encore.
Une fois `TradeFee` branchée, relancer la mesure ; s'il reste sous 45 %, la première retouche est la part de Voltigeurs (`UniqueSharePercent`) ou le coût de l'Ouvrier (-20 %).

Équilibrage d'ensemble à dix nations (12/12/2026) : Ouvriers -20 % au lieu de -15 %.
Avant : 42 % au total (601 sur 1 438), entre 40 et 44 % à chaque niveau.
Après : 44 % au total (636 sur 1 437) ; Très facile 44 %, Facile 45 %, Normale 41 %, Difficile 47 %.
L'écart, 2,5 points, est à 1,4 écart type de différence : la direction est plausible, l'amplitude reste dans le bruit ; le levier sert à sortir le Nigeria du plancher de 42 %.
Mesure : `--nation-table --games 20` à `--seed 1` et `--seed 2`, chaque paire sur ses propres graines, 1 440 parties par nation (écart type 1,3 point au total, 2,6 par niveau) ; rapport `rapport-equilibrage-nations.md` du dossier de session.
À surveiller : avec les États-Unis, la nation la plus faible ; prochaine retouche, la part de Voltigeurs (`UniqueSharePercent`).


### Départ à un âge avancé (12/12/2026)

Mesure : `--nation-table --start-age N --games 8 --seed 1`, quatre niveaux, 288 parties par nation et par âge (écart type ~3 points).
Avant sur `main` d41825a (âge 1 : la mesure finale de `rapport-equilibrage-nations.md`), après sur `main` bd539d4 (murs et portes) avec le levier ; le détail est dans `rapport-depart-age.md` du dossier de session.

Levier : signature (3 lancements) de +2 à +3 Crédits/s.

| Départ | Avant | Après |
| --- | --- | --- |
| Âge 2 | 30 % | 32 % |
| Âge 3 | 55 % | 61 % |
| Âge 1 (graines 1 et 2) | 44 % | 42,6 % |

Le Nigeria reste très bas à l'âge 2 (8 conquêtes et 83 Pétales sur 288 parties) et passe au-dessus de la bande à l'âge 3 : les Crédits ne sont pas ce qui lui manque à l'âge 2.
Suite à donner : chercher ce qui le retient dans la course au Pétale.
À l'âge 1, le Nigeria reste dans la bande mais à son bord (42,6 %), malgré le Crédit de plus : la mesure d'après inclut les murs de `main`, qui ont pu le toucher ; à surveiller.

### Équilibrage de l'âge 1 (13/12/2026)

Levier : Centrales thermiques +10 % de MW (`FossilOutput`), troisième bonus de nation, dans la borne du gabarit.
Diagnostic : en Très facile et Facile, aucune partie ne finit par conquête, c'est une course au Projet planétaire ; son dernier prérequis est d'atteindre 400 MW produits.
Le Nigeria, sans aucun bonus de production électrique, y arrivait dans 143 parties sur 180 en Très facile contre 162 pour son adversaire, et perdait 78 % des parties où l'adversaire tirait la stratégie Développement.
La Russie (thermique +15 % jusqu'au 13/12, +10 % depuis) et l'Arabie saoudite (thermique +15 %), en tête à ces niveaux, y arrivent le plus souvent.

| Niveau | Avant | Après |
| --- | --- | --- |
| Très facile | 37,2 % | 57,5 % |
| Facile | 44,4 % | 54,2 % |
| Normale | 43,3 % | 45,0 % |
| Difficile | 46,4 % | 52,2 % |
| Tous niveaux | 42,8 % (617 / 1 440, 5,4 σ) | 52,2 % (752 / 1 440, 1,7 σ) |
| Âge 2, Normale | 33 % | 35 % |
| Âge 3, Normale | 69 % | 70 % |

À l'itération 1, où il n'était accompagné que d'un essai sur la formation de l'Exosoldat chinois (retiré ensuite), le levier donne 51,1 % au total, soit +8,3 points, 4,5 écarts types de différence : c'est le levier le plus net de la série.
Aux départs des âges 2 et 3, le bonus thermique ne change aucune partie : les paires du Nigeria contre les six nations non touchées sont identiques à la partie près, et l'écart de la ligne âge 2 (33 puis 35 %) vient seulement de ses parties contre les États-Unis et la Chine.
Le Très facile passe un peu haut (57,5 %, 2,8 σ) : s'il dépasse 60 % à une prochaine mesure, ramener le bonus à +5 %.
Mesure : `--nation-table veryeasy,easy,normal,hard --games 20` à `--seed 1` et `--seed 2`, 1 440 parties par nation (écart type 1,3 point au total, 2,6 par niveau) ; âges 2 et 3 : `--nation-table normal --start-age N --games 20 --seed 1`, 180 parties par nation (écart type 3,7 points). Avant : pointe 77838bb de la branche ; après : les quatre leviers du 13/12 (Nigeria, Chine, Russie, États-Unis) ensemble. Détail et diagnostic : `rapport-equilibrage-age1.md` du dossier de session `_sessions/2026-12-12-equilibrage-age1/` du worktree.

### Équilibrage des âges 2 à 4 (14/12/2026)

Leviers retenus : signature (3 lancements) Centres de données +15 % de Calcul ; à l'âge 3, Segments d'essaim +10 % au lieu de Forges stellaires -15 %.
Âge 2 : la course au Pétale se joue au Calcul des Centres de données, où le Nigeria était court (31 %) ; +25 % le portait à 56 % au diagnostic, +15 % à 49 %.
Âge 3 : il gagnait le Grand Faisceau par les Segments d'essaim (19,5 contre 7 à la 13e minute en Normale), payés moins cher par le ciment du génie (bâtiments -10 %).
Sans effet au diagnostic : Forge retirée, Calcul -5 % à l'âge 3, Nuée de microdrones affaiblie (72 % en Normale et Difficile) ; Segments +10 % : 41 et 51 % sur deux graines.
La Forge retirée garde aussi la fiche à la hauteur commune : la ligne des Segments passe dans les inconvénients.

| Départ | Avant | Après | Après par niveau (TF / F / N / D) |
| --- | --- | --- | --- |
| Âge 2 | 31,3 % | 45,9 % | 58 / 54 / 35 / 36 |
| Âge 3 | 58,8 % | 54,4 % | 61 / 46 / 59 / 51 |
| Âge 4 | 50,7 % | 52,6 % | 53 / 51 / 53 / 52 |
| Âge 1 (`--games 20`) | 52,2 % | 52,6 % | 58 / 54 / 45 / 53 |

Mesure : `--nation-table veryeasy,easy,normal,hard --start-age N --games 8` à `--seed 1` et `--seed 2`, 576 parties par nation et par âge (écart type ~2 points au total, ~4 par niveau).
Avant : `main` 5fa1e41 ; après : les leviers du 14/12 sur les sept nations ensemble.
Âge 1 : avant, l'après de l'équilibrage de l'âge 1 ; après, mesuré sans les deux derniers leviers (Russie +15 au lieu de +10, Brésil), qui ne jouent pas avant la toute fin de l'âge 1.
Détail : `rapport-equilibrage-ages-2-4.md` du dossier de session `_sessions/2026-12-13-equilibrage-ages-2-4/` du worktree.

## Risques

- Démarrage trop fort en Très facile et Facile (Ouvriers -20 % et bâtiments -10 % du génie) : garde `NationBalanceTests` ; si elle échoue, ramener les Ouvriers à -15 % d'abord.
- Harcèlement contre les bots qui ne sonnent pas l'alerte des abris : surveiller la ligne Facile du tableau des nations.
- Le Marché à 24 % une fois `TradeFee` branchée : surveiller les Crédits et les achats au Marché ; les parties de NATION-CHECK ont été jouées sans cet effet.
- La Coursière demande 7 Matière exotique au lieu de 10 : elle reste battue par le Vaisseau-monde et le Bastion, mais une flotte plus nombreuse est à surveiller à `--bench-galaxy` et dans les parties de l'âge 4.
