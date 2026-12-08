# Rapport : lot 5b de l'âge 2 (une partie d'âge 2 jouable dans le client)

Rapport du 8 décembre 2026, branche de l'agent, avec `main` fusionné au commit `a88a9c6` (lots 0 à 5a, 6a, 7a, 7b, 8 et finitions de l'âge 1).
Le plan suivi est `plan-technique-age2.md`, section 7 et lot 5b de la section 12.
Une seule modification dans `src/` : `Simulation.Create` donne au départ les sept stocks du contenu, pas seulement les trois de l'âge 1 (le stock par défaut des quatre stocks d'âge 2 est 0, donc rien ne change en partie normale), avec `src/Sim.Tests/StartingStockTests.cs`.
Elle sert au test `--rich` du client, qui doit pouvoir payer une Capsule de retour (matériaux avancés et hélium-3).
Rien n'a été touché dans `src/Bots`, `src/Sim/Content` ni `PlayerState`.
Lectures dans `src/Sim` : `PlayerState` (`InTheatre`, `PlanetaryDone`, `EconomyIn`, `Age`), `Simulation.DeliveryBlocker`, `ScenarioCatalog`, `OrbitMapGenerator` (rayons des orbites pour la mini-carte), `GameContent.Age2Orbit` ; aucune lecture de `src/Bots`.

## En bref

- Une partie d'âge 2 se joue de bout en bout dans le client : Projet planétaire, ouverture de l'orbite, jeu sur les deux cartes, perte et retour d'une carte, fin de partie.
- Les onglets de carte (`TheatreTabs`) remplacent le bouton provisoire du lot 5a ; F6 reste.
- Une attaque, un bâtiment fini, un déficit d'énergie ou l'ouverture d'une carte cachée donnent un message cliquable qui affiche cette carte et cadre l'endroit, avec un son d'alerte.
- Le menu propose l'âge maximal 2 et le départ « Orbite » ; `--theatre orbit` lance une vraie partie d'âge 2, l'ancien bac à sable est devenu `--theatre orbit-test`.
- L'écran de fin dit quelles cartes chaque joueur tenait et ce qui l'a éliminé.
- Selftest : 2 résolutions, résultats en fin de rapport.

## Ce qui a été fait

### 1. Les cartes ouvertes en cours de partie

- Les théâtres existent dès la création de la partie quand l'âge maximal dépasse 1 (lot 1) : les vues existent donc déjà, il n'y a rien à créer en cours de partie.
- L'onglet de l'orbite est là dès le départ, grisé, avec l'état « verrouillée » et une infobulle qui dit comment l'ouvrir.
- À l'ouverture, un message vert « Orbite ouverte : votre Dock orbital et deux Cargos vous attendent. Clic ou F6 : y aller » mène sur l'orbite, caméra sur le Dock, avec le son du Projet.
- Une carte se montre si le joueur la tient, si c'est la Terre, si son Projet est achevé, ou si la partie est finie pour lui (`MatchScene.CanShow`) ; c'est déduit des règles, donc juste aussi après un chargement.

### 2. L'âge 2 au menu et en ligne de commande

- `MatchSetupPanel` : `ClientMaxAge = MatchSetup.MaxSupportedAge` ; choisir le départ « Orbite » relève l'âge maximal ; la case « victoire planétaire » et sa bulle disent qu'elle ouvre l'orbite en âge 2 ; un problème de configuration (plus de 2 joueurs au-delà de l'âge 1, départ d'un âge supérieur, départ orbite sans Projet) s'affiche avant de lancer.
- Il n'existe pas de salon multijoueur avec choix de l'âge dans le client : rien à y faire.
- `--theatre orbit` lance le départ « orbite » en âge 2 ; `--scenario orbite` relève aussi l'âge sauf si `--max-age` est donné, et la validation refuse alors une combinaison impossible au lieu de planter.

### 3. Boutons et textes

- Pas de tir (case 0 de la page « II » des bâtiments de l'âge 2 du lot 6a), Module de station (case 6 du Pas de tir), Capsule de retour (case 8 du Dock, la case 6 allant au Torpilleur du lot 6b), Constellation (ligne dans l'infobulle du lancement) : boutons, infobulles (`DeliveryTooltip` : coût, durée, lieu d'arrivée, raison du refus) et modèles 3D provisoires (`Render/Models/Space/ReturnModels.cs`).
- En âge 2, le Projet « ouvre l'orbite » partout : Gouvernement, bandeaux de décompte, infobulles, guide, message de lancement.
- Le guide « Prochaine étape » suit la carte affichée : après le Projet, il mène aux Cargos et à la flotte en orbite, à la Capsule si la Terre est perdue, au Centre spatial, au Pas de tir puis au Module si l'orbite est perdue ; un clic bascule d'abord sur la bonne carte.

### 4. Onglets, alertes, barre du haut

- `Ui/TheatreTabs.cs` : un onglet par carte sous le bouton Gouvernement, avec son nom, un état (« affichée », « attaquée ! », « verrouillée », « perdue »), une pastille par joueur présent, un cadre qui clignote 6 s quand une unité y est touchée pendant que la carte est cachée.
- Les alertes d'une carte cachée (`Hud.Theatres.cs`) : « Nous sommes attaqués sur la carte « Terre » ! Clic : y aller » (le clic va à la dernière attaque), bâtiment fini, déficit d'énergie, entrée et perte de cartes des adversaires ; `MatchAudio` joue l'alerte même quand la carte est cachée.
- La population et l'énergie de la barre du haut sont celles de la carte affichée, et leur bulle le dit ; les stocks restent nationaux.

### 5. Écran de fin

- Deux lignes de plus quand la partie a plusieurs cartes : « Cartes tenues à la fin » et « Éliminé par » (« perte de Orbite puis Terre », « abandon », ou « - »).
- Le titre d'une conquête dit « L'adversaire a perdu toutes ses cartes. » ou « Vous avez perdu toutes vos cartes : ... ».
- La frise garde le Projet achevé, les pertes de carte et les retours (une entrée par carte reprise, pas de doublon avec le Projet).

### 6. Restes du lot 5a

- Mini-carte de l'orbite : fond plus clair, quadrillage, orbites tracées, Terre bleue et lunes grises, brouillard inexploré moins opaque.
- Le Dock est en case 0 du menu du Cargo.
- Les objets de l'orbite ont une description (`Texts.Blurb`) : Dock, Cargo, Chasseur, Frégate, Constellation, Pas de tir, Module, Capsule, régolithe, astéroïde.

## Selftest

- `SelfTest.Age2.cs` (nouveau), lancé par `--selftest` après les essais du lot 5a, ou seul avec `--theatre orbit` : départ « fin-age1 », onglet verrouillé, F6 refusé, textes du Projet, Projet achevé en accéléré, clic sur « Orbite ouverte », Cargos envoyés sur la Lune puis au régolithe, grille du Dock (Capsule refusée tant que la Terre tient), attaque sur la Terre cachée (onglet et message, clic qui y ramène), perte de la Terre, guide vers la Capsule, Capsule à la touche, retour sur Terre, perte de l'orbite, Pas de tir sur la page II, fin de partie et lignes de l'écran de fin.
- `SelfTest.Theatres.cs` : le bouton provisoire remplacé par les onglets, le bac à sable sous `orbit-test`, les nouveaux objets dans la vérification des descriptions.
- `--selftest` : 204 sur 204 en 1600 x 900 et en 1280 x 720 ; la partie d'âge 2 seule (`--theatre orbit`) : 29 sur 29 dans les deux résolutions, après le dernier déplacement de la Capsule.
- Toutes les captures ont été regardées (onglets, alertes, orbite, Terre perdue, retour, orbite perdue, écran de fin).
- `dotnet build Kardashev.slnx` et `dotnet build game/Game.csproj` : 0 avertissement.
- `dotnet test Kardashev.slnx` : `Net.Tests` 63 sur 63 ; `Sim.Tests` 296 réussis, 5 échecs qui existent déjà sur `main` (voir « Ce qui reste »).

## Revue adverse

Rapport complet : `_sessions/2026-12-07-rts-futuriste-mvp/revue-age2-lot5b.md`.

- B1 (Pas de tir absent de la grille) : corrigé, il est sur la page « II » du lot 6a, et le selftest le vérifie.
- I1 (`--scenario orbite` plantait sans `--max-age 2`) : corrigé, l'âge est relevé avant la validation.
- I2 (carte perdue redevenue « verrouillée » après un chargement) : corrigé, l'accès se déduit des règles ; le message « Retour en orbite » d'une partie chargée aussi.
- I3 (« Éliminé par » faux après une carte perdue puis reprise) : corrigé, une carte reprise sort de la liste des pertes.
- I4 (déficit d'énergie d'une carte cachée muet) : corrigé, message par carte, cliquable.
- M1, M2, M3, M5 : corrigés (commentaires, `--max-age` explicite respecté, pas de « perdue » dans le bac à sable, alerte sur la dernière attaque).
- M4 : corrigé (pas d'alerte « l'adversaire entre en orbite » au tick 0 du départ orbite, pas de doublon sur la frise).
- M6 : « construisez des logements » remplacé hors de la Terre ; écartés : alerte de recherche finie (la recherche est nationale, pas attachée à une carte), barre du haut dans `Hud.cs` (trois lignes, `Hud.TopBar.cs` ne fait que la construire) ; les onglets en haut à gauche sont un écart voulu, expliqué plus bas.
- M7 : en partie corrigé (perte de l'orbite et Pas de tir ajoutés) ; restent non couverts le vrai départ « orbite » et une sauvegarde suivie d'un chargement.
- M8 : `_everHeld` supprimé ; la double voie d'infobulle (`TrainTooltip`, `TooltipSource`) est gardée, le texte fixe servant avant le premier survol.

## Écarts au plan

- Les onglets sont dans la colonne de gauche, sous le bouton Gouvernement, là où était le bouton du lot 5a, et pas en haut à droite : la carte du guide occupe déjà ce coin.
- Le plan parlait de créer les vues des cartes ouvertes en cours de partie : elles existent dès le départ, l'onglet passe seulement de « verrouillée » à ouvert.

## Ce qui reste

- 5 tests de `src/Sim.Tests` échouent sur `main` au commit `a88a9c6`, tous dans `SkirmishBotTests` (les bots en orbite du lot 7b : retour sur Terre, retour en orbite, flotte et bouclier, deux parties Difficile au départ orbite).
  Ils échouent de même avec le `Simulation.cs` de `main` à la place du mien (vérifié sur deux d'entre eux) : c'est la collision entre les coûts d'âge 2 du lot 6a et les bots du lot 7b, hors de ce lot et de `src/Bots` où je n'ai pas le droit d'écrire.
- Pour l'intégrateur, cases de `CommandGrid.SlotOf` convenues avec les autres agents : Pas de tir en case 0 de la page II (lot 6a, dont le bouton de page est en case 17) ; Module de station en case 6 du Pas de tir ; Capsule en case 8 du Dock ; Torpilleur en case 6 du Dock (lot 6b) ; cases 3 à 5 du Dock et du Pas de tir pour les améliorations du lot 6c.
- Une case 11 occupée prend la touche H (« sélectionne le Centre de gouvernement ») : le lot 6c y met le Premier Pétale sur la grille du Cargo seulement.
- Non couverts par le selftest : le départ « orbite » direct, une sauvegarde puis un chargement d'une partie à deux cartes.
- Les modèles 3D du Pas de tir, du Module et de la Capsule sont des assemblages provisoires de modèles existants.

## Décisions pour Hugo

- Les onglets à gauche sous le Gouvernement (choix fait) ou en haut à droite comme dans le plan, en déplaçant la carte du guide.
- La question du gouverneur (GDD, section 6, point 7) reste ouverte : ce lot ne fait qu'alerter et ramener le joueur sur la carte attaquée.
