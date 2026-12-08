# Design des âges 3 et 4 : Civilisation stellaire (type II) et Civilisation galactique (type III)

Rapport de game design, 7 décembre 2026.
Statut : proposition, rien n'est validé par Hugo.
Mise à jour du 8 décembre 2026 : Hugo a retenu un plateau RTS par âge, toutes les cartes restant jouables (`GDD.md`, section 4).
La carte gigogne (section 3.2), le graphe galactique (section 2) et le retard des ordres (section 1.1) sont remplacés ; les arbitrages 13 à 16 du GDD disent ce qui en est gardé et sous quelle forme.
Les âges 1 et 2 sont conçus ailleurs : ce document s'y branche par trois interfaces seulement (la jauge éthique, les génies, la notion de « monde-capitale »), à harmoniser avec les autres designers.

## 0. Principes qui tiennent les deux âges

- **Même grammaire RTS à chaque âge** : collecter, construire, produire des unités, combattre, rechercher.
  Seuls l'échelle, le nom des ressources et le tempo changent.
- **Une ressource nouvelle par âge qui change la façon de jouer** : la lumière (âge 3), le temps (âge 4).
- **La jauge éthique est un multiplicateur de long terme, jamais un verrou.**
  Le prédateur gagne vite et fort ; le bienveillant gagne plus lentement mais de façon plus stable.
  Les malus du prédateur sont des risques (événements, révoltes, coalitions), pas des pénalités fixes qui le rendent injouable.
- **Deux jauges distinctes**, recommandées pour toute la partie :
  - *Cohésion* (interne) : bien-être, justice, droits des populations, y compris numériques.
  - *Réputation* (externe) : ce que les autres civilisations savent de vous.
- **La continuité avec la Terre** : ce que le joueur a fait aux âges 1 et 2 laisse une trace chiffrée qui le suit jusqu'à la fin (voir section 3).

## 1. Âge 3 - Civilisation stellaire (type II)

Fantasme : envelopper son étoile, démonter des planètes, et découvrir que le ciel n'est pas vide.
Carte : le système solaire, vu comme un plan orbital avec des sites (planètes, lunes, ceintures, points de Lagrange) et l'étoile au centre.
Tempo indicatif : 1 seconde de jeu = environ 1 mois.

### 1.1 Ressources

| Ressource | Source | Rôle | Mécanique particulière |
| --- | --- | --- | --- |
| Flux | Segments d'essaim autour de l'étoile | Énergie, tout coûte du flux | Exprimé en % de la luminosité captée : c'est la jauge de progression Kardashev visible en permanence |
| Matière | Astéroïdes, lunes, planètes démantelées | Construction | Gisements finis : une planète démantelée disparaît de la carte |
| Volatils | Glaces, géantes gazeuses | Carburant, propulsion, vie | Nécessaires aux habitats et aux flottes |
| Calcul | Centres de calcul orbitaux | Recherche, IA, esprits téléchargés | Consomme du flux et dégage de la chaleur à évacuer (radiateurs) |
| Population | Biologique (habitats) et numérique (substrats) | Main d'oeuvre, recherche | Les deux populations ont des besoins et des droits distincts |

Mécanique signature de l'âge, **l'ombre de l'essaim** :
- Chaque segment d'essaim posé entre l'étoile et une orbite projette une ombre sur ce qui est derrière.
- Ombrer la Terre ou un monde vivant refroidit sa biosphère : production de la Terre en baisse, Cohésion en baisse.
- Le joueur bienveillant place ses segments sur des orbites inclinées ou derrière les mondes habités (plus lent, plus cher) ; le prédateur s'en moque et capte plus vite.

Deuxième mécanique, **le retard de lumière** :
- Un ordre met un temps proportionnel à la distance entre l'unité et le relais de commandement le plus proche pour arriver.
- Les relais de commandement sont des bâtiments, donc des cibles.
- Les unités pilotées par IA embarquée ignorent le retard mais coûtent du Calcul et peuvent désobéir si la Cohésion numérique est basse.

### 1.2 Bâtiments et mégastructures

| Bâtiment | Fonction | Note de design |
| --- | --- | --- |
| Monde-capitale (la Terre) | Centre de commandement, produit population et Cohésion | Entité héritée des âges 1-2, voir section 3 |
| Fonderie orbitale | Transforme la Matière, produit les essaims de construction | Le « centre-ville » de l'âge |
| Segment d'essaim | +1 à 3% de Flux chacun | Construit par dizaines, cible principale des raids |
| Démanteleur planétaire | Transforme une planète entière en Matière sur plusieurs minutes | Rend des quantités énormes, irréversible |
| Raffinerie atmosphérique | Exploite une géante gazeuse | Pose un dilemme si la géante a des lunes vivantes |
| Habitat rotatif | Loge la population biologique | Bonus Cohésion si proche d'une biosphère préservée |
| Substrat de calcul | Loge la population numérique, produit du Calcul | A besoin de radiateurs ; détruit, il tue des esprits (impact Cohésion) |
| Relais de commandement | Réduit le retard de lumière dans un rayon | Réseau à étendre comme des routes |
| Lance-faisceau | Arme qui détourne une part du Flux en rayon à longue portée | Défense de système, très coûteux en Flux |
| Grande oreille | Détecte les signaux et signatures d'autres civilisations | Déclenche les choix de contact (section 1.6) |
| Pépinière de sondes | Produit des sondes autoréplicantes vers d'autres étoiles | Pont vers l'âge 4 |

### 1.3 Unités et contres

| Unité | Rôle | Fort contre | Faible contre |
| --- | --- | --- | --- |
| Essaim de construction | Ouvrier : construit, collecte | - | Tout ce qui tire |
| Remorqueur d'astéroïdes | Collecte lourde, et arme de siège lente (lancer un caillou) | Bâtiments fixes | Corvettes |
| Corvette à laser | Escorte, chasse aux essaims | Essaims, remorqueurs, drones | Frégates blindées |
| Frégate à bouclier de glace | Ligne de bataille, encaisse | Corvettes, lance-faisceau (absorbe) | Nuées de drones |
| Nuée de drones kamikazes | Saturation | Frégates, segments d'essaim | Corvettes, écran de poussière |
| Voile photonique | Raid rapide poussé par la lumière de l'étoile | Relais, sondes, cibles isolées | Tout en zone ombragée (perd sa vitesse) |
| Navire-esprit | Vaisseau piloté par une IA, sans retard de lumière | Polyvalent, réagit instantanément | Brouilleurs logiques ; coûte beaucoup de Calcul |
| Brouilleur logique | Soutien, pirate les unités pilotées par IA | Navires-esprits, drones | Unités à équipage humain |
| Écran de poussière | Soutien, nuage qui bloque les lasers et cache | Corvettes, lance-faisceau | Remorqueurs (impacts physiques) |

Le triangle de base est laser > drones > blindés > laser, avec deux axes transverses propres à l'âge : la lumière (voiles, ombre, lasers) et l'information (IA, brouillage).

### 1.4 Technologies clés

- Essaim autoréparant : les segments détruits se reconstruisent lentement.
- Radiateurs à gouttelettes : augmentent le Calcul maximal.
- Téléchargement d'esprits : débloque la population numérique.
- Contrôle de la réplication : permet des sondes autoréplicantes bridées (voir choix éthiques).
- Élévation stellaire : extraire de la matière de l'étoile elle-même, Matière quasi infinie mais lente.
- Propulsion par faisceau : les flottes partent plus vite si on leur prête du Flux.
- Cartographie interstellaire : prérequis de l'âge 4.

### 1.5 Génies et figures

À cet âge, les génies ne sont plus seulement des personnes : ce sont des esprits téléchargés, des IA nées du pays, ou des lignées.
Chaque pays a une liste de génies inspirés de ses figures réelles, en version « héritière » (jamais la personne réelle elle-même, pour éviter les problèmes de droits et de caricature).

| Génie | Inspiré de | Effet en jeu |
| --- | --- | --- |
| L'Architecte de l'essaim | Physicien théoricien des mégastructures (type Freeman Dyson, UK/USA) | Segments d'essaim -30% de coût, débloque les orbites inclinées sans surcoût |
| Le Fils de la fusée | Pionnier de l'astronautique (type Tsiolkovski, Russie) | Voiles photoniques et sondes +40% vitesse |
| L'Écoutante | Astronome de la recherche de signaux (type Jill Tarter, USA) | Grande oreille à portée doublée, révèle les civilisations plus tôt |
| La Mesureuse des galaxies | Astronome de la matière noire (type Vera Rubin, USA) | Recherche de l'âge 4 accélérée |
| L'Esprit hérité | Le génie le plus marquant de vos âges 1-2, téléchargé | Garde son bonus d'origine et gagne un bonus de Calcul ; coûte du Calcul en entretien |
| Le Conseil synthétique | IA souveraine née du réseau national | Toutes les unités pilotées par IA +20% ; si la Cohésion numérique chute, il peut faire sécession avec une partie de vos substrats |

Mécanique **Héritage** : un génie des âges 1-2 peut être « téléchargé » avant le passage d'âge.
C'est le lien émotionnel entre la partie contemporaine et la partie stellaire.

### 1.6 Choix éthiques de l'âge 3

| Choix | Voie prédatrice (gain court terme) | Voie bienveillante (gain long terme) |
| --- | --- | --- |
| Démanteler une planète avec une vie microbienne (une lune glacée océanique) | Matière énorme et immédiate ; Réputation -, événement « deuil scientifique » (Recherche -10% un temps) | Réserve scientifique : Recherche +15% permanent, Réputation + |
| Ombrer la Terre | Flux +20% plus vite ; Terre -30% de production, risque de famine et de révolte | Essaim incliné : -20% de vitesse de captation, Cohésion + |
| Statut des esprits téléchargés | Copies servantes : Calcul x2, mais risque de grève ou de sécession numérique (événement) | Citoyens : Calcul normal, ils génèrent des génies numériques bonus |
| Sondes autoréplicantes | Réplication libre : expansion très rapide, risque de « dérive » (les sondes deviennent une faction hostile neutre qui ronge vos ressources) | Réplication bridée : expansion lente, aucune dérive, Réputation + |
| Un signal est détecté | Se taire et éteindre ses émissions : sécurité, mais pas d'échanges | Répondre : accès à du commerce et des technologies, mais vous êtes localisé (révélé à tous les acteurs de l'âge 4) |
| Réfugiés d'une colonie rivale détruite | Refuser ou les asservir : main d'oeuvre gratuite, Cohésion - | Accueillir : Population + lente, génie étranger possible |

Le choix du signal est la passerelle directe vers la forêt sombre de l'âge 4 : il n'a pas de bonne réponse évidente, et c'est voulu.

### 1.7 Condition de passage vers l'âge 4

Il faut remplir **deux des trois** conditions, ce qui laisse plusieurs styles de jeu :
- Énergie : capter au moins 60% du Flux de l'étoile.
- Expansion : avoir une sonde arrivée et implantée dans un autre système.
- Esprit : avoir une population numérique supérieure à la population biologique et la technologie Cartographie interstellaire.

## 2. Âge 4 - Civilisation galactique (type III)

Fantasme : des millions d'années, des étoiles comme des pions, et un silence qui fait peur.
Carte : un disque galactique abstrait en graphe de systèmes (de l'ordre de 60 à 150 noeuds), reliés par des distances de lumière, avec quelques couloirs rapides construits par les joueurs.
Tempo indicatif : 1 seconde de jeu = environ 1 000 ans.

### 2.1 Ressources

| Ressource | Source | Rôle | Mécanique particulière |
| --- | --- | --- | --- |
| Systèmes | Étoiles contrôlées | Unité de base du territoire, chaque système est une « tuile » de l'âge 3 résumée | Produit Flux et Matière selon son type d'étoile |
| Flux galactique | Somme des systèmes équipés d'essaims | Énergie | La jauge Kardashev III : % de la luminosité de la galaxie |
| Calcul | Cerveaux en couches autour des étoiles | Recherche, esprits, IA | Devient la ressource reine |
| Matière exotique | Rare, près du centre galactique et des étoiles mortes | Couloirs rapides, armes ultimes | Gisements contestés, poussent au conflit |
| Archives | Ruines de civilisations éteintes, explorées | Technologies anciennes, savoir | Une archive pillée rend vite ; une archive étudiée rend plus et longtemps |
| Temps | Écoulement de la partie | Tout ordre lointain met des siècles à arriver | Voir ci-dessous |

Mécanique signature de l'âge, **le temps comme distance** :
- Une flotte qui traverse la galaxie à vitesse inférieure à la lumière arrive des dizaines de milliers d'années plus tard : sur la carte, cela reste quelques minutes, mais pendant ce temps l'adversaire a progressé.
- Ce que vous voyez d'un système lointain est son état passé : le brouillard de guerre est remplacé par une **image retardée**.
  Un système ennemi peut afficher une flotte qui n'existe plus, ou ne pas afficher celle qui arrive.
- Les couloirs rapides (trous de ver stabilisés, coûteux en Matière exotique) sont le seul moyen d'agir « au présent » à distance.
  Ils deviennent l'équivalent des routes et des goulets du RTS : on les défend, on les coupe.

### 2.2 Bâtiments et mégastructures

| Bâtiment | Fonction | Note de design |
| --- | --- | --- |
| Monde-berceau | Votre système d'origine, résumé en une tuile | Garde les traits hérités des âges 1 à 3 |
| Cerveau en couches | Coquilles de calcul autour d'une étoile, produit beaucoup de Calcul | Objet central de la victoire par transcendance |
| Couloir rapide | Lien quasi instantané entre deux systèmes | Construit par paire, coupable par l'ennemi |
| Moteur stellaire | Déplace lentement une étoile entière sur la carte | Arme de très long terme, ou fuite face à une menace |
| Voile de silence | Masque la signature d'un système | Outil central de la stratégie de forêt sombre |
| Phare | Diffuse votre existence et votre culture | Réputation +, révèle votre position à tous |
| Ensemenceur | Prépare un monde stérile et y dépose de la vie | Victoire d'ensemencement, Réputation + |
| Archive vivante | Sauvegarde votre civilisation hors de votre territoire | Si vous êtes anéanti, vous renaissez depuis l'archive une fois par partie |
| Chantier de sondes | Produit des sondes autoréplicantes galactiques | Expansion automatique |

### 2.3 Unités et contres

| Unité | Rôle | Fort contre | Faible contre |
| --- | --- | --- | --- |
| Sonde autoréplicante | Ouvrier-colon : arrive, se copie, équipe le système | - | Sondes chasseuses |
| Sonde chasseuse | Traque et détruit les sondes | Sondes autoréplicantes, éclaireurs | Flottes de ligne |
| Flotte-monde | Armée lourde, lente, autonome | Systèmes, sondes | Projectiles relativistes |
| Projectile relativiste | Masse lancée à une fraction de la lumière vers un système, quasi indétectable | Systèmes fixes, cerveaux en couches | Détection précoce + écran de dispersion, systèmes vides (frappe dans le vide) |
| Navire-conscience | Vaisseau-IA, diplomate et combattant, agit sur place sans attendre vos ordres | Polyvalent, peut négocier avec les neutres | Brouilleurs, interdicteurs |
| Interdicteur | Ferme un couloir rapide ou piège ce qui en sort | Flottes qui transitent | Flottes-mondes en arrivée lente |
| Écran de dispersion | Nuage défensif à l'échelle d'un système | Projectiles relativistes | Rien ne le détruit vite, mais il coûte du Flux en continu |
| Émissaire | Unité non combattante de contact | Civilisations neutres (alliance, échange) | Tout ce qui tire |

Le contre principal de l'âge n'est plus une unité mais **l'information** : un joueur bien caché ne peut pas être visé par un projectile relativiste, et un joueur qui frappe se révèle.

### 2.4 Technologies clés

- Stabilisation de couloirs : débloque les couloirs rapides.
- Ingénierie stellaire : moteurs stellaires, élévation de masse.
- Psychohistoire computationnelle : prédit le comportement des IA, révèle leurs intentions sur la carte.
- Fusion d'esprits : regroupe des génies numériques en un génie collectif.
- Silence actif : voiles de silence moins coûteux.
- Archéologie des éteints : meilleur rendement des Archives.
- Sublimation : prérequis de la victoire par transcendance.

### 2.5 Génies et figures

À cet âge, les génies sont des **lignées** ou des **esprits collectifs**, rarement des individus.

| Génie | Nature | Effet en jeu |
| --- | --- | --- |
| La Lignée fondatrice | Descendance symbolique de tous vos génies passés | Cumule une version réduite de chaque génie hérité (récompense ceux qui ont joué les âges 1 à 3) |
| Le Statisticien de l'avenir | Esprit inspiré des grands mathématiciens prédictifs du pays | Affiche les prochaines intentions de l'IA ennemie, réduit l'effet de l'image retardée |
| Le Choeur | Esprit collectif né de la fusion de millions de citoyens numériques | Calcul x1,5, ne peut exister que si les esprits sont citoyens (voie bienveillante) |
| L'Avaleur | IA de guerre née d'une population numérique asservie | Production militaire x1,5, risque de sécession permanent (voie prédatrice) |
| La Dernière biologique | Dernière lignée humaine non téléchargée | Bonus énorme à l'Ensemenceur et aux contacts avec les civilisations jeunes |
| Le Gardien du silence | IA de contre-espionnage | Tous vos systèmes ont un Voile de silence gratuit faible |

Le Choeur et l'Avaleur montrent la règle : la voie bienveillante et la voie prédatrice ont chacune leur génie fort, avec des coûts de nature différente.

### 2.6 Choix éthiques de l'âge 4

| Choix | Voie prédatrice | Voie bienveillante |
| --- | --- | --- |
| Une civilisation est détectée | Frapper en premier (projectile relativiste) : elle disparaît, vous êtes plus sûr, mais toute civilisation qui voit l'impact vous localise et Réputation s'effondre | Contact : alliance, échanges, mais vous révélez votre position |
| Civilisations jeunes (niveau âge 1) dans un système | Exploiter leurs ressources ou les déplacer | Réserve protégée : Réputation +, et une chance qu'elles deviennent des alliées plus tard |
| Élever une civilisation jeune | Élévation forcée : une vassale rapide, instable | Élévation consentie : lente, alliée fiable |
| Étoile avec des mondes vivants | La convertir en cerveau en couches : Calcul énorme | La contourner : coût d'opportunité |
| Archive d'une civilisation éteinte | Piller : technologies immédiates | Étudier et publier : rend plus sur la durée, Réputation + |
| Sondes autoréplicantes libres | Expansion maximale, risque de « nuée dévorante » qui finit par attaquer tout le monde, vous compris | Sondes bridées, plus lentes |

Le **Grand Filtre** est une menace de fin de partie, pas un ennemi permanent :
- Si la somme des actions prédatrices de tous les acteurs (vous et l'IA) dépasse un seuil, un événement de filtre se déclenche : nuée dévorante, effondrement numérique, réveil d'un gardien ancien.
- Il frappe d'abord la civilisation la plus prédatrice, mais peut tuer tout le monde.
- Le prédateur peut donc gagner, à condition de gagner vite avant le filtre.

### 2.7 Condition de victoire de l'âge 4

L'âge 4 est le dernier : sa condition de passage est une condition de victoire (voir section 4).

## 3. Le problème d'échelle

C'est la question qui conditionne l'architecture dès le MVP.
Le risque : passer de la Terre au système puis à la galaxie et obtenir trois jeux différents collés ensemble.

### 3.1 Trois approches comparées

| Approche | Principe | Avantages | Inconvénients |
| --- | --- | --- | --- |
| A. Zoom continu | Une seule simulation, on dézoome de la ville à la planète puis au système et à la galaxie, comme un niveau de détail | Effet spectaculaire, continuité totale, la Terre reste « là » | Coût technique énorme (simuler la ville pendant qu'on joue la galaxie) ; à chaque niveau le jeu change de nature et devient un mini-jeu, comme l'a montré Spore ; micro-gestion impossible à toutes les échelles en même temps |
| B. Carte stratégique + batailles tactiques | Une carte tour par tour ou temps réel lent pour la galaxie, et des batailles RTS lancées sur des cartes locales | Profondeur, chaque bataille reste un vrai RTS | C'est un autre jeu (un 4X) : le joueur RTS perd l'économie en temps réel ; deux boucles à équilibrer, deux interfaces, deux IA |
| C. Carte gigogne (la carte précédente devient une tuile) | À chaque passage d'âge, la carte de l'âge précédent est compressée en une entité de la nouvelle carte (la Terre devient le monde-capitale du système, le système devient le monde-berceau de la galaxie) | Même grammaire RTS partout ; même moteur ; perfs maîtrisées ; l'héritage de l'âge précédent se lit en chiffres | Sentiment de « reset » à chaque âge ; perte d'attachement à la carte précédente ; il faut automatiser la gestion des tuiles |

### 3.2 Recommandation : C, la carte gigogne, avec trois correctifs

Je recommande l'approche C, parce que c'est la seule qui garde un RTS à chaque âge sans exiger deux jeux ou une simulation multi-échelle.
Les trois correctifs ciblent ses défauts :

1. **Contre le reset : une transition jouée, pas un écran de chargement.**
   Le passage d'âge est une courte séquence de dézoom (purement visuelle, pas simulée) où la Terre rétrécit jusqu'à devenir l'icône du monde-capitale.
   Le joueur garde ses unités qui ont un sens à la nouvelle échelle (les flottes de l'âge 2 deviennent une première escadre).
2. **Contre la perte d'attachement : la tuile garde la mémoire.**
   Le monde-capitale a des emplacements (districts) et des traits calculés depuis l'état final de la carte précédente : biosphère préservée ou non, génies présents, Cohésion, bâtiments merveilles.
   Exemple : une Terre polluée en fin d'âge 2 donne un monde-capitale avec un malus de population permanent ; une Terre préservée donne un bonus de Cohésion permanent.
3. **Contre l'abandon : on peut redescendre, rarement.**
   Des événements locaux (révolte, catastrophe, débarquement ennemi) ouvrent une courte mission sur l'ancienne carte en mode réduit.
   Le reste du temps, la tuile est simulée en mode agrégé (production par tick lent).

### 3.3 Conséquences pour l'architecture dès le MVP

Le MVP ne joue que la carte terrestre, mais quelques choix évitent une réécriture plus tard :

- **La carte est une instance d'une interface « Théâtre »** (une carte jouable avec ses entités, ses ressources et son échelle), pas un singleton global.
  Le MVP n'a qu'un Théâtre, mais rien ne doit supposer qu'il est unique.
- **Les ressources sont des données, pas du code** : une table qui déclare les ressources disponibles par âge.
  L'âge 3 ajoute Flux et Calcul sans toucher au moteur.
- **Les entités sont décrites par composants** (position, santé, arme, collecte, production), indépendants de l'échelle.
  Une corvette de l'âge 3 et un char de l'âge 1 utilisent les mêmes systèmes avec d'autres valeurs.
- **L'échelle est un paramètre du Théâtre** : unité de distance, durée d'un tick en temps de jeu, vitesse de propagation des ordres (infinie en âge 1, finie en âge 3-4).
  Prévoir dès le MVP un champ « délai d'ordre » à 0 coûte presque rien et rend possible le retard de lumière.
- **Une fonction de résumé** par Théâtre : à partir de l'état final, produire les traits de la tuile de l'âge suivant.
  Même sans âge 3, l'écrire tôt sert aussi pour l'écran de fin de partie du MVP.
- **La jauge éthique est un système transverse** avec un journal des actes (qui, quoi, quand), pas une simple valeur.
  Le Grand Filtre et la Réputation de l'âge 4 lisent ce journal.
- **L'IA adverse raisonne en objectifs génériques** (étendre, défendre, attaquer, rechercher) au-dessus d'actions propres au Théâtre, pour être réutilisée à chaque âge.

## 4. Conditions de victoire de la partie complète

Une partie complète peut se terminer à n'importe quel âge.
Les victoires des âges 1-2 (conçues ailleurs) restent valides ; celles ci-dessous s'ajoutent.
Chaque victoire doit être atteignable par un prédateur et par un bienveillant, avec un chemin plus ou moins naturel.

| Victoire | Condition | Voie naturelle | Comment l'autre voie peut l'atteindre |
| --- | --- | --- | --- |
| Domination | Éliminer ou soumettre toutes les civilisations rivales | Prédatrice | Un bienveillant peut la gagner par coalition (les alliés comptent comme soumis s'ils votent pour vous) |
| Kardashev | Capter 75% du Flux de la galaxie | Prédatrice (rapide) | Un bienveillant y arrive plus lentement en évitant les mondes vivants |
| Transcendance | Construire un cerveau en couches par bras galactique puis tenir la sublimation pendant un compte à rebours, en défendant les sites | Neutre | Exige surtout du Calcul ; le prédateur l'obtient par esprits asservis, le bienveillant par le Choeur |
| Communauté galactique | Fonder une alliance qui réunit une majorité des civilisations (IA et neutres) et la faire durer un temps donné | Bienveillante | Un prédateur peut l'imposer par la peur, mais une alliance forcée se défait si sa Réputation chute |
| Ensemencement | Faire naître la vie sur un nombre donné de mondes stériles | Bienveillante | Un prédateur peut ensemencer des mondes « de culture » pour les exploiter, à moindre score |
| Silence | Survivre jusqu'à la fin du chronomètre galactique sans avoir été localisé, en ayant éliminé au moins une menace | Ni l'une ni l'autre : c'est la victoire de la forêt sombre | - |
| Survie au Filtre | Être la seule civilisation intacte après un événement de Grand Filtre | Bienveillante (le filtre frappe d'abord les prédateurs) | Un prédateur bien protégé (archive vivante, voiles) peut survivre aussi |

Un **score de civilisation** final, affiché quelle que soit la victoire, rend la valorisation subtile : il additionne les mondes vivants préservés, les civilisations jeunes protégées, les esprits libres, les archives publiées.
On peut gagner en étant une pourriture ; le jeu montre simplement, à la fin, ce que ça a coûté.

## 5. Oeuvres et sources d'inspiration

- Olaf Stapledon, *Star Maker* (1937) : l'échelle cosmique, les esprits collectifs et l'ensemencement de la vie, source du Choeur et de la victoire d'ensemencement.
- Iain M. Banks, cycle de *La Culture* : une société post-rareté gouvernée par des IA bienveillantes, source des navires-conscience et de la voie bienveillante forte.
- Alastair Reynolds, *Révélation Space* : des machines anciennes qui éteignent les civilisations trop bruyantes, source du Grand Filtre comme événement.
- Peter F. Hamilton, *L'Étoile de Pandore* : une étoile enfermée sous une sphère et des réseaux de trous de ver, source des couloirs rapides et des interdicteurs.
- Liu Cixin, *La Forêt sombre* : toute civilisation révélée est en danger, source du choix contact ou silence, des voiles et des projectiles relativistes.
- Isaac Asimov, *Fondation* : la psychohistoire et les archives qui survivent à l'effondrement, source du Statisticien de l'avenir et de l'archive vivante.
- Dan Simmons, *Hypérion* : des IA qui ont leur propre agenda et un réseau de transport dont l'humanité dépend, source du Conseil synthétique et de sa sécession.
- Greg Egan, *Diaspora* : des humains devenus logiciels et la question de leurs droits, source de la population numérique et du choix copies servantes ou citoyens.
- Stephen Baxter, cycle *Xeelee* et *Manifold* : l'échelle du temps profond et les réponses au paradoxe de Fermi, source du temps comme ressource.
- Fred Saberhagen, *Berserker* : des machines autoréplicantes qui détruisent la vie, source de la dérive des sondes et de la nuée dévorante.
- Nikolaï Kardashev (1964) : l'échelle d'énergie des civilisations, colonne vertébrale des âges.
- Freeman Dyson (1960) : l'idée de capter toute l'énergie d'une étoile, source de l'essaim et de son ombre.
- Le paradoxe de Fermi : si la vie est fréquente, pourquoi le silence, question qui justifie la galaxie presque vide de l'âge 4.
- Robin Hanson, le Grand Filtre (1996) : une étape quasi infranchissable sépare la vie des civilisations galactiques, source de l'événement de filtre.
- John von Neumann, les machines autoréplicantes : source des sondes autoréplicantes.
- Robert Bradbury, le cerveau Matrioshka : des coquilles de calcul autour d'une étoile, source du cerveau en couches.
- Leonid Shkadov, le propulseur stellaire : déplacer une étoile avec sa propre lumière, source du moteur stellaire.
- Carl Sagan, *Contact* : l'écoute d'un signal et la décision d'y répondre, source de la Grande oreille et de l'Écoutante.
