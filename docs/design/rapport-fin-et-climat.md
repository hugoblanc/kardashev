# Rapport : écran de fin de partie et climat lisible

Session du 7 décembre 2026.
Branche `worktree-agent-a67ddd4dd687ac6a0`.

## Le point de départ

Après sa victoire, Hugo regrettait l'absence de statistiques, le manque d'informations sur la fin de partie, l'impossibilité de regarder la carte, et un climat qu'on voit sans comprendre ce qui se passe.
Il avait aussi fini avec 13 709 Crédits inutilisés sans que le jeu le lui dise.

## Ce qui a été fait

1. **Historique côté client** (`game/scripts/Match/MatchStats.cs`).
   - Une mesure par seconde de jeu et par joueur : stocks, ressources récoltées, Crédits, population, unités militaires, bâtiments, énergie produite, part d'énergie propre, émissions, part du réchauffement, cohésion, indice Kardashev, unités éliminées et perdues.
   - Il note aussi les moments clés (paliers de climat, première attaque de chaque camp, génie accueilli, Projet planétaire, émeutes, victoire) et les choix éthiques (technologies et décrets marqués vertueux ou prédateurs).
   - Il lit la simulation sans jamais rien lui renvoyer : aucun effet sur le déterminisme, `src/Sim` n'a pas été modifié.
   - Il distingue un abandon d'une chute grâce aux commandes `Resign` relevées par `MatchDriver` à chaque tick (valable aussi pour un joueur distant).
   - Un décret abandonné puis repris ne compte qu'une fois comme choix éthique.
2. **Écran de fin** (`game/scripts/Ui/EndScreen.cs`, `StatChart.cs`, `game/scripts/Match/EthicsVerdict.cs`), sorti de `Hud.cs` et créé par `MatchScene`.
   - En-tête : Victoire ou Défaite, la cause (gouvernement tombé, abandon, Projet planétaire), la durée et le climat final avec son palier.
   - Onglet Résumé : bilan chiffré des deux pays, verdict éthique de chaque civilisation, moments clés avec leur heure, courbe des armées marquée des moments clés, et un encart quand le joueur finit avec plus de 1 000 Crédits inutilisés.
   - Onglets Économie, Armée, Énergie et climat, Société : quatre graphiques chacun, une courbe par pays aux couleurs d'équipe, axe du temps en minutes, losanges des moments clés, valeurs et moment sous la souris.
   - Les seuils sont tracés : paliers de climat sur la courbe du climat, seuils de cohésion (bonus, malus, grèves, émeutes).
   - L'onglet Société liste aussi chaque choix éthique de chaque pays avec son heure.
   - Verdict : (choix vertueux moins choix prédateurs), plus un point avec au moins 50 % d'énergie propre en fin de partie, moins un point avec au moins 60 % du réchauffement (s'il dépasse 0,02 °C) ; positif « Civilisation vertueuse », négatif « Civilisation prédatrice », nul « Civilisation pragmatique ».
   - Les trois lignes sous le verdict donnent chaque terme du calcul : rien n'est caché au joueur.
3. **Voir la carte** : le bouton masque le bilan, lève le brouillard de guerre (`FogOfWar.Disabled`), rend la caméra libre (clavier et bords d'écran, même après une partie automatique) et coupe la caméra automatique.
   Une petite barre en haut ramène au bilan ou au menu principal.
4. **Jauge climat** (`game/scripts/Ui/ClimateGauge.cs`) à la place de « Climat +1,76 °C » dans la barre du haut.
   - La valeur, une barre de +1,0 à +3,0 °C avec un trait par palier (blancs une fois franchis), la couleur qui monte avec les paliers et le nom du palier atteint.
   - Au survol, un panneau : la jauge est commune à toute la planète ; chaque palier avec son effet pour tous et son atténuation (Agroécologie) ; le palier atteint ; le temps estimé avant le prochain palier au rythme mondial de la dernière minute, arrondi ; ce qui fait monter le climat (centrales thermiques, Fracturation hydraulique), avec le nombre de vos propres installations émettrices et leur rythme ; la part du réchauffement de chaque pays.
   - Quand un palier tombe, une alerte au centre de l'écran pendant 12 secondes de jeu (elle reste pendant une pause) et la jauge clignote.
   - Le texte des effets vient du contenu du jeu (`ClimateTierDef.Description`) : si un chiffre change, l'interface suit.
5. **Mode de test** `--endcheck DOSSIER` (`game/scripts/Game/EndScreenCheck.cs`) : partie automatique accélérée (x12, bot prédateur pour le joueur, bot vertueux en face, abandon de l'IA à 18 minutes si la partie dure).
   - Il capture l'alerte et le panneau du climat au premier palier (et dit quand l'alerte n'a pas pu être testée), chaque onglet de l'écran de fin avec une infobulle de courbe, puis la carte révélée.
   - Il vérifie l'essentiel, dont les verdicts attendus (prédatrice pour le bot prédateur, vertueuse pour l'autre), et affiche `ENDCHECK OK` ; une exception termine le processus au lieu de le bloquer.
   - Il est ajouté à `game/tools/captures.sh`.
   - Nouvelle option `--profiles A,B` pour choisir la posture éthique des bots dans le client.

![Résumé : bilan chiffré, verdicts, moments clés, courbe des armées](captures/fin-resume.png)

![Énergie et climat : courbes par pays, paliers tracés, valeurs au survol](captures/fin-energie-climat.png)

![Jauge climat et son panneau de détail en cours de partie](captures/climat-detail.png)

## Ce que l'adversaire laisse voir pendant la partie

La jauge ne montre de l'adversaire que sa part du réchauffement, comme le prévoit le GDD (« un panneau montre la part de chacun »).
Le temps avant le prochain palier est mesuré sur la jauge commune et volontairement arrondi (par 5 minutes au-delà de 10) : le rythme mondial exact, moins le rythme du joueur affiché juste en dessous, aurait donné le nombre de centrales thermiques adverses.
Le nombre d'installations émettrices et leur rythme ne sont donnés que pour le joueur lui-même.
L'historique de l'adversaire n'est affiché qu'après la fin de la partie.

## Fichiers partagés touchés (signalés)

- `game/scripts/Ui/Hud.cs` : l'écran de fin et le texte brut du climat sont retirés, la jauge est créée en trois lignes dans la barre du haut ; l'évènement `BackToMenu` du HUD disparaît (c'est l'écran de fin qui le porte).
- `game/scripts/Ui/ResourceTips.cs` : l'ancienne infobulle du climat est retirée (remplacée par le panneau de la jauge).
- `game/scripts/Game/MatchScene.cs` : crée l'historique, l'alimente à chaque image avec les évènements des ticks, ouvre l'écran de fin ; options de posture des bots.
- `game/scripts/Main.cs` : options `--endcheck` et `--profiles`.
- `game/scripts/Match/MatchDriver.cs` : relève les joueurs qui ont abandonné (`Resigned`).

## Revue adverse

Un sous-agent a relu le diff (propreté, bugs, fuite d'informations sur l'adversaire).
Corrigés : décrets comptés à chaque changement (le verdict récompensait le va-et-vient), abandon deviné par la vie du Centre de gouvernement (faux dans les deux sens en vitesse x12), rythme climatique exact qui trahissait les centrales adverses, `--endcheck` qui ne vérifiait pas les verdicts ni ne signalait une alerte non testée, exception avalée qui bloquait le processus, couleurs de palier qui planteraient avec un quatrième palier, division sans garde par le coût du Projet planétaire, ligne `KeyboardEnabled` inutile, « Crédits jamais dépensés » remplacé par « Crédits inutilisés ».
Écartés : la formule d'émission recopiée de la simulation pour le rythme du joueur (une ligne, signalée ici), les deux définitions d'unité militaire (équivalentes avec le contenu actuel, `PlayerInput.cs` est en cours de modification par un autre agent), la courbe du climat coupée au-delà de +3,0 °C (dernier palier à +2,5 °C), la caméra qui bouge aux flèches derrière le bilan (comportement antérieur).

## Vérifications

- `dotnet build Kardashev.slnx` sans avertissement, `dotnet test Kardashev.slnx` vert.
- `--selftest` : 45 sur 45.
- `--endcheck` en 1600 x 900 et en 1280 x 720 : `ENDCHECK OK`, chaque capture relue (rien ne déborde ni ne se chevauche).

## Limites et suites possibles

- Le verdict éthique est un barème simple et lisible ; il pourra tenir compte du temps passé sous chaque décret si on le juge trop sommaire.
- L'historique ne survit pas à la partie : pas de sauvegarde des statistiques ni de replay pour l'instant.
- Le bouton « Abandonner » reste dans la barre du haut en mode carte (il est sans effet une fois la partie finie) ; à masquer quand `Hud.cs` sera libre.
