# Provenance des sons générés

Fichier réécrit par `tools/gen-sfx.py` à partir de `art/audio/elevenlabs/manifest.json` : ne pas le modifier à la main.
Tous les sons des dossiers `fx/`, `ambience/`, `voice/` et `music/` sont générés avec ElevenLabs (compte d'Hugo, conditions d'utilisation commerciale de son abonnement).
Effets et ambiances : API sound-generation.
Voix des unités : personnages créés pour le jeu à partir d'une description (Voice Design, modèle eleven_ttv_v3), puis lus par text-to-speech (eleven_v3, qui interprète les indications entre crochets comme [sighs] ou [shouts]).
Voix françaises dans `voice/`, voix d'une nation dans sa langue dans `voice/<nation>/` (anglais américain pour `usa`, mandarin pour `china`).
Aucune voix n'imite une personne réelle ; les accents régionaux sont joués avec affection, jamais en caricature, et aucune nation n'est caricaturée.
L'annonceur français (alertes) est la voix « Anna » de la bibliothèque ElevenLabs ; chaque nation a son annonceur créé par Voice Design.
Musique : API music (modèle music_v2_5), plan de composition par sections ; `age1_calm` porte le thème, chaque autre morceau conditionne sa première section sur 30 s de ce thème (voir la section Musique).
Chaque fichier est ensuite préparé par le même script : mono (ambiances et musique en stéréo), coupe des silences, fondus, boucle sans raccord pour les ambiances, loudness normalisée, crête vraie sous -1 dBFS.
Effet radio des soldats, équipages et vaisseaux (`radio` 1 ou 2 ci-dessous) : clic et grésillement d'ouverture et de fermeture d'émission, souffle de fond (plus fort, avec des craquements, pour les vaisseaux), puis ffmpeg : passe-bande 300 à 3 000 Hz et légère saturation (tanh).

Générations ElevenLabs utilisées au total, essais refaits compris : 737.

## Voix des personnages

| Voix | Radio | Description donnée à Voice Design | Date |
| --- | --- | --- | --- |
| annonce_alerte | 0 | A 45-year-old French military duty officer in a crisis operations room, a man with a low, grave, tense voice, fast and clipped under pressure, deadly serious, never smiles, no warmth, standard French accent. | 2026-12-11 |
| annonce_crise | 0 | A 45-year-old French military duty officer in a crisis operations room, a man with a deep, firm, full chest voice projected clearly at full volume over a loudspeaker, never whispering, never breathy; grave, tense and pressing, fast delivery, deadly serious, never smiles, no warmth, standard French accent. | 2026-12-11 |
| apprenti_marseille | 0 | A 22-year-old apprentice builder from Marseille, sing-song Marseille accent, enthusiastic but a bit lazy, playful, exaggerates everything, laughs easily, bright young male voice. | 2026-12-11 |
| caporale | 1 | A 35-year-old French army corporal, a woman with a low dry firm voice, determined and unflappable, terse military tone, a hint of dark humour. | 2026-12-11 |
| chef_de_char | 1 | A 50-year-old French tank commander, deep gravelly smoker's voice, calm and unshakeable, speaks slowly with authority, dry humour. | 2026-12-11 |
| china_alerte | 0 | A 40-year-old Chinese military duty officer in a crisis command center, a woman with a low, grave, tense voice, fast and clipped under pressure, deadly serious, never smiles, no warmth, native speaker of standard Mandarin Chinese (Putonghua), speaks only Mandarin. | 2026-12-11 |
| china_banzhang | 1 | A 42-year-old Chinese army squad leader, a man with a firm loud commanding voice, short clipped orders, seasoned and steady, native speaker of standard Mandarin Chinese (Putonghua), speaks only Mandarin. | 2026-12-11 |
| china_bobao | 0 | A 40-year-old Chinese announcer, a man with a clear, composed, authoritative voice, calm urgency, broadcast quality, native speaker of standard Mandarin Chinese (Putonghua), speaks only Mandarin. | 2026-12-11 |
| china_chezhang | 1 | A 45-year-old Chinese tank commander, a man with a calm low steady voice, laconic, unshakeable, native speaker of standard Mandarin Chinese (Putonghua), speaks only Mandarin. | 2026-12-11 |
| china_crise | 0 | A 40-year-old Chinese military duty officer in a crisis command center, a woman with a deep, firm, full chest voice projected clearly at full volume over a loudspeaker, never whispering, never breathy; grave, tense and pressing, fast delivery, deadly serious, never smiles, no warmth, native speaker of standard Mandarin Chinese (Putonghua), speaks only Mandarin. | 2026-12-11 |
| china_feixingyuan | 2 | A 28-year-old Chinese space fighter pilot, a man, confident and relaxed, a bit of a show-off, smiling voice, native speaker of standard Mandarin Chinese (Putonghua), speaks only Mandarin. | 2026-12-11 |
| china_gongtou | 0 | A 50-year-old Chinese construction foreman, a man, easygoing and dryly funny, warm husky voice, never in a hurry, native speaker of standard Mandarin Chinese (Putonghua), speaks only Mandarin. | 2026-12-11 |
| china_jianzhang | 2 | A 45-year-old Chinese starship captain, a woman with a calm, low, commanding voice, cool and precise, native speaker of standard Mandarin Chinese (Putonghua), speaks only Mandarin. | 2026-12-11 |
| china_jiashiyuan | 1 | A 30-year-old Chinese armored vehicle driver, a woman, energetic and bold, fast talking, loves speed, native speaker of standard Mandarin Chinese (Putonghua), speaks only Mandarin. | 2026-12-11 |
| china_nongfu | 0 | A 38-year-old Chinese farmer, a woman, upbeat and quick-witted, cheerful bright energetic voice, laughs easily, native speaker of standard Mandarin Chinese (Putonghua), speaks only Mandarin. | 2026-12-11 |
| china_veille | 0 | A 40-year-old Chinese military duty officer making announcements in a command center, a woman with a clear, firm, authoritative speaking voice, broadcast quality, stern and serious, never cheerful, native speaker of standard Mandarin Chinese (Putonghua), speaks only Mandarin. | 2026-12-11 |
| china_xinbing | 1 | A 22-year-old Chinese soldier, a young man, eager and a little nervous, clear quick voice, keen to do well, native speaker of standard Mandarin Chinese (Putonghua), speaks only Mandarin. | 2026-12-11 |
| commandante | 2 | A 45-year-old French starship captain, a woman with a calm, low, commanding voice, cool and precise, unhurried, absolute confidence. | 2026-12-11 |
| jeune_soldat | 1 | A 24-year-old French soldier, eager and a little nervous, clear tense young male voice, speaks fast, keen to do well, slightly breathless. | 2026-12-11 |
| ouvriere_nord | 0 | A 40-year-old French factory worker from the North of France, cheeky and loud, quick laugh, strong friendly northern French accent, energetic and good-humoured, a bit sassy. | 2026-12-11 |
| paysan_sud_ouest | 0 | A 55-year-old French farmer from the rural South-West of France, gruff but jovial, deep rough voice, strong rolling rural South-West accent, unhurried, sighs a lot, warm and funny, never mean. | 2026-12-11 |
| pilote_blinde | 1 | A 30-year-old French armoured vehicle driver, energetic and cocky, laughs in the action, fast talking, a daredevil who loves speed, rough cheerful male voice. | 2026-12-11 |
| pilote_spatial | 2 | A 28-year-old French space fighter pilot, confident and relaxed, a bit of a show-off, smiling voice, quick and casual, male. | 2026-12-11 |
| sergent | 1 | A 45-year-old French army sergeant, hoarse gravelly voice, authoritative, shouts orders over the noise of battle, short and clipped, seasoned and tough. | 2026-12-11 |
| usa_alerte | 0 | A 45-year-old American military watch officer in a crisis operations center, a man with a low, grave, tense voice, fast and clipped under pressure, deadly serious, never smiles, no warmth, native American English speaker, General American accent. | 2026-12-11 |
| usa_annonce | 0 | A 40-year-old American announcer, a woman with a clear, composed, authoritative voice, calm urgency, broadcast quality, native American English speaker, General American accent. | 2026-12-11 |
| usa_capitaine | 2 | A 50-year-old American starship captain, a man with a calm authoritative baritone, measured and unflappable, native American English speaker, General American accent. | 2026-12-11 |
| usa_chef_de_char | 1 | A 40-year-old American tank commander, a man with a calm low steady voice, laconic, cool under pressure, native American English speaker, General American accent. | 2026-12-11 |
| usa_contremaitre | 0 | A 50-year-old American construction foreman, easygoing and deadpan, dry wit, warm gravelly baritone, never in a hurry, native American English speaker, General American accent. | 2026-12-11 |
| usa_crise | 0 | A 45-year-old American military watch officer in a crisis operations center, a man with a deep, firm, full chest voice projected clearly at full volume over a loudspeaker, never whispering, never breathy; grave, tense and pressing, fast delivery, deadly serious, never smiles, no warmth, native American English speaker, General American accent. | 2026-12-11 |
| usa_fermiere | 0 | A 35-year-old American farmer, a woman, upbeat and quick-witted, cheerful, slightly raspy energetic voice, laughs easily, native American English speaker, General American accent. | 2026-12-11 |
| usa_pilote_blinde | 1 | A 30-year-old American armored vehicle driver, a man, cocky and energetic, fast talking, grins through the action, native American English speaker, General American accent. | 2026-12-11 |
| usa_pilote_spatial | 2 | A 29-year-old American space fighter pilot, a woman, confident and breezy, quick and playful, native American English speaker, General American accent. | 2026-12-11 |
| usa_sergent | 1 | A 45-year-old American army sergeant, a man with a gruff commanding voice, short clipped orders shouted over noise, seasoned and tough, native American English speaker, General American accent. | 2026-12-11 |
| usa_soldate | 1 | A 26-year-old American soldier, a woman, alert and focused, firm clear voice, quick and professional, native American English speaker, General American accent. | 2026-12-11 |
| usa_veille | 0 | A 45-year-old American military watch officer making announcements in a command center, a man with a clear, firm, authoritative speaking voice, broadcast quality, stern and serious, never cheerful, native American English speaker, General American accent. | 2026-12-11 |

## Musique

Thème : `music/age1_calm.ogg`, de 22 à 52 s.
Styles exclus de chaque section : vocals, singing, lyrics, spoken words, choir singing words, rap, EDM drop, dubstep, comedic, chiptune.

| Fichier | Conditionné sur le thème | Sections : durée, styles |
| --- | --- | --- |
| `music/age1_calm.ogg` | non, c'est le thème | [Intro] 20 s : instrumental video game score, real-time strategy game soundtrack, recurring main theme melody, D minor, high quality production, contemporary organic orchestra, acoustic guitar, felt piano, warm strings, solo cello, light hand percussion, earthy and human, calm, building and exploring, soft opening, theme hinted, sparse ; [Main Theme] 40 s : main theme stated clearly by the lead instrument, calm, contemplative, 80 BPM ; [Development] 40 s : variation of the main theme, fuller arrangement, gentle forward motion ; [Main Theme Reprise] 35 s : main theme returns, warm and full ; [Outro] 15 s : gentle ending, last fragment of the theme, decrescendo to silence |
| `music/age1_tense.ogg` | age1_calm (high) | [Intro] 10 s : instrumental video game score, real-time strategy game soundtrack, recurring main theme melody, D minor, high quality production, contemporary organic orchestra, acoustic guitar, felt piano, warm strings, solo cello, light hand percussion, earthy and human, taiko and frame drums, staccato strings ostinato, low brass stabs, tense, urgent, dark, tension rising, pulsing rhythm starts ; [Main Theme] 40 s : main theme in a darker minor form on low instruments, driving rhythm, tense and urgent combat music, 120 BPM ; [Build] 35 s : intensity building, rhythm gets denser ; [Climax] 35 s : full intensity, main theme on high instruments, battle ; [Outro] 15 s : final hits, ending, decrescendo |
| `music/age2_calm.ogg` | age1_calm (high) | [Intro] 20 s : instrumental video game score, real-time strategy game soundtrack, recurring main theme melody, D minor, high quality production, hybrid orchestral score, strings and french horns, soft analog synth arpeggio, warm synth bass pulse, wider and brighter, hopeful, calm, building and exploring, soft opening, theme hinted, sparse ; [Main Theme] 40 s : main theme stated clearly by the lead instrument, calm, contemplative, 80 BPM ; [Development] 40 s : variation of the main theme, fuller arrangement, gentle forward motion ; [Main Theme Reprise] 35 s : main theme returns, warm and full ; [Outro] 15 s : gentle ending, last fragment of the theme, decrescendo to silence |
| `music/age2_tense.ogg` | age1_calm (high) | [Intro] 10 s : instrumental video game score, real-time strategy game soundtrack, recurring main theme melody, D minor, high quality production, hybrid orchestral score, strings and french horns, soft analog synth arpeggio, warm synth bass pulse, wider and brighter, hopeful, hybrid trailer percussion, staccato strings, driving synth bass ostinato, tense, urgent, dark, tension rising, pulsing rhythm starts ; [Main Theme] 40 s : main theme in a darker minor form on low instruments, driving rhythm, tense and urgent combat music, 120 BPM ; [Build] 35 s : intensity building, rhythm gets denser ; [Climax] 35 s : full intensity, main theme on high instruments, battle ; [Outro] 15 s : final hits, ending, decrescendo |
| `music/age3_calm.ogg` | age1_calm (high) | [Intro] 20 s : instrumental video game score, real-time strategy game soundtrack, recurring main theme melody, D minor, high quality production, mostly electronic score, analog synthesizer pads, arpeggiated synthesizers, airy wordless synth choir pad, spacious reverb, cosmic and expansive, calm, building and exploring, soft opening, theme hinted, sparse ; [Main Theme] 40 s : main theme stated clearly by the lead instrument, calm, contemplative, 80 BPM ; [Development] 40 s : variation of the main theme, fuller arrangement, gentle forward motion ; [Main Theme Reprise] 35 s : main theme returns, warm and full ; [Outro] 15 s : gentle ending, last fragment of the theme, decrescendo to silence |
| `music/age3_tense.ogg` | age1_calm (high) | [Intro] 10 s : instrumental video game score, real-time strategy game soundtrack, recurring main theme melody, D minor, high quality production, mostly electronic score, analog synthesizer pads, arpeggiated synthesizers, airy wordless synth choir pad, spacious reverb, cosmic and expansive, electronic drums, pulsing synth bass, aggressive synth arpeggios, tense, urgent, dark, tension rising, pulsing rhythm starts ; [Main Theme] 40 s : main theme in a darker minor form on low instruments, driving rhythm, tense and urgent combat music, 120 BPM ; [Build] 35 s : intensity building, rhythm gets denser ; [Climax] 35 s : full intensity, main theme on high instruments, battle ; [Outro] 15 s : final hits, ending, decrescendo |
| `music/age4_calm.ogg` | age1_calm (high) | [Intro] 20 s : instrumental video game score, real-time strategy game soundtrack, recurring main theme melody, D minor, high quality production, vast ambient electronic score, shimmering evolving synth textures, huge reverb, deep sub bass, ethereal wordless pad, majestic and transcendent, calm, building and exploring, soft opening, theme hinted, sparse ; [Main Theme] 40 s : main theme stated clearly by the lead instrument, calm, contemplative, 80 BPM ; [Development] 40 s : variation of the main theme, fuller arrangement, gentle forward motion ; [Main Theme Reprise] 35 s : main theme returns, warm and full ; [Outro] 15 s : gentle ending, last fragment of the theme, decrescendo to silence |
| `music/age4_tense.ogg` | age1_calm (high) | [Intro] 10 s : instrumental video game score, real-time strategy game soundtrack, recurring main theme melody, D minor, high quality production, vast ambient electronic score, shimmering evolving synth textures, huge reverb, deep sub bass, ethereal wordless pad, majestic and transcendent, massive cinematic electronic percussion, distorted sub bass pulses, soaring synth lead, tense, urgent, dark, tension rising, pulsing rhythm starts ; [Main Theme] 40 s : main theme in a darker minor form on low instruments, driving rhythm, tense and urgent combat music, 120 BPM ; [Build] 35 s : intensity building, rhythm gets denser ; [Climax] 35 s : full intensity, main theme on high instruments, battle ; [Outro] 15 s : final hits, ending, decrescendo |
| `music/defeat.ogg` | age1_calm (high) | [Lament] 10 s : instrumental video game score, real-time strategy game soundtrack, recurring main theme melody, D minor, high quality production, orchestral, sorrowful, resigned, short sombre statement of the main theme, slow, falling, solo cello and low strings, final chord fading out |
| `music/menu.ogg` | age1_calm (high) | [Intro] 15 s : instrumental video game score, real-time strategy game soundtrack, recurring main theme melody, D minor, high quality production, orchestral strings and piano with a subtle synth pad, from the present toward the stars, inviting, hopeful, 80 BPM, soft opening, theme hinted ; [Main Theme] 45 s : main theme stated clearly, calm, inviting ; [Outro] 20 s : gentle ending, decrescendo to silence |
| `music/victory.ogg` | age1_calm (high) | [Fanfare] 10 s : instrumental video game score, real-time strategy game soundtrack, recurring main theme melody, D minor, high quality production, orchestral with a synth shimmer, triumphant, proud, short triumphant statement of the main theme, major key resolution, brass and strings, final chord ringing out |

## Fichiers

| Fichier | Date | Modèle | Voix | Prompt ou texte |
| --- | --- | --- | --- | --- |
| `ambience/amb_alpine_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | high mountain ambience above the tree line, cold thin wind, a distant mountain stream, an alpine chough calling, no music |
| `ambience/amb_alpine_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | high mountain ambience above the tree line, cold thin wind, a distant mountain stream, an alpine chough calling, no music |
| `ambience/amb_beach_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | tropical beach ambience, gentle waves breaking on sand and drawing back, distant seagulls, light sea breeze, no music |
| `ambience/amb_beach_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | tropical beach ambience, gentle waves breaking on sand and drawing back, distant seagulls, light sea breeze, no music |
| `ambience/amb_continent_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | gentle countryside ambience, birds singing, light wind in tall grass, distant crickets, no music |
| `ambience/amb_continent_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | gentle countryside ambience, birds singing, light wind in tall grass, distant crickets, no music |
| `ambience/amb_desert_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | hot desert ambience, dry wind over sand dunes, fine sand hissing, very sparse, a distant hawk cry, no music |
| `ambience/amb_desert_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | hot desert ambience, dry wind over sand dunes, fine sand hissing, very sparse, a distant hawk cry, no music |
| `ambience/amb_galaxy_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | vast ethereal cosmic ambience, soft shimmering airy pad, very calm and slow, no melody |
| `ambience/amb_galaxy_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | vast ethereal cosmic ambience, soft shimmering airy pad, very calm and slow, no melody |
| `ambience/amb_highlands_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | mountain ambience, wind over rocks and pines, a distant bird of prey, sparse, no music |
| `ambience/amb_highlands_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | mountain ambience, wind over rocks and pines, a distant bird of prey, sparse, no music |
| `ambience/amb_jungle_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | dense tropical rainforest ambience, humid, many exotic birds, insects and tree frogs, water dripping from leaves, no music |
| `ambience/amb_jungle_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | dense tropical rainforest ambience, humid, many exotic birds, insects and tree frogs, water dripping from leaves, no music |
| `ambience/amb_lakes_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | calm lake shore ambience, small waves lapping, distant waterbirds, light breeze, no music |
| `ambience/amb_lakes_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | calm lake shore ambience, small waves lapping, distant waterbirds, light breeze, no music |
| `ambience/amb_oasis_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | desert oasis ambience, a small spring trickling, palm fronds rustling in a warm breeze, a few small birds, soft insects, no music |
| `ambience/amb_oasis_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | desert oasis ambience, a small spring trickling, palm fronds rustling in a warm breeze, a few small birds, soft insects, no music |
| `ambience/amb_orbit_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | inside a calm space station, soft warm air circulation hum, faint distant machinery, peaceful, no music |
| `ambience/amb_orbit_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | inside a calm space station, soft warm air circulation hum, faint distant machinery, peaceful, no music |
| `ambience/amb_savanna_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | savanna grassland ambience on a hot afternoon, dry grass rustling in a warm wind, cicadas, distant birds calling, no music |
| `ambience/amb_savanna_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | savanna grassland ambience on a hot afternoon, dry grass rustling in a warm wind, cicadas, distant birds calling, no music |
| `ambience/amb_solar_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | deep space ambience, soft warm low drone slowly evolving, peaceful and vast, no melody |
| `ambience/amb_solar_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | deep space ambience, soft warm low drone slowly evolving, peaceful and vast, no melody |
| `ambience/amb_temperate_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | temperate woodland edge ambience, songbirds, leaves rustling in a light breeze, a distant woodpecker, no music |
| `ambience/amb_temperate_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | temperate woodland edge ambience, songbirds, leaves rustling in a light breeze, a distant woodpecker, no music |
| `ambience/amb_tundra_1.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | arctic tundra ambience, cold wind gusting over snow, faint creaking ice, very sparse, a distant raven, no music |
| `ambience/amb_tundra_2.ogg` | 2026-12-11 | eleven_text_to_sound_v3 |  | arctic tundra ambience, cold wind gusting over snow, faint creaking ice, very sparse, a distant raven, no music |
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
| `music/age1_calm.ogg` | 2026-12-11 | music_v2_5 |  | contemporary organic orchestra, acoustic guitar, felt piano, warm strings, solo cello, light hand percussion, earthy and human, calm, building and exploring |
| `music/age1_tense.ogg` | 2026-12-11 | music_v2_5 |  | contemporary organic orchestra, acoustic guitar, felt piano, warm strings, solo cello, light hand percussion, earthy and human, taiko and frame drums, staccato strings ostinato, low brass stabs, tense, urgent, dark |
| `music/age2_calm.ogg` | 2026-12-11 | music_v2_5 |  | hybrid orchestral score, strings and french horns, soft analog synth arpeggio, warm synth bass pulse, wider and brighter, hopeful, calm, building and exploring |
| `music/age2_tense.ogg` | 2026-12-11 | music_v2_5 |  | hybrid orchestral score, strings and french horns, soft analog synth arpeggio, warm synth bass pulse, wider and brighter, hopeful, hybrid trailer percussion, staccato strings, driving synth bass ostinato, tense, urgent, dark |
| `music/age3_calm.ogg` | 2026-12-11 | music_v2_5 |  | mostly electronic score, analog synthesizer pads, arpeggiated synthesizers, airy wordless synth choir pad, spacious reverb, cosmic and expansive, calm, building and exploring |
| `music/age3_tense.ogg` | 2026-12-11 | music_v2_5 |  | mostly electronic score, analog synthesizer pads, arpeggiated synthesizers, airy wordless synth choir pad, spacious reverb, cosmic and expansive, electronic drums, pulsing synth bass, aggressive synth arpeggios, tense, urgent, dark |
| `music/age4_calm.ogg` | 2026-12-11 | music_v2_5 |  | vast ambient electronic score, shimmering evolving synth textures, huge reverb, deep sub bass, ethereal wordless pad, majestic and transcendent, calm, building and exploring |
| `music/age4_tense.ogg` | 2026-12-11 | music_v2_5 |  | vast ambient electronic score, shimmering evolving synth textures, huge reverb, deep sub bass, ethereal wordless pad, majestic and transcendent, massive cinematic electronic percussion, distorted sub bass pulses, soaring synth lead, tense, urgent, dark |
| `music/defeat.ogg` | 2026-12-11 | music_v2_5 |  | orchestral, sorrowful, resigned |
| `music/menu.ogg` | 2026-12-11 | music_v2_5 |  | orchestral strings and piano with a subtle synth pad, from the present toward the stars, inviting, hopeful, 80 BPM |
| `music/victory.ogg` | 2026-12-11 | music_v2_5 |  | orchestral with a synth shimmer, triumphant, proud |
| `voice/announce_age_1.ogg` | 2026-12-11 | eleven_v3 | anna | [serious] Nouvel âge atteint. |
| `voice/announce_age_2.ogg` | 2026-12-11 | eleven_v3 | anna | [serious] Notre civilisation entre dans un nouvel âge. |
| `voice/announce_age_3.ogg` | 2026-12-11 | eleven_v3 | anna | [serious] Un nouvel âge commence. |
| `voice/announce_attack_1.ogg` | 2026-12-11 | eleven_v3 | anna | [serious] [commanding] Contact. Des troupes ennemies franchissent nos lignes. |
| `voice/announce_attack_2.ogg` | 2026-12-11 | eleven_v3 | anna | [serious] [commanding] Alerte : notre territoire est attaqué. |
| `voice/announce_attack_3.ogg` | 2026-12-11 | eleven_v3 | anna | [serious] [commanding] Nous sommes attaqués. Toutes les unités en position de défense. |
| `voice/announce_planetary_1.ogg` | 2026-12-11 | eleven_v3 | anna | [serious] [worried] L'ennemi lance un grand projet. |
| `voice/announce_planetary_2.ogg` | 2026-12-11 | eleven_v3 | anna | [serious] [worried] Attention. L'ennemi lance un grand projet. |
| `voice/announce_planetary_3.ogg` | 2026-12-11 | eleven_v3 | anna | [serious] [worried] Alerte. Un grand projet ennemi a commencé. |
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
| `voice/attack_soldier_1.ogg` | 2026-12-11 | eleven_v3 | sergent | [urgent] [shouts] On y va ! |
| `voice/attack_soldier_2.ogg` | 2026-12-11 | eleven_v3 | sergent | [urgent] [shouts] Feu à volonté ! |
| `voice/attack_soldier_3.ogg` | 2026-12-11 | eleven_v3 | sergent | [urgent] [shouts] Au contact ! |
| `voice/attack_soldier_4.ogg` | 2026-12-11 | eleven_v3 | jeune_soldat | [urgent] [shouts] On y va ! |
| `voice/attack_soldier_5.ogg` | 2026-12-11 | eleven_v3 | jeune_soldat | [urgent] [shouts] Feu à volonté ! |
| `voice/attack_soldier_6.ogg` | 2026-12-11 | eleven_v3 | jeune_soldat | [urgent] [shouts] Au contact ! |
| `voice/attack_soldier_7.ogg` | 2026-12-11 | eleven_v3 | caporale | [urgent] [shouts] On y va ! |
| `voice/attack_soldier_8.ogg` | 2026-12-11 | eleven_v3 | caporale | [urgent] [shouts] Feu à volonté ! |
| `voice/attack_soldier_9.ogg` | 2026-12-11 | eleven_v3 | caporale | [urgent] [shouts] Au contact ! |
| `voice/attack_space_1.ogg` | 2026-12-11 | eleven_v3 | commandante | Cible verrouillée ! |
| `voice/attack_space_2.ogg` | 2026-12-11 | eleven_v3 | commandante | Ouverture du feu ! |
| `voice/attack_space_3.ogg` | 2026-12-11 | eleven_v3 | commandante | Engagement, maintenant ! |
| `voice/attack_space_4.ogg` | 2026-12-11 | eleven_v3 | pilote_spatial | Cible verrouillée ! |
| `voice/attack_space_5.ogg` | 2026-12-11 | eleven_v3 | pilote_spatial | Ouverture du feu ! |
| `voice/attack_space_6.ogg` | 2026-12-11 | eleven_v3 | pilote_spatial | Engagement, maintenant ! |
| `voice/china/announce_age_1.ogg` | 2026-12-11 | eleven_v3 | china_bobao | 我们进入了新时代。 |
| `voice/china/announce_age_2.ogg` | 2026-12-11 | eleven_v3 | china_bobao | 我们的文明迈入新时代。 |
| `voice/china/announce_age_3.ogg` | 2026-12-11 | eleven_v3 | china_bobao | 新时代到来了！ |
| `voice/china/announce_attack_1.ogg` | 2026-12-11 | eleven_v3 | china_bobao | 我们遭到攻击！ |
| `voice/china/announce_attack_2.ogg` | 2026-12-11 | eleven_v3 | china_bobao | 我们的领土遭到攻击！ |
| `voice/china/announce_attack_3.ogg` | 2026-12-11 | eleven_v3 | china_bobao | 敌军正在进攻！ |
| `voice/china/announce_planetary_1.ogg` | 2026-12-11 | eleven_v3 | china_bobao | 敌人启动了伟大工程！ |
| `voice/china/announce_planetary_2.ogg` | 2026-12-11 | eleven_v3 | china_bobao | 敌人正在建造奇观！ |
| `voice/china/announce_planetary_3.ogg` | 2026-12-11 | eleven_v3 | china_bobao | 警告：敌方伟大工程已经开始！ |
| `voice/china/attack_civil_1.ogg` | 2026-12-11 | eleven_v3 | china_gongtou | 拿锄头上？！ |
| `voice/china/attack_civil_2.ogg` | 2026-12-11 | eleven_v3 | china_nongfu | 啊？冲……冲啊！ |
| `voice/china/attack_civil_3.ogg` | 2026-12-11 | eleven_v3 | china_gongtou | [nervous laugh] 您说了算。 |
| `voice/china/attack_civil_4.ogg` | 2026-12-11 | eleven_v3 | china_nongfu | 好，拼了！ |
| `voice/china/attack_crew_1.ogg` | 2026-12-11 | eleven_v3 | china_chezhang | 目标锁定。 |
| `voice/china/attack_crew_2.ogg` | 2026-12-11 | eleven_v3 | china_jiashiyuan | [shouts] 压上去！ |
| `voice/china/attack_crew_3.ogg` | 2026-12-11 | eleven_v3 | china_chezhang | 开炮！开炮！ |
| `voice/china/attack_crew_4.ogg` | 2026-12-11 | eleven_v3 | china_jiashiyuan | 冲过去！ |
| `voice/china/attack_soldier_1.ogg` | 2026-12-11 | eleven_v3 | china_banzhang | [urgent] 开火！开火！ |
| `voice/china/attack_soldier_2.ogg` | 2026-12-11 | eleven_v3 | china_xinbing | [urgent] 冲啊！冲上去！ |
| `voice/china/attack_soldier_3.ogg` | 2026-12-11 | eleven_v3 | china_banzhang | [urgent] 自由射击！ |
| `voice/china/attack_soldier_4.ogg` | 2026-12-11 | eleven_v3 | china_xinbing | [urgent] 发现敌人！ |
| `voice/china/attack_space_1.ogg` | 2026-12-11 | eleven_v3 | china_jianzhang | 目标锁定。 |
| `voice/china/attack_space_2.ogg` | 2026-12-11 | eleven_v3 | china_feixingyuan | 开火！ |
| `voice/china/attack_space_3.ogg` | 2026-12-11 | eleven_v3 | china_jianzhang | 武器就绪。 |
| `voice/china/attack_space_4.ogg` | 2026-12-11 | eleven_v3 | china_feixingyuan | 开始攻击！ |
| `voice/china/move_civil_1.ogg` | 2026-12-11 | eleven_v3 | china_gongtou | 好嘞，这就去。 |
| `voice/china/move_civil_2.ogg` | 2026-12-11 | eleven_v3 | china_nongfu | 行行行，我走！ |
| `voice/china/move_civil_3.ogg` | 2026-12-11 | eleven_v3 | china_gongtou | [sighs] 知道啦。 |
| `voice/china/move_civil_4.ogg` | 2026-12-11 | eleven_v3 | china_nongfu | 出发！ |
| `voice/china/move_crew_1.ogg` | 2026-12-11 | eleven_v3 | china_chezhang | 收到，前进。 |
| `voice/china/move_crew_2.ogg` | 2026-12-11 | eleven_v3 | china_jiashiyuan | [shouts] 全速前进！ |
| `voice/china/move_crew_3.ogg` | 2026-12-11 | eleven_v3 | china_chezhang | 明白，出发。 |
| `voice/china/move_crew_4.ogg` | 2026-12-11 | eleven_v3 | china_jiashiyuan | 马上就到！ |
| `voice/china/move_soldier_1.ogg` | 2026-12-11 | eleven_v3 | china_banzhang | 收到，马上出发！ |
| `voice/china/move_soldier_2.ogg` | 2026-12-11 | eleven_v3 | china_xinbing | 出发！ |
| `voice/china/move_soldier_3.ogg` | 2026-12-11 | eleven_v3 | china_banzhang | 全体前进！ |
| `voice/china/move_soldier_4.ogg` | 2026-12-11 | eleven_v3 | china_xinbing | 明白，行动！ |
| `voice/china/move_space_1.ogg` | 2026-12-11 | eleven_v3 | china_jianzhang | 航线已设定。 |
| `voice/china/move_space_2.ogg` | 2026-12-11 | eleven_v3 | china_feixingyuan | 引擎全开！ |
| `voice/china/move_space_3.ogg` | 2026-12-11 | eleven_v3 | china_jianzhang | 调整航向。 |
| `voice/china/move_space_4.ogg` | 2026-12-11 | eleven_v3 | china_feixingyuan | 正在前往！ |
| `voice/china/select_civil_1.ogg` | 2026-12-11 | eleven_v3 | china_gongtou | 嗯？老板？ |
| `voice/china/select_civil_2.ogg` | 2026-12-11 | eleven_v3 | china_nongfu | [sighs] 又怎么了？ |
| `voice/china/select_civil_3.ogg` | 2026-12-11 | eleven_v3 | china_gongtou | 在呢，您说。 |
| `voice/china/select_civil_4.ogg` | 2026-12-11 | eleven_v3 | china_nongfu | [laughs] 来了来了！ |
| `voice/china/select_crew_1.ogg` | 2026-12-11 | eleven_v3 | china_chezhang | 坦克就位。 |
| `voice/china/select_crew_2.ogg` | 2026-12-11 | eleven_v3 | china_jiashiyuan | 引擎已启动！ |
| `voice/china/select_crew_3.ogg` | 2026-12-11 | eleven_v3 | china_chezhang | 车组待命。 |
| `voice/china/select_crew_4.ogg` | 2026-12-11 | eleven_v3 | china_jiashiyuan | 请讲！ |
| `voice/china/select_soldier_1.ogg` | 2026-12-11 | eleven_v3 | china_banzhang | 班长，我在！ |
| `voice/china/select_soldier_2.ogg` | 2026-12-11 | eleven_v3 | china_xinbing | 准备好了！ |
| `voice/china/select_soldier_3.ogg` | 2026-12-11 | eleven_v3 | china_banzhang | 请下命令！ |
| `voice/china/select_soldier_4.ogg` | 2026-12-11 | eleven_v3 | china_xinbing | 随时待命！ |
| `voice/china/select_space_1.ogg` | 2026-12-11 | eleven_v3 | china_jianzhang | 舰桥收到。 |
| `voice/china/select_space_2.ogg` | 2026-12-11 | eleven_v3 | china_feixingyuan | 信号清楚。 |
| `voice/china/select_space_3.ogg` | 2026-12-11 | eleven_v3 | china_jianzhang | 飞船已经准备好了。 |
| `voice/china/select_space_4.ogg` | 2026-12-11 | eleven_v3 | china_feixingyuan | 我听到了！ |
| `voice/china/work_civil_1.ogg` | 2026-12-11 | eleven_v3 | china_gongtou | 开始干活儿咯！ |
| `voice/china/work_civil_2.ogg` | 2026-12-11 | eleven_v3 | china_nongfu | 又砍树啊？[sighs] 好吧。 |
| `voice/china/work_civil_3.ogg` | 2026-12-11 | eleven_v3 | china_gongtou | 加油干！ |
| `voice/china/work_civil_4.ogg` | 2026-12-11 | eleven_v3 | china_nongfu | 交给我吧！ |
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
| `voice/usa/announce_age_1.ogg` | 2026-12-11 | eleven_v3 | usa_veille | [serious] A new age has begun. |
| `voice/usa/announce_age_2.ogg` | 2026-12-11 | eleven_v3 | usa_veille | [serious] Our civilization enters a new age. |
| `voice/usa/announce_age_3.ogg` | 2026-12-11 | eleven_v3 | usa_veille | [serious] We have reached a new age. |
| `voice/usa/announce_attack_1.ogg` | 2026-12-11 | eleven_v3 | usa_veille | [serious] [urgent] Alert. We are under attack. |
| `voice/usa/announce_attack_2.ogg` | 2026-12-11 | eleven_v3 | usa_veille | [serious] [urgent] Our territory is under attack. |
| `voice/usa/announce_attack_3.ogg` | 2026-12-11 | eleven_v3 | usa_veille | [serious] [urgent] Alert. Enemy forces are attacking. |
| `voice/usa/announce_planetary_1.ogg` | 2026-12-11 | eleven_v3 | usa_veille | [serious] [worried] The enemy has launched a great project. |
| `voice/usa/announce_planetary_2.ogg` | 2026-12-11 | eleven_v3 | usa_veille | [serious] [worried] The enemy is building a wonder. |
| `voice/usa/announce_planetary_3.ogg` | 2026-12-11 | eleven_v3 | usa_veille | [serious] [worried] Warning. An enemy great project has begun. |
| `voice/usa/attack_civil_1.ogg` | 2026-12-11 | eleven_v3 | usa_contremaitre | With a shovel?! |
| `voice/usa/attack_civil_2.ogg` | 2026-12-11 | eleven_v3 | usa_fermiere | Uh... charge? |
| `voice/usa/attack_civil_3.ogg` | 2026-12-11 | eleven_v3 | usa_contremaitre | [nervous laugh] If you say so. |
| `voice/usa/attack_civil_4.ogg` | 2026-12-11 | eleven_v3 | usa_fermiere | Okay, here goes nothing! |
| `voice/usa/attack_crew_1.ogg` | 2026-12-11 | eleven_v3 | usa_chef_de_char | Target acquired. |
| `voice/usa/attack_crew_2.ogg` | 2026-12-11 | eleven_v3 | usa_pilote_blinde | [shouts] Let's roll! |
| `voice/usa/attack_crew_3.ogg` | 2026-12-11 | eleven_v3 | usa_chef_de_char | Fire. |
| `voice/usa/attack_crew_4.ogg` | 2026-12-11 | eleven_v3 | usa_pilote_blinde | [laughs] Engaging! |
| `voice/usa/attack_soldier_1.ogg` | 2026-12-11 | eleven_v3 | usa_sergent | [urgent] [shouts] Open fire! |
| `voice/usa/attack_soldier_2.ogg` | 2026-12-11 | eleven_v3 | usa_soldate | [urgent] [shouts] Engaging! |
| `voice/usa/attack_soldier_3.ogg` | 2026-12-11 | eleven_v3 | usa_sergent | [urgent] [shouts] Weapons free! |
| `voice/usa/attack_soldier_4.ogg` | 2026-12-11 | eleven_v3 | usa_soldate | [urgent] Contact! |
| `voice/usa/attack_space_1.ogg` | 2026-12-11 | eleven_v3 | usa_capitaine | Target locked. |
| `voice/usa/attack_space_2.ogg` | 2026-12-11 | eleven_v3 | usa_pilote_spatial | Opening fire! |
| `voice/usa/attack_space_3.ogg` | 2026-12-11 | eleven_v3 | usa_capitaine | Weapons hot. |
| `voice/usa/attack_space_4.ogg` | 2026-12-11 | eleven_v3 | usa_pilote_spatial | Engaging now! |
| `voice/usa/move_civil_1.ogg` | 2026-12-11 | eleven_v3 | usa_contremaitre | On my way. |
| `voice/usa/move_civil_2.ogg` | 2026-12-11 | eleven_v3 | usa_fermiere | Alright, alright, I'm going! |
| `voice/usa/move_civil_3.ogg` | 2026-12-11 | eleven_v3 | usa_contremaitre | [sighs] Sure thing. |
| `voice/usa/move_civil_4.ogg` | 2026-12-11 | eleven_v3 | usa_fermiere | Heading out! |
| `voice/usa/move_crew_1.ogg` | 2026-12-11 | eleven_v3 | usa_chef_de_char | Rolling out. |
| `voice/usa/move_crew_2.ogg` | 2026-12-11 | eleven_v3 | usa_pilote_blinde | [shouts] Full speed! |
| `voice/usa/move_crew_3.ogg` | 2026-12-11 | eleven_v3 | usa_chef_de_char | Copy, moving. |
| `voice/usa/move_crew_4.ogg` | 2026-12-11 | eleven_v3 | usa_pilote_blinde | On our way! |
| `voice/usa/move_soldier_1.ogg` | 2026-12-11 | eleven_v3 | usa_sergent | [shouts] Copy that! |
| `voice/usa/move_soldier_2.ogg` | 2026-12-11 | eleven_v3 | usa_soldate | Moving out! |
| `voice/usa/move_soldier_3.ogg` | 2026-12-11 | eleven_v3 | usa_sergent | On the move! |
| `voice/usa/move_soldier_4.ogg` | 2026-12-11 | eleven_v3 | usa_soldate | Roger, moving! |
| `voice/usa/move_space_1.ogg` | 2026-12-11 | eleven_v3 | usa_capitaine | Course plotted. |
| `voice/usa/move_space_2.ogg` | 2026-12-11 | eleven_v3 | usa_pilote_spatial | Engines at full! |
| `voice/usa/move_space_3.ogg` | 2026-12-11 | eleven_v3 | usa_capitaine | Adjusting course. |
| `voice/usa/move_space_4.ogg` | 2026-12-11 | eleven_v3 | usa_pilote_spatial | On my way! |
| `voice/usa/select_civil_1.ogg` | 2026-12-11 | eleven_v3 | usa_contremaitre | Yeah, boss? |
| `voice/usa/select_civil_2.ogg` | 2026-12-11 | eleven_v3 | usa_fermiere | [sighs] What now? |
| `voice/usa/select_civil_3.ogg` | 2026-12-11 | eleven_v3 | usa_contremaitre | Yep, I'm here. |
| `voice/usa/select_civil_4.ogg` | 2026-12-11 | eleven_v3 | usa_fermiere | [laughs] Ready when you are! |
| `voice/usa/select_crew_1.ogg` | 2026-12-11 | eleven_v3 | usa_chef_de_char | Tank ready. |
| `voice/usa/select_crew_2.ogg` | 2026-12-11 | eleven_v3 | usa_pilote_blinde | Engine's hot! |
| `voice/usa/select_crew_3.ogg` | 2026-12-11 | eleven_v3 | usa_chef_de_char | Crew standing by. |
| `voice/usa/select_crew_4.ogg` | 2026-12-11 | eleven_v3 | usa_pilote_blinde | Go ahead! |
| `voice/usa/select_soldier_1.ogg` | 2026-12-11 | eleven_v3 | usa_sergent | [shouts] Sir! |
| `voice/usa/select_soldier_2.ogg` | 2026-12-11 | eleven_v3 | usa_soldate | Ready! |
| `voice/usa/select_soldier_3.ogg` | 2026-12-11 | eleven_v3 | usa_sergent | Orders? |
| `voice/usa/select_soldier_4.ogg` | 2026-12-11 | eleven_v3 | usa_soldate | Standing by! |
| `voice/usa/select_space_1.ogg` | 2026-12-11 | eleven_v3 | usa_capitaine | Bridge here. |
| `voice/usa/select_space_2.ogg` | 2026-12-11 | eleven_v3 | usa_pilote_spatial | I read you. |
| `voice/usa/select_space_3.ogg` | 2026-12-11 | eleven_v3 | usa_capitaine | Ship ready. |
| `voice/usa/select_space_4.ogg` | 2026-12-11 | eleven_v3 | usa_pilote_spatial | Loud and clear! |
| `voice/usa/work_civil_1.ogg` | 2026-12-11 | eleven_v3 | usa_contremaitre | Back to work. |
| `voice/usa/work_civil_2.ogg` | 2026-12-11 | eleven_v3 | usa_fermiere | More lumber? [sighs] Okay. |
| `voice/usa/work_civil_3.ogg` | 2026-12-11 | eleven_v3 | usa_contremaitre | Let's get it done! |
| `voice/usa/work_civil_4.ogg` | 2026-12-11 | eleven_v3 | usa_fermiere | On it, boss! |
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
