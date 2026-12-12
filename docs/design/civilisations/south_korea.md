# Corée du Sud (`south_korea`)

Réalisée le 12/12/2026 dans le cadre de `GABARIT.md` ; contenu dans `src/Sim/Content/GameContent.Nation.SouthKorea.cs`.
Conception d'origine : `_sessions/2026-12-07-rts-futuriste-mvp/civilisations/south_korea.md`.
Le ton reste celui de la conception : l'humour vise l'ego d'un magnat, le langage des conglomérats et la grâce accordée aux puissants ; aucune référence à la frontière nord ni à la péninsule, ni dans les textes ni dans les silhouettes.

## Identité

Chantiers à la chaîne : des usines moins chères, une armée qui sort plus vite, une flotte de série.
Forces : production militaire +10 %, donc des vagues renouvelées plus vite ; l'Obusier automoteur, qui assiège une base défendue puis se replace ; à l'âge 2, des Frégates de série un quart plus rapides à construire et des Datacités +15 % de Calcul.
Faiblesses : Fermes -10 %, la Nourriture manque pour l'infanterie ; des unités propres un peu plus fragiles ou plus chères à l'unité ; un génie qui coûte de la Cohésion.
Elle se joue différemment parce qu'elle ne touche ni à la recherche ni aux lancements (États-Unis) ni à la vitesse de construction (Chine) : son moment fort est la deuxième et la troisième vague, quand ses deux Complexes industriels tournent.

## Bonus

| Source | Effet |
| --- | --- |
| Nation | Croissance comprimée : unités militaires formées 10 % plus vite (`MilitaryProductionSpeed` +10) ; Datacités +15 % de Calcul (`BuildingOutput` +15) ; Fermes -10 % (`FarmYield` -10). |
| Génie (Chung Ju-yung, le Roi des chantiers) | « Vous avez essayé ? » : toutes les unités du Complexe industriel -15 %, versions comprises ; Complexes industriels -25 % ; défaut, ego : Cohésion -5. Accueil 275 Crédits ; accéléré par deux Complexes industriels achevés (`GeniusCondition.Buildings`). |
| Signature (âge 2) | « Carnet de commandes » : +2,5 Crédits/s dès l'orbite ouverte. |
| Âge 3 | Chantiers navals stellaires : Chantier stellaire -20 %. |
| Technologie propre | Grâce pour l'économie (Centre de gouvernement, touche D, prédatrice, 200 Crédits, 30 s) : Centres d'affaires +20 %, Cohésion -6. |

## Unités propres

Toutes remplacent leur unité commune et gardent son armure et ses bonus.

| Âge | Bâtiment | Unité | Chiffres | Contres |
| --- | --- | --- | --- | --- |
| 1 | Base militaire | Fantassin connecté (`connected_infantry`), remplace le Fantassin | 60 Nourriture, 25 Crédits ; 54 PV ; dégâts 6 par seconde, portée 5, vue 10 ; 2,2 cases/s ; +100 % contre les drones, -40 % contre les véhicules, -50 % contre les bâtiments ; 17 s | Blindé, Tireur d'élite, Artillerie |
| 1 | Complexe industriel | Obusier automoteur (`sp_howitzer`), remplace l'Artillerie | 170 Matériaux, 90 Crédits ; 120 PV ; obus de 27 toutes les 3,5 s, portée 10, minimum 3, zone d'une case (25 % au bord) ; 1,7 case/s ; +300 % contre les bâtiments ; 1 MW d'entretien ; 33 s | Drone, Éclaireur, Blindé au contact |
| 2 | Dock orbital | Frégate de série (`series_frigate`), remplace la Frégate laser | 72 Matériaux avancés, 144 Masse orbitale ; 290 PV ; dégâts 20, portée 6 ; +50 % contre les Chasseurs ; 23 s | Torpilleur cinétique, Plateforme de défense |
| 3 | Chantier stellaire | Nuée synchronisée (`synced_swarm`), remplace la Nuée de drones | 60 Calcul, 15 Matériaux avancés, 30 Flux ; 115 PV ; 4,95 cases/s ; dégâts 10, portée 3 ; +150 % contre les vaisseaux de ligne, -50 % contre les Chasseurs ; 22 s | Corvette à laser, Lance-faisceau |
| 4 | Chantier galactique | Vaisseau-chantier (`yard_ship`), remplace le Vaisseau-monde | 220 Flux, 88 Matière exotique ; 850 PV ; dégâts 18, portée 6 ; +200 % contre les Sentinelles ; répare de 6 PV/s le vaisseau allié le plus abîmé à 5 cases, en tirant ; 50 s | Brise-coque, Lanceur relativiste |

La réparation du Vaisseau-chantier est la règle générique `RepairPerSecond`, `RepairRange`, `HealArmor` (`Simulation.Recovery.cs`) : jamais lui-même, jamais un bâtiment, deux réparateurs au plus par cible.
Les unités des âges 2 à 4 n'ont pas de banc par nation (section 11 du gabarit) ; elles sont dans les tests des triangles de leur carte : la Frégate de série bat les Chasseurs et perd contre les Torpilleurs (`OrbitFleetTests`) ; la Nuée synchronisée bat la Frégate à bouclier de glace de 1,67 fois son prix et la Corvette la bat de 1,67 fois (`SolarFleetTests`) ; le Brise-coque bat le Vaisseau-chantier de 1,90 à 2,05 fois son prix, et le Vaisseau-chantier bat la Sentinelle de 1,64 à 2,05 fois (`GalaxyFleetTests`).

Écarts à la conception :
- Le génie porte son vrai nom (décision d'Hugo du 12/12), avec « Choung Ju-young » derrière l'interrupteur `UseParodyNames`.
- La réduction du génie vise toutes les unités du Complexe industriel (Blindé, Drone, Artillerie, Éclaireur, Antiaérien), comme le dit la conception (« par unité du Complexe industriel ») ; le texte dit « unités » et non « véhicules », puisque le drone en fait partie.

## Profil d'IA

`NationAi(Rush: 88, Harass: 72, Timing: 148, Boom: 92)` (poids 22, 18, 37, 23 multipliés par 4) : une nation qui forme vite gagne en frappant fort à l'heure, avec deux Complexes industriels qui renouvellent l'armée ; le harcèlement profite peu de son débit.
Toutes ses unités propres remplacent : `UniqueSharePercent` est sans effet.
Les comportements propres de la conception (deuxième Complexe avant la 9e minute, part d'artillerie +5 points à vue d'une Tourelle, Obusiers qui reculent devant un Éclaireur, un Vaisseau-chantier pour quatre vaisseaux, Grâce pour l'économie sous condition de Cohésion) demandent des règles d'IA que le cadre n'a pas : non réalisés.
La Grâce pour l'économie est choisie par l'évaluation commune des technologies.

## Modèles et voix

- Les cinq unités se dessinent avec le modèle de leur famille, plus grand et au bouton doré (repli du cadre) ; modèles propres à faire selon les silhouettes de la conception (antenne fouet et tablette au poignet ; caisse chenillée basse au long tube horizontal ; trois modules alignés ; anneau de plaquettes vertes ; coque ouverte en cale sèche avec deux bras de grue).
- Voix : les voix françaises (repli du cadre), aucune génération ElevenLabs.
- Ton de l'annonceur : porte-parole de conglomérat en conférence de presse, poli et enthousiaste. Exemples : « Chung Ju-yung rejoint la direction. Il n'a pas encore d'usine, mais il a déjà le prêt. » ; « Notre base fait l'objet d'une restructuration non sollicitée. » ; Obusier : « Trois obus, et on déménage ! »

## Équilibre

Banc à coût égal (`--nation-bench south_korea`, valeur adverse battue par unité de valeur) :
- Fantassin connecté : 0,79 contre le Fantassin (famille), 1,81 contre le drone (cible) ; le Blindé le bat de 2,83 et le Tireur d'élite de 1,79.
- Obusier automoteur : 0,77 contre l'Artillerie (famille) ; le drone le bat de 14,2 (il ne peut pas le viser), l'Éclaireur de 5,2.

`tools/check-nation.sh south_korea` : voir le rapport de réalisation.

## Risques

- Débit en orbite (production +10 %, Frégate de série -25 % de temps) : contres communs Torpilleur et Plateforme ; à mesurer avec `--max-age 2 --series normal,hard`.
- Cumul véhicules (génie -15 %, Complexes -25 %) : si la nation dépasse 60 %, ramener la réduction du génie à -10 % avant de toucher aux unités.
- Faiblesse effacée par le marché : si les Fermes -10 % ne coûtent rien, passer à -15 %.
- Réparation qui fige l'âge 4 : bornée par la règle générique (deux réparateurs au plus par cible, jamais soi-même) ; contre commun Brise-coque.
