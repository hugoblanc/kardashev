# Inde (`india`)

Réalisée le 12/12/2026 dans le cadre de `GABARIT.md` ; contenu dans `src/Sim/Content/GameContent.Nation.India.cs`.
Conception d'origine : `_sessions/2026-12-07-rts-futuriste-mvp/civilisations/india.md`.
Le ton reste celui de la conception : la satire vise le conglomérat et son patron, jamais les gens ; l'uniforme réglementaire distingue la Recrue, aucun signe culturel ou religieux.

## Identité

Le nombre et la durée : une économie qui grossit vite, une armée nombreuse et bon marché, des flottes qu'on répare au lieu de les remplacer.
Forces : les ouvriers les moins chers du jeu (-20 %) ; une infanterie qui aligne plus de corps à coût égal ; plus de Calcul à l'âge 2 ; le seul réparateur des cartes spatiales à l'âge 3 ; une ligne légère de la galaxie qui demande deux fois moins de Matière exotique.
Faiblesses : gourmande en population (la même somme investie prend environ 1,5 fois plus de places) et en logements, que son génie rend un peu plus chers ; une Recrue meurt d'un seul obus de Blindé ou d'un tir de Tireur d'élite ; ses unités de série ont moins de PV.
Elle se joue différemment des États-Unis (peu de soldats chers, la recherche) et de la Chine (les chantiers, l'électricité) : son moment fort est une vague d'ouvriers puis de recrues, et la question constante est « une Recrue de plus ou un Quartier résidentiel de plus ».

## Bonus

| Source | Effet |
| --- | --- |
| Nation | Formation de masse : Ouvriers -20 % (50 Nourriture devient 40) ; parcs informatiques : Centres de données +15 % de Calcul. |
| Génie (Mukesh Ambani, le Baron du forfait illimité) | Données à prix cassé : Cohésion +5, +1 Crédit/s ; défaut, tout passe par le groupe : Quartiers résidentiels +10 %. Accueil 250 Crédits ; accéléré par 20 ouvriers vivants (`GeniusCondition.Workers`). |
| Signature (30 ouvriers atteints une fois, `SignatureWorkers`) | « Cent millions d'abonnés » : +1,5 Crédit/s, mais le monopole inquiète : Cohésion -5 (depuis le 14/12). |
| Âge 3 | Le groupe loge ses abonnés en orbite : Anneaux d'habitat -25 %. |

## Unités propres

| Âge | Bâtiment | Unité | Remplace ou ajoute | Chiffres | Contres |
| --- | --- | --- | --- | --- | --- |
| 1 | Base militaire | Recrue territoriale (`territorial`) | Remplace le Fantassin | 35 Nourriture, 10 Crédits ; 35 PV ; 2,2 cases/s ; 4 dégâts toutes les 0,9 s, portée 4 ; +100 % contre les drones, -40 % contre les véhicules, -50 % contre les bâtiments ; 11 s ; 1 de population | Blindé, Tireur d'élite, Artillerie, Tourelle |
| 2 | Dock orbital | Torpilleur à guidage logiciel (`software_torpedo`) | Remplace le Torpilleur cinétique | 50 Calcul, 45 Matériaux avancés, 90 Masse orbitale ; 170 PV ; dégâts 45, portée 9 ; +75 % contre les Frégates et les bâtiments, -50 % contre les Chasseurs ; 28 s | Chasseur orbital, Plateforme de défense |
| 3 | Chantier stellaire | Vaisseau-atelier (`repair_tender`) | S'ajoute | 20 Calcul, 60 Matériaux avancés, 90 Flux ; 150 PV, coque légère (armure Chasseur, celle de sa famille) ; 4 cases/s ; sans arme ; répare de 8 PV par seconde le gros vaisseau allié le plus abîmé à 4 cases (Frégate, Remorqueur, Nuée) ; 25 s | Frégate à bouclier de glace, Corvette, le tir concentré |
| 4 | Chantier galactique | Sentinelle de série (`series_sentinel`) | Remplace la Sentinelle | 60 Flux, 5 Matière exotique ; 100 PV ; 6 cases/s ; 8 dégâts, portée 4 ; mêmes bonus que la Sentinelle ; 13 s ; 1 de population | Vaisseau-monde, Bastion |

Banc à coût égal de la Recrue (`--nation-bench india`) : contre le Fantassin 0,99 (famille, borne 0,67 à 1,5) ; le Blindé la bat de 2,06, le Tireur d'élite de 1,74 ; le drone 2,63 (sa cible).
Les unités des âges 2 à 4 n'ont pas de banc par nation (section 11 du gabarit) ; elles sont ajoutées aux tests des triangles de leur carte :
- le Torpilleur à guidage logiciel bat les Frégates laser et perd contre les Chasseurs orbitaux à coût égal (`OrbitFleetTests`) ;
- la Sentinelle de série bat les Brise-coque de 1,75 à 1,83 fois son prix (la Sentinelle 1,85 à 1,98), et le Vaisseau-monde la bat de 1,76 à 2,21 fois (la Sentinelle 1,80 à 2,25) (`GalaxyFleetTests`) ;
- le Vaisseau-atelier, sans arme, se mesure en ligne : douze Frégates à bouclier de glace et deux ateliers (2 860) battent douze Frégates des deux côtés, et tiennent contre treize (2 730), soit environ leur prix dans un seul combat ; il vaut davantage d'un combat à l'autre, puisqu'il remet la flotte à neuf entre deux (`NationIndiaTests`).

Écarts à la conception :
- Le Vaisseau-atelier a la famille de la Corvette (`BaseUnit`), parce que le cadre demande une unité commune de combat sur la même carte ; il ne prend pas les rôles de la Corvette chez les bots, qui le traitent comme un réparateur (ci-dessous).
- Armure Chasseur au lieu de civile : le cadre veut qu'une version porte l'armure de sa famille (test `Unique_units_come_after_every_common_unit_and_each_belongs_to_a_family`).
  Ce sont donc les Frégates à bouclier de glace (+110 % contre les Chasseurs) qui le brûlent, et les Voiles photoniques (-50 % contre les Chasseurs) ne le chassent plus.
- Il répare les coques lourdes (Vaisseau, Siège, Drone), pas les légères (Chasseur) : deux ateliers ne se gardent pas en vie l'un l'autre, et les Corvettes et les Voiles ne sont pas réparées.
- Le plafond de deux réparateurs par cible est la règle générique (`MaxRepairersPerTarget`).

Écarts de réglage, mesurés par `--nation-check india` (20 parties par paire et par niveau) :
- Avec les chiffres de la conception (ouvriers -15 %, logements +20 %, génie à 25 et 40 ouvriers), l'Inde gagnait 174 parties sur 399 (44 %, 2,6 écarts types), 40 % en Difficile.
- Une Recrue plus forte (5 dégâts par seconde au lieu de 4 toutes les 0,9 s) n'y changeait rien (42 %) : elle garde les chiffres de la conception.
- Ouvriers -20 % (borne haute du gabarit) et logements +10 % : 189 sur 400 (47 %).
- Génie à 20 ouvriers et signature à 30 : les bots plafonnent leurs ouvriers entre 24 (Très facile) et 40 (Extrême), donc 25 et 40 ne jouaient presque jamais ; 30 reste « vers 20 minutes » pour un joueur humain.
- Le texte de la Recrue ne promet plus « tuée d'un tir » : vrai sans amélioration, faux dès les Gilets pare-balles.

## Profil d'IA

`NationAi(Rush: 120, Harass: 80, Timing: 80, Boom: 120, UniqueSharePercent: 50)` (poids 30, 20, 20, 30 multipliés par 4) : la Recrue est à son meilleur avant que l'adversaire ait des Blindés et des Tireurs d'élite, et les ouvriers bon marché servent le développement ; une frappe tardive tombe sur ses contres.
La part d'unités propres est sans effet : trois unités sur quatre remplacent leur famille, et le Vaisseau-atelier a sa propre règle.
Règle d'IA générique ajoutée pour lui (`SolarModule.Roles.cs`) : dans le système, un bot forme un réparateur sans arme de son Chantier pour six vaisseaux de ligne, et le garde au milieu de sa ligne (ou à sa Forge sans ligne) ; près des blessés, la simulation l'y conduit seule.
Non réalisés, faute de règle dans le cadre : le planificateur de logement qui compte la population par ressource dépensée, une Centre de données de plus avant le Dock orbital, la Matière exotique gardée pour les Vaisseaux-mondes, le génie visé à 20 ouvriers.

## Modèles et voix

- Les quatre unités se dessinent avec le modèle de leur famille, plus grand et au bouton doré (repli du cadre) ; modèles propres à faire selon les silhouettes de la conception (calot et gros sac plat ; antenne parabolique `data_glow` ; soute ouverte et bras de grue ; losange plat à chiffre de série).
- Voix : les voix françaises (repli du cadre), aucune génération ElevenLabs.
- Ton de l'annonceur : communiqué de conglomérat ou de ministère, enthousiaste et un peu trop fier de ses chiffres ; jamais d'accent imité.
  Exemples : « Le Baron du forfait illimité rejoint le gouvernement : il offre les données à tout le monde, et vous louera le reste. » ; Recrue : « On est nombreux, on est prêts, on y va. » ; Vaisseau-atelier : « Pièce introuvable ? Je la fabrique, et ça tiendra. »

## Équilibre

Résultat final de `tools/check-nation.sh india` : voir le rapport de réalisation dans le dossier de session (`rapport-nation-india.md`) et la ligne ci-dessous.


### Départ à un âge avancé (12/12/2026)

Mesure : `--nation-table --start-age N --games 8 --seed 1`, quatre niveaux, 288 parties par nation et par âge (écart type ~3 points).
Avant sur `main` d41825a (âge 1 : la mesure finale de `rapport-equilibrage-nations.md`), après sur `main` bd539d4 (murs et portes) avec le levier ; le détail est dans `rapport-depart-age.md` du dossier de session.

Levier : signature « Cent millions d'abonnés » de +2,5 à +1,5 Crédit/s.

| Départ | Avant | Après |
| --- | --- | --- |
| Âge 2 | 72 % | 72 % |
| Âge 3 | 62 % | 52 % |
| Âge 1 (graines 1 et 2) | 47 % | 46,5 % |

L'âge 3 est rentré dans la bande ; l'âge 2 non : l'Inde y gagne presque toutes ses parties par le Pétale, et six variantes (sans le bonus de Datacité, sans la Cohésion, Recrue au prix du Fantassin, Torpilleur au prix commun, profil d'IA neutre, ouvriers au prix commun) la laissent entre 88 et 100 % en Très facile.
La cause n'est pas trouvée : suite à donner.

### Équilibrage des âges 2 à 4 (14/12/2026)

Levier retenu : signature (30 ouvriers) Cohésion -5 (« le monopole inquiète »).
Diagnostic : à l'âge 2, l'Inde gagnait 99 % de ses parties en Très facile et 89 % en Facile ; partie à 65 de Cohésion, elle prend les décrets vertueux, passe 70 (production et recherche +10 %) et peut se payer la récolte de données (Centres de données +35 %).
Essais : Centres de données -5 %, sans effet ; Cohésion du génie à 0, 58 % ; signature retirée, 57 % ; signature Cohésion -5, 52 %.

| Départ | Avant | Après | Après par niveau (TF / F / N / D) |
| --- | --- | --- | --- |
| Âge 2 | 70,0 % | 57,1 % | 65 / 66 / 53 / 45 |
| Âge 3 | 52,2 % | 51,1 % | 54 / 49 / 67 / 35 |
| Âge 4 | 43,4 % | 44,1 % | 49 / 45 / 44 / 38 |
| Âge 1 (`--games 20`) | 47,4 % | 47,9 % | 45 / 49 / 49 / 49 |

Mesure : `--nation-table veryeasy,easy,normal,hard --start-age N --games 8` à `--seed 1` et `--seed 2`, 576 parties par nation et par âge (écart type ~2 points au total, ~4 par niveau).
Avant : `main` 5fa1e41 ; après : les leviers du 14/12 sur les sept nations ensemble.
Âge 1 : avant, l'après de l'équilibrage de l'âge 1 ; après, mesuré sans les deux derniers leviers (Russie +15 au lieu de +10, Brésil), qui ne jouent pas avant la toute fin de l'âge 1.
Détail : `rapport-equilibrage-ages-2-4.md` du dossier de session `_sessions/2026-12-13-equilibrage-ages-2-4/` du worktree.

## Risques

- Sentinelle de série et Matière exotique : à prix « un point par ressource », elle est au niveau de la Sentinelle (tests des triangles) ; à Matière exotique égale, elle vaut environ deux fois plus (calcul, non mesuré en partie, aucune partie à l'âge 4 ne finit encore).
- Ruée de Recrues avant toute contre-mesure : surveiller la première attaque et le taux de victoire en Normale et Difficile ; contres communs Tourelle, Blindé, Tireur d'élite.
- Recrues en garnison : chaque abrité ajoute le même bonus de tir quel que soit son prix ; si la mesure le montre, une règle générique qui lit le bonus dans les dégâts de l'unité.
- Population au plafond de 500 : une armée de Recrues y vaut moins qu'une armée de Fantassins ; voulu en fin de partie.
- Réparation qui rend une flotte immortelle : un soin par atelier sur une seule cible, deux ateliers au plus par cible, une coque légère que les Frégates brûlent, et aucun atelier ne répare un autre atelier.
- Sentinelle de série : si l'Inde domine l'âge 4 par la masse, monter son coût en Flux plutôt qu'en Matière exotique.
- Calcul et Torpilleur : le Chasseur orbital et la Plateforme de défense restent les contres.
