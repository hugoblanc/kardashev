# France (`france`)

Réalisée le 12/12/2026 dans le cadre de `GABARIT.md`, d'après le document de conception `_sessions/2026-12-07-rts-futuriste-mvp/civilisations/france.md` ; contenu dans `src/Sim/Content/GameContent.Nation.France.cs`.

## Identité

L'État stratège : une électricité nucléaire dense et propre, une Cohésion qui tient la maison, une défense dure près du Centre de gouvernement.
Forces : la Centrale nucléaire donne 80 MW propres (70, +15 %) sans émission, donc la voie Transition du Projet planétaire, la moins chère ; la Cohésion +5 la met plus tôt au-dessus de 70 (production, recherche et collecte +10 %, bonus de défense à domicile).
Faiblesses : collecte -5 % et recherche -10 % une fois le génie accueilli ; sa centrale est chère (300 Matériaux, 150 Crédits) et concentre 80 MW dans un seul bâtiment de 1 000 PV, une cible de raid.
Elle se joue différemment des États-Unis (course à la recherche et aux lancements) et de la Chine (beaucoup de Parcs solaires vite bâtis) : peu de centrales, chères et denses, et un milieu de partie fort derrière ses Chasseurs alpins.

## Bonus

| Source | Effet |
| --- | --- |
| Nation | Parc nucléaire : centrales nucléaires, à fusion et Étoiles captives +15 % de MW (`FusionOutput`). Modèle social : Cohésion +5. Code du travail : collecte -5 %. |
| Génie (Bernard Bigot, le Grand Commis de l'atome) | Centrales nucléaires et à fusion -25 %, export d'électricité +1,5 Crédit/s ; Comités de pilotage : recherche -10 %. Accueil 275 Crédits, accéléré par un Centre spatial. |
| Signature (3 lancements) | Projet planétaire -20 %. |
| Âge 3 | Stations d'écopage -20 %. |

Le génie a quatre modificateurs pour trois effets : la remise de -25 % vise deux bâtiments (la Centrale nucléaire et la Centrale à fusion), ce qui fait deux lignes.

## Bâtiment propre : Centrale nucléaire (`nuclear_plant`)

300 Matériaux et 150 Crédits, 1 000 PV, taille 3, chantier 50 s, Complexe industriel requis ; 70 MW de source `Fusion` (comptés propres pour la voie Transition), 0,3 Crédit/s de combustible, aucune émission.
Sur la deuxième page de construction de l'ouvrier (touche S), à côté de la Tourelle : la première page est pleine.
Les bots la construisent comme toute centrale : le planificateur d'énergie lit toutes les centrales du contenu que le joueur peut bâtir.
Modèle : celui de la Centrale à fusion en attendant le sien.

## Unités propres

| Âge | Bâtiment | Unité | Remplace ou ajoute | Chiffres | Contres |
| --- | --- | --- | --- | --- | --- |
| 1 | Base militaire | Chasseur alpin (`alpine_chasseur`) | En plus du Fantassin | 55 Nourriture, 30 Crédits ; 55 PV ; dégâts 9, portée 6, un tir toutes les 1,5 s ; vue 10 ; vitesse 2,4 ; +125 % contre l'artillerie, -40 % véhicules, -50 % bâtiments, rien contre les drones ; 18 s | Blindé, Tireur d'élite |
| 2 | Dock orbital | Aviso orbital (`aviso`) | À la place de la Frégate laser | 70 Matériaux avancés, 140 Masse orbitale ; 270 PV ; dégâts 17, portée 7 ; vue 13 ; vitesse 4 ; +100 % contre les Chasseurs ; 26 s | Torpilleur cinétique |
| 3 | Chantier stellaire | Frégate à tokamak (`tokamak_frigate`) | À la place de la Frégate à bouclier de glace | 90 Matériaux avancés, 110 Hélium-3, 20 Flux ; 320 PV ; dégâts 17, portée 5 ; vitesse 2,7 ; +110 % contre les Corvettes ; 32 s | Nuée de drones |
| 4 | Chantier galactique | Forteresse étoilée (`star_fortress`) | À la place du Vaisseau-monde | 220 Flux, 80 Matière exotique ; 950 PV ; dégâts 37 toutes les 2 s, portée 8 ; vitesse 1,6 ; +200 % contre les Sentinelles ; 50 s | Brise-coque |

Banc à coût égal du Chasseur alpin (`--nation-bench france`) : contre le Fantassin 0,86 (famille), contre l'artillerie 1,89 (sa cible) ; le Blindé (2,13) et le Tireur d'élite (1,61) le battent.
Le document de conception lui donnait aussi +50 % contre l'infanterie : le banc aurait alors fait du Tireur d'élite une cible à battre, alors que le document veut qu'il le batte ; le bonus est retiré, et celui contre l'artillerie monté de +50 à +125 % (à +100 %, 1,00 contre l'artillerie, refusé de justesse).

Les vaisseaux sont des remplacements, pas des ajouts : hors du système, les bots forment une flotte fixe, et le cadre refuse un ajout en orbite ou dans la galaxie (`CheckNations`).
Chacun garde donc la place de sa famille dans le triangle, vérifiée par les tests de flotte (`OrbitFleetTests`, `SolarFleetTests`, `GalaxyFleetTests`) :
- Aviso : il bat le Chasseur et perd contre le Torpilleur à coût égal.
- Frégate à tokamak : la Nuée la bat 1,52 fois son prix (1,62 pour la Frégate commune), elle bat la Corvette 1,59 fois (1,67).
- Forteresse étoilée : le Brise-coque la bat 1,50 à 1,60 fois son prix (1,68 à 1,80 pour le Vaisseau-monde), elle bat la Sentinelle 1,68 à 2,10 fois (1,80 à 2,25).
La Forteresse du document contrait les Brise-coques (+200 %) et perdait contre les Sentinelles (-50 %) ; à la place du Vaisseau-monde, la France n'aurait plus rien contre les Sentinelles : elle garde le bonus du Vaisseau-monde, et sa portée de 8 la laisse tirer la première sur les Brise-coques.

## Profil d'IA

Poids du document 15/15/35/35 (Ruée, Harcèlement, Frappe, Développement), convertis par 4 : `NationAi(Rush: 60, Harass: 60, Timing: 140, Boom: 140, UniqueSharePercent: 50)`.
Forte à domicile et au milieu de partie, elle se développe derrière ses défenses et frappe une fois sa Cohésion haute ; la moitié de son infanterie en Chasseurs alpins.
Les comportements propres du document (décrets toujours vertueux, une Centrale nucléaire par tranche de 70 MW, escortes d'Avisos) ne passent pas par le profil : le cadre ne règle que les poids de stratégie et la part d'unités propres.

## Modèles et voix

- Modèles : à faire (`art/models/alpine_chasseur.py`, `aviso.py`, `tokamak_frigate.py`, `star_fortress.py`, `nuclear_plant.py`) ; en attendant, le modèle de la famille, 18 % plus grand pour les unités, et celui de la Centrale à fusion pour la centrale.
- Voix : les voix françaises, déjà celles du jeu.
- Ton de l'annonceur : communiqué officiel, solennel et administratif. « Le gouvernement a pris acte de la perte de la centrale. Une commission sera nommée. » ; « Le Grand Commis de l'atome rejoint le gouvernement. Le calendrier est maintenu, sous réserve. » ; Chasseur alpin : « On tient la crête. Personne ne passe. »

## Équilibre

`tools/check-nation.sh france` (12/12/2026) : banc OK, parties 89 sur 160 (56 %) contre les États-Unis et la Chine, OK.

| Niveau | France | Taux |
| --- | --- | --- |
| Très facile | 23 / 40 | 57 % |
| Facile | 16 / 40 | 40 % |
| Normale | 26 / 40 | 65 % |
| Difficile | 24 / 40 | 60 % |

Avec un chantier de 60 s (le document), la France tombait à 25 % en Facile (3,2 écarts types) ; à 45 s elle y montait à 65 % : la durée du chantier pèse beaucoup dans le choix de centrale des bots pendant la course au Projet (`RaceSiteMinute`). 50 s est le réglage retenu.

## Risques

- Elle est plus forte en Normale et en Difficile qu'aux niveaux faciles : si une mesure la met au-dessus de 60 % au total, réduire `UniqueSharePercent` ou rallonger le chantier de la centrale.
- Une Centrale nucléaire rasée lui enlève 80 MW d'un coup : les raids d'Éclaireurs sont son contre naturel.
- Le cumul Parc nucléaire et Étoile captive (+15 % de 400 MW à l'âge 2) : à surveiller dans `--series` à l'âge 2.
