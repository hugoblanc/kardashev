# Âge 3 - « Civilisation stellaire » (Kardashev type II)

Document de game design, version 1, 8 décembre 2026.
Il part de `design-age3-4-stellaire-galactique.md` (section 1) et l'adapte aux décisions d'Hugo prises depuis : un plateau RTS vu du dessus par âge, les cartes précédentes restent jouables, il faut battre une civilisation sur toutes ses cartes pour l'éliminer (`GDD.md`, section 4 et arbitrages 13 à 18).
Il reprend aussi les leçons de l'âge 2 (`critique-gameplay-age2.md`, `critique-code-age2.md`) : le joueur coincé sur une carte sans revenu, la merveille qui décide presque toutes les parties à plus de deux, le guide qui ne dit pas quoi construire.
L'implémentation est découpée dans `plan-technique-age3.md`.
Tous les chiffres sont provisoires : ils seront recalés en headless, comme l'économie de l'âge 2 l'a été au lot 6a.

Fantasme de l'âge : la Terre ne suffit plus, on va chercher l'énergie à la source.
On entoure le Soleil d'un essaim de capteurs, on se dispute la ceinture d'astéroïdes et les lunes de Jupiter, et on prépare le premier voyage vers une autre étoile.

## En bref

- **Une troisième carte, le système solaire intérieur**, environ 240 x 240 cases, Soleil au centre, planètes immobiles comme dans la maquette (`rapport-maquette-espace.md`, captures `espace-plateau-01` à `04`).
- **On y entre par le Premier Pétale** : dans une partie dont l'âge maximal est 3, le Pétale achevé et tenu ouvre le système au lieu de gagner, comme le Projet planétaire ouvre l'orbite.
- **Une seule ressource nouvelle, le Flux** : la lumière captée par les Segments d'essaim, qui sont des bâtiments posés sur un anneau autour du Soleil.
  Matériaux avancés (ceinture), Hélium-3 (Jupiter) et Calcul sont repris de l'âge 2.
- **Six unités**, dont un triangle Corvette > Nuée > Frégate > Corvette, un pillard rapide qui va plus vite près du Soleil et une unité de siège.
- **Six bâtiments à deux ou trois améliorations chacun**, à la manière de l'âge 1 : une neutre, puis un choix exclusif vertueux ou prédateur.
- **Victoire de l'âge 3** : conquête sur toutes les cartes, ou la merveille du Grand Faisceau, qui lance la première sonde vers une autre étoile après un décompte vu de tous.
- **Retours d'une carte perdue** par une chaîne Terre, orbite, système : chaque carte sait renvoyer vers la précédente et la suivante.
  Dans le système, la Forge stellaire donne un petit débit de Flux qui paie toujours la Navette de retour ; le cas de l'orbite reste la décision 51 de l'âge 2.

Version 2 du même jour, après la revue adverse `_sessions/2026-12-07-rts-futuriste-mvp/revue-plan-age3.md` : la liste des changements est en tête de `plan-technique-age3.md`.

Version 3 du même jour : plateau validé par Hugo sur les captures de la maquette, avec deux ajustements (duel symétrique par demi-tour, 20 emplacements de Segment par joueur) ; les rayons de la section 1.1 sont ceux de la carte du lot 3 (`src/Sim/World/SolarMapGenerator.cs`).

Version 4, lot E1 (9 décembre 2026) : la carte est tirée de la graine de la partie et sa taille suit celle de la Terre choisie au menu (240, 304, 368 ou 464 cases de côté).
Planètes, géantes, lunes et ceinture changent de place et de taille d'une graine à l'autre ; l'équité vient de la rotation des sièges (chaque secteur est l'image d'un autre) et se mesure avec `--fairness --max-age 3`.
Plus de zones colorées, d'emplacements de Segment ni de noms de planètes : Segments et Grand Faisceau se posent où l'on veut dans le disque de captage (rayon 15 à 32 en duel, plus large avec chaque joueur), à 2 cases au moins de tout autre Segment.
Un Segment rend de 150 % de son Flux au bord intérieur à 60 % au bord extérieur.
Chaque joueur arrive sur sa propre zone éloignée, cachée par le brouillard ; sa Forge tire sur les ennemis à portée (décision 79) et forme une Sonde, rapide et sans arme, pour explorer.
Toute ancre tire, celle d'arrivée comme une Forge bâtie plus tard (le Dock en orbite de même) : une Forge d'expansion est donc aussi une tourelle, à confirmer par Hugo.
Les lignes du tableau ci-dessous qui parlent d'arcs, d'emplacements et de noms décrivent la carte fixe des versions 1 à 3.

## 1. La carte du système solaire

### 1.1 Le plateau

Plateau d'environ 240 x 240 cases, vu du dessus avec la caméra RTS du jeu, comme le `SolarBoard` de la maquette (`game/prototypes/space/Boards/SolarBoard.cs`).
Rien ne tourne : les planètes sont des obstacles et des gisements fixes, les orbites sont des zones dessinées, comme à l'âge 2.

| Zone | Où (rayon depuis le Soleil, en cases) | Rôle |
| --- | --- | --- |
| Soleil | Centre, rayon 12, infranchissable | Le moteur de l'âge, décor central |
| Anneau de captage | 16 à 32 | Seule zone où l'on peut poser des Segments d'essaim, sur des emplacements de 2 x 2 cases marqués au nom de chaque joueur : 20 par joueur (décision d'Hugo du 8 décembre 2026), en nombre égal pour tous, sur cinq rangées au milieu de son arc ; à 8 joueurs, ils tiennent avec le Grand Faisceau et un passage libre entre deux arcs |
| Secteur de départ | Autour de 42, dans le prolongement de son arc de l'anneau | La Forge stellaire du joueur (ancre de la carte) et la place pour bâtir |
| Planète rocheuse contestée | 56 (rayon 3), une dans chaque écart entre deux secteurs voisins | Gisements riches de Matériaux avancés ; la première dispute de la carte |
| Ceinture d'astéroïdes | Anneau 70 à 80, gisements à 75 | Nombreux petits gisements de Matériaux avancés, répartis à égalité entre les secteurs : trois groupes de trois devant chaque secteur |
| Géante gazeuse et ses lunes | Centre à 95, rayon 7, deux lunes à 10 cases de son centre, une du côté de chaque voisin ; une dans chaque écart entre deux secteurs voisins | Gisements d'Hélium-3 (écopage), loin et exposés : la dispute de milieu de partie ; rien au-delà de 105 cases du centre, à au moins 15 cases du bord du plateau |
| Emplacement du Grand Faisceau | Sur l'anneau de captage (rayon 29), un par joueur (4 x 4 cases), au bord de son arc tourné vers le voisin ennemi ; un joueur entouré de deux alliés (au milieu de son équipe en 3v3 ou 4v4) n'a pas de voisin ennemi : son emplacement est au bord tourné vers le voisin suivant, à confirmer par Hugo avec la question 3 | Là où se bâtit la merveille (section 6), à portée d'un ennemi, pas d'un allié |
| Terre | Sur l'orbite terrestre (rayon 44), décor | Ni obstacle ni gisement ; on change de carte par F6 et les onglets, comme à l'âge 2 (le raccord par double-clic de la maquette n'est pas dans le MVP) |

### 1.2 Symétrie et nombre de joueurs

- **Duel** : la carte est symétrique par demi-tour autour du Soleil, case pour case, un joueur au nord, l'autre au sud (décision d'Hugo du 8 décembre 2026, au lieu du miroir de la maquette).
  Les deux écarts sont à l'est et à l'ouest, et chacun porte une planète rocheuse et une géante gazeuse (Mars et Jupiter à l'est, Vénus et Saturne à l'ouest).
  Chaque Grand Faisceau est au bord de l'arc qui suit dans le sens horaire : celui du nord à l'est, celui du sud à l'ouest, de part et d'autre du Soleil et non collés comme dans la maquette.
  Le duel est l'anneau à deux joueurs : un seul générateur de 2 à 8.
- **De 3 à 8 joueurs** : un anneau symétrique par rotation, comme l'orbite de l'âge 2 (`OrbitMapGenerator.GenerateRing`).
  Chaque joueur a son arc de l'anneau de captage et son secteur ; chaque écart entre deux secteurs voisins porte une planète rocheuse (à 56 cases du Soleil) et une géante gazeuse (rayon 95), nommées dans l'ordre (Mercure, Mars, Cérès, Vénus pour les rocheuses ; Jupiter, Saturne, Uranus, Neptune pour les géantes).
  Une alternance d'un seul type par écart casserait la symétrie avec un nombre impair de joueurs : à 3, un joueur aurait deux rocheuses et aucun Hélium-3 proche.
  Les alliés sont dans des secteurs voisins, comme sur Terre et en orbite ; en 2v2, l'écart entre deux alliés n'est donc pas disputé, seuls les écarts face aux ennemis le sont.
- La Terre ne donne rien et ne bloque rien : elle est un repère et une porte, pas une position, et ne casse donc pas la symétrie.
  Écart assumé avec l'astronomie : il y a autant de planètes que de paires de voisins, et leurs rayons sont ceux qui rendent le plateau jouable, pas ceux du vrai système solaire (même choix que Sins of a Solar Empire).

### 1.3 Pourquoi le départ est sur l'anneau, pas sur une planète

Dans la maquette, chaque pays tenait des planètes (la Terre et Mars contre Vénus et Jupiter).
Tous les pays viennent pourtant de la même Terre, et une planète par pays ne se répartit pas à égalité entre 2 et 8 joueurs.
Le départ sur l'anneau de captage dit ce que fait la civilisation à cet âge (bâtir l'essaim de Dyson) et se découpe naturellement en secteurs égaux.
Les planètes deviennent ce qu'on se dispute, comme la Lune et L1 à l'âge 2.

## 2. Entrer dans le système, et ce qui passe d'une carte à l'autre

### 2.1 Entrer

- Dans une partie dont l'âge maximal est 3, le Premier Pétale garde son chantier à L1, son décompte de 4 minutes et le droit de l'adversaire de le détruire.
  Au bout du décompte, il ne gagne plus : il ouvre le système solaire au joueur.
- Sa Forge stellaire apparaît, achevée, dans son secteur, avec deux Essaims de construction et un stock de départ (300 Flux, 200 Matériaux avancés).
- Le Pétale reste debout en orbite, sans autre effet : le détruire ensuite ne ferme pas le système.
- Dans une partie limitée à l'âge 2, rien ne change : le Pétale gagne.
- Un joueur qui n'a pas achevé son Pétale n'est pas sur la carte du système et rien ne peut l'y atteindre ; il continue sur Terre et en orbite.
  Le premier arrivé a le système pour lui quelques minutes, comme le premier arrivé en orbite : à mesurer en playtest.
  Il ne doit pas pouvoir gagner par le Grand Faisceau sans riposte possible : voir la règle de décompte proposée à la section 6.2.

### 2.2 Tenir, perdre, revenir

- L'ancre du système est la **Forge stellaire** ; celles des autres cartes ne changent pas (Centre de gouvernement, Dock orbital).
- Perdre sa dernière Forge détruit tout ce qu'on a dans le système, comme sur les autres cartes.
- Un joueur est éliminé quand il ne tient plus aucune des trois cartes.
- Les retours suivent la chaîne Terre, orbite, système : chaque carte renvoie vers ses voisines.

| Retour | Produit à | Arrive | Payé en | Condition |
| --- | --- | --- | --- | --- |
| Module de station (existe) | Pas de tir, Terre | Dock orbital, orbite | Matériaux avancés, Masse orbitale | Projet planétaire achevé |
| Capsule de retour (existe) | Dock orbital | Chantier de Centre de gouvernement et 3 Ouvriers, Terre | Matériaux avancés, Hélium-3 | Projet planétaire achevé |
| Graine d'essaim (nouveau) | Dock orbital | Forge stellaire avec deux Essaims de construction et un stock (150 Flux, 200 Matériaux avancés), système | Matériaux avancés, Masse orbitale, Calcul (400, 400 et 200 depuis le lot 6a, environ les deux tiers de ce qu'elle rapporte, comme le Module de station ; 2 minutes) | Pétale achevé |
| Navette de retour (nouveau) | Forge stellaire | Dock orbital, orbite | 150 Flux, rien d'autre (1 minute de production) | Pétale achevé |

- Chaque arrivée garde le bouclier de 90 secondes de l'âge 2 (`Simulation.ArrivalShield.cs`), qui tombe au premier tir du protégé.
- La partie peut toujours finir : celui qui a atteint l'âge le plus haut a toujours un chemin vers chaque carte tenue par l'autre, en descendant d'une carte à la fois.
- Leçon de l'âge 2 (joueur coincé en orbite, `critique-gameplay-age2.md`, section 5.2 ; décision 51) : aucun retour du système ne dépend d'un gisement fini.
  - La Forge stellaire donne 30 Flux par minute, comme le Centre de gouvernement donne 1 Crédit par seconde ; la Navette se paie en Flux seul, donc une Forge seule, sans stock, la paie en cinq minutes.
  - L'Essaim de construction se paie sans Flux : un joueur dont les Segments sont rasés rebâtit un Essaim, puis un Segment, avec ses Matériaux avancés.
  - La Graine livre la Forge avec deux Essaims et un stock : revenir dans le système sert à quelque chose, même à 0 Flux.
- Reste ouvert : un joueur réduit à une Forge, sans Matériaux avancés ni Essaim, peut partir par la Navette mais ne rebâtit rien sur place (question 9).

### 2.3 Ce qui passe d'une carte à l'autre

| Flux | Sens | Comment |
| --- | --- | --- |
| Stocks | Toutes les cartes | Trésorerie nationale, comme à l'âge 2 (GDD, arbitrage 18) : un Flux gagné dans le système se dépense aussi sur Terre ou en orbite, mais rien hors du système ne le produit |
| Calcul | Terre vers système | Les Centres de données de la Terre restent la source principale ; le Substrat de calcul du système en ajoute |
| Masse orbitale | Terre vers orbite et système | Produite sur Terre au Pas de tir ; le Module de station et la flotte orbitale en consomment déjà, la Graine d'essaim aussi : la porte du système passe par la Terre et l'orbite |
| Lumière | Système, entre joueurs | Le Rideau de lumière (amélioration prédatrice des Segments, section 4) fait de l'ombre aux Segments des autres joueurs : leur Flux -10 %, comme le Climat qui se partage |
| Cohésion, Climat, génies, technologies | Toutes les cartes | État national ou partagé, inchangé |
| Indice Kardashev | Toutes les cartes | La part du Soleil captée s'ajoute aux MW des autres cartes (section 3.2) |

Pas d'unité qui change de carte dans le MVP : les seuls passages sont les retours ci-dessus, qui apparaissent sur l'autre carte à la fin de leur production.
Le vrai voyage, avec un trajet visible et interceptable entre deux cartes, reste en V2.

## 3. Ressources

### 3.1 Les stocks de l'âge

| Ressource | Nouvelle ? | Où on la gagne dans le système | À quoi elle sert |
| --- | --- | --- | --- |
| **Flux** | Oui | Segments d'essaim, sur l'anneau de captage (60 par minute chacun) ; la Forge stellaire (30 par minute) | Presque tout dans le système, sauf l'Essaim de construction ; la Navette de retour ; le Lance-faisceau en consomme pour tirer |
| Matériaux avancés | Non (âge 2) | Ceinture d'astéroïdes et planètes rocheuses, par les Essaims de construction | Coques, bâtiments |
| Hélium-3 | Non (âge 2) | Écopage autour des géantes gazeuses | Frégates, Remorqueurs ; toujours le combustible des Étoiles captives sur Terre |
| Calcul | Non (âge 2) | Substrat de calcul, et les Centres de données de la Terre | Nuées de drones, améliorations, merveille |

Un seul stock nouveau, parce qu'ajouter un champ à `Cost` touche tout (affichage, budgets des bots, empreinte) : l'âge 2 en a ajouté quatre et c'était déjà le lot le plus large.
Les Matériaux avancés et l'Hélium-3 de l'âge 2 trouvent dans le système leurs gisements riches : la ceinture et Jupiter remplacent les astéroïdes et le régolithe de l'orbite, qui s'épuisent vers la 25e minute.

### 3.2 La part du Soleil captée, jauge de l'âge

- Chaque Segment d'essaim debout capte 1 % de la lumière du Soleil ; la barre du haut affiche la part du joueur dans le système (« Soleil capté : 12 % »).
  On n'affiche jamais le total de tous les joueurs, qui dépasserait 100 % à 8 joueurs (8 x 20 Segments).
- L'indice Kardashev compte enfin les cartes au-delà de la Terre : la part captée vaut 1 % de 3,8 x 10^26 W par Segment.
  Un seul Segment pèse huit ordres de grandeur de plus que toute la Terre (10^16 W), donc l'indice se calcule depuis les Segments seuls dès qu'il y en a un.
  Avec 1 Segment, l'indice passe à environ 1,86 ; avec 20, à environ 1,99 ; avec 27, il franchit 2,00, le type II au sens de Sagan (10^26 W).
  Le prérequis du Grand Faisceau (20 Segments, section 6.2) tombe donc juste sous le type II : à recaler pour qu'il coïncide si Hugo préfère une merveille qui dise « type II atteint ».
- Cela règle au passage le constat de l'âge 2 « l'indice reste à 0,80 après le type I » pour ce qui est de l'âge 3 ; l'affichage de l'âge 2 reste une décision à part (`decisions-reveil.md`, point 53).

## 4. Bâtiments et améliorations

Chaque bâtiment, sauf la merveille, propose deux ou trois améliorations achetées sur le bâtiment et valables pour tous ceux du joueur, comme à l'âge 1 (`GameContent.Upgrades.cs`) et à l'âge 2 (`GameContent.Age2Techs.cs`) : une neutre, puis un choix exclusif entre une vertueuse (Cohésion +2 à +4, gain plus lent) et une prédatrice (gain plus fort et immédiat, Cohésion -3 à -6, parfois un coût pour les autres).

| Bâtiment | Coût provisoire | Rôle | Neutre | Vertueuse | Prédatrice |
| --- | --- | --- | --- | --- | --- |
| **Forge stellaire** (ancre) | Posée par le Pétale ; 300 Mat. av. + 700 Flux pour une seconde (600 + 400 avant le lot 10) | Dépôt de tout, produit Essaims de construction et Navette de retour, +30 Flux/min, +10 de population (seule source de population du système, comme le Dock orbital) | Fonderie autonome : Essaims +20 % de récolte | Recyclage intégral : Essaims -20 % de coût, Cohésion +3 | Main-d'oeuvre jetable : Essaims -40 % de coût et -30 % de PV, Cohésion -4 |
| **Segment d'essaim** | 150 Mat. av. | Sur ses emplacements de l'anneau de captage seulement (2 x 2 cases) : +60 Flux/min, +1 % de Soleil capté ; peu de PV, c'est la cible des Voiles | Miroirs autonettoyants : +20 % de Flux | Orbites inclinées : +10 % de Flux, Cohésion +1 par 5 Segments (au plus +4) | Rideau de lumière : +40 % de Flux, mais le Flux des Segments de tous les autres joueurs -10 %, Cohésion -5 |
| **Chantier stellaire** | 150 Mat. av. + 350 Flux (300 + 200 avant le lot 10) | Produit les vaisseaux de guerre | Coques modulaires : production -20 % de temps | Équipages volontaires : vaisseaux +15 % de PV, Cohésion +2 | Pilotes sous contrat : vaisseaux -25 % de coût, Cohésion -4 |
| **Station d'écopage** | 100 Mat. av. + 200 Flux | Près d'une géante gazeuse : dépôt d'Hélium-3 | Écopes renforcées : +25 % de récolte d'Hélium-3 | Quotas d'écopage : vos Essaims épuisent les gisements d'Hélium-3 30 % moins vite (le gisement, partagé, dure plus longtemps pour tous), Cohésion +2 | Écopage profond : +50 % de récolte, Cohésion -3 |
| **Substrat de calcul** | 125 Mat. av. + 275 Flux | +60 Calcul/min, consomme 30 Flux/min | Radiateurs à gouttelettes : +30 % de Calcul | Esprits citoyens : +10 % de Calcul, Cohésion +4 | Copies servantes : Calcul x2, Cohésion -6 (et donc grèves plus probables) |
| **Lance-faisceau** (défense) | 125 Mat. av. + 275 Flux | Tourelle à longue portée (14), 1 Flux par tir | Optique adaptative : portée +20 % | Pointage fin : dégâts +25 % contre les vaisseaux | - |
| **Grand Faisceau** (merveille) | Voir section 6 | Victoire de l'âge 3 | - | - | - |

Le Rideau de lumière est le dilemme de l'âge, version RTS de « l'ombre de l'essaim » du rapport des âges 3-4 : celui qui le prend gagne seul, tous les autres paient en Flux, comme le Climat.
La première version baissait les Fermes de la Terre ; la revue a relevé qu'aucun coût des âges 2 et 3 n'utilise la Nourriture, donc que l'ombre ne coûtait presque rien (inférence à vérifier en headless au lot 10).
L'ombre porte donc sur le Flux, là où elle se voit et coûte ; un seul Rideau suffit, plusieurs ne se cumulent pas.
Ces effets demandent des mécanismes absents du code (prix par joueur, PV en pourcentage, portée des tourelles, épuisement des gisements, bonus d'un bâtiment contre une classe) : ils arrivent dans un lot dédié du plan (lot 6p).
Le Lance-faisceau n'a que deux améliorations neutres : une défense n'a pas de voie éthique naturelle, et la règle d'Hugo est « 2 à 3 ».

## 5. Unités et triangle de contres

| Unité | Coût provisoire | Population | Rôle | Fort contre (x1,5 à x2) | Faible contre |
| --- | --- | --- | --- | --- | --- |
| **Essaim de construction** (ouvrier) | 60 Mat. av. | 1 | Récolte astéroïdes et Hélium-3, construit et répare | - | Tout ce qui tire, surtout la Voile |
| **Corvette à laser** | 40 Mat. av. + 100 Flux | 1 | Rapide, légère | Nuée de drones | Frégate |
| **Nuée de drones** | 30 Mat. av. + 30 Flux + 40 Calcul | 2 | Saturation, une seule unité à l'écran | Frégate | Corvette |
| **Frégate à bouclier de glace** | 90 Mat. av. + 60 Flux + 60 Hélium-3 | 2 | Ligne de bataille, encaisse | Corvette | Nuée |
| **Voile photonique** | 25 Mat. av. + 105 Flux | 1 | Pillard ; +50 % de vitesse à moins de 60 cases du Soleil | Essaims de construction ; rase les Segments parce qu'ils ont peu de PV, sans bonus contre les bâtiments | Tout vaisseau de guerre |
| **Remorqueur d'astéroïdes** (siège) | 120 Mat. av. + 80 Flux + 100 Hélium-3 | 3 | Lent, lance des astéroïdes à longue portée | Bâtiments (x3) | Corvette |

Prix du lot 10 : la moitié des Matériaux avancés passée en Flux, à prix total égal, pour que le Flux des Segments serve.
La population vient des Forges seules (+10 chacune), comme le Dock orbital en orbite ; les valeurs se recalent en headless.

- Triangle principal : **Corvette > Nuée > Frégate > Corvette**, sur le modèle de l'orbite (Chasseur > Torpilleur > Frégate > Chasseur), avec les mêmes écarts marqués que ceux gardés à l'âge 2 (`decisions-reveil.md`, point 45) pour que les contres se voient.
- La Voile est la lumière comme arme : elle traverse l'anneau de captage à toute vitesse pour raser les Segments ; on la contre en laissant quelques Corvettes sur l'anneau.
- Le Remorqueur est ce qui finit une partie : une Forge stellaire a beaucoup de PV, les vaisseaux de ligne la grignotent, le Remorqueur l'abat.
- Les ordres sont ceux de l'âge 1 : sélection au cadre, clic droit, attaque-déplacement, patrouille, file d'ordres.
- Pas de retard des ordres ni de portée de commandement dans le MVP (GDD, arbitrage 16) : la portée de commandement des Relais est en V2, sous réserve d'Hugo (section 9).

## 6. Victoire de l'âge 3 : conquête ou Grand Faisceau

### 6.1 Conquête

Inchangée : éliminer chaque adversaire sur chacune de ses cartes (Centre de gouvernement, Dock orbital, Forge stellaire).

### 6.2 Le Grand Faisceau

Merveille : un laser géant alimenté par l'essaim pousse une sonde à voile vers une autre étoile.
C'est la passerelle naturelle vers l'âge 4, la galaxie.

- **Prérequis** : 20 % du Soleil capté (20 Segments debout) au moment de poser le chantier.
- **Emplacement** : celui du joueur, au bord de son arc de l'anneau de captage tourné vers le voisin ennemi, pour qu'il soit à portée d'un ennemi et pas seulement d'un allié en équipes.
- **Coût selon la voie**, choisie automatiquement au lancement, comme les deux voies du Projet planétaire :
  - Voie de l'Arche : Cohésion au moins 50 et aucun Rideau de lumière ; 1 500 Mat. av. + 2 000 Flux + 600 Calcul.
  - Voie de la Conquête : sinon, +50 %.
- **Décompte** : une fois achevé, 5 minutes, vues de tous ; détruire le Grand Faisceau annule tout, à rebâtir au prix plein.
- **Leçon de l'âge 2** (le Pétale décide 28 parties sur 30 en 2v2) : la revue a montré que l'alerte dès le chantier existe déjà pour le Pétale (`AnnouncePetalSite`) et que ces 28 parties ont été jouées avec elle.
  La cause instruite par `critique-gameplay-age2.md` (section 5.1) est que les autres ont déjà perdu la Terre quand le dernier joueur entier pose sa merveille : la conquête est trop longue, pas la merveille trop rapide.
  Une minute de plus par équipe adverse ne change pas le vainqueur, et la Forge stellaire, troisième ancre à abattre, allonge encore la conquête.
  À l'âge 3 s'ajoute un verrou : un adversaire qui n'a pas achevé son Pétale n'entre pas dans le système et ne peut pas toucher le Grand Faisceau.
- **Règle proposée, à soumettre à Hugo avec la décision 52** : le décompte ne court que si le joueur tient toutes les cartes où il est entré (Centre de gouvernement, Dock orbital, Forge stellaire debout).
  On peut alors l'arrêter depuis la Terre ou l'orbite, sans entrer dans le système ; le décompte reprend où il en était quand le joueur retrouve toutes ses cartes.
  L'alerte dès le chantier est gardée ; l'allongement par équipe adverse est retiré de la proposition.
- **Mesure** : le lot 10 du plan mesure la part des fins par merveille et, pour chacune, si le poseur menait déjà nettement au début du chantier ; s'il menait, la merveille n'est pas le problème.
- Dans une partie limitée à l'âge 3, le décompte achevé gagne ; le jour où l'âge 4 existe, il ouvrira le bras galactique.

## 7. Axe éthique

| Où | Voie vertueuse | Voie prédatrice |
| --- | --- | --- |
| Segments | Orbites inclinées : moins de Flux, Cohésion qui monte avec l'essaim | Rideau de lumière : beaucoup de Flux, les Segments des autres dans l'ombre |
| Calcul | Esprits citoyens | Copies servantes : Calcul double, Cohésion qui chute |
| Production | Équipages volontaires, Recyclage intégral | Pilotes sous contrat, Main-d'oeuvre jetable |
| Ressources | Quotas d'écopage : les gisements durent plus longtemps, pour tous | Écopage profond : on vide plus vite |
| Merveille | Voie de l'Arche, moins chère | Voie de la Conquête, 50 % plus chère |

- Comme aux âges 1 et 2, l'éthique modifie des chiffres, sans écran de morale ni verrou.
- Les malus de Cohésion des améliorations prédatrices s'additionnent avec ceux des âges précédents : un prédateur constant arrive à l'âge 3 avec une Cohésion déjà basse, ce qui rend la Voie de la Conquête presque automatique.
  C'est voulu (la facture arrive), mais à mesurer : si elle empêche le prédateur de gagner par la merveille, le +50 % est à baisser.
- Les idées fortes du rapport des âges 3-4 qui demandent un système nouveau (lune vivante à démanteler, statut des esprits comme décision, signal d'une autre civilisation, réfugiés) passent en V2 (section 9).

## 8. Génies de l'âge 3

Proposition pour le MVP, la plus simple : chaque génie existant gagne un effet d'âge 3, comme le génie chinois a gagné ses +2 Crédits/s à l'âge 2 (`critique-gameplay-age2.md`, section 3).

| Nation | Génie existant | Effet d'âge 3 proposé |
| --- | --- | --- |
| États-Unis | Etton Musk, le Magnat des fusées | Voiles photoniques et Navettes -25 % de coût (les lanceurs à bas prix) |
| Chine | Wang Chouanfou, le Roi des batteries | Segments d'essaim -15 % de coût (stockage d'énergie en masse) |

Alternative pour plus tard, dans l'esprit du rapport des âges 3-4 : un second génie par nation, propre à l'âge 3, avec un nom parodique selon la règle d'Hugo (vrai nom déformé de deux ou trois lettres), par exemple un physicien des mégastructures inspiré de Freeman Dyson ou un écrivain de science-fiction chinois inspiré de Liu Cixin.
Les noms iraient dans `src/Sim/Content/RealWorldNames.cs`, avec le test `RealWorldNamesTests`.
Leçon de l'âge 2 : la moindre source de revenu en plus fait basculer l'équilibre des nations ; tout effet de génie se mesure dans les deux ordres de nations avant d'être gardé.

## 9. Ce qui reste court et jouable pour le MVP

| Périmètre | Contenu |
| --- | --- |
| **MVP de l'âge 3** | La carte du système (duel et anneau de 3 à 8 joueurs), son ouverture par le Pétale avec un âge maximal de 3, l'élimination sur trois cartes, la Graine d'essaim et la Navette de retour. Le Flux et la part du Soleil captée dans l'indice Kardashev. Bâtiments : Forge stellaire, Segment d'essaim, Chantier stellaire, Station d'écopage, Substrat de calcul, Lance-faisceau, Grand Faisceau, avec leurs améliorations. Unités : Essaim de construction, Corvette, Nuée, Frégate, Voile photonique, Remorqueur. Effet d'âge 3 des deux génies. Point de départ « système » pour les tests et les captures. Bots sur les trois cartes. Guide « Comment jouer » complété |
| **V2** | Portée de commandement (Relais) et Navire-esprit qui l'ignore ; couronne solaire qui abîme les vaisseaux trop proches ; débris dans le système ; Démanteleur planétaire (une planète rocheuse transformée en Matériaux, irréversible) ; Europe, lune vivante (la démanteler ou en faire une réserve scientifique) ; Relais d'énergie (le Flux alimente le réseau de la Terre) ; génies propres à l'âge 3 ; vol visible d'une carte à l'autre |
| **Plus tard** | Grande oreille et le signal d'une autre civilisation (passerelle vers la forêt sombre de l'âge 4) ; statut des esprits téléchargés comme décision nationale ; sondes autoréplicantes et leur dérive ; réfugiés d'une colonie détruite |

Durée visée : 15 à 20 minutes entre l'entrée dans le système et la fin, comme l'âge 2 depuis le départ « orbite ».
Une partie complète depuis l'âge 1 dépasse donc une heure (âge 1 vers 25 à 30 minutes, puis environ 20 et 20) ; le départ « système » règle les tests, pas l'expérience de jeu (question 10).

## 10. Questions pour Hugo

1. **Le plateau du système sur captures** : départ sur l'anneau de captage plutôt que sur une planète, une planète rocheuse et une géante gazeuse dans chaque écart entre voisins, Terre en simple repère (section 1).
   En 2v2, l'écart entre deux alliés n'est pas disputé.
   Ce choix bloque la carte de la simulation (lot 3), son rendu (lot 5a) et les modèles ; seule la généralisation du socle et les bots de l'âge 2 avancent sans lui.
   **Tranché par Hugo le 8 décembre 2026** : plateau validé, avec le duel symétrique par demi-tour (les deux Grands Faisceaux de part et d'autre du Soleil) et 20 emplacements de Segment par joueur au lieu de 24, pour que tout tienne à 8 joueurs avec le Grand Faisceau et un passage libre.
2. **Un seul stock nouveau, le Flux**, en reprenant Matériaux avancés, Hélium-3 et Calcul (section 3).
3. **Le décompte du Grand Faisceau** : il ne court que si le joueur tient toutes les cartes où il est entré, l'emplacement est tourné vers le voisin ennemi, l'alerte dès le chantier est gardée (section 6.2) ; à trancher avec la décision 52 de l'âge 2.
4. **Génies** : effet d'âge 3 sur les génies existants pour le MVP, ou un second génie par nation dès maintenant (section 8).
5. **L'ombre du Rideau de lumière sur le Flux des autres** plutôt que sur les Fermes de toutes les Terres, que plus aucun coût n'utilise (section 4).
6. **Trois cartes à suivre** : la question du gouverneur (GDD, section 6, point 7) devient concrète ; proposition pour le MVP : pas de gouverneur, mais les alertes de chaque carte regroupées par carte sous les onglets, et les files de production qui continuent sur les cartes non affichées (ce qu'elles font déjà).
7. **Portée de commandement** en V2 plutôt que dans le MVP (section 5) : elle change le comportement des unités et risque la sensation d'ordres qui n'obéissent pas.
8. **Écart avec le GDD** : le GDD (`GDD.md`, ligne 118) donne pour l'âge 3 la condition de passage « deux conditions sur trois (Flux, expansion, esprit) » et la nouveauté « relais de commandement » ; ce document les remplace par le Grand Faisceau et repousse les relais en V2.
   Si Hugo valide, la ligne du GDD est mise à jour.
9. **Joueur réduit à une Forge sans ressources** : il peut toujours partir par la Navette, mais ne rebâtit rien sur place s'il n'a plus de Matériaux avancés ni d'Essaim (section 2.2) ; à trancher avec la décision 51 de l'âge 2 et une éventuelle règle de défaite quand plus aucun retour ni revenu n'est possible.
10. **Durée d'une partie complète** : plus d'une heure de l'âge 1 au Grand Faisceau (section 9) ; à accepter, ou à raccourcir par un départ plus avancé proposé dans le menu.
