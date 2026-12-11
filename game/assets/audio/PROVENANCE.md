# Provenance des sons générés

Fichier réécrit par `tools/gen-sfx.py` à partir de `art/audio/elevenlabs/manifest.json` : ne pas le modifier à la main.
Les effets, ambiances et voix des dossiers `fx/`, `ambience/` et `voice/` sont générés avec ElevenLabs (compte d'Hugo, conditions d'utilisation commerciale de son abonnement).
Effets et ambiances : API sound-generation.
Voix des unités : personnages créés pour le jeu à partir d'une description (Voice Design, modèle eleven_ttv_v3), puis lus par text-to-speech (eleven_v3, qui interprète les indications entre crochets comme [sighs] ou [shouts]).
Aucune voix n'imite une personne réelle ; les accents régionaux sont joués avec affection, jamais en caricature, et aucune nation étrangère n'est caricaturée.
L'annonceur (alertes) est la voix « Anna » de la bibliothèque ElevenLabs.
Chaque fichier est ensuite préparé par le même script : mono (ambiances en stéréo), coupe des silences, fondus, boucle sans raccord, loudness normalisée, crête vraie sous -1 dBFS.
Effet radio des soldats, équipages et vaisseaux (`radio` 1 ou 2 ci-dessous) : clic et grésillement d'ouverture et de fermeture d'émission, souffle de fond (plus fort, avec des craquements, pour les vaisseaux), puis ffmpeg : passe-bande 300 à 3 000 Hz et légère saturation (tanh).
Les musiques de `music/` restent synthétisées par `art/audio/build.sh`.

Générations ElevenLabs utilisées au total, essais refaits compris : 341.

## Voix des personnages

| Voix | Radio | Description donnée à Voice Design | Date |
| --- | --- | --- | --- |
| apprenti_marseille | 0 | A 22-year-old apprentice builder from Marseille, sing-song Marseille accent, enthusiastic but a bit lazy, playful, exaggerates everything, laughs easily, bright young male voice. | 2026-12-11 |
| caporale | 1 | A 35-year-old French army corporal, a woman with a low dry firm voice, determined and unflappable, terse military tone, a hint of dark humour. | 2026-12-11 |
| chef_de_char | 1 | A 50-year-old French tank commander, deep gravelly smoker's voice, calm and unshakeable, speaks slowly with authority, dry humour. | 2026-12-11 |
| commandante | 2 | A 45-year-old French starship captain, a woman with a calm, low, commanding voice, cool and precise, unhurried, absolute confidence. | 2026-12-11 |
| jeune_soldat | 1 | A 24-year-old French soldier, eager and a little nervous, clear tense young male voice, speaks fast, keen to do well, slightly breathless. | 2026-12-11 |
| ouvriere_nord | 0 | A 40-year-old French factory worker from the North of France, cheeky and loud, quick laugh, strong friendly northern French accent, energetic and good-humoured, a bit sassy. | 2026-12-11 |
| paysan_sud_ouest | 0 | A 55-year-old French farmer from the rural South-West of France, gruff but jovial, deep rough voice, strong rolling rural South-West accent, unhurried, sighs a lot, warm and funny, never mean. | 2026-12-11 |
| pilote_blinde | 1 | A 30-year-old French armoured vehicle driver, energetic and cocky, laughs in the action, fast talking, a daredevil who loves speed, rough cheerful male voice. | 2026-12-11 |
| pilote_spatial | 2 | A 28-year-old French space fighter pilot, confident and relaxed, a bit of a show-off, smiling voice, quick and casual, male. | 2026-12-11 |
| sergent | 1 | A 45-year-old French army sergeant, hoarse gravelly voice, authoritative, shouts orders over the noise of battle, short and clipped, seasoned and tough. | 2026-12-11 |

## Fichiers

| Fichier | Date | Modèle | Voix | Prompt ou texte |
| --- | --- | --- | --- | --- |
| `ambience/amb_continent_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | gentle countryside ambience, birds singing, light wind in tall grass, distant crickets, no music |
| `ambience/amb_continent_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | gentle countryside ambience, birds singing, light wind in tall grass, distant crickets, no music |
| `ambience/amb_galaxy_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | vast ethereal cosmic ambience, soft shimmering airy pad, very calm and slow, no melody |
| `ambience/amb_galaxy_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | vast ethereal cosmic ambience, soft shimmering airy pad, very calm and slow, no melody |
| `ambience/amb_highlands_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | mountain ambience, wind over rocks and pines, a distant bird of prey, sparse, no music |
| `ambience/amb_highlands_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | mountain ambience, wind over rocks and pines, a distant bird of prey, sparse, no music |
| `ambience/amb_lakes_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | calm lake shore ambience, small waves lapping, distant waterbirds, light breeze, no music |
| `ambience/amb_lakes_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | calm lake shore ambience, small waves lapping, distant waterbirds, light breeze, no music |
| `ambience/amb_orbit_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | inside a calm space station, soft warm air circulation hum, faint distant machinery, peaceful, no music |
| `ambience/amb_orbit_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | inside a calm space station, soft warm air circulation hum, faint distant machinery, peaceful, no music |
| `ambience/amb_solar_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | deep space ambience, soft warm low drone slowly evolving, peaceful and vast, no melody |
| `ambience/amb_solar_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | deep space ambience, soft warm low drone slowly evolving, peaceful and vast, no melody |
| `fx/age_up_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a short triumphant fanfare of french horns with a timpani roll, warm orchestral, three seconds |
| `fx/age_up_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a short triumphant fanfare of french horns with a timpani roll, warm orchestral, three seconds |
| `fx/alert_attack_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a low war drum, two strong hits, urgent but short, outdoors, no other instrument |
| `fx/alert_attack_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a low war drum, two strong hits, urgent but short, outdoors, no other instrument |
| `fx/alert_attack_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a low war drum, two strong hits, urgent but short, outdoors, no other instrument |
| `fx/alert_genius_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a warm ascending harp glissando, gentle and bright, short |
| `fx/alert_genius_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a warm ascending harp glissando, gentle and bright, short |
| `fx/alert_planetary_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a deep distant horn call, one long ominous note, outdoors |
| `fx/alert_planetary_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a deep distant horn call, one long ominous note, outdoors |
| `fx/alert_resources_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | two soft low knocks on a wooden table, polite, natural recorded foley, no music, no voice |
| `fx/alert_resources_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | two soft low knocks on a wooden table, polite, natural recorded foley, no music, no voice |
| `fx/alert_warning_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a low church bell tolling once in the distance, warning |
| `fx/alert_warning_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a low church bell tolling once in the distance, warning |
| `fx/build_done_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | three gentle rising notes on a wooden marimba, warm and soft, short and pleasant, no other instrument |
| `fx/build_done_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | three gentle rising notes on a wooden marimba, warm and soft, short and pleasant, no other instrument |
| `fx/build_done_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | three gentle rising notes on a wooden marimba, warm and soft, short and pleasant, no other instrument |
| `fx/build_place_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a wooden survey stake driven into soft earth with two dull mallet blows, outdoors, natural recorded foley, no music, no voice |
| `fx/build_place_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a wooden survey stake driven into soft earth with two dull mallet blows, outdoors, natural recorded foley, no music, no voice |
| `fx/build_place_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a wooden survey stake driven into soft earth with two dull mallet blows, outdoors, natural recorded foley, no music, no voice |
| `fx/build_place_4.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a wooden survey stake driven into soft earth with two dull mallet blows, outdoors, natural recorded foley, no music, no voice |
| `fx/build_work_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a carpenter hammering a nail into a wooden beam, three blows, outdoors at a little distance, natural recorded foley, no music, no voice |
| `fx/build_work_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a hand saw cutting through a plank for a second, outdoors at a little distance, natural recorded foley, no music, no voice |
| `fx/build_work_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a mason tapping a brick into mortar with a trowel, two taps, outdoors, natural recorded foley, no music, no voice |
| `fx/build_work_4.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a carpenter hammering a nail into a wooden beam, three blows, outdoors at a little distance, natural recorded foley, no music, no voice |
| `fx/build_work_5.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a hand saw cutting through a plank for a second, outdoors at a little distance, natural recorded foley, no music, no voice |
| `fx/build_work_6.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a mason tapping a brick into mortar with a trowel, two taps, outdoors, natural recorded foley, no music, no voice |
| `fx/death_soft_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a person falling onto dirt, body thud and equipment rattling, no voice, natural recorded foley, no music, no voice |
| `fx/death_soft_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a person falling onto dirt, body thud and equipment rattling, no voice, natural recorded foley, no music, no voice |
| `fx/death_soft_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a person falling onto dirt, body thud and equipment rattling, no voice, natural recorded foley, no music, no voice |
| `fx/death_soft_4.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a person falling onto dirt, body thud and equipment rattling, no voice, natural recorded foley, no music, no voice |
| `fx/explosion_building_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a building collapsing at a distance, concrete crumbling, dust and a low rumble, natural recorded foley, no music, no voice |
| `fx/explosion_building_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a building collapsing at a distance, concrete crumbling, dust and a low rumble, natural recorded foley, no music, no voice |
| `fx/explosion_building_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a building collapsing at a distance, concrete crumbling, dust and a low rumble, natural recorded foley, no music, no voice |
| `fx/explosion_space_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a muffled distant explosion heard from inside a spaceship, low rumble and metal creaks, no music |
| `fx/explosion_space_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a muffled distant explosion heard from inside a spaceship, low rumble and metal creaks, no music |
| `fx/explosion_space_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a muffled distant explosion heard from inside a spaceship, low rumble and metal creaks, no music |
| `fx/explosion_vehicle_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a vehicle exploding at a distance, metal debris clattering, natural recorded foley, no music, no voice |
| `fx/explosion_vehicle_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a vehicle exploding at a distance, metal debris clattering, natural recorded foley, no music, no voice |
| `fx/explosion_vehicle_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a vehicle exploding at a distance, metal debris clattering, natural recorded foley, no music, no voice |
| `fx/explosion_vehicle_4.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a vehicle exploding at a distance, metal debris clattering, natural recorded foley, no music, no voice |
| `fx/harvest_farm_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a garden hoe digging once into soft soil with a rustle of leaves, outdoors, natural recorded foley, no music, no voice |
| `fx/harvest_farm_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a garden hoe digging once into soft soil with a rustle of leaves, outdoors, natural recorded foley, no music, no voice |
| `fx/harvest_farm_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a garden hoe digging once into soft soil with a rustle of leaves, outdoors, natural recorded foley, no music, no voice |
| `fx/harvest_farm_4.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a garden hoe digging once into soft soil with a rustle of leaves, outdoors, natural recorded foley, no music, no voice |
| `fx/harvest_farm_5.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a garden hoe digging once into soft soil with a rustle of leaves, outdoors, natural recorded foley, no music, no voice |
| `fx/harvest_ore_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single pickaxe strike on rock with a few small stones falling, outdoors, natural recorded foley, no music, no voice |
| `fx/harvest_ore_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single pickaxe strike on rock with a few small stones falling, outdoors, natural recorded foley, no music, no voice |
| `fx/harvest_ore_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single pickaxe strike on rock with a few small stones falling, outdoors, natural recorded foley, no music, no voice |
| `fx/harvest_ore_4.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single pickaxe strike on rock with a few small stones falling, outdoors, natural recorded foley, no music, no voice |
| `fx/harvest_ore_5.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single pickaxe strike on rock with a few small stones falling, outdoors, natural recorded foley, no music, no voice |
| `fx/harvest_space_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a small handheld drill biting into rock for a moment, muffled as if heard through a helmet, natural recorded foley, no music, no voice |
| `fx/harvest_space_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a small handheld drill biting into rock for a moment, muffled as if heard through a helmet, natural recorded foley, no music, no voice |
| `fx/harvest_space_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a small handheld drill biting into rock for a moment, muffled as if heard through a helmet, natural recorded foley, no music, no voice |
| `fx/harvest_wood_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single axe chop into a tree trunk, outdoors in a forest, natural recorded foley, no music, no voice |
| `fx/harvest_wood_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single axe chop into a tree trunk, outdoors in a forest, natural recorded foley, no music, no voice |
| `fx/harvest_wood_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single axe chop into a tree trunk, outdoors in a forest, natural recorded foley, no music, no voice |
| `fx/harvest_wood_4.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single axe chop into a tree trunk, outdoors in a forest, natural recorded foley, no music, no voice |
| `fx/harvest_wood_5.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single axe chop into a tree trunk, outdoors in a forest, natural recorded foley, no music, no voice |
| `fx/heal_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a medic opening a velcro pouch and unrolling a bandage, soft and close, natural recorded foley, no music, no voice |
| `fx/heal_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a medic opening a velcro pouch and unrolling a bandage, soft and close, natural recorded foley, no music, no voice |
| `fx/heal_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a medic opening a velcro pouch and unrolling a bandage, soft and close, natural recorded foley, no music, no voice |
| `fx/impact_bullet_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a few bullets hitting dirt and sandbags with small puffs, at a distance, natural recorded foley, no music, no voice |
| `fx/impact_bullet_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a few bullets hitting dirt and sandbags with small puffs, at a distance, natural recorded foley, no music, no voice |
| `fx/impact_bullet_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a few bullets hitting dirt and sandbags with small puffs, at a distance, natural recorded foley, no music, no voice |
| `fx/impact_bullet_4.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a few bullets hitting dirt and sandbags with small puffs, at a distance, natural recorded foley, no music, no voice |
| `fx/impact_shell_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a shell exploding at a distance outdoors, earth and debris raining down, natural recorded foley, no music, no voice |
| `fx/impact_shell_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a shell exploding at a distance outdoors, earth and debris raining down, natural recorded foley, no music, no voice |
| `fx/impact_shell_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a shell exploding at a distance outdoors, earth and debris raining down, natural recorded foley, no music, no voice |
| `fx/impact_shell_4.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a shell exploding at a distance outdoors, earth and debris raining down, natural recorded foley, no music, no voice |
| `fx/planetary_own_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a short hopeful choir swell singing 'ah', warm and rising, no words |
| `fx/planetary_own_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a short hopeful choir swell singing 'ah', warm and rising, no words |
| `fx/research_done_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a small brass singing bowl struck once softly, warm shimmering ring, calm |
| `fx/research_done_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a small brass singing bowl struck once softly, warm shimmering ring, calm |
| `fx/research_done_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a small brass singing bowl struck once softly, warm shimmering ring, calm |
| `fx/shot_antiair_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | an anti-aircraft autocannon firing two quick deep shots at a distance, natural recorded foley, no music, no voice |
| `fx/shot_antiair_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | an anti-aircraft autocannon firing two quick deep shots at a distance, natural recorded foley, no music, no voice |
| `fx/shot_antiair_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | an anti-aircraft autocannon firing two quick deep shots at a distance, natural recorded foley, no music, no voice |
| `fx/shot_artillery_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | an artillery howitzer firing far away, deep thump with a long rolling echo, natural recorded foley, no music, no voice |
| `fx/shot_artillery_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | an artillery howitzer firing far away, deep thump with a long rolling echo, natural recorded foley, no music, no voice |
| `fx/shot_artillery_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | an artillery howitzer firing far away, deep thump with a long rolling echo, natural recorded foley, no music, no voice |
| `fx/shot_artillery_4.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | an artillery howitzer firing far away, deep thump with a long rolling echo, natural recorded foley, no music, no voice |
| `fx/shot_drone_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a small quadcopter drone buzzing and firing a short light burst, at a distance, natural recorded foley, no music, no voice |
| `fx/shot_drone_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a small quadcopter drone buzzing and firing a short light burst, at a distance, natural recorded foley, no music, no voice |
| `fx/shot_drone_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a small quadcopter drone buzzing and firing a short light burst, at a distance, natural recorded foley, no music, no voice |
| `fx/shot_infantry_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single rifle shot at medium distance outdoors, natural echo, not harsh, natural recorded foley, no music, no voice |
| `fx/shot_infantry_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single rifle shot at medium distance outdoors, natural echo, not harsh, natural recorded foley, no music, no voice |
| `fx/shot_infantry_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single rifle shot at medium distance outdoors, natural echo, not harsh, natural recorded foley, no music, no voice |
| `fx/shot_infantry_4.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single rifle shot at medium distance outdoors, natural echo, not harsh, natural recorded foley, no music, no voice |
| `fx/shot_infantry_5.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single rifle shot at medium distance outdoors, natural echo, not harsh, natural recorded foley, no music, no voice |
| `fx/shot_recon_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a short burst of three machine gun shots at a distance outdoors, natural recorded foley, no music, no voice |
| `fx/shot_recon_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a short burst of three machine gun shots at a distance outdoors, natural recorded foley, no music, no voice |
| `fx/shot_recon_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a short burst of three machine gun shots at a distance outdoors, natural recorded foley, no music, no voice |
| `fx/shot_sniper_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single heavy rifle shot far away, long echo rolling across a valley, natural recorded foley, no music, no voice |
| `fx/shot_sniper_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single heavy rifle shot far away, long echo rolling across a valley, natural recorded foley, no music, no voice |
| `fx/shot_sniper_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single heavy rifle shot far away, long echo rolling across a valley, natural recorded foley, no music, no voice |
| `fx/shot_space_heavy_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a deep muffled cannon thump heard through a spaceship hull, low and soft, no music |
| `fx/shot_space_heavy_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a deep muffled cannon thump heard through a spaceship hull, low and soft, no music |
| `fx/shot_space_heavy_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a deep muffled cannon thump heard through a spaceship hull, low and soft, no music |
| `fx/shot_space_light_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a soft muffled plasma pulse, deep and rounded, as heard through a spacesuit helmet, no music |
| `fx/shot_space_light_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a soft muffled plasma pulse, deep and rounded, as heard through a spacesuit helmet, no music |
| `fx/shot_space_light_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a soft muffled plasma pulse, deep and rounded, as heard through a spacesuit helmet, no music |
| `fx/shot_tank_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a tank cannon firing at a distance, deep round boom outdoors, natural recorded foley, no music, no voice |
| `fx/shot_tank_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a tank cannon firing at a distance, deep round boom outdoors, natural recorded foley, no music, no voice |
| `fx/shot_tank_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a tank cannon firing at a distance, deep round boom outdoors, natural recorded foley, no music, no voice |
| `fx/shot_tank_4.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a tank cannon firing at a distance, deep round boom outdoors, natural recorded foley, no music, no voice |
| `fx/shot_turret_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a mounted heavy machine gun firing a short burst from a concrete bunker, at a distance, natural recorded foley, no music, no voice |
| `fx/shot_turret_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a mounted heavy machine gun firing a short burst from a concrete bunker, at a distance, natural recorded foley, no music, no voice |
| `fx/shot_turret_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a mounted heavy machine gun firing a short burst from a concrete bunker, at a distance, natural recorded foley, no music, no voice |
| `fx/shot_worker_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a short scuffle, two people shoving and one punch landing, with a grunt, natural recorded foley, no music |
| `fx/shot_worker_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a short scuffle, two people shoving and one punch landing, with a grunt, natural recorded foley, no music |
| `fx/shot_worker_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a short scuffle, two people shoving and one punch landing, with a grunt, natural recorded foley, no music |
| `fx/ui_click_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single soft click of a small wooden toggle, muted, close, very short, natural recorded foley, no music, no voice |
| `fx/ui_click_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single soft click of a small wooden toggle, muted, close, very short, natural recorded foley, no music, no voice |
| `fx/ui_click_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single soft click of a small wooden toggle, muted, close, very short, natural recorded foley, no music, no voice |
| `fx/ui_click_4.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | a single soft click of a small wooden toggle, muted, close, very short, natural recorded foley, no music, no voice |
| `fx/unit_ready_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | two soft notes on a wooden slit drum, friendly, short |
| `fx/unit_ready_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | two soft notes on a wooden slit drum, friendly, short |
| `fx/unit_ready_3.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | two soft notes on a wooden slit drum, friendly, short |
| `voice/announce_age_1.ogg` | 2026-12-11 | eleven_multilingual_v2 | anna | Nouvel âge atteint. |
| `voice/announce_age_2.ogg` | 2026-12-11 | eleven_multilingual_v2 | anna | Notre civilisation entre dans un nouvel âge. |
| `voice/announce_attack_1.ogg` | 2026-12-11 | eleven_multilingual_v2 | anna | Nous sommes attaqués ! |
| `voice/announce_attack_2.ogg` | 2026-12-11 | eleven_multilingual_v2 | anna | Notre territoire est attaqué ! |
| `voice/announce_attack_3.ogg` | 2026-12-11 | eleven_multilingual_v2 | anna | Des troupes nous attaquent ! |
| `voice/announce_planetary_1.ogg` | 2026-12-11 | eleven_multilingual_v2 | anna | L'ennemi lance un grand projet ! |
| `voice/attack_civil_1.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | Avec ma pelle ?! |
| `voice/attack_civil_2.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | [nervous laugh] Si vous le dites... |
| `voice/attack_civil_3.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | Bon... à la charge ! |
| `voice/attack_civil_4.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | Avec ma pelle ?! |
| `voice/attack_civil_5.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | [nervous laugh] Si vous le dites... |
| `voice/attack_civil_6.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | Bon... à la charge ! |
| `voice/attack_civil_7.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | Avec ma pelle ?! |
| `voice/attack_civil_8.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | [nervous laugh] Si vous le dites... |
| `voice/attack_civil_9.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | Bon... à la charge ! |
| `voice/attack_crew_1.ogg` | 2026-12-11 | eleven_v3 | chef_de_char | [shouts] Cible acquise ! |
| `voice/attack_crew_2.ogg` | 2026-12-11 | eleven_v3 | chef_de_char | [shouts] Feu ! |
| `voice/attack_crew_3.ogg` | 2026-12-11 | eleven_v3 | chef_de_char | On engage ! |
| `voice/attack_crew_4.ogg` | 2026-12-11 | eleven_v3 | pilote_blinde | [shouts] Cible acquise ! |
| `voice/attack_crew_5.ogg` | 2026-12-11 | eleven_v3 | pilote_blinde | [shouts] Feu ! |
| `voice/attack_crew_6.ogg` | 2026-12-11 | eleven_v3 | pilote_blinde | On engage ! |
| `voice/attack_soldier_1.ogg` | 2026-12-11 | eleven_v3 | sergent | [shouts] On y va ! |
| `voice/attack_soldier_2.ogg` | 2026-12-11 | eleven_v3 | sergent | [shouts] Feu à volonté ! |
| `voice/attack_soldier_3.ogg` | 2026-12-11 | eleven_v3 | sergent | [shouts] Au contact ! |
| `voice/attack_soldier_4.ogg` | 2026-12-11 | eleven_v3 | jeune_soldat | [shouts] On y va ! |
| `voice/attack_soldier_5.ogg` | 2026-12-11 | eleven_v3 | jeune_soldat | [shouts] Feu à volonté ! |
| `voice/attack_soldier_6.ogg` | 2026-12-11 | eleven_v3 | jeune_soldat | [shouts] Au contact ! |
| `voice/attack_soldier_7.ogg` | 2026-12-11 | eleven_v3 | caporale | [shouts] On y va ! |
| `voice/attack_soldier_8.ogg` | 2026-12-11 | eleven_v3 | caporale | [shouts] Feu à volonté ! |
| `voice/attack_soldier_9.ogg` | 2026-12-11 | eleven_v3 | caporale | [shouts] Au contact ! |
| `voice/attack_space_1.ogg` | 2026-12-11 | eleven_v3 | commandante | Cible verrouillée ! |
| `voice/attack_space_2.ogg` | 2026-12-11 | eleven_v3 | commandante | Ouverture du feu ! |
| `voice/attack_space_3.ogg` | 2026-12-11 | eleven_v3 | commandante | Engagement, maintenant ! |
| `voice/attack_space_4.ogg` | 2026-12-11 | eleven_v3 | pilote_spatial | Cible verrouillée ! |
| `voice/attack_space_5.ogg` | 2026-12-11 | eleven_v3 | pilote_spatial | Ouverture du feu ! |
| `voice/attack_space_6.ogg` | 2026-12-11 | eleven_v3 | pilote_spatial | Engagement, maintenant ! |
| `voice/move_civil_1.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | [sighs] Ouais ouais, j'y vais... |
| `voice/move_civil_10.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | C'est parti mon kiki ! |
| `voice/move_civil_11.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | Bon, bon, d'accord. |
| `voice/move_civil_12.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | J'y cours, j'y cours ! [out of breath] |
| `voice/move_civil_2.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | C'est parti mon kiki ! |
| `voice/move_civil_3.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | Bon, bon, d'accord. |
| `voice/move_civil_4.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | J'y cours, j'y cours ! [out of breath] |
| `voice/move_civil_5.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | [sighs] Ouais ouais, j'y vais... |
| `voice/move_civil_6.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | C'est parti mon kiki ! |
| `voice/move_civil_7.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | Bon, bon, d'accord. |
| `voice/move_civil_8.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | J'y cours, j'y cours ! [out of breath] |
| `voice/move_civil_9.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | [sighs] Ouais ouais, j'y vais... |
| `voice/move_crew_1.ogg` | 2026-12-11 | eleven_v3 | chef_de_char | [shouts] En avant, toute ! |
| `voice/move_crew_2.ogg` | 2026-12-11 | eleven_v3 | chef_de_char | Bien reçu, on roule. |
| `voice/move_crew_3.ogg` | 2026-12-11 | eleven_v3 | chef_de_char | Cap confirmé ! |
| `voice/move_crew_4.ogg` | 2026-12-11 | eleven_v3 | chef_de_char | On s'y rend. |
| `voice/move_crew_5.ogg` | 2026-12-11 | eleven_v3 | pilote_blinde | [shouts] En avant, toute ! |
| `voice/move_crew_6.ogg` | 2026-12-11 | eleven_v3 | pilote_blinde | Bien reçu, on roule. |
| `voice/move_crew_7.ogg` | 2026-12-11 | eleven_v3 | pilote_blinde | Cap confirmé ! |
| `voice/move_crew_8.ogg` | 2026-12-11 | eleven_v3 | pilote_blinde | On s'y rend. |
| `voice/move_soldier_1.ogg` | 2026-12-11 | eleven_v3 | sergent | [shouts] Bien reçu ! |
| `voice/move_soldier_10.ogg` | 2026-12-11 | eleven_v3 | caporale | En position ! |
| `voice/move_soldier_11.ogg` | 2026-12-11 | eleven_v3 | caporale | [shouts] On bouge, on bouge ! |
| `voice/move_soldier_12.ogg` | 2026-12-11 | eleven_v3 | caporale | Compris, on y va ! |
| `voice/move_soldier_2.ogg` | 2026-12-11 | eleven_v3 | sergent | En position ! |
| `voice/move_soldier_3.ogg` | 2026-12-11 | eleven_v3 | sergent | [shouts] On bouge, on bouge ! |
| `voice/move_soldier_4.ogg` | 2026-12-11 | eleven_v3 | sergent | Compris, on y va ! |
| `voice/move_soldier_5.ogg` | 2026-12-11 | eleven_v3 | jeune_soldat | [shouts] Bien reçu ! |
| `voice/move_soldier_6.ogg` | 2026-12-11 | eleven_v3 | jeune_soldat | En position ! |
| `voice/move_soldier_7.ogg` | 2026-12-11 | eleven_v3 | jeune_soldat | [shouts] On bouge, on bouge ! |
| `voice/move_soldier_8.ogg` | 2026-12-11 | eleven_v3 | jeune_soldat | Compris, on y va ! |
| `voice/move_soldier_9.ogg` | 2026-12-11 | eleven_v3 | caporale | [shouts] Bien reçu ! |
| `voice/move_space_1.ogg` | 2026-12-11 | eleven_v3 | commandante | Trajectoire calculée. |
| `voice/move_space_2.ogg` | 2026-12-11 | eleven_v3 | commandante | Cap verrouillé, on y va ! |
| `voice/move_space_3.ogg` | 2026-12-11 | eleven_v3 | commandante | Bien reçu, manœuvre engagée. |
| `voice/move_space_4.ogg` | 2026-12-11 | eleven_v3 | commandante | Propulsion à fond ! |
| `voice/move_space_5.ogg` | 2026-12-11 | eleven_v3 | pilote_spatial | Trajectoire calculée. |
| `voice/move_space_6.ogg` | 2026-12-11 | eleven_v3 | pilote_spatial | Cap verrouillé, on y va ! |
| `voice/move_space_7.ogg` | 2026-12-11 | eleven_v3 | pilote_spatial | Bien reçu, manœuvre engagée. |
| `voice/move_space_8.ogg` | 2026-12-11 | eleven_v3 | pilote_spatial | Propulsion à fond ! |
| `voice/select_civil_1.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | [sighs] Ouais ? |
| `voice/select_civil_10.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | Hm ? Je vous écoute, hein. |
| `voice/select_civil_11.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | [sighs] Ouais ? |
| `voice/select_civil_12.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | Quoi encore ? |
| `voice/select_civil_13.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | Oui patron ? |
| `voice/select_civil_14.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | [laughs] On est là ! |
| `voice/select_civil_15.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | Hm ? Je vous écoute, hein. |
| `voice/select_civil_2.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | Quoi encore ? |
| `voice/select_civil_3.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | Oui patron ? |
| `voice/select_civil_4.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | [laughs] On est là ! |
| `voice/select_civil_5.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | Hm ? Je vous écoute, hein. |
| `voice/select_civil_6.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | [sighs] Ouais ? |
| `voice/select_civil_7.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | Quoi encore ? |
| `voice/select_civil_8.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | Oui patron ? |
| `voice/select_civil_9.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | [laughs] On est là ! |
| `voice/select_crew_1.ogg` | 2026-12-11 | eleven_v3 | chef_de_char | Équipage paré ! |
| `voice/select_crew_2.ogg` | 2026-12-11 | eleven_v3 | chef_de_char | Moteur chaud, chef ! |
| `voice/select_crew_3.ogg` | 2026-12-11 | eleven_v3 | chef_de_char | Blindé, j'écoute. |
| `voice/select_crew_4.ogg` | 2026-12-11 | eleven_v3 | chef_de_char | On vous reçoit ! |
| `voice/select_crew_5.ogg` | 2026-12-11 | eleven_v3 | pilote_blinde | Équipage paré ! |
| `voice/select_crew_6.ogg` | 2026-12-11 | eleven_v3 | pilote_blinde | Moteur chaud, chef ! |
| `voice/select_crew_7.ogg` | 2026-12-11 | eleven_v3 | pilote_blinde | Blindé, j'écoute. |
| `voice/select_crew_8.ogg` | 2026-12-11 | eleven_v3 | pilote_blinde | On vous reçoit ! |
| `voice/select_soldier_1.ogg` | 2026-12-11 | eleven_v3 | sergent | [shouts] J'écoute ! |
| `voice/select_soldier_10.ogg` | 2026-12-11 | eleven_v3 | caporale | Prêt ! |
| `voice/select_soldier_11.ogg` | 2026-12-11 | eleven_v3 | caporale | Ordres ? |
| `voice/select_soldier_12.ogg` | 2026-12-11 | eleven_v3 | caporale | [shouts] À vos ordres ! |
| `voice/select_soldier_2.ogg` | 2026-12-11 | eleven_v3 | sergent | Prêt ! |
| `voice/select_soldier_3.ogg` | 2026-12-11 | eleven_v3 | sergent | Ordres ? |
| `voice/select_soldier_4.ogg` | 2026-12-11 | eleven_v3 | sergent | [shouts] À vos ordres ! |
| `voice/select_soldier_5.ogg` | 2026-12-11 | eleven_v3 | jeune_soldat | [shouts] J'écoute ! |
| `voice/select_soldier_6.ogg` | 2026-12-11 | eleven_v3 | jeune_soldat | Prêt ! |
| `voice/select_soldier_7.ogg` | 2026-12-11 | eleven_v3 | jeune_soldat | Ordres ? |
| `voice/select_soldier_8.ogg` | 2026-12-11 | eleven_v3 | jeune_soldat | [shouts] À vos ordres ! |
| `voice/select_soldier_9.ogg` | 2026-12-11 | eleven_v3 | caporale | [shouts] J'écoute ! |
| `voice/select_space_1.ogg` | 2026-12-11 | eleven_v3 | commandante | Passerelle, j'écoute. |
| `voice/select_space_2.ogg` | 2026-12-11 | eleven_v3 | commandante | Vaisseau paré. |
| `voice/select_space_3.ogg` | 2026-12-11 | eleven_v3 | commandante | Je vous reçois. |
| `voice/select_space_4.ogg` | 2026-12-11 | eleven_v3 | commandante | Systèmes au vert. |
| `voice/select_space_5.ogg` | 2026-12-11 | eleven_v3 | pilote_spatial | Passerelle, j'écoute. |
| `voice/select_space_6.ogg` | 2026-12-11 | eleven_v3 | pilote_spatial | Vaisseau paré. |
| `voice/select_space_7.ogg` | 2026-12-11 | eleven_v3 | pilote_spatial | Je vous reçois. |
| `voice/select_space_8.ogg` | 2026-12-11 | eleven_v3 | pilote_spatial | Systèmes au vert. |
| `voice/work_civil_1.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | Encore du bois ? [sighs] |
| `voice/work_civil_10.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | Au boulot... |
| `voice/work_civil_11.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | Allez, on s'y met ! |
| `voice/work_civil_12.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | Ça va être du beau travail, ça ! |
| `voice/work_civil_2.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | Au boulot... |
| `voice/work_civil_3.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | Allez, on s'y met ! |
| `voice/work_civil_4.ogg` | 2026-12-11 | eleven_v3 | paysan_sud_ouest | Ça va être du beau travail, ça ! |
| `voice/work_civil_5.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | Encore du bois ? [sighs] |
| `voice/work_civil_6.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | Au boulot... |
| `voice/work_civil_7.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | Allez, on s'y met ! |
| `voice/work_civil_8.ogg` | 2026-12-11 | eleven_v3 | ouvriere_nord | Ça va être du beau travail, ça ! |
| `voice/work_civil_9.ogg` | 2026-12-11 | eleven_v3 | apprenti_marseille | Encore du bois ? [sighs] |
