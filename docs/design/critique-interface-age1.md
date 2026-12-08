# Critique de l'interface et du rendu de l'âge 1

Agent critique « interface et rendu », nuit du 2026-12-07 au 2026-12-08.
Périmètre : `game/scripts/Ui`, `game/scripts/Render` (hors `Models`), `game/scripts/Game`, les menus.
Règle d'Hugo : corriger ce qui est incohérent quand j'en suis sûr, sinon remonter le point ; pour l'interface, « regrouper sans rien cacher ».

## Méthode

J'ai joué le jeu par les captures, en 1600x900, 1280x720, 1440x900 et 3840x2160 (`--resolution`).
Moments capturés : menu, Nouvelle partie, Réglages ; début de partie ; scénarios `eco`, `militaire`, `spatial`, `fin-age1` ; partie à 4 (`--teamcheck`) ; écran de fin et ses 5 onglets puis « Voir la carte » (`--endcheck`) ; alerte et détail du climat ; toutes les captures de `--selftest` (Gouvernement F4, recherche, améliorations, infobulles, aide F1, pause, production, Projet planétaire, victoire planétaire).
Chaque capture a été regardée.

## Corrigé

1. **Brouillard de guerre : un bâtiment ennemi détruit hors de vue disparaissait** (bug connu).
   `WorldView` supprimait le visuel dès que l'entité mourait dans la simulation, et jouait même l'explosion : le joueur apprenait une destruction qu'il n'avait pas vue.
   Désormais, un bâtiment ennemi ou une ressource qui meurt hors de vue reste affiché tel que vu la dernière fois (`WorldView.Remembered`), sur la carte comme sur la minicarte, sans explosion, jusqu'à ce que le joueur regarde à nouveau la case.
   Les unités ne sont pas concernées : elles ne sont déjà dessinées que dans le champ de vision.
   Test ajouté au selftest (`SelfTest.Fog.cs`) : un bâtiment adverse vu une fois puis supprimé hors de vue reste affiché.
2. **Menu principal : le soleil de l'animation tombait sur le sous-titre** (« De nos jours vers les étoiles », sur le mot « vers »).
   Les planètes en orbite passaient aussi derrière les panneaux translucides de Nouvelle partie et Réglages, où elles ressemblaient à des grains de poussière.
   Le soleil est retiré ; les planètes ne tournent que sur la page d'accueil, les anneaux restent partout.
3. **Réglages : la case « Plein écran » décochée était invisible** (gris foncé de Godot sur panneau sombre).
   Elle a maintenant un contour clair (`SettingsPanel.Toggle`, utilisé aussi par Nouvelle partie).
4. **Typographie française des textes de contenu** : « +1.5 °C », « +2.5 Crédits/s », « Fermes -10% » à côté de « +1,30 °C » et « -10 % » ailleurs dans l'interface.
   Les descriptions des technologies, décrets, paliers climatiques et améliorations (`GameContent.Age1Systems.cs`, `GameContent.Upgrades.cs`) ont maintenant la virgule décimale et l'espace avant « % ».
   Le correctif d'affichage qui ajoutait l'espace seulement dans la jauge climat (`ClimateGauge.TierEffect`) est retiré.
5. **Coûts sans séparateur de milliers** : « 2500 matériaux » dans la Prochaine étape et le Gouvernement, « 19 810 Crédits » sur l'écran de fin.
   `Texts.Count` (espace insécable) sert maintenant aux coûts (`Texts.CostText`) et à « il manque ... » (`SystemsInfo.Missing`).
6. **Placement sur une ruine mémorisée** : le fantôme de construction devenait vert sur un bâtiment ennemi détruit hors de vue, ce qui trahissait sa disparition.
   Le placement est maintenant refusé sur un bâtiment ou une ressource mémorisés (`WorldView.RememberedOverlaps`, `PlayerInput.CanPlaceHere`).
7. **Sélection d'un bâtiment ennemi hors de vue** (trouvé par la revue adverse) : le panneau montrait ses vrais points de vie et sa production dans le brouillard, et la sélection disparaissait à sa destruction.
   Un bâtiment ennemi hors de vue ne reste plus sélectionné (`PlayerInput._Process`).
8. **Reprise d'une sauvegarde (F9, ou Reprendre au menu) sans aucun retour à l'écran** : la partie changeait sans un mot.
   Un message « Partie reprise à m:ss » s'affiche maintenant.

## Remonté, non corrigé (décision ou périmètre d'un autre)

1. **Couleurs d'équipe en 2 contre 2** : l'allié est rouge (Chine 2) alors que le rouge signifie « ennemi » partout ailleurs (anneaux de sélection, barres de vie, alertes).
   Les couleurs suivent le siège, pas l'équipe ; les passer en couleurs par équipe (alliés bleu et cyan, adversaires rouge et orange) touche les matériaux des modèles.
   À trancher par Hugo.
2. **Lisibilité en 1280x720** : l'interface est dessinée pour 1600x900 puis réduite, si bien que les petits textes du Gouvernement, des infobulles et du détail du climat tombent vers 9 pixels.
   Lisible mais fatigant ; une police minimale plus grande à cette résolution demanderait de revoir la mise en page de ces panneaux.
3. **Panneau de sélection vide au centre** : sans sélection, il affiche trois lignes d'aide et 1 000 pixels de vide ; avec un ouvrier, le texte occupe le quart gauche.
   Piste pour l'agent ergonomie : y mettre la file de production ou les statistiques de l'unité en deuxième colonne.
4. **Panneau de commandes vide** à droite quand rien n'est sélectionné : il reste affiché vide.
   C'est cohérent (la place ne bouge pas), à garder sauf avis contraire.
5. **Fin de partie, mode « Voir la carte »** : les boutons Ouvriers inactifs, Militaires inactifs et Gouvernement (F4) restent actifs alors que la partie est finie.
   Sans conséquence, mais incohérent.
6. **Écran de fin** : la légende du bas (« États-Unis (vous), Chine, moment clé ») double celle de chaque graphique ; le cadre « Moments clés » est aux deux tiers vide.
   Ce sont des choix de l'agent de l'écran de fin, que je ne remets pas en cause sans avis.
7. **Messages de la simulation** : « Impossible : Incompatible avec Irrigation goutte-à-goutte » (majuscule après les deux-points), parce que la raison vient de `Simulation.Research.cs` avec une majuscule.
   Hors de mon périmètre (simulation).
8. **Fuite de 4 objets Godot à la fermeture** (« 4 ObjectDB instances were leaked at exit ») sur toutes les pages du menu.
   Elle existait avant mes changements ; je ne l'ai pas localisée.
9. **Sauvegardes d'avant ce changement refusées** : les descriptions du contenu font partie de son empreinte, donc une sauvegarde rapide ou un replay faits avant ces corrections typographiques sont refusés (message propre « Reprise impossible »).
10. **Clic droit sur un bâtiment ennemi dans le brouillard** : un bâtiment vivant mémorisé peut être attaqué au clic droit, une ruine mémorisée non ; on peut donc encore sonder par le clic droit.
   Fuite mineure, acceptée.
11. **Fantôme rouge sur un bâtiment ennemi jamais vu** (antérieur) : `CanPlaceBuilding` lit la vraie carte, donc le placement révèle un bâtiment inconnu dans une zone explorée.
12. **Test de la mémoire du brouillard incomplet** : il vérifie que la ruine reste et bloque le placement, pas qu'elle s'efface quand la case redevient visible (il faudrait amener une unité sur place).
13. **Barre du haut** : les ressources s'affichent sans séparateur de milliers (« 19650 ») : c'est l'usage des RTS et cela garde des largeurs stables, je n'y touche pas.

## Vu et conforme

- Garde-fou de chevauchement `Hud.LayoutBoxes()` : vert dans les deux résolutions du selftest ; je n'ai ajouté aucun bloc de premier niveau.
- 4K (3840x2160) : interface proportionnée, aucun débordement.
- 1440x900 (16:10) : panneaux du bas plus hauts, rien ne se chevauche.
- Partie à 4 : panneau « Votre équipe / Adversaires », minicarte, écran de fin à 4 colonnes corrects.
- Écran de fin : 5 onglets, infobulles des courbes, verdict éthique, « Voir la carte » avec brouillard levé.
- Barres de vie et état des bâtiments mémorisés : figés hors de vue (règle déjà appliquée par `Fog.InSight`).

## Vérifications

- `dotnet build Kardashev.slnx` sans avertissement, `dotnet test` vert (Sim 166 + 1 ignoré, Net 34).
- Revue adverse par un sous-agent : `_sessions/2026-12-07-rts-futuriste-mvp/revue-critique-interface-age1.md` ; constats 1, 2 (clic gauche), 5 et 9 corrigés, 3, 6, 7 remontés ci-dessus, 4 (espace insécable) corrigé pour les nombres, 8 accepté (même usage que `Main.Restart`).
- `--selftest` 127/127 en 1600x900 et en 1280x720, dont le nouveau test de mémoire du brouillard.
- `--endcheck` et `--teamcheck` OK.
