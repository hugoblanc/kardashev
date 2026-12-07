# Interface des systèmes de l'âge 1

Rapport du 7 décembre 2026.
Toute la progression de l'âge 1 existait dans la simulation, mais le client ne permettait que de commander des unités et de produire.
Ce travail donne au joueur l'accès aux recherches, aux lancements de satellites, aux décrets, au génie et au Projet planétaire, et lui dit à tout moment quoi faire ensuite.
La simulation n'a pas changé de règle : l'interface lit l'état et envoie les commandes qui existaient déjà (`Research`, `CancelResearch`, `SetDecree`, `HostGenius`, `StartPlanetaryProject`).
`CancelResearch` accepte seulement, comme `CancelTrain`, la place de l'élément à annuler (voir « Revue adverse »).

## Comment atteindre le Projet planétaire

La carte « Prochaine étape », en haut à droite, suit ces étapes toute seule ; un clic dessus mène là où l'étape se fait.

1. Bâtissez la chaîne Base militaire (150 matériaux), Complexe industriel (250 matériaux, 100 crédits), Centre spatial (500 matériaux, 400 crédits).
2. Au Centre spatial, recherchez Lanceurs réutilisables (premier bouton de la grille, 300 matériaux et 300 crédits, 60 s).
3. Lancez 3 satellites (deuxième bouton, le compteur 0/3 est sur le bouton) ; après les Lanceurs, chaque lancement coûte 40 % de moins.
4. Accueillez votre génie : sa jauge monte toute seule (un point toutes les 10 s, deux fois plus vite avec un Centre spatial pour les États-Unis, avec 3 parcs solaires pour la Chine) ; gardez la Cohésion au-dessus de 30, puis F4 et « Accueillir ».
5. Produisez 400 MW (indice Kardashev 0,80) : la recherche Fusion compacte au Centre de gouvernement puis 4 centrales à fusion font l'affaire, et 70 % d'énergie propre rendent le projet moins cher (1500 au lieu de 2500 de chaque).
6. Lancez le Projet planétaire (troisième bouton du Centre spatial) et tenez 3 minutes : l'adversaire est averti et peut détruire le Centre spatial.

## Ce qui a été fait

### Recherches et lancements

Un bâtiment qui recherche montre ses technologies dans la grille de commandes, sur la rangée du haut : le Centre de gouvernement après l'Ouvrier, le Centre spatial à partir de la première touche.
Chaque bouton porte l'icône du bâtiment concerné, son coût, et un liseré de la couleur de son tag (vert vertueux, rouge prédateur, cyan neutre).
L'infobulle donne le tag, l'effet, le coût, la durée, l'avancement, et la raison exacte quand le bouton est grisé (ressources manquantes chiffrées, recherche déjà en cours, bâtiment en construction).
Une technologie acquise quitte la grille, comme dans les classiques.
Le lancement de satellite a sa propre icône (une fusée dessinée) et le compteur « x/3 » dans son coin.
Le panneau de sélection affiche la file de recherche à côté de la file de production, sur une seule ligne pour tenir dans la hauteur du panneau.
Un clic sur un élément de la file l'annule et le rembourse ; la touche F annule le dernier.
L'annulation vise une place précise de la file (`Command.CancelResearchAt`, sur le modèle de `CancelTrainAt` de la production) : deux clics rapides ou une recherche qui se termine entre-temps ne décalent rien.

### Panneau Gouvernement

Il s'ouvre par F4 ou par le bouton « Gouvernement (F4) » en haut à gauche, et se ferme par F4, Échap ou la croix.
F4 était libre : F1 aide, F2 armée, F3 pause ; les lettres libres n'avaient pas de sens mnémonique.
Il montre :

- la Cohésion, sa cible, d'où vient la cible (base, décrets, technologies, génie, climat), une jauge avec les seuils 15, 30, 40 et 70, et l'effet actuel ;
- les deux décrets avec leurs trois options (nom, tag, effet), l'option en vigueur encadrée, et le délai avant le prochain changement ;
- le génie : portrait, effets, jauge d'émergence, condition d'accélération, fuite des cerveaux, bouton « Accueillir » avec son coût ;
- l'indice Kardashev, les MW par source, la part d'énergie propre, le climat et votre part du réchauffement ;
- la checklist du Projet planétaire et son état.

Le bouton du haut devient doré avec « génie prêt ! » quand le génie attend d'être accueilli.
La Cohésion (avec une flèche vers sa cible) et l'indice Kardashev sont aussi dans la barre du haut, avec une infobulle détaillée.

### Projet planétaire

Le bouton du Centre spatial (icône de planète) reste grisé tant qu'il manque quelque chose ; sa raison vient de `Simulation.PlanetaryBlocker`, puis du coût.
Son infobulle et le panneau du Centre spatial montrent la checklist : Centre spatial, Lanceurs réutilisables, génie, 3 lancements, 400 MW.
Pendant un projet, un bandeau avec compte à rebours apparaît en haut pour chaque joueur qui en mène un : bleu pour le nôtre, rouge pour celui de l'adversaire.
Le départ d'un projet adverse déclenche aussi une alerte cliquable et un signal sur la minicarte, à l'endroit du Centre spatial adverse.
C'est un choix assumé : les règles avertissent tous les adversaires pour qu'ils puissent détruire ce Centre spatial, comme Age of Empires révèle une Merveille.
L'écran de fin dit « Victoire planétaire » et raconte la fin selon le vainqueur ; il ajoute l'indice Kardashev et les satellites lancés.

### Prochaine étape

La carte en haut à droite calcule l'étape depuis l'état réel (`ProgressionGuide`).
Chaque condition du projet est soit remplie, soit faisable maintenant, soit en cours (chantier, recherche, jauge du génie), soit bloquée par une autre.
La première étape faisable gagne, pour que le joueur ait toujours quelque chose à faire ; quand tout est en cours, elle dit ce qu'on attend et combien de temps.
Un clic choisit un ouvrier et lance la pose du bâtiment, sélectionne le bâtiment où agir, ou ouvre le Gouvernement.
La carte disparaît quand le panneau Gouvernement est ouvert, puisqu'il montre la même checklist.

### Messages

Recherche terminée, satellite en orbite, génie prêt (cliquable), génie arrivé, grève, émeutes, inondation, palier climatique, projet lancé ou annulé.
Seuls les événements du joueur sont annoncés, sauf le climat (partagé) et le Projet planétaire adverse (annoncé par les règles).

## Vérification

- `dotnet build Kardashev.slnx` : aucun avertissement ; `dotnet test Kardashev.slnx` : tout passe.
- `--selftest` : 71 vérifications sur 71, en 1600 x 900 comme en 1280 x 720.
  Il lance une recherche à la touche, vérifie le grisé et la raison, annule le premier d'une file de deux au clic, ouvre le Gouvernement par le bouton puis F4, adopte « Impôt progressif » au clic et vérifie le délai, ferme par Échap.
  Il bâtit ensuite la chaîne jusqu'au Centre spatial, vérifie que le Projet planétaire est grisé avec « Lanceurs réutilisables requis » et que la carte dit de les rechercher.
  Enfin, les deux pays font la course : accueil du génie au clic, lancement du projet à la touche, les deux comptes à rebours visibles, victoire planétaire.
- Options de test, absentes du menu : `--rich` donne 20 000 de chaque ressource aux deux joueurs ; `--selftest` l'implique et retire l'IA adverse, que le test pilote par commandes.
  Modifications de `src/Sim` : `GameContent.CreateDefault` accepte un stock de départ, sans effet sur le contenu par défaut ; l'annulation de recherche à une place donnée, avec son test ; deux textes de `PlanetaryBlocker` corrigés (« Un génie doit être accueilli », « 0,80 » avec une virgule).
  Le stock de départ fait partie du contenu, donc du protocole : le futur contrôle de contenu du multijoueur devra l'inclure.

## Captures

Le panneau Gouvernement, après l'adoption d'« Impôt progressif » (le délai grise les autres options de la Fiscalité) :

![Panneau Gouvernement](captures/ui-gouvernement.png)

Les recherches du Centre de gouvernement, l'infobulle de la Fracturation hydraulique, et les deux files côte à côte dans le panneau :

![Recherches](captures/ui-recherche.png)

Le Centre spatial juste bâti : le Projet planétaire est grisé, l'infobulle et le panneau donnent la checklist, la carte en haut à droite dit quoi faire :

![Projet planétaire bloqué](captures/ui-projet-planetaire-bloque.png)

## Limites et suites

- L'IA adverse du client joue en posture « équilibrée », qui ignore les systèmes : en partie normale, elle ne lance jamais de Projet planétaire, donc l'alerte rouge n'apparaît que dans le self-test.
  Donner à l'IA du client une posture vertueuse ou prédatrice (comme les bots headless) rendrait la course réelle ; c'est un choix de design à trancher.
- Les icônes des technologies réutilisent les modèles des bâtiments (solaire, thermique, ferme, fusion) ; Agroécologie et Engrais partagent la ferme, distinguées par le liseré.
- Les touches suivent la position physique, comme le reste de la grille : sur AZERTY, les recherches du Centre de gouvernement sont sur Z E R T Y.

## Revue adverse

Un sous-agent a relu le diff sans le modifier (rapport dans `_sessions/2026-12-07-ui-systemes/revue-adverse.md`, hors dépôt).
Aucun constat bloquant ; tous les constats sont corrigés, sauf trois écartés ci-dessous.

Corrigés :
- Annuler au milieu de la file de recherche pouvait annuler la mauvaise recherche après deux clics rapides : la simulation annule désormais à une place donnée, comme pour la production.
- Maintenir une touche de la grille répétait l'ordre (jusqu'à 5 lancements payés) : la répétition du clavier est ignorée.
- Coût des boutons figé après l'accueil du génie, garde manquante sur la file de production, « Achevé » affiché après une défaite par conquête, alerte rouge pour un allié, message « génie prêt » qui refermait le panneau, Centre spatial en construction qui rendait le bouton du projet actif sans effet.
- Pour une nation sans génie, la carte dit que le projet est hors d'atteinte au lieu de proposer de le lancer.
- Les chiffres affichés (3 minutes, seuils de Cohésion, file de 5, 10 s, 70 %, indice 0,80) sont lus dans les règles, et le compteur de lancements s'arrête à 3/3.
- Le guide et le panneau Gouvernement ne se recalculent plus qu'à chaque tick de simulation, pas à chaque image.
- Le panneau ne se reconstruit plus quand un bâtiment adverse sélectionné change de file (petit canal d'information).
- Self-test : le remboursement est vraiment vérifié, chaque attente échoue avec ce qu'elle attendait au lieu d'un libellé trompeur plus loin.

Écartés :
- Sortir les recherches des touches W, A, S, D : la grille garde la position physique, comme les unités (le drone est déjà sur W) ; le vrai risque était la répétition, corrigée, et une recherche annulée est remboursée.
- Le ping du Centre spatial adverse remplace la dernière alerte d'attaque pour la touche Origine : c'est voulu, le projet adverse est la menace la plus urgente ; le GDD prévoit déjà que tous les adversaires sont avertis.
- La décomposition de la cible de Cohésion recopie la règle des modificateurs sans ceux des nations : aucune nation n'en a sur la Cohésion aujourd'hui ; un accesseur en lecture dans la simulation sera à ajouter quand ce sera le cas.
