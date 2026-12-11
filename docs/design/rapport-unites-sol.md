# Rapport : quatre unités au sol de l'âge 1

Rapport du 8 décembre 2026 sur l'implémentation de `unites-sol-age1.md`.
Branche `worktree-agent-a68a0f3f85e1308a0`, commits locaux, rien de poussé.

## Ce qui est livré

- Quatre unités communes à tous les pays, ajoutées en fin de registre pour garder valides les replays de référence de l'âge 1 :
  - le Tireur d'élite (`sniper`) ;
  - l'Infirmier (`medic`) ;
  - l'Éclaireur (`recon`) ;
  - la Batterie antiaérienne (`antiair`).
- Une seule mécanique nouvelle, le soin (`src/Sim/Simulation.Medics.cs`, champ `UnitDef.Heal`, événement `SimEventType.Healed` ajouté en fin d'énumération).
- 17 tests de scénario dans `src/Sim.Tests/GroundUnitsTests.cs` :
  - l'ordre du registre ;
  - le soin (rythme, plafond, ni véhicules ni ouvriers, le plus blessé d'abord, marche vers un blessé, arrêt face à l'ennemi, nouveau chemin vers sa destination quand son blessé est soigné en route) ;
  - neuf paires de contres à coût égal.
- Banc de combat : combats mixtes (`CombatBench.Fight` à plusieurs types), matrice complète en tête de `--bench`, section « Infirmiers ».
- Bots :
  - mix d'armée tiré par la matrice mesurée (`ArmyModule`, `CombatModel`) ;
  - un Infirmier pour six fantassins ;
  - harcèlement des ouvriers par les Éclaireurs ;
  - le tir concentré ignore les unités sans arme ;
  - réserve des Crédits du génie une fois sa jauge pleine.
- Client :
  - boutons et touches de la grille ;
  - infobulles « Fort contre / Faible contre / Peu efficace contre » lues dans les bonus, par le `game/scripts/Ui/Matchups.cs` du guide visuel (mon `UnitMatchups.cs`, qui faisait la même chose, est retiré à la fusion) ;
  - guide « Comment jouer » :
    - le chapitre « Qui bat qui » a deux pages, une pour la Terre sur toute la largeur (sept unités, légende en deux colonnes) et une pour l'orbite ;
    - quand deux unités se battent mutuellement (Drone et Batterie antiaérienne), leurs deux flèches sont côte à côte, chacune avec son étiquette ;
    - l'Infirmier, sans arme, n'est pas sur le graphe : le texte de la page dit qu'il soigne l'infanterie ;
    - la page « L'armée » nomme les quatre nouvelles unités ;
    - images `unit-sniper`, `unit-recon` et `unit-antiair` générées par `game/tools/guide_captures.sh`, qui les produit désormais ;
  - sons synthétisés à l'époque (`art/audio/sfx.py`, remplacé depuis par `tools/gen-sfx.py`) ;
  - tracés de tir propres à chaque unité ;
  - lueur verte de soin au-dessus du soldat soigné.
- Modèles 3D (deux sous-agents) :
  - `art/models/sniper.py`, `medic.py`, `recon.py` et `antiair.py`, et leurs `.glb` ;
  - leurs animations dans `game/scripts/Render/Models/Characters` et `Vehicles`, enregistrées dans `ModelRegistry`.
- Contrôles dans le vrai client :
  - `SelfTest.GroundUnits.cs` forme chaque unité avec sa touche et vérifie son infobulle et son modèle ;
  - `--unitcheck DOSSIER` fait se battre deux armées mixtes et vérifie que chaque nouvelle unité tire ou soigne.

## Mesures

Banc de combat à coût égal (`--bench`, budget 1 500, chaque combat joué des deux côtés).
Le nombre est la valeur ennemie battue par unité de valeur ; au-dessus de 1, l'unité gagne :

| Contre | Rapport | Sens inverse |
| --- | --- | --- |
| Tireur d'élite > Fantassin | 1,55 | 0,59 |
| Éclaireur > Tireur d'élite | 1,38 | 0,69 |
| Éclaireur > Artillerie | 3,22 | 0,28 |
| Blindé > Tireur d'élite | 2,81 | 0,33 |
| Fantassin > Éclaireur | 1,19 | 0,82 |
| Blindé > Éclaireur | 1,39 | 0,69 |
| Batterie antiaérienne > Drone | 2,57 | 0,32 |
| Fantassin > Batterie antiaérienne | 1,34 | 0,70 |
| Blindé > Batterie antiaérienne | 1,67 | 0,56 |

Le triangle d'origine est inchangé : Blindé > Fantassin 2,04, Fantassin > Drone 2,20, Drone > Blindé 1,87.

Infirmiers, à valeur égale contre 21 Fantassins :
- 18 Fantassins et 3 Infirmiers gagnent en gardant 579 de valeur, contre 210 pour l'adversaire ;
- 16 Fantassins et 5 Infirmiers gagnent sans perdre le combat, en gardant 1 406 de valeur, l'adversaire étant anéanti.

Contre des Blindés ou des Tireurs, les Infirmiers ne sauvent rien.

Séries de bots, 10 graines par affrontement, 45 minutes au plus.
Fichiers `series-avant.txt` (avant les nouvelles unités) et `series-final.txt` :

| Affrontement | Avant | Après | Durée avant / après (min) |
| --- | --- | --- | --- |
| Facile / Facile | 4 / 6 | 5 / 5 | 33,7 / 33,2 |
| Facile / Normal | 0 / 10 | 0 / 10 | 14,2 / 14,3 |
| Facile / Difficile | 0 / 10 | 0 / 10 | 12,9 / 12,9 |
| Normal / Normal | 8 / 2 | 8 / 2 | 20,5 / 18,1 |
| Normal / Difficile | 2 / 8 | 3 / 7 | 18,8 / 17,2 |
| Difficile / Difficile | 3 / 7 | 6 / 4 | 16,5 / 16,5 |

Sur 20 graines, Normal contre Difficile donne 4 / 16, contre 3 / 17 avant : la hiérarchie des niveaux tient.

Part de la valeur produite par les bots Normal et Difficile :
- Tireurs d'élite : 10 % ;
- Infirmiers : 4 % ;
- Éclaireurs : 0 à 1 % ;
- Batteries antiaériennes : 2 à 3 % ;
- Fantassins : 32 %, contre 46 % avant.

Les nouvelles unités prennent leur place surtout sur les fantassins, sans retarder l'ouverture.
Le bot atteint 20 ouvriers en 5m00 (Normal) et 4m27 (Difficile), comme avant.

## Problèmes rencontrés et décisions prises

- **Coûts déplacés vers la Nourriture et les Matériaux.**
  Avec un premier réglage plus cher en Crédits (Tireur 40 Nou + 60 Cr), le bot Difficile manquait de Crédits 12 % du temps et perdait son avance sur le Normal (7 / 13 sur 20 graines).
  Avec les coûts actuels, c'est 9 % du temps, et Normal contre Difficile revient à 4 / 16.
- **Accueil du génie.**
  Les nouvelles unités dépensent des Crédits en continu : le bot prédateur n'accueillait plus son génie (300 Crédits) en 20 minutes, et le test `Predator_bot_keeps_its_cohesion...` échouait.
  Le bot réserve désormais ces Crédits dès que la jauge est pleine (`SystemsModule.GeniusWaitsForCredits`).
- **Troncature des dégâts.**
  Les dégâts sont des entiers : un malus de -50 % ou -60 % sur 5 dégâts donne 2 dans les deux cas.
  L'Éclaireur a donc 8 dégâts toutes les 0,8 s plutôt que 5 plus souvent, pour que ses malus se règlent finement.
- **`InfantryShare` ne compte que les fantassins.**
  Y inclure le Tireur décalait la répartition Nourriture / Matériaux dès la première minute et retardait les 20 ouvriers d'environ 40 s.
- **Infobulle.**
  « Faible contre » ne reprend pas une unité déjà listée en « Fort contre » : sans ce filtre, la Batterie antiaérienne se disait faible contre le Drone, parce que le Drone a un bonus contre l'armure Véhicule.
  Les vrais contres de la Batterie (Fantassin, Blindé) ne viennent pas des bonus mais de ses malus : ils ne sont visibles que dans « Peu efficace contre » et dans la matrice.
- **Modèles.**
  L'Infirmier porte la croix blanche sur fond vert des premiers secours (ISO 7010), pas la croix rouge, qui est un emblème protégé et se lirait comme l'équipe rouge.

## Vérifications

- `dotnet build` : aucun avertissement.
- `dotnet test Kardashev.slnx` après la dernière fusion de `main` : Net 81 sur 81, Sim 389 sur 391 (2 ignorés, qui l'étaient déjà).
- `--guidecheck` : 150 contrôles sur 150 ; 146 avant, plus 4 pour la nouvelle page « Qui bat qui en orbite ».
- `--selftest` en 1600x900 et en 1280x720 : tous les contrôles passent, dont les 11 nouveaux.
- `--unitcheck` : les huit unités au sol tirent ou soignent, dont les quatre nouvelles.
- Captures dans `_sessions/2026-12-07-rts-futuriste-mvp/captures/unites-*.png`.

## Revue adverse

Rapport complet : `_sessions/2026-12-07-rts-futuriste-mvp/revue-unites-sol.md`.

- Corrigé, bloquant : 98 fichiers `.cs.uid` générés par Godot avaient été commités par erreur ; ils sont retirés de l'index.
- Corrigé, important : un infirmier en attaque-déplacement qui abandonnait un blessé (mort, soigné par un autre) gardait le chemin vers lui, puis filait en ligne droite ; il replanifie maintenant vers sa destination, avec un test.
- Corrigé, mineur : un commentaire mal placé dans `SystemsModule`, le nombre de tests de ce rapport.
- Écartés pour l'instant, mineurs et notés ici :
  - l'infirmier s'arrête aussi en vue d'un bâtiment ou d'un ouvrier ennemi, comme le dit la conception ;
  - un clic droit sur un blessé ne lui donne pas la priorité ;
  - si le bot veut un infirmier qu'il ne peut pas payer, la Base militaire attend ce tour-là ;
  - la recherche de blessés se fait à chaque tick quand personne n'est à portée, acceptable aux effectifs actuels.

## Pour l'intégrateur

- `--gallery lineup` coupe la rangée des unités au bord droit de l'image depuis l'ajout des quatre modèles : `ModelGallery.cs` doit passer à la ligne.
- Les `.glb` neufs demandent un `Godot --headless --path game --import` dans chaque copie de travail, sinon les unités s'affichent en cubes.
- Deux contrôles de début de partie du `--selftest`, joués avant tout code de cette branche, échouent parfois :
  - une fois, six contrôles de sélection à la souris (rectangle, groupes, ouvriers inactifs), dans un lancement par `guide_captures.sh` pendant que d'autres jeux tournaient ;
  - une fois, « Maj + clic sur le bouton : tous les ouvriers inactifs » en 1280x720 ;
  - une fois, « génie prêt : bouton Accueillir actif » dans le scénario `spatial` en 1600x900, suivi de 27 échecs en cascade (projet, orbite, carte de test) ; ce contrôle concerne le joueur humain, que les changements de bots de cette branche ne touchent pas.
  Relancés seuls, ils passent (246 sur 246 aux deux résolutions) : c'est sans doute une sensibilité à la charge de la machine, à rendre robuste.
