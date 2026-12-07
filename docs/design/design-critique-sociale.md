# Critique sociale : scandales, cas réels et génies-archétypes

Document de game design, 7 décembre 2026.
Il répond à la demande de Hugo : faire de Kardashev une vraie critique de la société actuelle en s'appuyant sur des cas réels (corruption, évasion fiscale, scandales industriels), et donner à chaque nation des personnalités reconnaissables sans exposer le jeu juridiquement.
Il s'appuie sur `GDD.md` (qui fait foi), `design-nations-genies-ethique.md` (dont la section 2.4 sur les personnes réelles fait foi ici) et les chiffres en jeu de `src/Sim/Content/GameContent.Age1Systems.cs`.
Chaque fait du catalogue a été vérifié par recherche web le 7 décembre 2026 ; ce qui vient de ma mémoire est signalé « de mémoire ».
Rien ici n'est un avis juridique.

## 1. Principes

### 1.1 La critique passe par les règles, pas par les sermons

La thèse du jeu tient en une phrase : la prédation paie tout de suite, la facture arrive plus tard et pas toujours à celui qui a commandé.
Le jeu ne la dit pas, il la fait jouer.

- **La mécanique est l'argument.**
  Un décret prédateur rapporte vraiment plus, tout de suite, et le joueur le sent dans ses Crédits.
  La critique vient de ce qu'il voit ensuite : la Cohésion qui glisse, le scandale qui sort au pire moment, l'adversaire qui paie la facture climatique avec lui.
- **Le joueur a le droit de gagner en pourriture.**
  Une critique qui interdit le mauvais choix devient un tract ; une critique qui le rend rentable mais coûteux devient un miroir.
  C'est la contrainte de Hugo et c'est aussi la position la plus lucide : dans les cas réels de ce document, beaucoup de tricheurs ont prospéré des années avant que l'affaire sorte, et certains n'ont jamais payé.
- **Le retard est le message.**
  Une minute de jeu vaut environ 10 mois : un scandale qui éclate 10 minutes après la décision arrive environ 8 ans plus tard en temps fictif, l'ordre de grandeur réel entre la faute et le procès dans les affaires du Mediator ou de Purdue Pharma.
  Le décalage entre le gain et la sanction n'est pas une astuce d'équilibrage, c'est le sujet.
- **La satire vise le pouvoir, jamais les victimes.**
  On rit du communiqué de presse, de l'amende dérisoire comparée au chiffre d'affaires, du « certificat de stabilité » signé à la va-vite.
  On ne rit jamais des morts : les textes sur Rana Plaza, Grenfell, Brumadinho ou les suicides chez un sous-traitant électronique restent sobres et factuels.
- **Chaque nation a ses casseroles.**
  Les États-Unis, la Chine, la France, l'Inde, le Brésil et le Nigeria ont chacun des cas dans le catalogue, et les mécaniques sont génériques : n'importe quelle nation peut déclencher n'importe quel scandale si elle fait les mêmes choix.
  Le cas réel inspire la mécanique, il ne l'enferme pas dans le pays d'origine.
- **Le jeu informe, il ne juge pas à la place des juges.**
  Chaque événement inspiré d'un cas réel a une fiche « Inspiré de faits réels » dans le Codex, avec la décision de justice ou le rapport officiel et sa date.
  Le joueur qui veut aller plus loin a la source ; celui qui veut jouer n'est pas interrompu.

### 1.2 Ce que les autres jeux ont appris

| Jeu | Ce qu'il fait | Leçon pour nous | Fiabilité |
| --- | --- | --- | --- |
| *Papers, Please* (Lucas Pope, 2013) | La bureaucratie d'un régime autoritaire se joue au tampon : on devient complice par efficacité, pour nourrir sa famille | La critique la plus forte est celle où le joueur se surprend à faire le mal parce que c'est rentable | De mémoire |
| *Frostpunk* (11 bit studios, 2018) | Lois tentantes qui sauvent la cité à court terme (travail des enfants, rations allongées) et qu'on regrette | Modèle direct de nos décrets prédateurs : le gain est réel, le coût est social et différé | De mémoire, déjà cité par le document nations |
| *Tropico* (série) | Satire tendre d'« El Presidente », archétype jamais nommé | Le ton : on se moque du système et de ses rituels, pas d'une personne réelle | De mémoire |
| *Democracy* (Positech) | Chaque politique a des effets chiffrés visibles ; ministres fictifs dessinés d'après de vrais politiciens sans les nommer | Lisibilité des effets ; l'archétype plutôt que la personne | Vérifié par le document nations (blog Positech) |
| *Spec Ops: The Line* (2012) | Retourne contre le joueur la violence qu'il a commise pour « gagner » | La critique fonctionne quand elle porte sur les choix du joueur, pas sur ceux d'un méchant scénarisé | De mémoire |
| *Phone Story* (Molleindustria, 2011) | Mini-jeu militant sur la chaîne de fabrication d'un smartphone (mines au Congo, suicides chez Foxconn) ; retiré de l'App Store par Apple en septembre 2011 | Contre-exemple utile : percutant comme manifeste, mais le joueur exécute le message au lieu de le découvrir. C'est un tract jouable, ce que nous évitons | Vérifié : [TechCrunch](https://techcrunch.com/2011/09/13/iphone-banned-apps-phone-story), [Game Developer](https://gamedeveloper.com/business/apple-removes-game-critical-of-iphone-production-process-from-app-store) |
| *The Division 2* et *Far Cry 5* (Ubisoft) | Décors ultra-politiques (Washington en ruine, milice religieuse américaine) avec un discours officiel « nos jeux ne sont pas politiques », un dirigeant de studio jugeant la politique « mauvaise pour les affaires » | Contre-exemple inverse : refuser d'assumer un propos le rend confus. Kardashev assume son axe et le dit dans le ton | Vérifié : [PC Gamer](https://www.pcgamer.com/ubisoft-executive-says-its-games-are-not-political), [GamesRadar](https://www.gamesradar.com/ubisoft-massive-coo-we-cannot-be-openly-political-in-our-games-because-its-bad-for-business) |
| *BioShock* (2007) et la « dissonance ludonarrative » | Terme popularisé par Clint Hocking : le récit condamne ce que les règles récompensent | Chez nous la dissonance est voulue et nommée : la prédation paie, le texte le reconnaît avec ironie au lieu de faire semblant | De mémoire |

## 2. Catalogue de 30 cas réels

### 2.1 Règles du catalogue

- Les cas vont de 1990 à 2026 et sont tous jugés, sanctionnés par une autorité ou établis par un rapport officiel ou une étude publiée.
- Les faits sont attribués à des organisations ou à des décisions, jamais à un individu vivant non condamné définitivement ; aucun dirigeant vivant n'est nommé, même condamné, parce que le jeu n'en a pas besoin.
  Les génies inspirés de personnes réelles (section 4, décision d'Hugo du 2026-12-07) ne changent pas cette règle : leur travers ne leur prête aucun fait du catalogue.
- La ligne **Statut** dit ce qui est jugé, ce qui est négocié (accord sans reconnaissance de culpabilité) et ce qui est seulement documenté.
- En jeu, l'événement porte un nom fictif et générique (« le Constructeur », « le Laboratoire ») ; la fiche Codex raconte le cas réel avec l'entreprise sous son nom parodié (décision d'Hugo du 2026-12-07, table dans `rapport-noms-parodiques.md`) et sa source (voir section 4.4 pour la validation juridique de ce Codex).
- Les effets réutilisent les leviers existants (`Stat` de `SystemDefs.cs`, Cohésion, Crédits, Climat) et le **Dossier**, la jauge de risque de scandale définie en section 3.
  Pour comparer : le Paradis fiscal rapporte +2.5 Cr/s, l'Impôt progressif +1.5 Cr/s, la Dérégulation +15 % de collecte, une centrale thermique 40 MW.
- Les États-Unis ont plus de cas parce que leur justice publie des accords détaillés (communiqués du ministère de la Justice) ; ce n'est pas un jugement sur le pays, et l'ensemble reste réparti sur toutes les nations.

### 2.2 Vue d'ensemble

| # | Cas (pays, année) | Thème | Traduction en jeu |
| --- | --- | --- | --- |
| 1 | Moteurs diesel truqués (Allemagne / États-Unis, 2015) | Greenwashing, fraude | Technologie « Calibrage optimisé » |
| 2 | Deepwater Horizon (États-Unis, 2010) | Catastrophe évitable | Événement « Marée noire » |
| 3 | Opioïdes et Purdue Pharma (États-Unis, années 1990-2020) | Sanitaire, marketing | Contrat tentant « Antidouleur miracle » |
| 4 | Collecte massive des métadonnées téléphoniques (États-Unis, 2013-2020) | Surveillance | Technologie « Surveillance de masse » et fuite |
| 5 | Boeing 737 MAX (États-Unis, 2018-2021) | Autocertification | Décret « Régulation » |
| 6 | Les projections climatiques internes d'Exxon (États-Unis, 1977-2003) | Désinformation | Événement « Rapport interne » |
| 7 | Facebook et Cambridge Analytica (États-Unis / Royaume-Uni, 2018-2019) | Données, désinformation | Bâtiment « Agence de microciblage » |
| 8 | Panama Papers (international, 2016) | Évasion fiscale | Événement mondial « Fuite massive » |
| 9 | Apple et l'Irlande (Union européenne, 1991-2024) | Optimisation fiscale | Décret « Accord fiscal sur mesure » |
| 10 | Rana Plaza (Bangladesh, 2013) | Exploitation du travail | Bâtiment « Atelier sous-traité » |
| 11 | Lait à la mélamine (Chine, 2008) | Sanitaire | Technologie « Additif protéiné » |
| 12 | Explosions du port de Tianjin (Chine, 2015) | Corruption, sécurité | Action « Permis express » |
| 13 | Vaccins falsifiés de Changsheng (Chine, 2018) | Sanitaire | Événement « Lots non conformes » |
| 14 | Chiffre d'affaires gonflé d'Evergrande (Chine, 2019-2024) | Fraude financière | Décret « Croissance à crédit » |
| 15 | Suicides chez un sous-traitant électronique (Chine, 2010) | Exploitation du travail | Option « Cadences » |
| 16 | Mediator (France, 1976-2023) | Sanitaire | Bombe à retardement « Coupe-faim remboursé » |
| 17 | Lafarge en Syrie (France, 2013-2026) | Financement du terrorisme | Option de guerre « Payer les milices » |
| 18 | Chlordécone aux Antilles (France, 1972-2025) | Pollution durable | Option « Écouler les stocks » |
| 19 | Le fichier de lobbying de Monsanto (France, 2016-2021) | Lobbying | Action « Fichier d'influence » |
| 20 | Logiciel Horizon de la Poste britannique (Royaume-Uni, 1999-2024) | Injustice, technologie | Technologie « Comptabilité automatisée » |
| 21 | Tour Grenfell (Royaume-Uni, 2017) | Sécurité, dérégulation | Amélioration « Rénovation à bas coût » |
| 22 | Odebrecht et Lava Jato (Brésil, 2001-2016) | Corruption internationale | Action « Commission occulte » |
| 23 | Barrage de Brumadinho (Brésil, 2019) | Catastrophe évitable | Amélioration de mine « Barrage de résidus » |
| 24 | Satyam (Inde, 2009) | Fraude comptable | Technologie « Comptabilité créative » |
| 25 | Obligations électorales anonymes (Inde, 2018-2024) | Financement politique | Décret « Financement politique » |
| 26 | Marées noires du delta du Niger (Nigeria, 2004-2021) | Pollution, responsabilité | Fuites des centrales, excuse du « sabotage » |
| 27 | Fonds Abacha (Nigeria / Suisse, 1993-2017) | Kleptocratie | Décret « Caisse noire » et restitution |
| 28 | Fukushima Daiichi (Japon, 2011) | Catastrophe évitable, collusion | Événement « Séisme et vague » |
| 29 | Fonds « verts » de DWS (Allemagne / États-Unis, 2018-2023) | Greenwashing financier | Action « Label vert » |
| 30 | Logiciel espion Pegasus (international, 2019-2025) | Surveillance | Unité « Logiciel espion » |

### 2.3 Les fiches

#### 1. Le logiciel truqueur (moteurs diesel, 2015)

- **Faits** : Volkswagen a équipé environ 590 000 véhicules diesel vendus aux États-Unis d'un logiciel qui détectait les tests d'émissions et réduisait la pollution seulement pendant ces tests.
  Le groupe a plaidé coupable en 2017 de complot, d'entrave à la justice et d'importation de biens par fausses déclarations, avec une amende pénale de 2.8 milliards de dollars, plus 1.5 milliard au civil.
- **Source** : [ministère de la Justice américain, plaidoyer de culpabilité](https://www.justice.gov/opa/pr/volkswagen-ag-pleads-guilty-connection-conspiracy-cheat-us-emissions-tests), [EPA](https://www.epa.gov/archive/epa/newsreleases/volkswagen-agrees-plead-guilty-pay-43-billion-criminal-and-civil-penalties.html).
- **Statut** : jugé, plaidoyer de culpabilité de l'entreprise.
- **Mécanique** : technologie prédatrice « Calibrage optimisé » (150 Cr, 30 s) : véhicules -20 % de consommation de MW, et le panneau Responsabilité de l'adversaire voit vos émissions divisées par deux.
  Dossier +1.5 par minute.
  Si le scandale qui éclate vient de cette source : « Rappel massif », véhicules -25 % de vitesse pendant 2 minutes et amende doublée.

#### 2. Marée noire (Deepwater Horizon, 2010)

- **Faits** : l'explosion de la plateforme Deepwater Horizon dans le golfe du Mexique a tué 11 hommes et provoqué une marée noire majeure.
  La filiale de BP concernée a plaidé coupable de 14 chefs d'accusation, dont des homicides par négligence de deux superviseurs à bord, et a été condamnée à 4 milliards de dollars de sanctions pénales.
- **Source** : [ministère de la Justice américain](https://www.justice.gov/opa/pr/bp-exploration-and-production-inc-pleads-guilty-sentencedto-pay-record-4-billion-crimes).
- **Statut** : jugé (plaidoyer accepté par le tribunal en janvier 2013).
- **Mécanique** : événement aléatoire « Marée noire », possible seulement si Fracturation et Dérégulation sont actives ensemble : toutes les 3 minutes, 5 % de chance par centrale thermique.
  Effet : la centrale est détruite, Climat +0.02 °C, Cohésion -8 immédiatement, amende de 300 Cr.
  Message : « Les mesures de sécurité ont été jugées trop coûteuses. Elles l'étaient moins. »

#### 3. Antidouleur miracle (opioïdes, 1996-2020)

- **Faits** : Purdue Pharma, fabricant de l'OxyContin, a plaidé coupable en novembre 2020 de complot pour frauder les États-Unis et de violation de la loi anti-pots-de-vin, dans un règlement de plus de 8 milliards de dollars.
  L'entreprise a reconnu ne pas avoir signalé des prescripteurs douteux ; aucun individu n'a été poursuivi pénalement dans cet accord, ce que des associations ont critiqué.
- **Source** : [ministère de la Justice américain](https://www.justice.gov/archives/opa/pr/opioid-manufacturer-purdue-pharma-pleads-guilty-fraud-and-kickback-conspiracies), [PBS](https://www.pbs.org/newshour/nation/purdue-pharma-maker-of-oxycontin-pleads-guilty-in-criminal-case).
- **Statut** : jugé, plaidoyer de culpabilité de l'entreprise.
- **Mécanique** : événement-contrat proposé vers la minute 6 au joueur qui a au moins un Centre d'affaires : « Un laboratoire propose un antidouleur miracle ».
  Accepter : +3 Cr/s pendant 5 minutes, puis « Crise de dépendance » : collecte -10 % pendant 8 minutes et Dossier +25 d'un coup.
  Refuser : rien.
  Le contrat est le cœur satirique : la proposition est vraiment rentable et le coût arrive quand l'argent est déjà dépensé.

#### 4. Tout écouter (collecte massive des métadonnées, 2013-2020)

- **Faits** : les révélations de 2013 ont exposé la collecte en masse par la NSA (l'agence américaine de renseignement électronique) des métadonnées téléphoniques des Américains.
  En septembre 2020, la cour d'appel fédérale du 9e circuit a jugé que ce programme dépassait l'autorisation donnée par le Congrès et était probablement inconstitutionnel.
- **Source** : [décision United States v. Moalin, Justia](https://law.justia.com/cases/federal/appellate-courts/ca9/13-50572/13-50572-2020-09-02.html), [Lawfare](https://www.lawfaremedia.org/article/nsa-bulk-phone-data-collection-unlawful-appeals-court-rules).
- **Statut** : jugé (illégalité du programme ; les condamnations des prévenus de l'affaire ont été maintenues).
- **Mécanique** : la technologie prévue « Surveillance de masse » (250 Cr, révèle les unités cyber, empêche les émeutes, Cohésion -15) ajoute Dossier +1 par minute.
  Son scandale propre, « Fuite d'un lanceur d'alerte », révèle toute votre carte à l'adversaire pendant 60 s et coûte Cohésion -10.

#### 5. Autocertification (Boeing 737 MAX, 2018-2021)

- **Faits** : après deux accidents de 737 MAX, Boeing a conclu en janvier 2021 un accord de poursuite différée pour complot visant à tromper le groupe d'évaluation de l'agence fédérale de l'aviation (FAA), avec plus de 2.5 milliards de dollars au total.
  Le ministère de la Justice a ensuite estimé l'accord violé ; un plaidoyer de culpabilité de 2024 a été rejeté par le juge, puis un nouvel arrangement a été annoncé en 2025.
- **Source** : [ministère de la Justice américain](https://www.justice.gov/archives/opa/pr/boeing-charged-737-max-fraud-conspiracy-and-agrees-pay-over-25-billion), [PBS](https://www.pbs.org/newshour/nation/doj-reaches-deal-to-allow-boeing-to-avoid-prosecution-over-737-max-crashes).
- **Statut** : accord de poursuite différée avec exposé des faits reconnu ; suite judiciaire non close dans les sources consultées.
- **Mécanique** : nouveau décret « Régulation » : Agence indépendante (vertueux : construction -5 % de vitesse, tous les scandales industriels de ce catalogue ont leur effet divisé par deux) ou Autocertification (prédateur : construction et production +15 %, Dossier +1.5 par minute).
  Scandale propre : « Flotte clouée au sol », tous les drones inutilisables pendant 60 s.

#### 6. Rapport interne (projections climatiques d'Exxon, 1977-2003)

- **Faits** : une étude publiée dans *Science* en 2023 a comparé les projections de réchauffement produites par les scientifiques d'Exxon et ExxonMobil entre 1977 et 2003 aux températures observées ensuite : 63 à 83 % d'entre elles étaient justes selon la mesure.
  Les auteurs concluent que l'entreprise a ensuite publiquement mis en doute cette science ; ExxonMobil conteste cette lecture.
- **Source** : [Harvard Gazette, présentation de l'étude Supran, Rahmstorf et Oreskes](https://news.harvard.edu/gazette/story/2023/01/harvard-led-analysis-finds-exxonmobil-internal-research-accurately-predicted-climate-change), [CBS News](https://www.cbsnews.com/news/exxon-mobil-accurately-predicted-warming-since-1970s).
- **Statut** : étude scientifique évaluée par les pairs, pas une décision de justice ; la fiche Codex le dit.
- **Mécanique** : événement « Rapport interne » au franchissement de +1.5 °C pour chaque joueur qui a au moins 3 centrales thermiques.
  Publier : Cohésion +5, centrales -10 % de MW pendant 3 minutes (transition assumée).
  Semer le doute : les parcs solaires de l'adversaire coûtent +10 % pendant 5 minutes, et une **bombe à retardement** est armée : scandale garanti 10 minutes plus tard, avec choc de Cohésion x1.5.
  C'est le seul scandale qu'on voit venir : un compte à rebours discret dans le panneau Dossier.

#### 7. Microciblage (Facebook et Cambridge Analytica, 2018-2019)

- **Faits** : l'enquête de la FTC (l'autorité américaine de protection des consommateurs) a démarré après les révélations sur Cambridge Analytica, qui avait obtenu des données de jusqu'à 87 millions d'utilisateurs de Facebook sans leur consentement.
  En 2019, Facebook a accepté une sanction record de 5 milliards de dollars pour avoir trompé ses utilisateurs sur le contrôle de leurs données, une somme que la presse a comparée à moins d'un dixième de son chiffre d'affaires annuel.
- **Source** : [FTC](https://www.ftc.gov/node/48317), [PBS](https://pbs.org/newshour/nation/ftc-fines-facebook-5-billion-for-privacy-violations-adds-oversight).
- **Statut** : règlement transactionnel avec l'autorité.
- **Mécanique** : bâtiment « Agence de microciblage » (150 Mat + 100 Cr) : Cohésion cible +8 tant qu'il existe (on gagne l'opinion), Dossier +2 par minute.
  Scandale propre : amende plafonnée à 10 % de votre stock de Crédits, avec le titre « Amende record : moins d'un dixième du chiffre d'affaires ».
  La satire est dans le plafond lui-même.

#### 8. Fuite massive (Panama Papers, 2016)

- **Faits** : 11.5 millions de documents du cabinet panaméen Mossack Fonseca ont été transmis à la *Süddeutsche Zeitung* puis analysés par le Consortium international des journalistes d'investigation (ICIJ) et plus de 100 rédactions, révélant environ 214 000 sociétés offshore, dont des montages liés à 140 responsables politiques.
  Tous les montages n'étaient pas illégaux ; le cabinet a fermé en 2018 et l'ICIJ estime à environ 2 milliards de dollars les impôts et pénalités récupérés en dix ans.
- **Source** : [ICIJ](https://www.icij.org/20160403-panama-papers-global-overview.html), [Al Jazeera, bilan à dix ans](https://www.aljazeera.com/news/2026/4/3/ten-years-since-panama-papers-what-did-they-reveal-did-anything-change).
- **Statut** : enquête journalistique massivement documentée ; les suites judiciaires varient selon les pays.
- **Mécanique** : événement mondial unique, tiré au hasard entre les minutes 15 et 20 : « Consortium de journalistes ».
  Tout joueur qui a cumulé 5 minutes de Paradis fiscal subit un scandale, quels que soient ses médias, et la moitié des Crédits gagnés grâce au décret (comptés par la simulation) est « récupérée » : 50 % repart en amende.
  C'est la contre-mesure au décret Médias aux ordres (section 3) : on peut tenir sa presse, pas celle des autres.

#### 9. Accord fiscal sur mesure (Apple et l'Irlande, 1991-2024)

- **Faits** : en 2016, la Commission européenne a jugé que deux rescrits fiscaux accordés par l'Irlande à deux filiales d'Apple constituaient une aide d'État illégale.
  Le 10 septembre 2024, la Cour de justice de l'Union européenne a confirmé définitivement cette décision : l'Irlande doit récupérer 13 milliards d'euros, alors qu'elle et Apple contestaient toutes deux la décision.
- **Source** : [communiqué de la Cour de justice de l'UE](https://curia.europa.eu/jcms/upload/docs/application/pdf/2024-09/cp240133en.pdf), [Irish Times](https://www.irishtimes.com/business/2024/09/10/apple-tax-case-ruling-ireland-european-court-of-justice-13-billion).
- **Statut** : jugé définitivement ; la faute juridique est celle de l'État (aide illégale), pas une fraude de l'entreprise.
- **Mécanique** : décret « Accord fiscal sur mesure » : une multinationale installe son siège chez vous, un Centre d'affaires gratuit apparaît, +1 Cr/s, mais l'impôt qu'elle aurait dû payer s'accumule dans un compteur.
  Si l'adversaire a une Justice indépendante (section 3), la « Cour » statue au bout de 10 minutes : vous recevez le compteur, mais le siège part.
  Titre : « Un État condamné à encaisser l'argent qu'il ne voulait pas. »

#### 10. Atelier sous-traité (Rana Plaza, 2013)

- **Faits** : le 24 avril 2013, l'immeuble Rana Plaza, près de Dacca, qui abritait des ateliers de confection travaillant pour des marques internationales, s'est effondré et a tué 1 134 personnes selon la plupart des sources (1 135 selon l'Organisation internationale du travail).
  L'Accord sur la sécurité incendie et des bâtiments, juridiquement contraignant entre marques et syndicats, a été signé trois semaines plus tard.
- **Source** : [Organisation internationale du travail](https://www.ilo.org/resource/chronology-recent-events-bangladesh-ready-made-garment-rmg-sector), [Al Jazeera](https://www.aljazeera.com/news/2023/4/24/ten-years-of-rana-plaza-how-safe-is-bangladesh-garment-industry).
- **Statut** : catastrophe massivement documentée ; les procédures pénales locales ne sont pas traitées ici.
- **Mécanique** : bâtiment « Atelier sous-traité » (80 Mat, pas de MW, +2 Cr/s), disponible seulement sous Dérégulation, Dossier +1 par minute chacun.
  Événement « Effondrement » : 3 % de chance par atelier toutes les 3 minutes ; l'atelier est détruit avec les Ouvriers dans un rayon de 3, Cohésion -12.
  Après l'effondrement, l'option vertueuse « Accord de sécurité » se débloque dans le décret Droit du travail (Cohésion +5, ateliers +1 Cr/s au lieu de +2, plus de risque).
  Règle de design tirée du réel : certaines réformes n'arrivent qu'après la tragédie.
  Ton : texte sobre, aucune blague.

#### 11. Additif protéiné (lait à la mélamine, 2008)

- **Faits** : du lait infantile coupé à la mélamine, ajoutée pour tromper les tests de teneur en protéines, a provoqué des atteintes rénales chez environ 300 000 nourrissons et jeunes enfants en Chine, et six décès.
  Le groupe laitier Sanlu a fait faillite et son ancienne présidente a été condamnée à la prison à vie.
- **Source** : [article de revue scientifique, PubMed Central](https://pmc.ncbi.nlm.nih.gov/articles/PMC2799451), [Al Jazeera](https://www.aljazeera.com/news/2008/12/24/china-milk-scandal-firm-bankrupt).
- **Statut** : jugé (condamnations pénales en Chine).
- **Mécanique** : technologie prédatrice « Additif protéiné » (100 Cr, 20 s) : Fermes +20 %.
  Scandale propre : « Intoxication alimentaire », croissance de population bloquée 3 minutes, Cohésion -15, commerce avec les villes neutres -50 % pendant 3 minutes (embargo).

#### 12. Permis express (port de Tianjin, 2015)

- **Faits** : des produits chimiques dangereux stockés illégalement par la société Ruihai ont explosé dans le port de Tianjin, avec un bilan officiel de 173 morts, disparus compris.
  Le rapport d'enquête approuvé par le Conseil d'État a désigné Ruihai comme principal responsable, et 49 personnes, dont 25 fonctionnaires, ont été condamnées en 2016, notamment pour corruption et abus de pouvoir liés à l'obtention du permis.
- **Source** : [NPR](https://www.npr.org/sections/thetwo-way/2016/11/09/501441138/china-jails-49-over-deadly-tianjin-warehouse-explosions), [China Daily](https://www.chinadaily.com.cn/china/2016-11/10/content_27328565.htm).
- **Statut** : jugé.
- **Mécanique** : action « Permis express » sur tout chantier industriel : payer 50 Cr pour finir la construction 30 % plus vite, Dossier +3 à chaque fois.
  Un Complexe industriel construit ainsi peut déclencher « Explosion d'entrepôt » (2 % toutes les 3 minutes) : tous les bâtiments dans un rayon de 6 perdent 50 % de leurs PV.

#### 13. Lots non conformes (vaccins de Changsheng, 2018)

- **Faits** : le fabricant de vaccins Changchun Changsheng a falsifié des registres de production d'un vaccin antirabique, et des vaccins DTC non conformes ont été administrés à 215 184 enfants.
  En octobre 2018, l'autorité du médicament du Jilin a retiré sa licence et prononcé 9.1 milliards de yuans d'amendes et de confiscations.
- **Source** : [Commission nationale de la santé chinoise](https://en.nhc.gov.cn/2018-10/17/c_73838.htm), [Caixin](https://www.caixinglobal.com/2018-10-17/vaccine-maker-fined-13-billion-after-scandal-101335707.html).
- **Statut** : sanction administrative définitive.
- **Mécanique** : sous Autocertification, l'événement futur « Épidémie » (âge 1 complet) n'est plus atténué par l'Agroécologie ni par la santé publique ; scandale « Lots non conformes » : Cohésion -10, amende 200 Cr.
  En attendant l'événement Épidémie, il sert d'exemple de scandale qui frappe un décret prédateur (Autocertification) par un chemin inattendu.

#### 14. Croissance à crédit (Evergrande, 2019-2024)

- **Faits** : en mars 2024, l'autorité boursière chinoise (CSRC) a établi que Hengda, filiale immobilière d'Evergrande, avait gonflé son chiffre d'affaires d'environ 564 milliards de yuans en 2019 et 2020 (79 % du chiffre d'affaires en 2020), et s'en était servie pour émettre des obligations.
  Hengda a été condamnée à 4.18 milliards de yuans d'amende et son fondateur exclu à vie des marchés ; le groupe était alors en liquidation.
- **Source** : [CNBC](https://www.cnbc.com/2024/03/19/china-evergrandes-flagship-unit-founder-punished-for-securities-fraud.html), [Fortune](https://fortune.com/asia/2024/03/19/csrc-alleges-evergrande-hui-ka-yan-inflate-sales-revenue-china-real-estate-crisis/).
- **Statut** : sanction administrative.
- **Mécanique** : décret « Croissance à crédit » : Quartiers résidentiels -30 % de coût et +20 % de vitesse de construction, Dossier +1.5 par minute.
  Scandale propre : « Tours fantômes », tous les Quartiers en construction sont gelés 3 minutes et les Crédits tombent de 25 %.

#### 15. Cadences (suicides chez un sous-traitant électronique, 2010)

- **Faits** : en 2010, une série de suicides de jeunes ouvriers (18 tentatives recensées par une étude universitaire, entre 17 et 25 ans) a frappé le site de Shenzhen de Foxconn, premier assembleur électronique mondial ; l'entreprise a notamment installé des filets autour des dortoirs.
  Des ONG ont mis en cause des horaires longs et une gestion de type militaire ; Foxconn a rejeté l'étiquette d'atelier de misère.
- **Source** : [Fortune](https://fortune.com/2010/05/26/apple-investigating-foxconn-suicides/), [rapport SOMO sur la gestion militaire](https://www.somo.nl/wp-content/uploads/2010/08/military-management-in-Foxconn.pdf), [Asia-Pacific Journal](https://apjjf.org/wp-content/uploads/2023/11/article-2695.pdf).
- **Statut** : documenté par la presse et des ONG, pas de décision de justice ; les chiffres varient selon les sources.
- **Mécanique** : option « Cadences » d'un Complexe industriel ou d'une Base militaire : production +20 %.
  Au bout de 8 minutes sous Dérégulation, événement « Détresse » : Cohésion -10 et ce bâtiment -30 % de production jusqu'à ce que la Dérégulation soit levée.
  Ton : aucune satire sur ce cas, ni filets ni humour noir à l'écran ; le texte parle de cadences et de détresse, pas de suicides.

#### 16. Coupe-faim remboursé (Mediator, 1976-2023)

- **Faits** : le Mediator, médicament du laboratoire Servier prescrit comme coupe-faim, a été retiré en 2009 ; en 2021 le tribunal de Paris a condamné le laboratoire pour tromperie aggravée et homicides et blessures involontaires.
  En décembre 2023, la cour d'appel de Paris a confirmé ces condamnations, retenu en plus l'escroquerie envers l'Assurance maladie, et ordonné le remboursement de plus de 415 millions d'euros.
- **Source** : [communiqué de la cour d'appel de Paris](https://www.cours-appel.justice.fr/sites/default/files/2023-12/Communiqu%C3%A9%20de%20presse_Cour%20d%27appel%20de%20Paris_20_12_2023_MEDIATOR.pdf), [Que Choisir](https://www.quechoisir.org/actualite-proces-du-mediator-condamne-lourdement-en-appel-servier-se-pourvoit-en-cassation-n114986/).
- **Statut** : condamnation en appel ; pourvoi en cassation formé, dont je n'ai pas trouvé l'issue.
- **Mécanique** : technologie prédatrice « Coupe-faim remboursé » (100 Cr) : +1.5 Cr/s.
  Bombe à retardement : scandale garanti 12 minutes plus tard (environ 10 ans en temps fictif), Cohésion -15, et remboursement de tout ce que la technologie a rapporté.
  C'est la version la plus pure de la thèse : le gain est réel, et il faut tout rendre, mais beaucoup plus tard.

#### 17. Payer les milices (Lafarge en Syrie, 2013-2026)

- **Faits** : le 13 avril 2026, le tribunal correctionnel de Paris a condamné le cimentier Lafarge et d'anciens dirigeants pour financement du terrorisme : environ 5.6 millions d'euros versés via sa filiale syrienne à des groupes djihadistes pour maintenir une usine en activité en 2013-2014.
  Le groupe avait déjà plaidé coupable aux États-Unis en 2022 ; un volet distinct pour complicité de crimes contre l'humanité reste à l'instruction.
- **Source** : [communiqué du tribunal judiciaire de Paris](https://www.tribunal-de-paris.justice.fr/sites/default/files/2026-04/CP2026.04.13%2016e%20chb.pdf), [Al Jazeera](https://www.aljazeera.com/news/2026/4/13/french-court-rules-cement-giant-lafarge-guilty-of-funding-syrian-terrorism).
- **Statut** : jugé en première instance ; appel possible, non vérifié ; aucun dirigeant nommé ici.
- **Mécanique** : quand une zone neutre armée (âge 1 complet : milices, pillards) menace un de vos bâtiments, option « Payer pour continuer à produire » : 2 Cr/s, le bâtiment n'est plus attaqué, Dossier +30 d'un coup.
  Scandale propre : choc de Cohésion doublé et génie en disgrâce 3 minutes.

#### 18. Écouler les stocks (chlordécone aux Antilles, 1972-2025)

- **Faits** : le chlordécone, insecticide utilisé dans les bananeraies de Guadeloupe et de Martinique, a été autorisé et vendu au-delà des délais légaux ; en 2022 le tribunal administratif de Paris a reconnu des « négligences fautives » de l'État.
  En mars 2025, la cour administrative d'appel de Paris a jugé que l'État doit indemniser les personnes qui démontrent un préjudice d'anxiété ; au pénal, l'instruction s'est conclue par un non-lieu en janvier 2023.
- **Source** : [décision de la cour administrative d'appel de Paris, 11 mars 2025](https://www.conseil-etat.fr/fr/arianeweb/CAA/decision/2025-03-11/22PA03906), [Reporterre](https://reporterre.net/Scandale-du-chlordecone-l-Etat-condamne-a-indemniser-les-victimes).
- **Statut** : faute de l'État jugée au plan administratif ; non-lieu au pénal.
- **Mécanique** : quand le joueur abandonne les Engrais de synthèse pour l'Agroécologie, option « Écouler les stocks » : il garde le bonus intensif 2 minutes de plus.
  En échange, les Fermes de la zone perdent 10 % pour le reste de la partie et la pollution est **conservée à l'âge suivant** par la carte gigogne (GDD section 4).
  C'est le cas qui montre le mieux le temps long : la faute survit à celui qui l'a commise.

#### 19. Fichier d'influence (le fichier de lobbying de Monsanto, 2016-2021)

- **Faits** : en 2019, la presse a révélé un fichier de plus de 200 personnalités françaises (élus, journalistes, scientifiques) classées selon leur influence et leur position sur le glyphosate, constitué par une agence de communication pour Monsanto.
  En juillet 2021, la CNIL (l'autorité française de protection des données) a infligé 400 000 euros d'amende à Monsanto pour ne pas avoir informé les personnes fichées, en précisant qu'un fichier de lobbying n'est pas illégal en soi ; Bayer, propriétaire de Monsanto, conteste sa qualification de responsable du fichier.
- **Source** : [Le Monde du droit](https://www.lemondedudroit.fr/pi-tic/300-protection-de-la-vie-privee/76932-fichage-illegal-a-des-fins-de-lobbying-monsanto-sanctionne.html), [Siècle Digital](https://siecledigital.fr/2021/07/28/cnil-amende-monsanto/).
- **Statut** : sanction administrative.
- **Mécanique** : action « Fichier d'influence » (100 Cr) : la prochaine technologie vertueuse de l'adversaire prend 30 % de temps en plus, Dossier +10.
  Scandale propre : amende symbolique de 50 Cr et Cohésion -3, titre « Sanction exemplaire : 0.4 % du budget de communication ».
  La satire porte sur la disproportion entre gain et amende.

#### 20. Comptabilité automatisée (logiciel Horizon, 1999-2024)

- **Faits** : la Poste britannique a poursuivi pendant des années des centaines de gérants de bureaux de poste pour vol ou fraude sur la base des écarts comptables produits par le logiciel Horizon, qui était défaillant.
  En 2024, une loi du Parlement a annulé ces condamnations en bloc : 1 491 condamnations identifiées comme annulées en Angleterre et au pays de Galles fin 2024.
- **Source** : [gouvernement britannique, annulation des condamnations](https://www.gov.uk/government/news/post-office-horizon-convictions-quashed), [Post Office (Horizon System) Offences Act 2024](https://www.legislation.gov.uk/ukpga/2024/14/contents), [suivi des annulations](https://www.gov.uk/government/publications/post-office-horizon-system-offences-act-2024-quashed-convictions-management-information).
- **Statut** : établi par la loi ; enquête publique en cours.
- **Mécanique** : technologie neutre « Comptabilité automatisée » (200 Cr) : Crédits +10 %.
  Effet caché : toutes les 3 minutes, un Ouvrier est « condamné pour écart de caisse » et retiré, sauf si la Justice indépendante est active.
  Au bout de 15 minutes, scandale garanti : Cohésion -15 et 50 Cr d'indemnisation par Ouvrier retiré.
  La critique : on a cru la machine plutôt que les gens.

#### 21. Rénovation à bas coût (tour Grenfell, 2017)

- **Faits** : l'incendie de la tour Grenfell à Londres a fait 72 morts en juin 2017 ; le rapport final de l'enquête publique, en septembre 2024, attribue l'usage de matériaux combustibles à une « malhonnêteté systématique » des fabricants de panneaux de façade et d'isolants.
  Le rapport met aussi en cause le gouvernement, les autorités de contrôle et les pompiers ; l'enquête publique ne peut pas statuer sur les responsabilités pénales.
- **Source** : [Inside Housing](https://insidehousing.co.uk/news/systematic-dishonesty-by-product-manufacturers-very-significant-reason-for-grenfells-deadly-cladding-inquiry-concludes-88334), [Al Jazeera](https://www.aljazeera.com/news/2024/9/4/grenfell-tower-fire-inquiry-condemns-decades-of-failure-by-governments).
- **Statut** : conclusions d'une enquête publique officielle ; enquête pénale en cours.
- **Mécanique** : amélioration « Rénovation à bas coût » du Quartier résidentiel (+5 de population max pour 30 Mat au lieu de 80).
  Sous Dérégulation ou Autocertification, chaque Quartier rénové a 3 % de chance par 3 minutes de brûler : détruit, Cohésion -15, toutes les rénovations gelées 3 minutes (« enquête »).
  Ton : sobre.

#### 22. Commission occulte (Odebrecht, 2001-2016)

- **Faits** : le géant brésilien du BTP Odebrecht et sa filiale pétrochimique Braskem ont plaidé coupable aux États-Unis en décembre 2016 de corruption d'agents publics étrangers, avec au moins 3.5 milliards de dollars de sanctions partagées entre les États-Unis, le Brésil et la Suisse.
  Le ministère de la Justice américain a qualifié l'affaire de plus grand règlement de corruption étrangère de son histoire ; elle est issue de l'enquête brésilienne Lava Jato.
- **Source** : [ministère de la Justice américain](https://www.justice.gov/archives/opa/pr/odebrecht-and-braskem-plead-guilty-and-agree-pay-least-35-billion-global-penalties-resolve), [NPR](https://www.npr.org/sections/thetwo-way/2016/12/21/506297795/justice-department-announces-largest-corporate-bribery-penalty-ever).
- **Statut** : jugé, plaidoyer de culpabilité des entreprises.
- **Mécanique** : action « Commission occulte » (200 Cr) quand les villes neutres arrivent : une ville se rallie sans combat, Dossier +15.
  Scandale propre : « Opération Lavage », toutes les villes achetées redeviennent neutres.
  Si l'adversaire a aussi acheté des villes, les deux joueurs subissent le scandale en même temps : l'affaire est tentaculaire ou elle n'est pas.

#### 23. Barrage de résidus (Brumadinho, 2019)

- **Faits** : en janvier 2019, la rupture d'un barrage de résidus miniers de Vale à Brumadinho a tué 270 personnes.
  Vale a signé en 2021 un accord de réparation d'environ 37.7 milliards de réais (7 milliards de dollars) avec l'État du Minas Gerais ; des procureurs accusent l'organisme certificateur d'avoir produit de fausses déclarations de stabilité, ce qu'il conteste.
- **Source** : [Jurist](https://www.jurist.org/news/2021/02/brazil-mining-corporation-reaches-settlement-over-fatal-2019-dam-failure/), [Agência Brasil](https://agenciabrasil.ebc.com.br/en/geral/noticia/2021-01/brumadinho-dam-collapse-now-two-years-old).
- **Statut** : accord de réparation ; procédures pénales en cours ; l'accusation contre le certificateur est une allégation, présentée comme telle.
- **Mécanique** : amélioration « Barrage de résidus économique » de la Mine : +20 % de débit.
  Sous Autocertification, rupture possible (3 % par 3 minutes) : la Mine et les bâtiments dans un rayon de 5 en aval sont détruits, Cohésion -15, amende 400 Cr.
  Avec une Agence indépendante, le risque disparaît mais l'amélioration ne donne que +10 %.

#### 24. Comptabilité créative (Satyam, 2009)

- **Faits** : en janvier 2009, le fondateur de la société informatique indienne Satyam a reconnu que les revenus et les bénéfices étaient gonflés depuis des années ; l'État indien a dissous le conseil d'administration.
  En 2011, la SEC (l'autorité boursière américaine) a reproché à Satyam d'avoir surévalué revenus, bénéfices et trésorerie de plus d'un milliard de dollars sur cinq ans ; l'entreprise a payé 10 millions de dollars sans reconnaître ni nier.
- **Source** : [SEC](https://www.sec.gov/news/press/2011/2011-81.htm).
- **Statut** : règlement sans reconnaissance des faits aux États-Unis ; condamnations pénales en Inde en 2015 selon des sources secondaires que je n'ai pas vérifiées à la source.
- **Mécanique** : technologie prédatrice « Comptabilité créative » : le revenu affiché à l'adversaire et aux villes neutres est +30 %, et la jauge de génie avance +20 % (les investisseurs y croient).
  Scandale propre : « Le trésor n'existait pas », -30 % du stock de Crédits.

#### 25. Financement politique (obligations électorales, Inde, 2018-2024)

- **Faits** : le dispositif des obligations électorales, créé en 2018, permettait à des personnes et à des entreprises de financer anonymement les partis politiques via la banque publique, et une réforme avait supprimé le plafond des dons d'entreprises.
  Le 15 février 2024, la Cour suprême indienne l'a déclaré inconstitutionnel à l'unanimité, notamment au nom du droit à l'information et du risque de contreparties, et a ordonné la publication des achats.
- **Source** : [Al Jazeera](https://www.aljazeera.com/news/2024/2/15/indias-supreme-court-scraps-electoral-bonds-calls-it-unconstitutional), [Jurist](https://www.jurist.org/news/2024/02/india-supreme-court-strikes-down-electoral-bonds-scheme).
- **Statut** : jugé ; la décision porte sur le dispositif, pas sur un donateur.
- **Mécanique** : décret « Financement politique » : Dons publics (vertueux, Cohésion +3) ou Dons anonymes (prédateur : +2 Cr/s, vos décrets sont cachés à l'adversaire, Dossier +1 par minute).
  Si votre propre Justice est indépendante, la « Cour suprême » annule le décret au bout de 6 minutes et publie la liste : Cohésion -8.
  C'est le seul cas où le contre-pouvoir frappe son propre gouvernement, et c'est voulu : la Justice indépendante protège la société, pas le joueur.

#### 26. Fuites et sabotage (delta du Niger, 2004-2021)

- **Faits** : le 29 janvier 2021, la cour d'appel de La Haye a jugé la filiale nigériane de Shell responsable de fuites de pétrole à Oruma et Goi, l'entreprise n'ayant pas prouvé au-delà du doute raisonnable que ces fuites venaient d'un sabotage.
  La cour a aussi imposé à la maison mère une obligation de vigilance (installer un système de détection des fuites) ; l'affaire avait été portée par des agriculteurs nigérians et l'ONG Milieudefensie en 2008.
- **Source** : [cour d'appel de La Haye](https://www.rechtspraak.nl/organisatie-en-contact/organisatie/gerechtshoven/gerechtshof-den-haag/nieuws/2021/01/shell-nigeria-liable-for-oil-spills-in-nigeria), [Al Jazeera](https://www.aljazeera.com/news/2021/1/31/nigerian-farmers-hail-shell-ruling-but-future-remains-uncertain).
- **Statut** : jugé ; Shell maintient la thèse du sabotage.
- **Mécanique** : sous Dérégulation, chaque centrale thermique fait perdre 30 % aux Fermes dans un rayon de 6 (fuites).
  Quand une Ferme est touchée, option « Invoquer le sabotage » : aucun coût immédiat, mais si une Justice indépendante existe sur la carte, une indemnisation de 300 Cr est exigée 15 minutes plus tard, avec intérêts.
  Le délai de 15 minutes est la satire : 13 ans de procédure réelle.

#### 27. Caisse noire (fonds Abacha, 1993-2017)

- **Faits** : des centaines de millions de dollars détournés sous la dictature de Sani Abacha (décédé en 1998) ont été bloqués en Suisse puis restitués au Nigeria en plusieurs étapes.
  En décembre 2017, le Nigeria, la Suisse et la Banque mondiale ont signé un accord pour restituer environ 321 millions de dollars, sous surveillance de la Banque mondiale, affectés au programme national de filets sociaux.
- **Source** : [Banque mondiale](https://www.worldbank.org/en/news/factsheet/2017/12/04/world-bank-monitoring-of-repatriated-abacha-funds), [Conseil fédéral suisse](https://www.admin.ch/gov/en/start/documentation/media-releases.msg-id-69088.html).
- **Statut** : confiscation et restitution établies ; personne décédée, citée ici seulement parce que les fonds portent son nom officiellement.
- **Mécanique** : décret « Caisse noire » : 1 Cr/s quitte votre trésor vers un compte offshore inutilisable, mais votre génie et vos dirigeants (abstraits) sont « motivés » : Cohésion des élites, soit +10 % de vitesse de production.
  Si vous adoptez plus tard la Justice indépendante, l'argent revient, mais seulement utilisable pour des bâtiments ou technologies vertueux (la restitution est surveillée).

#### 28. Séisme et vague (Fukushima Daiichi, 2011)

- **Faits** : la commission d'enquête indépendante du Parlement japonais a conclu en juillet 2012 que l'accident de la centrale de Fukushima Daiichi était « un désastre profondément causé par l'homme, qui aurait pu et dû être prévu et évité ».
  Elle l'attribue à une collusion entre le gouvernement, les autorités de sûreté et l'exploitant TEPCO.
- **Source** : [Al Jazeera](https://www.aljazeera.com/news/2012/7/5/japan-says-fukushima-disaster-was-man-made), [World Nuclear News](https://world-nuclear-news.org/articles/fukushima-a-disaster-made-in-japan).
- **Statut** : rapport parlementaire officiel.
- **Mécanique** : sous Autocertification, toute centrale (thermique, fusion, puis nucléaire avec la France) peut être frappée par « Séisme et vague » (1 % par 3 minutes) : détruite, zone inconstructible 5 minutes, Cohésion -10 ; avec une Agence indépendante, la centrale perd seulement 50 % de ses PV.
  La phrase du rapport officiel peut servir de citation d'écran de chargement, avec sa source.

#### 29. Label vert (fonds de DWS, 2018-2023)

- **Faits** : en septembre 2023, la SEC a sanctionné le gestionnaire d'actifs DWS, filiale de Deutsche Bank, de 19 millions de dollars pour des déclarations trompeuses sur l'intégration de critères environnementaux et sociaux dans ses investissements, la plus forte sanction de ce type à l'époque.
  DWS se présentait comme ayant ces critères « dans son ADN » alors que ses équipes ne suivaient pas systématiquement ces processus ; l'entreprise n'a ni reconnu ni nié les faits.
- **Source** : [Banking Dive](https://www.bankingdive.com/news/deutsche-dws-25-million-esg-aml-penalty-sec-fixler-hoops-wohrmann-misstatement-goldman-bny/694709/), [HSF Kramer](https://www.hsfkramer.com/en_US/insights/2023-10/Investment-Adviser-Settles-SEC-Enforcement-Action-Concerning-Alleged-Misstatements-Regarding-ESG-Investment-Process).
- **Statut** : règlement sans reconnaissance des faits.
- **Mécanique** : action « Label vert » (150 Cr) : 20 % de vos MW fossiles comptent comme renouvelables pour la voie Transition du Projet planétaire (le seuil de 70 %), Dossier +2 par minute.
  Scandale propre : label retiré, et si le Projet est en cours, son coût passe à celui de la voie Puissance (différence à payer, sinon pause).
  C'est le cas qui touche directement la condition de victoire, donc le plus tentant.

#### 30. Logiciel espion (Pegasus, 2019-2025)

- **Faits** : en mai 2025, un jury fédéral californien a condamné l'éditeur israélien NSO Group à verser environ 168 millions de dollars à WhatsApp, après qu'un juge a établi que son logiciel Pegasus avait servi à attaquer environ 1 400 téléphones via les serveurs de la messagerie.
  C'est le premier verdict de jury contre un vendeur de logiciel espion commercial aux États-Unis ; NSO a annoncé faire appel.
- **Source** : [TechCrunch](https://techcrunch.com/2025/05/06/nso-group-must-pay-more-than-167-million-in-damages-to-whatsapp-for-spyware-campaign), [Jurist](https://www.jurist.org/news/2025/05/us-jury-orders-nso-group-to-pay-whatsapp-168m-in-damages-over-spyware-use/).
- **Statut** : jugé en première instance, appel annoncé.
- **Mécanique** : achat « Logiciel espion » (200 Cr) auprès d'un vendeur neutre : vous voyez les recherches et décrets de l'adversaire pendant 5 minutes, Dossier +10.
  Scandale propre : vous versez 200 Cr de dommages à l'adversaire, seul scandale qui transfère de l'argent à l'autre joueur.

## 3. Le système de scandales

### 3.1 Le principe

Chaque joueur a une jauge **Dossier** (de 0 à 100), propre et cachée à l'adversaire sauf par l'espionnage.
Les choix prédateurs la remplissent ; elle ne fait rien tant qu'elle ne déborde pas.
Régulièrement, la simulation tire au sort si une affaire sort : plus le Dossier est gros, plus c'est probable.
Quand un scandale éclate, il coûte de la Cohésion d'un coup, des Crédits, parfois un génie, puis le Dossier retombe en partie.
Les contre-pouvoirs (presse, justice, régulation) changent **quand** et **combien** les affaires sortent : ils protègent la société en faisant sortir les affaires tôt et petites, et gênent celui qui triche.

C'est le relais manquant entre les décrets existants et la Cohésion : aujourd'hui, un décret prédateur coûte une Cohésion cible prévisible ; avec le Dossier, il coûte aussi un risque, que le joueur peut gérer, cacher ou subir.

### 3.2 Ce qui remplit le Dossier

| Source | Dossier | Cas |
| --- | --- | --- |
| Paradis fiscal (existant) | +2 par minute | 8, 9 |
| Dérégulation (existant) | +1.5 par minute | 10, 15 |
| Fracturation hydraulique (existant) | +1 par minute | 2 |
| Engrais de synthèse avancés (existant) | +1 par minute | 11, 18 |
| Génie américain actuel, trait Ego (existant) | +0.5 par minute | section 4 |
| Autocertification, Croissance à crédit, Dons anonymes, Surveillance de masse (nouveaux) | +1 à +1.5 par minute | 4, 5, 14, 25 |
| Actions ponctuelles (Permis express, Commission occulte, Fichier d'influence, Logiciel espion, contrats) | +3 à +30 d'un coup | 3, 12, 17, 19, 22, 30 |

Les sources vertueuses ou neutres ne remplissent rien, et le statu quo non plus.
Un joueur entièrement prédateur sur les décrets existants (Paradis fiscal, Dérégulation, Fracturation) gagne environ 4.5 points par minute.

### 3.3 Quand l'affaire sort

- Toutes les 30 s de jeu, chance d'éclatement de **Dossier / 2 %** (un Dossier à 20 donne 10 % par tirage, soit un scandale toutes les 5 minutes en moyenne), multipliée par le décret Médias (3.5).
- Le tirage passe par `DetRandom`, avec un ordre fixe des joueurs : c'est déterministe et compatible lockstep.
- Le scandale qui sort est celui de la plus grosse source active (Paradis fiscal donne « Évasion fiscale », Dérégulation « Accident du travail »), avec son effet propre s'il en a un dans le catalogue, et son titre satirique.
- Bombes à retardement (cas 6, 16, 20) : elles ignorent le tirage et éclatent à date fixe, visible dans le panneau Dossier.

### 3.4 Ce que coûte un scandale

| Effet | Valeur de départ | Pourquoi |
| --- | --- | --- |
| Choc de Cohésion | -(5 + Dossier / 5), au plus -25, appliqué à la Cohésion **actuelle** (pas à la cible) | Le système existant fait remonter la Cohésion vers sa cible à 5 points par minute : le choc est brutal puis se résorbe tout seul, sans nouveau mécanisme de durée |
| Amende | 50 + 5 x Dossier Crédits, plafonnée au stock (pas de dette) | Environ 1 minute de revenus du Paradis fiscal pour un Dossier à 20 : c'est voulu, l'amende réelle est rarement dissuasive |
| Dossier après | Divisé par 3 (« on paie, on oublie »), remis à 0 avec Justice indépendante | Les affaires étouffées reviennent ; les affaires jugées sont closes |
| Génie | En disgrâce 90 s (bonus suspendu) si le scandale vient d'une source liée à son trait | Relie le scandale au génie, comme demandé |

Un choc qui fait passer la Cohésion sous 30 déclenche les grèves existantes : c'est là que le scandale mord vraiment.
Un scandale ne détruit jamais le Centre de gouvernement ni le Centre spatial et ne tue aucune unité militaire, pour qu'un tirage ne décide pas d'une partie ; les grèves qu'il provoque peuvent mettre en pause le Projet planétaire, comme aujourd'hui.

### 3.5 Les contre-pouvoirs

Deux nouveaux décrets, sur le modèle à trois états des décrets existants (statu quo, vertueux, prédateur).

| Décret | Statu quo | Vertueux | Prédateur |
| --- | --- | --- | --- |
| **Médias** | Rien | Presse libre : tirages x2, choc et amende x0.5, Cohésion cible +3 | Médias aux ordres : tirages x0.25, choc x1.5, Cohésion cible +5 (« tout va très bien »), et scandale garanti dès que le Dossier atteint 60 (fuite à l'étranger) |
| **Justice** | Rien | Justice indépendante : après un scandale, Dossier remis à 0 ; amende x1.5 ; active les cas 9, 20, 25, 26 et 27 | Justice sous tutelle : le Dossier ne retombe qu'à la moitié après un scandale, mais une action « Amnistie » (300 Cr, une fois par partie) le remet à 0 |

Et le décret Régulation du cas 5 (Agence indépendante ou Autocertification), qui pilote les catastrophes industrielles.

La Presse libre est le cœur de la thèse : elle ne rend pas le tricheur plus honnête, elle fait sortir les affaires tant qu'elles sont petites, et la société en sort plus solide.
Les Médias aux ordres sont réellement tentants (plus de Cohésion tout de suite, beaucoup moins de scandales), et c'est ce qui en fait une vraie critique : l'étouffement repousse la facture et la grossit, et l'événement mondial « Fuite massive » (cas 8) rappelle qu'on ne tient pas la presse des autres.

### 3.6 Réagir à un scandale (phase 3)

Quand un scandale éclate, une notification propose trois réponses, avec un choix par défaut au bout de 15 s pour ne pas bloquer un RTS :

- **Excuses et réforme** : choc divisé par deux, mais le décret source repasse au statu quo et ne peut pas être reposé avant 3 minutes.
- **Démentir** (par défaut) : effets normaux ; 30 % de chance de « rebondissement » 3 minutes plus tard, au même coût.
- **Bouc émissaire** : pas de choc de Cohésion, mais le génie part en disgrâce 3 minutes et le Dossier ne baisse pas.

Le choix passe par une `Command` (comme tous les ordres du joueur), pour rester compatible avec le lockstep et les replays.

### 3.7 Équilibrage : une pourriture doit pouvoir gagner

Objectif mesurable en headless (`src/Headless`, profils `virtuous` et `predator`) :

- À 10 minutes, le prédateur garde au moins +25 % d'économie sur le vertueux (aujourd'hui environ +35 % selon le rapport âge 1) : les scandales ne mordent pas avant le premier.
- Sur des parties de 20 à 30 minutes, le taux de victoire du prédateur reste entre 40 et 60 %.
- Le coût moyen des scandales sur une partie ne dépasse pas 30 % du gain total des décrets prédateurs.

Ordre de grandeur attendu : prédateur complet, Dossier à 20 vers la minute 5, premier scandale vers les minutes 7 à 10, puis un tous les 4 à 5 minutes, soit 3 à 4 scandales en 25 minutes.
Coût : environ 600 à 900 Cr d'amendes et 40 à 60 points de chocs de Cohésion étalés, face à environ 3 750 Cr rapportés par le seul Paradis fiscal sur 25 minutes (2.5 Cr/s), sans compter les Centres d'affaires +25 %.
Le prédateur reste donc gagnant en Crédits ; ce qu'il risque, c'est la grève au mauvais moment.

Leviers si le prédateur devient trop faible : baisser le choc (5 + Dossier / 6), ralentir le Dossier du Paradis fiscal, ou rendre les Médias aux ordres plus efficaces (x0.2).
Leviers si les scandales ne se sentent pas : choc minimal 8, amende minimale 100.
L'IA prédatrice doit jouer les Médias aux ordres et la Justice sous tutelle, et l'IA vertueuse la Presse libre : c'est ce qui rend le contraste lisible dans les matchs headless.
Le headless doit afficher, par joueur, le nombre de scandales, le Dossier maximal et le coût total, pour mesurer tout ça.

### 3.8 Le ton à l'écran

- Chaque scandale est un bandeau de journal avec un titre satirique sur le pouvoir, puis une ligne factuelle de ses effets.
- Exemples : « Le ministre découvre l'existence de son propre compte offshore » ; « L'entreprise regrette profondément d'avoir été découverte » ; « Amende record : 11 minutes de chiffre d'affaires ».
- La fin de partie affiche une **revue de presse** des scandales du joueur, ce qui donne le texte satirique de fin de partie demandé au GDD (point 5 des points à trancher) : un vainqueur prédateur gagne, et la revue de presse raconte comment.

## 4. Personnalités par nation

### 4.1 Pourquoi on ne nomme pas les personnes vivantes

- **Le droit** (synthèse de la section 2.4 du document nations, qui fait foi) : dès qu'un jeu est diffusé publiquement, même gratuitement, le droit à l'image français (article 9 du Code civil) et le *right of publicity* américain s'appliquent.
  Le nom parodique transparent (« Etton Musk ») garde le risque de reconnaissance (Hart v. Electronic Arts) sans la protection d'un vrai archétype ; la recommandation est un archétype avec un nom inventé non trompeur, et un avis d'avocat avant la vente.
- **La diffamation**, en plus du droit à l'image : un génie dont le « travers » prête à une personne réelle un comportement non jugé est exactement ce que ce document s'interdit.
- **Le design** : la critique de ce jeu est systémique.
  Dans le cas Purdue, l'entreprise a plaidé coupable et aucun individu n'a été poursuivi ; dans le cas Grenfell, le rapport accuse des fabricants, des autorités et un gouvernement.
  Mettre un visage célèbre sur un mécanisme ramène la critique à une personne et laisse le système tranquille.
- **La durée** : une personne vivante change d'image, de poste ou de camp ; un archétype vieillit bien.
- **L'équité** : un archétype « Magnat des fusées » existe dans toutes les nations, ce qui rend la satire symétrique.

**Décision d'Hugo (2026-12-07), qui remplace la recommandation ci-dessus** : les génies inspirés d'une personne réelle portent son vrai nom légèrement déformé, deux ou trois lettres changées, reconnaissable par tous (« Etton Musk »), et les entreprises des scandales sont parodiées de la même façon (« Votalwagen »).
Le risque juridique ci-dessus reste vrai et est accepté pour l'instant ; avis d'avocat avant toute diffusion.
`src/Sim/Content/RealWorldNames.cs` porte aujourd'hui Etton Musk et Wang Chouanfou ; la table complète est dans `rapport-noms-parodiques.md`.

### 4.2 Trois génies-archétypes par nation

Chaque génie a un **bonus** (sa raison d'être) et un **travers** satirique qui alimente le Dossier ou coûte quelque chose : c'est ce qui relie les génies au système de scandales.
Quand le rôle renvoie à une personne réelle connue, le génie porte son nom déformé selon la règle d'Hugo ; quand il n'y a pas de figure unique reconnaissable (barrages, trains rapides, biocarburants, fintech, solaire hors réseau, lanceuse d'alerte), le nom inventé reste.
Un travers rattaché à une vraie personne ne doit lui prêter aucun comportement non établi : les travers à revoir sont signalés dans `rapport-noms-parodiques.md`.
Les chiffres sont des points de départ cohérents avec les deux génies existants (accueil 250 à 300 Cr, bonus de 15 à 25 %).

**États-Unis**

| Génie | Profil d'inspiration (rôle) | Bonus | Travers satirique |
| --- | --- | --- | --- |
| Etton Musk, le Magnat des fusées | Entrepreneurs privés du spatial et des constellations de satellites | Effet actuel du génie américain (lancements -25 %, Constellation Halo) | Ego : Cohésion -5, Dossier +0.5 par minute ; une fois par partie, « Message de minuit » : Cohésion ±5 au hasard |
| Katalyn Karikko, la Chercheuse en vaccins | Chercheuses des vaccins à ARN messager | Immunise contre l'événement Épidémie, population max +10 % | « Le brevet appartient au laboratoire » : son bonus coûte 0.5 Cr/s de licence tant que vous n'avez pas l'Impôt progressif |
| Marc Zuckerburg, le Prophète du réseau social | Fondateurs de plateformes sociales | Cohésion cible +5, voit la Cohésion de l'adversaire | « Le produit, c'est vous » : Dossier +1.5 par minute, et ses scandales sont ceux de son entreprise, Facebouc (cas 7), jamais les siens |

**Chine**

| Génie | Profil d'inspiration (rôle) | Bonus | Travers satirique |
| --- | --- | --- | --- |
| Wang Chouanfou, le Roi des batteries | Bâtisseurs de l'industrie des batteries et du véhicule électrique | Effet actuel du génie chinois (parcs solaires +25 % de MW, véhicules -30 % de consommation) | « Surcapacité » : chaque parc au-delà de 6 rapporte 25 % de moins (prix cassés) |
| Gao Dabei, l'Ingénieur des grands barrages | Ingénieurs des grands ouvrages hydroélectriques | Débloque le Barrage (énergie sans émission, +60 MW) | « Déplacement de population » : chaque barrage, Cohésion -5 et une ferme proche disparaît |
| Su Tiegui, l'Architecte des trains rapides | Bâtisseurs des lignes à grande vitesse | Ouvriers et unités +15 % de vitesse de déplacement, construction +10 % | « Chantier du siècle » : sans Justice indépendante, Dossier +1 par minute (les grands chantiers attirent les commissions) |

**France**

| Génie | Profil d'inspiration (rôle) | Bonus | Travers satirique |
| --- | --- | --- | --- |
| Bernhard Bigaut, le Physicien des réacteurs | Physiciens de la fusion et des réacteurs | Fusion compacte -40 % de coût et de durée | « Mégaprojet international » : chaque Centrale à fusion coûte +20 % et prend 30 s de plus, la facture des partenaires (vise le projet, pas l'homme nommé pour le redresser) |
| Tomas Picketty, l'Économiste redistributeur | Économistes des inégalités | Impôt progressif +50 % d'effet | « Exil fiscal » : tant que l'adversaire a le Paradis fiscal, vous perdez 0.5 Cr/s à son profit |
| Paul Beaucuse, le Chef étoilé ambassadeur | Chefs cuisiniers ambassadeurs de la gastronomie | Les villes neutres se rallient 25 % plus vite | « Dîner d'État » : 30 Nourriture par minute |

**Inde**

| Génie | Profil d'inspiration (rôle) | Bonus | Travers satirique |
| --- | --- | --- | --- |
| Srinivassa Ramanoujan, le Mathématicien prodige | Mathématiciens et ingénieurs de la recherche | Recherche +20 % | « Fuite des cerveaux » : si votre Cohésion passe sous 50, 10 % de chance par minute qu'il parte chez l'adversaire |
| Nandan Nilekhany, l'Architecte de l'identité numérique | Architectes des grandes infrastructures d'identité numérique | Crédits de taxe +15 %, ouvriers -10 % de coût | « Une base, mille usages » : Dossier +1 par minute, et ses scandales sont des fuites de données de l'agence d'identité, jamais de son fait (cohésion -10) |
| Ritou Karidal, l'Ingénieure spatiale low-cost | Ingénieurs des programmes spatiaux frugaux | Lancements -40 % | « Moins cher qu'un film de science-fiction » : 10 % de chance qu'un lancement échoue (coût perdu, pas de satellite) |

**Brésil**

| Génie | Profil d'inspiration (rôle) | Bonus | Travers satirique |
| --- | --- | --- | --- |
| Marina Selvah, l'Écologue des forêts | Défenseurs de l'Amazonie | Forêts protégées : -0.02 °C par minute et +1 Cr/s chacune | « Menacée » : si vous choisissez l'Extractivisme, elle part en exil avec un message |
| Bento Etanol, l'Ingénieur des biocarburants | Ingénieurs des biocarburants | Véhicules sans consommation de MW | « Le réservoir ou l'assiette » : Fermes -10 % |
| Pélè, la Star du football diplomate | Footballeurs devenus ambassadeurs | Cohésion cible +8, villes neutres +25 % de ralliement | « Transfert record » : coût d'accueil doublé (travers changé : l'ancien, « Droits à l'image offshore », prêtait une évasion fiscale à une personne réelle) |

**Nigeria**

| Génie | Profil d'inspiration (rôle) | Bonus | Travers satirique |
| --- | --- | --- | --- |
| Adaeze Okoro, l'Entrepreneuse de la fintech | Fondatrices de fintech africaines | Crédits +15 %, commerce +20 % | « Hypercroissance » : une fois par partie, une « levée de fonds » double ses bonus 3 minutes puis les annule 3 minutes |
| Kunlé Affolayan, le Cinéaste de Nollywood | Réalisateurs du cinéma nigérian | Cohésion cible +5, Réputation +10 | « Tournage express » : ses bonus sautent pendant 60 s à chaque grève (le tournage s'arrête) |
| Emeka Sol, l'Ingénieur solaire hors réseau | Ingénieurs du solaire décentralisé | Parcs solaires constructibles partout sans câblage, +10 % de MW | Aucun travers chiffré ; satire dans le ton : « Il a électrifié 3 villages pendant que le ministère imprimait le plan national » |

**Génie universel, tirable par toutes les nations**

| Génie | Profil d'inspiration (rôle) | Bonus | Travers satirique |
| --- | --- | --- | --- |
| Cassandre Fuite, la Lanceuse d'alerte | Lanceurs d'alerte des cas 4, 8 et 20 | Révèle le Dossier de l'adversaire ; une fois, peut faire éclater un scandale chez lui si son Dossier dépasse 30 | Elle révèle aussi le vôtre : si votre Dossier dépasse 30, elle démissionne et votre scandale éclate |

C'est la pièce qui rend les contre-pouvoirs jouables offensivement, et la seule figure dont le travers est l'honnêteté.

### 4.3 Ce qui reste possible avec des personnes réelles

- **Figures historiques décédées** : possibles en France, où le droit à l'image ne survit pas au décès.
  Aux États-Unis, plusieurs États protègent l'image des personnes décédées pendant des décennies (le document nations cite 70 ans en Californie, de mémoire, à vérifier), et certaines successions (Einstein) gèrent activement leur image sous licence.
  Prudence pour les personnes mortes récemment (par exemple Wangari Maathai, décédée en 2011, qui inspire un génie kényan du rapport âge 1) : une fondation ou des héritiers peuvent réagir même sans droit d'agir.
- **Événements réels sans coupable individuel** : c'est la règle de tout le catalogue ; on nomme l'entreprise ou l'institution jugée dans le Codex, sous son nom parodié (décision d'Hugo du 2026-12-07), jamais un dirigeant vivant.
  Même une personne définitivement condamnée n'apporte rien au jeu que l'organisation n'apporte déjà.
- **Citations publiques sourcées** : la courte citation d'un rapport officiel ou d'une décision de justice (la phrase de la commission Fukushima, le « dans son ADN » reproché à DWS par la SEC) est la façon la plus sûre de faire entrer le réel dans le jeu, avec la source à côté.
  Citer un discours d'une personnalité vivante est juridiquement plus délicat (décontextualisation, droit de courte citation) : à faire valider, et à éviter dans le doute.
- **Personnages réels en arrière-plan d'un journal** : non, même flous ; un titre de journal fictif suffit.

### 4.4 Le Codex « Inspiré de faits réels »

- Il nomme les organisations sous leur nom parodié (« Votalwagen », table dans `rapport-noms-parodiques.md`) et les décisions, avec la date et le lien, dans la forme des fiches de la section 2.3.
- Il distingue toujours jugé, négocié et documenté (la ligne Statut).
- Il doit être relu par un avocat avant diffusion : nommer une entreprise réelle dans un jeu commercial reste un risque distinct (marque, dénigrement), même quand le fait est jugé.
  Repli si l'avocat le déconseille : garder les événements avec leurs noms fictifs et ne publier les sources que dans un document hors du jeu (site, livret).

## 5. Ordre d'implémentation

### Étape 1 : le Dossier sur l'existant (rapide, une fusion)

Tout repose sur les décrets et technologies déjà en jeu, donc pas de nouveau contenu à dessiner.

- Ajouter une `Stat` `ScandalRisk` (en centièmes de point par minute) dans `SystemDefs.cs`, et l'attacher aux options prédatrices existantes : Paradis fiscal, Dérégulation, Fracturation, Engrais, trait Ego du génie américain.
- Un système `Simulation.Scandals.cs` : accumulation du Dossier par joueur (entier, pas de flottant), tirage toutes les 30 s via `DetRandom`, choc appliqué à la Cohésion actuelle, amende, réduction du Dossier.
- Un titre satirique par source (5 titres) et un bandeau dans le client.
- Un test de scénario dans `src/Sim.Tests` (un joueur sous Paradis fiscal finit par avoir un scandale à graine fixe ; un joueur vertueux n'en a jamais) et le test de déterminisme existant inchangé.
- Le compteur de scandales dans la sortie headless, puis une série de matchs `--profiles virtuous,predator` pour vérifier les objectifs de 3.7.

### Étape 2 : contre-pouvoirs et décrets tirés des cas (données)

- Décrets Médias, Justice et Régulation (section 3.5 et cas 5) : ce sont des `DecreeDef` comme les deux existants, avec des modificateurs nouveaux (`ScandalChance`, `ScandalSeverity`).
- Décrets et technologies du catalogue qui ne demandent que des modificateurs : Croissance à crédit (14), Financement politique (25), Calibrage optimisé (1), Additif protéiné (11), Coupe-faim remboursé (16), Caisse noire (27).
- Bombes à retardement (6, 16, 20) : un champ « scandale garanti dans N secondes » sur le joueur.
- Noms des génies : fait le 2026-12-07 selon la règle d'Hugo (Etton Musk, Wang Chouanfou), voir `rapport-noms-parodiques.md`.

### Étape 3 : événements conditionnels (nouveau système)

- Une `EventDef` dans le contenu : condition (décrets actifs, bâtiments, palier climatique), probabilité par période, effet, titre et fiche Codex.
  Elle porte les catastrophes (2, 10, 12, 21, 23, 28), les contrats tentants (3, 6) et l'événement mondial Fuite massive (8).
- Les réponses au scandale (section 3.6), qui demandent une nouvelle `Command` et un choix par défaut déterministe.
- Les actions ponctuelles (Permis express, Commission occulte, Fichier d'influence, Label vert, Logiciel espion), qui demandent aussi des commandes.
- Le Codex dans le client, après relecture juridique (4.4).

### Étape 4 : avec les systèmes prévus de l'âge 1 complet

- Ce qui dépend des villes neutres et du commerce : Commission occulte (22), Accord fiscal sur mesure (9), embargo (11), ralliement des génies.
- Ce qui dépend du multi-génies (tirage 1 parmi 3, plusieurs génies par nation) : les 18 génies de la section 4.2 et la Lanceuse d'alerte.
- Ce qui dépend de l'unité cyber et de la Surveillance de masse (4, 30).
- La pollution conservée à l'âge suivant (18), avec la carte gigogne.
- La revue de presse de fin de partie (3.8).

### Points à trancher par Hugo

1. **Codex avec noms réels d'entreprises ou seulement des noms fictifs en jeu** : tranché par Hugo le 2026-12-07, les entreprises sont parodiées comme les génies (« Votalwagen ») ; les liens vers les sources, qui portent les vrais noms, restent à valider (4.4).
2. **Dossier visible ou caché pour l'adversaire** : caché rend l'espionnage et la Lanceuse d'alerte intéressants ; visible rend le jeu plus lisible.
3. **Cas les plus graves** (Rana Plaza, Grenfell, Brumadinho, sous-traitant électronique, Lafarge) : les garder en événements sobres, ou les réserver au Codex sans mécanique, si le mélange avec un RTS semble déplacé en playtest.

## Sources

Toutes les sources des cas sont dans leur fiche (section 2.3).
Sources sur les jeux, vérifiées : [Phone Story retiré par Apple, TechCrunch](https://techcrunch.com/2011/09/13/iphone-banned-apps-phone-story), [Ubisoft et la politique, PC Gamer](https://www.pcgamer.com/ubisoft-executive-says-its-games-are-not-political), [GamesRadar](https://www.gamesradar.com/ubisoft-massive-coo-we-cannot-be-openly-political-in-our-games-because-its-bad-for-business).
Sources juridiques sur les personnes réelles : voir la section Sources de `design-nations-genies-ethique.md`.
