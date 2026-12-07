# Systèmes transverses : nations, génies, axe éthique

Rapport de game design systèmes, 7 décembre 2026.
Périmètre : les trois systèmes qui traversent tous les âges (nations jouables, génies, jauges éthiques), plus les victoires alternatives et le découpage MVP.
Les chiffres sont indicatifs : ce sont des points de départ pour le premier équilibrage, pas des valeurs validées en jeu.

## 0. Principes directeurs

- **Lisible en RTS** : un joueur qui micro-gère une bataille doit comprendre son état éthique en un coup d'œil, donc 2 jauges au MVP, 3 au maximum dans le jeu complet.
- **Choix par l'action, pas par le menu** : on ne clique pas « je suis gentil », on choisit un bâtiment, une ressource, une loi, et la jauge suit.
- **Neutralité mécanique, point de vue dans le ton** : les deux voies peuvent gagner (contrainte d'Hugo), le jeu « préfère » la voie vertueuse seulement sur la durée et dans les textes, la satire et l'esthétique.
- **Déterministe** : tout hasard passe par un générateur pseudo-aléatoire à graine partagée, pour préparer le multijoueur à simulation synchronisée (lockstep).
- **Satire juste** : chaque nation a une force et un travers, et le travers est raconté avec humour, jamais avec mépris pour un peuple.

## 1. Nations jouables

### 1.1 Les 6 nations du jeu complet

| Nation | Fantasme de jeu | Bonus de départ | Unique (unité ou bâtiment) | Génies typiques (archétypes) | Travers satirique |
| --- | --- | --- | --- | --- | --- |
| **États-Unis** | Innovation privée, génies stars | +1 emplacement de génie dès l'âge 1 ; recherche +10 % | Bâtiment **Campus-Garage** : produit des points de génie, coût réduit de 25 % mais rend 2 % de Cohésion par minute s'il n'y a pas d'hôpital public | Magnat des fusées, Prophète du logiciel, Chercheuse en vaccins ARNm | Les génies coûtent cher en Cohésion : inégalités, lobbying |
| **Chine** | Planification, production de masse | Bâtiments de production -15 % de temps de construction ; +1 ouvrier de départ | Bâtiment **Plan quinquennal** : choisit une ressource cible, +30 % de rendement sur elle pendant 5 min, puis -10 % sur les autres | Ingénieur des grands barrages, Pionnière du photovoltaïque, Architecte des trains rapides | Liberté (jauge du jeu complet) plafonnée à 70 ; les grands chantiers abîment la Biosphère s'ils ne sont pas compensés |
| **France** | État stratège, nucléaire, diplomatie | Énergie +15 % (parc nucléaire) ; Cohésion de départ 60 au lieu de 50 | Unité **Négociatrice du Quai** : neutralise un bâtiment ennemi par la diplomatie (le retourne 60 s) ; bâtiment **Grève générale** (voir travers) | Physicienne des réacteurs, Économiste redistributeur, Chef étoilé ambassadeur | Si la Cohésion chute sous 40, une grève bloque 20 % de la production pendant 60 s (tradition nationale assumée) |
| **Inde** | Démographie, numérique, frugalité | Ouvriers -10 % de coût ; +20 % de vitesse de recherche sur l'arbre numérique | Bâtiment **Hub de jugaad** (innovation frugale) : les technologies coûtent 20 % de moins en ressources rares | Mathématicienne prodige, Architecte de l'identité numérique, Ingénieur spatial low-cost | Croissance rapide mais congestion : au-delà de 60 unités, -5 % de vitesse de déplacement |
| **Brésil** | Biodiversité, agro-puissance, soft power | Biosphère de départ 65 ; nourriture +15 % | Bâtiment **Réserve amazonienne** : chaque réserve intacte donne +1 % de bonus agricole global ; la raser rapporte un gros stock de bois et de terres une seule fois | Écologue des forêts, Ingénieur des biocarburants, Star du football diplomate | Tentation permanente : la Réserve est le dilemme éthique de la nation, visible sur la carte |
| **Nigeria** | Jeunesse, entrepreneuriat, rattrapage technologique | Croissance de population +15 % ; saut technologique : sauter une technologie d'infrastructure de l'âge précédent | Unité **Coopérative mobile** : ouvrier polyvalent qui construit et répare, peut se convertir en marchand | Entrepreneuse de la fintech, Cinéaste de Nollywood (soft power), Ingénieur solaire hors réseau | Ressources pétrolières abondantes au départ qui poussent à la voie prédatrice |

Remarques d'équilibrage :

- Chaque nation a un bonus économique, un levier sur une jauge et un unique qui crée une décision, pas un simple +X %.
- Les nations sont réparties sur le spectre éthique de départ : Brésil et France démarrent plutôt vertueux, Chine et Nigeria ont un accès facile à la voie prédatrice, États-Unis et Inde sont neutres.
- La Russie, Israël, l'Iran et les pays en guerre active sont volontairement exclus du lancement : la satire y devient vite blessante ou politique au premier degré, ce qui contredit la contrainte de neutralité.
- Extension naturelle plus tard : Union africaine, Japon, Arabie saoudite (dilemme pétrole), Scandinavie (voie vertueuse extrême), Indonésie.

### 1.2 Nations du MVP

Recommandation : **3 nations, États-Unis, Chine et France**.

- Ce sont trois styles très lisibles : génies (US), production (Chine), énergie et diplomatie (France).
- Elles couvrent les trois postures éthiques : neutre, tentée par la prédation, plutôt vertueuse.
- La France donne l'angle d'auteur du projet (et la grève générale est un gag de tutoriel parfait).
- Si l'équipe doit couper : garder **États-Unis et Chine**, le face-à-face le plus évident pour un joueur solo contre une IA.

## 2. Les génies

### 2.1 Ce qu'est un génie

Un génie est un **conseiller incarné** : une carte qu'on place dans un **emplacement** de son Siège de gouvernement, avec un **bâtiment-vitrine** visible sur la carte.

- Pas une unité héros qui combat : une unité héros demande du pathfinding, de la micro et une IA qui la protège, coûteux à faire bien et peu cohérent avec la fiction (un entrepreneur ne charge pas au front).
- Pas une simple carte abstraite non plus : le bâtiment-vitrine (par exemple le Pas de tir du Magnat des fusées, le Labo de la Chercheuse) rend le génie visible, attaquable, et ancre le système dans le RTS.

Chaque génie a :

| Élément | Exemple (Magnat des fusées, États-Unis) |
| --- | --- |
| Passif | Lancements orbitaux -25 % de coût |
| Actif (temps de recharge) | **Constellation** : révèle toute la carte 30 s, recharge 4 min |
| Projet signature | Bâtir la constellation de satellites : réduit de 20 % le coût du passage à l'âge suivant (exemple donné par Hugo) |
| Affinité éthique | Liberté +, Cohésion -, Biosphère neutre |
| Ego | Exige au moins 1 Pas de tir ; sinon il boude (passif désactivé) |

### 2.2 Comment ils émergent

Une seule ressource, les **Points de génie (PG)**, alimentée par quatre sources que le joueur arbitre :

| Source | Gain indicatif | Lien thématique |
| --- | --- | --- |
| Éducation (Université, École) | +1 PG / 10 s par bâtiment | Le génie vient d'un système éducatif |
| Recherche (chaque techno terminée) | +15 PG | La science attire les talents |
| Investissement (dépense directe de crédits) | 100 crédits = 10 PG | Capital-risque, mécénat |
| Conditions politiques | Cohésion > 60 : +20 % de PG ; Liberté > 60 : +20 % (jeu complet) | Un pays stable et libre fait éclore les talents |

- Seuils : premier génie à 200 PG, puis 400, 700, 1100.
- Au seuil, le joueur **choisit 1 génie parmi 3 tirés** (tirage déterministe dans le vivier de sa nation plus 1 génie « universel »).
- Le hasard est donc encadré : on subit le tirage, on choisit le résultat.
- Emplacements : 1 à l'âge 1, 2 à l'âge 2, 3 aux âges 3 et 4 (États-Unis : +1).
- L'affinité éthique du génie colore les tirages : un pays à Biosphère haute voit plus d'écologues, un pays prédateur plus de magnats de l'extraction.

### 2.3 Perte, débauchage, défection

| Événement | Déclencheur | Effet | Contre-jeu |
| --- | --- | --- | --- |
| **Mise hors jeu** | Bâtiment-vitrine détruit | Génie inactif 2 min (« en convalescence ») | Défendre la vitrine ; la reconstruire |
| **Débauchage** | Un rival dépense de l'Influence (ressource diplomatique) et votre jauge de Cohésion est sous 40 | Le génie change de camp après 60 s de compte à rebours visible | Payer une contre-offre ou remonter la Cohésion avant la fin du compte à rebours |
| **Défection** | L'affinité du génie contredit votre jauge (ex : écologue avec Biosphère < 25) pendant 3 min | Il part en exil (disparaît) avec un message satirique | Ne pas recruter un génie contraire à sa politique, ou changer de politique |
| **Mort** | Hors MVP : uniquement par événement narratif rare | | Pas de mort par combat, pour éviter le malaise avec des figures inspirées de personnes réelles |

- Le débauchage sert l'axe éthique : une nation prédatrice à faible Cohésion perd ses talents au profit des nations stables, un vrai coût à long terme de la voie prédatrice.
- Au MVP, seule la mise hors jeu est nécessaire, le débauchage et la défection arrivent avec le multijoueur ou l'IA plus fine.

### 2.4 Question juridique et d'image : personnes réelles vivantes

Ce qui suit est une synthèse de recherches web et de mon analyse, pas un avis juridique : à faire valider par un avocat en propriété intellectuelle avant toute commercialisation.

**Ce que font les jeux existants**

- **Civilization** (Firaxis) : uniquement des dirigeants historiques décédés ; je n'ai pas trouvé de déclaration officielle sur une règle interdisant les vivants, c'est une pratique constatée (source : wiki des dirigeants de Civilization VI, forums de joueurs).
- **Democracy 4** (Positech) : ministres fictifs, dont l'artiste s'est inspiré de 30 photos de vrais politiciens, sans les nommer (source : blog du développeur).
- **Tropico** : « El Presidente », archétype de dictateur caribéen, jamais un dirigeant réel nommé (connaissance du genre, non revérifiée).
- **Grand Theft Auto V** : personnages parodiques à la ressemblance assumée ; Lindsay Lohan a attaqué pour le personnage de Lacey Jonas et a perdu en 2018 devant la Cour d'appel de New York, au moins parce que l'avatar n'était pas jugé reconnaissable comme elle.
- **Call of Duty: Black Ops II** : Manuel Noriega, nommé et représenté, a attaqué Activision ; plainte rejetée en 2014 en Californie, l'usage étant jugé « transformateur » et protégé par le Premier amendement.
- **NCAA Football** (EA) : à l'inverse, Hart v. Electronic Arts (3e circuit, 2013) a donné raison au joueur, parce que l'avatar reproduisait fidèlement son apparence et son rôle réel sans transformation.

**Le droit applicable**

- **États-Unis** : le *right of publicity* est un droit d'État (Californie, New York, etc.).
  Le critère central devant les tribunaux est le test de l'usage transformateur : plus le personnage est recréé dans une œuvre originale, plus le Premier amendement protège l'éditeur.
  Un risque distinct est la **fausse association commerciale** (Lanham Act) : laisser croire qu'une personne ou une marque soutient le jeu.
  Les marques (SpaceX, Starlink, Tesla) sont un risque séparé et plus net que le nom de la personne.
  Certains États, dont la Californie, protègent aussi les personnes décédées pendant des décennies (70 ans en Californie, de mémoire : à vérifier), ce qui touche par exemple les figures historiques récentes.
- **France** : le droit à l'image découle de l'article 9 du Code civil (respect de la vie privée) et protège aussi les personnalités publiques.
  La caricature et la satire sont tolérées pour les personnalités publiques (jurisprudence type « Les Guignols de l'info », de mémoire), mais la limite décrite par la doctrine est atteinte quand **l'exploitation commerciale de la personnalité l'emporte sur l'intention humoristique**.
  Un précédent proche existe : des disquettes de jeu vidéo « Jean-Marie jeu national » (1992) commentées au Recueil Dalloz 1999, dont je n'ai pas pu vérifier l'issue.
  Le droit à l'image ne survit pas au décès en France, contrairement à plusieurs États américains.
- Risque d'image et de plateforme, indépendant du droit : une figure très médiatique et procédurière peut attaquer même sans chance de gagner, et les magasins (Steam, consoles) peuvent retirer un jeu sur plainte.

**Recommandation**

| Situation | Approche recommandée |
| --- | --- |
| **Jeu perso, non distribué** | Noms réels acceptables en pratique : sans diffusion ni revenu, il n'y a ni exploitation commerciale ni préjudice ; éviter quand même photos et logos réels dans les assets pour ne pas avoir à tout refaire. |
| **Jeu diffusé gratuitement** (itch.io, démo publique) | Déjà traiter comme un jeu vendu : la diffusion publique suffit à créer un risque d'image. |
| **Jeu vendu** | **Archétype nommé + nom parodique non trompeur** : « Rex Orbitan, le Magnat des fusées ». On reconnaît l'inspiration par le rôle et la satire, pas par le nom, le visage ou les marques. Aucune marque réelle (« Constellation Halo », pas Starlink). Personnes décédées depuis longtemps (Marie Curie, Einstein) : possibles en France, mais vérifier les droits post-mortem américains, la succession d'Einstein étant connue pour gérer activement son image sous licence. |

**Décision d'Hugo (2026-12-07)** : contre cette recommandation, les génies inspirés d'une personne réelle portent son vrai nom légèrement déformé, deux ou trois lettres changées, reconnaissable par tous (« Etton Musk »), et les entreprises des scandales réels sont parodiées de même (« Votalwagen »).
Le risque décrit ici est accepté pour l'instant, avec un avis d'avocat avant toute diffusion ; table et règles dans `rapport-noms-parodiques.md`.

- Je déconseille le nom parodique transparent du type « Elon Mosk » : il garde le risque de reconnaissance (Hart v. EA) sans la protection de l'archétype, et il vieillit mal si la personne change d'image.
- L'archétype a un avantage de design : un génie « Magnat des fusées » existe dans chaque nation (chinois, indien...), ce qui rend le système générique.
- Une fiche de génie peut garder une ligne de texte d'ambiance « inspiré des pionniers privés de l'espace du XXIe siècle », sans nommer qui que ce soit.

## 3. L'axe éthique et politique

### 3.1 Les jauges

Deux jauges au MVP, une troisième dans le jeu complet, toutes de 0 à 100, départ à 50.

| Jauge | Ce qu'elle mesure | MVP |
| --- | --- | --- |
| **Biosphère** | Santé des sols, de l'eau, de l'air, de la biodiversité autour de votre territoire | Oui |
| **Cohésion** | Justice sociale, confiance, stabilité : est-ce que la population suit | Oui |
| **Liberté** | Libertés publiques, presse, contre-pouvoirs | Plus tard |

Plus une variable **partagée** par tous les joueurs : le **Climat planétaire** (0 = stable, 100 = emballé), inspiré des climats de Civilization VI.

- Le Climat fait le pont avec la satire : ma pollution fait payer tout le monde, y compris moi, c'est la tragédie des communs.
- Il augmente avec la somme des émissions de tous les joueurs et ne redescend que lentement (inertie, comme dans la réalité).

Pourquoi pas plus : Stellaris et Endless Space montrent qu'au-delà de trois axes politiques, le joueur ne suit plus en temps réel ; Frostpunk fonctionne avec deux jauges (Espoir, Mécontentement) et c'est un jeu de gestion plus lent qu'un RTS.

### 3.2 Ce qui fait bouger les jauges

| Action | Biosphère | Cohésion | Climat | Gain économique immédiat |
| --- | --- | --- | --- | --- |
| Centrale à charbon / pétrole | -1 / min | 0 | +0,5 / min | Énergie +100 % par rapport au solaire, coût 50 % |
| Solaire, éolien, nucléaire | 0 | 0 | 0 | Énergie de base, coût plein |
| Raser une forêt | -3 par parcelle | 0 | +0,2 | Bois +200 en une fois |
| Exploitation agricole intensive (pesticides) | -0,5 / min | 0 | +0,1 | Nourriture +40 % |
| Agroécologie | +0,3 / min | +0,1 / min | 0 | Nourriture -10 % au départ, puis bonus (voir 3.3) |
| Mine à ciel ouvert sans remise en état | -2 en une fois, -0,3 / min | 0 | 0 | Métaux +30 % |
| Remise en état d'un site (ouvriers) | +5 | 0 | 0 | Coûte du temps d'ouvrier |
| Loi « Travail flexible » | 0 | -10 en une fois | 0 | Production +15 % |
| Loi « Services publics » (hôpital, école gratuits) | 0 | +0,5 / min | 0 | Coût d'entretien +10 % |
| Travail forcé de prisonniers (unités ennemies capturées) | 0 | -15 en une fois | 0 | Ouvriers gratuits |
| Arme chimique ou bombardement de civils | -10 | -10 | +1 | Fort avantage militaire local |
| Parc naturel, corridor écologique | +0,5 / min | +0,1 / min | 0 | Occupe du territoire |

- Chaque bâtiment ou loi affiche sa « fiche d'impact » dans l'infobulle : le joueur sait toujours ce qu'il choisit.
- La Biosphère se régénère d'elle-même de +0,2 / min si aucune action ne la dégrade, sauf sous 20 (seuil d'effondrement, plus de régénération).

### 3.3 Bonus et malus

| Jauge | 0-19 (effondrement) | 20-39 | 40-60 (neutre) | 61-80 | 81-100 |
| --- | --- | --- | --- | --- | --- |
| **Biosphère** | Nourriture -30 %, événements (sécheresse, pandémie) 2x plus fréquents | Nourriture -10 % | Aucun effet | Nourriture +15 %, santé des unités +10 % | Nourriture +30 %, régénération des ressources renouvelables +25 %, génies écologues 2x plus fréquents |
| **Cohésion** | Émeutes : 20 % des bâtiments bloqués par vagues, défections de génies | Production -10 %, débauchage possible | Aucun effet | PG +20 %, coût des unités -5 % | Moral : unités +10 % de dégâts en défense, coût du passage d'âge -10 % |
| **Climat (partagé)** | | | 0-40 : rien | 41-70 : tempêtes, -10 % nourriture pour tous | 71-100 : catastrophes régulières, montée des eaux qui détruit les bâtiments côtiers |

**Pourquoi la prédation donne un vrai avantage à court terme**

- Le charbon donne le double d'énergie pour la moitié du coût : un joueur prédateur peut passer à l'âge 2 environ 2 à 3 minutes avant un joueur vertueux, et faire une poussée militaire précoce.
- Le joueur vertueux paie l'agroécologie et les lois sociales avant d'en toucher les fruits.

**Pourquoi la vertu est légèrement favorisée sur la durée**

- Ses bonus sont multiplicatifs et s'accumulent (+30 % de nourriture, +20 % de PG, -10 % sur le passage d'âge), alors que les gains prédateurs sont surtout ponctuels.
- La prédation descend vers des seuils où les malus mordent, et le Climat, qui monte surtout à cause d'elle, touche tout le monde.
- Courbe cible à valider en jeu : prédateur devant entre la 5e et la 15e minute, croisement vers la 18e-22e minute, vertueux devant ensuite d'environ 10 à 15 % en économie.
- Une partie de 20 à 40 minutes laisse donc gagner les deux : le prédateur doit conclure tôt, le vertueux doit survivre à la première poussée.
- C'est la tension voulue par Hugo, et c'est une vraie asymétrie stratégique plutôt qu'une morale plaquée.

**La voie mixte « greenwashing »**

- Un joueur peut polluer puis remettre en état et construire des parcs : c'est permis, ça coûte du temps d'ouvrier, et l'infobulle du parc a une ligne satirique (« Compensation carbone certifiée par nos soins »).
- C'est une soupape qui évite qu'un mauvais départ condamne la partie.

### 3.4 Le ton politique sans casser le jeu

- Le jeu commente, il ne punit pas en dehors des règles affichées : conseillers en jeu, journaux télévisés satiriques entre les âges, titres de fin de partie différents.
- Fin de partie vertueuse : « Les historiens parleront d'une transition. »
- Fin de partie prédatrice : « Vous avez gagné. Les survivants vous en sont reconnaissants, ou ils le seront dès que l'air sera respirable. »
- Inspirations :
  - *Frostpunk* : les lois qui sauvent à court terme et qu'on regrette (travail des enfants, rations de sciure).
  - *Tropico* : la satire tendre du pouvoir et le ton.
  - *Terra Nil* : le plaisir de restaurer un écosystème, utilisé ici pour rendre la remise en état agréable visuellement (la carte reverdit).
  - *Democracy* : chaque politique a des effets chiffrés et visibles.
  - Kim Stanley Robinson (*Le Ministère du futur*, *Mars la rouge*) : la transition comme chantier technique et politique, pas comme sacrifice, ce qui justifie que la voie verte débloque de la technologie, pas seulement des contraintes.
  - Ursula K. Le Guin (*Les Dépossédés*) : une société frugale et solidaire qui produit des génies (Shevek), donc le bonus de PG lié à la Cohésion.
  - Le solarpunk : esthétique des âges avancés pour la voie vertueuse (villes végétalisées), à opposer à une esthétique rouille et néon pour la voie prédatrice.

### 3.5 Comment l'IA joue avec les jauges

Trois profils d'IA, choisis au début (ou tirés au hasard avec graine), qui utilisent tous le même moteur de décision par poids :

| Profil | Seuils cibles | Comportement |
| --- | --- | --- |
| **Prédateur** | Biosphère > 20, Cohésion > 30 | Charbon et mines dès le départ, poussée militaire à l'âge 2, remise en état seulement si une jauge approche de l'effondrement |
| **Pragmatique** | Jauges entre 40 et 60 | Mixte, s'adapte : si le joueur est prédateur, se protège et joue la durée ; si le joueur est vertueux, tente une poussée précoce |
| **Vertueux** | Biosphère > 60, Cohésion > 60 | Agroécologie, lois sociales, défense solide au début, vise la victoire de Transition |

- Règle commune : l'IA évalue chaque construction avec un score « gain économique - poids éthique x impact sur la jauge », le poids dépendant du profil et de la distance au seuil.
- Elle réagit aux seuils de l'adversaire : face à un joueur sous 40 de Cohésion, l'IA tente un débauchage de génie (jeu complet).
- Le niveau de difficulté joue sur la vitesse de décision et la qualité de micro, pas sur la triche éthique : l'IA subit les mêmes malus que le joueur.
- Au MVP, un seul profil Pragmatique suffit, avec deux paramètres exposés (agressivité, poids éthique) pour fabriquer les deux autres plus tard.

## 4. Conditions de victoire

| Victoire | Condition | Voie favorisée | MVP |
| --- | --- | --- | --- |
| **Conquête** | Détruire le Siège de gouvernement adverse | Toutes, surtout prédatrice | Oui |
| **Ascension** | Être le premier à terminer le passage au type I de Kardashev (le dernier âge du MVP) et tenir 3 min | Toutes | Oui |
| **Transition** | Atteindre l'âge final avec Biosphère et Cohésion au-dessus de 70 et le Climat sous 50 : la victoire est validée immédiatement, sans les 3 min d'attente de l'Ascension | Vertueuse | Oui, c'est le cœur de l'axe éthique |
| **Hégémonie diplomatique** | Contrôler les votes d'une assemblée internationale (multijoueur, ou plusieurs IA) | Cohésion et Liberté hautes | Plus tard |
| **Effondrement** | Défaite commune : Climat à 100 pendant 5 min, tout le monde perd | Aucune | Plus tard, en option « mode réaliste » |

- La Transition n'est pas une victoire séparée longue à atteindre : c'est une Ascension plus rapide, donc la vertu reste dans la course de vitesse au lieu d'ouvrir un autre jeu.
- Le prédateur garde deux chemins (Conquête, Ascension) et un vrai avantage de tempo pour les atteindre.

## 5. MVP strict et suite

### 5.1 MVP strict

| Système | Contenu MVP |
| --- | --- |
| Nations | États-Unis, Chine, France (minimum : États-Unis, Chine) |
| Génies | Points de génie via éducation, recherche et investissement ; choix 1 parmi 3 ; 1 à 3 emplacements ; bâtiment-vitrine attaquable ; mise hors jeu 2 min ; 3 génies par nation plus 2 universels, soit 11 génies au total, tous en archétypes avec noms fictifs |
| Jauges | Biosphère et Cohésion, plus le Climat partagé |
| Actions éthiques | 6 à 8 choix : 2 types d'énergie, 2 types d'agriculture, 1 mine, 1 remise en état, 2 lois |
| Victoires | Conquête, Ascension, Transition |
| IA | Un profil Pragmatique paramétrable |
| Ton | Infobulles satiriques et deux écrans de fin de partie différents |

### 5.2 Plus tard

- Les 3 autres nations (Inde, Brésil, Nigeria), puis les extensions.
- Jauge Liberté et lois associées (surveillance, censure, presse libre).
- Débauchage et défection des génies, Influence comme ressource diplomatique.
- Profils d'IA Prédateur et Vertueux, puis IA qui change de profil en cours de partie.
- Hégémonie diplomatique et Effondrement commun.
- Journaux télévisés satiriques entre les âges et esthétique solarpunk ou rouille et néon selon la voie suivie.
- Génies propres aux âges type II et type III (à concevoir avec les designers de ces âges).

### 5.3 Risques et points à trancher par Hugo

- **Satire des nations réelles** : même équilibrée, une nation « Chine » ou « États-Unis » expose à des réactions politiques et à des problèmes de distribution sur certains marchés ; alternative : nations fictives transparentes, mais on perd l'idée de « vraie vie ».
- **Noms des génies** : archétypes avec noms fictifs recommandés dès le prototype, pour ne pas devoir refaire les assets avant la vente.
- **Chiffres** : ceux de ce document sont des points de départ ; la courbe de croisement vers la 20e minute est l'objectif à mesurer en priorité dans les premiers tests de jeu.

## Sources

- [Noriega v. Activision, analyse Fenwick](https://www.fenwick.com/insights/publications/litigation-alert-california-superior-court-finds-use-of-likeness-of-former-panamanian-dictator-manuel-noriega-in-video-game-transformative)
- [Noriega, PC Gamer](https://www.pcgamer.com/au/manuel-noriegas-black-ops-2-lawsuit-is-tossed-out-of-court)
- [Lohan perd en appel contre GTA V, Game Developer](https://gamedeveloper.com/business/lindsay-lohan-loses-right-of-publicity-appeal-against-grand-theft-auto-v)
- [Lohan v. Take-Two, Volokh Conspiracy](https://reason.com/volokh/2018/01/03/lindsay-lohan-grand-theft-auto-v-the-fir/printer/)
- [Hart v. Electronic Arts, décision du 3e circuit (EFF)](https://eff.org/files/hart_v._ea_3rd_cir_decision_copy.pdf)
- [Hart v. EA, analyse Crowell](https://www.crowell.com/en/insights/client-alerts/third-circuit-finds-that-use-of-a-college-football-player-s-likeness-in-a-video-game-violates-his-right-of-publicity)
- [Droit à l'image et article 9 du Code civil, ministère de l'Économie](https://www.economie.gouv.fr/node/37046)
- [Recueil Dalloz 1999, commentaire sur le jeu « Jean-Marie jeu national »](https://actu.dalloz-etudiant.fr/fileadmin/actualites/pdfs/D1999-541.pdf)
- [Droit à l'image des célébrités après leur mort, Actu-Juridique](https://www.actu-juridique.fr/administratif/les-celebrites-ont-elles-toujours-un-droit-a-limage-meme-apres-leur-mort/)
- [Dirigeants de Civilization VI, wiki](https://civilization.fandom.com/wiki/Leaders_(Civ6))
- [Democracy 4, artwork des ministres, blog Positech](https://www.positech.co.uk/cliffsblog/2019/08/15/democracy-4-ministerial-artwork/)
