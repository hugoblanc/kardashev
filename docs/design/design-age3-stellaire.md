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
- **Retours d'une carte perdue** par une chaîne Terre, orbite, système : chaque carte sait renvoyer vers la précédente et la suivante, et chaque carte a un revenu renouvelable pour payer son retour.

## 1. La carte du système solaire

### 1.1 Le plateau

Plateau d'environ 240 x 240 cases, vu du dessus avec la caméra RTS du jeu, comme le `SolarBoard` de la maquette (`game/prototypes/space/Boards/SolarBoard.cs`).
Rien ne tourne : les planètes sont des obstacles et des gisements fixes, les orbites sont des zones dessinées, comme à l'âge 2.

| Zone | Où (rayon depuis le Soleil, en cases) | Rôle |
| --- | --- | --- |
| Soleil | Centre, rayon 12, infranchissable | Le moteur de l'âge ; double-clic dessus : rien, c'est le décor central |
| Anneau de captage | 16 à 30 | Seule zone où l'on peut poser des Segments d'essaim ; découpé en secteurs, un par joueur, réservés comme les zones de départ de l'orbite |
| Secteur de départ | Autour de 36, dans le prolongement de son arc de l'anneau | La Forge stellaire du joueur (ancre de la carte) et la place pour bâtir |
| Planète rocheuse contestée | 45 à 65, entre deux secteurs voisins | Gisements riches de Matériaux avancés ; la première dispute de la carte |
| Ceinture d'astéroïdes | Anneau 80 à 92 | Nombreux petits gisements de Matériaux avancés, répartis à égalité entre les secteurs |
| Géante gazeuse et ses lunes | 100 à 112, entre deux secteurs voisins | Gisements d'Hélium-3 (écopage), loin et exposés : la dispute de milieu de partie |
| Emplacement du Grand Faisceau | Sur l'anneau de captage, un par joueur, au bord de son secteur | Là où se bâtit la merveille (section 6), à portée des voisins |
| Terre | Sur l'orbite terrestre (rayon 44), décor | Ni obstacle ni gisement ; le cercle doré permet de redescendre vers l'orbite par un double-clic |

### 1.2 Symétrie et nombre de joueurs

- **Duel** : la carte est symétrique par miroir le long d'un axe qui passe par le Soleil, un joueur au nord, l'autre au sud.
  Les deux planètes contestées sont sur l'axe : une planète rocheuse (Mars) à l'est, une géante gazeuse (Jupiter) à l'ouest.
- **De 3 à 8 joueurs** : un anneau symétrique par rotation, comme l'orbite de l'âge 2 (`OrbitMapGenerator.GenerateRing`).
  Chaque joueur a son arc de l'anneau de captage et son secteur ; entre deux secteurs voisins se trouvent une planète rocheuse ou une géante gazeuse, en alternance, nommées dans l'ordre (Mercure, Mars, Cérès, Vénus pour les rocheuses ; Jupiter, Saturne, Uranus, Neptune pour les géantes).
  Les alliés sont dans des secteurs voisins, comme sur Terre et en orbite.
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

### 2.2 Tenir, perdre, revenir

- L'ancre du système est la **Forge stellaire** ; celles des autres cartes ne changent pas (Centre de gouvernement, Dock orbital).
- Perdre sa dernière Forge détruit tout ce qu'on a dans le système, comme sur les autres cartes.
- Un joueur est éliminé quand il ne tient plus aucune des trois cartes.
- Les retours suivent la chaîne Terre, orbite, système : chaque carte renvoie vers ses voisines.

| Retour | Produit à | Arrive | Payé en | Condition |
| --- | --- | --- | --- | --- |
| Module de station (existe) | Pas de tir, Terre | Dock orbital, orbite | Matériaux avancés, Masse orbitale | Projet planétaire achevé |
| Capsule de retour (existe) | Dock orbital | Chantier de Centre de gouvernement et 3 Ouvriers, Terre | Matériaux avancés, Hélium-3 | Projet planétaire achevé |
| Graine d'essaim (nouveau) | Dock orbital | Forge stellaire, système | Matériaux avancés, Masse orbitale, Calcul | Pétale achevé |
| Navette de retour (nouveau) | Forge stellaire | Dock orbital, orbite | Flux, Matériaux avancés | Pétale achevé |

- Chaque arrivée garde le bouclier de 90 secondes de l'âge 2 (`Simulation.ArrivalShield.cs`), qui tombe au premier tir du protégé.
- La partie peut toujours finir : celui qui a atteint l'âge le plus haut a toujours un chemin vers chaque carte tenue par l'autre, en descendant d'une carte à la fois.
- Leçon de l'âge 2 (joueur coincé en orbite, `critique-gameplay-age2.md`, section 5.2) : la Navette se paie en Flux, que les Segments produisent sans fin.
  Un joueur réduit au système peut donc toujours revenir, tant qu'il garde un Segment.

### 2.3 Ce qui passe d'une carte à l'autre

| Flux | Sens | Comment |
| --- | --- | --- |
| Stocks | Toutes les cartes | Trésorerie nationale, comme à l'âge 2 (GDD, arbitrage 18) : un Flux gagné dans le système se dépense aussi sur Terre ou en orbite, mais rien hors du système ne le produit |
| Calcul | Terre vers système | Les Datacités de la Terre restent la source principale ; le Substrat de calcul du système en ajoute |
| Masse orbitale | Orbite vers système | Seule la Graine d'essaim en consomme : la porte du système passe par l'orbite |
| Lumière | Système vers Terre | Le Rideau de lumière (amélioration prédatrice des Segments, section 4) fait de l'ombre à la Terre de tous : Fermes -10 % pour tout le monde, comme le Climat qui se partage |
| Cohésion, Climat, génies, technologies | Toutes les cartes | État national ou partagé, inchangé |
| Indice Kardashev | Toutes les cartes | La part du Soleil captée s'ajoute aux MW des autres cartes (section 3.2) |

Pas d'unité qui change de carte dans le MVP : les seuls passages sont les retours ci-dessus, qui apparaissent sur l'autre carte à la fin de leur production.
Le vrai voyage, avec un trajet visible et interceptable entre deux cartes, reste en V2.

## 3. Ressources

### 3.1 Les stocks de l'âge

| Ressource | Nouvelle ? | Où on la gagne dans le système | À quoi elle sert |
| --- | --- | --- | --- |
| **Flux** | Oui | Segments d'essaim, sur l'anneau de captage (60 par minute chacun) | Presque tout dans le système ; la Navette de retour ; le Lance-faisceau en consomme pour tirer |
| Matériaux avancés | Non (âge 2) | Ceinture d'astéroïdes et planètes rocheuses, par les Essaims de construction | Coques, bâtiments |
| Hélium-3 | Non (âge 2) | Écopage autour des géantes gazeuses | Frégates, Remorqueurs ; toujours le combustible des Étoiles captives sur Terre |
| Calcul | Non (âge 2) | Substrat de calcul, et les Datacités de la Terre | Nuées de drones, améliorations, merveille |

Un seul stock nouveau, parce qu'ajouter un champ à `Cost` touche tout (affichage, budgets des bots, empreinte) : l'âge 2 en a ajouté quatre et c'était déjà le lot le plus large.
Les Matériaux avancés et l'Hélium-3 de l'âge 2 trouvent dans le système leurs gisements riches : la ceinture et Jupiter remplacent les astéroïdes et le régolithe de l'orbite, qui s'épuisent vers la 25e minute.

### 3.2 La part du Soleil captée, jauge de l'âge

- Chaque Segment d'essaim debout capte 1 % de la lumière du Soleil ; la barre du haut l'affiche dans le système (« Soleil capté : 12 % »).
- L'indice Kardashev additionne enfin les cartes au-delà de la Terre : la part captée vaut 1 % de 3,8 x 10^26 W par Segment, qui s'ajoutent aux MW de la Terre et de l'orbite dans la formule de Sagan.
  Avec 1 Segment, l'indice passe à environ 1,86 ; avec 20, à environ 1,99 ; avec 27, il franchit 2,00, le type II au sens de Sagan (10^26 W).
  Le prérequis du Grand Faisceau (20 Segments, section 6.2) tombe donc juste sous le type II : à recaler pour qu'il coïncide si Hugo préfère une merveille qui dise « type II atteint ».
- Cela règle au passage le constat de l'âge 2 « l'indice reste à 0,80 après le type I » pour ce qui est de l'âge 3 ; l'affichage de l'âge 2 reste une décision à part (`decisions-reveil.md`, point 53).

## 4. Bâtiments et améliorations

Chaque bâtiment, sauf la merveille, propose deux ou trois améliorations achetées sur le bâtiment et valables pour tous ceux du joueur, comme à l'âge 1 (`GameContent.Upgrades.cs`) et à l'âge 2 (`GameContent.Age2Techs.cs`) : une neutre, puis un choix exclusif entre une vertueuse (Cohésion +2 à +4, gain plus lent) et une prédatrice (gain plus fort et immédiat, Cohésion -3 à -6, parfois un coût pour les autres).

| Bâtiment | Coût provisoire | Rôle | Neutre | Vertueuse | Prédatrice |
| --- | --- | --- | --- | --- | --- |
| **Forge stellaire** (ancre) | Posée par le Pétale ; 600 Mat. av. + 400 Flux pour une seconde | Dépôt de tout, produit Essaims de construction et Navette de retour, +10 de population | Fonderie autonome : Essaims +20 % de récolte | Recyclage intégral : Essaims -20 % de coût, Cohésion +3 | Main-d'oeuvre jetable : Essaims -40 % de coût et -30 % de PV, Cohésion -4 |
| **Segment d'essaim** | 150 Mat. av. | Sur l'anneau de captage seulement : +60 Flux/min, +1 % de Soleil capté | Miroirs autonettoyants : +20 % de Flux | Orbites inclinées : +10 % de Flux, Cohésion +1 par 5 Segments (au plus +4) | Rideau de lumière : +40 % de Flux, mais Fermes -10 % sur la Terre de tous les joueurs, Cohésion -5 |
| **Chantier stellaire** | 300 Mat. av. + 200 Flux | Produit les vaisseaux de guerre | Coques modulaires : production -20 % de temps | Équipages volontaires : vaisseaux +15 % de PV, Cohésion +2 | Pilotes sous contrat : vaisseaux -25 % de coût, Cohésion -4 |
| **Station d'écopage** | 200 Mat. av. + 100 Flux | Près d'une géante gazeuse : dépôt d'Hélium-3 | Écopes renforcées : +25 % de récolte d'Hélium-3 | Quotas d'écopage : gisements d'Hélium-3 +50 % de quantité pour le joueur, Cohésion +2 | Écopage profond : +50 % de récolte, Cohésion -3 |
| **Substrat de calcul** | 250 Mat. av. + 150 Flux | +60 Calcul/min, consomme 30 Flux/min | Radiateurs à gouttelettes : +30 % de Calcul | Esprits citoyens : +10 % de Calcul, Cohésion +4 | Copies servantes : Calcul x2, Cohésion -6 (et donc grèves plus probables) |
| **Lance-faisceau** (défense) | 250 Mat. av. + 150 Flux | Tourelle à longue portée (14), 1 Flux par tir | Optique adaptative : portée +20 % | Pointage fin : dégâts +25 % contre les vaisseaux | - |
| **Grand Faisceau** (merveille) | Voir section 6 | Victoire de l'âge 3 | - | - | - |

Le Rideau de lumière est le dilemme de l'âge, version RTS de « l'ombre de l'essaim » du rapport des âges 3-4 : celui qui le prend gagne seul, tout le monde paie sur Terre, comme le Climat.
Le Lance-faisceau n'a que deux améliorations neutres : une défense n'a pas de voie éthique naturelle, et la règle d'Hugo est « 2 à 3 ».

## 5. Unités et triangle de contres

| Unité | Coût provisoire | Rôle | Fort contre (x1,5 à x2) | Faible contre |
| --- | --- | --- | --- | --- |
| **Essaim de construction** (ouvrier) | 60 Mat. av. + 20 Flux | Récolte astéroïdes et Hélium-3, construit et répare | - | Tout ce qui tire, surtout la Voile |
| **Corvette à laser** | 80 Mat. av. + 60 Flux | Rapide, légère | Nuée de drones | Frégate |
| **Nuée de drones** | 60 Mat. av. + 40 Calcul | Saturation, une seule unité à l'écran | Frégate | Corvette |
| **Frégate à bouclier de glace** | 150 Mat. av. + 60 Hélium-3 | Ligne de bataille, encaisse | Corvette | Nuée |
| **Voile photonique** | 50 Mat. av. + 80 Flux | Pillard ; +50 % de vitesse à moins de 60 cases du Soleil | Essaims de construction, Segments | Tout vaisseau de guerre |
| **Remorqueur d'astéroïdes** (siège) | 200 Mat. av. + 100 Hélium-3 | Lent, lance des astéroïdes à longue portée | Bâtiments (x3) | Corvette |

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
- **Emplacement** : celui du joueur, au bord de son arc de l'anneau de captage, à portée de ses voisins.
- **Coût selon la voie**, choisie automatiquement au lancement, comme les deux voies du Projet planétaire :
  - Voie de l'Arche : Cohésion au moins 50 et aucun Rideau de lumière ; 1 500 Mat. av. + 2 000 Flux + 600 Calcul.
  - Voie de la Conquête : sinon, +50 %.
- **Décompte** : une fois achevé, 5 minutes, vues de tous ; détruire le Grand Faisceau annule tout, à rebâtir au prix plein.
- **Leçon de l'âge 2** (le Pétale décide 28 parties sur 30 en 2v2) : tous les adversaires sont prévenus dès que le chantier est posé, pas seulement quand le décompte commence, et le décompte s'allonge d'une minute par équipe adverse encore en jeu au-delà de la première.
  À valider par Hugo, avec la décision 52 de l'âge 2 qui pose la même question.
- Dans une partie limitée à l'âge 3, le décompte achevé gagne ; le jour où l'âge 4 existe, il ouvrira le bras galactique.

## 7. Axe éthique

| Où | Voie vertueuse | Voie prédatrice |
| --- | --- | --- |
| Segments | Orbites inclinées : moins de Flux, Cohésion qui monte avec l'essaim | Rideau de lumière : beaucoup de Flux, la Terre de tous dans l'ombre |
| Calcul | Esprits citoyens | Copies servantes : Calcul double, Cohésion qui chute |
| Production | Équipages volontaires, Recyclage intégral | Pilotes sous contrat, Main-d'oeuvre jetable |
| Ressources | Quotas d'écopage : on dure plus longtemps | Écopage profond : on vide plus vite |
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

## 10. Questions pour Hugo

1. **Le plateau du système sur captures** : départ sur l'anneau de captage plutôt que sur une planète, planètes contestées entre voisins, Terre en simple repère (section 1).
   Comme pour l'âge 2, ce choix bloque le contenu et les modèles, pas la préparation technique.
2. **Un seul stock nouveau, le Flux**, en reprenant Matériaux avancés, Hélium-3 et Calcul (section 3).
3. **Le décompte du Grand Faisceau** : prévenir dès le chantier et l'allonger avec le nombre d'équipes adverses (section 6.2), à trancher avec la décision 52 de l'âge 2.
4. **Génies** : effet d'âge 3 sur les génies existants pour le MVP, ou un second génie par nation dès maintenant (section 8).
5. **Le Rideau de lumière qui touche toutes les Terres** : l'ombre partagée comme le Climat (section 4).
6. **Trois cartes à suivre** : la question du gouverneur (GDD, section 6, point 7) devient concrète ; proposition pour le MVP : pas de gouverneur, mais les alertes de chaque carte regroupées par carte sous les onglets, et les files de production qui continuent sur les cartes non affichées (ce qu'elles font déjà).
7. **Portée de commandement** en V2 plutôt que dans le MVP (section 5) : elle change le comportement des unités et risque la sensation d'ordres qui n'obéissent pas.
