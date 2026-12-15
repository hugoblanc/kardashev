# Kardashev - document de design de référence (GDD)

Version 2, 8 décembre 2026 (version 1 du 7 décembre ; la version 2 aligne les âges 2 à 4 sur la décision « un plateau RTS par âge », section 4 et arbitrages 13 à 18).
Ce document tranche entre les quatre rapports de design et fait foi pour le code.
Le détail et les idées non retenues restent dans les rapports : `design-age1-contemporain.md`, `design-age2-planetaire.md`, `design-age3-4-stellaire-galactique.md`, `design-nations-genies-ethique.md`.
Les chiffres du MVP sont ceux de `src/Sim/Content` au moment de l'écriture ; en cas d'écart, le code fait foi et ce document doit suivre.

## 1. Vision

Un RTS à la Age of Empires où les âges suivent l'échelle de Kardashev : on part de nos jours (indice 0.7) vers une civilisation planétaire, stellaire puis galactique.
On joue un pays réel, des génies inspirés de figures réelles débloquent des bonds, et deux jauges éthiques (Climat partagé, Cohésion nationale) modifient des chiffres, sans écran de morale.
La voie prédatrice (charbon, paradis fiscal, dérégulation) est plus forte tôt, la voie vertueuse plus solide ensuite ; on peut gagner en étant une pourriture, le jeu valorise le bien sur la durée et dans le ton.
Le Climat est partagé : celui qui pollue profite seul du gain, tout le monde paie la facture, et un panneau montre la part de chacun.

## 2. Boucle de jeu

1. Collecter (Nourriture, Matériaux), encaisser des Crédits, alimenter le réseau en MW.
2. Construire, produire des unités, rechercher des technologies au Centre de gouvernement.
3. Choisir ses décrets : ils modifient l'économie tout de suite et la Cohésion petit à petit.
4. Faire émerger son génie, bâtir le Centre spatial, lancer des satellites.
5. Gagner par la conquête (détruire le Centre de gouvernement adverse) ou par le Projet planétaire (passage au type I), que l'adversaire, averti, peut faire échouer en détruisant le Centre spatial.
   Dans une partie ouverte à l'âge 2, le Projet planétaire n'est plus une victoire : il ouvre la carte de l'orbite terrestre (section 4).

Une partie dure 20 à 30 minutes ; une minute de jeu vaut environ 10 mois (2025 à 2050).

## 3. MVP (âge 1, implémenté)

### Ressources

| Ressource | Nature | Départ |
| --- | --- | --- |
| Nourriture, Matériaux, Crédits | Stocks | 300 / 300 / 200 |
| Énergie | Capacité en MW : un déficit ralentit production, recherche et revenus au ratio produit / consommé | 20 MW (Centre de gouvernement) |
| Climat | Jauge partagée en °C au-dessus du préindustriel | +1.3 °C |
| Cohésion | Jauge nationale 0-100 | 60 |

Les centrales thermiques donnent 40 MW pour 150 Matériaux, mais brûlent 0.6 Crédit/s de combustible et réchauffent la planète (+0.01 °C par minute chacune).
Le parc solaire donne 15 MW pour 120 Matériaux + 60 Crédits, sans combustible ni émission.
La Centrale à fusion (technologie requise) donne 120 MW pour 600 Matériaux.

### Technologies (6 + les lancements)

Recherchées au Centre de gouvernement, qui sert d'Université dans le MVP, sauf mention ; une à la fois par bâtiment, file de 5, ralenties par le déficit d'énergie.

| Technologie | Coût | Durée | Effet | Tag |
| --- | --- | --- | --- | --- |
| Courbe d'apprentissage solaire | 150 Mat + 150 Cr | 45 s | Parcs solaires -30% de coût, +20% de MW | Vertueux |
| Fracturation hydraulique | 150 Cr | 30 s | Thermique +25% de MW, émissions +20%, Cohésion -5 | Prédateur |
| Agroécologie | 100 Nou + 100 Cr | 40 s | Fermes +15%, Cohésion +5, pertes agricoles climatiques divisées par deux | Vertueux |
| Engrais de synthèse avancés | 150 Cr | 30 s | Fermes +30%, puis 3 points de moins par minute : nul au bout de 10 min, -30% au bout de 20 (épuisement des sols) | Prédateur |
| Lanceurs réutilisables | 300 Mat + 300 Cr | 60 s, Centre spatial | Lancements -40%, requis pour le Projet planétaire | Neutre |
| Fusion compacte | 500 Mat + 500 Cr | 90 s | Débloque la Centrale à fusion | Neutre |
| Lancement de satellite (répétable) | 250 Mat + 250 Cr | 30 s, Centre spatial | Compte pour les 3 lancements requis | - |

### Améliorations de bâtiments (27, façon Age of Empires)

Chaque bâtiment sauf le Centre de gouvernement et le Centre spatial propose trois améliorations, achetées sur le bâtiment et valables pour tous ceux du joueur : une neutre, et un choix exclusif entre une vertueuse (Cohésion +2 à +5) et une prédatrice (plus forte, en général moins chère, Cohésion -3 à -6).
La liste, les coûts et les effets sont dans `src/Sim/Content/GameContent.Upgrades.cs` ; le détail et les cas réels qui les inspirent dans `rapport-ameliorations.md`.
Les malus de Cohésion des améliorations prédatrices s'additionnent : toutes ensemble, elles coûtent environ 45 points, de quoi passer d'un départ à 60 aux grèves.

### Décrets (Centre de gouvernement, 60 s entre deux changements d'un même décret)

| Décret | Statu quo (départ) | Vertueux | Prédateur |
| --- | --- | --- | --- |
| Fiscalité | Rien | Impôt progressif : +1.5 Cr/s, Cohésion +10 | Paradis fiscal : +2.5 Cr/s, Centres d'affaires +25%, Cohésion -15 |
| Droit du travail | Rien | Semaine de 4 jours : collecte -5%, Cohésion +15 | Dérégulation : collecte +15%, Cohésion -10 puis -1 par minute (jusqu'à -40) |

### Cohésion

- Chaque choix fixe une cible (60 + décrets + technologies + génie + climat) ; la Cohésion rejoint la cible à 5 points par minute : le gain d'un décret prédateur est immédiat, la facture sociale arrive quelques minutes plus tard.
- Au-dessus de 70 : production, recherche et collecte +10%, et les unités qui se battent à moins de 24 cases de leur Centre de gouvernement font 25% de dégâts en plus et en subissent 25% de moins (35% jusqu'au 8 décembre, voir `critique-gameplay-age1.md`).
- Sous 40 : production, recherche et collecte -10%.
- Sous 30 : grèves (toutes les 10 s, chance de 6% par point manquant qu'un bâtiment au hasard s'arrête 30 s : plus d'énergie, de revenus, de production ni de dépôt), et fuite des cerveaux (la jauge de génie s'arrête).
- Sous 15 : émeutes, plus aucune unité produite.
- Tout le hasard passe par le générateur déterministe de la simulation.

### Climat partagé

| Palier | Effet pour tous | Atténuation |
| --- | --- | --- |
| +1.5 °C, Canicules | Fermes -10%, catastrophes toutes les 6 min, gravité x1 | Agroécologie divise par deux |
| +2.0 °C, Dérèglement | Catastrophes toutes les 4 min, gravité x1,5, Cohésion -5 | - |
| +2.5 °C, Sécheresses | Fermes -25%, catastrophes toutes les 3 min, gravité x2, Cohésion -5 de plus | Agroécologie divise par deux |

Chaque joueur voit sa part de responsabilité (sa part des émissions depuis le début).

Catastrophes climatiques de la Terre (biomes v2, 11 décembre 2026, rapport de session `rapport-biomes-v2.md`).
Au climat de départ (+1,3 °C), une toutes les 9 min, gravité x0,5.
Chacune est annoncée 30 s avant, avec une zone (8 à 10 cases) près des bâtiments de chaque joueur, visible sur la carte et la mini-carte.
Le Centre de gouvernement et le Centre spatial ne sont jamais touchés : une catastrophe n'élimine personne.
Pollueur-payeur (décision d'Hugo du 12 décembre 2026) : la fréquence et la gravité restent celles du climat commun, mais chaque joueur subit une part des dégâts selon ses émissions cumulées.
Le plus gros émetteur de la partie en subit 100 %, un joueur qui n'a rien émis 50 %, linéaire entre les deux ; tant que personne n'a émis, tout le monde est à 50 %.
Cette part s'applique aux dégâts des bâtiments, au bois brûlé, aux morts de canicule, à la collecte perdue et au ralentissement des unités, se multiplie avec les parades, et ne touche pas le revenu des catastrophes (génie japonais).
Les émissions d'un joueur éliminé comptent toujours : s'il était le plus gros émetteur, les survivants restent sous 100 %.

| Catastrophe | Cartes | Effet | Parade |
| --- | --- | --- | --- |
| Inondation | Lacs, Jungle, Archipel, Pangée | Bâtiments jusqu'à -60% de PV x gravité, unités ralenties de moitié | Digue (bâtiment) : rien n'est touché à 10 cases |
| Canicule | Désert, Savane, Pangée | Ouvriers et fantassins exposés : 3% x gravité de mourir toutes les 4 s, collecte -40% | Réseau de froid (bâtiment) : abri à 10 cases |
| Dégel du sol | Toundra, Hautes terres, Pangée | Bâtiments jusqu'à -50% x gravité, unités ralenties | Fondations renforcées (technologie) : -75% de dégâts |
| Incendie de forêt | Continent, Jungle, Savane, Pangée | Bâtiments jusqu'à -40% x gravité, 60% du bois de la zone brûle | Pare-feu et débroussaillage (technologie) : -75% |
| Tempête | Continent, Lacs, Hautes terres, Archipel | Bâtiments jusqu'à -35% x gravité, unités ralenties | Fondations renforcées : -75% |

### Nations et génies

| Nation | Bonus | Génie (nom provisoire) | Émergence accélérée par | Accueil | Effet |
| --- | --- | --- | --- | --- | --- |
| États-Unis | Recherche +10% | Etton Musk, le Magnat des fusées | Avoir un Centre spatial | 300 Cr | Lancements -25%, Centres d'affaires +25%, Cohésion -5 (ego) ; après 3 lancements, la Constellation Halo donne +3 Cr/s et Projet planétaire -20% |
| Chine | Construction +10% plus rapide | Wang Chouanfou, le Roi des batteries | 3 parcs solaires | 250 Cr | Parcs solaires +25% de MW et -15% de coût, véhicules -30% de consommation ; dès l'orbite ouverte (âge 2), +1 Crédit/s (export de batteries), et à l'âge 4 chantiers 10% plus lents |

La jauge d'émergence va de 0 à 100 : +1 point toutes les 10 s par Centre de gouvernement, doublé par la condition de la nation, bloqué sous 30 de Cohésion.
Pleine, elle permet d'accueillir le génie contre son coût ; il reste toute la partie.

### Victoire par le Projet planétaire

- Prérequis : Centre spatial, Lanceurs réutilisables, génie accueilli, 3 lancements, indice Kardashev 0.80 (400 MW produits).
- Coût selon la voie, choisie automatiquement au lancement : Transition (au moins 70% des MW renouvelables ou fusion) 1500 Mat + 1500 Cr, Puissance 2500 Mat + 2500 Cr.
- Durée 3 minutes, pendant lesquelles tous les adversaires sont avertis ; détruire le Centre spatial annule le projet (l'argent est perdu), une grève du Centre spatial le met en pause.

### Indice Kardashev

Formule de Sagan K = (log10(P) - 6) / 10, avec 1 MW de jeu = 2.5 x 10^11 W réels : 20 MW affichent 0.67, 400 MW 0.80, 40 000 MW le type I (1.00).
Calculé en virgule fixe (logarithme binaire par élévations au carré), identique sur toutes les machines.

### Hors MVP, prévu pour l'âge 1

Université séparée, 8 autres technologies, Ingénieur, Escouade antichar, Unité cyber, décrets Nature, Migrations, Talents, commerce et villes neutres, Réputation, cycle jour/nuit, 6 autres génies, France en troisième nation, génie incarné sur la carte.

## 4. Feuille de route par âge

| Âge | Carte ajoutée (plateau vu du dessus) | Kardashev | Nouveauté de jeu | Condition de passage | Détail |
| --- | --- | --- | --- | --- | --- |
| 1 Contemporain | La Terre : une région au sol, 96 x 96 cases | 0.7 à 0.8 | Le MVP ci-dessus | Projet planétaire | `design-age1-contemporain.md` |
| 2 Planétaire | L'orbite terrestre : le globe en relief au milieu, trois orbites, la Lune, le point L1, environ 220 x 200 | I | Charge thermique, Calcul, hélium-3 lunaire, débris orbitaux, l'IA comme acteur qui peut dériver | Projet Premier Pétale (essaim de Dyson), lancé depuis L1 | `design-age2-planetaire.md` |
| 3 Stellaire | Le système solaire : Soleil au centre, planètes immobiles, ceinture, environ 240 x 240 | II | La lumière comme ressource, l'ombre de l'essaim, relais de commandement | Deux conditions sur trois (Flux, expansion, esprit) | `design-age3-4-stellaire-galactique.md` |
| 4 Galactique | Un bras galactique : une douzaine d'étoiles, nébuleuses, environ 300 x 240 | III | Le temps comme ressource, portails, Grand Filtre | Victoires de fin (Kardashev, Transcendance, Communauté...) | `design-age3-4-stellaire-galactique.md` |

Les tailles viennent de la maquette en plateau (`rapport-maquette-espace.md`, captures `captures/espace-plateau-*.png`) ; elles sont à recaler en jouant.

### Principe retenu : un plateau RTS par âge, toutes les cartes vivantes

Décision d'Hugo du 7 décembre 2026, après la première maquette de l'espace.

- **Pas de changement de genre.** Chaque âge reste un RTS sur un plateau vu du dessus, avec la même caméra et les mêmes actions qu'à l'âge 1 : sélection au cadre, récolte, construction, combat.
  Seuls l'échelle, les ressources et les unités changent (références : Sins of a Solar Empire, Homeworld).
  Pas de galaxie en graphe, pas de caméra libre autour d'un globe.
- **Une carte par âge, chacune vivante.** Passer un âge ouvre une nouvelle carte et ne ferme pas les précédentes : on peut toujours redescendre sur Terre, y construire et s'y battre.
  Chaque carte fait au plus 300 unités de côté et a ses propres coordonnées, ce qui garde la virgule fixe `Fix` loin de ses limites.
- **Une seule partie, un seul tick.** Toutes les cartes avancent au même tick, dans la même simulation et le même lockstep ; un ordre agit sur la carte de ses unités.
  La maquette recommandait une simulation par carte ; le plan d'implémentation (`plan-technique-age2.md`, section 2) retient une simulation qui contient toutes les cartes, parce que l'état commun (stocks, Climat, Cohésion, génies) y reste en un seul exemplaire.
- **Une carte s'ouvre par joueur.** La carte de l'âge 2 existe dès le début de la partie mais un joueur n'y entre qu'en achevant son Projet planétaire, qui y pose sa première station.
  Un adversaire resté à l'âge 1 n'y est pas présent et ne peut pas y être attaqué ; il continue de se battre sur Terre.
- **Élimination sur toutes les cartes.** Un joueur est éliminé quand il ne tient plus aucune carte ; il tient une carte tant qu'il y garde un bâtiment-ancre (Centre de gouvernement sur Terre, Dock orbital sur l'orbite).
  Perdre la dernière ancre d'une carte détruit tout ce qu'il y possède, comme la perte du Centre de gouvernement aujourd'hui, mais la partie continue sur les autres cartes.
  On peut revenir sur une carte perdue (Module de station lancé depuis la Terre, Capsule de retour lancée depuis l'orbite) : ainsi chacun peut toujours aller chercher l'autre, et la partie peut toujours finir.
- **Ce qui est commun à toutes les cartes** : le Climat, la Cohésion, les génies, les technologies et les décrets ; les stocks aussi, une trésorerie nationale (proposition à confirmer, arbitrage 18).
  **Ce qui est propre à chaque carte** : les entités, le brouillard de guerre ; le réseau électrique (MW), la population et son plafond (même proposition).
  L'indice Kardashev additionne les MW de toutes les cartes.
- **Les cartes se tiennent par des flux** plutôt que par une tuile résumée : la Terre envoie de la masse en orbite (pas de tir, ascenseur spatial), l'orbite renvoie de l'hélium-3 et de l'énergie solaire vers la Terre.
  Perdre sa base terrestre affame donc l'orbite, et inversement.
- **Le Projet planétaire change de rôle.** Dans une partie limitée à l'âge 1 (réglage de partie, par défaut tant que l'âge 2 n'existe pas), il reste une victoire.
  Dans une partie ouverte à l'âge 2, il ouvre la carte de l'âge 2 au joueur qui l'achève.

## 5. Arbitrages entre les rapports

1. **Jauges** : Climat (°C, partagé) et Cohésion (0-100, départ 60) du rapport âge 1. La Biosphère du rapport nations est fusionnée dans le Climat ; l'IBC et la Biosphère supposés par le rapport âge 2 seront renommés Cohésion et Climat ; la Réputation des âges 3-4 arrive avec le commerce.
2. **Ressources** : trois stocks plus l'Énergie en MW ; pas de Données (hypothèse du rapport âge 2) dans le MVP.
3. **Génies** : un par nation, sans unité héros (rapport âge 1) ni bâtiment-vitrine et tirage 1 parmi 3 (rapport nations) ; un conseiller abstrait avec jauge, coût et effets, le plus simple qui porte la fantaisie.
4. **Victoires** : Conquête et Projet planétaire. La victoire « Transition » du rapport nations devient la voie la moins chère du Projet, l'« Ascension tenue 3 min » devient le compte à rebours du Projet.
5. **Nations** : États-Unis et Chine, le minimum du rapport nations ; la France vient ensuite.
6. **Décrets** : trois états avec un statu quo de départ, plutôt qu'une bascule binaire sans état neutre.
7. **Cohésion** : une cible vers laquelle la jauge converge, plutôt que des gains ponctuels, pour qu'un aller-retour de décret ne soit pas exploitable. Le malus sous 40 et le bonus de défense au-dessus de 70 viennent du tableau du rapport nations (« Production -10% », « Moral »).
8. **Combustible** : le rapport âge 1 fait consommer un gisement de charbon aux centrales ; le MVP n'a pas de gisement fossile, donc le combustible se paie en Crédits. La Fracturation devient « +25% de MW » faute de gisement à agrandir.
9. **Inondations** : remplacées le 11 décembre 2026 par les catastrophes par biome (tableau du climat partagé) : une zone annoncée et une parade, plutôt qu'un bâtiment détruit au hasard ; Centre de gouvernement et Centre spatial toujours épargnés pour qu'un dé ne décide pas de la partie.
10. **Agroécologie** : divise par deux toutes les pertes agricoles climatiques, plutôt qu'annuler le premier palier et diviser le troisième.
11. **Constellation** : les lancements existent pour toutes les nations (prérequis commun) ; le génie américain les transforme en constellation qui paie et réduit le coût du Projet (l'exemple donné par Hugo).
12. **Chiffres ajustés après les matchs headless** (voir le rapport de session) : Paradis fiscal +2.5 Cr/s au lieu de +5, Impôt progressif +1.5 au lieu de +2, semaine de 4 jours -5% au lieu de -10%, Dérégulation +15% au lieu de +20%, Engrais +30% puis -3%/min, pas d'Ouvrier de départ en plus pour la Chine, émissions thermiques à 0.01 °C/min au lieu de 0.04 pour que les paliers tombent vers les minutes 15, 20 et 25.

Arbitrages du 8 décembre 2026, après la maquette en plateau et la décision d'Hugo du 7 décembre (section 4) :

13. **Carte gigogne remplacée par des cartes vivantes.** Le rapport des âges 3-4 (section 3.2) faisait de la carte d'un âge une tuile simulée en mode agrégé dans la carte suivante, où l'on ne redescendait que rarement.
    Hugo veut l'inverse : les cartes précédentes restent jouables en plein.
    Ce qui reste valable de l'idée gigogne : la carte du dessous est représentée sur la carte du dessus (le globe sur l'orbite, la Terre dans le système solaire), c'est par elle qu'on redescend, et son état s'y lit (le Climat se voit sur le globe).
    La « mémoire de la tuile » devient les flux entre cartes (masse, hélium-3, énergie) et l'état commun (Climat, Cohésion, génies), qui ne se figent jamais.
14. **Graphe galactique remplacé par un plateau.** L'âge 4 se joue sur un plateau de bras galactique où les flottes traversent le vide comme les unités traversent la carte de l'âge 1, sans couloir imposé.
    Les « couloirs rapides » du rapport deviennent des portails : des bâtiments construits par paire sur le plateau, qui raccourcissent un trajet, qu'on défend et qu'on coupe ; ils gardent leur rôle de goulet sans imposer de graphe.
15. **Couche orbitale remplacée par une carte.** Le rapport de l'âge 2 faisait de l'orbite une deuxième couche de la carte terrestre, affichée par un bouton, avec six orbites où les unités tournaient seules.
    L'orbite est désormais la carte de l'âge 2, où les vaisseaux se déplacent librement sur ordre.
    Ce qui reste valable : les orbites deviennent des zones de la carte (orbite basse, moyenne, géostationnaire) qui donnent des emplacements et des effets différents, et les fenêtres de tir au sol deviennent la frappe orbitale, une action d'une carte vers une autre.
16. **Pas de retard des ordres.** Le rapport des âges 3-4 retardait les ordres de l'âge 3 à la vitesse de la lumière ; dans la maquette, les ordres sont instantanés, et un ordre qui n'obéit pas tout de suite casse la sensation de RTS.
    Ce qui reste valable : les relais de commandement deviennent une portée de commandement, comme un ravitaillement : une flotte hors de portée d'un relais garde ses ordres mais perd son initiative (pas de tir automatique sur ce qui passe, pas de réparation).
    Les Navires-esprits gardent leur avantage sous la forme inverse : ils ignorent la portée de commandement.
    L'« image retardée » de l'âge 4 devient un simple brouillard de guerre : un système hors de vue garde son dernier état vu, comme le client le fait déjà pour les entités ennemies hors de vue.
17. **Projet planétaire** : victoire dans une partie limitée à l'âge 1, passage à l'âge 2 sinon (section 4).
    Le compte à rebours et le droit de l'adversaire de l'arrêter en détruisant le Centre spatial ne changent pas.
18. **Stocks nationaux, énergie et population par carte.** Une seule trésorerie évite de devoir déplacer des Crédits d'une carte à l'autre ; un réseau et une population par carte évitent qu'une ferme de centrales sur Terre alimente une flotte en orbite sans lien physique.
    Les ressources propres à une carte (hélium-3, masse orbitale) sont dans le stock national mais ne se gagnent et ne se dépensent que là où elles ont un sens.
    Proposition, à confirmer par Hugo (section 6).
## 6. Points à trancher par Hugo

1. **Noms des génies inspirés de personnes vivantes** : tranché par Hugo le 2026-12-07.
   Le génie porte le vrai nom légèrement déformé, deux ou trois lettres changées, reconnaissable par tous (« Etton Musk », « Wang Chouanfou ») ; les entreprises des scandales réels sont parodiées de la même façon (« Votalwagen »).
   Tous ces noms vivent dans `src/Sim/Content/RealWorldNames.cs`, la table complète et ses raisons dans `rapport-noms-parodiques.md`, et le test `RealWorldNamesTests` refuse tout vrai nom dans un texte du jeu.
   Risque signalé et accepté pour l'instant : le nom parodique transparent garde le risque de reconnaissance (droit à l'image, *right of publicity*, Hart v. EA) ; les marques (SpaceX, Starlink, BYD) restent exclues ; avis d'avocat avant toute diffusion publique ou vente.
2. **Vraies nations ou nations fictives transparentes** : les vraies nations portent la vision (« la vraie vie ») mais exposent à des réactions politiques et à des soucis de distribution sur certains marchés.
3. **Génie incarné ou abstrait** : unité héros sur la carte (rapport âge 1) ou conseiller avec bâtiment-vitrine attaquable (rapport nations) ; le MVP est abstrait.
4. **Troisième nation** : la France (grève générale en gag de tutoriel) est la suivante logique.
5. **Ton de fin de partie** : textes satiriques différents pour une victoire vertueuse ou prédatrice, à écrire.
6. **Le plateau de l'âge 2 sur captures** : Hugo a demandé à choisir sur captures avant le début de l'âge 2 ; les captures `espace-plateau-07` et `espace-plateau-08` montrent l'orbite terrestre telle que la décrit `design-age2-planetaire.md`.
   Ce choix bloque le contenu de l'âge 2, pas la préparation technique (plusieurs cartes dans la simulation), qui peut commencer avant.
7. **Combien de cartes un joueur gère-t-il à la fois ?** À l'âge 4, une civilisation peut tenir quatre cartes ; sans aide, cela devient de la micro-gestion à quatre écrans.
   Pistes : un gouverneur qui automatise une carte ancienne (files de production, défense, réparation), ou des cartes anciennes qui demandent moins d'attention par conception (bâtiments plus autonomes).
   Ne bloque pas l'âge 2, où l'on ne tient que deux cartes.
8. **Taille des plateaux et vitesse des flottes**, qui décident du tempo de chaque âge : à recaler en jouant le premier plateau.
9. **Stocks nationaux** contre stocks par carte : proposition dans l'arbitrage 18.
10. **Parties à plus de deux joueurs** sur une carte spatiale : la carte de l'âge 2 est pensée symétrique pour deux (section 0 de `design-age2-planetaire.md`) ; à trois ou quatre, il faudra plusieurs Lunes ou des positions de départ en anneau.
