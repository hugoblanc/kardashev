# Âge 1 - « Ère contemporaine » (Kardashev ~0.7, de nos jours à ~2050)

Document de game design pour le MVP : une carte (une région de la Terre), un joueur contre une IA, partie de 20 à 40 minutes.
Toutes les valeurs sont des points de départ à équilibrer en playtest, pas des valeurs finales.
Aucune recherche web n'a été faite : les sources citées en fin de document viennent de ma connaissance générale.

## 0. Principes directeurs

- Une minute de jeu vaut environ 10 mois : une partie de 30 minutes couvre 2025 à 2050.
- Le cœur reste un RTS classique : collecter, construire, produire, se battre.
- L'éthique ne passe pas par des écrans de morale mais par deux jauges qui modifient des chiffres : **Climat** (partagée par tous les joueurs de la carte) et **Cohésion** (propre à chaque pays).
- La voie prédatrice est toujours plus rapide à court terme, la voie vertueuse est plus solide à long terme : le croisement se situe vers la minute 15-20, donc une partie courte et agressive reste gagnable en étant une pourriture.
- Pour savoir où on en est sur l'échelle, la formule de Sagan donne K = (log10(P) - 6) / 10, avec P la puissance en watts : l'humanité actuelle est vers 0.73, le type I correspond à environ 10^16 W.
  En jeu, la puissance installée du joueur s'affiche comme un « indice Kardashev » qui monte de 0.70 à 1.00.

## 1. Ressources (4 ressources + 2 jauges)

| Ressource | Collecte | Sur la carte | Lien éthique |
| --- | --- | --- | --- |
| **Nourriture** | Ouvriers sur Fermes (champs à construire) ou pêche côtière | Plaines fertiles, côtes | Agriculture intensive : +30% de rendement, dégrade le sol (-1% par minute, plafonné à -40%). Agroécologie : rendement de base, bonus de Cohésion et de Climat. |
| **Matériaux** | Ouvriers sur Mines (métaux, terres rares) et Scieries | Gisements finis (2000 à 5000 unités), forêts | Exploiter une forêt primaire ou une zone protégée rapporte x2, mais coûte du Climat et de la Cohésion. |
| **Énergie** | Production continue des centrales, exprimée en MW | Charbon et gaz (gisements finis), solaire (partout, meilleur au sud), éolien (côtes, crêtes), hydro (fleuves) | C'est l'axe central : fossile bon marché et puissant mais émetteur, renouvelable plus cher à poser mais gratuit et inépuisable. |
| **Crédits** | Revenus passifs des Centres d'affaires et du commerce, taxe sur la population | Routes commerciales vers des villes neutres sur la carte | Taux d'imposition réglable : taxer haut rapporte plus et coûte de la Cohésion. |

L'Énergie fonctionne comme un plafond et non comme un stock : chaque bâtiment consomme des MW.
Si la consommation dépasse la production, tous les bâtiments tournent au ratio production / consommation (par exemple 80 MW pour 100 MW demandés donne 80% de vitesse).
Cela rend l'énergie lisible et sans micro-gestion.

### Les deux jauges

| Jauge | Plage | Ce qui la fait bouger | Effets |
| --- | --- | --- | --- |
| **Climat** (globale, °C au-dessus de l'ère préindustrielle) | départ +1.3 °C | Chaque MW fossile émet du CO2 ; forêts détruites ; capture de carbone et reboisement la font baisser | Paliers à +1.5, +2.0, +2.5, +3.0 °C, qui déclenchent des événements pour **tous** les joueurs (voir section 6). |
| **Cohésion** (nationale, 0 à 100) | départ 60 | Inégalités, impôts, pollution locale, guerre longue, choix sociaux | Au-dessus de 70 : +10% de vitesse de production. Sous 30 : grèves (bâtiments aléatoires à l'arrêt 20 s), sous 15 : émeutes qui bloquent la production d'unités. |

Le fait que le Climat soit partagé est le cœur subtil du message : polluer nuit aussi à l'adversaire, mais celui qui pollue profite seul du gain à court terme.

## 2. Bâtiments (11)

Ressources de départ : 300 Nourriture, 300 Matériaux, 200 Crédits, 20 MW fournis par le Centre de gouvernement, 5 Ouvriers.

| Bâtiment | Rôle | Coût indicatif | Énergie | Produit / effet |
| --- | --- | --- | --- | --- |
| **Centre de gouvernement** | QG, point de dépôt, perte = défaite | (départ) / 400 Mat + 300 Cr pour un second | +20 MW | Ouvriers, recherche des réformes sociales |
| **Quartier résidentiel** | Population | 80 Mat | -2 MW | +10 de population max (plafond : 500 par carte, décision 80) |
| **Ferme** | Nourriture | 60 Mat | -1 MW | Champ de 4 Ouvriers, mode intensif ou agroécologique (bascule en 30 s) |
| **Mine** | Point de dépôt Matériaux | 100 Mat | -3 MW | +15% de vitesse de collecte autour |
| **Centrale thermique** | Énergie fossile | 150 Mat | +40 MW | Consomme un gisement de charbon ou de gaz, émet beaucoup |
| **Parc solaire / éolien** | Énergie renouvelable | 120 Mat + 60 Cr | +15 MW (solaire) / +20 MW (éolien, côte) | Aucune émission, coût baisse de 30% avec la tech « Courbe d'apprentissage » |
| **Centre d'affaires** | Crédits | 200 Mat | -5 MW | +4 Crédits par seconde, plus avec le commerce |
| **Université** | Recherche et génies | 200 Mat + 100 Cr | -8 MW | Technologies, jauge d'émergence des génies |
| **Base militaire** | Infanterie | 150 Mat | -4 MW | Fantassins, Escouades antichar, Brouilleurs |
| **Complexe industriel** | Véhicules et drones | 250 Mat + 100 Cr | -15 MW | Blindés, Drones, Artillerie |
| **Centre spatial** | Passage à l'âge suivant | 500 Mat + 400 Cr | -20 MW | Lancements de satellites, projet de passage au type I |

Un bâtiment défensif est volontairement absent : l'infanterie retranchée près des bâtiments (+25% de défense) suffit pour le MVP.

## 3. Unités (8)

| Unité | Type | Coût | PV | Rôle | Fort contre | Faible contre |
| --- | --- | --- | --- | --- | --- | --- |
| **Ouvrier** | Civil | 50 Nou | 30 | Collecte, construit, répare | - | Tout |
| **Ingénieur** | Civil | 60 Nou + 40 Cr | 35 | Construit 2x plus vite, répare véhicules, double le rendement d'un parc renouvelable s'il y est affecté | - | Tout |
| **Fantassin** | Infanterie | 50 Nou + 20 Cr | 60 | Polyvalent, peu cher, capture les villes neutres | **Drones** (brouilleur portatif, +100% de dégâts) | Blindés |
| **Blindé** | Véhicule | 40 Nou + 80 Mat + 60 Cr, 3 MW | 250 | Ligne de front, écrase l'infanterie | **Fantassins** (+100%) | Drones |
| **Drone d'attaque** | Aérien | 20 Nou + 40 Mat + 50 Cr, 1 MW | 40 | Rapide, attaque par le haut | **Blindés** (+150%) | Fantassins |
| **Escouade antichar** | Infanterie spécialisée | 70 Nou + 50 Cr | 50 | Contre spécialisé des blindés, lent | Blindés (+120%) | Fantassins, drones |
| **Artillerie** | Siège | 50 Nou + 100 Mat + 80 Cr | 100 | Portée 12, dégâts x3 contre bâtiments | Bâtiments | Drones, tout au corps à corps |
| **Unité cyber** | Support | 40 Nou + 120 Cr | 30 | Invisible hors de portée de 5, coupe un bâtiment ennemi 20 s ou prend le contrôle d'un drone 15 s | Bâtiments, drones | Fantassins |

Les véhicules (Blindé, Drone, Artillerie, Éclaireur, Batterie antiaérienne) paient leur équipage en Nourriture, environ un tiers de leurs anciens Matériaux, au même total (décision 123 du 14 décembre 2026).
Les machines du programme d'IA n'ont pas d'équipage : Matériaux seulement.

### Le triangle principal

**Blindé bat Fantassin, Fantassin bat Drone, Drone bat Blindé.**
Le triangle colle au réel des conflits récents : le drone bon marché qui détruit un char, le fantassin équipé de brouilleurs ou de missiles portatifs qui abat le drone, le char qui domine l'infanterie à découvert.
L'Escouade antichar, l'Artillerie et l'Unité cyber sont des spécialistes autour de ce triangle, pas un second triangle.

### Unité-héros

Le génie apparaît sur la carte comme une unité unique (300 PV, pas d'attaque, aura de +15% sur son domaine dans un rayon de 8).
S'il meurt, il réapparaît au Centre de gouvernement après 90 s, et son bonus passif est suspendu pendant ce temps.
Cela crée des raids ciblés intéressants sans rendre la perte définitive.

## 4. Technologies (14)

Recherchées à l'Université (sauf mention), une seule à la fois par Université.
Les tags indiquent l'orientation éthique : [V] vertueuse, [P] prédatrice, [N] neutre.

| Technologie | Coût | Durée | Effet | Tag |
| --- | --- | --- | --- | --- |
| Courbe d'apprentissage solaire | 150 Mat + 150 Cr | 45 s | Parcs renouvelables -30% de coût, +20% de MW | [V] |
| Batteries de réseau | 200 Cr | 40 s | Supprime la pénalité de nuit du solaire (cycle jour/nuit de 4 min) | [V] |
| Fracturation hydraulique | 150 Cr | 30 s | Gisements fossiles +50% de quantité, -5 Cohésion, émissions +20% | [P] |
| Agroécologie | 100 Nou + 100 Cr | 40 s | Mode agroécologique : +15% de rendement au lieu de 0, sols régénérés | [V] |
| Engrais de synthèse avancés | 150 Cr | 30 s | Mode intensif : +45% au lieu de +30%, dégradation du sol doublée | [P] |
| Automatisation | 250 Mat + 200 Cr | 60 s | Ouvriers +25% de collecte, -5 Cohésion sauf si « Revenu universel » est actif | [N] |
| IA générale de recherche | 300 Cr | 60 s | Toutes les recherches -25% de durée, -8 MW supplémentaires par Université | [N] |
| Revenu universel | 400 Cr | 50 s | +20 Cohésion, -1 Crédit par seconde, annule le malus d'Automatisation | [V] |
| Surveillance de masse | 250 Cr | 40 s | Révèle les unités cyber ennemies, empêche les émeutes, -15 Cohésion | [P] |
| Doctrine drones | 200 Mat + 150 Cr | 45 s (Complexe industriel) | Drones +30% de vitesse et -20% de coût | [N] |
| Blindage réactif | 200 Mat + 100 Cr | 45 s (Complexe industriel) | Blindés -25% de dégâts subis des drones | [N] |
| Captage de carbone | 300 Mat + 200 Cr | 60 s | Débloque le Puits de carbone (amélioration de centrale) : la centrale émet 60% de moins, -10 MW | [V] |
| Lanceurs réutilisables | 300 Mat + 300 Cr | 60 s (Centre spatial) | Coût des lancements -40%, prérequis du passage au type I | [N] |
| Fusion compacte (expérimentale) | 500 Mat + 500 Cr | 90 s | Débloque une Centrale à fusion : +120 MW, zéro émission, 600 Mat | [N] |

La Fusion compacte est la porte de sortie du joueur prédateur : très chère, elle lui permet de se décarboner tard sans avoir joué vertueux.

## 5. Génies (8)

### Comment ils émergent

- Chaque pays a 2 génies possibles (MVP : 1 par pays jouable), et peut en faire émerger au plus 2 par partie.
- L'Université remplit une **jauge d'émergence** de 0 à 100 : +1 par 10 s par Université, plus une condition propre à chaque génie qui double la vitesse.
- À 100, le joueur paie le coût d'accueil et le génie apparaît.
- Une Cohésion inférieure à 30 bloque la jauge : les talents partent à l'étranger (fuite des cerveaux).
  Un pays prédateur peut compenser avec le choix « Prime aux talents » (section 6).

| Pays | Figure réelle d'inspiration | Nom en jeu | Condition qui accélère | Coût d'accueil | Effet en jeu |
| --- | --- | --- | --- | --- | --- |
| USA | Elon Musk (fusées réutilisables, satellites) | **Etton Musk** | Avoir un Centre spatial | 300 Cr | Débloque la **Méga-constellation** : 3 lancements (200 Mat + 200 Cr chacun) qui révèlent toute la carte et donnent +2 Cr/s, et comptent pour le passage au type I. Trait « Ego » : -5 Cohésion à l'arrivée. |
| Chine | Wang Chuanfu (BYD, batteries et véhicules électriques) | **Wang Chouanfou** | 3 Parcs renouvelables | 250 Cr | Batteries de réseau gratuites, véhicules -20% de consommation de MW, Parcs -15% de coût |
| France | Bernard Bigot et le projet ITER (fusion) | **Bernhard Bigaut** | Avoir recherché IA générale de recherche | 300 Cr | Fusion compacte -40% de coût et de durée |
| Inde | Vandana Shiva (agroécologie, semences paysannes) | **Vandana Seva** | Agroécologie recherchée | 200 Nou | Fermes en mode agroécologique +30%, +10 Cohésion |
| Brésil | Marina Silva (protection de l'Amazonie) | **Marina Selvah** | Aucune forêt détruite depuis 5 min | 200 Cr | Les forêts protégées absorbent du CO2 (-0.02 °C par minute) et donnent +1 Cr/s chacune (écotourisme, bioéconomie) |
| Royaume-Uni | Demis Hassabis (DeepMind, AlphaFold) | **Demys Hassabiz** | 2 Universités | 300 Cr | Une technologie au choix terminée immédiatement toutes les 5 min |
| Kenya | Wangari Maathai (Green Belt Movement, reboisement) | **Wangarie Maathay** | Cohésion ≥ 70 | 150 Nou | Les Ouvriers peuvent planter des forêts (30 s, 20 Nou), chaque forêt -0.01 °C par minute et regagne de la Cohésion |
| Japon | Shinya Yamanaka (cellules souches, médecine régénératrice) | **Shinia Yamanaga** | Population ≥ 80 | 250 Cr | Les unités blessées régénèrent 1 PV/s hors combat, +10% de population max |

Règle d'Hugo (2026-12-07) : le vrai nom légèrement déformé, deux ou trois lettres changées, reconnaissable par tous (table et raisons dans `rapport-noms-parodiques.md`).
Risque juridique et d'image à faire valider avant toute diffusion, surtout pour les personnes vivantes.

## 6. Choix éthiques de l'âge

### Décrets (bascules réversibles, au Centre de gouvernement, 60 s de délai entre deux changements)

| Décret | Option vertueuse | Option prédatrice |
| --- | --- | --- |
| **Fiscalité** | Impôt progressif : +2 Cr/s, +10 Cohésion | Paradis fiscal : +5 Cr/s, -15 Cohésion, Centres d'affaires +20% |
| **Droit du travail** | Semaine de 4 jours : Ouvriers -10% de collecte, +15 Cohésion | Dérégulation : Ouvriers +20% de collecte, -10 Cohésion, -1 Cohésion par minute |
| **Nature** | Zones protégées (30% des forêts gelées) : +0.5 °C de marge avant les paliers pour soi seul (résilience), +5 Cohésion | Extractivisme : forêts x2 de Matériaux, émissions +10% |
| **Migrations climatiques** | Accueil : +15 de population max à chaque palier climatique franchi, -5 Cohésion temporaire | Frontières fermées : +5 Cohésion, aucun gain |
| **Talents** | Recherche publique : Universités -20% de coût | Prime aux talents : la jauge de génie avance même sous 30 de Cohésion, -2 Cr/s |

### Paliers climatiques (globaux)

| Seuil | Événement pour tous | Atténuation |
| --- | --- | --- |
| +1.5 °C | Canicules : Fermes -10% | Agroécologie annule |
| +2.0 °C | Inondations côtières : 1 bâtiment côtier aléatoire détruit par joueur toutes les 3 min | Zones protégées, Kenya, Japon |
| +2.5 °C | Sécheresses : Fermes -25%, hydro -50% | Agroécologie divise par deux |
| +3.0 °C | Effondrement agricole et migrations : Fermes -40%, -20 Cohésion d'un coup | Accueil des migrants transforme une partie en population |

Chaque joueur voit dans un panneau « Responsabilité » quelle part du réchauffement vient de lui.
Un joueur dont la part dépasse 60% subit des **sanctions commerciales** des villes neutres : commerce -50%.

### Bonus de réputation

Le score « Réputation » est la moyenne de la Cohésion et de la part propre (100 moins sa part de réchauffement, en %).
Au-dessus de 70, les villes neutres se rallient d'elles-mêmes (une ville par 4 min, sans combat), ce qui donne Crédits et population.
C'est la récompense lente et subtile de la vertu : le prédateur doit les capturer par la force.

### Lecture en chiffres

- Prédateur pur à 10 min : environ +35% d'économie par rapport au vertueux (charbon, dérégulation, paradis fiscal).
- À 25 min : l'écart s'inverse, autour de -20% pour le prédateur (sols dégradés, grèves, sanctions, paliers climatiques).
- Le prédateur gagne donc en rushant ou en passant au type I via la Fusion avant que la facture n'arrive, comme dans la réalité.

## 7. Passage au type I (condition de fin de l'âge 1)

**Le Projet planétaire** se lance au Centre spatial, il dure 3 minutes et peut être détruit pendant sa construction.

| Prérequis | Valeur |
| --- | --- |
| Indice Kardashev | ≥ 0.80, soit 400 MW installés |
| Technologie | Lanceurs réutilisables |
| Génie | Au moins un génie ayant émergé |
| Lancements | 3 lancements de satellites (une Méga-constellation compte pour les 3) |

| Voie | Coût du projet | Condition |
| --- | --- | --- |
| **Transition** | 1500 Mat + 1500 Cr | ≥ 70% des MW renouvelables ou fusion |
| **Puissance** | 2500 Mat + 2500 Cr | Aucune condition |

Pendant les 3 minutes, l'adversaire est averti et peut tenter de détruire le Centre spatial : c'est le pic dramatique de la partie.
Dans le MVP, terminer le Projet planétaire est une **victoire** (« Victoire par transcendance »), au même titre que détruire le Centre de gouvernement ennemi.
Plus tard, il ouvre l'âge 2 : la carte passe à l'échelle du système solaire et l'état du Climat est conservé (une planète abîmée devient un malus permanent de l'âge suivant).

## 8. MVP strict vs plus tard

### MVP strict (le plus petit ensemble fun)

- **2 pays** : USA (Etton Musk) et Chine (Wang Chouanfou), pour un contraste net spatial contre batteries, et une IA qui joue l'autre.
- **4 ressources** et **les 2 jauges**, sans cycle jour/nuit ni hydro (solaire et éolien suffisent).
- **9 bâtiments** : Centre de gouvernement (qui fait aussi office d'Université dans le MVP), Quartier résidentiel, Ferme, Mine, Centrale thermique, Parc renouvelable (un seul type), Base militaire, Complexe industriel, Centre spatial.
- **5 unités** : Ouvrier, Fantassin, Blindé, Drone, Artillerie, donc le triangle plus le siège.
- **6 technologies** : Courbe d'apprentissage solaire, Fracturation, Agroécologie, Engrais avancés, Lanceurs réutilisables, Fusion compacte.
- **2 décrets** : Fiscalité et Droit du travail.
- **3 paliers climatiques** : +1.5, +2.0, +2.5 °C.
- **2 victoires** : destruction du Centre de gouvernement ou Projet planétaire.

### Plus tard

- Les 6 autres génies et pays, la règle de 2 génies par pays.
- Ingénieur, Escouade antichar, Unité cyber, Surveillance de masse.
- Commerce et villes neutres, Réputation et ralliement, sanctions commerciales.
- Décrets Nature, Migrations, Talents ; cycle jour/nuit et batteries.
- Diplomatie entre plusieurs IA (accords climatiques, à la façon d'une COP), multijoueur.

## 9. Sources et inspirations

- Kim Stanley Robinson, « Le Ministère du futur » : géo-ingénierie, monnaie carbone, canicule déclencheuse, action climatique institutionnelle.
- Kim Stanley Robinson, « Aurora » : limites de l'expansion, la Terre reste le seul foyer, d'où l'idée que le Climat conservé pèse sur l'âge suivant.
- Kim Stanley Robinson, trilogie « Mars » : la colonisation comme projet politique, préfiguration des âges 2 et 3.
- Liu Cixin, « Le Problème à trois corps » : rôle des scientifiques-clés dans une course technologique entre puissances.
- Becky Chambers, « Histoires de moine et de robot » : imaginaire solarpunk d'une société sobre et apaisée.
- Nikolaï Kardashev (1964) et la formule d'interpolation de Carl Sagan : l'indice affiché en jeu.
- Rapports du GIEC (AR6) : les paliers +1.5 °C et +2 °C et leurs impacts agricoles et côtiers.
- Agence internationale de l'énergie, scénario « Net Zero 2050 » : l'horizon 2050 et la place du solaire et de l'éolien.
- La « loi de Swanson » sur la baisse du coût du solaire : la technologie Courbe d'apprentissage.
- Kate Raworth, « La Théorie du donut » : le double plafond social et écologique, traduit en Cohésion et Climat.
- Projet Drawdown : catalogue de solutions climatiques chiffrées (agroécologie, reboisement, captage).
- Guerre en Ukraine et conflits récents : la domination du drone bon marché sur le blindé et la course aux brouilleurs, base du triangle de contres.
- SpaceX, BYD, ITER, DeepMind, Green Belt Movement : inspirations réelles des génies.
