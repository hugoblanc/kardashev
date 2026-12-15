# Japon (`japan`)

Réalisé le 12/12/2026 dans le cadre de `GABARIT.md` ; contenu dans `src/Sim/Content/GameContent.Nation.Japan.cs`.
Conception d'origine : `_sessions/2026-12-07-rts-futuriste-mvp/civilisations/japan.md`.
Le ton reste celui de la conception : rien d'historique ni de militaire réel, aucun symbole d'État ; l'humour vise l'ego du savant-vedette, la communication de crise des grands groupes et le capitalisme de la catastrophe, jamais les gens.

## Identité

Robotique et précision : une armée qui tire de loin, payée en Matériaux plutôt qu'en Nourriture, et des bâtiments qui encaissent les catastrophes.
Forces : l'Androïde de précision gagne la guerre des tireurs (il survit à un tir de Tireur d'élite et tue le sien d'un coup) ; après l'accueil du génie, l'armée sort 15 % plus vite ; ses bâtiments perdent 20 % de moins dans les catastrophes, et sa signature lui paie chaque catastrophe.
Faiblesses : Fermes -10 % ; l'Androïde est lent, consomme 1 MW et se paie en Matériaux, la ressource rare du milieu de l'âge 1 ; aucune unité propre contre les blindés ; le génie demande deux Complexes industriels et coûte 3 points de Cohésion.
Il se joue différemment parce que son anti-infanterie ne mange pas : un joueur japonais construit moins de fermes et plus de mines, et l'adversaire doit amener des véhicules pour gagner la guerre de position.

## Bonus

| Source | Effet |
| --- | --- |
| Nation | Kaizen : Matériaux récoltés +5 % (+10 % avant l'équilibrage d'ensemble du 12/12). Normes parasismiques : dégâts des catastrophes -20 % (`Stat.DisasterDamage`). Peu de terres arables : Fermes -10 %. |
| Génie (Hiroshi Ishiguro, le Roboticien et son sosie) | Chaînes robotisées : unités de combat formées 15 % plus vite ; usine sans lumière : Complexes industriels -5 MW ; défaut, vallée de l'étrange : Cohésion -3. Accueil 275 Crédits ; accéléré par deux Complexes industriels achevés (`GeniusCondition.Buildings`). |
| Signature (2 lancements) | « Contrats de reconstruction » : +1,5 Crédit/s et 150 Crédits chaque fois qu'une catastrophe frappe la Terre, où qu'elle tombe (`Stat.DisasterIncome`) ; Centres de données +10 % de Calcul (depuis le 14/12). |
| Âge 3 | Fonderies automatisées : Fonderies solaires -20 %. |

## Unités propres

| Âge | Bâtiment | Unité | Remplace ou ajoute | Chiffres | Contres |
| --- | --- | --- | --- | --- | --- |
| 1 | Base militaire | Androïde de précision (`precision_android`) | Remplace le Tireur d'élite | 65 Matériaux, 45 Crédits ; 60 PV ; 1,8 case/s ; dégâts 16, portée 9, un tir toutes les 1,75 s, bonus du Tireur (+200 % contre l'infanterie) ; 24 s ; 1 MW | Blindé, Éclaireur, Drone, Artillerie |
| 2 | Dock orbital | Torpilleur de précision (`precision_torpedo`) | Remplace le Torpilleur cinétique | 35 Calcul, 60 Matériaux avancés, 120 Masse orbitale ; 180 PV ; dégâts 45, portée 9, un tir toutes les 2,75 s ; vision 12 ; 30 s | Chasseur orbital, Plateforme de défense |
| 3 | Chantier stellaire | Nuée d'assemblage (`assembly_swarm`) | Remplace la Nuée de drones | 40 Calcul, 30 Matériaux avancés, 35 Flux ; 100 PV ; dégâts 10 ; régénère 3 PV/s après 8 s sans dégât ; 24 s | Corvette à laser, Lance-faisceau |
| 4 | Chantier galactique | Sentinelle sans équipage (`crewless_sentinel`) | Remplace la Sentinelle | 80 Flux, 12 Matière exotique ; 160 PV ; 6,2 cases/s ; 16 s | Vaisseau-monde, Bastion |

Les unités des âges 2 à 4 n'ont pas de banc par nation (section 11 du gabarit) ; elles sont ajoutées aux tests des triangles de leur carte : le Torpilleur de précision bat la Frégate laser et perd contre le Chasseur (`OrbitFleetTests`), la Nuée d'assemblage bat la Frégate à bouclier de glace de 1,54 fois son prix et la Corvette la bat de 1,88 fois, sur un seul combat, sans compter sa régénération (`SolarFleetTests`) ; la Sentinelle sans équipage bat le Brise-coque de 1,81 à 1,94 fois son prix et le Vaisseau-monde la bat de 1,77 à 2,22 fois (`GalaxyFleetTests`).
Le bot du système fait rentrer la Nuée d'assemblage blessée à la Forge jusqu'à ce qu'elle soit pleine (`RegenerationRetreat`, règle générique).

Écarts à la conception :
- La Sentinelle sans équipage devait s'ajouter à la Sentinelle, à population 0 ; le cadre refuse un ajout dans la galaxie (les bots y forment une flotte fixe). En remplacement, la population 0 aurait sorti toutes les Sentinelles japonaises du plafond, sans mesure de performance ni d'équilibre : elle prend le repli de la conception (population 1, 160 PV comme la Sentinelle), plus rapide (6,2 cases/s) et formée plus vite (16 s), pour 12 de Matière exotique au lieu de 10. La population 0 attend la décision d'Hugo et le jeu des bots dans la galaxie.
- La Nuée d'assemblage garde 10 de dégâts (9 prévus) et coûte 40 de Calcul (45 prévus) : avec les chiffres de la conception, elle sortait des bornes de son triangle sur un combat (1,36 contre la Frégate, borne 1,5 ; la Corvette la battait de 2,13, borne 2).

## Profil d'IA

`NationAi(Rush: 60, Harass: 100, Timing: 140, Boom: 100, UniqueSharePercent: 50)` (poids 15, 25, 35, 25 multipliés par 4) : une armée qui coûte des Matériaux rares tôt se prête mal à la ruée ; la production +15 % du génie et les paliers donnent un pic vers 12 à 15 minutes, le tempo de la Frappe.
Les quatre unités remplacent leur unité commune : la part d'unités propres est sans effet.
Les comportements propres de la conception (Androïdes en posture défensive derrière la ligne, deuxième Complexe avant 9 minutes pour le génie, Torpilleurs derrière un écran de Chasseurs) demandent des règles d'IA que le cadre n'a pas : non réalisés.
La retraite de la Nuée blessée est jouée par la règle générique.

## Modèles et voix

- Les quatre unités se dessinent avec le modèle de leur famille, plus grand et au bouton doré (repli du cadre) ; modèles propres à faire selon les silhouettes de la conception (humanoïde blanc à visière en bandeau et fusil à rail ; aiguille à rail d'accélération ; modules hexagonaux en céramique autour d'un cadre ; delta sans cockpit à un seul œil).
- Voix : les voix françaises (repli du cadre), aucune génération ElevenLabs ; jamais d'accent imité.
- Ton de l'annonceur : communiqué de grand groupe, très poli, très procédurier, qui s'excuse de tout et ne reconnaît rien. Exemples : « Catastrophe prévue dans trente secondes. Le comité de gestion des risques confirme que tout était sous contrôle, et le confirmera encore après. » ; Androïde : « Unité de précision opérationnelle. Batterie à quatre-vingt-dix-huit pour cent. » ; génie : « Le professeur ne pouvant être présent, son double répondra à vos questions. »

## Équilibre

Banc à coût égal de l'Androïde (`--nation-bench japan`, valeur adverse battue par unité de valeur) : contre le Tireur d'élite 1,15 (famille, borne 0,67 à 1,5), contre le Fantassin 1,48 (cible) ; le Blindé le bat de 2,85 (contre) ; Drone 1,08, Artillerie 1,12, Éclaireur 1,40, Batterie 1,14 le battent aussi.
`tools/check-nation.sh japan` (12/12/2026, 20 parties par paire et par niveau) : `NATION-CHECK japan : OK`, 216 parties gagnées sur 398 décidées (54 %, 1,7 écart type), 2 nulles.
Par niveau : Très facile 60 sur 100 (60 %, 2,0 écarts types), Facile 49 sur 100, Normale 52 sur 99, Difficile 55 sur 99.
Paires les plus nettes : contre la Chine 9 sur 20 en Facile mais 4 sur 19 en Normale ; contre le Nigeria 15 sur 20 en Très facile.
À surveiller : le Très facile (`MaterialsGather` est passé à +5 % le 12/12, paragraphe suivant, sans y changer le taux).

Équilibrage d'ensemble à dix nations (12/12/2026) : Matériaux récoltés +5 % au lieu de +10 %.
Avant : 58 % au total (833 sur 1 436) ; Très facile 67 %, Facile 60 %, Normale 45 %, Difficile 60 %.
Après : 54 % au total (775 sur 1 435) ; Très facile 67 %, Facile 56 %, Normale 44 %, Difficile 48 %.
Le total baisse de 4 points (2,2 écarts types de différence), mais le Très facile ne bouge pas : le levier ramène le total dans la cible, pas le Très facile, qui reste au-dessus de 65 % (question ouverte pour Hugo).
Mesure : `--nation-table --games 20` à `--seed 1` et `--seed 2`, chaque paire sur ses propres graines, 1 440 parties par nation (écart type 1,3 point au total, 2,6 par niveau) ; rapport `rapport-equilibrage-nations.md` du dossier de session.
Les 79 à 82 % de l'ancienne série fixe venaient surtout du bruit d'une série de 28 parties par nation, sur une vraie force en Très facile.

### Équilibrage des âges 2 à 4 (14/12/2026)

Levier retenu : signature (2 lancements) Centres de données +10 % de Calcul.
Diagnostic : à l'âge 2, le Japon manquait de Calcul (43 %) ; +15 % le portait à 58 % au diagnostic.

| Départ | Avant | Après | Après par niveau (TF / F / N / D) |
| --- | --- | --- | --- |
| Âge 2 | 43,2 % | 54,7 % | 65 / 65 / 39 / 51 |
| Âge 3 | 45,6 % | 47,1 % | 54 / 54 / 36 / 44 |
| Âge 4 | 56,2 % | 56,2 % | 57 / 54 / 51 / 63 |
| Âge 1 (`--games 20`) | 49,3 % | 49,3 % | 55 / 51 / 37 / 54 |

Mesure : `--nation-table veryeasy,easy,normal,hard --start-age N --games 8` à `--seed 1` et `--seed 2`, 576 parties par nation et par âge (écart type ~2 points au total, ~4 par niveau).
Avant : `main` 5fa1e41 ; après : les leviers du 14/12 sur les sept nations ensemble.
Âge 1 : avant, l'après de l'équilibrage de l'âge 1 ; après, mesuré sans les deux derniers leviers (Russie +15 au lieu de +10, Brésil), qui ne jouent pas avant la toute fin de l'âge 1.
Détail : `rapport-equilibrage-ages-2-4.md` du dossier de session `_sessions/2026-12-13-equilibrage-ages-2-4/` du worktree.

## Risques

- L'Androïde casse la guerre des tireurs : c'est voulu dans sa niche ; contres communs Blindé, Éclaireur, Drone, Artillerie.
- Économie sans Nourriture : Fermes -10 % et le Fantassin commun reste en Nourriture ; vingt Androïdes consomment 20 MW.
- La signature paie le réchauffement : effet plafonné, et le Climat partagé punit aussi ses Fermes.
- Nuée qui se répare : si les parties du système s'allongent, passer à 2 PV/s.
- Sentinelles hors population (conception) : non réalisé ; à mesurer avec `--perf-pop` et `--bench-galaxy` si Hugo la veut.
- Ton de la signature : payer le Japon à chaque catastrophe est une satire du capitalisme de la catastrophe ; question ouverte pour Hugo (repli prêt : +2 Crédits/s à plat).
- Partie sans catastrophes : le deuxième bonus et la moitié de la signature ne valent rien ; repli, Bâtiments +5 % de PV si ce réglage devient courant.
