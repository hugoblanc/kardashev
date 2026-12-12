# Brésil (`brazil`)

Réalisé le 12/12/2026 dans le cadre de `GABARIT.md` ; contenu dans `src/Sim/Content/GameContent.Nation.Brazil.cs`.
Conception d'origine : `_sessions/2026-12-07-rts-futuriste-mvp/civilisations/brazil.md`.
Le ton reste celui de la conception : l'humour vise les sommets internationaux, leurs déclarations non contraignantes et les communiqués officiels, jamais la personne qui inspire le génie ni les Brésiliens.

## Identité

Agro-puissance : des fermes qui nourrissent une infanterie nombreuse et mobile, cachée dans les forêts, et un choix entre la forêt debout et la forêt rasée.
Forces : Fermes +15 % et un fantassin payé surtout en nourriture ; une infanterie invisible à plus de 4 cases quand elle attend près des arbres ; des unités des âges 3 et 4 qui se réparent hors du feu.
Faiblesses : Centres d'affaires -10 %, donc moins de Crédits tardifs ; aucun avantage de recherche ni de construction ; le camouflage ne sert à rien sans arbres (Désert).
Il se joue autrement parce qu'il a un choix propre, visible sur la carte : garder la forêt autour de son Centre de gouvernement pour son génie, ou la raser avec le Front pionnier, qui ferme la porte au génie et donc au Projet planétaire.

## Bonus

| Source | Effet |
| --- | --- |
| Nation | Fermes +15 % ; Centrales thermiques : combustible -20 %, émissions -10 % ; Centres d'affaires -10 %. |
| Génie (Marina Silva, l'Écologue des forêts) | +1,5 Crédit/s, Cohésion +5, pertes agricoles dues au climat -50 %. Accueil 250 Crédits ; accéléré tant que 60 % des arbres présents au départ à 16 cases du Centre de gouvernement sont debout. |
| Signature (dès l'âge 2) | « Sommet de la forêt debout » : +2 Crédits/s, et émissions de tous les joueurs -5 % (la plus forte seulement, jamais cumulée). |
| Âge 3 | Biosphères embarquées : Anneaux d'habitat -20 %. |
| Technologie propre | Front pionnier (Centre de gouvernement, touche D, prédatrice, 150 Crédits, 30 s) : matériaux récoltés +20 %, Fermes +10 %, émissions +15 %, Cohésion -5 ; exclut le génie dans les deux sens. |

## Unités propres

| Âge | Bâtiment | Unité | Remplace | Chiffres | Contres |
| --- | --- | --- | --- | --- | --- |
| 1 | Base militaire | Combattant de selva (`jungle_fighter`) | le Fantassin | 60 Nourriture, 10 Crédits ; 66 PV ; 2,42 cases/s ; vue 9 ; armes du Fantassin ; 15 s ; camouflage : immobile à 2 cases d'un arbre, vu seulement à 4 cases, 3 s à découvert après un tir | Blindé, Tireur d'élite, Artillerie, Tourelle |
| 2 | Dock orbital | Chasseur équatorial (`equatorial_fighter`) | le Chasseur orbital | 40 Matériaux avancés, 60 Masse orbitale ; 81 PV ; 16 s ; le reste du Chasseur | Frégate laser, Plateforme de défense |
| 3 | Chantier stellaire | Nuée symbiotique (`symbiotic_swarm`) | la Nuée de drones | 30 Calcul, 30 Matériaux avancés, 40 Flux ; 100 PV ; 4,05 cases/s ; régénère 2 PV/s après 4 s sans dégât ; 22 s | Corvette |
| 4 | Chantier galactique | Vaisseau-forêt (`forest_ship`) | le Vaisseau-monde | 240 Flux, 64 Matière exotique ; 935 PV ; régénère 3 PV/s après 6 s sans dégât ; 52 s | Brise-coque, Lanceur relativiste |

Les quatre chiffres de la conception sont repris sans changement ; voir la section Équilibre pour les mesures.

Écarts à la conception :
- Le Front pionnier ne fait pas démissionner le génie (règle de départ absente) : repli de la conception, les deux s'excluent (`TechDef.ExcludesGenius`). Il est refusé tant que le génie est accueilli, et une fois recherché ou en file, le génie ne peut plus être accueilli.
- Le camouflage, la régénération, la condition de forêt et les émissions de tous sont réalisés comme règles génériques, sans repli.

## Règles génériques ajoutées par le Brésil

- `GeniusCondition.ForestStanding` : `AcceleratorCount` en pour cent des arbres debout dans `AcceleratorRadiusTiles` cases du Centre de gouvernement, rapportés au compte fait dès que le joueur a un Centre (`PlayerState.StartForest`, sauvé dans l'instantané, haché seulement s'il est compté). Sans arbre au départ, la condition n'est jamais remplie.
- `Stat.AllEmissions` : ajoutée aux émissions de chaque joueur encore en jeu, le porteur compris, la plus forte seulement.
- `TechDef.ExcludesGenius` : la technologie et le génie de la nation s'excluent ; les bots ne la recherchent qu'avec le profil prédateur, et jamais génie accueilli.

## Profil d'IA

`NationAi(Rush: 60, Harass: 140, Timing: 80, Boom: 120)` (poids 15, 35, 20, 30 multipliés par 4) : une infanterie mobile et camouflée sert le harcèlement, les fermes servent le développement ; peu de ruée, le Combattant de selva n'est pas plus fort qu'un Fantassin à coût égal.
Les comportements propres de la conception (escouades en embuscade aux lisières, ratio de fermes, retraite de flotte à 70 % de PV moyens) ne sont pas réalisés : le cadre joue seulement l'attente sous les arbres des unités camouflées et la retraite pour régénérer.

## Modèles et voix

- Les quatre unités se dessinent avec le modèle de leur famille, plus grand et au bouton doré (repli du cadre) ; modèles propres à faire selon les silhouettes de la conception (chapeau de brousse et feuillage ; anneau de réservoir largable ; graines ailées vert-bronze ; trois dômes de forêt).
- Voix : les voix françaises (repli du cadre), aucune génération ElevenLabs.
- Ton de l'annonceur : service de communication gouvernemental qui annonce chaque chantier comme un plan national historique. Exemples : Combattant de selva, « Compris. On passe par les arbres. » ; Front pionnier, « Le gouvernement annonce un plan de développement durable de la forêt. Il en restera. » ; signature, « Le Sommet de la forêt debout s'achève sur une déclaration ambitieuse. Elle n'engage personne. »

## Équilibre

Mesures dans le rapport `rapport-nation-brazil.md` du dossier de session ; la section est complétée après la mesure finale.

## Risques

- Ruée d'infanterie nourrie par les fermes : surveiller les paires dans `--nation-table` ; si le Brésil dépasse 60 %, ramener `FarmYield` à +10 % d'abord.
- Camouflage frustrant pour un humain : révélé dès qu'il tire, et seulement à l'arrêt ; l'éclaireur et la Tourelle le trouvent à 4 cases.
- Régénération aux âges 3 et 4 : rien ne régénère sous le feu ; les triangles de `SolarFleetTests` et `GalaxyFleetTests` gardent le contre.
- Front pionnier : il ferme le Projet planétaire au Brésil ; à surveiller dans les parties de bots prédateurs.
