# Feuille de route de Kardashev

Ce fichier dit où va le jeu, dans quel ordre, et où on en est.
Il est tenu à jour par l'intégrateur à chaque fusion dans `main` et à chaque décision d'Hugo.
Un lot confié à un agent correspond toujours à une ligne de ce fichier ; un retour de partie d'Hugo y entre comme une ligne nouvelle ou une priorité changée.

Références : `docs/design/GDD.md` (le jeu visé), `docs/design/plan-technique-age4.md` (les lots de l'âge 4), la liste des manques du genre (`_sessions/2026-12-07-rts-futuriste-mvp/manques-genre.md`, numéros M1 à M25 ci-dessous).

Légende : **fait** (dans `main`, vérifié), **en cours** (un agent y travaille), **à faire**, **attend Hugo** (une décision bloque).

## Le cap

1. **J1. Jouable entre amis** : les âges 1 à 3 complets, une partie en ligne en un clic, un téléchargement et des mises à jour automatiques.
2. **J2. L'âge 1 au niveau du genre** : on peut se défendre, les IA sont loyales et variées, l'économie se lit, chaque partie est différente.
3. **J3. L'âge 4 jouable** : la galaxie ouverte dans le menu, jouée par les IA, avec ses victoires.
4. **J4. Prêt pour d'autres joueurs** : tutoriel, finitions, Windows éprouvé, contenu de fin de partie.

On ne commence pas un jalon tant que le précédent a un trou critique : J2 passe avant J3, parce que c'est l'âge 1 qu'Hugo et ses amis jouent.

## J1. Jouable entre amis - presque fini

| Sujet | État | Note |
| --- | --- | --- |
| Âges 1 à 3 jouables, cartes précédentes toujours jouables | fait | |
| Serveur en ligne, liste des parties, reconnexion (M17) | fait | `kardashev.neverblunder.com`, décisions 89 et 94 |
| Site vitrine et téléchargement | fait (2e passe en ligne le 11/12) | décisions 96, 97, 99 ; reste : image du dock, recadrages, « Comment ça marche » |
| Mises à jour automatiques signées, numéro de version | fait | clé privée hors dépôt, secret `RELEASE_SIGNING_KEY` |
| Fabrication des versions par GitHub | à fiabiliser | les machines Mac de GitHub ont manqué deux fois ; publication à la main en attendant |
| Partie Mac contre Windows | à éprouver | jamais jouée ; le rapport de désynchronisation dira tout |
| Reprise rapide des longues parties | fait | instantanés : 90 min à 8 joueurs en 0,9 s ; 3 questions d'Hugo |

## J2. L'âge 1 au niveau du genre - priorité actuelle

| Sujet | État | Note |
| --- | --- | --- |
| Postures, marche en groupe, artillerie à obus (M1, M5, M6) | fait | 6 questions d'Hugo dans `rapport-combat.md` |
| Portée et fiche d'unité visibles (M7) | fait | |
| Tourelle de défense (M2) | fait | retour d'Hugo du 11/12 : « ils rentrent comme dans du beurre » |
| Garnison et alerte générale (M3) | fait | F7 et F8 ; 5 questions d'Hugo |
| Murs et portes (M2) | fait | porte automatique pour soi et ses alliés, tracé par glisser, brèche par les vagues, IA à partir de Normal ; 3 questions dans rapport-murs |
| IA sans triche d'information (M10) | fait sur Terre | orbite, système et galaxie encore vus en entier |
| IA à stratégies tirées au sort, attaques d'essai (M15) | fait | 4 questions d'Hugo |
| Cinq niveaux : Très facile à Extrême (M15) | fait | Extrême : +30 % de récolte |
| Voir pourquoi la recherche ou la production ralentit | fait | 3 questions d'Hugo |
| Menu principal moderne | fait | 3 questions d'Hugo |
| Catastrophes climatiques par biome | fait | 4 questions d'Hugo |
| Cartes variées : nouvelle graine par partie, coin de départ et kit tirés au sort | fait | retour d'Hugo du 11/12 : « comme si les graines ne servaient à rien » |
| Niveau Facile calmé, alerte de surplus | fait | Facile ne bat presque plus Normal : adoucir Normal ? | partie d'Hugo du 11/12 : armée 3 à 4 fois plus petite, 6 000 de nourriture inutilisée |
| Améliorations d'armée par paliers (M8) | fait | infanterie et véhicules, 3 paliers d'attaque et d'armure ; 5 questions d'Hugo |
| Voix des unités : une voix fixe par unité, beaucoup moins de répliques | fait | réglage Toutes, Réduites, Aucune ; 4 questions d'Hugo | retour d'Hugo du 11/12 : la même réplique revient avec une autre voix, et c'est saoulant à la longue |
| Biais du joueur 0 entre IA de même niveau | fait : pas de biais de siège | c'était le pays : les États-Unis gagnent 74 % des miroirs contre la Chine |
| Équilibrage des nations | fait | voir la ligne M11 |
| Marché, échange et don (M9) | fait | au Centre de gouvernement ; 4 questions d'Hugo | Hugo a fini une partie avec 13 709 Crédits inutilisés |
| Voir son économie : répartition des ouvriers, file globale (M12) | fait (répartition) | file globale à faire | |
| Annuler un chantier, production en boucle (M14) | fait | remboursement au prorata du travail restant, boucle sur X ; questions à Hugo dans rapport-m14 |
| Réparer les véhicules (M13) | fait | les ouvriers réparent les machines terrestres (clic droit ou V), les IA aussi ; vaisseaux non ; 3 questions dans rapport-m13 |
| Raisons de sortir de sa base : objectifs neutres (M18) | fait | gisement de lithium, antenne relais, dépôt abandonné entre chaque paire de sièges ; 3 questions dans rapport-m18 |
| Écran de choix de nation (décision 108) | fait | fiches des 10 pays : avantages, inconvénients, conseils, unités propres ; images gpt-image-2.5 ; 4 questions dans rapport-choix-nation |
| Catastrophes : le pollueur paie (décision 118) | fait | plus gros émetteur 100 % des dégâts, émetteur nul 50 %, linéaire entre ; bots inchangés ; 2 questions dans rapport-pollueur-payeur |
| Âge de départ et équilibrage des âges 2-4 (décision 113) | fait | réglage « Âge de départ » (1 à 3, 4 en ligne de commande), départs développés par nation, tableaux par âge ; écarts restants : âge 2 Inde 72 % / Nigeria 32 %, âge 3 Nigeria 61 % / Arabie 39 %, âge 4 à refaire après 7b ; 3 questions dans rapport-depart-age |
| Course à l'IA, phase 1 (décision 115) | fait | Centre de données dès l'âge 1, programme d'IA à 4 niveaux, curseur Capacité/Alignement, IA alignée ou débridée, Essaim autonome et Robot de combat, brouillage antiaérien, IA des bots ; phase 2 faite (dérive d'une IA débridée mal alignée en faction rebelle, protocole 16) ; questions dans rapport-ia-phase1 et rapport-ia-phase2 |
| Nations qui se jouent différemment (M11) | fait : 10 nations (États-Unis, Chine, Nigeria, Russie, France, Inde, Japon, Brésil, Corée du Sud, Arabie saoudite), règles génériques, équilibrage d'ensemble (13/12 : chaque nation entre 45 et 55 % au total à l'âge 1, garde 35-65 % dans les tests) ; reste 11 écarts par niveau au-delà de 3 σ (France Très facile 37 % et Normal 65 %, Japon Normal 37 %, Brésil Normal 67 %, Arabie Très facile et Facile 61-64 %, Chine Difficile 60 %) ; 15/12 : âges 2, 3 et 4 rééquilibrés, chaque nation entre 40 et 60 % au total (Chine 54,5 % à l'âge 4), écarts par niveau encore larges (Chine 27-29 % en Très facile et Facile à l'âge 2) | 8 à 10 civilisations, unités uniques par bâtiment et par âge, IA par civilisation ; puis un agent Opus par civilisation |
| Nourriture utile et Normal plus doux (décision 123) | fait | équipage des véhicules payé en Nourriture (un tiers de leurs Matériaux, même total), fermiers des bots réglés sur la part de Nourriture de leur armée ; Normal : armée en rampe (5 pop par minute dès la 4e minute tant qu'il n'est pas menacé), pas d'attaque avant la 7e minute ; questions dans rapport-economie-nourriture | partie d'Hugo du 14/12 : 3 405 de nourriture inutilisée contre 682 de matériaux, 8 unités de l'IA Normale contre 1 à 5:00 |
| Multijoueur : discussion, vitesse (M4) | à vérifier | pause et signaux aux alliés faits |

## J3. L'âge 4 jouable

| Lot | Sujet | État |
| --- | --- | --- |
| 1 à 5b, 7a, 8 | plateau, trou de ver, arrivée, Grand Faisceau, sauvegardes | fait |
| 6a | économie de la galaxie | fait, 4 questions d'Hugo |
| 6c | victoires Type III et Transcendance | fait, 5 questions d'Hugo |
| Trou de ver, sortie près d'un allié | | fait (décision 92) |
| 6b | guerre dans la galaxie | fait, 5 questions d'Hugo |
| 6d | Portails | fait : routage automatique de tous les ordres lointains, transit 5 s, 6 par joueur ; bots au lot 7b ; 3 questions dans rapport-portails |
| 6e | améliorations, Siphon, génies d'âge 4 | fait : améliorations des 7 bâtiments galactiques, Siphon stellaire (commande 30, protocole 15), effets d'âge 4 des dix génies ; bots au lot 7b ; 6 questions dans rapport-lot-6e |
| 7b | les IA jouent la galaxie | fait (étoiles, Portails, flotte, Type III et Transcendance, améliorations et Siphon selon le profil) |
| 9 | modèles 3D de la galaxie | attend Hugo (validation du plateau) |
| 10 | âge 4 ouvert dans le menu, mesures de durée | à faire, dernier |
| 11 | finitions | à faire |

## J4. Prêt pour d'autres joueurs

| Sujet | État |
| --- | --- |
| Tutoriel jouable et défis (M24) | à faire |
| Remappage des touches (M19) | à faire |
| Arbre des technologies consultable (M20) | à faire |
| Score et chronologie en partie (M21) | à faire |
| Analyser ses parties avec Claude : serveur MCP local et skill | fait dans le dépôt | pas encore publié avec les versions : 6 questions d'Hugo |
| Application Mac signée et notarisée | attend Hugo (99 dollars par an) |
| Personnages par nation, deux vagues (USA puis Chine) | attend Hugo (4 questions de la base des personnages) |

## Décisions qui attendent Hugo

Chaque question vit dans le rapport de son lot ; cette liste dit seulement où regarder.

- Combat : 6 questions, `rapport-combat.md`.
- Âge 4 lot 6a : 4 questions, `rapport-age4-lot6a.md`.
- Âge 4 lot 6c : 5 questions, `rapport-age4-lot6c.md`.
- Personnages : 4 questions, vitesse de marche, éclaireur, limite de triangles, casque d'équipe.
- Menu des cartes : graine avec « Aléatoire », nom du bouton de graine.
- Site : noms parodiques des génies, licence.
- Son : thème musical d'un âge à l'autre, case à cocher des voix par nation.

## Comment on avance

- Chaque lot : un agent dans son worktree, une revue adverse, un `tools/verify.sh full`, puis une fusion dans `main` par l'intégrateur.
- Une version publiée sort de `main` vérifié ; on ne publie rien pendant une partie d'Hugo.
- Après chaque partie d'Hugo, ses retours entrent ici avant de lancer un nouveau lot.
