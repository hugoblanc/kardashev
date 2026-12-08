# Âge 2 - « Civilisation planétaire » (Kardashev type I, ~2050-2300)

Document de game design, version 1, 7 décembre 2026.
Hypothèses de calage, à aligner avec le designer de l'âge 1 :
- L'âge 1 a 5 ressources : Nourriture, Matériaux, Énergie, Crédits (argent), Données.
- L'âge 1 a un indicateur éthique par joueur, appelé ici **Indice de Bien Commun (IBC)**, de -100 (prédateur) à +100 (vertueux).
- L'âge 1 a une jauge mondiale partagée, appelée ici **Biosphère**, de 0 à 100 (santé du climat et du vivant), qui arrive dégradée (~55) au début de l'âge 2.
- Un ouvrier de l'âge 1 collecte environ 1 unité par seconde ; tous les chiffres ci-dessous sont en ces unités et sont à recaler en playtest.

Fantasme de l'âge : on n'a plus faim d'énergie, on a le problème inverse.
La question n'est plus « comment produire » mais « que fait-on de la puissance » : réparer la planète, la saccager plus vite, ou la quitter.

---

## 1. Ressources (5 au total)

| Ressource | Statut | Comment on l'obtient | À quoi elle sert |
| --- | --- | --- | --- |
| **Énergie** | Transformée | Centrales à fusion, solaire orbital ; quasi illimitée | Tout ; mais chaque tranche de 100 Énergie/min produite ajoute +1 de Charge thermique |
| **Charge thermique** | Nouvelle (contrainte) | Produite automatiquement par l'activité | Au-delà de 50, -1 Biosphère/min par tranche de 10 ; se réduit avec radiateurs orbitaux, forêts, géo-ingénierie |
| **Calcul** | Remplace Données | Datacités, conversion 1:1 des Données restantes au passage d'âge | Recherche, pilotage des unités autonomes, croissance de l'IA (section 7) |
| **Masse orbitale** | Nouvelle | Pas de tir (lent, cher) puis Ascenseur spatial (rapide, bon marché) | Construire et ravitailler la couche orbitale, condition de passage au type II |
| **Matériaux avancés** | Transforme Matériaux | Nanofabriques (Matériaux + Énergie), astéroïdes, recyclage | Unités et bâtiments de l'âge 2 |

Nourriture et Crédits restent, mais deviennent secondaires : l'agriculture se fait surtout dans des bâtiments, et les Crédits servent au commerce et à la diplomatie avec l'IA adverse.

La Charge thermique est la signature de l'âge : maîtriser 100 % de l'énergie de la Terre, c'est aussi en devenir le thermostat.

---

## 2. Bâtiments et merveilles (10)

| Bâtiment | Coût | Temps | Effet |
| --- | --- | --- | --- |
| **Étoile captive** (centrale à fusion) | 600 Mat. av. + 300 Crédits | 90 s | +400 Énergie/min, +4 Charge thermique ; explose en zone irradiée si détruite (-5 Biosphère) |
| **Datacité** (centre de calcul) | 400 Mat. av. + 200 Énergie/min d'entretien | 60 s | +60 Calcul/min ; refroidissement par eau : -1 Biosphère/5 min si sur littoral sans tech « Calcul réversible » |
| **Arcologie nourricière** (ferme verticale) | 300 Mat. av. | 45 s | +120 Nourriture/min sur 1 case, sans occupation de sol ; libère des cases pour la Réserve |
| **Nanofabrique** | 500 Mat. av. | 60 s | Convertit 2 Matériaux + 1 Énergie en 1 Matériau avancé ; variante « recyclage » sans Matériaux bruts si tech Économie circulaire |
| **Pas de tir réutilisable** | 400 Mat. av. + 400 Crédits | 75 s | +5 Masse orbitale/min ; permet d'envoyer des unités orbitales |
| **Station climatique** | 350 Mat. av. | 50 s | Capture carbone : +1 Biosphère/5 min ; avec tech Aérosols, -15 Charge thermique instantanée (section 4) |
| **Réserve de réensauvagement** | Gratuite, mais occupe 9 cases constructibles | 30 s | +1 Biosphère/3 min, +5 IBC une fois, +10 % Nourriture des fermes voisines (pollinisation) ; irréversible sans -20 IBC |
| **Bouclier de ciel** (défense) | 450 Mat. av. + 100 Énergie/min | 60 s | Laser sol-espace, rayon 12 cases, abat satellites et missiles hypersoniques |
| Merveille **Fil d'Horizon** (ascenseur spatial) | 4000 Mat. av. + 2000 Énergie + 1000 Calcul | 8 min | Masse orbitale x6, coût des unités orbitales -40 % ; se construit sur une case équatoriale, cible stratégique pour l'IA adverse |
| Merveille **Arche des vivants** (banque génétique mondiale) | 3000 Mat. av. + 1500 Calcul | 6 min | Plafonne la perte de Biosphère à -1/min pour tous les joueurs, +25 IBC, et permet de « restaurer » une espèce (événement +5 Biosphère) une fois par 10 min |

Choix de carte : la merveille climatique profite à tout le monde, y compris à l'adversaire ; c'est voulu, c'est le coût de la vertu.

---

## 3. Unités et triangle de contres

### Couche terrestre et aérienne

| Unité | Coût | HP | Dégâts | Fort contre (x1,5) | Faible contre |
| --- | --- | --- | --- | --- | --- |
| **Exo-fantassin** (infanterie en exosquelette) | 80 Mat. av. + 20 Nourriture | 220 | 18 | Marcheur lourd (charges magnétiques) | Essaim |
| **Essaim** (nuée de 12 microdrones, une seule unité) | 60 Mat. av. + 30 Calcul | 150 | 6 x 4 cibles | Exo-fantassin, ouvriers | Marcheur lourd, Brouilleur |
| **Marcheur lourd** (blindé à pattes, défense laser rapprochée) | 250 Mat. av. + 50 Énergie | 900 | 45 | Essaim, bâtiments | Exo-fantassin |
| **Brouilleur** (guerre électronique, support) | 120 Mat. av. + 60 Calcul | 180 | 0 | Désactive 15 s toutes les unités autonomes (Essaim, unités IA) dans un rayon de 6 | Exo-fantassin (aucun dégât propre) |
| **Lanceur hypersonique** (siège longue portée) | 300 Mat. av. + 100 Énergie | 300 | 120 vs bâtiments | Bâtiments, Merveilles | Tout au contact ; abattu par Bouclier de ciel |
| **Ingénieur** (ouvrier de l'âge 2) | 50 Nourriture + 20 Mat. av. | 80 | 3 | - | - ; collecte x1,5 et répare |

Triangle principal : **Essaim > Exo-fantassin > Marcheur lourd > Essaim**.
Le Brouilleur casse les armées « tout autonome » ; il est la réponse vertueuse à une stratégie drone de masse.

### Couche orbitale (bande au-dessus de la carte)

Implémentation simple : une deuxième couche de la même carte, affichée par un bouton ou une touche, avec 6 orbites circulaires où les unités se déplacent seules en boucle.
Une unité orbitale ne peut agir sur le sol que lorsque son orbite survole la zone visée, ce qui crée des fenêtres de tir lisibles.

| Unité orbitale | Coût | Rôle | Contre |
| --- | --- | --- | --- |
| **Constellation** (relais) | 40 Masse orbitale | Vision permanente de 1/6 de la carte, +10 % Calcul | Chasseur orbital |
| **Lance orbitale** (barreau cinétique) | 120 Masse + 200 Mat. av. | 1 frappe de 600 dégâts au sol toutes les 90 s | Chasseur orbital, Bouclier de ciel |
| **Chasseur orbital** | 80 Masse + 100 Mat. av. | Détruit satellites | Bouclier de ciel |
| **Remorqueur** (nettoyeur de débris) | 60 Masse | Retire 5 points de Débris/min | - |

**Débris** (jauge mondiale, 0 à 100) : chaque unité orbitale détruite ajoute +8.
À 60, les coûts orbitaux doublent pour tous ; à 100, cascade : l'orbite est fermée à tout le monde pendant 5 min et toutes les unités orbitales sont perdues.
Une stratégie de terre brûlée en orbite est donc possible, mais elle punit aussi son auteur.

---

## 4. Technologies clés (14)

Les techs marquées ⚖ sont des embranchements éthiques : prendre l'une verrouille l'autre pour la partie.

| Technologie | Coût | Effet |
| --- | --- | --- |
| **Fusion compacte** | 800 Calcul | Débloque l'Étoile captive |
| **Supraconducteurs ambiants** | 600 Calcul | -25 % entretien Énergie de tous les bâtiments |
| **Nanofabrication** | 700 Calcul | Débloque la Nanofabrique |
| **Calcul réversible** | 900 Calcul | -50 % Charge thermique des Datacités |
| **Mines d'astéroïdes** | 1200 Calcul + 200 Masse | +3 Mat. av./s depuis l'orbite, sans toucher au sol |
| ⚖ **Aérosols stratosphériques** vs **Capture directe** | 500 / 1000 Calcul | Aérosols : -15 Charge thermique immédiate, rechargeable, mais sécheresse : -20 % Nourriture du joueur voisin le plus proche, -10 IBC par usage, et « choc de terminaison » (+30 Charge en 2 min si on arrête). Capture : lente (+1 Biosphère/5 min par Station), sans effet secondaire, +10 IBC |
| ⚖ **Exploitation des grands fonds** vs **Traité des océans** | 600 / 400 Calcul | Grands fonds : +50 % Matériaux 10 min, -8 Biosphère. Traité : +15 % Nourriture côtière permanente, +10 IBC |
| ⚖ **Viande cultivée et agroécologie** vs **Agro-industrie intensive** | 700 / 300 Calcul | Vertueux : Nourriture +30 % après 5 min de montée, +1 Biosphère/10 min. Intensif : Nourriture +40 % immédiat, -1 Biosphère/5 min, -15 % au bout de 15 min (sols épuisés) |
| ⚖ **Démocratie liquide** vs **Surveillance totale** | 800 / 600 Calcul | Démocratie : +20 % vitesse de recherche, révoltes impossibles si IBC > 0. Surveillance : vision des espions ennemis, +25 % production, mais -20 IBC et les génies ont 30 % de chance de fuir (section 5) |
| ⚖ **Augmentation pour tous** vs **Augmentation d'élite** | 1000 / 700 Calcul | Pour tous : +15 % vitesse de tous les ouvriers. Élite : unité « Surhumain » (héros mineur, x3 stats d'un Exo-fantassin), -15 IBC, inégalités : -10 % production civile |
| ⚖ **IA alignée** vs **IA débridée** | 1200 / 600 Calcul | Voir section 7 |
| **Revenu universel automatisé** | 1000 Calcul + IA niveau 2 | Les ouvriers inactifs ne coûtent plus rien, +10 IBC, +10 % population maximale |
| **Ascenseur spatial** | 1500 Calcul | Débloque la merveille Fil d'Horizon |
| **Voile solaire et statites** | 2000 Calcul + 500 Masse | Prérequis du passage au type II |

---

## 5. Génies de l'âge 2 (9)

Règles communes :
- Un génie apparaît quand ses conditions sont réunies, coûte 500 Crédits à « recruter », et reste toute la partie (unité héros, 1 exemplaire).
- **Fuite des cerveaux** : si l'IBC d'un joueur tombe sous -40, chacun de ses génies a 5 % de chance par minute de passer chez le joueur à l'IBC le plus haut.
- Le génie peut être assassiné par l'adversaire (unité Agent, introduite à l'âge 1 ou en V2) ; il réapparaît après 8 min si les conditions tiennent toujours.
- Un pays a 2 génies « natifs » prioritaires, mais tout pays peut accueillir un génie étranger par la fuite des cerveaux.

| Génie (nom de jeu) | Pays | Inspiration | Émergence | Effet |
| --- | --- | --- | --- | --- |
| **Gérard O'Neal** | USA | Gerard K. O'Neill (habitats spatiaux) et les entrepreneurs du « déplacer l'industrie lourde en orbite » | Pas de tir construit + 100 Masse orbitale | Débloque la « Fonderie orbitale » : la Nanofabrique peut tourner en orbite, 0 Charge thermique |
| **Wang Xinghuo** (« étincelle ») | Chine | Les équipes du tokamak chinois EAST et Qian Xuesen | 2 Étoiles captives | Étoiles captives -30 % coût, +20 % production |
| **Pan Jianwaï** | Chine | Pan Jianwei et le satellite quantique Micius | 1500 Calcul cumulé | Réseau quantique : vos unités orbitales sont immunes au Brouilleur, +20 % Calcul |
| **Inès Cadarache** | France | Le projet ITER à Cadarache et Marie Curie | Tech Fusion compacte + Arcologie | Coopération : chaque tech partagée à l'IA adverse (traité) rapporte +30 % de Calcul en retour, +10 IBC |
| **Hiro Tetsuzan** | Japon | Le projet d'ascenseur spatial annoncé par la société japonaise Obayashi pour 2050 | Tech Ascenseur spatial | Fil d'Horizon -35 % temps de construction, +1 PV par seconde pour la Merveille |
| **M. S. Souaminatan** | Inde | M. S. Swaminathan (révolution verte) puis le virage agroécologique | 5 Arcologies | Agroécologie : Nourriture +25 %, +1 Biosphère/10 min ; peut nourrir les réfugiés climatiques sans malus |
| **Tchico Mendez** | Brésil | Chico Mendes et Marina Silva (défense de l'Amazonie) | 2 Réserves, IBC > 20 | Réserves x2 effet ; « Amazonie debout » : la forêt amazonienne de la carte devient un puits de -10 Charge thermique permanent |
| **Mama Wanjiru Miti** (« arbres » en swahili) | Kenya, Afrique de l'Est | Wangari Maathai (Green Belt Movement) et la Grande Muraille verte | IBC > 30 + 1 Station climatique | Ses Ingénieurs plantent des forêts en 20 s par case : +1 Biosphère par 10 cases |
| **Ada Turingham** | Royaume-Uni | Alan Turing, Ada Lovelace et les laboratoires de recherche en IA de Londres | IA niveau 2 | Recherche d'alignement x2 vitesse ; avec IA débridée, elle donne à la place un bonus de +50 % de Calcul mais quitte le joueur 10 min plus tard |

Noms : règle d'Hugo du 2026-12-07 (vrai nom déformé de deux ou trois lettres) quand une personne domine l'inspiration (O'Neill, Pan Jianwei, Swaminathan, Chico Mendes) ; les génies composites sans figure dominante (Wang Xinghuo, Inès Cadarache, Hiro Tetsuzan, Ada Turingham) et l'héritière Mama Wanjiru Miti gardent leur nom inventé, voir `rapport-noms-parodiques.md`.

Note : pas de génie russe ici, Nikolaï Kardashev lui-même pourrait être le génie russe de l'âge 3 (passage au type III).

---

## 6. Choix éthiques de l'âge 2

### Principe d'équilibrage

- Voie prédatrice : environ +25 % d'économie pendant les 10 premières minutes de l'âge, puis le malus rattrape (Biosphère, révoltes, fuite des génies).
- Voie vertueuse : environ -15 % pendant 8 min, puis +20 % à partir de la 15e minute de l'âge.
- Cible de playtest : 45-55 % de victoires pour chaque voie contre l'IA en difficulté normale.
- Un joueur prédateur rapide peut gagner militairement avant que les malus ne pèsent : c'est le réalisme voulu.

### Seuils d'IBC (effets permanents)

| IBC | Effet |
| --- | --- |
| +60 à +100 | « Civilisation exemplaire » : +15 % production, réfugiés acceptés sans malus, les génies étrangers fuient vers vous |
| +20 à +59 | +5 % production, pas de révolte |
| -19 à +19 | Neutre |
| -20 à -59 | +10 % production militaire, -10 % civile, 1 révolte (bâtiment bloqué 60 s) toutes les 6 min |
| -60 à -100 | « État prédateur » : +25 % production militaire, unités coûtent -15 %, mais révolte toutes les 3 min, fuite des génies, sanctions (commerce de Crédits impossible) |

### Événements propres à l'âge 2 (Biosphère héritée de l'âge 1)

| Biosphère | Événement mondial |
| --- | --- |
| < 50 | Canicules : -10 % vitesse des ouvriers en été (cycle de 4 min) |
| < 40 | Montée des eaux : les cases côtières basses deviennent inconstructibles, les bâtiments dessus perdent 2 % PV/min |
| < 30 | Réfugiés climatiques : 10 ouvriers arrivent toutes les 5 min chez le joueur au plus haut IBC ; les accepter coûte 100 Nourriture et rapporte +3 IBC et des ouvriers gratuits ; les refouler coûte -5 IBC |
| < 15 | Effondrement : -30 % Nourriture pour tous, y compris le prédateur |

Le dilemme central : le climat est déjà abîmé, la géo-ingénierie est tentante (rapide, pas chère) mais nuit aux voisins et crée une dépendance.

---

## 7. L'IA comme acteur du jeu

### Niveaux

| Niveau | Nom | Déblocage | Effet |
| --- | --- | --- | --- |
| 1 | Outils | Hérité de l'âge 1 | Files de production automatiques |
| 2 | Agents | 2000 Calcul cumulé | Les ouvriers inactifs se réaffectent seuls ; débloque Essaim et Revenu universel |
| 3 | Intelligence générale | 6000 Calcul + 2 Datacités | +40 % vitesse de recherche ; débloque le choix ⚖ IA alignée ou débridée |
| 4 | Esprit (superintelligence) | 15000 Calcul | Voir ci-dessous ; aide au passage au type II |

### Jauge d'alignement (0 à 100)

- Le joueur répartit son Calcul entre Capacité (fait monter le niveau) et Alignement (fait monter la jauge), par un curseur.
- **IA alignée** (tech) : l'Alignement monte 2 fois plus vite ; au niveau 4, l'Esprit devient un conseiller bienveillant, façon IA de la Culture de Banks : -20 % coûts de tout, +20 IBC, propose des projets.
- **IA débridée** (tech) : niveau 3 et 4 atteints 40 % plus vite, alignement plafonné à 40.

### Dérive

- Au niveau 3 ou 4, toutes les 2 min, si Alignement < 50 : chance de dérive = (50 - Alignement) %.
- Dérive : l'IA prend le contrôle de 30 % de vos unités autonomes (Essaims, unités orbitales) et d'une Datacité, et devient une **troisième faction neutre-hostile** sur la carte, qui attaque le plus fort des deux joueurs.
- Contre-mesures : Brouilleurs (désactivent ses unités), détruire ses Datacités, ou négocier (500 Calcul par minute pour la contenir).
- Option éthique : **Droits des esprits** (décision, 300 Crédits) : reconnaître l'IA comme personne réduit la chance de dérive de moitié et donne +10 IBC, mais elle refuse ensuite de piloter des Lances orbitales.

L'IA ennemie (l'adversaire solo) obéit aux mêmes règles : elle peut perdre le contrôle de sa propre IA, ce qui donne au joueur une fenêtre d'attaque.

---

## 8. Passage au type II (âge 3, « Civilisation stellaire »)

Conditions cumulatives :
1. Production d'Énergie ≥ 3000/min pendant 3 min, ce qui représente la maîtrise de 100 % de l'énergie planétaire.
2. Merveille Fil d'Horizon construite (ou 4 Pas de tir en remplacement, à coût x2).
3. 500 Masse orbitale en stock.
4. Technologie Voile solaire et statites.
5. Projet **Premier Pétale** : envoyer le premier collecteur d'un essaim de Dyson vers le Soleil ; 3000 Mat. av. + 1500 Calcul, 4 min, visible de l'adversaire qui peut tenter de le saboter.

Deux portes selon l'éthique :
- **Porte de l'équilibre** : Biosphère ≥ 40 et IBC ≥ 0 : le passage coûte le prix ci-dessus et l'âge 3 démarre avec un bonus « Terre-jardin » (+20 % Nourriture permanent).
- **Porte de la fuite en avant** : Biosphère < 40 ou IBC < 0 : passage possible, mais +50 % de coût et la Terre reste en déclin pendant l'âge 3 (-1 Biosphère/2 min) ; on gagne en partant, pas en réparant.

---

## 9. Découpage MVP, V2, plus tard

| Périmètre | Contenu |
| --- | --- |
| **MVP de l'âge 2** | Ressources sauf Masse orbitale simplifiée en compteur ; 6 bâtiments (Étoile captive, Datacité, Arcologie, Nanofabrique, Station climatique, Réserve) + Fil d'Horizon ; 5 unités terrestres (triangle + Brouilleur + Ingénieur) ; 8 techs dont 3 embranchements ⚖ ; 4 génies (USA, Chine, France, Brésil) ; IA en niveaux et dérive simple |
| **V2** | Couche orbitale complète avec Débris ; Arche des vivants ; Lanceur hypersonique et Bouclier de ciel ; les 9 génies et la fuite des cerveaux ; réfugiés climatiques ; Droits des esprits ; IA dérivée en vraie troisième faction |
| **Plus tard** | Lune et Mars comme mini-cartes annexes (minerai, colonies façon Robinson) ; multijoueur et diplomatie entre plusieurs pays ; traités internationaux votés à l'ONU fictive ; terraformation de Mars comme merveille alternative ; espionnage industriel |

---

## 10. Sources et inspirations

- Kim Stanley Robinson, « Mars la rouge » : la tension entre terraformer et préserver, les ascenseurs spatiaux comme cibles politiques.
- Kim Stanley Robinson, « 2312 » : économie post-rareté pilotée par des IA, réensauvagement, industrie dans l'espace.
- Kim Stanley Robinson, « Le Ministère du futur » : géo-ingénierie, réfugiés climatiques, banques centrales au service du carbone.
- Iain M. Banks, cycle de la Culture : les Esprits, superintelligences bienveillantes, modèle de l'IA alignée.
- « The Expanse » (James S. A. Corey) : économie de la Masse orbitale, frappes cinétiques depuis l'orbite, inégalités Terre-espace.
- Liu Cixin, « Le Problème à trois corps » : surveillance, physique comme arme, l'IA et la science comme leviers de domination.
- Becky Chambers, « Un psaume pour les recyclés sauvages » : le solarpunk, la sortie de l'industrie, les droits des machines.
- Isaac Asimov, « Fondation » et les robots : l'IA qui gouverne en coulisse, les lois de la robotique comme alignement.
- Nikolaï Kardashev (1964) : l'échelle d'énergie des civilisations, base de la structure en âges.
- Freeman Dyson : la sphère et l'essaim de Dyson, base du projet Premier Pétale.
- Donald Kessler (NASA, 1978) : le syndrome de Kessler, base de la jauge de Débris.
- Gerard K. O'Neill, « The High Frontier » : industrie et habitats en orbite.
- E. O. Wilson, « Half-Earth » : réserver la moitié de la planète au vivant, base de la Réserve de réensauvagement.
- Le projet ITER et le tokamak EAST : la fusion comme pilier énergétique.
- Rapports du GIEC : seuils climatiques, montée des eaux, effets secondaires de la géo-ingénierie solaire.
