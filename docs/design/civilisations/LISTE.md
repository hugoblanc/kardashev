# Liste proposée des civilisations

Dix civilisations, dont les deux réalisées (États-Unis, Chine), réparties sur les cinq continents.
Chacune se conçoit avec `GABARIT.md` dans un document `<clé>.md`, puis se réalise dans `GameContent.Nation.<Clé>.cs`.
Les six premières reprennent les nations de `docs/design/design-nations-genies-ethique.md` (section 1.1), recadrées par le gabarit : un bonus borné, une unité propre par âge dont une à la Base militaire, un profil d'IA.
Les noms d'unités sont des propositions de travail, à confirmer par l'agent de chaque nation.

| # | Nation (clé) | Région | Identité en une phrase | Pourquoi elle se joue différemment | Unité propre de la Base militaire, âge 1 (idée) | État |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | États-Unis (`usa`) | Amérique du Nord | Puissance de feu et course à l'espace : peu de soldats, chers et solides, et la recherche la plus rapide. | La seule nation sans Fantassin commun : chaque soldat compte, et la recherche rapide pousse vers l'orbite. | Marine, à la place du Fantassin. | Réalisée |
| 2 | Chine (`china`) | Asie de l'Est | Bâtisseur électrique : chantiers rapides, énergie abondante, et une infanterie lourde qui tient tête aux blindés. | Ses chantiers rapides et ses batteries mènent au Projet planétaire par l'énergie ; son infanterie contre les blindés change la composition adverse. | Exosoldat, en plus du Fantassin. | Réalisée |
| 3 | France (`france`) | Europe de l'Ouest | État stratège du nucléaire : une énergie propre et massive, et une Cohésion qui se défend. | Elle peut viser la voie propre du Projet sans sacrifier la production ; ses grèves sont son risque assumé. | Légionnaire ou chasseur alpin : fantassin de terrain difficile, en plus du Fantassin. | À concevoir |
| 4 | Inde (`india`) | Asie du Sud | Innovation frugale : beaucoup d'ouvriers bon marché et des technologies moins chères. | La nation du nombre : une économie large tôt, une armée de masse plutôt que d'élite. | Fantassin de montagne bon marché, à la place du Fantassin. | À concevoir |
| 5 | Brésil (`brazil`) | Amérique du Sud | Agro-puissance et biodiversité : nourriture abondante et un Climat qui tient. | Joue l'éthique en force : bonus quand la planète va bien, tentation permanente de raser pour accélérer. | Commando de la forêt, éclaireur à pied, en plus du Fantassin. | À concevoir |
| 6 | Nigeria (`nigeria`) | Afrique de l'Ouest | Jeunesse et rattrapage : une population qui croît vite et des sauts technologiques. | Commence en retard d'infrastructure et saute des étapes : un tempo unique, lent puis brutal. | Brigade de chantier, ouvrier armé léger qui construit et répare, en plus du Fantassin. | À concevoir |
| 7 | Japon (`japan`) | Asie de l'Est | Robotique et précision : des unités chères, très efficaces, et des bâtiments résistants aux catastrophes. | La nation des catastrophes maîtrisées : elle tire profit d'un Climat dégradé que les autres subissent. | Soldat en armure robotisée légère, à la place du Tireur d'élite. | À concevoir |
| 8 | Indonésie (`indonesia`) | Asie du Sud-Est | Archipel des ressources : des gisements riches et une flotte rapide. | Une économie de matériaux sans égale, qui doit les défendre partout ; forte en orbite par le nombre de Cargos. | Fusilier marin léger, rapide, en plus du Fantassin. | À concevoir |
| 9 | Mexique (`mexico`) | Amérique centrale | Industrie de sous-traitance : usines rapides à monter, production militaire bon marché. | Le maître du Complexe industriel : des véhicules moins chers et plus nombreux, une infanterie ordinaire. | Garde nationale, Fantassin moins cher et plus rapide à former, à la place du Fantassin. | À concevoir |
| 10 | Afrique du Sud (`south_africa`) | Afrique australe | Mines et énergie solaire : des matériaux en profondeur et un réseau propre bon marché. | Une nation de matériaux qui peut tenir la voie propre du Projet ; forte au milieu de partie. | Ranger des parcs nationaux, endurant et à longue vue, en plus du Fantassin. | À concevoir |

## Diversité

- Amériques : États-Unis, Mexique, Brésil.
- Europe : France.
- Afrique : Nigeria, Afrique du Sud.
- Asie : Chine, Inde, Japon, Indonésie.
- Styles : élite (États-Unis, Japon), nombre (Inde, Mexique), énergie (Chine, France, Afrique du Sud), éthique (Brésil), tempo (Nigeria), économie de matériaux (Indonésie).

## Questions pour Hugo (choix sensibles, non tranchés)

1. **Europe à une seule nation.** La France seule représente l'Europe ; l'Allemagne ou le Royaume-Uni seraient des candidats naturels, l'Union européenne une option (une institution se moque bien, mais ce n'est pas un pays).
   Faut-il remplacer l'Afrique du Sud ou l'Indonésie par une deuxième nation européenne ?
2. **Russie, Israël, Iran, pays en guerre active.** Exclus comme dans `design-nations-genies-ethique.md` : la satire y devient politique au premier degré.
   À confirmer.
3. **Japon et Chine.** Les deux sont en Asie de l'Est, avec une histoire militaire sensible entre eux ; leurs unités et génies doivent rester sur l'industrie et la technologie, jamais sur l'histoire.
   Garder le Japon, ou le remplacer par la Corée du Sud (même registre technologique) ?
4. **Unités qui évoquent des forces réelles.** « Marine », « Légionnaire », « Garde nationale » sont des noms d'institutions militaires existantes : l'humour vise l'institution, mais certains joueurs y liront une glorification.
   Faut-il des noms entièrement inventés (« Fusilier d'élite », « Volontaire étranger ») ?
5. **Inde et Pakistan, Chine et Taïwan.** Aucune des deux nations voisines n'est proposée, pour ne pas mettre une rivalité réelle sur la carte ; à confirmer.
6. **Le Mexique et la sous-traitance.** L'identité vise les grandes entreprises qui délocalisent, pas les gens ; le texte de la nation devra le dire clairement.
   À valider, ou préférer une identité énergétique (pétrole public, transition).
