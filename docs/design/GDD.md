# Kardashev - document de design de référence (GDD)

Version 1, 7 décembre 2026.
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
| Engrais de synthèse avancés | 150 Cr | 30 s | Fermes +30%, puis -3% par minute (jusqu'à -60%) : épuisement des sols | Prédateur |
| Lanceurs réutilisables | 300 Mat + 300 Cr | 60 s, Centre spatial | Lancements -40%, requis pour le Projet planétaire | Neutre |
| Fusion compacte | 500 Mat + 500 Cr | 90 s | Débloque la Centrale à fusion | Neutre |
| Lancement de satellite (répétable) | 250 Mat + 250 Cr | 30 s, Centre spatial | Compte pour les 3 lancements requis | - |

### Décrets (Centre de gouvernement, 60 s entre deux changements d'un même décret)

| Décret | Statu quo (départ) | Vertueux | Prédateur |
| --- | --- | --- | --- |
| Fiscalité | Rien | Impôt progressif : +1.5 Cr/s, Cohésion +10 | Paradis fiscal : +2.5 Cr/s, Centres d'affaires +25%, Cohésion -15 |
| Droit du travail | Rien | Semaine de 4 jours : collecte -5%, Cohésion +15 | Dérégulation : collecte +15%, Cohésion -10 puis -1 par minute (jusqu'à -40) |

### Cohésion

- Chaque choix fixe une cible (60 + décrets + technologies + génie + climat) ; la Cohésion rejoint la cible à 5 points par minute : le gain d'un décret prédateur est immédiat, la facture sociale arrive quelques minutes plus tard.
- Au-dessus de 70 : production, recherche et collecte +10%, et les unités qui se battent à moins de 24 cases de leur Centre de gouvernement font 35% de dégâts en plus et en subissent 35% de moins.
- Sous 40 : production, recherche et collecte -10%.
- Sous 30 : grèves (toutes les 10 s, chance de 6% par point manquant qu'un bâtiment au hasard s'arrête 30 s : plus d'énergie, de revenus, de production ni de dépôt), et fuite des cerveaux (la jauge de génie s'arrête).
- Sous 15 : émeutes, plus aucune unité produite.
- Tout le hasard passe par le générateur déterministe de la simulation.

### Climat partagé

| Palier | Effet pour tous | Atténuation |
| --- | --- | --- |
| +1.5 °C, Canicules | Fermes -10% | Agroécologie divise par deux |
| +2.0 °C, Inondations | Toutes les 3 min, un bâtiment de chaque pays est détruit (jamais le Centre de gouvernement ni le Centre spatial), Cohésion -5 | - |
| +2.5 °C, Sécheresses | Fermes -25%, Cohésion -5 de plus | Agroécologie divise par deux |

Chaque joueur voit sa part de responsabilité (sa part des émissions depuis le début).

### Nations et génies

| Nation | Bonus | Génie (nom provisoire) | Émergence accélérée par | Accueil | Effet |
| --- | --- | --- | --- | --- | --- |
| États-Unis | Recherche +10% | Elian Rusk, le Magnat des fusées | Avoir un Centre spatial | 300 Cr | Lancements -25%, Centres d'affaires +25%, Cohésion -5 (ego) ; après 3 lancements, la Constellation Halo donne +3 Cr/s et Projet planétaire -20% |
| Chine | Construction +15% plus rapide | Wang Voltai, le Roi des batteries | 3 parcs solaires | 250 Cr | Parcs solaires +25% de MW et -15% de coût, véhicules -30% de consommation |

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

| Âge | Kardashev | Nouveauté de jeu | Condition de passage | Détail |
| --- | --- | --- | --- | --- |
| 1 Contemporain | 0.7 à 0.8 | Le MVP ci-dessus | Projet planétaire | `design-age1-contemporain.md` |
| 2 Planétaire | I | Charge thermique, Calcul, couche orbitale, l'IA comme acteur qui peut dériver | Projet Premier Pétale (essaim de Dyson) | `design-age2-planetaire.md` |
| 3 Stellaire | II | La lumière comme ressource, carte du système solaire, retard des ordres | Deux conditions sur trois (Flux, expansion, esprit) | `design-age3-4-stellaire-galactique.md` |
| 4 Galactique | III | Le temps comme ressource, graphe de systèmes, Grand Filtre | Victoires de fin (Kardashev, Transcendance, Communauté...) | `design-age3-4-stellaire-galactique.md` |

Principe d'architecture retenu (rapport des âges 3-4) : la carte gigogne, où la carte d'un âge devient une tuile de l'âge suivant et garde la mémoire de l'état final (Climat, Cohésion, génies).

## 5. Arbitrages entre les rapports

1. **Jauges** : Climat (°C, partagé) et Cohésion (0-100, départ 60) du rapport âge 1. La Biosphère du rapport nations est fusionnée dans le Climat ; l'IBC et la Biosphère supposés par le rapport âge 2 seront renommés Cohésion et Climat ; la Réputation des âges 3-4 arrive avec le commerce.
2. **Ressources** : trois stocks plus l'Énergie en MW ; pas de Données (hypothèse du rapport âge 2) dans le MVP.
3. **Génies** : un par nation, sans unité héros (rapport âge 1) ni bâtiment-vitrine et tirage 1 parmi 3 (rapport nations) ; un conseiller abstrait avec jauge, coût et effets, le plus simple qui porte la fantaisie.
4. **Victoires** : Conquête et Projet planétaire. La victoire « Transition » du rapport nations devient la voie la moins chère du Projet, l'« Ascension tenue 3 min » devient le compte à rebours du Projet.
5. **Nations** : États-Unis et Chine, le minimum du rapport nations ; la France vient ensuite.
6. **Décrets** : trois états avec un statu quo de départ, plutôt qu'une bascule binaire sans état neutre.
7. **Cohésion** : une cible vers laquelle la jauge converge, plutôt que des gains ponctuels, pour qu'un aller-retour de décret ne soit pas exploitable. Le malus sous 40 et le bonus de défense au-dessus de 70 viennent du tableau du rapport nations (« Production -10% », « Moral »).
8. **Combustible** : le rapport âge 1 fait consommer un gisement de charbon aux centrales ; le MVP n'a pas de gisement fossile, donc le combustible se paie en Crédits. La Fracturation devient « +25% de MW » faute de gisement à agrandir.
9. **Inondations** : pas de côtes dans le MVP, donc un bâtiment au hasard ; Centre de gouvernement et Centre spatial épargnés pour qu'un dé ne décide pas de la partie.
10. **Agroécologie** : divise par deux toutes les pertes agricoles climatiques, plutôt qu'annuler le premier palier et diviser le troisième.
11. **Constellation** : les lancements existent pour toutes les nations (prérequis commun) ; le génie américain les transforme en constellation qui paie et réduit le coût du Projet (l'exemple donné par Hugo).
12. **Chiffres ajustés après les matchs headless** (voir le rapport de session) : Paradis fiscal +2.5 Cr/s au lieu de +5, Impôt progressif +1.5 au lieu de +2, semaine de 4 jours -5% au lieu de -10%, Dérégulation +15% au lieu de +20%, Engrais +30% puis -3%/min, pas d'Ouvrier de départ en plus pour la Chine, émissions thermiques à 0.01 °C/min au lieu de 0.04 pour que les paliers tombent vers les minutes 15, 20 et 25.

## 6. Points à trancher par Hugo

1. **Noms des génies inspirés de personnes vivantes.**
   Aujourd'hui : parodies transparentes (Elian Rusk, Wang Voltai), toutes dans `src/Sim/Content/RealWorldNames.cs` pour renommer en une ligne.
   Le rapport nations résume le risque : un jeu perso non diffusé ne risque presque rien ; dès une diffusion publique, même gratuite, le droit à l'image (France, article 9 du Code civil) et le *right of publicity* américain s'appliquent, et le nom parodique transparent garde le risque de reconnaissance (Hart v. EA) sans la protection d'un vrai archétype ; les marques (SpaceX, Starlink, BYD) sont un risque séparé et plus net, aucune n'est utilisée.
   Recommandation du rapport : archétypes avec nom inventé non trompeur (« Rex Orbitan, le Magnat des fusées ») avant toute diffusion, et un avis d'avocat avant la vente.
2. **Vraies nations ou nations fictives transparentes** : les vraies nations portent la vision (« la vraie vie ») mais exposent à des réactions politiques et à des soucis de distribution sur certains marchés.
3. **Génie incarné ou abstrait** : unité héros sur la carte (rapport âge 1) ou conseiller avec bâtiment-vitrine attaquable (rapport nations) ; le MVP est abstrait.
4. **Troisième nation** : la France (grève générale en gag de tutoriel) est la suivante logique.
5. **Ton de fin de partie** : textes satiriques différents pour une victoire vertueuse ou prédatrice, à écrire.
