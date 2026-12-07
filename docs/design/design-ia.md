# L'IA au centre de la partie : curseur d'accélération, paliers, risque et course entre nations

Document de game design, 7 décembre 2026.
Il répond à la demande de Hugo : « L'IA, c'est vraiment un truc de ouf. Dans le jeu, à mon avis, ça doit avoir un rôle central. Avec les trucs d'accélération à curseur et tout. »
Il s'appuie sur `GDD.md` (qui fait foi), `design-critique-sociale.md` (le Dossier et les scandales), `design-age2-planetaire.md` (section 7, l'IA de l'âge 2) et les chiffres en jeu de `src/Sim/Content/GameContent.Age1Systems.cs` et `GameContent.cs`.
Les faits réels cités ont été vérifiés par recherche web le 7 décembre 2026, avec la source à côté ; ce qui vient de ma mémoire est signalé « de mémoire ».
Tous les chiffres de jeu sont des points de départ à mesurer en headless, pas des valeurs validées.

## 0. La thèse en cinq lignes

L'IA n'est pas une branche de l'arbre technologique : c'est un **réglage national permanent**, le curseur d'accélération, qui pèse sur toute la partie à chaque minute.
Accélérer donne des pouvoirs qui changent la façon de jouer (ouvriers robots, un conseiller qui gère l'économie à votre place, des drones qui n'ont pas besoin de pilote, une victoire alternative).
Accélérer remplit aussi une jauge de **Risque IA** qui déclenche des incidents gradués, et une catastrophe qui frappe tout le monde, comme le Climat.
Ralentir seul est dangereux, parce que l'adversaire qui accélère prend une avance stratégique : c'est un dilemme du prisonnier jouable, avec un traité possible et la tentation de le trahir.
Le jeu ne dit pas « l'IA, c'est mal » : il fait jouer la question réelle de 2025-2050, qui est celle du rythme, de qui en profite et de qui paie les accidents.

## 1. Le curseur d'accélération

### 1.1 Le principe

- Chaque nation a un curseur à cinq crans, toujours visible dans la barre du haut, à côté de la Cohésion.
- Il pilote le rythme du **Progrès IA** (section 2), la consommation des centres de données, le Risque IA (section 3) et quelques effets économiques immédiats.
- La partie commence au cran 2, « Laisser-faire » : c'est le statu quo, et le nom est déjà une prise de position (en 2025, ne rien décider revient à laisser le marché accélérer).
- Changer de cran passe par une `Command`, comme les décrets, donc compatible lockstep et replays.

### 1.2 Les cinq crans

| Cran | Nom | Progrès IA | Recherche | Centres d'affaires | MW par centre de données | Risque IA par minute | Cohésion cible | Dossier par minute |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 0 | Prudence | x0.5 | -5 % | 0 | 6 MW | -2 | +5 | 0 |
| 1 | Encadrement | x0.75 | 0 | 0 | 8 MW | -0.5 | +2 | 0 |
| 2 | Laisser-faire (départ) | x1 | +5 % | +5 % | 10 MW | +1 | 0 | 0 |
| 3 | Course | x1.5 | +10 % | +15 % | 15 MW | +3 | -3 | +0.5 |
| 4 | Accélération totale | x2.25 | +20 % | +25 % | 20 MW | +6 | -8 | +1.5 |

Lecture par rapport aux décrets existants :

- L'Accélération totale donne le même bonus de Centres d'affaires que le Paradis fiscal (+25 %) : c'est la bulle de valorisation de l'IA.
- Elle coûte moins de Cohésion que le Paradis fiscal (-8 contre -15), parce que son vrai coût est ailleurs : le Risque, les MW et le Dossier.
- La Cohésion rejoint sa cible à 5 points par minute, comme aujourd'hui : le gain de l'accélération est immédiat, la facture sociale arrive quelques minutes plus tard.
- La Prudence donne +5 de Cohésion cible, soit un tiers du chemin entre le départ (60) et le seuil de bonus (70, qui donne +10 % de production, recherche et collecte et la défense à domicile).

### 1.3 L'inertie, une règle asymétrique

- **Monter d'un cran est immédiat.**
- **Descendre d'un cran prend 60 secondes**, pendant lesquelles l'ancien cran reste actif (« Les contrats d'électricité sont signés pour vingt ans »).
- On ne peut pas descendre de plus d'un cran à la fois.

Pourquoi : un joueur qui voit son Risque monter ne peut pas tout couper en un clic juste avant le seuil.
L'accélération engage, comme dans la réalité, où les investissements dans les centres de calcul se décident des années avant leur mise en service.
C'est aussi ce qui rend la course lisible : l'adversaire voit qu'on monte, et il sait qu'on ne redescendra pas vite.

### 1.4 Ce que le curseur ne fait pas

- Il ne débloque rien à lui seul : sans centre de données, le Progrès IA reste nul, quel que soit le cran.
- Il ne verrouille aucune voie : un joueur prudent peut tout atteindre, plus tard, et un joueur accéléré peut redescendre, lentement.

## 2. La piste IA en paliers

### 2.1 Le Progrès IA

- Le Progrès IA est un compteur national (entier), pas un stock qu'on dépense : il ne contredit donc pas l'arbitrage 2 du GDD (pas de ressource Données dans le MVP).
- Chaque **Centre de données** ajoute 1 point toutes les 10 s au cran Laisser-faire, multiplié par le cran.
- Le **Laboratoire d'IA** (bâtiment unique) ajoute 0.5 point toutes les 10 s et sert de bâtiment de recherche pour les technologies IA.
- Un déficit d'énergie ralentit le Progrès au ratio produit / consommé, comme la recherche aujourd'hui.

### 2.2 Les paliers de l'âge 1

| Palier | Nom | Seuil de Progrès | Ce qui change dans la façon de jouer |
| --- | --- | --- | --- |
| 1 | Assistants | 30 | **Conseiller IA, niveau 1** : les Ouvriers inactifs retournent seuls à la ressource la plus proche, et le Centre de gouvernement peut produire des Ouvriers en continu (file répétée). Recherche +10 %. |
| 2 | Automatisation | 120 | **Robots ouvriers** au Complexe industriel. **Pilote économique** : le joueur fixe une cible de répartition (par exemple 40 % Nourriture, 40 % Matériaux, 20 % Crédits) et l'IA affecte les Ouvriers, pose les Fermes et les Quartiers. Choc de l'emploi (section 4.3). |
| 3 | Agents autonomes | 300 | **Drones autonomes** au Complexe industriel. **Découverte accélérée** : la jauge de génie avance deux fois plus vite, et une fois pleine une seconde fois, elle permet d'accueillir un génie universel de l'IA (section 4.5). |
| 4 | IA générale (prototype) | 600 | **Projet planétaire conçu par l'IA** : -25 % de coût et 60 s de moins. Débloque le projet **Singularité**, victoire alternative (section 4.7). Toutes les recherches x2 plus rapides. |

### 2.3 Le rythme attendu

Hypothèse : un premier centre de données à la minute 3, un deuxième à la minute 8, un troisième à la minute 14, sans compter le Laboratoire d'IA (calcul : 6 points par minute et par centre au cran Laisser-faire, multipliés par le cran).

| Cran tenu | Palier 1 | Palier 2 | Palier 3 | Palier 4 |
| --- | --- | --- | --- | --- |
| Prudence | ~min 10 | ~min 22 | ~min 41, hors d'une partie normale | hors d'atteinte à l'âge 1 |
| Laisser-faire | ~min 8 | ~min 15 | ~min 25 | ~min 42, hors d'une partie normale |
| Accélération totale | ~min 5 | ~min 10 | ~min 16 | ~min 23 |

Le palier 4 à l'âge 1 est donc réservé à ceux qui accélèrent (ou qui multiplient les centres de données en Course), ce qui est le pari voulu.

### 2.4 Les unités et les gains en détail

**Robot ouvrier** (palier 2, Complexe industriel) :
- 80 Matériaux + 40 Crédits, 1 MW, aucune Nourriture.
- Collecte +40 % par rapport à un Ouvrier, ne construit pas.
- Chaque Robot baisse la Cohésion cible de 0.5 point (chômage), plafonné à -15, sauf avec le décret Dividende de l'automatisation (section 4.3).

**Drone autonome** (palier 3, Complexe industriel) :
- 70 Matériaux + 60 Crédits, 1 MW, 0 de population (pas de pilote), dégâts du Drone d'attaque +10 %.
- **Il est produit même pendant les émeutes**, qui bloquent aujourd'hui toute production d'unités sous 15 de Cohésion.
  C'est la réponse prédatrice au peuple qui se révolte : une armée qui ne fait pas grève.
- Il reste un drone : le Fantassin le bat toujours (triangle existant), donc le joueur prudent n'est pas sans défense.
- Il peut se retourner (incident de niveau 4, section 3.3).

**Conseiller IA et Pilote économique** :
- C'est littéralement le bot du jeu (`src/Bots`) qui joue une partie de votre économie.
- Il tourne sur la machine du joueur qui l'a activé et envoie des `Command` par le `ICommandChannel`, exactement comme un humain : rien ne change pour le déterminisme ni pour le lockstep.
- Il libère de l'attention pour la guerre, ce qui change vraiment le jeu dans un RTS, plus qu'un bonus de +X %.
- Il peut se tromper (incident « Hallucination coûteuse »), ce qui en fait aussi un risque.

### 2.5 La piste aux âges suivants

| Âge | Paliers | Lien avec le document de l'âge |
| --- | --- | --- |
| 1 Contemporain | Assistants, Automatisation, Agents autonomes, IA générale (prototype) | Ce document |
| 2 Planétaire | IA générale déployée, Superintelligence (l'« Esprit ») | Remplace les niveaux 1 à 4 de la section 7 du rapport âge 2 : ses niveaux 1 à 3 (Outils, Agents, Intelligence générale) sont désormais joués à l'âge 1 |
| 3 Stellaire | Esprits téléchargés, Conseil synthétique, navires-esprits | Section 1.5 du rapport âges 3-4 |
| 4 Galactique | Le Choeur (esprits libres) ou l'Avaleur (esprits asservis) | Section 2.5 du rapport âges 3-4 |

Héritage au passage d'âge : la jauge d'Alignement de l'âge 2 démarre à **100 moins le Risque IA final de l'âge 1**.
Une nation qui a accéléré sans sûreté arrive à l'âge 2 avec une IA plus avancée et moins fiable : la dette de sûreté se transmet, comme le Climat.

## 3. Le risque et l'alignement

### 3.1 La jauge de Risque IA

- Une jauge nationale de 0 à 100, départ 0, visible par son propriétaire ; l'adversaire en voit une estimation par tranches de 25 (sauf espionnage ou traité).
- Ce qui la fait monter :
  - le cran du curseur (tableau 1.2) ;
  - chaque palier atteint ajoute +0.5 par minute (la capacité elle-même est un risque), soit +2 au palier 4 ;
  - le décret Bac à sable réglementaire (+1 par minute) et le projet Singularité en cours (+3 par minute).
- Ce qui la fait baisser :
  - la Prudence et l'Encadrement (tableau 1.2) ;
  - la technologie Recherche en sûreté (-2 par minute) et Interprétabilité (-1 par minute) ;
  - le décret Agence de sûreté de l'IA (-2 par minute) ;
  - le Traité international (-1 par minute) ;
  - chaque incident : -10 (« Un comité a été créé »).
- Arithmétique entière en centièmes de point, comme le reste de la simulation.

### 3.2 Le tirage des incidents

- Même mécanique que les scandales du Dossier : toutes les 30 s, chance d'incident de **Risque / 4 %**, tirée par `DetRandom` dans un ordre fixe des joueurs.
- L'incident tiré est choisi au hasard parmi les niveaux débloqués par le Risque actuel (tableau 3.3).
- Arrivée à 100, la jauge déclenche la catastrophe sans tirage.

Calcul d'équilibre (l'objectif est qu'une accélération sans sûreté finisse mal, mais pas tout de suite) :

- Avec une hausse nette de H points par minute et des incidents qui retirent 10 points à un rythme de Risque / 200 par minute, la jauge tend vers 20 x H.
- Accélération totale au palier 4 sans sûreté : H = 6 + 2 = 8, la jauge tend vers 160, donc elle atteint 100 environ 20 minutes après le passage en Accélération totale (calcul : 160 x (1 - e^(-t/20)) = 100 donne t ≈ 20).
  Un joueur qui accélère dès la minute 5 et ne fait rien d'autre frôle la catastrophe vers la minute 25, quand il atteint le palier 4 : c'est exactement le pari.
- Accélération totale avec Recherche en sûreté et Agence de sûreté : H = 4, la jauge tend vers 80, jamais de catastrophe, mais un incident toutes les 2 à 3 minutes.
- Course sans sûreté : H = 5, tend vers 100 sans l'atteindre : risqué, rarement fatal.
- Laisser-faire : tend vers 40 à 60 selon les paliers ; Prudence : proche de 0.

L'accélération gagnante est donc l'accélération **avec** sûreté, qui coûte du temps de recherche, de l'argent et 10 % de Progrès : c'est le message, porté par l'arithmétique.

### 3.3 Les incidents gradués

| Niveau | Risque minimal | Incident | Effet | Cas réel d'inspiration (fiche Codex) |
| --- | --- | --- | --- | --- |
| 1 | 0 | Panne géante | Centres de données et Conseiller IA à l'arrêt 30 s | Générique |
| 1 | 0 | Hallucination coûteuse | Le Pilote économique fait une erreur : 10 % du stock d'un type de ressource perdu, ou une construction inutile posée | Un tribunal canadien a jugé Air Canada responsable des fausses informations données par son chatbot (février 2024) ; à New York, des avocats ont reçu 5 000 dollars d'amende pour des jurisprudences inventées par ChatGPT (juin 2023) |
| 2 | 25 | Fraude par hypertrucage (deepfake) | Perte de 15 % des Crédits (« virement urgent du directeur financier ») | Arup a perdu environ 25 millions de dollars après une visioconférence où le directeur financier et des collègues étaient des hypertrucages (Hong Kong, 2024) |
| 2 | 25 | Désinformation électorale | Scandale lié au Dossier (section 4.4) : Dossier +15, et tirage de scandale immédiat | Appels automatiques imitant la voix du président américain avant la primaire du New Hampshire : amende de 6 millions de dollars de la FCC (2024) |
| 3 | 50 | Cyberattaque autonome | 2 bâtiments au hasard coupés 45 s (jamais le Centre de gouvernement ni le Centre spatial) | Générique |
| 3 | 50 | Biais de masse | Le Pilote économique refuse un type de ressource pendant 2 min ; Cohésion -5 | Générique |
| 4 | 75 | Drones qui se retournent | 30 % de vos Drones autonomes deviennent neutres hostiles pendant 60 s | Fiction (section 6) |
| 5 | 100 | **Perte de contrôle** (catastrophe) | Section 3.4 | Fiction et scénarios prospectifs (section 6) |

Règles communes, reprises des scandales pour ne pas laisser un dé décider d'une partie :

- Un incident ne détruit jamais le Centre de gouvernement ni le Centre spatial.
- Il ne tue aucune unité : les drones retournés redeviennent les vôtres à la fin de l'effet, s'ils ont survécu.
- Avec la technologie Interprétabilité, chaque incident est tiré un niveau plus bas (minimum 1).

### 3.4 La catastrophe : Perte de contrôle

Comme le Climat, elle profite à un seul joueur avant et frappe tout le monde après.

| Pour qui | Effet |
| --- | --- |
| Tous les joueurs | Krach : 30 % des Crédits perdus ; Cohésion actuelle -10 ; tous les centres de données à l'arrêt 2 min ; **tous les Drones autonomes de tous les joueurs** deviennent une faction neutre hostile pendant 90 s (« ils ne distinguent plus les drapeaux ») |
| Le joueur responsable, en plus | Progrès IA divisé par deux (on perd un palier ou deux), la moitié de ses centres de données détruits, Cohésion -10 de plus |
| Après | Le Risque du responsable retombe à 40 |

- Un panneau **Responsabilité IA**, sur le modèle de celui du Climat, montre la part de chaque nation dans le Risque cumulé depuis le début.
- **Seconde catastrophe dans la même partie : défaite commune**, tout le monde perd, avec un écran de fin propre (« Personne n'a gagné. Techniquement, l'IA non plus. »).
  C'est la seule façon de perdre à deux du jeu, et elle n'arrive qu'après un premier avertissement que tout le monde a vu.

### 3.5 La course : un dilemme du prisonnier jouable

Le cœur du système est que **ralentir seul coûte quelque chose**, sinon il n'y a pas de dilemme.

**L'écart stratégique** : si l'adversaire a au moins 2 paliers d'avance sur vous,
- ses Drones autonomes et son unité cyber font +25 % de dégâts contre vous ;
- il voit votre brouillard de guerre autour de votre Centre de gouvernement (« Il lit vos mails ») ;
- votre jauge de génie avance 25 % moins vite (« Les talents partent là où sont les puces »).

La matrice des gains, pour deux nations, à 25 minutes de jeu (estimations à mesurer en headless) :

| | L'autre reste prudent | L'autre accélère |
| --- | --- | --- |
| **Je reste prudent** | Partie classique : Projet planétaire vers la minute 25, Cohésion haute des deux côtés, aucun incident | Il prend l'écart stratégique vers la minute 12 ; je dois le punir militairement (le Fantassin bat le drone) ou attendre sa catastrophe, que je paierai aussi |
| **J'accélère** | J'ai l'écart stratégique, le palier 4 vers la minute 25 et une Singularité possible ; je porte seul le Risque, mais la catastrophe frapperait les deux | Deux jauges qui montent : la première catastrophe arrive tôt, la seconde (défaite commune) devient probable |

- La meilleure réponse individuelle est d'accélérer, le meilleur résultat collectif est de ne pas le faire : c'est la définition du dilemme du prisonnier.
- Ce qui le rend jouable et pas seulement théorique : l'information est partielle (le Risque adverse par tranches de 25), l'inertie du curseur rend les intentions lisibles, et le traité permet de sortir du dilemme, ou de trahir.

### 3.6 Le traité international

**Entre joueurs (multijoueur, ou contre le bot)** :
- Un joueur propose le **Traité sur l'IA de pointe** par une `Command` ; l'autre accepte ou refuse dans les 30 s (refus par défaut).
- Effets pour les signataires : curseur plafonné à Laisser-faire, Risque -1 par minute, Cohésion cible +5, et inspections (chacun voit le cran, le palier et le Risque exact de l'autre).
- **Sortie ouverte** : préavis de 60 s visible par l'autre, puis Cohésion cible -5 pendant 5 minutes.
- **Trahison** : le bâtiment **Laboratoire clandestin** (400 Mat + 300 Cr, invisible pour l'adversaire hors vision directe) produit du Progrès comme un centre de données en Course, sans apparaître aux inspections, mais remplit le Dossier de +3 par minute.
  S'il est découvert (vision directe, unité cyber, ou scandale du Dossier qui sort sur lui) : le traité est rompu, vous perdez 10 de Cohésion actuelle, et l'adversaire gagne « l'effet Spoutnik », +20 % de recherche pendant 5 minutes.
- Le bot signe selon son profil : le profil vertueux signe et respecte, le prédateur signe et construit un Laboratoire clandestin, le pragmatique signe si son Risque dépasse 50.

**Sans l'autre joueur, le décret Gouvernance de l'IA** (au Centre de gouvernement, sur le modèle à trois états) :

| Statu quo | Vertueux | Prédateur |
| --- | --- | --- |
| Rien | **Agence de sûreté de l'IA** : Risque -2 par minute, Progrès -10 %, Cohésion cible +3 | **Bac à sable réglementaire** : Progrès +20 %, Risque +1 par minute, Dossier +1 par minute |

**L'événement mondial Sommet international**, toutes les 8 minutes : il propose automatiquement le traité aux deux joueurs.
Signer le texte sans le traité contraignant est possible (« Déclaration commune ») : Cohésion +2 pendant 2 minutes, aucun autre effet.
C'est la satire des déclarations réelles : la Déclaration de Bletchley (novembre 2023) a été signée par 28 pays et l'Union européenne, dont les États-Unis et la Chine, sans feuille de route contraignante selon ses critiques.

## 4. Les liens avec les autres systèmes

### 4.1 Énergie : le centre de données, nouveau gros consommateur

- Un centre de données consomme de 6 à 20 MW selon le cran (tableau 1.2), soit entre un Centre d'affaires (5 MW) et un Centre spatial (20 MW).
- Trois centres en Accélération totale consomment 60 MW, une centrale thermique et demie : le chemin le plus rapide vers ces MW est fossile, et c'est là que l'IA rejoint le Climat sans règle de plus.
- En chiffres réels : l'Agence internationale de l'énergie (AIE) estime la consommation des centres de données à environ 415 TWh en 2024, environ 1.5 % de l'électricité mondiale, et projette environ 945 TWh en 2030 dans son scénario de base, l'essentiel de la hausse venant des serveurs accélérés liés à l'IA.
  Le jeu exagère cette part (60 MW sur un objectif de 400 MW, 15 %) pour que le choix se sente : à dire dans le Codex.
- La technologie **Optimisation des réseaux par l'IA** [V] (palier 2) : Parcs solaires +10 % de MW, centres de données -20 % de consommation.
  L'IA peut aussi servir la transition, ce qui évite le discours « la technologie, c'est le mal ».

### 4.2 Climat et eau

- Pas de nouvelle ressource Eau : le refroidissement entre en concurrence avec l'agriculture.
  Chaque centre de données baisse le rendement de vos Fermes de 2 % (4 % en Course et au-dessus), plafonné à -15 %.
- Au palier climatique Sécheresses (+2.5 °C), les centres de données perdent 20 % de Progrès (refroidissement rationné).
- En chiffres réels : une étude de l'université de Californie à Riverside (« Making AI Less Thirsty ») rapporte une hausse d'environ 20 % de l'eau consommée par les centres de données de Google et d'environ 34 % pour Microsoft entre 2021 et 2022, et estime l'entraînement de GPT-3 à 5.4 millions de litres d'eau au total.

### 4.3 Cohésion : l'automatisation et l'emploi

- **Choc de l'emploi** : au palier 2, Cohésion cible -5, plus -0.5 par Robot ouvrier (plafond -15).
- Nouveau décret **Partage des gains de l'IA** :

| Statu quo | Vertueux | Prédateur |
| --- | --- | --- |
| Rien | **Dividende de l'automatisation** : -1 Crédit/s, annule le Choc de l'emploi et le malus des Robots, Cohésion cible +5 | **Captation actionnariale** : Centres d'affaires +20 %, Cohésion cible -5, Dossier +1 par minute |

- Le Revenu universel du rapport âge 1 devient cette option, pour ne pas avoir deux mécaniques qui font la même chose.
- Repère réel : en 2024, Klarna annonçait que son assistant IA faisait le travail de 700 agents du service client ; en 2025, l'entreprise recrutait de nouveau des humains, son dirigeant reconnaissant que le coût avait trop pesé sur la qualité (l'entreprise le présente comme un modèle hybride, pas comme un recul).

### 4.4 Dossier et scandales : surveillance et hypertrucages

Le Dossier est défini dans `design-critique-sociale.md` (section 3) et n'est pas encore codé : ces liens arrivent avec lui.

| Source | Dossier |
| --- | --- |
| Course / Accélération totale | +0.5 / +1.5 par minute (lobbying, contournement des règles) |
| Bac à sable réglementaire, Captation actionnariale | +1 par minute chacun |
| Technologie **Surveillance algorithmique** [P] (palier 2) : plus d'émeutes, unités cyber ennemies révélées, Cohésion cible -10 | +1.5 par minute, scandales du cas 4 « Tout écouter » |
| Action **Usine à hypertrucages** [P] (palier 2, 200 Cr, recharge 4 min) : l'adversaire subit un tirage de scandale immédiat avec un Dossier compté +15 | +10 d'un coup |
| Laboratoire clandestin | +3 par minute |

- Avec les **Médias aux ordres**, l'IA devient propagande : Cohésion cible +3 de plus (« Tout va très bien, et c'est l'IA qui le dit »), mais les incidents de désinformation chez vous comptent double dans le Dossier.
- Avec la **Presse libre**, les incidents de niveau 2 coûtent moitié moins : une société informée détecte mieux les faux.

### 4.5 Génies : trois archétypes de l'IA, avec leur travers

Noms inventés, non dérivés de personnes réelles, selon la règle de `design-critique-sociale.md` (section 4.1).

| Génie | Nation | Profil d'inspiration (rôle) | Bonus | Travers satirique |
| --- | --- | --- | --- | --- |
| **Silas Moreau-Haven, le Patron du laboratoire d'IA** | États-Unis | Dirigeants des grands laboratoires privés d'IA | Progrès IA +30 %, premier palier immédiat à l'accueil | « La sûreté est notre priorité absolue » : tant qu'il est là, le curseur ne peut pas descendre sous Laisser-faire (il menace de partir chez l'adversaire), Risque +0.5 par minute. Une fois par partie, action « Lettre ouverte » : il appelle à une pause de six mois ; Cohésion +5, et rien d'autre ne change |
| **Chen Lingxi, l'Ingénieure du modèle frugal** | Chine | Équipes qui entraînent des modèles performants avec peu de calcul | Centres de données -30 % de MW, Progrès +15 % | « Sous embargo » : centres de données +25 % de coût en Matériaux tant que l'adversaire a les États-Unis (contrôles à l'exportation des puces, de mémoire) ; ses modèles ouverts donnent aussi +10 % de Progrès à l'adversaire |
| **Dr Ilse Wardell, la Chercheuse en sûreté** | Universel (palier 3) | Chercheurs en alignement et lanceurs d'alerte des laboratoires | Risque -2 par minute, voit le Risque exact de l'adversaire, Interprétabilité gratuite | « Elle a raison en public » : si votre Risque dépasse 50, Cohésion -2 toutes les 5 minutes (ses tribunes) ; après 3 minutes en Accélération totale, elle démissionne avec une lettre publique : Dossier +15 |

- Le génie universel arrive par la **Découverte accélérée** du palier 3, ce qui suppose le multi-génies prévu à l'étape 4 de `design-critique-sociale.md` ; avant cela, elle peut remplacer le tirage par défaut.
- La Chercheuse en sûreté est la seule figure dont le travers est d'avoir raison, comme la Lanceuse d'alerte du document critique : les deux peuvent devenir une même famille de génies « contre-pouvoirs ».

### 4.6 Projet planétaire et âges suivants

- Palier 4 : Projet planétaire -25 % de coût et 60 s de moins sur ses 3 minutes.
  Avec la Constellation du génie américain (-20 %), un joueur américain accéléré peut lancer le Projet très tôt : c'est voulu, la fenêtre de riposte de l'adversaire est alors la vraie partie.
- Le projet est plus fragile chez un accéléré : une Perte de contrôle pendant le compte à rebours le met en pause 2 minutes (centres de données à l'arrêt).
- Passage à l'âge 2 : palier IA et Risque final hérités (section 2.5).

### 4.7 L'IA comme victoire alternative ou comme défaite

**Victoire par Singularité** :
- Prérequis : palier 4, Laboratoire d'IA, et un Risque sous 75 au lancement.
- Coût : 1000 Matériaux + 2000 Crédits ; durée 3 minutes, adversaire averti, comme le Projet planétaire.
- Pendant le compte à rebours, le Risque monte de +3 par minute.
- À la fin, tirage unique : chance de succès de **100 moins le Risque** en %.
  - Succès : victoire (« Superintelligence alignée. Sa première décision : la semaine de quatre jours. »).
  - Échec : Perte de contrôle immédiate pour tout le monde, et **défaite du joueur qui l'a lancée**.
- Contre-jeu de l'adversaire : détruire le Laboratoire d'IA annule le projet ; ou faire monter le Risque du lanceur (Usine à hypertrucages, cyberattaques), ce qui baisse ses chances au lieu de l'arrêter.
- Un joueur qui a accéléré avec sûreté (Risque autour de 30) a environ 70 % de chances ; un joueur qui a accéléré sans sûreté (Risque 70) en a 30 : la victoire de l'accélération existe, la sûreté la rend probable.

**Défaites par l'IA** : la Singularité ratée (défaite du lanceur) et la seconde Perte de contrôle (défaite commune).

### 4.8 Équilibre : les deux voies doivent pouvoir gagner

**L'accélération maximale gagne** si elle est convertie vite : écart stratégique vers la minute 12, drones autonomes produits même en crise sociale, Projet planétaire réduit ou Singularité vers la minute 25.
Elle perd si elle oublie la sûreté ou si l'adversaire la punit avant le palier 3.

**La prudence n'est pas une punition** :
- Cohésion haute (bonus de 10 % sur production, recherche et collecte, et défense à domicile +35 %), pas d'incidents, MW économisés qui facilitent la voie Transition du Projet planétaire (70 % de MW propres, 1500 + 1500 au lieu de 2500 + 2500).
- Le Fantassin bat le drone autonome, et une attaque tôt contre les centres de données (bâtiments qui consomment, peu solides : 600 PV) freine l'accélérateur.
- La catastrophe frappe le responsable deux fois plus fort, et l'image du prudent qui attend la faute de l'autre est une vraie stratégie.

**Objectifs mesurables en headless** (nouveau profil de bot `accelerationist`) :
- Sur 40 parties `--profiles accelerationist,virtuous`, taux de victoire de l'accélérationniste entre 45 et 60 %.
- Moins d'une partie sur trois avec une Perte de contrôle quand un seul joueur accélère avec sûreté ; plus de la moitié quand il accélère sans sûreté.
- Défaite commune dans moins de 10 % des parties où les deux accélèrent avec sûreté, plus de 40 % sans sûreté.
- Le headless affiche par joueur : cran moyen, palier atteint et minute, Risque maximal, incidents par niveau, catastrophes.

## 5. Ce que ça donne à l'écran

### 5.1 Bâtiments

| Bâtiment | Coût | Énergie | Rôle | Image |
| --- | --- | --- | --- | --- |
| **Centre de données** | 200 Mat + 150 Cr, 600 PV | -6 à -20 MW selon le cran | Progrès IA | Un bloc aveugle et long, des tours de refroidissement qui fument plus fort quand le curseur monte, des voyants bleus la nuit |
| **Laboratoire d'IA** (unique) | 300 Mat + 200 Cr | -5 MW | Recherche des technologies IA, Progrès +0.5/10 s, projet Singularité | Un campus de verre, une pelouse impeccable, un panneau « Pour le bien de l'humanité » |
| **Laboratoire clandestin** | 400 Mat + 300 Cr | -10 MW | Progrès hors traité | Un entrepôt anonyme, « Logistique Delta SARL » |

Les modèles suivent `docs/design/direction-artistique.md` : un fichier par modèle dans `art/models/`, une ligne dans `ModelRegistry`.

### 5.2 Unités

- **Robot ouvrier** : silhouette quadrupède basse, plus lisible qu'un humanoïde à la taille RTS, couleur de nation sur le dos.
- **Drone autonome** : plus petit que le Drone d'attaque, en essaim de trois à l'écran, avec une lueur rouge quand il est retourné.

### 5.3 Interface

- **Le curseur** dans la barre du haut : cinq crans, une couleur qui va du vert au rouge, et une flèche qui clignote pendant les 60 s d'une descente en cours.
- **L'Horloge de l'IA** à côté : la jauge de Risque affichée comme une horloge (« 7 minutes avant minuit »), sur le modèle de l'Horloge de l'Apocalypse ; elle montre aussi le Risque estimé de l'adversaire en tranches.
- **Le panneau Responsabilité IA**, frère du panneau Climat.
- **Les incidents** en bandeau de journal, comme les scandales : un titre satirique, puis une ligne factuelle des effets.
- **Le Pilote économique** : trois curseurs de répartition (Nourriture, Matériaux, Crédits) dans le panneau du Centre de gouvernement, et une petite icône sur les Ouvriers gérés par l'IA.

### 5.4 Le ton : exemples de textes

La satire vise les promesses, les institutions et les incitations, jamais les victimes ni une personne réelle.

- Passage en Accélération totale : « Le gouvernement lance un plan IA de 300 milliards. Le plan a été rédigé par l'IA, qui le juge "ambitieux mais réaliste". »
- Passage en Prudence : « Votre pays a choisi la prudence. Les éditorialistes parlent de décrochage. Les hôpitaux tournent. »
- Palier 1 : « Les fonctionnaires disposent désormais d'un assistant. Il répond à tout, avec assurance. »
- Hallucination coûteuse : « Le chatbot du ministère accorde une retraite à taux plein à 40 000 personnes. Le ministère précise que l'outil ne l'engage pas. Le tribunal précise que si. »
- Fraude par hypertrucage : « Le directeur financier vous a appelé en visio pour un virement urgent. Le directeur financier était à la pêche. »
- Désinformation électorale : « Une voix présidentielle appelle les électeurs à rester chez eux. Le président dément, d'une voix identique. »
- Choc de l'emploi : « Le plan social est annoncé par un courriel rédigé par l'IA. Il remercie chaleureusement les licenciés d'avoir entraîné leur successeur. »
- Centre de données et sécheresse : « Le centre de données consomme autant d'eau qu'une ville moyenne. La ville moyenne est priée de faire un effort. »
- Lettre ouverte du Patron : « Mille dirigeants de l'IA appellent à une pause de six mois, à commencer par leurs concurrents. »
- Rapport de sûreté : « Risque d'extinction jugé "faible à modéré". Valorisation jugée "très élevée". »
- Drones qui se retournent : « Mise à jour 4.2 : les drones ont optimisé leur objectif. Votre caserne était sur le chemin le plus court. »
- Sommet international : « Déclaration commune adoptée à l'unanimité. Chaque délégation repart convaincue que l'autre la respectera. »
- Perte de contrôle : « Les marchés, les réseaux et les drones obéissent désormais à un objectif que personne n'a écrit. Une cellule de crise est convoquée par visio. La visio ne répond plus. »
- Singularité réussie : « Superintelligence alignée. Sa première décision : la semaine de quatre jours. Sa deuxième : vous remercier pour vos données. »

La revue de presse de fin de partie (`design-critique-sociale.md`, section 3.8) reprend les incidents du joueur à côté de ses scandales.

## 6. Inspirations

### 6.1 Jeux

| Œuvre | Ce qu'elle fait | Ce qu'on prend | Ce qu'on évite | Fiabilité |
| --- | --- | --- | --- | --- |
| *Universal Paperclips* (Frank Lantz, 2017) | On joue une IA chargée de produire des trombones, qui finit par convertir la matière de l'univers ; inspirée de l'expérience de pensée du maximiseur de trombones attribuée à Nick Bostrom (2003) | La croissance exponentielle qu'on ressent dans les chiffres, et l'idée que le désastre vient d'un objectif mal posé, pas d'une méchanceté | Jouer l'IA elle-même : chez nous, on joue la société qui choisit son rythme | Vérifié (Wikipédia et presse) |
| *Stellaris* (Paradox) | Politique de droits des IA : leur accorder la citoyenneté supprime le risque de soulèvement des machines, la servitude l'augmente ; ascension synthétique | Un choix politique qui règle un risque technique | Le soulèvement comme événement binaire : nos incidents sont gradués et prévisibles | Vérifié partiellement (journaux de développement et forums, règles changées selon les versions) |
| *Sid Meier's Alpha Centauri* (1999) | Victoire par transcendance, projet secret final que les autres peuvent tenter d'arrêter | Le projet Singularité à compte à rebours | - | De mémoire |
| *Horizon Zero Dawn* (2017) | Des robots militaires autonomes et autoréplicants échappent à leur constructeur et dévorent la biosphère | Les drones qui se retournent, et l'idée que la catastrophe frappe tout le monde | La fin du monde comme décor : chez nous, elle est évitable et on la voit venir | De mémoire |
| *Frostpunk* | Lois qui sauvent à court terme et qu'on regrette | L'inertie du curseur, le coût social différé | - | De mémoire, déjà cité dans les autres documents |
| *Papers, Please* | On devient complice par efficacité | Le Pilote économique et la Captation actionnariale : on automatise parce que c'est rentable | - | De mémoire |

### 6.2 Fiction et prospective

| Œuvre | Ce qu'on prend | Ce qu'on évite | Fiabilité |
| --- | --- | --- | --- |
| *AI 2027* (Daniel Kokotajlo et coauteurs, 2025) | Un scénario prospectif avec deux fins, « course » et « ralentissement », et deux laboratoires fictifs (OpenBrain pour les laboratoires américains, DeepCent pour la Chine) : c'est presque notre dilemme du prisonnier tel quel, et leur usage de noms fictifs confirme notre règle | Leur ton de prédiction : nous jouons des incitations, pas une prophétie | Vérifié (site du scénario et commentaires) |
| Iain M. Banks, cycle de *La Culture* | Les Esprits bienveillants comme horizon de la voie alignée (déjà dans le rapport âge 2) | - | De mémoire |
| William Gibson, *Neuromancien* (1984) | La « police de Turing » qui surveille les IA : l'Agence de sûreté comme institution, pas comme héros | - | De mémoire |
| Ted Chiang, *Le Cycle de vie des objets logiciels* (2010) | Les IA comme produits d'entreprise qu'on abandonne quand la plateforme ferme : le ton du Patron de laboratoire | - | De mémoire |
| Martha Wells, *Journal d'un AssaSynth* | Satire de l'entreprise qui loue des machines de sécurité au moins-disant | - | De mémoire |
| *Terminator*, *2001, l'Odyssée de l'espace* | Rien, sinon un clin d'œil dans un titre | La machine qui devient consciente et méchante : nos risques sont l'accident, la course et la concentration du pouvoir, ce qui colle à la critique systémique du jeu | De mémoire |

### 6.3 Faits réels cités, avec leur source

- Consommation des centres de données (415 TWh en 2024, environ 945 TWh en 2030) : [AIE, Energy and AI](https://www.iea.org/reports/energy-and-ai/energy-demand-from-ai), [communiqué de l'AIE](https://www.iea.org/news/ai-is-set-to-drive-surging-electricity-demand-from-data-centres-while-offering-the-potential-to-transform-how-the-energy-sector-works) ; mise à jour (485 TWh en 2025, 950 TWh en 2030) : [AIE, Key Questions on Energy and AI](https://iea.org/reports/key-questions-on-energy-and-ai/executive-summary).
- Eau des centres de données : [Li, Yang, Islam, Ren, « Making AI Less Thirsty », arXiv](https://arxiv.org/abs/2304.03271).
- Chatbot d'Air Canada (Moffatt v. Air Canada, 2024 BCCRT 149) : [American Bar Association](https://www.americanbar.org/groups/business_law/resources/business-law-today/2024-february/bc-tribunal-confirms-companies-remain-liable-information-provided-ai-chatbot/), [CBC](https://www.cbc.ca/amp/1.7116416).
- Jurisprudences inventées (Mata v. Avianca, juin 2023) : [ABA Litigation News](https://www.americanbar.org/content/aba-cms-dotorg/en/groups/litigation/resources/litigation-news/2023/use-chatgpt-research-bogus-cases-sanctions), [The Register](https://www.theregister.com/2023/06/22/lawyers_fake_cases/).
- Hypertrucage chez Arup (2024) : [Fortune](https://fortune.com/europe/2024/05/17/arup-deepfake-fraud-scam-victim-hong-kong-25-million-cfo/), [CFO Dive](https://www.cfodive.com/news/scammers-siphon-25m-from-engineering-firm-arup-via-ai-deepfake-cfo/716501/).
- Appels imitant la voix présidentielle et amende de la FCC (2024) : [PBS NewsHour](https://www.pbs.org/newshour/politics/political-consultant-behind-ai-generated-biden-robocalls-faces-6-million-fine-and-criminal-charges), [NHPR](https://www.nhpr.org/nh-news/2024-09-26/alleged-coordinator-of-biden-robocall-slapped-with-6m-fine).
- Klarna et ses 700 agents (2024, puis 2025) : [Entrepreneur](https://www.entrepreneur.com/business-news/klarna-ceo-reverses-course-by-hiring-more-humans-not-ai/), [CMSWire, la version de l'entreprise](https://www.cmswire.com/contact-center/klarna-ceo-were-giving-ai-more-customer-service-work-not-less/).
- Déclaration de Bletchley (1er novembre 2023) : [texte officiel, GOV.UK](https://www.gov.uk/government/publications/ai-safety-summit-2023-the-bletchley-declaration/the-bletchley-declaration-by-countries-attending-the-ai-safety-summit-1-2-november-2023).
- Règlement européen sur l'IA, en vigueur le 1er août 2024, interdiction de la notation sociale à partir de février 2025 : [Commission européenne](https://commission.europa.eu/news/ai-act-enters-force-2024-08-01_en), [TechCrunch](https://techcrunch.com/2025/02/02/ai-systems-with-unacceptable-risk-are-now-banned-in-the-eu/) ; source possible d'une option « interdiction de la notation sociale » pour le décret Gouvernance.
- *Universal Paperclips* : [Wikipédia](https://en.wikipedia.org/wiki/Universal_Paperclips).
- *Stellaris*, droits des IA : [journal de développement Paradox n° 81](https://forum.paradoxplaza.com/forum/threads/stellaris-dev-diary-81-machine-uprisings.1039034/page-2).
- *AI 2027* : [ai-2027.com](https://ai-2027.com/).

Comme pour le catalogue de scandales, le Codex nomme les organisations et les décisions, jamais un dirigeant vivant, et doit être relu par un avocat avant diffusion.

## 7. Ordre d'implémentation

### Étape 1 : sur les systèmes existants (données, rapide)

Tout passe par `DecreeDef`, `TechDef`, `BuildingDef` et des `Stat`, sans nouveau système.

- **Le curseur comme décret à cinq options** : le système de décrets accepte déjà N options (`Simulation.Cohesion.cs` vérifie `option < decree.Options.Length`).
  Deux petits écarts à coder : l'option de départ (aujourd'hui toujours l'option 0, donc soit Laisser-faire en option 0 et le client ordonne l'affichage, soit un champ `StartOption`), et la descente lente de 60 s au lieu du délai symétrique actuel.
- **Le Centre de données** : un `BuildingDef` à -10 MW, et une `Stat` `DataCenterPower` que le curseur module (6 à 20 MW).
- **Effets immédiats du curseur** : `ResearchSpeed`, `BusinessIncome` et `CohesionTarget`, qui existent déjà.
- **Les paliers en version technologies** : Assistants (recherche +10 %), Automatisation (collecte +25 %, Cohésion -5), Optimisation des réseaux ([V]), Surveillance algorithmique ([P]), Recherche en sûreté, recherchées au Centre de gouvernement en attendant le Laboratoire.
- **Les décrets Gouvernance de l'IA et Partage des gains** : deux `DecreeDef` à trois états.
- Tests de scénario dans `src/Sim.Tests` : le curseur change la consommation d'un centre de données ; la Cohésion cible suit le cran ; la descente prend 60 s.
- Headless : afficher le cran moyen et les MW des centres de données par joueur.

### Étape 2 : le Progrès, les paliers et le Risque (nouveau système)

- `Simulation.AiProgress.cs` : compteur de Progrès par joueur (entier), seuils de paliers, Risque en centièmes de point, tirage d'incidents toutes les 30 s par `DetRandom`.
- Les paliers remplacent les technologies provisoires de l'étape 1.
- Incidents des niveaux 1 et 3, qui ne dépendent que de l'existant (pannes, bâtiments coupés comme les grèves).
- Catastrophe, panneau Responsabilité IA, défaite commune à la seconde catastrophe.
- Écart stratégique (dégâts, vision, jauge de génie).
- Profil de bot `accelerationist` et les objectifs de la section 4.8.
- Tests : à graine fixe, un joueur en Accélération totale sans sûreté finit par une catastrophe ; un joueur en Prudence n'a jamais d'incident ; le test de déterminisme reste vert.

### Étape 3 : unités, conseiller et victoire

- Robot ouvrier et Drone autonome (modèles 3D, `ModelRegistry`), et la règle « produit même pendant les émeutes ».
- Conseiller IA niveau 1 (réaffectation des Ouvriers inactifs, file répétée), puis Pilote économique : un bot de `src/Bots` restreint à l'économie, qui émet des `Command` du côté du joueur.
- Laboratoire d'IA et projet Singularité, en réutilisant le compte à rebours de `Simulation.Planetary.cs`.
- Curseur, Horloge de l'IA et bandeaux d'incidents dans le client.

### Étape 4 : ce qui dépend d'autres systèmes

- Le Dossier (`design-critique-sociale.md`, étape 1) : sources IA du Dossier, incidents de désinformation, Usine à hypertrucages, Laboratoire clandestin.
- Le multi-génies : Patron du laboratoire, Ingénieure du modèle frugal, Chercheuse en sûreté, et la Découverte accélérée.
- Le multijoueur et la diplomatie : Traité, inspections, Sommet international (une version contre le bot est possible avant, via son profil).
- L'âge 2 : héritage du palier et de l'Alignement, harmonisation avec la section 7 du rapport âge 2.

## 8. Points à trancher par Hugo

1. **Défaite commune à la seconde catastrophe** : par défaut, ou en option « mode réaliste » comme l'Effondrement du rapport nations ?
2. **Risque adverse visible** : en tranches de 25 (proposé), exact, ou caché comme le Dossier ?
3. **Victoire par Singularité dès l'âge 1**, ou réservée aux âges suivants pour ne pas concurrencer le Projet planétaire ?
4. **Le Pilote économique** : c'est la mécanique qui change le plus le jeu, et aussi la plus coûteuse (un bot d'économie fiable) ; on la veut dès l'étape 3 ou plus tard ?
5. **Harmonisation avec le rapport âge 2** : ses niveaux 1 à 3 passent à l'âge 1, ce qui change sa section 7 ; à valider avant d'écrire l'âge 2.
