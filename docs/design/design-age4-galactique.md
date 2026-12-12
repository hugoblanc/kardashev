# Âge 4 - « Civilisation galactique » (Kardashev type III)

Document de game design, version 1, 10 décembre 2026.
Il part de `design-age3-4-stellaire-galactique.md` (section 2) et l'adapte aux décisions d'Hugo prises depuis : un plateau RTS vu du dessus par âge, les cartes précédentes restent jouables, il faut battre une civilisation sur toutes ses cartes pour l'éliminer (`GDD.md`, section 4, arbitrages 13 à 18).
Il reprend surtout les leçons de la première partie complète d'Hugo (`_sessions/2026-12-07-rts-futuriste-mvp/retours-partie-hugo.md`) et de la refonte de l'orbite et du système qui a suivi (lots E1, E2, E3, décisions 78 à 81).
L'implémentation est découpée dans `plan-technique-age4.md`.
Tous les chiffres sont provisoires : ils seront recalés en headless, comme ceux de l'âge 3 l'ont été au lot 10b.
Version 2 du même jour, après la revue adverse `_sessions/2026-12-07-rts-futuriste-mvp/revue-conception-age4.md` : la liste des changements est en tête de `plan-technique-age4.md`.

Fantasme de l'âge : le Grand Faisceau a lancé la première sonde vers une autre étoile, et elle est arrivée.
On essaime d'étoile en étoile, on se dispute la matière exotique des étoiles mortes, on relie ses mondes par des portails, et on découvre les ruines de ceux qui sont passés avant.

## En bref

- **Une quatrième carte, le bras galactique**, générée à chaque partie à partir de la graine, de la même taille que l'orbite (272 à 496 cases selon la taille de la Terre choisie au menu), noire au départ.
  Un trou noir au centre, des étoiles dispersées de trois types, des étoiles mortes, des nébuleuses et des ruines à découvrir ; aucun nom, aucune zone colorée, aucun quadrillage.
- **On y entre par le Grand Faisceau** : dans une partie dont l'âge maximal est 4, son décompte achevé ouvre la galaxie au lieu de gagner, comme le Pétale ouvre le système.
- **Une seule ressource nouvelle, la Matière exotique**, rare, finie et disputée (étoiles mortes, bord du trou noir, ruines).
  L'autre monnaie de la carte est le Flux, déjà connu, que l'on capte autour des étoiles qu'on tient.
  La barre du haut de la galaxie n'affiche que ces deux stocks, la population et « Étoiles tenues : n / seuil ».
- **Les étoiles sont le territoire** : un Collecteur stellaire posé dans le disque d'une étoile rapporte du Flux, et une étoile où l'on est seul à avoir des Collecteurs est « tenue ».
- **Six unités**, dont un triangle Sentinelle > Brise-coque > Vaisseau-monde > Sentinelle, un éclaireur et une unité de siège.
- **Les Portails** : tous vos Portails sont reliés, et un ordre qui envoie loin passe par eux quand c'est plus court ; c'est la forme RTS du « temps comme ressource » (traverser la carte prend plusieurs minutes, un Portail le fait en quelques secondes).
- **Fin de partie** : la conquête sur les quatre cartes, ou l'une des deux victoires de construction, **Type III** (tenir une part des étoiles de la carte) et **Transcendance** (la merveille, le Cerveau en couches), chacune après un décompte vu de tous.
  Leur décompte ne démarre que 8 minutes après l'arrivée du dernier adversaire vivant dans la galaxie (au plus 10 minutes d'attente s'il n'arrive jamais), la règle du lot 0 appliquée d'emblée, et la zone de départ de chacun est intouchable : le premier arrivé ne peut ni bâtir ni piller chez le retardataire.
- **Quatre cartes sans micro-gestion** : un gouverneur par carte, que le joueur allume dans l'onglet de la carte, garde l'économie et la défense d'une carte ancienne (réponse à la question ouverte 7 du GDD, section 9).

## 1. La carte du bras galactique

### 1.1 Le plateau

Plateau carré vu du dessus avec la caméra RTS du jeu, comme l'orbite et le système depuis le lot E1.
Rien ne tourne : les étoiles sont des obstacles et des sources fixes.
Le côté suit la taille de la Terre choisie au menu, avec la formule de l'orbite (`2 x max(Terre, 96) + 80`) : 272, 336, 400 ou 496 cases.

| Élément | Où | Rôle |
| --- | --- | --- |
| Trou noir | Centre, rayon 10, infranchissable | Repère central, comme le globe en orbite et le Soleil dans le système |
| Disque d'accrétion | Anneau de 12 à 20 cases autour du trou noir | Les gisements de Matière exotique les plus riches de la carte : la dispute de fin de partie |
| Étoile du foyer | Une par joueur, dans sa zone de départ, naine jaune | La Citadelle d'arrivée se pose à côté ; ses canons couvrent le disque de l'étoile |
| Étoiles proches | Deux par joueur, une naine rouge et une naine jaune, à 30 à 60 cases du foyer, dans sa zone de départ | Le territoire de début de partie, réservé à son siège tant qu'il n'est pas arrivé (section 2.2) |
| Géante bleue | Une dans chaque écart entre deux voisins | Le meilleur Flux de la carte, à mi-chemin : la première dispute |
| Étoile morte | Une dans chaque écart entre deux voisins, plus loin du centre que la géante | Gisements de Matière exotique, pas de Flux |
| Nébuleuses | Trois à six nuages par joueur, entre les foyers et le centre | Ralentissent les vaisseaux de 30 % : des chemins plus longs mais plus sûrs, et des détours à prévoir ; la dissimulation dans les nébuleuses est en V2 (elle demande une règle de tir dans la simulation, pas seulement du rendu) |
| Ruines | Une dans la zone de chaque joueur, une dans chaque écart, une pour deux joueurs au bord du disque d'accrétion | Archives d'une civilisation éteinte : à étudier ou à piller (section 4.3) |

- Trois types d'étoiles qui se reconnaissent à la couleur et à la taille : naine rouge (disque de rayon 5, Flux x0,7), naine jaune (rayon 7, Flux x1), géante bleue (rayon 9, Flux x1,5).
- Le disque d'une étoile est la seule zone où l'on pose des Collecteurs ; comme le disque de captage de l'âge 3 (lot E1), un Collecteur rend 150 % au bord intérieur et 60 % au bord extérieur, à 2 cases au moins de tout autre.
- Une naine rouge tient 3 à 4 Collecteurs, une naine jaune 6 à 8, une géante bleue 10 à 12 (9 quand sa copie tournée de 60° perd une case à l'arrondi) : il faut plusieurs étoiles pour une grande économie, comme il faut plusieurs Centres-villes dans Age of Empires.

### 1.2 Génération, équité, nombre de joueurs

- Tout vient de la graine de la partie, sur son propre flux de `DetRandom`, comme `OrbitMapGenerator` et `SolarMapGenerator` depuis le lot E1.
- L'équité vient de la rotation (`SeatRotation`) : on tire le « kit » d'une sortie (foyer, deux étoiles proches, nébuleuses, ruine, et ce qui est dans l'écart suivant), puis on le recopie tourné pour chaque sortie.
- Arrivée par trou de ver (décision 84, 11/12) : la galaxie a deux fois plus de sorties que de joueurs, six au moins (6 en duel et à trois, 8 à quatre, 16 à huit), toutes avec le même kit.
  Le trou de ver tire la sortie de chaque joueur à son arrivée, avec le générateur aléatoire de la partie : jamais à moins de 60° d'un joueur déjà sorti (de l'écart régulier entre joueurs au-delà de six), jamais à plus de 135° du plus proche.
  Il préfère une sortie où personne d'autre n'a bâti ; s'il n'en trouve aucune dans les bornes, il prend la plus éloignée du plus proche.
  Sortie près des alliés (Hugo, 11/12) : un joueur dont un allié est déjà sorti sort à la sortie libre la plus proche de cet allié, au plus près à la sortie voisine (45° en 2v2, 30° en 3v3, 22,5° en 4v4), dont la zone ne chevauche jamais celle de l'allié, et jamais à moins de l'angle minimal d'un ennemi.
  Une équipe sort ainsi groupée, et deux équipes ne se mélangent pas autour du trou noir, à deux équipes comme à trois ou quatre : chaque tirage garde une place à côté de son équipe pour chaque joueur encore à venir dont l'équipe est sortie.
  La règle des 60° à 135° ne vaut que pour un joueur dont aucun allié n'est encore sorti.
  Un joueur qui revient par une Graine galactique retrouve sa sortie ; les sorties que personne n'a prises sont des étoiles libres, ouvertes à tous.
- La galaxie grandit avec ses sorties : au moins 320 cases de côté pour 6 sorties, 352 pour 8, 400 pour 10, 448 pour 12, 480 pour 14, 512 pour 16.
- `--fairness` mesure aussi la galaxie : distance de chaque sortie au centre, à la géante bleue et à l'étoile morte les plus proches (`WormholeTests` le fait à pied pour chaque sortie).
- Le nombre d'étoiles est de quatre par sortie (le foyer, deux proches, la géante de l'écart qui suit) : 24 en duel et à trois, 32 à quatre, 64 à huit.

### 1.3 Brouillard et exploration

- Brouillard complètement noir au départ, décor compris (décision 78) : on ne voit ni les étoiles ni les ruines tant qu'on n'y est pas allé.
- Un ennemi garde son dernier état vu, comme sur toutes les cartes.
- La Sonde galactique (touche B à la Citadelle) est l'éclaireur : rapide, sans arme, grande vue.
- Le guide « Prochaine étape » demande d'abord d'explorer : on ne pose un Collecteur que sur un disque déjà vu, leçon du lot E1 où le guide demandait un Segment dans un disque encore noir.
- Les nébuleuses ralentissent : les contourner ou les traverser est un choix de trajet qui se voit sur la carte.

### 1.4 Pourquoi un trou noir au centre

Le globe en orbite et le Soleil dans le système donnent un centre à la carte, un obstacle à contourner et un lieu à se disputer.
Le trou noir joue le même rôle et porte la matière la plus rare de la carte, comme l'or du centre d'une carte d'Age of Empires.
Écart assumé avec l'astronomie : un bras galactique n'a pas de trou noir supermassif en son milieu ; celui-ci est un trou noir stellaire, et le nombre d'étoiles est celui qui rend le plateau jouable.

## 2. Entrer dans la galaxie, et ce qui passe d'une carte à l'autre

### 2.1 Entrer

- Dans une partie dont l'âge maximal est 4, le Grand Faisceau garde son chantier, ses 20 Segments requis, son décompte de 5 minutes et le droit des adversaires de le détruire.
  Au bout du décompte, il ne gagne plus : il ouvre le bras galactique au joueur.
- Le décompte du Grand Faisceau suit la règle du lot 0 (`plan-technique-age4.md`) : il ne court que 8 minutes après l'arrivée du dernier adversaire vivant dans le système, ou après 10 minutes d'attente si l'un d'eux n'arrive jamais.
  Le délai de grâce compte, plus que l'arrivée seule : au lot E2, le second était déjà dans le système quand le premier achevait son Grand Faisceau, mais trop récemment pour avoir une flotte capable de l'abattre.
- Le Pétale, qui ouvre le système, n'est pas concerné : la course à l'orbite et au système reste une course, c'est la victoire par merveille qui ne doit pas être gagnée d'avance.
- La Citadelle du joueur apparaît, achevée, à côté de son étoile du foyer, avec deux Réplicateurs et un stock de départ (400 Flux, 150 Matière exotique).
- Le Grand Faisceau reste debout dans le système, sans autre effet : le détruire ensuite ne ferme pas la galaxie.
- Dans une partie limitée à l'âge 3, rien ne change : le Grand Faisceau gagne.

### 2.2 L'arrivée : cachée, réservée, protégée, rattrapée

Leçons de la partie d'Hugo et du lot E1 (le premier arrivé campait la zone de l'autre, puis gagnait par son avance économique) :

- **Cachée** : chaque joueur arrive à son propre foyer, loin des autres, sous le brouillard.
- **Réservée** : la zone de départ d'un siège couvre son foyer, ses deux étoiles proches et sa ruine ; un autre joueur n'y bâtit rien et n'y étudie ni ne pille la ruine, avec le mécanisme qui protège déjà les zones de départ de l'orbite et du système (`InOtherStartZone`).
  Un premier arrivé ne peut donc ni prendre le territoire du retardataire avant son arrivée, ni l'entourer de Bastions.
- **Protégée** : la Citadelle tire seule et en permanence sur les ennemis à portée, comme le Forum d'Age of Empires (décision 79), plus fort que la Forge stellaire : 40 dégâts par seconde, portée 12, assez pour qu'une attaque sans Lanceurs relativistes n'en vienne pas à bout.
  Ses canons couvrent le disque de l'étoile du foyer : on ne peut pas empêcher un retardataire de poser ses premiers Collecteurs.
- **Rattrapée** : le retardataire reçoit, par minute de retard sur le premier ennemi arrivé et jusqu'à 10 minutes, 150 Flux, 30 Matière exotique, et un Réplicateur toutes les 2 minutes (le mécanisme `CatchUpPerMinute` du lot E2).
- **Ce que garde le premier** : le temps d'explorer, de prendre ses propres étoiles proches et les géantes bleues des écarts, d'étudier les ruines des écarts et de poser ses Portails avant les autres.
- **Ce qu'il ne peut pas faire** : toucher la zone de départ des autres, ni gagner avant que le dernier arrivé ait eu 8 minutes pour s'installer (section 6.3).

### 2.3 Tenir, perdre, revenir

- L'ancre de la galaxie est la **Citadelle** ; celles des autres cartes ne changent pas (Centre de gouvernement, Dock orbital, Forge stellaire).
- Perdre sa dernière Citadelle détruit tout ce qu'on a dans la galaxie, comme sur les autres cartes.
- Un joueur est éliminé quand il ne tient plus aucune des quatre cartes.
- Les retours suivent la chaîne Terre, orbite, système, galaxie : chaque carte renvoie vers ses voisines, avec le bouclier d'arrivée de 90 secondes (`Simulation.ArrivalShield.cs`).

| Passage | Produit à | Arrive | Payé en | Condition |
| --- | --- | --- | --- | --- |
| Graine galactique (retour) | Forge stellaire, système | Citadelle avec deux Réplicateurs et un stock (200 Flux, 100 Matière exotique), galaxie | 600 Mat. av., 800 Flux, 300 Calcul ; 2 minutes | Galaxie déjà ouverte, plus tenue |
| Vaisseau de retour | Citadelle, galaxie | Forge stellaire avec un Essaim, système | 200 Flux seulement ; 1 minute | Système déjà ouvert, plus tenu |
| Ravitaillement galactique (pont) | Forge stellaire, système | Deux Réplicateurs et 80 Matière exotique à la première Citadelle | 300 Mat. av., 150 Hélium-3 ; 1 minute, un à la fois par Forge | Galaxie tenue, population d'arrivée pas pleine |

Leçons de l'âge 3 sur le joueur coincé (décisions 51 et 75) : aucun retour de la galaxie ne dépend d'un gisement fini.
- La Citadelle donne 30 Flux par minute, comme la Forge stellaire.
- Le Réplicateur, le Collecteur stellaire, le Condenseur et le Vaisseau de retour se paient en Flux seul.
- Le Condenseur change le Flux en Matière exotique à mauvais taux : un joueur dont les gisements sont vides n'est jamais bloqué, il est seulement lent.

### 2.4 Le pont avec les cartes d'avant : visible, généreux, insuffisant seul

Retour 5 d'Hugo : « aucun bénéfice à être bien implanté à l'âge 1 » ; retour 18 : « récolter aux âges 2 et 3 ne sert presque à rien si on domine la Terre ».
La galaxie doit donc profiter des cartes d'avant sans qu'elles suffisent à tout acheter.

| Ce qui passe | Comment | Pourquoi c'est généreux | Pourquoi ça ne suffit pas |
| --- | --- | --- | --- |
| Le Flux | Le stock national : le Flux des Segments du système se dépense aussi dans la galaxie | Un système bien tenu (20 Segments, environ 1 200 Flux par minute) paie Collecteurs, Réplicateurs et Habitats de la galaxie dès l'arrivée ; c'est aussi le débouché du Flux qui dormait à l'âge 3 (décision 75) | Tout ce qui se bat, les Portails et la merveille demandent de la Matière exotique, qui ne se récolte que dans la galaxie |
| Le Ravitaillement galactique | Lancé depuis la Forge stellaire, il livre des Réplicateurs et un peu de Matière exotique | Il donne un usage aux Matériaux avancés et à l'Hélium-3 qui dorment en fin d'âge 3 (mesuré au lot E2 : plus de 6 000 Mat. av. chez les bots) | Environ quatre fois moins que son prix, comme les ravitaillements du lot E2 |
| Le Calcul | Le stock national, produit sur Terre (Centres de données) et dans le système (Substrats) | Il ne sert qu'à la merveille, la Transcendance : les vieilles cartes y trouvent un rôle de fin de partie | Il ne paie que la merveille |
| Cohésion, Climat, génies, améliorations | État national ou partagé, inchangé | Une civilisation vertueuse depuis l'âge 1 a la voie la moins chère de la merveille | - |

Limite assumée : à l'âge 4, la Terre ne sert plus que par le Calcul de ses Centres de données et par l'état national ; Nourriture, Matériaux et Crédits n'y ont pas d'emploi (question 1).

Le lien est montré au joueur : l'infobulle du Flux dans la galaxie dit « vient de vos Collecteurs et de vos Segments du système » ; le guide « Prochaine étape » propose le Ravitaillement galactique quand la Matière exotique manque et que les Matériaux avancés dorment ; une alerte nomme ce qui arrive (« Ravitaillement galactique arrivé : 2 Réplicateurs et 80 Matière exotique »).

## 3. Ressources

### 3.1 Les stocks de la carte

| Stock | Nouveau ? | Où on le gagne dans la galaxie | À quoi il sert |
| --- | --- | --- | --- |
| **Flux** | Non (âge 3) | Collecteurs stellaires (60 par minute chacun à rendement 100 %, multiplié par le type d'étoile) ; Citadelle (30 par minute) | L'économie : Réplicateurs, Collecteurs, bâtiments, la part principale des vaisseaux |
| **Matière exotique** | Oui, la seule | Étoiles mortes et disque d'accrétion, par les Réplicateurs, déposée à une Raffinerie exotique ou à la Citadelle ; ruines (section 4.3) ; Condenseur (10 Flux pour 1, deux au plus) | La guerre et l'avance : vaisseaux de guerre, Portails, Bastion, merveille |
| Calcul | Non (âge 2) | Rien dans la galaxie | La merveille seulement |

- Une seule ressource nouvelle (retour 20 d'Hugo, « trop d'indicateurs »).
- La répartition reprend celle d'Age of Empires : un stock abondant et renouvelable pour l'économie (le Flux, comme la nourriture et le bois), un stock rare, fini et disputé pour l'armée et l'avance (la Matière exotique, comme l'or).
- Leçon de l'âge 3, où le Flux dormait parce que tout ce qui le dépensait demandait aussi des Matériaux avancés (décision 75) : ici, l'économie se paie en Flux seul, et le Condenseur ouvre un débouché au Flux en trop.
- Leçon inverse, retour 18 d'Hugo : le Condenseur ne doit pas acheter la galaxie avec le Flux du système ; deux Condenseurs au plus par joueur, soit 60 Matière exotique par minute, moins que quatre Réplicateurs sur un gisement.

### 3.2 L'offre de Matière exotique, face à la demande

Chiffres provisoires, à recaler au lot 10b ; ils fixent l'ordre de grandeur que les lots 3 et 6a implémentent.

| Source | Par joueur en duel | Débit | Limite |
| --- | --- | --- | --- |
| Étoile morte de l'écart | 3 gisements de 1 000, partagés avec le voisin | Un Réplicateur récolte environ 25 par minute | Finie, disputée |
| Disque d'accrétion | 2 gisements de 1 500 par joueur, au centre | Comme ci-dessus | Finie, la plus disputée |
| Ruines étudiées | 2 à 3 accessibles | 20 par minute chacune pendant 15 minutes (300 au total) | Le pillage la coupe |
| Ruine pillée | - | 400 d'un coup | Une fois, pour tous |
| Condenseur | 2 au plus | 30 par minute chacun, contre 300 Flux | Sans fin, mais lent |
| Arrivée, rattrapage, Ravitaillement | 150 à 450 | - | Ponctuel |

Demande type : une armée de 40 de population en triangle coûte environ 1 400 Matière exotique, un Portail 250, la merveille 1 200 (voie du Choeur).
Un joueur qui ne récolte pas (Condenseurs seuls) met donc une vingtaine de minutes à payer une armée : il n'est pas bloqué, mais il perd la course contre celui qui tient les étoiles mortes.

### 3.3 Ce que montre la barre du haut

Dans la galaxie (mécanisme du lot E3, `Hud.Stocks.MapStocks`) : Flux, Matière exotique, population de la carte, « Étoiles tenues : n / seuil », puis l'état de la civilisation comme sur les autres cartes (énergie, Cohésion, Climat).
L'indice de Kardashev et le nombre total d'étoiles sont dans l'infobulle des étoiles tenues, pas dans la barre.
Les autres stocks sont derrière « Autres stocks (N) » ; un stock qui bloque quelque chose clignote en rouge à sa place (le Calcul quand on pose la merveille, par exemple).
Chaque infobulle dit d'où vient le stock et à quoi il sert ici.

### 3.4 Étoiles tenues et indice de Kardashev

- Une étoile est **tenue** par un joueur quand il a au moins un Collecteur (ou son Cerveau en couches) achevé dans son disque et qu'aucun ennemi n'en a ; en équipe, on compte les étoiles tenues par l'équipe, chacune une seule fois, même si deux alliés y ont des Collecteurs.
- Une étoile disputée (des Collecteurs de deux camps) n'est tenue par personne : il faut raser ceux de l'autre.
- Dès qu'un joueur tient une étoile, l'indice de Kardashev se calcule depuis ses étoiles tenues, sur une échelle réglée pour qu'il atteigne 3,0 (le type III au sens de Sagan) exactement au seuil de la victoire Type III (section 6.1).
  L'échelle de Sagan est logarithmique : avec la seule étoile du foyer, il vaut déjà environ 2,9 (passer de 1 à 5 étoiles ne fait que +0,07) ; c'est pourquoi la barre montre le compte d'étoiles et laisse l'indice à l'infobulle.
- On n'affiche jamais un total de tous les joueurs.

## 4. Bâtiments et améliorations

### 4.1 Les bâtiments

Chaque bâtiment, sauf la merveille, propose deux ou trois améliorations achetées sur le bâtiment et valables pour tous ceux du joueur, comme aux âges 1 à 3 : une neutre, puis un choix exclusif entre une vertueuse (Cohésion +2 à +4, gain plus lent) et une prédatrice (gain plus fort et immédiat, Cohésion -3 à -6).

| Bâtiment | Coût provisoire | Rôle | Neutre | Vertueuse | Prédatrice |
| --- | --- | --- | --- | --- | --- |
| **Citadelle** (ancre) | Posée à l'arrivée ; 1 000 Flux + 300 Mat. exotique pour une autre | Dépôt de tout, produit Réplicateurs, Sondes et Vaisseau de retour ; +30 Flux/min ; +10 de population ; tire seule (40 dégâts/s, portée 12) | Canons stellaires : portée +2 | Hospitalité : Réplicateurs -20 % de coût, Cohésion +3 | Conscription des sondes : Réplicateurs -40 % de coût et -30 % de PV, Cohésion -4 |
| **Collecteur stellaire** | 200 Flux | Dans le disque d'une étoile : +60 Flux/min à rendement 100 %, selon la distance et le type d'étoile ; tient l'étoile ; peu de PV | Miroirs adaptatifs : +20 % de Flux | Étoiles préservées : +10 % de Flux, Cohésion +1 par 5 étoiles tenues (au plus +4) | Coques nues : Collecteurs -30 % de coût et -30 % de PV, Cohésion -3 |
| **Raffinerie exotique** | 250 Flux | Dépôt de Matière exotique, près d'une étoile morte ou du disque d'accrétion | Réservoirs renforcés : +25 % de récolte | Extraction raisonnée : vos Réplicateurs épuisent les gisements 30 % moins vite, Cohésion +2 | Forage profond : +50 % de récolte, Cohésion -3 |
| **Condenseur** | 400 Flux, deux au plus | Change 300 Flux par minute en 30 Matière exotique (10 pour 1, moins bien qu'un gisement) | Condensation fine : +25 % de débit | - | - |
| **Habitat galactique** | 300 Flux | +20 de population (la Citadelle en donne 10) | - | - | - |
| **Chantier galactique** | 400 Flux + 100 Mat. exotique | Produit les vaisseaux de guerre | Coques modulaires : production -20 % de temps | Équipages volontaires : vaisseaux +15 % de PV, Cohésion +2 | Pilotes sous contrat : vaisseaux -25 % de coût, Cohésion -4 |
| **Portail** | 200 Flux + 250 Mat. exotique, 90 s, 6 au plus | Relie tous vos Portails (section 5.3) | Transit rapide : transit 5 s -> 3 s | - | - |
| **Bastion** (défense) | 250 Flux + 50 Mat. exotique | Tourelle, 25 dégâts/s, portée 13 | Blindage stellaire : PV +30 % | Visée stellaire : dégâts +25 % contre les vaisseaux | - |
| **Cerveau en couches** (merveille) | Section 6.2 | Victoire Transcendance | - | - | - |

- Le Condenseur, l'Habitat, le Portail et le Bastion n'ont qu'une ou deux améliorations neutres, comme le Lance-faisceau et la Fonderie solaire de l'âge 3 : ils n'ont pas de voie éthique naturelle.
- Prêter ses Portails à ses alliés (« Portails ouverts ») est en V2 : il multiplie les liaisons et les cas de coupure pour un usage rare.

### 4.2 Le Siphon stellaire, dilemme de l'âge

Le Siphon est la version galactique de « l'ombre de l'essaim » et du Rideau de lumière : celui qui le prend gagne vite, et il brûle ce qui fait la victoire Type III.
C'est un ordre donné étoile par étoile, pas une amélioration : une amélioration vaut pour tous les bâtiments du joueur et lui brûlerait tout son territoire d'un coup.

- Sur un Collecteur, le bouton « Siphonner cette étoile », permis seulement sur une étoile que le joueur tient (jamais une étoile disputée : ce n'est pas une arme contre le territoire d'un autre).
- Une étoile siphonnée rend +60 % de Flux à tous les Collecteurs qui y sont, et la Cohésion du joueur baisse de 1 par étoile siphonnée (au plus -5).
- Sa réserve est de 15 minutes de siphon, à vitesse fixe quel que soit le nombre de Collecteurs ; à zéro, l'étoile s'éteint pour tout le monde : plus de Flux, plus jamais tenue, mais elle laisse un gisement de 500 Matière exotique.
- Une étoile éteinte compte toujours dans le total de la carte : le siphonneur rend la victoire Type III plus dure pour tous, lui compris, et se pousse vers la conquête.
- Le prédateur gagne donc du Flux tout de suite et un peu de Matière exotique plus tard, au prix d'une étoile ; il choisit lesquelles brûler (sa naine rouge plutôt que son foyer).
- Contrairement au Rideau de lumière, que les bots ne prenaient jamais à cause de son coût en Cohésion (`critique-gameplay-age3.md`), le coût est faible et progressif : le profil prédateur des bots siphonne sa plus faible étoile, ce qui permet de le mesurer.

### 4.3 Les ruines : étudier ou piller

Les ruines sont la récompense de l'exploration, comme les reliques et les trésors d'Age of Empires.

- Une ruine se découvre dans le brouillard ; un Réplicateur qui s'y arrête propose deux boutons.
- **Étudier** (60 secondes sur place) : +20 Matière exotique par minute pendant 15 minutes, tant que la ruine est debout, et Cohésion +2.
  Plusieurs joueurs peuvent étudier la même ruine, chacun pour son compte.
- **Piller** (10 secondes) : 400 Matière exotique tout de suite, Cohésion -3, et la ruine disparaît pour tout le monde, ce qui coupe le revenu de ceux qui l'étudiaient.
- Une ruine étudiée devient une position à défendre : un raid ennemi qui la pille vous coupe un revenu.
- La ruine de la zone de départ d'un siège est réservée à ce siège (section 2.2) ; celles des écarts et du centre sont à tous.

## 5. Unités, contres et Portails

### 5.1 Les unités

| Unité | Coût provisoire | Population | Rôle | Fort contre (x1,5 à x2) | Faible contre |
| --- | --- | --- | --- | --- | --- |
| **Réplicateur** (ouvrier) | 60 Flux | 1 | Récolte la Matière exotique, construit, répare, étudie et pille les ruines | - | Tout ce qui tire, surtout la Sentinelle |
| **Sonde galactique** (éclaireur) | 40 Flux | 1 | Rapide, sans arme, grande vue, touche B | - | Tout ce qui tire |
| **Sentinelle** | 80 Flux + 10 Mat. exotique | 1 | Légère, rapide | Brise-coque, Lanceur relativiste, Réplicateurs | Vaisseau-monde |
| **Brise-coque** | 60 Flux + 40 Mat. exotique | 2 | Torpilles à singularité, fragile, portée moyenne | Vaisseau-monde | Sentinelle |
| **Vaisseau-monde** | 200 Flux + 80 Mat. exotique | 4 | Ligne de bataille, lent, beaucoup de PV | Sentinelle | Brise-coque |
| **Lanceur relativiste** (siège) | 150 Flux + 100 Mat. exotique | 3 | Lent, tir lent à très longue portée (15) contre les bâtiments | Bâtiments (x3) | Sentinelle |

- Triangle principal : **Sentinelle > Brise-coque > Vaisseau-monde > Sentinelle**, avec les écarts marqués gardés aux âges 2 et 3 pour que les contres se voient (décisions 45 et 64).
- Le Lanceur relativiste est ce qui finit une partie : il tire plus loin que le Bastion (13) et la Citadelle (12), comme le trébuchet contre les tours d'Age of Empires ; on le contre en envoyant des Sentinelles.
- Pas de nouvelle classe de blindage : Sentinelle, Brise-coque, Vaisseau-monde et Lanceur reprennent les classes `Fighter`, `Torpedo`, `Ship` et `Siege`, puisqu'aucune unité ne vise une autre carte que la sienne.
- La Matière exotique entre dans toutes les unités de guerre : la contrôler, c'est contrôler la taille des armées.
- Les ordres sont ceux de l'âge 1 : sélection au cadre, clic droit, attaque-déplacement, patrouille, file d'ordres.

### 5.2 Vitesse et distances : le temps qui coûte

- Le plateau est grand et les vaisseaux de ligne sont lents : traverser la carte de taille moyenne prend environ 3 minutes à un Vaisseau-monde, 1 minute à une Sentinelle.
- Une attaque lointaine se prépare et se voit venir (pour qui a des éclaireurs) ; c'est la traduction RTS du rapport d'origine, où une flotte arrivait « des milliers d'années plus tard ».
- Le décor le dit, sans indicateur de plus : l'écran de fin donne la durée de la partie en années galactiques (une seconde de jeu pour mille ans).

### 5.3 Les Portails

Forme RTS des « couloirs rapides » du rapport d'origine, décidée par Hugo (GDD, arbitrage 14) : des bâtiments qui raccourcissent un trajet, qu'on défend et qu'on coupe, sans graphe imposé.

- **Tous vos Portails sont reliés.** Il en faut deux pour servir.
- **Ils servent tout seuls** : quand un ordre envoie loin (déplacement, attaque-déplacement, attaque d'une cible, patrouille, point de ralliement), le groupe passe par vos Portails si le trajet est plus court ainsi, comme les Portes de Warcraft III.
  Le choix de l'entrée et de la sortie se fait une fois par ordre, depuis le centre du groupe ; le trait d'ordre affiché montre le saut.
- **Transit** : un vaisseau entre dans le Portail, disparaît 5 secondes (ni visible ni attaquable), puis sort par le Portail le plus proche de sa destination.
- **Couper** : un Portail détruit sort du réseau ; les vaisseaux en route vers lui recalculent leur trajet ; ceux en transit ressortent par le Portail d'entrée.
- **Défendre** : un Portail avancé près du centre permet de renforcer la dispute du disque d'accrétion en quelques secondes ; c'est donc la première cible des raids.
- **Limites** : 6 Portails par joueur ; ils ne servent qu'à leur propriétaire ; aucun Portail ne relie deux cartes.
- Écart avec l'arbitrage 14 du GDD, qui parle de Portails « construits par paire » : ici ils forment un réseau, ce qui évite de choisir la paire à la pose (question 4).
- Un Réplicateur pose le Portail : pour en bâtir un au loin, il faut d'abord y envoyer un Réplicateur, donc avoir exploré.

## 6. Fin de partie : comment se conclut une partie de quatre âges

### 6.1 Les trois victoires

| Victoire | Condition | Voie naturelle | Ce qui l'arrête |
| --- | --- | --- | --- |
| **Conquête** | Éliminer chaque adversaire sur chacune de ses cartes (Centre de gouvernement, Dock orbital, Forge stellaire, Citadelle) | Toutes | - |
| **Type III** | Tenir au moins 4 étoiles par joueur de la partie, puis la garder sans interruption pendant un décompte de 5 minutes vu de tous | Expansion, armée | Raser ou disputer des étoiles du joueur jusqu'à le faire passer sous le seuil : le décompte repart alors de zéro |
| **Transcendance** | Bâtir le Cerveau en couches autour d'une étoile tenue, puis tenir un décompte de 5 minutes vu de tous | Économie, défense | Détruire le Cerveau en couches |

- Le seuil du Type III est de 4 étoiles par joueur de la partie, tenues par l'équipe : 8 en duel, 12 à trois, 16 en 2v2 ; jamais plus que les étoiles de la carte (décision d'Hugo du 11/12, qui remplace `max(40 %, 100 % / équipes + 10 points)` des étoiles de la carte, devenu trop haut quand le trou de ver a multiplié les étoiles : 24 en duel, quatre pour chacune des six sorties de la décision 84).
  Le chiffre est `TypeIIIStarsPerPlayer` dans le contenu ; le nombre de joueurs est celui du départ, vaincus compris, pour que le seuil ne saute pas pendant un décompte quand un joueur est éliminé.
- Une étoile se dispute avec un seul Collecteur ; c'est voulu (le Type III se défend), mais les PV du Collecteur sont à régler au lot 10b pour qu'un raid d'une Sonde ne suffise pas.
- Le Type III est la victoire du territoire et de l'armée, la Transcendance celle de l'économie et de la défense : deux styles de jeu, comme le Pétale et la conquête à l'âge 2.
- Chacune est atteignable par un prédateur et par un vertueux, avec un chemin plus ou moins naturel : le Siphon rend le Type III plus dur, la voie de l'Avaleur rend la merveille plus chère.

### 6.2 Le Cerveau en couches

Des coquilles de calcul autour d'une étoile (le cerveau Matriochka de Robert Bradbury) : la civilisation se transporte dans le calcul.

- **Prérequis** : tenir au moins 3 étoiles ; se pose dans le disque d'une étoile tenue, à la place de Collecteurs, mais jamais à une étoile de départ : la zone de départ y interdit tout Collecteur ennemi, et le Cerveau ne pourrait jamais être disputé (lot 6c, à confirmer par Hugo).
- Le Cerveau compte comme un Collecteur pour tenir son étoile ; son décompte se suspend tant que son étoile est disputée (un Collecteur ennemi achevé dans son disque).
  C'est une parade dans la galaxie même, moins chère que raser la merveille, ce que le Grand Faisceau n'avait pas (décision 70 : il couronnait celui qui menait déjà).
- **Coût selon la voie**, choisie automatiquement au lancement, comme le Projet planétaire et le Grand Faisceau :
  - voie du Choeur : Cohésion au moins 50, aucune étoile siphonnée, aucune ruine pillée ; 1 200 Matière exotique + 3 000 Flux + 1 500 Calcul ;
  - voie de l'Avaleur : sinon, +50 %.
- **Chantier** : 3 minutes, annoncé à tous dès sa pose, comme le Pétale et le Grand Faisceau.
- **Décompte** : 5 minutes une fois achevé ; détruire le Cerveau annule tout, à rebâtir au prix plein.

### 6.3 Ce qui empêche la course gagnée d'avance

Leçon de l'âge 3 : le premier arrivé au système gagne 11 parties sur 11 (lot E2), et le Grand Faisceau couronne celui qui menait déjà (décision 70).
Les deux décomptes de l'âge 4 suivent trois règles, les mêmes que celles du Grand Faisceau après le lot 0 :

1. **Laisser au dernier le temps de s'installer** : le décompte ne court que 8 minutes après l'arrivée du dernier adversaire vivant dans la galaxie, ou après 10 minutes d'attente depuis que la condition est remplie si l'un d'eux n'arrive jamais.
   Le compteur d'attente ne se remet jamais à zéro.
   Le bandeau le dit : « En attente : le dernier adversaire est arrivé il y a 3 minutes (départ du décompte au plus tard dans 5:00) ».
   La soupape de 10 minutes évite qu'un adversaire resté à l'âge 2 bloque la fin de partie de tous ; un adversaire qui n'arrive jamais est déjà battu sur les autres cartes, et la victoire du premier est alors légitime.
2. **Pas de territoire volé avant l'arrivée** : la zone de départ de chaque siège est intouchable (section 2.2).
3. **Tenir toutes ses cartes** : le décompte se suspend quand le joueur perd une carte où son âge l'a fait entrer (décision 60) ; on peut donc l'arrêter depuis la Terre, l'orbite ou le système, sans entrer dans la galaxie.
4. **Tout le monde est prévenu** : chantier, début, suspension et reprise du décompte sont annoncés à tous.

À mesurer au lot 10b, seulement sur les parties où tous les joueurs sont arrivés : la part des victoires du premier arrivé dans la galaxie, visée entre 55 et 75 % (un avantage, pas une certitude) ; la part des parties où un joueur n'est jamais arrivé se donne à part.
Si la cible n'est pas atteinte, le levier suivant est le rattrapage : quelques unités armées livrées au retardataire, plutôt qu'une attente plus longue.

### 6.4 Une partie de quatre âges : durée, sauvegarde, reprise

- Durée visée : 20 à 25 minutes entre l'arrivée dans la galaxie et la fin.
  Une partie complète depuis l'âge 1 dure donc environ 1 h 30 à 1 h 45 (âge 1 vers 25 à 30 minutes, orbite et système vers 20 minutes chacun, attentes comprises) ; un peu plus d'une heure en vitesse Rapide (x1,5).
- Le menu le dit : la bulle « Âge maximal » donne la durée estimée de la partie pour chaque choix, mesurée en headless.
- Pour des parties plus courtes : le départ « Galaxie » (Grand Faisceau achevé chez chacun, galaxie ouverte), comme les départs « Orbite » et « Système », pour les tests et pour les soirées pressées.
- Sauvegarde et reprise existent déjà : F5 et F9 en solo, sauvegarde automatique toutes les 30 secondes en réseau, « Reprendre la partie réseau sauvegardée » chez l'hôte, IA qui remplace un ami absent puis lui rend sa place.
  Le plan vérifie qu'elles tiennent sur quatre cartes et à quatre humains (`plan-technique-age4.md`, lot 8).
  Une reprise rejoue tous les ticks depuis le début : environ 126 000 pour une partie de 1 h 45 ; la cible est une reprise en moins de 60 secondes sur le Mac d'Hugo, sinon il faudra des instantanés d'état périodiques.
- L'écran de fin d'une partie de quatre âges montre, pour chaque joueur, l'heure de chaque arrivée, les cartes tenues, et un bilan de civilisation sans morale : étoiles éteintes, ruines étudiées et pillées, Climat final, Cohésion (l'idée du « score de civilisation » du rapport d'origine).

## 7. Quatre cartes sans micro-gestion (question 7 du GDD)

À l'âge 4, une civilisation tient quatre cartes ; sans aide, cela fait quatre écrans à surveiller.
Proposition concrète en trois niveaux, du plus simple au plus fort.

### 7.1 Par conception : l'attention va à la carte la plus haute

- Chaque nouvelle carte apporte les décisions nouvelles ; les anciennes ont déjà leur économie en place et ne demandent que de l'entretien.
- Les files de production continuent sur les cartes non affichées (c'est déjà le cas), et chaque onglet de carte affiche ses ouvriers inactifs et le signal « combat ».
- Les alertes portent le nom de leur carte et sont cliquables (déjà le cas depuis l'âge 3).

### 7.2 Le gouverneur de carte

- Dans l'onglet de chaque carte, un interrupteur « Gouverneur » ; éteint par défaut, le guide le propose quand le joueur ouvre sa troisième carte.
- Allumé, le gouverneur garde la carte vivante sans y jouer à la place du joueur, avec quatre actions seulement :
  - il remet au travail les ouvriers inactifs, vers la ressource déjà vue la plus proche de leur dépôt ;
  - il bâtit un logement quand la population de la carte est pleine et qu'une file est bloquée ;
  - il fait réparer les bâtiments abîmés par un ouvrier inactif ;
  - dans une seconde version, il rebâtit à sa place un bâtiment d'économie détruit (ferme, Collecteur, Segment, dépôt).
- Il ne touche qu'aux unités inactives, jamais à une unité que le joueur vient de commander ; il ne forme aucune armée, n'attaque pas, n'achète ni amélioration ni merveille.
- Les stocks étant nationaux, il dépense au plus un budget par minute, réglé dans l'onglet (par défaut 200 de chaque stock de sa carte), pour ne pas vider ce dont le joueur a besoin ailleurs.
- Il ne lit que ce que le joueur voit (son brouillard), pour ne rien savoir de plus que lui en partie réseau.
- Techniquement, c'est un petit module neuf, pas les modules des bots (ceux-ci bâtissent casernes et projets d'âge) : il tourne sur la machine du joueur et envoie des `Command` en son nom, comme ses clics ; rien ne change au lockstep, et un replay rejoue ses ordres.
- L'interrupteur est un réglage du client : il revient éteint après une reprise ou un rechargement, ce que le guide dit.
- Il sert dès aujourd'hui : un joueur de l'âge 3 peut confier la Terre au gouverneur.

### 7.3 Ce qui est écarté

- Une carte ancienne « résumée » en tuile qui produit seule (la carte gigogne du rapport d'origine) : contraire à la décision d'Hugo, toutes les cartes restent vivantes (GDD, arbitrage 13).
- Des bâtiments qui deviennent autonomes à l'âge 4 par une règle de la simulation : plus opaque pour le joueur qu'un gouverneur qu'il allume et éteint lui-même.

## 8. Axe éthique

| Où | Voie vertueuse | Voie prédatrice |
| --- | --- | --- |
| Étoiles | Étoiles préservées : moins de Flux, Cohésion qui monte avec le territoire | Siphon d'une étoile : beaucoup de Flux tout de suite, l'étoile s'éteint pour tous et laisse un peu de Matière exotique |
| Ruines | Étudier : revenu lent, Cohésion +2, partagé avec ceux qui étudient aussi | Piller : 400 Matière exotique tout de suite, la ruine disparaît pour tous, Cohésion -3 |
| Récolte | Extraction raisonnée : les gisements durent plus longtemps | Forage profond : on vide plus vite |
| Production | Équipages volontaires, Hospitalité | Pilotes sous contrat, Conscription des sondes, Coques nues |
| Merveille | Voie du Choeur, moins chère | Voie de l'Avaleur, 50 % plus chère |

- Comme aux âges 1 à 3, l'éthique modifie des chiffres, sans écran de morale ni verrou.
- Les malus de Cohésion s'additionnent avec ceux des âges précédents : un prédateur constant arrive à l'âge 4 avec une Cohésion basse, donc la voie de l'Avaleur.
  À mesurer : si le prédateur ne peut plus gagner par la merveille, le +50 % est à baisser ; il lui reste la conquête et, s'il ne brûle pas tout, le Type III.

## 9. Génies de l'âge 4

Comme à l'âge 3 (décision 61), chaque génie existant gagne un effet d'âge 4, la proposition la plus simple.

| Nation | Génie existant | Effet d'âge 4 proposé |
| --- | --- | --- |
| États-Unis | Etton Musk, le Magnat des fusées | Portails -25 % de coût et de temps de construction (le réseau de transport) |
| Chine | Wang Chouanfou, le Roi des batteries | Collecteurs stellaires -15 % de coût (le stockage d'énergie en masse) |

Leçon de l'âge 2 (décision 50) : la moindre source de revenu en plus fait basculer l'équilibre des nations ; chaque effet se mesure dans les deux ordres de nations avant d'être gardé.
Les génies propres à l'âge 4 du rapport d'origine (la Lignée fondatrice, le Choeur, l'Avaleur, le Statisticien de l'avenir) passent en V2 ; le Choeur et l'Avaleur donnent leur nom aux deux voies de la merveille.

## 10. Ce que fait l'IA

- **Économie** (tous les niveaux, y compris Facile, retour 10 d'Hugo) : une Sonde dès l'arrivée, des Collecteurs sur l'étoile du foyer puis sur les étoiles proches, des Réplicateurs sur la Matière exotique la plus proche avec une Raffinerie à côté, des Habitats quand la population est pleine, un Condenseur quand le Flux dort, le Ravitaillement galactique quand les Matériaux avancés dorment.
- **Expansion** : prendre la géante bleue de l'écart, puis les étoiles libres, puis disputer le disque d'accrétion avec un Portail avancé.
- **Ruines et Siphon** : le profil vertueux étudie, le prédateur pille et siphonne sa plus faible étoile, et le Difficile pille aussi les ruines que l'ennemi étudie.
- **Flotte** : le triangle par `FleetMath`, déjà commun aux âges 2 et 3, des Lanceurs relativistes pour finir une Citadelle, des Sentinelles pour chasser les Lanceurs ennemis.
- **Victoires** : le Type III quand il tient presque le seuil, la Transcendance quand il a l'économie et le Calcul ; il défend sa merveille et vise celle de l'adversaire.
- **Retours** : Vaisseau de retour et Graine galactique, comme les retours de l'âge 3.
- **Les niveaux ne diffèrent que par l'armée** : Facile a la même économie que Normal, une flotte plafonnée et des attaques tardives et sans coordination ; Difficile ajoute les raids de ruines et les Portails avancés.
- Facile ne vise une victoire de construction qu'après une minute minimale de présence dans la galaxie, comme `PlanetaryCommitMinute` à l'âge 1 (décision 12) : sinon, avec la même économie que Normal, il gagnerait le Type III par simple expansion contre un débutant qui ne fait que défendre.
- Comme sur toutes les cartes, les bots lisent la simulation entière (choix assumé depuis le MVP, rappelé au lot E1) ; leurs Sondes explorent pour la forme et pour que le joueur les voie passer.

## 11. Ce qu'on a retenu de la partie d'Hugo

| Leçon (retours et décisions du 09/12) | Réponse dans l'âge 4 |
| --- | --- |
| Ça doit ressembler à un Age of (retours 13, 16) | Carte générée par graine, brouillard noir, éclaireur, ressources dispersées, ruines à découvrir, aucune zone colorée ni nom ni quadrillage ; Collecteurs posés librement dans le disque des étoiles |
| Brouillard complètement noir (décision 78) | Décor compris, dernier état vu des ennemis |
| Premier arrivé favorisé sans pouvoir bloquer (retour 17, décision 79) | Arrivée cachée, zone de départ réservée (foyer, étoiles proches, ruine), Citadelle qui tire comme un Forum, rattrapage par minute de retard, et décomptes de victoire qui ne démarrent que 8 minutes après l'arrivée du dernier |
| Le premier arrivé au système gagne 11 sur 11 (lot E2) | Lot 0 du plan, avant tout l'âge 4 : le délai de grâce pour le Grand Faisceau |
| Lien Terre vers espace non ressenti (retour 5) | Flux national qui finance l'économie de la galaxie, Ravitaillement galactique visible et nommé, Calcul des vieilles cartes pour la merveille, infobulles et guide qui le disent |
| Récolter sur les nouvelles cartes ne sert à rien (retour 18) | La Matière exotique ne vient que de la galaxie et paie toute la guerre, les Portails et la merveille |
| Une dizaine de stocks, on se perd (retour 20) | Une seule ressource nouvelle ; la barre de la galaxie montre Flux, Matière exotique, population et « Étoiles tenues : n / seuil » ; l'indice dans l'infobulle, le reste derrière « Autres stocks » |
| Chaque nouveauté sans manuel (retours 4, 6, 9) | Infobulle de chaque stock et bâtiment, guide « Prochaine étape » qui fait explorer d'abord, page « Âge 4 » du guide « Comment jouer », bandeaux de décompte qui disent ce qu'on attend |
| Plafond de population (retour 19, décision 80) | 500 par carte, logement propre à la galaxie (Citadelle +10, Habitat +20) |
| IA Facile passive (retours 1, 10) | Même économie à tous les niveaux, Facile ne l'est que par l'armée |
| Joueur coincé (décision 51) | Citadelle à 30 Flux par minute, Réplicateur, Collecteur, Condenseur et Vaisseau de retour en Flux seul |
| Le Flux dort (décision 75) | Le Flux du système paie l'économie de la galaxie, et deux Condenseurs en absorbent le surplus, sans acheter toute la guerre |
| Le Rideau de lumière ne servait à rien et aucun bot ne le prenait (critique de l'âge 3) | Le Siphon, étoile par étoile, rapporte vite et coûte ce qui gagne (le territoire) ; son coût en Cohésion est assez faible pour que le bot prédateur le prenne |
| La merveille couronne celui qui menait déjà (décision 70) | Le Cerveau en couches se suspend dès que son étoile est disputée : une parade bon marché existe dans la galaxie même |
| Gérer plusieurs cartes (question 7 du GDD) | Gouverneur de carte, alertes et ouvriers inactifs par onglet |

## 12. Ce qui reste court et jouable pour le MVP

| Périmètre | Contenu |
| --- | --- |
| **MVP de l'âge 4** | La carte du bras galactique (2 à 8 joueurs, équipes), son ouverture par le Grand Faisceau avec un âge maximal de 4, l'élimination sur quatre cartes, la Graine galactique, le Vaisseau de retour et le Ravitaillement galactique. La Matière exotique, les étoiles tenues et l'indice de Kardashev. Les huit bâtiments et la merveille avec leurs améliorations, le Siphon étoile par étoile et les ruines. Les six unités et les Portails (sans « Portails ouverts »). Les nébuleuses qui ralentissent. Les victoires Type III et Transcendance, avec la règle d'attente. Les effets d'âge 4 des deux génies. Le départ « Galaxie ». Les bots sur les quatre cartes. Le gouverneur de carte (ouvriers inactifs, logement, réparation). Le guide « Comment jouer » complété |
| **V2** | Les nébuleuses qui cachent (une règle de tir dans la simulation) ; « Portails ouverts » aux alliés ; le gouverneur qui rebâtit ; le Grand Filtre (une menace neutre de fin de partie qui frappe d'abord les civilisations les plus prédatrices) ; l'Interdicteur (coupe les Portails ennemis dans un rayon) ; le Vaisseau-monde qui se répare seul ; les génies propres à l'âge 4 ; le disque d'accrétion qui abîme les vaisseaux trop proches |
| **Plus tard** | Les victoires Communauté galactique, Ensemencement et Silence du rapport d'origine ; le Phare et le Voile de silence (la forêt sombre) ; les civilisations jeunes neutres ; le Moteur stellaire ; l'Archive vivante |

Le Grand Filtre est la seule idée forte du rapport d'origine repoussée : il demande une faction hostile neutre, qui n'existe nulle part dans la simulation (seuls les gisements et les débris ont un propriétaire neutre), et une jauge de plus.
Les décomptes à soupape assurent déjà qu'une partie finit.

## 13. Questions pour Hugo

1. **Une seule ressource nouvelle, la Matière exotique, et le Flux comme monnaie de l'économie galactique** (section 3).
   Conséquence : le Flux du système finance directement la galaxie (pont généreux), et la Matière exotique, locale, empêche qu'il suffise.
   Limite : à l'âge 4, la Terre ne sert plus que par son Calcul (merveille) ; Nourriture, Matériaux et Crédits n'y ont pas d'emploi.
   **Recommandation : oui.** L'alternative, deux stocks nouveaux propres à la galaxie, ferait une carte de plus où « il faut tout recommencer » (retour 5) et ajouterait un indicateur (retour 20).
2. **Les victoires de fin : Conquête, Type III et Transcendance ; le Grand Filtre en V2** (sections 6 et 12).
   **Recommandation : oui**, et jouer une partie complète avant de décider du Grand Filtre : si les parties de quatre âges s'enlisent, il devient la fin garantie.
3. **Le gouverneur de carte** comme réponse à la question 7 du GDD : un petit module allumé par le joueur dans l'onglet, qui remet au travail les ouvriers inactifs, bâtit un logement et fait réparer, dans un budget par minute, sans jamais former d'armée ni attaquer (section 7).
   **Recommandation : oui, et le livrer tôt** (lot G du plan, indépendant du contenu de l'âge 4), parce qu'il sert dès l'âge 3.
4. **Portails automatiques et en réseau** : un ordre qui envoie loin passe par vos Portails quand c'est plus court, au lieu d'un ordre explicite « entrer dans le Portail » ; et tous vos Portails sont reliés, au lieu des paires de l'arbitrage 14 du GDD (section 5.3).
   **Recommandation : automatiques**, c'est ce qui garde la sensation d'un ordre qui obéit tout de suite (GDD, arbitrage 16) ; le trait d'ordre montre le saut.
5. **La règle d'attente, son délai de grâce et sa soupape** : un décompte de victoire de construction (Grand Faisceau, Type III, Transcendance) ne court que 8 minutes après l'arrivée du dernier adversaire vivant sur la carte, ou après 10 minutes d'attente si l'un d'eux n'arrive jamais (sections 2.1 et 6.3 ; lot 0 du plan).
   Elle remplace la décision par défaut du 10/12 (« une fois tous arrivés »), que les chiffres du lot E2 disent sans effet : le second était déjà arrivé quand le premier achevait son Grand Faisceau, trop tard pour l'abattre ; et sans soupape, un adversaire resté à l'âge 2 bloquerait toute fin par merveille.
   Le Pétale n'est pas concerné : la course à une nouvelle carte reste une course.
   **Recommandation : oui**, avec 8 et 10 minutes en constantes recalées en headless sur la part des victoires du premier arrivé, mesurée seulement sur les parties où tous sont arrivés.
