# Arabie saoudite (`saudi_arabia`)

Réalisée le 12/12/2026 dans le cadre de `GABARIT.md` ; contenu dans `src/Sim/Content/GameContent.Nation.SaudiArabia.cs`.
Conception d'origine : `_sessions/2026-12-07-rts-futuriste-mvp/civilisations/saudi_arabia.md`.
Ligne de ton : l'humour vise la rente pétrolière, le fonds souverain et les mégaprojets d'État (maquettes, rendus 3D, cabinets de conseil), jamais les gens ; rien de religieux nulle part (ni nom, ni bâtiment, ni réplique, ni symbole).

## Identité

Une économie de rente qui paie tout en Crédits, puis qui doit se diversifier avant que sa rente ne réchauffe la planète de tout le monde.
Forces : l'énergie thermique la moins chère du jeu (+15 % de MW, -20 % de combustible) ; une armée qui dépend moins de la nourriture (Garde des installations) et des Matériaux avancés (Frégate clé en main) ; un Marché à 20 % de commission dès le génie.
Faiblesses : Fermes -10 % ; une Garde plus chère en Crédits que le Fantassin ; sa voie naturelle chauffe le Climat partagé.
Elle se joue autrement parce qu'elle achète plutôt qu'elle ne produit, et parce qu'elle pose dans chaque partie la question « quand » : rester sur la rente, ou adopter le Plan de diversification, une bascule sans retour.

## Bonus

| Source | Effet |
| --- | --- |
| Nation | Centrales thermiques +15 % de MW et -20 % de combustible ; Fermes -10 %. |
| Génie (Yasir Al-Rumayyan, le Gérant du Fonds souverain) | Commission du Marché 20 % au lieu de 30 % (`TradeFee -10`), dividendes d'Aranko +1,5 Crédit/s ; défaut, rendus 3D : Cohésion -5. Accueil 300 Crédits ; accéléré par trois Centrales thermiques achevées (`GeniusCondition.Buildings`, source `Fossil`, 3). |
| Signature (dès l'âge 2) | Le Fonds rachète les usines : +1 Crédit/s et Nanofabriques -20 % de Crédits consommés (`BuildingInput -20`), environ +0,8 Crédit/s par Nanofabrique à plein régime. |
| Âge 3 | La rente change de puits : Stations d'écopage -20 %. |
| Technologie propre | Plan de diversification (Centre de gouvernement, touche D, vertueuse, 150 Matériaux et 300 Crédits, 60 s, dès le palier Canicules +1,5 °C) : annule les deux bonus thermiques, Parcs solaires -20 % de coût et +15 % de MW, Centres d'affaires +10 %, Cohésion +5. Sans retour. |

## Unités propres

| Âge | Bâtiment | Unité | Remplace ou ajoute | Chiffres | Contres |
| --- | --- | --- | --- | --- | --- |
| 1 | Base militaire | Garde des installations (`facility_guard`) | Remplace le Fantassin | 40 Nourriture, 30 Crédits ; 66 PV ; reste comme le Fantassin (6 dégâts, portée 4, +100 % contre les drones) ; 13 s | Blindé, Tireur d'élite, Artillerie |
| 2 | Dock orbital | Frégate clé en main (`turnkey_frigate`) | Remplace la Frégate laser (repli) | 40 Matériaux avancés, 120 Masse orbitale, 240 Crédits ; 288 PV ; reste comme la Frégate laser ; 24 s | Torpilleur cinétique, Plateforme de défense |
| 3 | Chantier stellaire | Escorteur d'hélium (`helium_escort`) | En plus de la Frégate à bouclier de glace | 90 Matériaux avancés, 130 Hélium-3, sans Flux ; 300 PV ; 3,6 cases/s ; vision 12 ; reste comme la Frégate à bouclier de glace ; 30 s | Nuée de drones, Lance-faisceau |
| 4 | Chantier galactique | Vaisseau-ligne (`line_ship`) | Remplace le Vaisseau-monde (repli) | 240 Flux, 96 Matière exotique ; 1 105 PV ; 18 dégâts ; 1,6 case/s ; 61 s | Brise-coque |

Au prix de la Nanofabrique (2 Crédits pour 1 Matériau avancé) et du Pas de tir (2 Matériaux avancés pour 1 Masse orbitale), la Frégate clé en main et la Frégate laser valent toutes deux 800 Crédits : même prix, autre monnaie.

Écarts à la conception :
- La Garde coûte 40 Nourriture et 30 Crédits (13 s, 66 PV) au lieu de 30 et 55 (12 s, 72 PV) : à 55 Crédits, les bots Normale et Difficile ne gagnaient plus que 15 à 17 % de leurs parties (`saudi_arabia-nation-check-2.txt`), et une Garde identique au Fantassin remontait la nation à 40 % contre la Chine et la Russie. Les Crédits sont le goulet de ces niveaux, pas la nourriture.
- Le Plan de diversification n'ouvre qu'au palier Canicules (+1,5 °C, `RequiresClimateTier = 1`) : ouvert dès le départ, c'était la meilleure ouverture solaire du jeu pour qui ne bâtit aucune Centrale thermique (revue, constat 2).
- La Frégate clé en main et le Vaisseau-ligne devaient s'ajouter à leur vaisseau commun ; le cadre refuse un ajout en orbite et dans la galaxie (les bots y forment une flotte fixe, `GABARIT.md`, section 11). Ils remplacent donc la Frégate laser et le Vaisseau-monde, comme les vaisseaux de la Russie et de la France.
- Le comportement d'IA propre (Plan de diversification à un seuil de Climat, achat de nourriture plus tôt, Escorteurs postés aux Stations d'écopage, Tourelle de plus, plafond de 6 Escorteurs) n'existe pas dans le cadre : le Plan est choisi par l'évaluation commune des technologies, le Marché des bots lit déjà la commission propre.
- Les dons entre alliés restent sans commission : la « banque d'équipe » du document reste une question ouverte.

## Profil d'IA

`NationAi(Rush: 72, Harass: 80, Timing: 120, Boom: 128, UniqueSharePercent: 60)` (poids 18, 20, 30, 32 multipliés par 4) : lente avant la 6e minute et riche ensuite, elle tire vers le développement et la grosse frappe, et rushe peu.
`UniqueSharePercent` n'a d'effet que sur la Terre, où la Garde remplace déjà le Fantassin : il est sans effet pour cette nation.
Dans le système, le choix de flotte des bots (`FleetMath.BestAgainst`) garde la Frégate à bouclier de glace à égalité de bonus ; l'Escorteur n'est formé que sans flotte ennemie en vue ou sans Flux.
Les bots comptent un Crédit pour un tiers de point dans la valeur d'une flotte (`FleetMath.ShipValue`) : la Frégate clé en main vaut pour eux ce que vaut la Frégate laser.

## Modèles et voix

- Les quatre unités se dessinent avec le modèle de leur famille, plus grand et au bouton doré (repli du cadre) ; modèles propres à faire selon les silhouettes de la conception (casque rond et grande antenne radio ; ruban en croix comme un paquet livré ; réservoir sphérique en proue ; barre très longue à deux façades miroir).
- Voix : les voix françaises (repli du cadre), aucune génération ElevenLabs.
- Ton de l'annonceur : présentateur de salon d'investisseurs, superlatifs permanents, livraisons toujours « prochainement ». Exemples : « Le Fonds souverain entre au capital. Le capital de quoi ? De tout. » ; « Plan de diversification adopté. Le cabinet de conseil vous remercie de votre confiance. » ; Frégate clé en main : « Livrée montée. La notice est encore sous plastique. »

## Équilibre

Banc à coût égal de la Garde (`--nation-bench saudi_arabia`) : contre le Fantassin 1,05 (famille, borne 0,67 à 1,5), le Fantassin 0,91 contre elle ; contre le drone 2,44 (sa cible) ; le Blindé la bat de 2,04, le Tireur d'élite de 1,55.
Triangles : la Frégate clé en main bat les Chasseurs et perd contre les Torpilleurs (`OrbitFleetTests`, un Crédit compté 0,3) ; l'Escorteur bat la Corvette et perd contre la Nuée de drones (`SolarFleetTests`) ; le Brise-coque bat le Vaisseau-ligne et le Vaisseau-ligne bat la Sentinelle dans les bornes de 1,5 à 2 fois le prix (`GalaxyFleetTests`).

`tools/check-nation.sh saudi_arabia` (12/12/2026, après la fusion de l'Inde, 20 parties par paire et par niveau) : `NATION-CHECK saudi_arabia : OK`, 230 parties gagnées sur 480 (48 %, 0,9 écart type).

| Niveau | États-Unis | Chine | Nigeria | Russie | France | Inde | Total |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Très facile | 9 / 20 | 15 / 20 | 12 / 20 | 10 / 20 | 10 / 20 | 12 / 20 | 68 / 120 |
| Facile | 10 / 20 | 12 / 20 | 11 / 20 | 7 / 20 | 9 / 20 | 6 / 20 | 55 / 120 |
| Normale | 10 / 20 | 10 / 20 | 8 / 20 | 5 / 20 | 2 / 20 | 8 / 20 | 43 / 120 |
| Difficile | 10 / 20 | 9 / 20 | 14 / 20 | 10 / 20 | 9 / 20 | 12 / 20 | 64 / 120 |

À surveiller : la Normale (35 %, surtout contre la France et la Russie) ; si une nouvelle mesure la met sous 40 % au total, la première retouche est la Garde (35 Nourriture, 30 Crédits).


### Départ à un âge avancé (12/12/2026)

Mesure : `--nation-table --start-age N --games 8 --seed 1`, quatre niveaux, 288 parties par nation et par âge (écart type ~3 points).
Avant sur `main` d41825a (âge 1 : la mesure finale de `rapport-equilibrage-nations.md`), après sur `main` bd539d4 (murs et portes) avec le levier ; le détail est dans `rapport-depart-age.md` du dossier de session.

Levier : la signature de l'âge 2 gagne +1 Crédit/s (le rabais des Nanofabriques ne joue qu'avec des Nanofabriques, que le départ de l'âge 2 n'a pas encore).

| Départ | Avant | Après |
| --- | --- | --- |
| Âge 2 | 36 % | 42 % |
| Âge 3 | 41 % | 39 % |
| Âge 1 (graines 1 et 2) | 51 % | AGE1_SAUDI |

L'âge 2 est rentré à la limite basse de la bande ; l'âge 3 reste bas, son bonus d'âge 3 (Stations d'écopage -20 %) pesant peu dans la course au Grand Faisceau.

## Risques

- Crédits qui s'emballent (combustible -20 %, +1,5 Crédit/s, Marché à 20 %) : si la nation dépasse 60 %, `TradeFee -5` au lieu de -10 d'abord.
- Ruée subie avant la 6e minute : si elle tombe sous 40 % en Très facile, Garde à 40 Nourriture et 45 Crédits.
- Climat : un bot saoudien qui ne bascule jamais pousse les paliers plus tôt ; mesurer le palier +2,0 °C avec et sans elle (`--disasters`).
- Frégate clé en main trop tôt (elle demande moitié moins de Matériaux avancés) : surveiller la date de la première frappe sur un Dock en `--scenario orbite`.
- Escorteurs qui vident l'Hélium-3 du Remorqueur : mesurer l'arrivée en galaxie (`--arrivals`).
