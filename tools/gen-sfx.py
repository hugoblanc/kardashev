#!/usr/bin/env python3
"""Generates the game's sound effects, unit voices and ambiences with ElevenLabs, then prepares them for the game.

Relaunchable and idempotent: a file whose result (game/assets/audio/<dir>/<cue>_<n>.ogg) or raw download
(art/audio/elevenlabs/raw/, not committed) already exists is never asked again. To redo one variant, delete
both files and run again.

Steps for each file:
1. generation (only if missing): POST /v1/sound-generation for effects and ambiences, POST /v1/text-to-speech
   for voices; the raw answer is kept in art/audio/elevenlabs/raw/;
2. preparation: mono (ambiences stay stereo), rumble filter, leading and trailing silence cut, short fades,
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
from dataclasses import dataclass
from pathlib import Path

import numpy as np
import soundfile as sf

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "art" / "audio"))
from measure import FRAME_MS, edge_bursts, frames_db, loudness, true_peak  # noqa: E402

AUDIO = ROOT / "game" / "assets" / "audio"
WORK = ROOT / "art" / "audio" / "elevenlabs"
RAW = WORK / "raw"
MANIFEST = WORK / "manifest.json"
API = "https://api.elevenlabs.io"
SR = 44100
SFX_MODEL, TTS_MODEL = "eleven_text_to_sound_v3", "eleven_multilingual_v2"
# Loudness targets (LUFS). One-shots: loudest 400 ms window. Loops: integrated. The mix itself is in AudioCatalog.cs.
ONE_SHOT_TARGET, LOOP_TARGET, TRUE_PEAK_MAX = -16.0, -20.0, -1.0


@dataclass
class Item:
    cue: str
    folder: str
    index: int
    kind: str  # "sfx", "loop" or "voice"
    text: str  # prompt (sfx, loop) or line (voice)
    duration: float = 0.0
    influence: float = 0.45
    voice: str = ""
    lowpass: float = 0.0  # Hz, 0 for none: softens a sound whose prompt still came out too bright
    radio: int = 0  # voices: 0 none, 1 field radio (soldiers, crews), 2 ship's radio (more crackle)

    @property
    def name(self) -> str:
        return f"{self.cue}_{self.index}"

    @property
    def out(self) -> Path:
        return AUDIO / self.folder / f"{self.name}.ogg"

    @property
    def raw(self) -> Path:
        return RAW / self.folder / f"{self.name}.wav"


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
        "attack": ["[shouts] On y va !", "[shouts] Feu à volonté !", "[shouts] Au contact !"],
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
    "announce": (["anna"], {
        "attack": ["Nous sommes attaqués !", "Notre territoire est attaqué !", "Des troupes nous attaquent !"],
        "age": ["Nouvel âge atteint.", "Notre civilisation entre dans un nouvel âge."],
        "planetary": ["L'ennemi lance un grand projet !"],
    }),
}


def voice_items() -> list[Item]:
    items = []
    for family, (voices, kinds) in LINES.items():
        for kind, lines in kinds.items():
            n = 0
            for voice in voices:
                for line in lines:
                    n += 1
                    cue = f"announce_{kind}" if family == "announce" else f"{kind}_{family}"
                    radio = CAST[voice][2] if voice in CAST else 0
                    items.append(Item(cue, "voice", n, "voice", line, voice=voice, radio=radio))
    return items


ALL = SOUNDS + voice_items()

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
    req = urllib.request.Request(API + path, data=json.dumps(body).encode(), method="POST",
                                 headers={"xi-api-key": key, "Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=180) as r:
        return r.read()


def pcm_to_wav(pcm: bytes) -> bytes:
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm)
    return buf.getvalue()


def design_cast(manifest: dict, key: str) -> None:
    """Designs and saves each character voice not yet in the manifest. A design is one generation; the preview kept is the first."""
    cast = manifest.setdefault("cast", {})
    for name, (description, sample, radio) in CAST.items():
        if name in cast:
            continue
        body = {"voice_description": description, "model_id": DESIGN_MODEL, "text": sample}
        previews = json.loads(post("/v1/text-to-voice/design?output_format=mp3_44100_128", body, key))["previews"]
        chosen = previews[0]
        (RAW / "cast").mkdir(parents=True, exist_ok=True)
        (RAW / "cast" / f"{name}.mp3").write_bytes(base64.b64decode(chosen["audio_base_64"]))
        saved = json.loads(post("/v1/text-to-voice", {"voice_name": f"Kardashev - {name}", "voice_description": description,
                                                      "generated_voice_id": chosen["generated_voice_id"]}, key))
        with _lock:
            manifest["generations"] += 1
            cast[name] = {"voice_id": saved["voice_id"], "description": description, "sample": sample, "model": DESIGN_MODEL,
                          "radio": radio, "date": dt.date.today().isoformat()}
            save_manifest(manifest)
        print(f"[voix créée] {name}")


def voice_id(name: str, manifest: dict) -> str:
    return LIBRARY_VOICES.get(name) or manifest["cast"][name]["voice_id"]


def generate(item: Item, key: str, manifest: dict) -> dict:
    """Asks ElevenLabs for one file and returns what the manifest records about it."""
    if item.kind == "voice":
        model = TTS_MODEL if item.voice in LIBRARY_VOICES else CAST_TTS_MODEL
        vid = voice_id(item.voice, manifest)
        data = pcm_to_wav(post(f"/v1/text-to-speech/{vid}?output_format=pcm_44100", {"text": item.text, "model_id": model}, key))
        info = {"api": "text-to-speech", "model": model, "voice": item.voice, "voice_id": vid, "text": item.text}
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

def decode(path: Path, stereo: bool, lowpass: float) -> np.ndarray:
    filters = ["-af", f"lowpass=f={lowpass}:poles=2"] if lowpass else []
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


def write_ogg(path: Path, x: np.ndarray) -> None:
    """Vorbis can overshoot on sharp transients: a file whose decoded true peak passes the ceiling is scaled and encoded again."""
    path.parent.mkdir(parents=True, exist_ok=True)
    for _ in range(4):
        sf.write(path, x.astype(np.float32), SR, format="OGG", subtype="VORBIS", compression_level=0.45)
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
        if ramp == 1:
            y[:n] *= curve
        else:
            y[len(y) - n:] *= curve[::-1]
    margin = np.zeros(int(0.01 * SR))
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


def prepare(item: Item) -> float:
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
        "Les effets, ambiances et voix des dossiers `fx/`, `ambience/` et `voice/` sont générés avec ElevenLabs (compte d'Hugo, conditions d'utilisation commerciale de son abonnement).",
        "Effets et ambiances : API sound-generation.",
        "Voix des unités : personnages créés pour le jeu à partir d'une description (Voice Design, modèle eleven_ttv_v3), puis lus par text-to-speech (eleven_v3, qui interprète les indications entre crochets comme [sighs] ou [shouts]).",
        "Aucune voix n'imite une personne réelle ; les accents régionaux sont joués avec affection, jamais en caricature, et aucune nation étrangère n'est caricaturée.",
        "L'annonceur (alertes) est la voix « Anna » de la bibliothèque ElevenLabs.",
        "Chaque fichier est ensuite préparé par le même script : mono (ambiances en stéréo), coupe des silences, fondus, boucle sans raccord, loudness normalisée, crête vraie sous -1 dBFS.",
        "Effet radio des soldats, équipages et vaisseaux (`radio` 1 ou 2 ci-dessous) : clic et grésillement d'ouverture et de fermeture d'émission, souffle de fond (plus fort, avec des craquements, pour les vaisseaux), puis ffmpeg : passe-bande 300 à 3 000 Hz et légère saturation (tanh).",
        "Les musiques de `music/` restent synthétisées par `art/audio/build.sh`.",
        "",
        f"Générations ElevenLabs utilisées au total, essais refaits compris : {m['generations']}.",
        "",
        "## Voix des personnages",
        "",
        "| Voix | Radio | Description donnée à Voice Design | Date |",
        "| --- | --- | --- | --- |",
        *[f"| {name} | {c['radio']} | {c['description']} | {c['date']} |" for name, c in sorted(m.get("cast", {}).items())],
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
    manifest = load_manifest()
    missing = [i for i in items if not i.raw.exists() and not i.out.exists()]
    print(f"{len(items)} fichiers, {len(missing)} à générer, {manifest['generations']} générations déjà faites")
    if args.dry_run:
        for i in missing:
            print(f"  {i.folder}/{i.name}: {i.text}")
        return 0
    key = os.environ.get("ELEVENLABS_API_KEY", "").strip().strip('"').strip("'")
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
            manifest["generations"] += 1
            manifest["files"][f"{item.folder}/{item.name}.ogg"] = info
            save_manifest(manifest)
        print(f"[généré] {item.folder}/{item.name}")

    if any(i.kind == "voice" and i.voice in CAST for i in missing):
        try:
            design_cast(manifest, key)
        except (urllib.error.URLError, TimeoutError) as e:
            print(f"ÉCHEC création des voix : {getattr(e, 'code', type(e).__name__)}")
            return 1
    with ThreadPoolExecutor(max_workers=args.jobs) as pool:
        list(pool.map(one, missing))

    for item in items:
        if item.raw.exists() and (args.reprepare or not item.out.exists() or item.raw.stat().st_mtime > item.out.stat().st_mtime):
            gain = prepare(item)
            print(f"[préparé] {item.folder}/{item.name}  gain {gain:+.1f} dB")
    save_manifest(manifest)
    write_provenance(manifest)
    return 0


if __name__ == "__main__":
    sys.exit(main())
