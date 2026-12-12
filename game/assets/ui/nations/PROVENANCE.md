# Provenance des images des nations

Images de l'écran de choix de nation (`game/scripts/Ui/Menu/NationPicker.cs`), générées le 12/12/2026 avec l'outil MCP de génération d'images OpenAI.
Modèle : `gpt-image-2.5-sunburst`, qualité `high`.
Onze générations au total, sans reprise : dix illustrations et une planche de dix emblèmes.
Originaux en pleine taille dans `_sessions/2026-12-07-rts-futuriste-mvp/images-nations/` (hors dépôt).

Règles suivies : aucun portrait ni visage d'une personne réelle (les génies sont représentés par leur domaine), aucun logo ni marque, aucun drapeau reproduit tel quel (les emblèmes reprennent les couleurs du pays en médaillon stylisé), aucun symbole religieux, aucune caricature.
Style : celui de `docs/design/direction-artistique.md` (diorama low-poly, facettes plates biseautées, sans texture), dans les bleus de nuit du menu (`MenuStyle`), une seule couleur d'équipe (bleu) sur les gilets et les toits.

## Fichiers

| Fichier | Contenu | Traitement |
| --- | --- | --- |
| `<nation>.jpg` | Illustration de la nation, bandeau de la fiche | 1536 x 640 généré, réduit à 1200 x 500, JPEG qualité 84 (100 à 150 Ko) |
| `<nation>-embleme.png` | Emblème de la nation, liste et fiche | Découpé dans la planche (cercle détecté sur le bord, masque rond antialiasé), 192 x 192 avec transparence (60 Ko) |

## Prompts

### Illustration des États-Unis (génération, référence de style des neuf autres)

> Wide cinematic key art for a strategy video game nation selection screen, nation: United States, theme "private space race and research".
> Style: stylized low-poly 3D diorama, flat-shaded facets with small bevels catching the light, like painted miniature figurines, no textures, solid colours per material, soft ambient occlusion, filmic tonemapping, light bloom. Contemporary-to-near-future, credible objects, simplified shapes, not cartoonish.
> Scene: a coastal private spaceport at dusk seen from a high three-quarter camera; a tall reusable rocket lifting off from a concrete launch pad with a bright plume, a second booster landing upright on a barge offshore, a research campus of glass and concrete buildings in the foreground, a few tiny soldiers in olive uniforms with blue vests guarding the pad.
> Palette: deep night blues (#0a1122, #172b54) in the sky and shadows, cool chalk-white highlights, warm golden engine light as the only warm accent, one saturated team blue on vests and roof bands. Clean composition, horizon in the upper third, the left third calmer and darker so text can sit over it.
> Strictly no text, no letters, no logos, no flags, no brand markings, no recognizable real people or faces.

### Les neuf autres illustrations (édition, avec `usa.png` en référence)

Chaque prompt commence par le même paragraphe de style :

> Use the reference image only for its art style, camera, lighting and palette: the same stylized low-poly 3D diorama, flat-shaded bevelled facets, no textures, dusk light with deep night blues, chalk-white highlights, one warm accent, one saturated team blue on vests and roof bands, high three-quarter camera, the left third calmer and darker. Paint a completely new scene.

et finit par « Strictly no text, no letters, no logos, no flags, no brand markings, no recognizable real people or faces. »
Entre les deux, la nation, son thème et sa scène :

| Nation | Thème et scène |
| --- | --- |
| Chine | "electric builder: fast building sites, abundant energy, heavy infantry that stands up to armour". An immense field of solar panels and rows of grid battery containers stretching to hazy hills, a new district rising under many tower cranes working at once, high-voltage pylons glowing, a high-speed train on a viaduct, in the foreground two soldiers in bulky powered exoskeletons with blue chest plates standing guard beside a charging station. |
| Nigeria | "numbers and movement: a fast start on many cheap workers, a light army that raids everywhere". A lively growing coastal megacity on a lagoon at dusk, a big cement plant with silos and conveyor belts, busy building sites full of small workers in yellow hard hats, a market street lit by lamps, and on a red laterite road in the foreground a squad of riflemen on fast motorbikes with blue vests racing out, dust trailing behind them. Respectful, dignified, no caricature. |
| Russie | "rent and steamroller: abundant fossil energy, materials in bulk, a slow army that holds the line". Snowy taiga plain at dusk, a large gas and coal power plant with smoking chimneys and glowing windows, an open-pit mine with heavy trucks, a classic slender rocket with four strap-on boosters standing on a steppe launch pad far away, a frozen river with an icebreaker, in the foreground a solid line of infantry in winter olive coats with blue vests and grenade launchers behind sandbags. No emblems. |
| France | "the strategist state: dense clean nuclear electricity, strong social cohesion, a defence hardest near home". A nuclear power plant with four large hyperboloid cooling towers releasing white steam beside a wide river, a doughnut-shaped fusion research hall with a glowing plasma window, a tidy old town with slate roofs and a grand government building with a dome, snowy alpine peaks in the distance, in the foreground mountain riflemen in olive with blue vests and wide berets posted on a rocky ridge with long-range rifles. No real landmark like the Eiffel tower. |
| Inde | "numbers and endurance: an economy that grows fast on many workers, a large light army, data centres, fleets repaired rather than replaced". A dense modern tech city at dusk with glowing data-centre blocks and rooftop cooling units, large residential housing towers, telecom antenna masts, a busy road full of small workers in yellow hard hats building a new block, a satellite tracking dish, in the far sky a small repair spaceship docked to a frigate in orbit as a faint silhouette, in the foreground a large group of light infantry recruits in olive with blue vests marching in columns. Respectful, dignified, no caricature, no religious buildings or symbols. |
| Japon | "robotics and precision: an army that shoots from afar, buildings that withstand disasters". A precise robotic factory with glass walls where robot arms assemble humanoid androids, earthquake-resistant towers with visible cross bracing and dampers, a tidy harbour with a tsunami sea wall, terraced hills and a snow-capped volcano cone far away, in the foreground two slim faceless humanoid robot marksmen with blue chest plates kneeling on a rooftop with long precision rifles. |
| Brésil | "agro-power: farms that feed a numerous, mobile infantry hiding in the forests, a choice between the standing forest and the cleared one". A vast tropical rainforest canopy along a wide winding river, on one side neat green crop fields with irrigation pivots and a small ethanol plant, on the other side the intact forest, a modest equatorial rocket launch site on the coast far away, in the foreground jungle fighters in olive with blue vests crouching half hidden among large leaves at the forest edge. Respectful, no caricature, no famous statue. |
| Corée du Sud | "assembly-line yards: cheaper factories, an army that comes out faster, a fleet built in series". A gigantic shipyard at dusk with huge goliath gantry cranes, several identical large ships in dry docks built in a row, a long vehicle factory with a conveyor line of identical tracked self-propelled howitzers rolling out, a cluster of data-centre towers on a hill, a mountainous coastline, in the foreground connected infantry in olive with blue vests and small head-mounted displays standing on a quay. |
| Arabie saoudite | "a rent economy that pays everything in Credits, then must diversify before its rent warms the planet". Desert dunes at dusk, an oil field with pump jacks and a gas flare on one side, on the other side a new field of solar panels being installed, a long futuristic linear building with mirrored walls running straight across the desert to the horizon with only its first section finished and cranes at its end, a modern business district glowing, in the foreground facility guards in sand-coloured uniforms with blue vests at a checkpoint. Respectful: no religious buildings, no religious symbols, no traditional dress caricature. |

### Planche des emblèmes (génération, 1600 x 640)

> A sprite sheet of exactly ten game emblems for a strategy video game, arranged in a precise grid of 5 columns and 2 rows, each emblem centred in its own equal cell (cell 320 x 320 px), with generous empty margin around each, on a perfectly flat uniform dark navy background (#0a1122) with no gradient, no grid lines, no shadows between cells.
> Each emblem is a round medallion of the same size and same construction: a thick bevelled metallic chalk-white rim, a flat-shaded low-poly faceted interior like painted miniatures, the nation's colours used as stylized bands, and one simple bold symbol in the middle readable at 64 px. Consistent style, same lighting from top-left across all ten.
> Row 1, left to right: 1. United States: navy blue and red bands with small white stars, symbol: a white rocket rising. 2. China: red with gold, symbol: a gold lightning bolt over a hexagonal solar cell. 3. Nigeria: green and white vertical bands, symbol: a white motorbike wheel inside a cog. 4. Russia: white, blue and red horizontal bands, symbol: a white snowflake over a factory chimney. 5. France: blue, white and red vertical bands, symbol: a cooling tower with a small atom orbit.
> Row 2, left to right: 6. India: saffron, white and green horizontal bands, symbol: a navy blue radio mast emitting network arcs. 7. Japan: white with a red disc, symbol: a slim grey robotic arm in front of the red disc. 8. Brazil: green with a yellow rhombus and a blue circle, symbol: a green tree leaf over a blue river. 9. South Korea: white with red and blue swirl halves, symbol: a black gantry crane over a ship hull. 10. Saudi Arabia: green with white, symbol: a white sun rising over a dune with a small solar panel.
> Strictly no text, no letters, no numbers, no real national flags reproduced as is, no real coats of arms, no logos, no religious symbols, no swords.

Le fond rendu est gris clair et non bleu nuit : sans effet, chaque emblème est découpé en cercle sur son bord.
