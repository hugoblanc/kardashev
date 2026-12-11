#!/usr/bin/env python3
"""Generates the game's sound effects, unit voices, ambiences and music with ElevenLabs, then prepares them for the game.

Relaunchable and idempotent: a file whose result (game/assets/audio/<dir>/<cue>_<n>.ogg, music/<piece>.ogg) or raw
download (art/audio/elevenlabs/raw/, not committed) already exists is never asked again. To redo one, delete
both files and run again (a music piece conditioned on the theme needs the theme's stored song: redo the theme first).

Steps for each file:
1. generation (only if missing): POST /v1/sound-generation for effects and ambiences, POST /v1/text-to-speech
   for voices (the French cast in voice/, each nation's in voice/<nation>/), POST /v1/music for music (one piece at
   a time, theme first); the raw answer is kept in art/audio/elevenlabs/raw/;
2. preparation: mono (ambiences and music stay stereo), rumble filter, leading and trailing silence cut, short fades,
   seamless loop for ambiences, loudness normalized to one target per kind (EBU R128, see art/audio/measure.py),
   true peak under -1 dBFS, Ogg Vorbis 44.1 kHz with an importer="keep" .import (read raw by the game);
3. provenance: art/audio/elevenlabs/manifest.json (committed) records model, prompt or text, voice, date and
   generation count; game/assets/audio/PROVENANCE.md is rewritten from it.

The key is read from the environment only (ELEVENLABS_API_KEY) and never written anywhere.
Load it from a file so it stays out of the shell history:
  ELEVENLABS_API_KEY=$(sed -n 's/^ELEVENLABS_API_KEY=//p' PATH/.env) python3 tools/gen-sfx.py [--only cue1,cue2] [--dry-run] [--jobs 4] [--reprepare]
The unit voices are designed once with Voice Design and saved to the ElevenLabs account (one voice slot each);
their ids are kept in manifest.json under "cast" so a later run reuses them.
Without a key, files already downloaded are still prepared (--dry-run lists what would be generated).
"""
from __future__ import annotations

import argparse
import base64
import datetime as dt
import io
import json
import os
import subprocess
import sys
import tempfile
import threading
import urllib.error
import urllib.request
import wave
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass, field
from pathlib import Path

import numpy as np
import soundfile as sf

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "art" / "audio"))
from measure import FRAME_MS, edge_bursts, frames_db, loudness, tone, true_peak  # noqa: E402

AUDIO = ROOT / "game" / "assets" / "audio"
WORK = ROOT / "art" / "audio" / "elevenlabs"
RAW = WORK / "raw"
MANIFEST = WORK / "manifest.json"
API = "https://api.elevenlabs.io"
SR = 44100
SFX_MODEL, TTS_MODEL = "eleven_text_to_sound_v3", "eleven_multilingual_v2"
# Loudness targets (LUFS). One-shots: loudest 400 ms window. Loops: integrated. The mix itself is in AudioCatalog.cs.
ONE_SHOT_TARGET, LOOP_TARGET, MUSIC_TARGET, TRUE_PEAK_MAX = -16.0, -20.0, -18.0, -1.0


@dataclass
class Item:
    cue: str
    folder: str
    index: int
    kind: str  # "sfx", "loop", "voice" or "music"
    text: str  # prompt (sfx, loop), line (voice) or summary of the composition plan (music)
    duration: float = 0.0
    influence: float = 0.45
    voice: str = ""
    lowpass: float = 0.0  # Hz, 0 for none: softens a sound whose prompt still came out too bright
    radio: int = 0  # voices: 0 none, 1 field radio (soldiers, crews), 2 ship's radio (more crackle)
    plan: list = field(default_factory=list)  # music: (section, seconds, styles) chunks
    condition: str = ""  # music: the piece whose theme this one is conditioned on (see THEME_RANGE_MS)
    strength: str = ""  # music: how closely it follows that theme (low, medium, high, xhigh)
    takes: int = 1  # voices: takes generated, the gravest kept (see gravity)

    @property
    def name(self) -> str:
        return self.cue if self.kind == "music" else f"{self.cue}_{self.index}"

    @property
    def out(self) -> Path:
        return AUDIO / self.folder / f"{self.name}.ogg"

    @property
    def raw(self) -> Path:
        return RAW / self.folder / f"{self.name}.{'mp3' if self.kind == 'music' else 'wav'}"


# Catalogue -------------------------------------------------------------------------------------------------

NATURAL = "natural recorded foley, no music, no voice"


def fx(cue: str, prompts: list[str] | str, n: int, duration: float, influence: float = 0.45, lowpass: float = 0.0) -> list[Item]:
    ps = prompts if isinstance(prompts, list) else [prompts]
    return [Item(cue, "fx", i + 1, "sfx", ps[i % len(ps)], duration, influence, lowpass=lowpass) for i in range(n)]


def loop(cue: str, prompt: str, n: int = 2, duration: float = 24.0) -> list[Item]:
    return [Item(cue, "ambience", i + 1, "loop", prompt, duration, 0.5) for i in range(n)]


SOUNDS: list[Item] = [
    # Interface
    *fx("ui_click", "a single soft click of a small wooden toggle, muted, close, very short, " + NATURAL, 4, 0.5, 0.6, lowpass=3500),
    # Construction
    *fx("build_place", "a wooden survey stake driven into soft earth with two dull mallet blows, outdoors, " + NATURAL, 4, 1.0),
    *fx("build_work", [
        "a carpenter hammering a nail into a wooden beam, three blows, outdoors at a little distance, " + NATURAL,
        "a hand saw cutting through a plank for a second, outdoors at a little distance, " + NATURAL,
        "a mason tapping a brick into mortar with a trowel, two taps, outdoors, " + NATURAL,
    ], 6, 1.5, lowpass=5000),
    *fx("build_done", "three gentle rising notes on a wooden marimba, warm and soft, short and pleasant, no other instrument", 3, 2.0, 0.6),
    *fx("unit_ready", "two soft notes on a wooden slit drum, friendly, short", 3, 1.0, 0.6),
    *fx("research_done", "a small brass singing bowl struck once softly, warm shimmering ring, calm", 3, 2.5, 0.6),
    # Harvest
    *fx("harvest_wood", "a single axe chop into a tree trunk, outdoors in a forest, " + NATURAL, 5, 0.8),
    *fx("harvest_ore", "a single pickaxe strike on rock with a few small stones falling, outdoors, " + NATURAL, 5, 0.8),
    *fx("harvest_farm", "a garden hoe digging once into soft soil with a rustle of leaves, outdoors, " + NATURAL, 5, 0.8, lowpass=5000),
    *fx("harvest_space", "a small handheld drill biting into rock for a moment, muffled as if heard through a helmet, " + NATURAL, 3, 1.0),
    # Ground combat
    *fx("shot_infantry", "a single rifle shot at medium distance outdoors, natural echo, not harsh, " + NATURAL, 5, 1.0),
    *fx("shot_sniper", "a single heavy rifle shot far away, long echo rolling across a valley, " + NATURAL, 3, 1.5),
    *fx("shot_recon", "a short burst of three machine gun shots at a distance outdoors, " + NATURAL, 3, 1.0),
    *fx("shot_tank", "a tank cannon firing at a distance, deep round boom outdoors, " + NATURAL, 4, 2.0),
    *fx("shot_artillery", "an artillery howitzer firing far away, deep thump with a long rolling echo, " + NATURAL, 4, 2.5),
    *fx("shot_antiair", "an anti-aircraft autocannon firing two quick deep shots at a distance, " + NATURAL, 3, 1.0),
    *fx("shot_drone", "a small quadcopter drone buzzing and firing a short light burst, at a distance, " + NATURAL, 3, 1.0),
    *fx("shot_turret", "a mounted heavy machine gun firing a short burst from a concrete bunker, at a distance, " + NATURAL, 3, 1.0),
    *fx("shot_worker", "a short scuffle, two people shoving and one punch landing, with a grunt, " + "natural recorded foley, no music", 3, 0.8),
    *fx("heal", "a medic opening a velcro pouch and unrolling a bandage, soft and close, " + NATURAL, 3, 1.0, lowpass=5000),
    *fx("impact_bullet", "a few bullets hitting dirt and sandbags with small puffs, at a distance, " + NATURAL, 4, 0.7),
    *fx("impact_shell", "a shell exploding at a distance outdoors, earth and debris raining down, " + NATURAL, 4, 2.0),
    *fx("death_soft", "a person falling onto dirt, body thud and equipment rattling, no voice, " + NATURAL, 4, 0.8),
    *fx("explosion_vehicle", "a vehicle exploding at a distance, metal debris clattering, " + NATURAL, 4, 2.0),
    *fx("explosion_building", "a building collapsing at a distance, concrete crumbling, dust and a low rumble, " + NATURAL, 3, 3.5),
    # Space combat: heard as through a hull, low and soft
    *fx("shot_space_light", "a soft muffled plasma pulse, deep and rounded, as heard through a spacesuit helmet, no music", 3, 0.8),
    *fx("shot_space_heavy", "a deep muffled cannon thump heard through a spaceship hull, low and soft, no music", 3, 1.5),
    *fx("explosion_space", "a muffled distant explosion heard from inside a spaceship, low rumble and metal creaks, no music", 3, 2.5),
    # Alerts
    *fx("alert_attack", "a low war drum, two strong hits, urgent but short, outdoors, no other instrument", 3, 1.2, 0.6),
    *fx("alert_resources", "two soft low knocks on a wooden table, polite, " + NATURAL, 2, 0.6, 0.6),
    *fx("alert_genius", "a warm ascending harp glissando, gentle and bright, short", 2, 2.5, 0.6),
    *fx("alert_planetary", "a deep distant horn call, one long ominous note, outdoors", 2, 3.0, 0.6),
    *fx("planetary_own", "a short hopeful choir swell singing 'ah', warm and rising, no words", 2, 3.0, 0.6),
    *fx("alert_warning", "a low church bell tolling once in the distance, warning", 2, 2.0, 0.6),
    *fx("age_up", "a short triumphant fanfare of french horns with a timpani roll, warm orchestral, three seconds", 2, 3.5, 0.6),
    # Ambiences, one per Earth map type and per space map
    *loop("amb_continent", "gentle countryside ambience, birds singing, light wind in tall grass, distant crickets, no music"),
    *loop("amb_lakes", "calm lake shore ambience, small waves lapping, distant waterbirds, light breeze, no music"),
    *loop("amb_highlands", "mountain ambience, wind over rocks and pines, a distant bird of prey, sparse, no music"),
    *loop("amb_orbit", "inside a calm space station, soft warm air circulation hum, faint distant machinery, peaceful, no music"),
    *loop("amb_solar", "deep space ambience, soft warm low drone slowly evolving, peaceful and vast, no melody"),
    *loop("amb_galaxy", "vast ethereal cosmic ambience, soft shimmering airy pad, very calm and slow, no melody"),
    # One ambience per Earth biome: the one that covers most of the ground under the camera plays (MatchAudio).
    *loop("amb_temperate", "temperate woodland edge ambience, songbirds, leaves rustling in a light breeze, a distant woodpecker, no music"),
    *loop("amb_desert", "hot desert ambience, dry wind over sand dunes, fine sand hissing, very sparse, a distant hawk cry, no music"),
    *loop("amb_oasis", "desert oasis ambience, a small spring trickling, palm fronds rustling in a warm breeze, a few small birds, soft insects, no music"),
    *loop("amb_tundra", "arctic tundra ambience, cold wind gusting over snow, faint creaking ice, very sparse, a distant raven, no music"),
    *loop("amb_jungle", "dense tropical rainforest ambience, humid, many exotic birds, insects and tree frogs, water dripping from leaves, no music"),
    *loop("amb_savanna", "savanna grassland ambience on a hot afternoon, dry grass rustling in a warm wind, cicadas, distant birds calling, no music"),
    *loop("amb_alpine", "high mountain ambience above the tree line, cold thin wind, a distant mountain stream, an alpine chough calling, no music"),
    *loop("amb_beach", "tropical beach ambience, gentle waves breaking on sand and drawing back, distant seagulls, light sea breeze, no music"),
]

# Music -----------------------------------------------------------------------------------------------------------
# Composed with the music API (POST /v1/music, model music_v2_5) from a composition plan: a list of chunks, each with
# its section name, length and styles. One theme for the whole game: age1_calm is composed first and stored by
# ElevenLabs (store_for_inpainting), then every other piece conditions its first chunk on the theme's statement
# (conditioning_ref, at most 30 s), so the same melody comes back while the instruments change from age to age.
# Instrumental: no lyrics in any chunk, vocals in the negative styles.
MUSIC_MODEL = "music_v2_5"
THEME = "age1_calm"
THEME_RANGE_MS = (22000, 52000)  # the "Main Theme" chunk of age1_calm (after a 20 s intro)
MUSIC_NEGATIVE = ["vocals", "singing", "lyrics", "spoken words", "choir singing words", "rap", "EDM drop", "dubstep", "comedic", "chiptune"]
MUSIC_COMMON = ["instrumental video game score", "real-time strategy game soundtrack", "recurring main theme melody", "D minor",
                "high quality production"]
AGE_STYLES = {
    1: ["contemporary organic orchestra", "acoustic guitar", "felt piano", "warm strings", "solo cello", "light hand percussion", "earthy and human"],
    2: ["hybrid orchestral score", "strings and french horns", "soft analog synth arpeggio", "warm synth bass pulse", "wider and brighter", "hopeful"],
    3: ["mostly electronic score", "analog synthesizer pads", "arpeggiated synthesizers", "airy wordless synth choir pad", "spacious reverb", "cosmic and expansive"],
    4: ["vast ambient electronic score", "shimmering evolving synth textures", "huge reverb", "deep sub bass", "ethereal wordless pad", "majestic and transcendent"],
}
TENSE_STYLES = {
    1: ["taiko and frame drums", "staccato strings ostinato", "low brass stabs"],
    2: ["hybrid trailer percussion", "staccato strings", "driving synth bass ostinato"],
    3: ["electronic drums", "pulsing synth bass", "aggressive synth arpeggios"],
    4: ["massive cinematic electronic percussion", "distorted sub bass pulses", "soaring synth lead"],
}
CALM_CHUNKS = [
    ("Intro", 20, ["soft opening", "theme hinted", "sparse"]),
    ("Main Theme", 40, ["main theme stated clearly by the lead instrument", "calm, contemplative", "80 BPM"]),
    ("Development", 40, ["variation of the main theme", "fuller arrangement", "gentle forward motion"]),
    ("Main Theme Reprise", 35, ["main theme returns, warm and full"]),
    ("Outro", 15, ["gentle ending", "last fragment of the theme", "decrescendo to silence"]),
]
TENSE_CHUNKS = [
    ("Intro", 10, ["tension rising", "pulsing rhythm starts"]),
    ("Main Theme", 40, ["main theme in a darker minor form on low instruments", "driving rhythm", "tense and urgent combat music", "120 BPM"]),
    ("Build", 35, ["intensity building", "rhythm gets denser"]),
    ("Climax", 35, ["full intensity", "main theme on high instruments", "battle"]),
    ("Outro", 15, ["final hits", "ending", "decrescendo"]),
]


def piece(cue: str, chunks: list, styles: list[str], strength: str = "high", condition: str = THEME) -> Item:
    """A piece of music: the first chunk carries the common and the age's styles, the later ones only their own direction."""
    plan = [(name, sec, (MUSIC_COMMON + styles + local) if i == 0 else local) for i, (name, sec, local) in enumerate(chunks)]
    summary = ", ".join(styles)
    return Item(cue, "music", 0, "music", summary, plan=plan, condition="" if cue == condition else condition, strength=strength)


MUSIC: list[Item] = [
    # The theme first: everything else is conditioned on it.
    piece("age1_calm", CALM_CHUNKS, AGE_STYLES[1] + ["calm, building and exploring"]),
    *[piece(f"age{a}_calm", CALM_CHUNKS, AGE_STYLES[a] + ["calm, building and exploring"]) for a in (2, 3, 4)],
    *[piece(f"age{a}_tense", TENSE_CHUNKS, AGE_STYLES[a] + TENSE_STYLES[a] + ["tense, urgent, dark"]) for a in (1, 2, 3, 4)],
    piece("menu", [("Intro", 15, ["soft opening", "theme hinted"]), ("Main Theme", 45, ["main theme stated clearly", "calm, inviting"]),
                   ("Outro", 20, ["gentle ending", "decrescendo to silence"])],
          ["orchestral strings and piano with a subtle synth pad", "from the present toward the stars", "inviting, hopeful", "80 BPM"]),
    piece("victory", [("Fanfare", 10, ["short triumphant statement of the main theme", "major key resolution", "brass and strings", "final chord ringing out"])],
          ["orchestral with a synth shimmer", "triumphant, proud"]),
    piece("defeat", [("Lament", 10, ["short sombre statement of the main theme", "slow, falling", "solo cello and low strings", "final chord fading out"])],
          ["orchestral", "sorrowful, resigned"]),
]

# Voices ----------------------------------------------------------------------------------------------------------
# The announcer is a French voice of the ElevenLabs voice library. Unit voices are characters designed for the game
# from a description (Voice Design, POST /v1/text-to-voice/design, then saved with POST /v1/text-to-voice): nobody
# real is imitated. Their ids live in the manifest ("cast"), so a character is designed once.
LIBRARY_VOICES = {"anna": "PSVUmed8NvS8aUA3d5oO"}  # Anna, female, narrator: the announcer
DESIGN_MODEL, CAST_TTS_MODEL = "eleven_ttv_v3", "eleven_v3"

# name -> (description for Voice Design, sample text it reads, radio effect: 0 none, 1 field radio, 2 ship's radio)
CAST = {
    "paysan_sud_ouest": ("A 55-year-old French farmer from the rural South-West of France, gruff but jovial, deep rough voice, "
                         "strong rolling rural South-West accent, unhurried, sighs a lot, warm and funny, never mean.",
                         "Ah bé oui, encore du bois ! Bon, j'y vais, hein, mais doucement. Le dos, il est plus tout jeune, vous savez. Allez, c'est parti, on va pas y passer la nuit !", 0),
    "ouvriere_nord": ("A 40-year-old French factory worker from the North of France, cheeky and loud, quick laugh, "
                      "strong friendly northern French accent, energetic and good-humoured, a bit sassy.",
                      "Ouais ouais, j'y vais ! Hé, vous croyez qu'il pousse tout seul, le blé ? Allez, on s'y met, et après on boit un café, hein, c'est mérité !", 0),
    "apprenti_marseille": ("A 22-year-old apprentice builder from Marseille, sing-song Marseille accent, enthusiastic but a bit lazy, "
                           "playful, exaggerates everything, laughs easily, bright young male voice.",
                           "Oh fan de chichourle, encore du travail ? Bon, d'accord, j'y vais ! C'est parti mon kiki, on va leur construire un truc de fou, vous allez voir !", 0),
    "sergent": ("A 45-year-old French army sergeant, hoarse gravelly voice, authoritative, shouts orders over the noise of battle, "
                "short and clipped, seasoned and tough.",
                "Bien reçu ! Section, en position ! On bouge, on bouge, on bouge ! Gardez vos distances et pas un bruit, compris ? Au contact, feu à volonté !", 1),
    "jeune_soldat": ("A 24-year-old French soldier, eager and a little nervous, clear tense young male voice, speaks fast, "
                     "keen to do well, slightly breathless.",
                     "À vos ordres, chef ! On y va, on y va ! Euh, bien reçu, on se met en position tout de suite. Contact à droite ! Je le vois, je le vois !", 1),
    "caporale": ("A 35-year-old French army corporal, a woman with a low dry firm voice, determined and unflappable, "
                 "terse military tone, a hint of dark humour.",
                 "Caporale, j'écoute. Bien reçu, on avance. Restez groupés, et pas d'héroïsme. Cible en vue, on engage. Allez, tout le monde rentre en entier !", 1),
    "chef_de_char": ("A 50-year-old French tank commander, deep gravelly smoker's voice, calm and unshakeable, "
                     "speaks slowly with authority, dry humour.",
                     "Équipage paré. Moteur chaud. Bien reçu, on roule. Pilote, en avant, doucement. Cible acquise. Feu ! Au but. Bon, on ne va pas en faire une histoire.", 1),
    "pilote_blinde": ("A 30-year-old French armoured vehicle driver, energetic and cocky, laughs in the action, "
                      "fast talking, a daredevil who loves speed, rough cheerful male voice.",
                      "Ha ! Accrochez-vous, on fonce ! Bien reçu, plein gaz ! Cible en vue, on leur rentre dedans ! Ouais ! C'est ça qu'on aime, chef, du terrain et du bruit !", 1),
    "commandante": ("A 45-year-old French starship captain, a woman with a calm, low, commanding voice, cool and precise, "
                    "unhurried, absolute confidence.",
                    "Passerelle, j'écoute. Trajectoire calculée, on s'y rend. Boucliers en place. Cible verrouillée. Ouverture du feu. Bien. Personne ne panique sur mon vaisseau.", 2),
    "pilote_spatial": ("A 28-year-old French space fighter pilot, confident and relaxed, a bit of a show-off, "
                       "smiling voice, quick and casual, male.",
                       "Ici escadrille, je vous reçois cinq sur cinq. Cap verrouillé, propulsion à fond ! Cible verrouillée, je m'en occupe. Trop facile. On rentre à la maison ?", 2),
}

# Voices of a nation, in its language: the same roles and spirit as the French cast (workers with character, soldiers,
# crews and ships on the radio), plus an announcer of their own. Native speakers of a standard accent: no caricature.
US = "native American English speaker, General American accent"
ZH = "native speaker of standard Mandarin Chinese (Putonghua), speaks only Mandarin"
CAST |= {
    "usa_contremaitre": (f"A 50-year-old American construction foreman, easygoing and deadpan, dry wit, warm gravelly baritone, never in a hurry, {US}.",
                         "Yeah, yeah, I hear you. More lumber, huh? Sure thing, boss. We'll get it done, we always do. Just don't ask me to hurry, my back's got opinions.", 0),
    "usa_fermiere": (f"A 35-year-old American farmer, a woman, upbeat and quick-witted, cheerful, slightly raspy energetic voice, laughs easily, {US}.",
                     "Oh, you need me again? Ha! Alright, alright, I'm coming. Those fields won't plow themselves, and neither will I, but hey, let's go!", 0),
    "usa_sergent": (f"A 45-year-old American army sergeant, a man with a gruff commanding voice, short clipped orders shouted over noise, seasoned and tough, {US}.",
                    "Copy that! Squad, on me! Move, move, move! Keep your spacing and stay sharp. Contact front! Open fire, weapons free!", 1),
    "usa_soldate": (f"A 26-year-old American soldier, a woman, alert and focused, firm clear voice, quick and professional, {US}.",
                    "Ready, sir! Moving to position now. Eyes up, I've got movement on the left. Engaging! Target down, area clear.", 1),
    "usa_chef_de_char": (f"A 40-year-old American tank commander, a man with a calm low steady voice, laconic, cool under pressure, {US}.",
                         "Tank crew ready. Engine's warm. Copy, rolling out, nice and easy. Target acquired. Fire. Good hit. Moving on.", 1),
    "usa_pilote_blinde": (f"A 30-year-old American armored vehicle driver, a man, cocky and energetic, fast talking, grins through the action, {US}.",
                          "Hold on tight, we're going in! Full speed! Ha, target in sight, let's roll right over them! Woo, that's what I'm talking about!", 1),
    "usa_capitaine": (f"A 50-year-old American starship captain, a man with a calm authoritative baritone, measured and unflappable, {US}.",
                      "Bridge here. Course plotted, all systems green. Shields up. Target locked. Open fire. Steady, everyone, we've done this before.", 2),
    "usa_pilote_spatial": (f"A 29-year-old American space fighter pilot, a woman, confident and breezy, quick and playful, {US}.",
                           "Squadron leader, reading you loud and clear. Course locked, engines at full! Target locked, I've got this. Too easy. Heading home?", 2),
    "usa_annonce": (f"A 40-year-old American announcer, a woman with a clear, composed, authoritative voice, calm urgency, broadcast quality, {US}.",
                    "Attention. We are under attack. Our civilization has entered a new age. Warning: the enemy has launched a great project.", 0),
    "china_gongtou": (f"A 50-year-old Chinese construction foreman, a man, easygoing and dryly funny, warm husky voice, never in a hurry, {ZH}.",
                      "好嘞好嘞，听见了。又要木头啊？行，老板，交给我们吧。活儿我们肯定干完，就是别催我，我这老腰可有意见了。慢慢来，比较快嘛，对不对？走吧走吧，干活儿去咯！先把这堆木头搬过去，再把墙砌起来，天黑之前肯定能完工，你就放心吧。", 0),
    "china_nongfu": (f"A 38-year-old Chinese farmer, a woman, upbeat and quick-witted, cheerful bright energetic voice, laughs easily, {ZH}.",
                     "哎，又叫我呀？哈哈，好好好，我这就来！地里的庄稼可不会自己长，咱们得抓紧时间。今天天气这么好，大家一起加油干，干完了回家吃饭，多好啊！走吧走吧！今年的收成一定不错，等丰收了，我请大家喝茶，再给孩子们做点好吃的。", 0),
    "china_banzhang": (f"A 42-year-old Chinese army squad leader, a man with a firm loud commanding voice, short clipped orders, seasoned and steady, {ZH}.",
                       "收到！全班跟我来！快，快，快！保持距离，注意隐蔽，不要出声。前方发现敌人！准备战斗，听我命令，开火！好，继续前进，大家都给我打起精神来！检查弹药，注意掩护，谁也不许掉队，完成任务以后我们一起回营地休息。", 1),
    "china_xinbing": (f"A 22-year-old Chinese soldier, a young man, eager and a little nervous, clear quick voice, keen to do well, {ZH}.",
                      "到！是，班长！我们马上出发，马上就位！报告，左边好像有动静，我看见了，我看见了！准备攻击！目标已经被消灭了，这一片安全了，请指示下一步行动！班长，我第一次上前线，有点紧张，不过我一定会努力的，绝对不给大家拖后腿！", 1),
    "china_chezhang": (f"A 45-year-old Chinese tank commander, a man with a calm low steady voice, laconic, unshakeable, {ZH}.",
                       "车组准备完毕，引擎已经热好了。收到，前进，慢一点，稳一点。发现目标，目标锁定，开炮！命中目标。好，不要停，继续前进，保持队形，注意两侧的情况。装填手，准备下一发炮弹。驾驶员，不用着急，稳住方向，我们一步一步来。", 1),
    "china_jiashiyuan": (f"A 30-year-old Chinese armored vehicle driver, a woman, energetic and bold, fast talking, loves speed, {ZH}.",
                         "大家坐稳了，我们冲进去！全速前进！哈哈，看见目标了，直接压上去！太痛快了，这才叫开车嘛！再来一次，我还能更快，你们可别晕车啊！这辆车我开了好多年了，什么路都走过，山路、河滩、沙漠，没有我开不过去的地方。", 1),
    "china_jianzhang": (f"A 45-year-old Chinese starship captain, a woman with a calm, low, commanding voice, cool and precise, {ZH}.",
                        "舰桥收到。航线已经设定，所有系统正常。护盾开启。目标锁定，开火。大家保持冷静，按计划行动，我们以前也遇到过这种情况，没有问题的。导航员，报告距离。通讯员，通知舰队其他飞船跟上我们。全体人员，各就各位，准备出发。", 2),
    "china_feixingyuan": (f"A 28-year-old Chinese space fighter pilot, a man, confident and relaxed, a bit of a show-off, smiling voice, {ZH}.",
                          "这里是飞行中队，信号清楚。航向锁定，引擎全开！目标锁定，交给我吧。太简单了，一点难度都没有。任务完成，我们回家吧？今天晚上我请大家吃饭！说真的，这艘战机是整个舰队里最快的，再给我一次机会，我还能飞得更漂亮。", 2),
    "china_bobao": (f"A 40-year-old Chinese announcer, a man with a clear, composed, authoritative voice, calm urgency, broadcast quality, {ZH}.",
                    "请注意，请注意。我们遭到攻击，请立即做好防御准备。我们的文明已经进入了一个新的时代。警告：敌人启动了伟大工程，请密切关注敌方的动向。重复一遍，请所有单位提高警惕，随时听候指挥中心的命令。播报完毕，谢谢。", 0),
}

# The alerts' announcers: a duty officer in a crisis room for each language, grave and pressing, never smiling (Hugo found
# the library announcer and the first nation announcers too cheerful for "we are under attack", 11/12).
# "Low", "deep", "tense" or "clipped" in a description gave whispered voices (annonce_alerte, usa_alerte, china_alerte,
# then annonce_crise, usa_crise, china_crise, 11/12, left in the account; a French annonce_veille was refused, not saved):
# the tone goes in the lines' tags, the voice is a plain clear broadcaster's, like the announcers that came out well.
ALERT = "a clear, firm, authoritative speaking voice, broadcast quality, stern and serious, never cheerful"
ALERT_CAST = {"usa_veille"}  # French: Anna, whose eleven_v3 takes with [serious] came out grave
CAST |= {
    "usa_veille": (f"A 45-year-old American military watch officer making announcements in a command center, a man with {ALERT}, {US}.",
                   "Alert. We are under attack, I repeat, we are under attack. All units to defensive positions, now. Warning, the enemy has launched a great project. A new age has begun.", 0),
}

# family -> (cast, {kind: lines}). Audio tags in brackets ([sighs], [laughs], [shouts]...) are read by eleven_v3.
# Every voice of a family says every line. Files: voice/<kind>_<family>_<n>.ogg, announce_<kind>_<n>.ogg for the announcer.
LINES = {
    "civil": (["paysan_sud_ouest", "ouvriere_nord", "apprenti_marseille"], {
        "select": ["[sighs] Ouais ?", "Quoi encore ?", "Oui patron ?", "[laughs] On est là !", "Hm ? Je vous écoute, hein."],
        "move": ["[sighs] Ouais ouais, j'y vais...", "C'est parti mon kiki !", "Bon, bon, d'accord.", "J'y cours, j'y cours ! [out of breath]"],
        "work": ["Encore du bois ? [sighs]", "Au boulot...", "Allez, on s'y met !", "Ça va être du beau travail, ça !"],
        "attack": ["Avec ma pelle ?!", "[nervous laugh] Si vous le dites...", "Bon... à la charge !"],
    }),
    "soldier": (["sergent", "jeune_soldat", "caporale"], {
        "select": ["[shouts] J'écoute !", "Prêt !", "Ordres ?", "[shouts] À vos ordres !"],
        "move": ["[shouts] Bien reçu !", "En position !", "[shouts] On bouge, on bouge !", "Compris, on y va !"],
        "attack": ["[urgent] [shouts] On y va !", "[urgent] [shouts] Feu à volonté !", "[urgent] [shouts] Au contact !"],
    }),
    "crew": (["chef_de_char", "pilote_blinde"], {
        "select": ["Équipage paré !", "Moteur chaud, chef !", "Blindé, j'écoute.", "On vous reçoit !"],
        "move": ["[shouts] En avant, toute !", "Bien reçu, on roule.", "Cap confirmé !", "On s'y rend."],
        "attack": ["[shouts] Cible acquise !", "[shouts] Feu !", "On engage !"],
    }),
    "space": (["commandante", "pilote_spatial"], {
        "select": ["Passerelle, j'écoute.", "Vaisseau paré.", "Je vous reçois.", "Systèmes au vert."],
        "move": ["Trajectoire calculée.", "Cap verrouillé, on y va !", "Bien reçu, manœuvre engagée.", "Propulsion à fond !"],
        "attack": ["Cible verrouillée !", "Ouverture du feu !", "Engagement, maintenant !"],
    }),
    # An exclamation mark sent the voice up (a cheerful alarm, Hugo 11/12): the alerts end on a period, said [serious].
    "announce": (["anna"], {
        # A general's tone (Hugo 11/12): alarming but controlled and authoritative, no panic, no enthusiasm.
        "attack": ["[serious] [commanding] Contact. Des troupes ennemies franchissent nos lignes.", "[serious] [commanding] Alerte : notre territoire est attaqué.",
                   "[serious] [commanding] Nous sommes attaqués. Toutes les unités en position de défense."],
        "age": ["[serious] Nouvel âge atteint.", "[serious] Notre civilisation entre dans un nouvel âge.", "[serious] Un nouvel âge commence."],
        "planetary": ["[serious] [worried] L'ennemi lance un grand projet.", "[serious] [worried] Attention. L'ennemi lance un grand projet.", "[serious] [worried] Alerte. Un grand projet ennemi a commencé."],
    }),
}


# nation -> family -> (cast, {kind: lines}): a few simple words in the nation's language, 3 to 5 per kind. Unlike the
# French cast, each line is said once, by the family's voices in turn. Files: voice/<nation>/<cue>_<n>.ogg; the game
# plays them for a player of that nation only with the setting AudioSettings.NationVoices, off by default (Hugo 11/12:
# French players only for now); otherwise, and for every other nation, the French ones (AudioCatalog.Streams).
NATION_LINES = {
    "usa": {
        "civil": (["usa_contremaitre", "usa_fermiere"], {
            "select": ["Yeah, boss?", "[sighs] What now?", "Yep, I'm here.", "[laughs] Ready when you are!"],
            "move": ["On my way.", "Alright, alright, I'm going!", "[sighs] Sure thing.", "Heading out!"],
            "work": ["Back to work.", "More lumber? [sighs] Okay.", "Let's get it done!", "On it, boss!"],
            "attack": ["With a shovel?!", "Uh... charge?", "[nervous laugh] If you say so.", "Okay, here goes nothing!"],
        }),
        "soldier": (["usa_sergent", "usa_soldate"], {
            "select": ["[shouts] Sir!", "Ready!", "Orders?", "Standing by!"],
            "move": ["[shouts] Copy that!", "Moving out!", "On the move!", "Roger, moving!"],
            "attack": ["[urgent] [shouts] Open fire!", "[urgent] [shouts] Engaging!", "[urgent] [shouts] Weapons free!", "[urgent] Contact!"],
        }),
        "crew": (["usa_chef_de_char", "usa_pilote_blinde"], {
            "select": ["Tank ready.", "Engine's hot!", "Crew standing by.", "Go ahead!"],
            "move": ["Rolling out.", "[shouts] Full speed!", "Copy, moving.", "On our way!"],
            "attack": ["Target acquired.", "[shouts] Let's roll!", "Fire.", "[laughs] Engaging!"],
        }),
        "space": (["usa_capitaine", "usa_pilote_spatial"], {
            "select": ["Bridge here.", "I read you.", "Ship ready.", "Loud and clear!"],
            "move": ["Course plotted.", "Engines at full!", "Adjusting course.", "On my way!"],
            "attack": ["Target locked.", "Opening fire!", "Weapons hot.", "Engaging now!"],
        }),
        "announce": (["usa_veille"], {
            "attack": ["[serious] [urgent] Alert. We are under attack.", "[serious] [urgent] Our territory is under attack.", "[serious] [urgent] Alert. Enemy forces are attacking."],
            "age": ["[serious] A new age has begun.", "[serious] Our civilization enters a new age.", "[serious] We have reached a new age."],
            "planetary": ["[serious] [worried] The enemy has launched a great project.", "[serious] [worried] The enemy is building a wonder.", "[serious] [worried] Warning. An enemy great project has begun."],
        }),
    },
    "china": {
        "civil": (["china_gongtou", "china_nongfu"], {
            "select": ["嗯？老板？", "[sighs] 又怎么了？", "在呢，您说。", "[laughs] 来了来了！"],
            "move": ["好嘞，这就去。", "行行行，我走！", "[sighs] 知道啦。", "出发！"],
            "work": ["开始干活儿咯！", "又砍树啊？[sighs] 好吧。", "加油干！", "交给我吧！"],
            "attack": ["拿锄头上？！", "啊？冲……冲啊！", "[nervous laugh] 您说了算。", "好，拼了！"],
        }),
        "soldier": (["china_banzhang", "china_xinbing"], {
            "select": ["班长，我在！", "准备好了！", "请下命令！", "随时待命！"],
            "move": ["收到，马上出发！", "出发！", "全体前进！", "明白，行动！"],
            "attack": ["[urgent] 开火！开火！", "[urgent] 冲啊！冲上去！", "[urgent] 自由射击！", "[urgent] 发现敌人！"],
        }),
        "crew": (["china_chezhang", "china_jiashiyuan"], {
            "select": ["坦克就位。", "引擎已启动！", "车组待命。", "请讲！"],
            "move": ["收到，前进。", "[shouts] 全速前进！", "明白，出发。", "马上就到！"],
            "attack": ["目标锁定。", "[shouts] 压上去！", "开炮！开炮！", "冲过去！"],
        }),
        "space": (["china_jianzhang", "china_feixingyuan"], {
            "select": ["舰桥收到。", "信号清楚。", "飞船已经准备好了。", "我听到了！"],
            "move": ["航线已设定。", "引擎全开！", "调整航向。", "正在前往！"],
            "attack": ["目标锁定。", "开火！", "武器就绪。", "开始攻击！"],
        }),
        # Kept from the first pass: the graver china_veille takes (11/12) were heard wrong by Whisper (0.12 to 0.71).
        "announce": (["china_bobao"], {
            "attack": ["我们遭到攻击！", "我们的领土遭到攻击！", "敌军正在进攻！"],
            "age": ["我们进入了新时代。", "我们的文明迈入新时代。", "新时代到来了！"],
            "planetary": ["敌人启动了伟大工程！", "敌人正在建造奇观！", "警告：敌方伟大工程已经开始！"],
        }),
    },
}


def cue_of(family: str, kind: str) -> str:
    return f"announce_{kind}" if family == "announce" else f"{kind}_{family}"


def takes_of(family: str, line: str) -> int:
    """Lines under fire and the French attack alerts: three takes, other alerts: two, the most sober kept (gravity); the rest: one."""
    return 3 if "[commanding]" in line or "[urgent]" in line and family != "announce" else 2 if family == "announce" else 1


def voice_items() -> list[Item]:
    items = []
    for family, (voices, kinds) in LINES.items():
        for kind, lines in kinds.items():
            n = 0
            for voice in voices:
                for line in lines:
                    n += 1
                    radio = CAST[voice][2] if voice in CAST else 0
                    items.append(Item(cue_of(family, kind), "voice", n, "voice", line, voice=voice, radio=radio, takes=takes_of(family, line)))
    for nation, families in NATION_LINES.items():
        for family, (voices, kinds) in families.items():
            for kind, lines in kinds.items():
                for n, line in enumerate(lines):
                    voice = voices[n % len(voices)]
                    items.append(Item(cue_of(family, kind), f"voice/{nation}", n + 1, "voice", line, voice=voice, radio=CAST[voice][2],
                                      takes=takes_of(family, line)))
    return items


ALL = SOUNDS + MUSIC + voice_items()

# Generation ---------------------------------------------------------------------------------------------------

_lock = threading.Lock()


def load_manifest() -> dict:
    if MANIFEST.exists():
        return json.loads(MANIFEST.read_text())
    return {"generations": 0, "files": {}}


def save_manifest(m: dict) -> None:
    MANIFEST.parent.mkdir(parents=True, exist_ok=True)
    MANIFEST.write_text(json.dumps(m, ensure_ascii=False, indent=1, sort_keys=True) + "\n")


def post(path: str, body: dict, key: str) -> bytes:
    return post_full(path, body, key)[0]


def post_full(path: str, body: dict, key: str) -> tuple[bytes, dict]:
    """The answer and its headers (the music API names the song it stored in "song-id")."""
    req = urllib.request.Request(API + path, data=json.dumps(body).encode(), method="POST",
                                 headers={"xi-api-key": key, "Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=600) as r:
        return r.read(), {k.lower(): v for k, v in r.headers.items()}


def pcm_to_wav(pcm: bytes) -> bytes:
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm)
    return buf.getvalue()


def design_cast(manifest: dict, key: str) -> None:
    """
    Designs and saves each character voice not yet in the manifest. A design is one generation and gives three previews:
    the one kept is the first, or for an alert voice the most voiced (a "low, tense" description can give a whisper).
    """
    cast = manifest.setdefault("cast", {})
    for name, (description, sample, radio) in CAST.items():
        if name in cast:
            continue
        body = {"voice_description": description, "model_id": DESIGN_MODEL, "text": sample}
        previews = json.loads(post("/v1/text-to-voice/design?output_format=mp3_44100_128", body, key))["previews"]
        chosen = previews[0]
        if name in ALERT_CAST:
            shares = [tone(decode_mp3(base64.b64decode(p["audio_base_64"])), SR)["voiced_share"] for p in previews]
            chosen = previews[int(np.argmax(shares))]
            with _lock:
                manifest["generations"] += 1
                save_manifest(manifest)
            if max(shares) < VOICED_MIN:
                print(f"ÉCHEC {name}: les trois essais sont chuchotés ou rauques (part voisée {max(shares):.2f}), voix non enregistrée")
                continue
        (RAW / "cast").mkdir(parents=True, exist_ok=True)
        (RAW / "cast" / f"{name}.mp3").write_bytes(base64.b64decode(chosen["audio_base_64"]))
        saved = json.loads(post("/v1/text-to-voice", {"voice_name": f"Kardashev - {name}", "voice_description": description,
                                                      "generated_voice_id": chosen["generated_voice_id"]}, key))
        with _lock:
            manifest["generations"] += 0 if name in ALERT_CAST else 1
            cast[name] = {"voice_id": saved["voice_id"], "description": description, "sample": sample, "model": DESIGN_MODEL,
                          "radio": radio, "date": dt.date.today().isoformat()}
            save_manifest(manifest)
        print(f"[voix créée] {name}")


def decode_mp3(data: bytes) -> np.ndarray:
    out = subprocess.run(["ffmpeg", "-v", "error", "-i", "pipe:0", "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                         input=data, capture_output=True, check=True).stdout
    return np.frombuffer(out, dtype=np.float32).astype(np.float64)


def voice_id(name: str, manifest: dict) -> str:
    return LIBRARY_VOICES.get(name) or manifest["cast"][name]["voice_id"]


TAKE_STABILITY = 0.5  # eleven_v3 "Natural": follows the [urgent] or [serious] tags without drifting
VOICED_MIN = 0.2  # voiced share (measure.tone): whispers measured 0.01 to 0.16, spoken lines 0.26 (a low man) to 0.8


def gravity(wav: bytes) -> float:
    """
    How light a take sounds, lower is graver (measure.tone): rise from the first to the last third plus half the pitch
    spread, in semitones, plus the median pitch in semitones above 100 Hz. Only compares takes of one line by one voice:
    a cheerful or questioning delivery rises, moves and sits higher. A proxy, not an ear.
    """
    t = tone(np.frombuffer(wav[44:], dtype=np.int16).astype(np.float64) / 32768, SR)
    if t["voiced_share"] < VOICED_MIN:
        return 1000 - 100 * t["voiced_share"]  # a whisper or a breath: never kept over a spoken take
    return t["rise_st"] + 0.5 * t["spread_st"] + 12 * np.log2(t["median_hz"] / 100)


def music_plan(item: Item, manifest: dict) -> list[dict]:
    """The composition plan sent for a piece: its first chunk is conditioned on the theme already composed."""
    chunks = []
    for i, (section, seconds, styles) in enumerate(item.plan):
        chunk = {"text": f"[{section}]", "duration_ms": seconds * 1000, "positive_styles": styles,
                 "negative_styles": MUSIC_NEGATIVE, "context_adherence": "high"}
        if i == 0 and item.condition:
            start, end = THEME_RANGE_MS
            song = manifest["files"][f"music/{item.condition}.ogg"]["song_id"]
            chunk |= {"conditioning_ref": {"song_id": song, "range": {"start_ms": start, "end_ms": end}}, "condition_strength": item.strength}
        chunks.append(chunk)
    return chunks


def generate(item: Item, key: str, manifest: dict) -> dict:
    """Asks ElevenLabs for one file and returns what the manifest records about it."""
    if item.kind == "music":
        plan = music_plan(item, manifest)
        body = {"composition_plan": {"chunks": plan}, "model_id": MUSIC_MODEL, "store_for_inpainting": True}
        data, headers = post_full("/v1/music?output_format=mp3_44100_192", body, key)
        info = {"api": "music", "model": MUSIC_MODEL, "prompt": item.text, "plan": plan, "song_id": headers.get("song-id", ""),
                "condition": item.condition, "condition_strength": item.strength}
    elif item.kind == "voice":
        # Audio tags ([serious], [urgent]) are only read by eleven_v3: a library voice with tags goes through it too.
        model = TTS_MODEL if item.voice in LIBRARY_VOICES and "[" not in item.text else CAST_TTS_MODEL
        vid = voice_id(item.voice, manifest)
        body = {"text": item.text, "model_id": model}
        if item.takes > 1:
            body["voice_settings"] = {"stability": TAKE_STABILITY}
        takes = [pcm_to_wav(post(f"/v1/text-to-speech/{vid}?output_format=pcm_44100", body, key)) for _ in range(item.takes)]
        scores = [gravity(t) for t in takes]
        best = int(np.argmin(scores))
        data = takes[best]
        info = {"api": "text-to-speech", "model": model, "voice": item.voice, "voice_id": vid, "text": item.text}
        if item.takes > 1:
            info |= {"takes": item.takes, "take_kept": best + 1, "gravity": [round(s, 1) for s in scores], "stability": TAKE_STABILITY}
    else:
        body = {"text": item.text, "model_id": SFX_MODEL, "duration_seconds": item.duration,
                "prompt_influence": item.influence, "loop": item.kind == "loop"}
        data = post("/v1/sound-generation?output_format=wav_44100", body, key)
        info = {"api": "sound-generation", "model": SFX_MODEL, "prompt": item.text, "duration_seconds": item.duration,
                "prompt_influence": item.influence, "loop": item.kind == "loop"}
    item.raw.parent.mkdir(parents=True, exist_ok=True)
    item.raw.write_bytes(data)
    info["date"] = dt.date.today().isoformat()
    return info


# Preparation ------------------------------------------------------------------------------------------------------

def decode(path: Path, stereo: bool, lowpass: float, highpass_hz: float = 0) -> np.ndarray:
    chain = ([f"lowpass=f={lowpass}:poles=2"] if lowpass else []) + ([f"highpass=f={highpass_hz}:poles=2"] if highpass_hz else [])
    filters = ["-af", ",".join(chain)] if chain else []
    out = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), *filters, "-ac", "2" if stereo else "1", "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    x = np.frombuffer(out, dtype=np.float32).astype(np.float64)
    return x.reshape(-1, 2) if stereo else x


def highpass(x: np.ndarray, hz: float) -> np.ndarray:
    """One-pole high-pass: removes rumble and DC without colouring the sound."""
    a = np.exp(-2 * np.pi * hz / SR)
    y = np.empty_like(x)
    prev_x = prev_y = 0.0
    for i, v in enumerate(x):
        prev_y = a * (prev_y + v - prev_x)
        prev_x = v
        y[i] = prev_y
    return y


def trim(x: np.ndarray, onset_db: float, preroll: float) -> np.ndarray:
    """Cuts what comes before the first sample over onset_db (keeping preroll seconds) and the tail under -50 dB of the peak."""
    level = np.abs(x)
    peak = level.max()
    if peak == 0:
        return x
    loud = np.nonzero(level > peak * 10 ** (onset_db / 20))[0]
    tail = np.nonzero(level > peak * 10 ** (-50 / 20))[0]
    start = max(0, loud[0] - int(preroll * SR))
    end = min(len(x), tail[-1] + int(0.03 * SR))
    return x[start:end].copy()


def seamless(x: np.ndarray, seconds: float = 1.5) -> np.ndarray:
    """Folds the last seconds over the first with an equal-power crossfade: the end flows into the start."""
    f = int(seconds * SR)
    y = x[: len(x) - f].copy()
    t = np.linspace(0, np.pi / 2, f)[:, None]
    y[:f] = x[:f] * np.sin(t) + x[len(x) - f:] * np.cos(t)
    return y


def normalize(x: np.ndarray, target: float, is_loop: bool) -> tuple[np.ndarray, float]:
    """Gain to reach the loudness target, capped so the true peak stays under the ceiling. Returns the gain in dB."""
    with tempfile.NamedTemporaryFile(suffix=".wav") as tmp:
        sf.write(tmp.name, x.astype(np.float32), SR)
        m_max, integrated = loudness(Path(tmp.name), x.ndim == 1)
    gain = target - (integrated if is_loop else m_max)
    tp = 20 * np.log10(max(true_peak(x.reshape(len(x), -1)), 1e-9))
    gain = min(gain, TRUE_PEAK_MAX - 0.3 - tp)
    return x * 10 ** (gain / 20), gain


def write_ogg(path: Path, x: np.ndarray, compression: float = 0.45) -> None:
    """Vorbis can overshoot on sharp transients: a file whose decoded true peak passes the ceiling is scaled and encoded again."""
    path.parent.mkdir(parents=True, exist_ok=True)
    for _ in range(4):
        # In blocks: libsndfile writes an empty Vorbis file when handed minutes of stereo in one call.
        with sf.SoundFile(path, "w", SR, 1 if x.ndim == 1 else x.shape[1], subtype="VORBIS", format="OGG", compression_level=compression) as f:
            for at in range(0, len(x), 1 << 16):
                f.write(x[at:at + (1 << 16)].astype(np.float32))
        decoded, _ = sf.read(path, always_2d=True)
        tp = true_peak(decoded)
        if tp <= 10 ** (TRUE_PEAK_MAX / 20):
            break
        x = x * (10 ** ((TRUE_PEAK_MAX - 0.3) / 20) / tp)
    Path(str(path) + ".import").write_text('[remap]\n\nimporter="keep"\n')


RADIO_CHAIN = "highpass=f=300:poles=2,highpass=f=300:poles=2,lowpass=f=3000:poles=2,lowpass=f=3000:poles=2,volume={drive}dB,asoftclip=type=tanh,volume=-{drive}dB"


def squelch(n: int, rng: np.random.Generator, level: float) -> np.ndarray:
    """The key-up or release of a radio: a click and a short burst of static that dies away."""
    burst = rng.standard_normal(n) * np.exp(-np.arange(n) / (0.35 * n)) * level
    burst[:int(0.002 * SR)] += level * 1.5
    return burst


def radio(x: np.ndarray, level: int, seed: int) -> np.ndarray:
    """
    A voice heard through a radio: squelch at the start and the end, a bed of hiss under the voice (crackle too on
    a ship), then ffmpeg bands everything to 300-3000 Hz and saturates it lightly.
    """
    rng = np.random.default_rng(seed)
    peak = np.max(np.abs(x))
    head, tail = squelch(int(0.03 * SR), rng, 0.25 * peak), squelch(int(0.06 * SR), rng, 0.35 * peak)
    # The squelch touches the speech and the hiss runs under all of it: one transmission, never a blip on its own.
    y = np.concatenate([head, x, tail])
    # Loud enough to stay over -45 dBFS once band-limited: the hiss is heard, so the squelch belongs to the voice.
    hiss = rng.standard_normal(len(y)) * peak * (0.05 if level == 1 else 0.08)
    if level == 2:
        crackle = (rng.random(len(y)) < 25 / SR) * rng.standard_normal(len(y)) * peak * 0.35
        hiss += crackle
    y += hiss
    with tempfile.TemporaryDirectory() as d:
        src, dst = Path(d) / "in.wav", Path(d) / "out.wav"
        sf.write(src, y.astype(np.float32), SR)
        subprocess.run(["ffmpeg", "-v", "error", "-i", str(src), "-af", RADIO_CHAIN.format(drive=6 if level == 1 else 9), str(dst)], check=True)
        out, _ = sf.read(dst)
    return out


def soft_edges(x: np.ndarray, fade_in: float, fade_out: float) -> np.ndarray:
    """Raised-cosine fades, then 10 ms of true zero at both ends: a player never starts or stops on a click."""
    y = x.copy()
    for n, sl, ramp in ((int(fade_in * SR), slice(0, None), 1), (int(fade_out * SR), slice(None, None), -1)):
        n = min(n, len(y) // 3)
        if n <= 0:
            continue
        curve = 0.5 - 0.5 * np.cos(np.linspace(0, np.pi, n))
        if y.ndim == 2:
            curve = curve[:, None]
        if ramp == 1:
            y[:n] *= curve
        else:
            y[len(y) - n:] *= curve[::-1]
    margin = np.zeros((int(0.01 * SR), *y.shape[1:]))
    return np.concatenate([margin, y, margin])


def clean_voice(x: np.ndarray) -> np.ndarray:
    """
    A voice as ElevenLabs gives it, cleaned: the isolated blips it sometimes leaves before or after the speech are
    removed (measure.edge_bursts), then the silence is cut at -50 dBFS keeping 30 ms before the speech and 60 ms after.
    Thresholds are read on a copy brought to a -3 dBFS peak, the level the file will roughly end at.
    """
    scaled = x * (10 ** (-3 / 20) / max(np.max(np.abs(x)), 1e-9))
    frame = int(SR * FRAME_MS / 1000)
    for _ in range(3):
        bursts = edge_bursts(scaled, SR)
        if not bursts:
            break
        for first, last in bursts:
            scaled[first * frame:(last + 1) * frame] = 0
            x = x.copy()
            x[first * frame:(last + 1) * frame] = 0
    level = frames_db(scaled, SR)
    on = np.nonzero(level > -50)[0]
    if len(on) == 0:
        return x
    start = max(0, on[0] * frame - int(0.03 * SR))
    end = min(len(x), (on[-1] + 1) * frame + int(0.06 * SR))
    return x[start:end]


def prepare_music(item: Item) -> float:
    """Stereo, rumble and DC out, leading silence cut, a short fade in and a long fade out (the game plays a piece once,
    then leaves a silence), integrated loudness at MUSIC_TARGET: calm and tense pieces cross-fade at the same level."""
    x = decode(item.raw, True, 0, highpass_hz=25)
    x = trim(x - x.mean(axis=0), -40, 0.02)
    x = soft_edges(x, 0.05, 1.5 if len(item.plan) == 1 else 3.0)
    x, gain = normalize(x, MUSIC_TARGET, True)
    write_ogg(item.out, x, 0.6)
    return gain


def prepare(item: Item) -> float:
    if item.kind == "music":
        return prepare_music(item)
    is_loop = item.kind == "loop"
    x = decode(item.raw, is_loop, item.lowpass)
    if is_loop:
        x = seamless(x - x.mean(axis=0))
    elif item.kind == "voice":
        x = clean_voice(highpass(x, 120))
        if item.radio:
            x = radio(x, item.radio, sum(item.name.encode()))
        x = soft_edges(x, 0.008, 0.04)
    else:
        # Effects keep their attack: cut close to it, a short fade in, a soft fade out. Their short bursts
        # (a second drum hit, falling stones) are part of the sound and stay.
        x = soft_edges(trim(highpass(x, 35), -30, 0.005), 0.005, 0.04)
    x, gain = normalize(x, LOOP_TARGET if is_loop else ONE_SHOT_TARGET, is_loop)
    if item.kind == "voice":
        # At its final level, a blip the first pass missed (a breath that crossed the threshold on its own) goes too,
        # then the ends are cut and faded again; repeated until no blip is left.
        frame = int(SR * FRAME_MS / 1000)
        for _ in range(6):
            bursts = edge_bursts(x, SR)
            if not bursts:
                break
            for first, last in bursts:
                x[first * frame:(last + 1) * frame] = 0
            live = np.nonzero(np.abs(x) > 1e-6)[0]
            if len(live) == 0:
                raise SystemExit(f"{item.name} : le nettoyage des bords a tout effacé")
            x = soft_edges(x[live[0]:live[-1] + 1], 0.008, 0.04)
    write_ogg(item.out, x)
    return gain


# Provenance ------------------------------------------------------------------------------------------------------

def write_provenance(m: dict) -> None:
    lines = [
        "# Provenance des sons générés",
        "",
        "Fichier réécrit par `tools/gen-sfx.py` à partir de `art/audio/elevenlabs/manifest.json` : ne pas le modifier à la main.",
        "Tous les sons des dossiers `fx/`, `ambience/`, `voice/` et `music/` sont générés avec ElevenLabs (compte d'Hugo, conditions d'utilisation commerciale de son abonnement).",
        "Effets et ambiances : API sound-generation.",
        "Voix des unités : personnages créés pour le jeu à partir d'une description (Voice Design, modèle eleven_ttv_v3), puis lus par text-to-speech (eleven_v3, qui interprète les indications entre crochets comme [sighs] ou [shouts]).",
        "Voix françaises dans `voice/`, voix d'une nation dans sa langue dans `voice/<nation>/` (anglais américain pour `usa`, mandarin pour `china`).",
        "Aucune voix n'imite une personne réelle ; les accents régionaux sont joués avec affection, jamais en caricature, et aucune nation n'est caricaturée.",
        "L'annonceur français (alertes) est la voix « Anna » de la bibliothèque ElevenLabs ; chaque nation a son annonceur créé par Voice Design.",
        "Musique : API music (modèle music_v2_5), plan de composition par sections ; `age1_calm` porte le thème, chaque autre morceau conditionne sa première section sur 30 s de ce thème (voir la section Musique).",
        "Chaque fichier est ensuite préparé par le même script : mono (ambiances et musique en stéréo), coupe des silences, fondus, boucle sans raccord pour les ambiances, loudness normalisée, crête vraie sous -1 dBFS.",
        "Effet radio des soldats, équipages et vaisseaux (`radio` 1 ou 2 ci-dessous) : clic et grésillement d'ouverture et de fermeture d'émission, souffle de fond (plus fort, avec des craquements, pour les vaisseaux), puis ffmpeg : passe-bande 300 à 3 000 Hz et légère saturation (tanh).",
        "",
        f"Générations ElevenLabs utilisées au total, essais refaits compris : {m['generations']}.",
        "",
        "## Voix des personnages",
        "",
        "| Voix | Radio | Description donnée à Voice Design | Date |",
        "| --- | --- | --- | --- |",
        *[f"| {name} | {c['radio']} | {c['description']} | {c['date']} |" for name, c in sorted(m.get("cast", {}).items())],
        "",
        "## Musique",
        "",
        f"Thème : `music/{THEME}.ogg`, de {THEME_RANGE_MS[0] // 1000} à {THEME_RANGE_MS[1] // 1000} s.",
        f"Styles exclus de chaque section : {', '.join(MUSIC_NEGATIVE)}.",
        "",
        "| Fichier | Conditionné sur le thème | Sections : durée, styles |",
        "| --- | --- | --- |",
    ]
    for name, f in sorted(m["files"].items()):
        if f.get("api") == "music":
            sections = " ; ".join(f"{c['text']} {c['duration_ms'] // 1000} s : {', '.join(c['positive_styles'])}" for c in f["plan"])
            cond = f"{f['condition']} ({f['condition_strength']})" if f.get("condition") else "non, c'est le thème"
            lines.append(f"| `{name}` | {cond} | {sections} |")
    lines += [
        "",
        "## Fichiers",
        "",
        "| Fichier | Date | Modèle | Voix | Prompt ou texte |",
        "| --- | --- | --- | --- | --- |",
    ]
    for name, f in sorted(m["files"].items()):
        text = (f.get("prompt") or f.get("text", "")).replace("|", "/")
        lines.append(f"| `{name}` | {f['date']} | {f['model']} | {f.get('voice', '')} | {text} |")
    (AUDIO / "PROVENANCE.md").write_text("\n".join(lines) + "\n")


# Main ------------------------------------------------------------------------------------------------------------

def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="", help="comma-separated cues")
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--jobs", type=int, default=4)
    ap.add_argument("--reprepare", action="store_true", help="prepare again every downloaded file (after a change of the preparation)")
    args = ap.parse_args()
    only = {c for c in args.only.split(",") if c}
    unknown = only - {i.cue for i in ALL}
    if unknown:
        print(f"sons inconnus : {', '.join(sorted(unknown))}")
        return 2
    items = [i for i in ALL if not only or i.cue in only]
    # Out of the environment at once: the ffmpeg processes started below would inherit it (and show it to ps -E).
    key = os.environ.pop("ELEVENLABS_API_KEY", "").strip().strip('"').strip("'")
    manifest = load_manifest()

    def stale(i: Item) -> bool:
        """A voice whose line or speaker changed in the catalogue is asked again (its files are replaced)."""
        entry = manifest["files"].get(f"{i.folder}/{i.name}.ogg")
        return i.kind == "voice" and entry is not None and (entry.get("text"), entry.get("voice")) != (i.text, i.voice)

    missing = [i for i in items if (not i.raw.exists() and not i.out.exists()) or stale(i)]
    print(f"{len(items)} fichiers, {len(missing)} à générer, {manifest['generations']} générations déjà faites")
    if args.dry_run:
        for i in missing:
            print(f"  {i.folder}/{i.name}: {i.text}")
        return 0
    if missing and not key:
        print("ELEVENLABS_API_KEY absente : seuls les fichiers déjà téléchargés sont préparés")
        missing = []

    def one(item: Item) -> None:
        try:
            info = generate(item, key, manifest)
        except (urllib.error.URLError, TimeoutError) as e:
            print(f"ÉCHEC {item.name}: {getattr(e, 'code', type(e).__name__)}")
            return
        with _lock:
            manifest["generations"] += item.takes
            manifest["files"][f"{item.folder}/{item.name}.ogg"] = info
            save_manifest(manifest)
        print(f"[généré] {item.folder}/{item.name}")

    if any(i.kind == "voice" and i.voice in CAST for i in missing):
        try:
            design_cast(manifest, key)
        except (urllib.error.URLError, TimeoutError) as e:
            print(f"ÉCHEC création des voix : {getattr(e, 'code', type(e).__name__)}")
            return 1
    # Music one piece at a time and the theme first: the others are conditioned on the song it stored.
    for item in [i for i in missing if i.kind == "music"]:
        if item.condition and not manifest["files"].get(f"music/{item.condition}.ogg", {}).get("song_id"):
            print(f"ÉCHEC {item.name}: le thème {item.condition} n'a pas de song_id (le composer d'abord)")
            continue
        one(item)
    with ThreadPoolExecutor(max_workers=args.jobs) as pool:
        list(pool.map(one, [i for i in missing if i.kind != "music"]))

    for item in items:
        if item.raw.exists() and (args.reprepare or not item.out.exists() or item.raw.stat().st_mtime > item.out.stat().st_mtime):
            gain = prepare(item)
            print(f"[préparé] {item.folder}/{item.name}  gain {gain:+.1f} dB")
    save_manifest(manifest)
    write_provenance(manifest)
    return 0


if __name__ == "__main__":
    sys.exit(main())
