# Rapport : noms parodiques des génies et des entreprises

Rapport de l'agent noms parodiques, 7 décembre 2026 (nuit).
Revue adverse : `_sessions/2026-12-07-rts-futuriste-mvp/revue-noms-parodiques.md`, constats traités en section 7.
Il applique la décision d'Hugo du 2026-12-07 et donne la table vrai nom vers nom parodique, prête à servir pour les génies et le Codex.

## 1. La règle

Décision d'Hugo (2026-12-07) : un génie inspiré d'une personne réelle porte son vrai nom légèrement déformé, « en modifiant deux trois lettres... qui masque, mais en même temps qui est compréhensible pour tout le monde », par exemple « Etton Musk » pour Elon Musk.
Les entreprises citées dans les scandales réels (Codex, événements de critique sociale) sont parodiées de la même façon, par exemple « Votalwagen ».

Critères appliqués à chaque nom :

- Deux ou trois lettres changées (distance d'édition de 2 ou 3 entre le vrai nom et la parodie, en minuscules), mesurée par un script et, pour les noms présents dans le jeu, par un test.
- Prononciation proche, de préférence identique à l'oreille d'un francophone (« Servié », « Monsanteau », « Deutsche Banque »).
- Jamais insultant : j'ai écarté les déformations du type « Fessebook », « Monsatan » ou « Suckerberg », qui basculent de la satire à l'insulte.
- Pas le vrai nom d'une autre personne réelle : « Etton Musk » et « Wang Chouanfou », les deux noms aujourd'hui dans le jeu, ne renvoient à personne d'autre (recherche web du 7 décembre 2026, seuls résultats : Elon Musk et Wang Chuanfu eux-mêmes).
  Les autres noms de la table n'ont pas été vérifiés un par un : à faire au moment où chacun entre dans le jeu.
- Quand le génie s'inspire d'un rôle sans figure unique reconnaissable (ingénieur des barrages, solaire hors réseau, fintech) ou d'un collectif, le nom inventé reste : il n'y a personne à reconnaître.

Ce qui garde son vrai nom : les lieux et les catastrophes (Rana Plaza, Grenfell, Tianjin, Brumadinho, Fukushima, delta du Niger), les institutions publiques, les tribunaux et autorités qui jugent ou sanctionnent (ministère de la Justice américain, FTC, SEC, CNIL, Cour de justice de l'UE), et la presse ou les ONG qui ont révélé les faits (ICIJ, Milieudefensie).
Ce sont des sources ou des victimes, pas des entreprises mises en cause ; c'est mon interprétation de la règle, à confirmer par Hugo (section 6).

## 2. Ce qui a changé dans le jeu

Le jeu n'a aujourd'hui que deux génies, tous deux dans `src/Sim/Content/RealWorldNames.cs` (le fichier unique des noms réels, lu par `GameContent.Age1Systems.cs`) :

| Avant | Après | Vrai nom | Lettres changées |
| --- | --- | --- | --- |
| Elian Rusk | **Etton Musk** | Elon Musk | 2 (exemple d'Hugo) |
| Wang Voltai | **Wang Chouanfou** | Wang Chuanfu (fondateur de BYD) | 2 (transcription à la française) |

- Titres, lignes d'inspiration et « Constellation Halo » inchangés : ils ne nomment ni personne ni entreprise.
- Le Codex et les événements de critique sociale ne sont pas implémentés (aucun `EventDef`, aucun Codex dans `src` ni `game`) : je ne les ai pas créés, la table des entreprises de la section 4 est prête pour eux.
- Aucun texte du client (`game/scripts`) ne contenait de vrai nom ; aucune entreprise réelle n'apparaît dans un texte du jeu.

Nouveau garde-fou `src/Sim.Tests/RealWorldNamesTests.cs` :

- `Parodies_change_two_or_three_letters_of_the_real_name` vérifie que chaque nom parodique du jeu est à 2 ou 3 lettres de son vrai nom.
- `No_real_name_appears_in_player_facing_text` lit, hors lignes de commentaire, tous les fichiers `.cs` de `src/Sim` et `game/scripts` et les scènes, ressources et réglages de Godot (`.tscn`, `.tres`, `project.godot`, `export_presets.cfg`), et échoue si l'un contient un des vrais noms de ce rapport (personnes, entreprises des 30 cas, marques SpaceX, Starlink, Tesla, BYD).
  Il lit le fichier entier, pas seulement les chaînes sur une ligne, pour voir aussi les chaînes sur plusieurs lignes.
  Vérifié dans les deux sens : remettre « Elon Musk » dans `RealWorldNames.cs`, ou écrire « Lafarge » sur la deuxième ligne d'une chaîne dans un `.tres`, fait échouer le test.
  Limite connue : la recherche respecte la casse, et un mot courant de la liste (« Shell », « Apple ») pourra un jour donner une fausse alerte, à traiter alors par une exception explicite.
- Les vrais noms ne vivent que dans ce test et dans les documents de `docs/design`, jamais dans un texte affiché.

Le nom d'un génie fait partie du contenu (`GameContent`), donc de l'empreinte `ContentFingerprint` : l'empreinte change, comme pour toute modification du contenu, et deux clients de la même version restent identiques.
Aucune règle de simulation n'est touchée.

## 3. Génies : vrai nom vers nom parodique

### 3.1 Génies de l'âge 1 (`design-age1-contemporain.md`, mis à jour)

| Pays | Vrai nom | Ancien nom en jeu | Nouveau nom | Lettres |
| --- | --- | --- | --- | --- |
| USA | Elon Musk | Elian Rusk | **Etton Musk** | 2 |
| Chine | Wang Chuanfu | Wang Voltai | **Wang Chouanfou** | 2 |
| France | Bernard Bigot (ITER, décédé en 2022) | Bernadette Tokamak | **Bernhard Bigaut** | 3 |
| Inde | Vandana Shiva | Vandana Seva | **Vandana Seva** (gardé, respecte la règle) | 2 |
| Brésil | Marina Silva | Marina Selva | **Marina Selvah** (une lettre de plus pour atteindre deux, « Marinha » voulant dire « marine » en portugais) | 2 |
| Royaume-Uni | Demis Hassabis | Demetrios Habib | **Demys Hassabiz** | 2 |
| Kenya | Wangari Maathai (décédée en 2011) | Wanjiru Mathenge | **Wangarie Maathay** | 2 |
| Japon | Shinya Yamanaka | Shin Yamato | **Shinia Yamanaga** | 2 |

« Wanjiru Mathenge » et « Shin Yamato » étaient des noms inventés plausibles qui pouvaient être ceux d'autres personnes réelles : la règle les remplace.

### 3.2 Génies par nation (`design-critique-sociale.md` section 4.2 et `design-nations-genies-ethique.md`, mis à jour)

| Nation | Rôle | Figure retenue | Ancien nom (archétype) | Nouveau nom | Lettres |
| --- | --- | --- | --- | --- | --- |
| États-Unis | Magnat des fusées | Elon Musk | Rex Orbitan | **Etton Musk** | 2 |
| États-Unis | Chercheuse en vaccins ARN | Katalin Karikó | Dr Joy Kessel | **Katalyn Karikko** | 3 |
| États-Unis | Prophète du réseau social | Mark Zuckerberg | Chad Rivière | **Marc Zuckerburg** | 2 |
| Chine | Roi des batteries | Wang Chuanfu | Lin Anwei | **Wang Chouanfou** | 2 |
| Chine | Ingénieur des grands barrages | pas de figure unique connue | Gao Dabei | Gao Dabei (gardé) | - |
| Chine | Architecte des trains rapides | pas de figure unique connue | Su Tiegui | Su Tiegui (gardé) | - |
| France | Physicien des réacteurs | Bernard Bigot | Hélène Plasma | **Bernhard Bigaut** | 3 |
| France | Économiste redistributeur | Thomas Piketty | Maxence Rente | **Tomas Picketty** | 2 |
| France | Chef étoilé ambassadeur | Paul Bocuse (décédé en 2018) | Auguste Marmite | **Paul Beaucuse** | 3 |
| Inde | Mathématicien prodige | Srinivasa Ramanujan (décédé en 1920) | Ananya Rao | **Srinivassa Ramanoujan** | 2 |
| Inde | Architecte de l'identité numérique | Nandan Nilekani | Vikram Setu | **Nandan Nilekhany** | 2 |
| Inde | Ingénieure spatiale low-cost | Ritu Karidhal | Kiran Jugaad | **Ritou Karidal** | 2 |
| Brésil | Écologue des forêts | Marina Silva | Iara Mata | **Marina Selvah** | 2 |
| Brésil | Ingénieur des biocarburants | pas de figure unique connue | Bento Etanol | Bento Etanol (gardé) | - |
| Brésil | Star du football diplomate | Pelé (décédé en 2022) | Tico Bicicleta | **Pélè** | 2 |
| Nigeria | Entrepreneuse de la fintech | pas de figure unique connue | Adaeze Okoro | Adaeze Okoro (gardé) | - |
| Nigeria | Cinéaste de Nollywood | Kunle Afolayan | Tunde Lagos | **Kunlé Affolayan** | 2 |
| Nigeria | Ingénieur solaire hors réseau | pas de figure unique connue | Emeka Sol | Emeka Sol (gardé) | - |
| Universel | Lanceuse d'alerte | collectif (cas 4, 8 et 20) | Cassandre Fuite | Cassandre Fuite (gardé) | - |

Travers satiriques revus parce qu'ils deviennent attachés à une vraie personne :

- Pélè (pas « Pellè », vrai nom du footballeur italien Graziano Pellè) : l'ancien travers « Droits à l'image offshore » lui prêtait une évasion fiscale ; remplacé dans le document par « Transfert record » (coût d'accueil doublé).
- Nandan Nilekhany : les fuites de données sont désormais celles de l'agence d'identité, « jamais de son fait ».
- Marc Zuckerburg : ses scandales sont désormais ceux de son entreprise, Facebouc (cas 7, règlement avec la FTC), jamais les siens.
- Paul Beaucuse : l'action « Dîner d'influence », qui suggérait du trafic d'influence, est retirée.
- Bernhard Bigaut : « Le chantier qui dérape » devient « Mégaprojet international », qui vise le projet et non l'homme nommé pour le redresser.
- Etton Musk : le « Message de minuit » vise un comportement public connu (ses messages en ligne), c'est de la satire ; à garder sobre.

### 3.3 Génies de l'âge 2 (`design-age2-planetaire.md`, mis à jour)

| Vrai nom | Ancien nom | Nouveau nom | Lettres |
| --- | --- | --- | --- |
| Gerard K. O'Neill (décédé en 1992) | Gerry Orbitz | **Gérard O'Neal** | 3 (sans l'initiale K.) |
| Pan Jianwei | Pan Mozi | **Pan Jianwaï** | 2 |
| M. S. Swaminathan (décédé en 2023) | Anvi Krishi | **M. S. Souaminatan** | 3 |
| Chico Mendes (décédé en 1988) | Chico Floresta | **Tchico Mendez** | 2 |

O'Neal et Tchico Mendez ont plusieurs inspirateurs dans le document, mais une personne domine : elle donne le nom.
Gardent leur nom inventé, parce qu'ils s'inspirent de plusieurs personnes sans figure dominante ou d'une entreprise : Wang Xinghuo (équipes du tokamak EAST et Qian Xuesen), Inès Cadarache (ITER et Marie Curie), Hiro Tetsuzan (projet de la société Obayashi), Ada Turingham (Turing et Lovelace), Mama Wanjiru Miti (héritière de Wangarie Maathay, qui est déjà le génie kényan de l'âge 1).
Si Hugo préfère un seul inspirateur pour chacun : Qian Xuesen donnerait « Tsian Xuesen », Marie Curie « Marye Curye ».
Les génies des âges 3 et 4 sont anonymes (« L'Architecte de l'essaim ») et ne nomment personne en jeu : rien à changer.

## 4. Entreprises des 30 cas : table pour le Codex

Numéros des cas de `design-critique-sociale.md` section 2.
Les noms parodiés serviront dans les fiches Codex et les textes d'événements ; aujourd'hui aucun n'est dans le jeu.

| Cas | Vrai nom | Nom parodique | Lettres |
| --- | --- | --- | --- |
| 1 | Volkswagen | **Votalwagen** (exemple d'Hugo) | 3 |
| 2 | BP | **BéPé** | 2 |
| 2 | Deepwater Horizon (plateforme) | **Deapwater Horyzon** | 2 |
| 3 | Purdue Pharma | **Purdou Pharma** | 2 |
| 3 | OxyContin (produit) | **OxiContine** | 2 |
| 5 | Boeing | **Boïng** | 2 |
| 6 | ExxonMobil | **ExonMobile** | 2 |
| 7 | Facebook | **Facebouc** | 2 |
| 7 | Cambridge Analytica | **Cambridge Analityka** | 3 |
| 8 | Mossack Fonseca | **Mossak Fonsecca** | 2 |
| 9 et 15 | Apple | **Appel** | 2 |
| 11 | Sanlu | **Sannlou** | 2 |
| 12 | Ruihai | **Rouhai** | 2 |
| 13 | Changchun Changsheng | **Changchun Tchangshen** | 2 |
| 14 | Evergrande | **Evergrend** | 2 |
| 14 | Hengda | **Henngta** | 2 |
| 15 | Foxconn | **Foxkon** | 2 |
| 16 | Servier | **Servié** | 2 |
| 16 | Mediator (produit) | **Médyator** | 2 |
| 17 | Lafarge | **Laffarje** | 2 |
| 19 | Monsanto | **Monsanteau** | 3 |
| 19 | Bayer | **Baïeur** | 2 |
| 20 | Post Office | **Post Offisse** | 2 |
| 20 | Fujitsu (éditeur d'Horizon) | **Foujitzu** | 2 |
| 22 | Odebrecht | **Odebrekt** | 2 |
| 22 | Braskem | **Brasquem** | 2 |
| 23 | Vale | **Vallé** | 2 |
| 23 | TÜV SÜD (certificateur, allégation) | **TÜF SUT** | 3 |
| 24 | Satyam | **Sattiam** | 2 |
| 26 | Shell | **Schelle** | 2 |
| 27 | Sani Abacha (décédé, nom officiel des fonds) | **Sanni Abatcha** (pas « Sany », groupe industriel chinois) | 2 |
| 28 | TEPCO | **TÉPKO** | 2 |
| 29 | Deutsche Bank | **Deutsche Banque** | 3 |
| 29 | DWS | **DVZ** | 2 |
| 30 | NSO Group | **NZO Groupe** | 2 |
| 30 | Pegasus (produit) | **Pégazus** | 2 |
| 30 | WhatsApp (victime) | **WatsAppe** | 2 |

Cas sans entreprise à parodier : 4 (NSA, agence publique), 10 (Rana Plaza, lieu), 18 (chlordécone, faute de l'État), 21 (Grenfell, les fabricants ne sont pas nommés dans le document), 25 (obligations électorales, dispositif public).

Points d'attention pour qui écrira le Codex :

- Les liens vers les sources (justice.gov, ftc.gov...) contiennent les vrais noms dans leur adresse et leur titre ; le test `No_real_name_appears_in_player_facing_text` les refusera dans une chaîne du jeu.
  Il faudra soit garder les sources hors du jeu (site, livret, comme le repli prévu en section 4.4 du document critique sociale), soit décider de les montrer et ajouter une exception explicite au test.
- Le texte d'une fiche reste factuel et garde la ligne Statut (jugé, négocié, documenté) : la parodie du nom ne change pas l'exigence d'exactitude.

## 5. Fichiers modifiés

- `src/Sim/Content/RealWorldNames.cs` : les deux noms, et la règle dans le commentaire.
- `src/Sim.Tests/RealWorldNamesTests.cs` : nouveau, les deux tests de la section 2.
- `docs/design/GDD.md` : table des génies, et le point à trancher 1 marqué comme tranché.
- `docs/design/design-age1-contemporain.md`, `design-age2-planetaire.md` : noms en jeu des tables de génies.
- `docs/design/design-critique-sociale.md` : décision d'Hugo à la place de la recommandation « archétypes », table 4.2, travers revus, étape 2 et point à trancher 1.
- `docs/design/design-nations-genies-ethique.md` : la décision d'Hugo ajoutée sous la recommandation juridique 2.4, que je n'ai pas réécrite (c'est l'analyse d'origine).

Les vrais noms restent dans les colonnes « Figure réelle d'inspiration » et dans les fiches sourcées des documents de design, ce qui est voulu.

## 6. Décisions à remonter à Hugo

1. **Institutions, lieux, presse et ONG** : je les ai laissés sous leur vrai nom (ce sont des sources, des juges ou des lieux, pas des entreprises mises en cause). Faut-il aussi parodier la NSA ou la Poste britannique, qui sont les auteurs des faits dans les cas 4 et 20 ?
2. **Marques** : « Constellation Halo » reste, et SpaceX, Starlink, Tesla, BYD restent exclus ; les marques sont un risque juridique plus net que les noms. Une parodie (« Starlinx ») serait cohérente avec la règle, mais je ne l'ai pas faite sans son accord.
3. **Génies sans figure unique** (barrages, trains rapides, biocarburants, fintech, solaire hors réseau, lanceuse d'alerte) : garder le nom inventé, ou choisir une personne réelle moins connue.
4. **Sources du Codex** dans le jeu ou hors du jeu (section 4).
5. **Prononciation** : j'ai visé une prononciation proche, souvent identique à l'écrit déformé (« Wang Chouanfou » se dit comme Wang Chuanfu, « Servié » comme Servier), alors que son exemple « Etton Musk » change un peu le son ; s'il veut un masque plus net à l'oreille, il faut changer ces noms.
6. **Risque juridique** : rappel du rapport nations, le nom parodique transparent garde le risque de reconnaissance (droit à l'image, *right of publicity*, Hart v. EA) ; avis d'avocat avant toute diffusion publique, même gratuite.

## 7. Revue adverse et suites

Une revue adverse par un sous-agent a relu le commit ; ses constats et ce qui en a été fait :

- Corrigés : « Pellè », vrai nom du footballeur italien Graziano Pellè, devient « Pélè » ; « Marinha » (« marine » en portugais) devient « Marina Selvah » ; « Sany » (groupe industriel chinois) devient « Sanni Abatcha ».
- Corrigés : les travers de Marc Zuckerburg, Paul Beaucuse et Bernhard Bigaut ne leur prêtent plus de fait non établi (section 3.2), et `design-critique-sociale.md` dit partout que le Codex nomme les entreprises sous leur nom parodié.
- Corrigés : le test lit les fichiers entiers et les fichiers Godot, la liste porte « Karikó », « Pelé », « Elon » et « ExxonMobil » en entier.
- Corrigés : pronom de Ramanoujan, initiale d'O'Neill, génies composites mieux définis, « Marye Curye » au lieu d'une lettre changée.
- Écartés : « Facebouc » jugé limite côté moquerie, gardé parce que « bouc » ne vise ni la personne ni ses utilisateurs ; casse et mots courants du test, gardés tels quels (section 2) ; prononciation, remontée à Hugo (section 6).
