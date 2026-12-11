# Russie (`russia`)

Réalisée le 12/12/2026 dans le cadre de `GABARIT.md` ; contenu dans `src/Sim/Content/GameContent.Nation.Russia.cs`.
Conception d'origine : `_sessions/2026-12-07-rts-futuriste-mvp/civilisations/russia.md` ; Hugo a confirmé la Russie le 12/12/2026.
Le ton reste celui de la conception : aucune unité nommée d'après une force réelle, aucun conflit en cours, aucun symbole d'État ; l'humour vise le secret d'État, la communication officielle et l'économie de rente.

## Identité

Rente et rouleau : une énergie fossile abondante, des matériaux en masse, et une armée lente qui tient la ligne puis écrase ce qui s'y entasse.
Forces : Centrales thermiques +15 % de MW et Matériaux +10 %, donc un Complexe industriel plus tôt ; le Grenadier, dont la grenade touche tout un paquet ; des vaisseaux de ligne qui encaissent.
Faiblesses : Centres d'affaires -15 % ; des unités propres plus lentes que leur famille, dont les obus ratent ce qui bouge ; le Grenadier ne vise jamais un drone.
Elle se joue différemment parce que sa voie fossile lui coûte moins cher qu'aux autres, et que ses Grenadiers punissent l'adversaire qui avance en masse.

## Bonus

| Source | Effet |
| --- | --- |
| Nation | Centrales thermiques +15 % de MW, Matériaux récoltés +10 %, Centres d'affaires -15 %. |
| Génie (Sergueï Korolev, le Constructeur en chef) | Centre spatial -20 %, lancements -15 % ; défaut, secret d'État : recherche -5 %. Accueil 250 Crédits ; accéléré par un Centre spatial. |
| Signature (3 lancements) | « Sièges à vendre » : +2,5 Crédits/s. |
| Âge 3 | L'héritier de la fusée : Brise-glace d'astéroïdes -20 %. |
| Technologie propre | Route maritime du Nord (Centre de gouvernement, prédatrice, 200 Crédits, 40 s) : Centres d'affaires +25 %, émissions +15 %, Cohésion -3. |

## Unités propres

| Âge | Bâtiment | Unité | Remplace ou ajoute | Chiffres | Contres |
| --- | --- | --- | --- | --- | --- |
| 1 | Base militaire | Grenadier (`grenadier`) | En plus du Fantassin | 55 Nourriture, 20 Matériaux, 35 Crédits ; 55 PV ; 2,0 cases/s ; dégâts 18 en obus de zone (rayon 0,8, 30 % au bord, obus à 5 cases/s), portée 6, minimum 2, un tir toutes les 2,5 s ; +50 % contre les civils, -60 % contre les véhicules, -25 % contre le siège et les bâtiments ; 20 s | Blindé, Tireur d'élite, Drone (qu'il ne peut viser), Artillerie |
| 2 | Dock orbital | Frégate modulaire (`modular_frigate`) | Remplace la Frégate laser | 85 Matériaux avancés, 180 Masse orbitale ; 420 PV ; 2,4 cases/s ; dégâts 17 ; +50 % contre les Chasseurs ; 34 s | Torpilleur cinétique, Plateforme de défense |
| 3 | Chantier stellaire | Brise-glace d'astéroïdes (`icebreaker_tug`) | Remplace le Remorqueur | 130 Matériaux avancés, 110 Hélium-3, 90 Flux ; 400 PV ; dégâts 44, portée 8 ; +200 % contre les bâtiments, -25 % contre Chasseurs et Drones ; 38 s | Corvette, Lance-faisceau, Nuée de drones |
| 4 | Chantier galactique | Lanceur à fragmentation (`fragmentation_launcher`) | Remplace le Brise-coque | 70 Flux, 40 Matière exotique ; 110 PV ; 3,8 cases/s ; dégâts 30 en obus de zone (rayon 1,5, 30 % au bord, obus à 5 cases/s), portée 7, minimum 2 ; +200 % contre les Vaisseaux, -50 % contre les Chasseurs ; 24 s | Sentinelle, toute flotte qui bouge |

Banc à coût égal (`--nation-bench russia`) du Grenadier : voir la section Équilibre.
Les unités des âges 2 à 4 n'ont pas de banc par nation (section 11 du gabarit) ; leurs chiffres suivent la conception (PV × dégâts à quelques pour cent de leur famille à coût égal).

Écarts à la conception :
- Le Grenadier n'a plus de bonus contre l'infanterie (+50 % prévu), mais 18 de dégâts au lieu de 14 : avec ce bonus, le banc le comptait comme la cible du Tireur d'élite (bonus réciproques) et exigeait qu'il le batte, alors que la conception le fait battre par lui. Sa force contre l'infanterie passe par la zone.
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

À compléter par la mesure `tools/check-nation.sh russia`.

## Risques

- Grenadiers en défense contre une nation d'infanterie : surveiller les paires dans `--nation-table` ; contres communs Artillerie, Drones, Blindés.
- Complexe industriel trop tôt : si la Russie dépasse 60 %, baisser `MaterialsGather` à +5 % d'abord.
- Climat qui part plus vite avec la Russie : mesurer le palier +2,0 °C avec et sans elle (`--disasters`) ; si la date avance de plus de 3 minutes, `FossilOutput` à +10 %.
- Génie trop faible (recherche -5 % toute la partie) : si la Russie passe sous 40 %, retirer le défaut avant de toucher aux unités.
