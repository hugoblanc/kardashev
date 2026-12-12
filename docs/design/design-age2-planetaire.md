# Âge 2 - « Civilisation planétaire » (Kardashev type I, ~2050-2300)

Document de game design, version 2, 8 décembre 2026 (version 1 du 7 décembre).
La version 2 applique la décision d'Hugo du 7 décembre : chaque âge est un plateau RTS vu du dessus, et les cartes des âges précédents restent jouables (`GDD.md`, section 4).
L'âge 2 se joue donc sur deux cartes à la fois : la Terre de l'âge 1, qui continue, et l'orbite terrestre, la nouvelle carte de l'âge.
La couche orbitale de la version 1, affichée par un bouton au-dessus de la carte terrestre avec six orbites où les unités tournaient seules, est remplacée par cette deuxième carte (sections 0 et 3).
L'implémentation est décrite dans `plan-technique-age2.md`.

Noms des jauges : la version 1 supposait un Indice de Bien Commun (IBC, de -100 à +100) et une Biosphère (de 0 à 100) ; le jeu a la Cohésion (de 0 à 100, départ 60) et le Climat (en °C, partagé), voir l'arbitrage 1 du GDD.
Dans les sections 4 à 7, lire « IBC » comme la Cohésion (un point d'IBC vaut environ un demi-point de Cohésion) et « Biosphère » comme le Climat lu à l'envers (perdre de la Biosphère, c'est réchauffer).
Ces chiffres seront recalés à l'implémentation ; les sections 0 à 3, 8 et 9, réécrites, utilisent déjà les noms du jeu.
Les Données n'existent pas dans le jeu : le Calcul part de zéro à l'âge 2.

Fantasme de l'âge : on n'a plus faim d'énergie, on a le problème inverse.
La question n'est plus « comment produire » mais « que fait-on de la puissance » : réparer la planète, la saccager plus vite, ou la quitter.

---

## 0. Deux cartes en même temps

### La Terre, carte de l'âge 1, continue

- Même carte de 96 x 96 cases, même base, même adversaire.
  On y redescend à tout moment, par l'onglet « Terre » en haut à droite ou par un double-clic sur sa région, marquée sur le globe de la carte orbitale.
- L'économie de base y tourne toujours : Nourriture, Matériaux, Crédits.
  La plupart des bâtiments de l'âge 2 s'y construisent (centrales, centres de calcul, fermes verticales, nanofabriques, stations climatiques, réserves), par les Ingénieurs.
- C'est la porte de l'orbite : le Centre spatial, le Pas de tir et l'ascenseur spatial Fil d'Horizon sont au sol et envoient la masse vers l'orbite.
- Les unités terrestres de l'âge 2 (section 3) s'y battent ; un adversaire resté à l'âge 1 continue d'y attaquer avec son armée de l'âge 1.
- Le Climat y frappe comme à l'âge 1 (canicules, inondations, sécheresses), et la Charge thermique de l'âge 2 l'aggrave.

### L'orbite terrestre, carte de l'âge 2

Plateau d'environ 220 x 200 unités, vu du dessus avec la caméra RTS du jeu (captures `captures/espace-plateau-07-2-orbite-terrestre.png` et `captures/espace-plateau-08-2-cargos-vers-la-lune.png`).

| Zone | Où | Rôle |
| --- | --- | --- |
| Globe | À l'ouest du plateau, en relief, infranchissable | La Terre vue d'en haut ; la région de chaque joueur y est marquée, un double-clic sur la sienne fait redescendre |
| Orbite basse | Anneau serré autour du globe | Docks orbitaux (bases de départ), Constellations ; c'est là que les débris s'accumulent le plus vite |
| Orbite moyenne | Anneau intermédiaire | Lieu de passage, plateformes de défense |
| Orbite géostationnaire | Anneau extérieur, 8 emplacements marqués | Centrales solaires orbitales ; les emplacements sont limités et disputés |
| Lune | À l'est | Champs de régolithe à hélium-3, Base lunaire |
| Point de Lagrange L1 | Entre la Terre et la Lune, sur l'axe | Trois emplacements disputés : le Pare-soleil au centre, un chantier du Premier Pétale de chaque côté |
| Astéroïdes proches | Dans les coins du plateau | Petits gisements de Matériaux avancés |

Symétrie pour deux joueurs : l'axe Terre-Lune partage la carte en deux moitiés miroir.
À partir de trois joueurs, la carte devient un anneau symétrique par rotation : le globe au centre, un Dock par joueur dans l'orbite basse, et entre deux Docks voisins une Lune avec son L1, où se tient le Pétale du premier des deux.
Chaque joueur a son Dock dans l'orbite basse de son côté, au-dessus de sa région terrestre ; la Lune a un champ de régolithe tourné vers chaque joueur et un champ plus riche sur sa face cachée, au bout de l'axe.
Cela s'écarte de la maquette, où la base lunaire appartenait au joueur dès le départ : à deux, la Lune doit être neutre au départ.

Rien ne tourne seul sur la carte : comme les planètes de l'âge 3 dans la maquette, les orbites sont immobiles, parce qu'une carte qui bouge se joue mal (choix repris de Sins of a Solar Empire).
Une orbite est une zone : y être donne un effet (emplacement, vision, exposition aux débris), pas une trajectoire imposée.
Les vaisseaux vont où on les envoie, en ligne droite, en contournant le globe et la Lune.

### Entrer sur l'orbite

- Le Projet planétaire achevé ouvre la carte au joueur : un Dock orbital apparaît dans son orbite basse avec deux Cargos et 200 Masse orbitale.
  Dans une partie limitée à l'âge 1, le Projet reste une victoire (GDD, arbitrage 17).
- Le Dock orbital est l'ancre du joueur sur cette carte : le perdre détruit tout ce qu'il a en orbite, comme perdre le Centre de gouvernement détruit tout ce qu'il a sur Terre.
  Il peut revenir en produisant un Module de station dans un Pas de tir (cher et long), qui apparaît en Dock dans l'orbite basse de son côté.
  Dans l'autre sens, un joueur chassé de la Terre qui tient encore l'orbite peut produire une Capsule de retour au Dock, qui pose un chantier de Centre de gouvernement et trois Ouvriers dans sa zone de départ terrestre.
  Ces deux retours garantissent que chacun peut toujours aller chercher l'autre, donc qu'une partie peut finir.
- Un joueur est éliminé quand il a perdu ses ancres sur toutes les cartes qu'il occupe ; tant qu'il tient la Terre ou l'orbite, il joue.
- L'adversaire qui n'a pas achevé son Projet n'est pas sur la carte orbitale, et rien ne peut l'y atteindre.
  Le premier arrivé a l'orbite pour lui quelques minutes : c'est la récompense de la course, à surveiller en playtest (si l'avance devient décisive, le retardataire reçoit plus de Masse orbitale en arrivant).

### Ce qui passe d'une carte à l'autre

| Flux | Sens | Comment |
| --- | --- | --- |
| Masse orbitale | Terre vers orbite | Le Pas de tir (lent) puis le Fil d'Horizon (six fois plus) convertissent des Matériaux avancés en Masse orbitale, qui ne se dépense qu'en orbite |
| Satellites | Terre vers orbite | Le « Lancement de satellite » du Centre spatial pose désormais une Constellation dans l'orbite basse du joueur, s'il y a un Dock |
| Hélium-3 | Orbite vers Terre | Les Cargos le ramènent au Dock ou à la Base lunaire ; les Étoiles captives au sol le brûlent, et sans lui elles tournent à moitié |
| Énergie solaire orbitale | Orbite vers Terre | Une Centrale solaire orbitale alimente le réseau orbital, ou le réseau terrestre avec la technologie Faisceau d'énergie |
| Vision | Orbite vers Terre | Chaque Constellation révèle un sixième de la carte terrestre |
| Frappe orbitale | Orbite vers Terre | La Lance orbitale frappe un point de la carte terrestre (V2) |
| Climat | Les deux | La Charge thermique au sol le réchauffe, le Pare-soleil à L1 le refroidit pour tout le monde |

Dans le MVP de l'âge 2, les unités terrestres ne montent pas en orbite et les vaisseaux ne descendent pas au sol ; le débarquement depuis l'orbite (Atterrisseur), avec un vol visible et interceptable, est en V2.
Les seuls passages d'entités d'une carte à l'autre sont des productions qui apparaissent sur l'autre carte : le Dock posé par le Projet planétaire, la Constellation lancée depuis la Terre, le Module de station et la Capsule de retour ; les autres liens passent par le stock national et l'état commun.

---

## 1. Ressources

Les stocks sont nationaux : une seule trésorerie pour les deux cartes (GDD, arbitrage 18, proposition à confirmer par Hugo).
Le HUD n'affiche que les ressources qui ont un sens sur la carte affichée, comme dans la maquette (Énergie orbitale, Matériaux recyclés, Hélium-3 en orbite).

| Ressource | Carte | Comment on l'obtient | À quoi elle sert |
| --- | --- | --- | --- |
| **Énergie** (MW) | Un réseau par carte | Étoiles captives au sol, Centrales solaires orbitales | Tout ; chaque tranche de 100 MW produits au sol ajoute de la Charge thermique |
| **Charge thermique** | Terre | Produite automatiquement par l'activité au sol | Réchauffe le Climat partagé ; se réduit avec radiateurs, forêts, géo-ingénierie, ou en produisant en orbite |
| **Calcul** | Terre | Centres de données (dès l'âge 1) | Recherche, pilotage des unités autonomes, croissance de l'IA (section 7) |
| **Matériaux avancés** | Les deux | Nanofabriques au sol (Matériaux + Énergie), astéroïdes et débris recyclés en orbite | Unités et bâtiments de l'âge 2 |
| **Masse orbitale** | Produite sur Terre, dépensée en orbite | Pas de tir, puis Fil d'Horizon | Tout ce qui se construit en orbite ; condition de passage au type II |
| **Hélium-3** | Récolté en orbite, brûlé sur Terre | Régolithe lunaire, par les Cargos | Combustible des Étoiles captives |

Nourriture, Matériaux et Crédits restent sur Terre, mais deviennent secondaires : l'agriculture se fait surtout dans des bâtiments, et les Crédits servent au commerce et à la diplomatie avec l'IA adverse.

La Charge thermique est la signature de l'âge : maîtriser 100 % de l'énergie de la Terre, c'est aussi en devenir le thermostat.
La deuxième carte en est la soupape : ce qui produit en orbite ne chauffe pas la Terre.

---

## 2. Bâtiments et merveilles

| Bâtiment | Carte | Coût | Temps | Effet |
| --- | --- | --- | --- | --- |
| **Étoile captive** (centrale à fusion) | Terre | 600 Mat. av. + 300 Crédits | 90 s | +400 MW au sol et de la Charge thermique ; brûle 1 Hélium-3 toutes les 10 s, et produit moitié moins sans ; explose en zone irradiée si détruite |
| **Centre de données** (ex-Datacité ; âge 1 depuis le 12/12/2026, section 7) | Terre | 400 Matériaux, 800 Crédits, 50 MW | 60 s | +60 Calcul/min ; refroidissement par eau : réchauffe le Climat si elle est sur le littoral sans la technologie Calcul réversible |
| **Arcologie nourricière** (ferme verticale) | Terre | 300 Mat. av. | 45 s | +120 Nourriture/min sur 1 case, sans occupation de sol ; libère des cases pour la Réserve |
| **Nanofabrique** | Terre (et orbite avec Gérard O'Neal) | 500 Mat. av. | 60 s | Convertit 2 Matériaux + 1 Énergie en 1 Matériau avancé ; variante « recyclage » sans Matériaux bruts avec la technologie Économie circulaire |
| **Pas de tir réutilisable** | Terre | 400 Mat. av. + 400 Crédits | 75 s | +5 Masse orbitale/min contre des Matériaux avancés |
| **Station climatique** | Terre | 350 Mat. av. | 50 s | Capture carbone : refroidit lentement le Climat ; avec la technologie Aérosols, baisse immédiate de la Charge thermique (section 4) |
| **Réserve de réensauvagement** | Terre | Gratuite, mais occupe 9 cases constructibles | 30 s | Refroidit lentement le Climat, Cohésion +3 une fois, +10 % Nourriture des fermes voisines (pollinisation) ; irréversible sans Cohésion -10 |
| **Bouclier de ciel** (défense) | Terre | 450 Mat. av. + 100 MW | 60 s | Intercepte les frappes orbitales et les missiles hypersoniques dans un rayon de 12 cases |
| Merveille **Fil d'Horizon** (ascenseur spatial) | Terre, et son sommet en orbite | 4000 Mat. av. + 2000 Énergie + 1000 Calcul | 8 min | Masse orbitale x6, coût des vaisseaux -40 % ; se construit sur une case équatoriale, cible stratégique ; son sommet apparaît en orbite basse et sert de dépôt |
| Merveille **Arche des vivants** (banque génétique mondiale) | Terre | 3000 Mat. av. + 1500 Calcul | 6 min | Plafonne le réchauffement pour tous les joueurs, Cohésion +12, et permet de « restaurer » une espèce une fois par 10 min |
| **Dock orbital** (ancre de l'orbite) | Orbite basse | Posé par le Projet planétaire ; 600 Masse + 400 Mat. av. pour un second | 90 s | Dépôt de toutes les ressources orbitales, produit Cargos et vaisseaux de guerre, +20 MW orbitaux |
| **Base lunaire** | Lune | 200 Masse + 150 Mat. av. | 45 s | Dépôt près des champs de régolithe ; raccourcit les navettes des Cargos |
| **Centrale solaire orbitale** | Orbite géostationnaire, 8 emplacements | 250 Masse + 200 Mat. av. | 60 s | +60 MW sur le réseau orbital, ou sur le réseau terrestre avec Faisceau d'énergie, sans Charge thermique |
| **Plateforme de défense** | Orbite | 150 Masse + 150 Mat. av. | 40 s | Tourelle laser, portée 10 |
| Merveille **Pare-soleil** | L1, emplacement central | 1500 Masse + 2000 Mat. av. + 1000 Calcul | 6 min | Refroidit le Climat de tous tant qu'il tient ; détruit, il provoque un choc de terminaison (réchauffement brutal sur 2 min) |
| **Chantier du Premier Pétale** | L1, un emplacement par joueur | Voir section 8 | 4 min | Projet de passage au type II |

Choix de carte : les merveilles climatiques profitent à tout le monde, y compris à l'adversaire ; c'est voulu, c'est le coût de la vertu.
Le Pare-soleil le pousse plus loin : celui qui l'a construit doit le défendre au milieu de la carte, et celui qui le détruit réchauffe tout le monde, lui compris.

---

## 3. Unités et triangle de contres

### Sur la carte terrestre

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
Les unités de l'âge 1 restent productibles et se battent contre celles de l'âge 2 : un adversaire resté à l'âge 1 est désavantagé, pas impuissant.

### Sur la carte orbitale

| Vaisseau | Coût | Rôle | Fort contre (x1,5) | Faible contre |
| --- | --- | --- | --- | --- |
| **Cargo** (ouvrier de l'orbite) | 40 Masse + 30 Mat. av. | Récolte le régolithe et les astéroïdes, construit et répare les bâtiments orbitaux | - | Tout ce qui tire |
| **Constellation** (relais, immobile en orbite basse) | Lancée depuis la Terre (le Lancement de satellite de l'âge 1), ou 40 Masse au Dock | Vision d'un sixième de la carte terrestre, +10 % Calcul | - | Chasseur orbital |
| **Chasseur orbital** | 60 Masse + 60 Mat. av. | Rapide et léger | Cargos, Constellations, Torpilleurs | Frégate laser |
| **Frégate laser** | 120 Masse + 120 Mat. av. | Ligne de bataille, défense rapprochée | Chasseurs | Torpilleur |
| **Torpilleur cinétique** | 100 Masse + 80 Mat. av. + 20 Calcul | Longue portée, lent | Frégates, bâtiments orbitaux | Chasseurs |
| **Remorqueur** (V2) | 60 Masse | Ramasse les débris et les rapporte en Matériaux avancés (les « Matériaux recyclés » de la maquette) | - | Tout ce qui tire |
| **Lance orbitale** (V2) | 120 Masse + 200 Mat. av. | Depuis l'orbite basse, une frappe de 600 dégâts sur un point de la carte terrestre toutes les 90 s | Bâtiments terrestres | Chasseur, Bouclier de ciel |

Triangle de l'orbite : **Chasseur > Torpilleur > Frégate > Chasseur**.
Les ordres sont ceux de l'âge 1 : sélection au cadre, clic droit pour aller, attaquer, récolter ou construire, attaque-déplacement, patrouille.

### Débris (syndrome de Kessler), sur la carte

- Chaque vaisseau ou bâtiment orbital détruit laisse un champ de débris là où il meurt : une entité neutre et visible, de quelques unités de rayon, qui abîme lentement tout ce qui la traverse ou y stationne.
- Les champs de l'orbite basse sont plus denses et durent plus longtemps : se battre près des Docks salit l'orbite de tout le monde, se battre près de la Lune ou à L1 beaucoup moins.
- Un compteur de débris (de 0 à 100, la somme des champs) s'affiche sur l'onglet de la carte et garde les seuils de la version 1 : à 60, les coûts orbitaux doublent pour tous.
- À 100, cascade (V2) : l'orbite basse devient un champ continu pendant 5 min, qui détruit tout ce qui s'y trouve sauf les Docks, qui perdent la moitié de leur coque ; on épargne les Docks pour qu'un compteur ne décide pas seul de la partie, comme les inondations épargnent le Centre de gouvernement.
- Le Remorqueur (V2) nettoie un champ et en rapporte des Matériaux avancés.

Une stratégie de terre brûlée en orbite reste possible, mais elle punit aussi son auteur.

### La Lune et l'hélium-3

- Les champs de régolithe sont des gisements finis, récoltés par les Cargos en navette vers la Base lunaire ou le Dock, comme les ouvriers de l'âge 1 vers leur dépôt.
- L'hélium-3 est le combustible des Étoiles captives au sol : sans lui, elles produisent moitié moins.
  L'orbite nourrit donc l'énergie de la Terre, et couper les navettes lunaires de l'adversaire affaiblit sa base terrestre.
- Le champ de la face cachée est plus riche et plus loin : c'est le gisement qu'on se dispute en milieu de partie.

### Le point L1

- Trois emplacements sur l'axe Terre-Lune, à égale distance des deux Docks : le Pare-soleil au centre, un chantier du Premier Pétale de chaque côté.
- Le passage au type II se joue donc au milieu de la carte, à portée de l'adversaire, comme le Centre spatial de l'âge 1 qu'on peut détruire pour arrêter le Projet planétaire.

---

## 4. Technologies clés (15)

Les techs marquées ⚖ sont des embranchements éthiques : prendre l'une verrouille l'autre pour la partie.

| Technologie | Coût | Effet |
| --- | --- | --- |
| **Fusion compacte** | 800 Calcul | Débloque l'Étoile captive |
| **Supraconducteurs ambiants** | 600 Calcul | -25 % entretien Énergie de tous les bâtiments |
| **Nanofabrication** | 700 Calcul | Débloque la Nanofabrique |
| **Calcul réversible** | 900 Calcul | -50 % Charge thermique des Centres de données |
| **Mines d'astéroïdes** | 1200 Calcul + 200 Masse | Cargos +50 % sur les astéroïdes de la carte orbitale, sans toucher au sol |
| **Faisceau d'énergie** | 800 Calcul + 100 Masse | Les Centrales solaires orbitales alimentent le réseau terrestre, sans Charge thermique |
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

Phase 1 réalisée le 12/12/2026 (décisions d'Hugo du 12/12 : investissement cher, proche du réacteur à fusion, Datacité renommée Centre de données, course à l'IA qui distingue les nations, robots tueurs qui changent la guerre).
Les chiffres de vérité sont dans `src/Sim/Content/GameContent.ArtificialIntelligence.cs` (`AiRules`) ; la règle dans `src/Sim/Simulation.ArtificialIntelligence.cs`.
La phase 2 (la dérive en faction hostile, plus bas) est construite depuis le 12/12/2026.

### Centre de données et Programme d'IA

- Le **Centre de données** (ex-Datacité, clé `datacenter`) se bâtit dès l'âge 1, sur la deuxième page de la grille des ouvriers.
  Il coûte 400 Matériaux et 800 Crédits (1 200, contre 1 600 pour la Fusion compacte et sa première centrale), consomme 50 MW et donne 60 Calcul par minute.
  C'est le même bâtiment qu'avant : ses améliorations d'âge 2 restent d'âge 2, et le Calcul paie toujours le Premier Pétale et les Torpilleurs.
- Le **Programme d'IA** (bouton à gauche, ou A sur la grille du Centre de données) prend chaque minute jusqu'à un rythme choisi (0, 30, 60, 120 ou 240 Calcul) dans le stock : ce Calcul est dépensé.
- Un curseur en cinq crans répartit ce Calcul entre **capacité** (les niveaux) et **alignement** (la sûreté) : 0, 25, 50, 75 ou 100 % à la capacité, 75 % au départ.

### Niveaux

| Niveau | Nom | Capacité cumulée | Effet |
| --- | --- | --- | --- |
| 1 | Outils | 150 | Recherche +10 %, Centres d'affaires +10 % |
| 2 | Agents | 600 | Les ouvriers inactifs se remettent seuls au travail (chantier proche, sinon ressource), collecte +5 % ; débloque l'Essaim de drones autonomes |
| 3 | IA générale | 1 500 | Recherche +20 %, construction +15 % ; débloque le Robot de combat et le choix ⚖ IA alignée ou débridée |
| 4 | Superintelligence | 3 500, et le choix fait | Alignée (et alignement d'au moins 50) : unités et bâtiments -10 %, Cohésion +5. Débridée : production des unités +25 %, recherche +20 %, Cohésion -5 |

Avec un Centre de données à plein, tout à la capacité : Outils vers 2 min 30, Agents 10, IA générale 25, Superintelligence 58 ; chaque Centre de plus divise ces temps.

### Jauge d'alignement (0 à 100)

- Jauge = 100 x 2 x alignement / (capacité + 2 x alignement) : un quart du Calcul à la sûreté donne 40, la moitié 67 ; 100 tant que rien n'est investi.
- **IA alignée** (vertueuse, 300 Crédits et 200 Calcul, 60 s) : l'alignement pèse 4 au lieu de 2, Cohésion +3.
- **IA débridée** (prédatrice, 200 Crédits, 30 s) : capacité +50 %, Essaims et Robots +15 % de dégâts, Cohésion -4, jauge plafonnée à 40.
- Dès le niveau Agents, sous 40 d'alignement, la population craint son IA : un point de Cohésion perdu par tranche de 10 manquants (4 au plus) ; le curseur par défaut tient la jauge à 40.

### Unités de l'IA : la guerre change

Formées au Complexe industriel, elles reçoivent ses paliers d'armée ; elles n'ont ni moral (aucun bonus de défense du territoire) ni infirmier.

| Unité | Coût | Rôle | Ses contres |
| --- | --- | --- | --- |
| Essaim de drones autonomes (Agents) | 30 Mat., 20 Cr., 10 Calcul, 1 population | Volant, rapide, harcèle ouvriers, tireurs d'élite, drones et artillerie | Brouillage, infanterie, éclaireurs |
| Robot de combat (IA générale) | 180 Mat., 100 Cr., 50 Calcul, 2 pop. | Machine lourde, réparée par les ouvriers, bat l'infanterie et tient tête aux blindés | Drones d'attaque, brouillage |

Le **brouillage** : la Batterie antiaérienne brouille les unités autonomes ennemies à 6 cases.
Un Essaim brouillé perd 25 % de sa vie par seconde ; un Robot brouillé ne tire plus qu'à 30 %.
Banc à coût égal (le Calcul compté double) : la batterie bat l'Essaim à 9,8 contre 1, l'éclaireur à 1,2, l'infanterie à 1,15 ; le drone d'attaque bat le Robot à 2,3 ; l'Essaim bat les tireurs d'élite à 2,2 et l'artillerie largement.

### Course à l'IA des nations

Chaque nation a deux leviers légers, en pour cent : capacité et alignement de son Calcul investi.
États-Unis +20 / 0, Chine +15 / 0, Arabie saoudite +15 / -5, Corée du Sud +10 / +5, Japon +10 / +10, Russie +10 / -10, France +5 / +20, Inde +5 / +10, Nigeria +5 / +5, Brésil 0 / +15.

### Dérive (phase 2, réalisée le 12/12/2026)

Règle dans `src/Sim/Simulation.AiDrift.cs`, chiffres dans `AiRules` (section « drift »).
L'ancienne version (une chance de dérive tirée toutes les 2 min) est remplacée par un risque sans hasard : une dérive ne doit jamais être une loterie qui décide la partie.

- Seule l'**IA débridée** y est exposée ; une IA alignée, ou sans choix, jamais.
- Chaque seconde, tant que l'Alignement est sous **35** et qu'un Centre de données achevé fait tourner l'IA, le risque monte d'un centième de point par point manquant (deux fois plus vite pour une superintelligence) ; sinon il redescend de 0,2 point par seconde.
  Tout à la capacité (jauge vers 0) : dérive en 5 min environ ; curseur par défaut (jauge vers 31) : plus d'une demi-heure ; moitié à l'alignement : jamais, la jauge débridée tient son plafond de 40.
- Alerte à **50 %**, avec le temps restant ; le panneau du Programme d'IA montre le risque, le temps restant à ce rythme et les parades.
- À **100 %**, l'IA s'échappe : une unité autonome sur deux du créateur (Essaims, Robots, dans l'ordre des Id) passe à l'**IA rebelle**, et 4 Essaims sortent de chacun de ses Centres de données (3 au plus), plus un Robot chacun pour une superintelligence. Le risque repart de zéro.
- L'IA rebelle est une faction de la simulation, pas un joueur : ses unités ont un propriétaire négatif (« IA rebelle du joueur k »), ennemi de tous les joueurs, hors population et entretien. Elles vont au plus près de leur créateur d'abord (attaque en mouvement), puis de n'importe qui quand il n'a plus rien sur la carte. Couleur vert acide, qu'aucun siège ne porte. Une IA rebelle voit les unités camouflées, comme une IA qui lit tous les capteurs.
- Parades : remonter l'alignement (le risque cesse de monter dès 35), détruire ses Centres de données (Suppr, le risque redescend), le brouillage des Batteries antiaériennes (qui abat les Essaims rebelles comme ceux d'un ennemi).
- Bots : Difficile et Extrême gardent un quart du Calcul à la sûreté avant le choix et la moitié après (jauge tenue à 40), tout à l'alignement si elle passe sous la ligne, et détruisent leurs Centres de données à 85 % en dernier recours, sans les rebâtir tant que le risque n'est pas retombé à zéro ; Normal tourne tout à l'alignement à 40 % de risque, Facile à 70 %, Très facile jamais. Tous voient les unités rebelles comme des ennemis et défendent leur base.
- Non retenus pour l'instant : la prise d'un Centre de données par l'IA (un bâtiment sans joueur aurait demandé de revoir toute l'économie), la négociation (500 Calcul par minute), les Droits des esprits.

L'IA ennemie (l'adversaire solo) obéit aux mêmes règles : elle peut perdre le contrôle de sa propre IA, ce qui donne au joueur une fenêtre d'attaque.

---

## 8. Passage au type II (âge 3, « Civilisation stellaire »)

Conditions cumulatives :
1. Indice Kardashev 1.00 (40 000 MW, les deux cartes additionnées) tenu 3 min : la maîtrise de toute l'énergie planétaire.
2. Merveille Fil d'Horizon construite (ou 4 Pas de tir en remplacement, à coût x2).
3. 500 Masse orbitale en stock.
4. Technologie Voile solaire et statites.
5. Projet **Premier Pétale** : envoyer le premier collecteur d'un essaim de Dyson vers le Soleil depuis son chantier à L1 ; 3000 Mat. av. + 1500 Calcul, 4 min, visible de l'adversaire, qui l'annule en détruisant le chantier.

Dans une partie limitée à l'âge 2, le Premier Pétale achevé est une victoire ; sinon, il ouvre la carte du système solaire au joueur, comme le Projet planétaire ouvre l'orbite.

Deux portes selon l'éthique :
- **Porte de l'équilibre** : Climat sous +2.5 °C et Cohésion au moins 50 : le passage coûte le prix ci-dessus et l'âge 3 démarre avec un bonus « Terre-jardin » (+20 % Nourriture permanent).
- **Porte de la fuite en avant** : sinon, passage possible, mais +50 % de coût et la Terre reste en déclin pendant l'âge 3 ; on gagne en partant, pas en réparant.
  Comme la Terre reste une carte jouable, ce déclin se voit et se subit sur la carte terrestre, pas dans un chiffre résumé.

---

## 9. Découpage MVP, V2, plus tard

| Périmètre | Contenu |
| --- | --- |
| **MVP de l'âge 2** | Les deux cartes vivantes et la bascule de l'une à l'autre ; l'ouverture de l'orbite par le Projet planétaire ; l'élimination sur toutes les cartes. Sur Terre : Étoile captive, Datacité, Nanofabrique, Pas de tir, Station climatique, Fil d'Horizon ; Exo-fantassin, Essaim, Marcheur lourd, Ingénieur. En orbite : Dock, Base lunaire, Centrale solaire orbitale ; Cargo, Constellation, Chasseur, Frégate, Torpilleur ; hélium-3 ; champs de débris et compteur, sans cascade ; L1 et le Premier Pétale. Module de station et Capsule de retour (revenir sur une carte perdue). Ressources : Calcul, Matériaux avancés, Masse orbitale, Hélium-3, Charge thermique. 8 techs dont 3 embranchements ⚖ ; 4 génies (USA, Chine, France, Brésil) ; IA en niveaux et dérive simple |
| **V2** | Pare-soleil ; cascade de Kessler et Remorqueur ; frappes d'une carte à l'autre (Lance orbitale, Bouclier de ciel) ; Atterrisseur (débarquer des unités d'une carte à l'autre) ; Arcologie, Réserve, Brouilleur, Lanceur hypersonique ; Arche des vivants ; les 9 génies et la fuite des cerveaux ; réfugiés climatiques ; Droits des esprits ; IA dérivée en vraie troisième faction |
| **Plus tard** | Diplomatie entre plusieurs pays ; traités internationaux votés à l'ONU fictive ; espionnage industriel. Mars et la ceinture ne sont plus des mini-cartes annexes de l'âge 2 : ce sont des sites de la carte du système solaire, à l'âge 3 |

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
