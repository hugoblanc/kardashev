# Rapport - menu de partie et parties de 2 à 8 joueurs contre l'IA

Agent « menu et parties multijoueurs », nuit du 7 au 8 décembre 2026.
Objectif minimum d'Hugo : jusqu'à 4 joueurs contre l'IA (1v1, 2v2 avec une IA alliée, chacun pour soi à 3 ou 4).
Livré : 2 à 8 joueurs, en équipes ou chacun pour soi, sur 4 tailles et 3 types de carte, avec un écran de configuration et un écran Réglages.

## Ce qui est fait

### Simulation (`src/Sim`)

- `MatchSetup` (la description de partie que toutes les machines partagent) porte désormais le type de carte, les ressources de départ (Réduites 50 %, Standard, Abondantes 300 %) et la victoire planétaire activable.
- `MatchSetup.Validate()` refuse une partie impossible : moins de 2 ou plus de 8 joueurs, tous dans la même équipe, équipe hors de 0 à 7, carte trop petite pour le nombre de joueurs ou plus grande que Très grande.
  Le message réseau et les replays passent par la même validation.
- `MapSizes` : Petite 96, Moyenne 128, Grande 160, Très grande 208 ; `MinFor(n)` donne la plus petite taille où chaque départ garde toutes ses ressources (Petite jusqu'à 4 joueurs, Moyenne jusqu'à 6, Grande pour 7 et 8).
- Départs : placés à égale distance du centre, régulièrement sur un anneau, aussi loin que la carte le permet.
  Les alliés sont assis côte à côte (2v2 et 3v3 deviennent côté contre côté).
  À 2 et 4 joueurs, on retombe exactement sur les coins d'avant : les parties à 2 joueurs sont identiques bit à bit à avant ce travail (les tests d'équité existants passent sans changement).
- Les angles viennent de `FixTrig` (sinus et cosinus en virgule fixe, série de Taylor sur entiers), donc déterministes sur toutes les machines.
- Trois types de carte, qui ne changent que le terrain entre les bases :
  - Continent : l'ancienne carte (lacs et rochers épars) ;
  - Lacs : un grand lac central et beaucoup de lacs moyens ;
  - Montagnes et cols : une crête rocheuse entre chaque paire de bases voisines, percée d'un col de 7 cases à la même distance sur chaque crête, et un massif au centre.
- Toutes les bases peuvent toujours se rejoindre à pied : si le terrain en coupe une, un couloir de 3 cases est ouvert vers le centre (les ressources dessus sont retirées, sauf celles des kits de départ).
  Sur 150 graines, tous types et nombres de joueurs, ce couloir n'a jamais été nécessaire (sonde de la revue).
- Victoire : une équipe gagne quand toutes les autres sont éliminées, ou quand un de ses membres achève le Projet planétaire (c'était déjà codé par équipe, maintenant testé).
- Abandonner deux fois ne relance plus l'élimination (le second ordre est ignoré).
- Le climat était déjà mondial ; les alliés ne s'attaquent pas (`AreEnemies` compare les équipes) ; la vision partagée était déjà faite côté client.

### Réseau (`src/Net`)

- Les nouvelles options voyagent dans le message de partie et dans les replays : protocole 3 vers 4, format de replay 2 vers 3 (les anciens replays sont refusés proprement).

### Bots (`src/Bots`, changement localisé au choix de cible)

- `BotContext.PickTarget` : le QG ennemi le plus proche ; parmi ceux à 15 % près de cette distance, le joueur suivant dans l'ordre des index.
- `BotContext.TargetArmy` : l'armée de l'équipe visée ; `TacticsModule` s'y compare avant d'attaquer ou de contre-attaquer (avant, la somme de tous les ennemis rendait toute attaque perdante en chacun pour soi).
- Mesure (`--players 4 --bots normal --games 8`) : avant, avec la règle « le plus proche, ex aequo au plus petit index », p0 et p1 étaient attaqués à deux et p2/p3 gagnaient tout ; après, 2 victoires par siège.
- L'agent IA adverse est prévenu ; il ne touche pas ces lignes.

### Headless (`src/Headless/TeamsMode.cs`)

- `--teams 2v2|3v3|1v1v1v1|ffa`, `--players N`, `--map continent|lakes|highlands`, `--size small|medium|large|huge|N`, `--bots`, `--nations`, `--games`.
- `--fairness` : pour chaque joueur, ressources à 20 cases du QG, distance de marche (métrique octile, comme le pathfinder) vers le centre et vers l'ennemi le plus proche.

### Client (`game/`)

- Menu principal : Nouvelle partie, Réglages, Quitter (`MainMenu.cs`).
- Écran Nouvelle partie (`MatchSetupPanel.cs`) : un rang par joueur (pays, équipe, niveau de l'IA, retirer), préréglages 1 contre 1 / 2 contre 2 / chacun pour soi à 4, ajout d'IA jusqu'à 8 ; taille et type de carte, graine saisissable et bouton Aléatoire ; ressources, vitesse, victoire par conquête (toujours active), victoire planétaire, brouillard.
  Les tailles trop petites sont grisées et la taille monte toute seule ; une partie sans deux équipes ne peut pas partir.
  La dernière configuration lancée est retrouvée au prochain lancement (`user://last_match.cfg`).
- Écran Réglages (`SettingsPanel.cs`, `Settings/GameSettings.cs`) : volume général, musique, effets, vitesse de défilement de la caméra, plein écran, taille de fenêtre ; enregistrés dans `user://settings.cfg`.
  Les volumes s'appliquent aux bus audio `Master`, `Music`, `Effects` s'ils existent : aujourd'hui seul `Master` existe, l'agent audio doit nommer ses bus ainsi pour que Musique et Effets agissent.
  Les parties de test (`--selftest`, `--screenshot`, `--resolution`...) ne lisent ni n'écrivent ces fichiers : les réglages d'Hugo ne changent pas les captures, et les tests n'écrasent pas ses réglages.
- `MatchOptions` décrit désormais des sièges (`SeatOptions` : pays, équipe, niveau d'IA ou humain) ; le siège 0 reste le joueur local.
- En partie : 8 couleurs d'équipe, couleur « allié » (bleu ciel) pour la sélection et les barres de vie, « Allié - Chine 2 » dans le panneau d'info, liste des joueurs par équipe avec « éliminé » (à partir de 3 joueurs seulement, pour ne pas charger le 1v1).
  Deux joueurs de même pays sont numérotés (« Chine 2 », « Chine 4 »).
- Écran de fin : « États-Unis (vous) et Chine 2 contre États-Unis 3 et Chine 4 », messages au pluriel, verdicts éthiques sur deux colonnes, tableaux et légendes avec les noms numérotés, moment clé « Victoire : équipe entière ».
- Axe des graphiques entiers : plus de graduations « 0, 0, 1, 1 » quand rien ne s'est passé.
- `--teamcheck DOSSIER` (`Game/TeamCheck.cs`) : partie à 4 (2v2 par défaut, `--teams`, `--players`, `--map`) jouée par des bots dans le vrai client ; vérifie la liste des joueurs, une couleur par joueur, la vision partagée, la couleur d'allié, le brouillard sur les ennemis, puis fait abandonner les adversaires un par un (la partie continue, la liste marque « éliminé ») jusqu'à la victoire et l'écran de fin ; captures à chaque étape.
- `--menu home|setup|settings` (avec `--teams` pour remplir les sièges) pour capturer le menu.

## Vérifications

- `dotnet build Kardashev.slnx` : 0 avertissement.
- `dotnet test` : Sim 128 + 1 ignoré, Net 29, tout vert.
  Nouveaux tests (`MultiplayerTests.cs`) : coins à 2 et 4, alliés côte à côte, équité et connexité pour 2 à 8 joueurs sur chaque type (3 graines), types de carte distincts, setups refusés, ressources de départ, alliés qui ne se tirent pas dessus même sur ordre, victoire d'équipe, chacun pour soi, Projet planétaire d'équipe, victoire planétaire désactivée, déterminisme et replay à 4 bots Difficile en 2v2 sur 12 minutes sans tir allié.
  Net : aller-retour du `MatchSetup` complet.
- `--selftest` : 95/95 en 1600x900 et en 1280x720 ; `--endcheck` OK.
- `--teamcheck` : OK en 2v2 (Continent), chacun pour soi à 4, et 4v4 sur Montagnes et cols (carte Grande).
- Headless, bots Normal : 2v2 8 graines 4/4, chacun pour soi à 4 8 graines 2/2/2/2, parties de 17 à 37 minutes.
- Captures regardées : `docs/design/captures/menu-*.png`, `equipes-*.png`.

## Revue adverse

Rapport complet : `_sessions/2026-12-07-rts-futuriste-mvp/revue-menu-multijoueurs.md`.
La revue a vérifié que les parties à 2 joueurs donnent le même hash qu'avant sur 8 graines, bots compris, et l'équité des départs sur 150 graines.
Corrigés :
- M1 : équipe négative (la partie finissait au tick 1), carte sans maximum, setup réseau non validé ;
- M2 : `--resolution` invisible pour le jeu (Godot le consomme), donc les réglages et la dernière partie du joueur fuyaient dans les tests (le selftest passait 93/95 vérifications, 95/95 maintenant) ;
- F1 : le couloir de secours ne retire plus de ressources d'un kit de départ ;
- F2 : comptage d'équité à 20 cases (à 22, un champ contesté entrait parfois) ;
- F3 : en équipe, le bot se compare à toute l'équipe visée ;
- F5 : une ligne de commande impossible (`--players 9`) revient au menu avec un message au lieu de planter ;
- F6 : « IA 2 » dans le menu et « Chine 2 » en partie désignent le même siège ;
- F7 : réglages aussi enregistrés en quittant depuis la page ;
- F8 : deux vérifications du teamcheck vraies par construction retirées ;
- F9 : commentaires faux corrigés ;
- F10 : la graine n'accepte que des chiffres.
Écarté : F4 (les bots Vertueux et Prédateur préparent le Projet planétaire même désactivé) relève de la stratégie des bots, périmètre de l'agent IA adverse, et le menu utilise le profil Équilibré.

## Ce qui reste

- Chacun pour soi à 3 : un siège gagne presque tout (p1 11 fois sur 12, même avec trois fois le même pays).
  Les trois bots lancent leur vague vers 13-14 min en même temps et c'est celui qui défend chez lui qui l'emporte ; c'est une question de stratégie de bot, signalée à l'agent IA adverse.
- En équipe, un joueur éliminé alors que ses alliés jouent encore reste spectateur sans écran dédié jusqu'à la fin de la partie.
- Pays : seuls les États-Unis et la Chine ont un contenu ; à 4, les pays se répètent (numérotés).
  D'autres pays sont du contenu (`GameContent`), hors de ce travail.
- Pas d'écran Réglages en cours de partie (seulement depuis le menu).
- Bots Vertueux et Prédateur : ils préparent le Projet planétaire même quand cette victoire est désactivée (agent IA adverse).
- La barre du haut peut déborder à droite quand les nombres grandissent (vu sur une capture : « Abandonner » coupé) ; c'est le périmètre de l'agent ergonomie.
- Le menu ne propose pas les positions aléatoires ni les équipes fixées par l'hôte en réseau : le lobby réseau ne sait pas encore choisir les équipes.

## Décisions à remonter à Hugo

- Les alliés sont assis côte à côte (côté contre côté) ; l'autre option classique est « positions aléatoires ».
  À ajouter au menu si tu veux.
- Les ressources Abondantes valent 300 % du départ standard et les Réduites 50 % : à ajuster à l'usage.
- Les vitesses du menu sont Lente x0,75, Normale x1, Rapide x1,5 (réglables ensuite en partie avec + et -).
