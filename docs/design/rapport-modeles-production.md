# Rapport : modèles 3D de la famille Production (énergie et ressources)

Session du 7 décembre 2026.
Branche `worktree-agent-ab59a05873375aaba`, commits en fin de document.

## Ce qui a été fait

Les cinq bâtiments de la famille sont refaits avec le pipeline Blender de l'ouvrier : un script par modèle dans `art/models/`, un `.glb` dans `game/assets/models/`, un fichier C# par modèle dans `game/scripts/Render/Models/Production/`.
Les primitives C# d'avant, et le modèle provisoire de la centrale à fusion, sont remplacés.
Le registre (`ModelRegistry.cs`) n'a pas changé : les noms des `Spec` sont restés les mêmes.

![Les cinq modèles : gros plans et états de marche](captures/production-galerie.png)

| Bâtiment | Trait distinctif vu de dessus | Couleur d'équipe | Animation en marche | Triangles, matériaux |
| --- | --- | --- | --- | --- |
| Ferme (3x3) | Champs de blé et de légumes, silo, éolienne de pompage | Toit du hangar, coiffe du silo, girouette | Le rotor de l'éolienne tourne | 4 570, 12 |
| Mine (2x2) | Chevalement d'acier et sa molette face à la caméra | Chevalement entier, toit de la salle des machines, toit de la cage | Molette qui tourne, cage qui monte et descend, blocs de minerai sur le convoyeur | 2 812, 11 |
| Centrale thermique (3x3) | Deux tours de refroidissement noircies, haute cheminée | Toits de la chaufferie et de la salle des machines, bandeau de cheminée | Vapeur blanche des tours, épaisse fumée noire de la cheminée | 2 008, 10 |
| Parc solaire (3x3) | Quatre rangées de panneaux sur trackers | Cadre de chaque panneau, toit de l'onduleur, fanion | Les rangées s'inclinent lentement pour suivre le soleil (cycle de 16 s) | 2 800, 7 |
| Centrale à fusion (3x3) | Dôme nacré ceint d'un anneau de plasma violet strié de bobines | Couronne du dôme, capots des bobines, toit du bâtiment de service, halo de la flèche | Le plasma pulse (lumière et léger gonflement) | 3 470, 9 |

Tous respectent le budget de la charte (3x3 : 6 000 triangles et 14 matériaux au plus ; 2x2 : 4 000 et 12).

## Le contraste fossile contre propre

- La centrale thermique est grise, sale et industrielle : béton taché de suie, tas de charbon noir, fumée noire qui dérive au-dessus de la base.
- La centrale à fusion est nacrée, ronde et lumineuse : pas de fumée, un plasma violet rosé qui pulse doucement.
- Le plasma est violet rosé, la couleur réelle d'un plasma d'hydrogène, pour ne pas se confondre avec le bleu ou le rouge d'équipe.
- Le parc solaire est plat et calme, la ferme est la seule touche chaude (blé, foin, bois).

## Grève et chantier

Une base commune, `ProductionBuilding.cs`, porte le comportement partagé de la famille :

- pendant le chantier, le bâtiment sort de terre (comme avant) et rien ne tourne ;
- en marche, les pièces nommées s'animent ;
- en grève (`OnStrike`), les pièces ralentissent puis s'arrêtent en un peu plus d'une seconde, les fumées cessent, le plasma s'éteint presque et s'assombrit ;
- un bâtiment créé déjà à l'arrêt (chantier, grève) n'affiche aucune fumée résiduelle.

La galerie montre, pour chaque bâtiment, trois états : « Chantier 40 % », « En marche » et « Grève ».

## En jeu

![Partie automatique à 7 min : ferme, centrale thermique et ouvriers](captures/production-en-jeu.png)

La ferme et la centrale thermique ont été vues en partie automatique (`--autostart --autoplay --fast 12 --sim-seconds 420 --zoom 20`) : lisibles, à la bonne échelle, avec les ouvriers dans les champs et la fumée noire qui passe au-dessus de la base.
La mine, le parc solaire et la centrale à fusion n'apparaissent pas côté joueur dans les parties automatiques testées : le bot du joueur bleu construit des centrales thermiques, et la fusion arrive tard.
Ils ont été vérifiés dans la galerie, à la caméra et à l'échelle de jeu (`--gallery <clé>`, `--gallery lineup`).

## Modifications des fichiers partagés (additives)

- `art/lib/kit.py` : trois primitives nouvelles, sans toucher aux existantes.
  `lathe` (volume de révolution d'après un profil, avec `inside=True` pour la paroi intérieure d'une pièce ouverte), `torus` (anneau), `beam` (poutre, câble ou tapis entre deux points, section gardée à plat).
  Les fonctions existantes n'ont pas changé, donc l'ouvrier n'est pas affecté.
- `art/lib/palette.py` : `soot` et `pearl` en fin de section « construction », `coal` et `hay` en fin de section « nature et ressources », une section `plasma`.
  Aucune n'est utilisée par le C#, donc `Palette.cs` n'a pas changé.
- Rien dans `Models/Core/` : la base `ProductionBuilding` vit dans le dossier de la famille.

## Vérifications

- `dotnet build Kardashev.slnx` : 0 avertissement, 0 erreur.
- `dotnet test Kardashev.slnx` : 56 tests de simulation réussis (1 ignoré, déjà ignoré avant), 28 tests réseau réussis.
- `--selftest` : 45/45.
- Chaque planche (`--gallery <clé>` et `--anim`), le `lineup` et deux parties automatiques regardés image par image.

## Limites et suites possibles

- Les fumées restent les particules de `ModelKit.Smoke` (sphères non éclairées) : la fumée noire prend une teinte légèrement verdâtre sur l'herbe, à cause du mélange par transparence.
  Un shader de fumée éclairé améliorerait les deux centrales.
- Les reflets des panneaux solaires viennent seulement du matériau brillant et du ciel : pas de reflet du soleil marqué, faute de lumière qui suive la caméra.
- La silhouette du parc solaire reste plate (seul le mât météo dépasse) : c'est la nature d'un parc solaire, la lecture se fait par les rangées et les cadres d'équipe.
- Le rotor de l'éolienne de la ferme est petit à la distance de jeu : l'animation se voit surtout de près.
- `docs/design/direction-artistique.md` dit encore que `fusion` n'a pas de modèle (boîte provisoire) : ce document partagé n'a pas été modifié, la ligne est à mettre à jour par l'intégrateur.
- Pas de revue adverse par un sous-agent dans cette session.

## Branche et commits

Branche `worktree-agent-ab59a05873375aaba`, commits locaux non poussés : `4960db9` (les cinq modèles, la base commune et les ajouts à `art/lib`), puis ce rapport.
