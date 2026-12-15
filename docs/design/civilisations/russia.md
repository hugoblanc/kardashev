# Russie (`russia`)

Réalisée le 12/12/2026 dans le cadre de `GABARIT.md` ; contenu dans `src/Sim/Content/GameContent.Nation.Russia.cs`.
Conception d'origine : `_sessions/2026-12-07-rts-futuriste-mvp/civilisations/russia.md` ; Hugo a confirmé la Russie le 12/12/2026.
Le ton reste celui de la conception : aucune unité nommée d'après une force réelle, aucun conflit en cours, aucun symbole d'État ; l'humour vise le secret d'État, la communication officielle et l'économie de rente.

## Identité

Rente et rouleau : une énergie fossile abondante, des matériaux en masse, et une armée lente qui tient la ligne puis écrase ce qui s'y entasse.
Forces : Centrales thermiques +10 % de MW et Matériaux +10 %, donc un Complexe industriel plus tôt ; le Grenadier, dont la grenade touche tout un paquet ; des vaisseaux de ligne qui encaissent.
Faiblesses : Centres d'affaires -15 % ; des unités propres plus lentes que leur famille, dont les obus ratent ce qui bouge ; le Grenadier ne vise jamais un drone.
Elle se joue différemment parce que sa voie fossile lui coûte moins cher qu'aux autres, et que ses Grenadiers punissent l'adversaire qui avance en masse.

## Bonus

| Source | Effet |
| --- | --- |
| Nation | Centrales thermiques +10 % de MW (+15 % avant le 13/12), Matériaux récoltés +10 %, Centres d'affaires -15 %. |
| Génie (Sergueï Korolev, le Constructeur en chef) | Centre spatial -20 %, lancements -15 % ; défaut, secret d'État : recherche -5 %. Accueil 250 Crédits ; accéléré par un Centre spatial. |
| Signature (3 lancements) | « Sièges à vendre » : +2,5 Crédits/s ; calculateurs balistiques : Centres de données +15 % de Calcul (depuis le 14/12). |
| Âge 3 | L'héritier de la fusée : Brise-glace d'astéroïdes -15 %, Segments d'essaim -10 %. |
| Technologie propre | Route maritime du Nord (Centre de gouvernement, touche D, prédatrice, 400 Crédits, 60 s) : Centres d'affaires +25 %, émissions +15 %, Cohésion -3. |

## Unités propres

| Âge | Bâtiment | Unité | Remplace ou ajoute | Chiffres | Contres |
| --- | --- | --- | --- | --- | --- |
| 1 | Base militaire | Grenadier (`grenadier`) | En plus du Fantassin | 55 Nourriture, 20 Matériaux, 35 Crédits ; 55 PV ; 2,0 cases/s ; dégâts 18 en obus de zone (rayon 0,8, 30 % au bord, obus à 5 cases/s), portée 6, minimum 2, un tir toutes les 2,5 s ; +50 % contre les civils, -60 % contre les véhicules, -25 % contre le siège et les bâtiments ; 20 s | Blindé, Tireur d'élite, Drone (qu'il ne peut viser), Artillerie |
| 2 | Dock orbital | Frégate modulaire (`modular_frigate`) | Remplace la Frégate laser | 85 Matériaux avancés, 180 Masse orbitale ; 420 PV ; 2,4 cases/s ; dégâts 17 ; +50 % contre les Chasseurs ; 34 s | Torpilleur cinétique, Plateforme de défense |
| 3 | Chantier stellaire | Brise-glace d'astéroïdes (`icebreaker_tug`) | Remplace le Remorqueur | 130 Matériaux avancés, 110 Hélium-3, 90 Flux ; 380 PV ; dégâts 44, portée 8 ; +200 % contre les bâtiments, -25 % contre Chasseurs et Drones ; 38 s | Corvette, Lance-faisceau, Nuée de drones |
| 4 | Chantier galactique | Lanceur à fragmentation (`fragmentation_launcher`) | Remplace le Brise-coque | 70 Flux, 40 Matière exotique ; 110 PV ; 3,8 cases/s ; dégâts 30 en obus de zone (rayon 1,5, 30 % au bord, obus à 5 cases/s), portée 7, minimum 2 ; +200 % contre les Vaisseaux, -50 % contre les Chasseurs ; 24 s | Sentinelle, toute flotte qui bouge |

Banc à coût égal (`--nation-bench russia`) du Grenadier : voir la section Équilibre.
Les unités des âges 2 à 4 n'ont pas de banc par nation (section 11 du gabarit) ; elles sont ajoutées aux tests des triangles de leur carte : la Frégate modulaire bat les Chasseurs et perd contre les Torpilleurs (`OrbitFleetTests`), la Corvette bat le Brise-glace (`SolarFleetTests`), le Lanceur à fragmentation bat les Vaisseaux-mondes de 1,91 à 2,08 fois son prix (le Brise-coque 1,68 à 1,80) et la Sentinelle le bat de 1,92 à 2,07 fois (`GalaxyFleetTests`).

Écarts à la conception :
- Le Grenadier n'a plus de bonus contre l'infanterie (+50 % prévu), mais 18 de dégâts au lieu de 14 : avec ce bonus, le banc le comptait comme la cible du Tireur d'élite (bonus réciproques) et exigeait qu'il le batte, alors que la conception le fait battre par lui. Sa force contre l'infanterie passe par la zone.
- Le Brise-glace a 380 PV (400 prévus) et l'effet d'âge 3 du génie est -15 % (-20 % prévus) : les deux se cumulaient (revue, constat 2).
- La Route maritime du Nord coûte 400 Crédits et 60 s (200 et 40 prévus) : à 200, le malus de rente disparaissait dès les premières minutes (revue, constat 3).
- La signature ne « déclassifie » pas le nom : le gag d'interface (« Nom : classifié ») n'est pas réalisé, le vrai nom s'affiche dès le départ.
- La condition d'accélération du génie est le Centre spatial (condition commune existante) au lieu d'un Complexe industriel (condition nouvelle).
- Le nom parodique est « Sergueï Karolov » (et non « Karolev », à une seule lettre du vrai nom ; le test en demande deux ou trois).
- Le Lanceur à fragmentation devait s'ajouter au Lanceur relativiste ; le cadre refuse un ajout dans la galaxie (les bots y forment une flotte fixe). Il remplace donc le Brise-coque, dont il garde le rôle (il casse les grosses coques, la Sentinelle le bat) et l'armure Torpille, et la Russie garde le Lanceur relativiste pour finir une partie.

## Profil d'IA

`NationAi(Rush: 60, Harass: 52, Timing: 148, Boom: 140, UniqueSharePercent: 40)` (poids 15, 13, 37, 35 multipliés par 4) : une armée lente se fait mal dans la ruée et le raid ; le Complexe industriel précoce et les Grenadiers servent une grosse frappe ou une défense solide pendant le développement.
40 % de l'infanterie en Grenadiers.
Les comportements propres de la conception (Grenadiers dans les Tourelles, moins de Grenadiers contre les drones, Lanceur à fragmentation formé à vue de Vaisseaux-monde) demandent des règles d'IA que le cadre n'a pas : non réalisés.
La Route maritime du Nord est choisie par l'évaluation commune des technologies, que l'étiquette prédatrice réserve en pratique aux profils prédateurs.

## Modèles et voix

- Les quatre unités se dessinent avec le modèle de leur famille, plus grand et au bouton doré (repli du cadre) ; modèles propres à faire selon les silhouettes de la conception (parka à grande capuche et lance-grenades à barillet ; croix de modules ; étrave de brise-glace et bras-griffes ; barillet hexagonal).
- Voix : les voix françaises (repli du cadre), aucune génération ElevenLabs.
- Ton de l'annonceur : radio d'État solennelle et satisfaite d'elle-même. Exemples : « Le Constructeur en chef a rejoint le programme. Son nom est classé. Son mérite aussi. » ; « Le calendrier est tenu. Toute information contraire sera traitée comme une rumeur. » ; Grenadier : « Ils marchent serrés ? Tant mieux. »

## Équilibre

Banc à coût égal du Grenadier (`--nation-bench russia`, valeur adverse battue par unité de valeur) : contre le Fantassin 1,34 (famille, borne 0,67 à 1,5) ; le Blindé le bat de 2,85, le Tireur d'élite de 2,03 ; le drone 14,0 (il ne peut pas le viser) ; l'Artillerie 1,34.
`tools/check-nation.sh russia` (12/12/2026, 20 parties par paire et par niveau) : `NATION-CHECK russia : OK`, 81 parties gagnées sur 160 (51 %).
Par niveau : Très facile 28 sur 40 (70 %, 2,5 écarts types), Facile 18 sur 40, Normale 16 sur 40, Difficile 19 sur 40.
À surveiller : le Très facile, où la Russie bat la Chine 16 fois sur 20 ; si une nouvelle mesure la met au-dessus de 60 % au total, baisser `MaterialsGather` à +5 % d'abord.
La part de parties où les bots prennent la Route maritime du Nord n'est pas mesurée.


### Départ à un âge avancé (12/12/2026)

Mesure : `--nation-table --start-age N --games 8 --seed 1`, quatre niveaux, 288 parties par nation et par âge (écart type ~3 points).
Avant sur `main` d41825a (âge 1 : la mesure finale de `rapport-equilibrage-nations.md`), après sur `main` bd539d4 (murs et portes) avec le levier ; le détail est dans `rapport-depart-age.md` du dossier de session.

Levier : âge 3, Segments d'essaim -10 % en plus du Brise-glace (son seul bonus d'âge 3 était une unité de guerre).

| Départ | Avant | Après |
| --- | --- | --- |
| Âge 2 | 47 % | 49 % |
| Âge 3 | 34 % | 48 % |
| Âge 1 (graines 1 et 2) | 53 % | 54,0 % |

L'âge 3 est rentré dans la bande.

### Équilibrage de l'âge 1 (13/12/2026)

Levier : Centrales thermiques +15 → +10 % de MW (`FossilOutput`).
Diagnostic : le même que celui du Nigeria, vu de l'autre côté ; en Très facile et Facile, la course au Projet planétaire se gagne à qui atteint le premier 400 MW, et la Russie y était à 60 %.

| Niveau | Avant | Après |
| --- | --- | --- |
| Très facile | 60,0 % | 53,1 % |
| Facile | 59,6 % | 57,9 % (3,0 σ) |
| Normale | 52,2 % | 53,1 % |
| Difficile | 46,1 % | 49,4 % |
| Tous niveaux | 54,5 % (784 / 1 439, 3,4 σ) | 53,4 % (768 / 1 439, 2,6 σ) |
| Âge 2, Normale | 41 % | 37 % |
| Âge 3, Normale | 47 % | 46 % |

Le levier seul n'a pas d'effet mesurable : à l'itération 4, qui change aussi la Marine américaine, la Russie perd 1,3 point au total contre l'itération 3 (moins d'un écart type de différence) et 4,4 points en Très facile ; à l'itération 1, encore à +15 %, elle était déjà à 53,4 % au total.
Sa baisse depuis la mesure de départ vient donc surtout du Nigeria renforcé ; le levier garde la Russie au niveau du Nigeria sur le même bonus thermique plutôt qu'au-dessus.
Aux départs des âges 2 et 3, le bonus thermique ne change aucune partie : les paires de la Russie contre les six nations non touchées sont identiques à la partie près.
La baisse de 41 à 37 % à l'âge 2 vient de ses parties contre les États-Unis (8 puis 3 victoires sur 20) et la Chine (6 puis 4 sur 20), donc des leviers américain et chinois.
Mesure : `--nation-table veryeasy,easy,normal,hard --games 20` à `--seed 1` et `--seed 2`, 1 440 parties par nation (écart type 1,3 point au total, 2,6 par niveau) ; âges 2 et 3 : `--nation-table normal --start-age N --games 20 --seed 1`, 180 parties par nation (écart type 3,7 points). Avant : pointe 77838bb de la branche ; après : les quatre leviers du 13/12 (Nigeria, Chine, Russie, États-Unis) ensemble. Détail et diagnostic : `rapport-equilibrage-age1.md` du dossier de session `_sessions/2026-12-12-equilibrage-age1/` du worktree.

### Équilibrage des âges 2 à 4 (14/12/2026)

Levier retenu : signature (3 lancements) Centres de données +15 % de Calcul (« calculateurs balistiques »).
Diagnostic : à l'âge 2, la Russie perdait la course au Pétale faute de Calcul en Très facile et Facile (24 et 30 %).
+20 % la portait à 58 % au total (trop), +10 % à 39 %.

| Départ | Avant | Après | Après par niveau (TF / F / N / D) |
| --- | --- | --- | --- |
| Âge 2 | 34,9 % | 48,9 % | 58 / 49 / 48 / 40 |
| Âge 3 | 49,6 % | 51,4 % | 45 / 50 / 52 / 58 |
| Âge 4 | 40,6 % | 41,1 % | 44 / 51 / 40 / 30 |
| Âge 1 (`--games 20`) | 53,4 % | 53,7 % | 53 / 58 / 54 / 50 |

Mesure : `--nation-table veryeasy,easy,normal,hard --start-age N --games 8` à `--seed 1` et `--seed 2`, 576 parties par nation et par âge (écart type ~2 points au total, ~4 par niveau).
Avant : `main` 5fa1e41 ; après : les leviers du 14/12 sur les sept nations ensemble.
Âge 1 : avant, l'après de l'équilibrage de l'âge 1 ; après, mesuré sans les deux derniers leviers (Russie +15 au lieu de +10, Brésil), qui ne jouent pas avant la toute fin de l'âge 1.
Détail : `rapport-equilibrage-ages-2-4.md` du dossier de session `_sessions/2026-12-13-equilibrage-ages-2-4/` du worktree.

## Risques

- Grenadiers en défense contre une nation d'infanterie : surveiller les paires dans `--nation-table` ; contres communs Artillerie, Drones, Blindés.
- Complexe industriel trop tôt : si la Russie dépasse 60 %, baisser `MaterialsGather` à +5 % d'abord.
- Climat qui part plus vite avec la Russie : mesurer le palier +2,0 °C avec et sans elle (`--disasters`) ; si la date avance de plus de 3 minutes, `FossilOutput` à +10 %.
- Génie trop faible (recherche -5 % toute la partie) : si la Russie passe sous 40 %, retirer le défaut avant de toucher aux unités.
