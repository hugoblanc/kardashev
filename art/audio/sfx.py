"""Synthesized sound effects. Each entry: name -> (variant count, generator(rng, variant) -> mono buffer).

Files land in game/assets/audio/sfx/<name>_<variant>.ogg, peak-normalized to -1 dBFS: the relative
loudness of each cue is set in the client catalogue (game/scripts/Audio/AudioCatalog.cs), not here.
Sounds that come from CC0 packs live in game/assets/audio/cc0/ (see CREDITS.md there).
"""
from __future__ import annotations

import numpy as np

from dsp import (SR, adsr, bandpass, db, exp_decay, fade, fm, highpass, impulse_response, lowpass, midi, noise, pad_tail,
                 reverb, samples, saw, sine, soft_clip, square, svf_sweep)


def _mono_room(x: np.ndarray, r: np.random.Generator, size: float, wet: float) -> np.ndarray:
    ir = impulse_response(size, r, damping=2500, stereo=False)
    y = pad_tail(x, size)
    from dsp import convolve_circular
    return y * (1 - wet * 0.5) + convolve_circular(y, ir) * wet


def hit(x: np.ndarray) -> np.ndarray:
    """Fades the end of a note or hit placed in a buffer: a decay cut at -25 dB clicks."""
    return fade(x, 0.001, min(0.3, len(x) / SR / 3))


def _trim(x: np.ndarray, floor_db: float = -60) -> np.ndarray:
    """Cuts the silent end (reverb padding below the floor) and fades the last few ms."""
    level = np.abs(x) > db(floor_db) * np.max(np.abs(x))
    last = int(np.nonzero(level)[0][-1]) + samples(0.02) if level.any() else len(x)
    return fade(x[: min(last, len(x))], 0.001, 0.015)


# Order acknowledgements: one timbre per unit type, three short phrases each -----------------------

def ack_worker(r, v):
    """Wooden marimba double-tap: friendly, civilian."""
    notes = [(72, 76), (74, 79), (76, 72)][v]
    out = np.zeros(samples(0.42))
    for k, n in enumerate(notes):
        m = samples(0.3)
        tone = fm(midi(n), 4.0, 1.2 * exp_decay(m, 0.03), m) * exp_decay(m, 0.09)
        tone += 0.3 * sine(midi(n) * 0.5, m) * exp_decay(m, 0.06)
        at = samples(0.1 * k)
        out[at:at + m] += hit(tone)
    return _trim(_mono_room(out, r, 0.25, 0.15))


def ack_infantry(r, v):
    """Radio squelch then a terse two-beep: field radio."""
    n = samples(0.38)
    x = np.zeros(n)
    sq = samples(0.05)
    x[:sq] += bandpass(noise(sq, r), 2200, 1.5) * np.linspace(1, 0.2, sq) * 0.8
    pitches = [(1320, 1760), (1480, 1320), (1760, 1760)][v]
    for k, f in enumerate(pitches):
        m = samples(0.07)
        at = samples(0.07 + 0.1 * k)
        x[at:at + m] += hit(square(f, m, 5) * adsr(m, 0.003, 0.01, 0.8, 0.02) * 0.45)
    x = bandpass(x, 1700, 0.9)
    x = soft_clip(x * 2.5, 1.5)
    tail = samples(0.04)
    x[-tail - samples(0.05):-samples(0.05)] += bandpass(noise(tail, r), 2500, 2) * 0.4 * np.linspace(1, 0, tail)
    return fade(x)


def ack_tank(r, v):
    """Hydraulic clunk and a short servo whine: heavy machinery."""
    n = samples(0.6)
    t = np.arange(n) / SR
    clunk_n = samples(0.12)
    clunk = (sine(70 + 15 * v, clunk_n) * 0.9 + bandpass(noise(clunk_n, r), 400, 1.2)) * exp_decay(clunk_n, 0.035)
    x = np.zeros(n)
    x[:clunk_n] += hit(clunk)
    start = samples(0.1)
    m = n - start
    f = 180 + (90 + 25 * v) * np.minimum(np.arange(m) / samples(0.25), 1.0)
    whine = saw(f, m, harmonics=12) * adsr(m, 0.04, 0.1, 0.6, 0.18) * 0.35
    x[start:] += svf_sweep(whine, 900 + 1400 * np.minimum(np.arange(m) / samples(0.3), 1), 0.5)
    x += 0.04 * lowpass(noise(n, r), 300) * np.exp(-t / 0.4)
    return _trim(_mono_room(x, r, 0.3, 0.12))


def ack_drone(r, v):
    """Fast digital trill rising or falling: light, airborne, electronic."""
    n = samples(0.32)
    steps = [[88, 91, 95, 100], [100, 95, 98, 103], [91, 96, 93, 98]][v]
    seg = n // len(steps)
    f = np.concatenate([np.full(seg, midi(s)) for s in steps] + [np.full(n - seg * len(steps), midi(steps[-1]))])
    f = lowpass(f, 80, 1)  # glide between steps
    x = fm(f, 2.0, 0.8, n) * adsr(n, 0.005, 0.05, 0.7, 0.1) * 0.6
    return _trim(_mono_room(x, r, 0.35, 0.25))


def ack_artillery(r, v):
    """Breech lock: metallic latch, low ring, mechanical ratchet."""
    n = samples(0.7)
    x = np.zeros(n)
    hit_n = samples(0.4)
    ring = fm(midi(40 + 2 * v), 2.76, 3 * exp_decay(hit_n, 0.04), hit_n) * exp_decay(hit_n, 0.12)
    click = bandpass(noise(hit_n, r), 3000, 2) * exp_decay(hit_n, 0.008)
    x[:hit_n] += hit(ring * 0.7 + click)
    for k in range(3 + v % 2):
        m = samples(0.03)
        at = samples(0.22 + 0.05 * k)
        x[at:at + m] += hit(bandpass(noise(m, r), 1800 + 200 * k, 3) * exp_decay(m, 0.006) * 0.6)
    return _trim(_mono_room(x, r, 0.35, 0.15))


# Construction, production, research ---------------------------------------------------------------

def build_place(r, v):
    """Site staked out: two solid thumps and a short survey beep."""
    n = samples(0.5)
    x = np.zeros(n)
    for k in range(2):
        m = samples(0.15)
        at = samples(0.08 * k)
        x[at:at + m] += hit((sine(90 - 15 * k, m) + 0.5 * bandpass(noise(m, r), 700, 1.5)) * exp_decay(m, 0.03))
    m = samples(0.12)
    at = samples(0.22)
    x[at:at + m] += hit(sine(1046, m) * adsr(m, 0.005, 0.02, 0.6, 0.06) * 0.25)
    return _trim(_mono_room(x, r, 0.3, 0.12))


def build_done(r, v):
    """A building is ready: bright rising major arpeggio on a soft bell."""
    notes = [72, 76, 79, 84]
    n = samples(1.6)
    x = np.zeros(n)
    for k, note in enumerate(notes):
        m = samples(1.2)
        at = samples(0.085 * k)
        tone = fm(midi(note), 3.5, 1.6 * exp_decay(m, 0.15), m) * exp_decay(m, 0.45)
        x[at:at + m] += hit(tone[: n - at] * (0.8 if k < 3 else 1))
    return _trim(_mono_room(x, r, 1.2, 0.3))


def unit_ready(r, v):
    """A unit leaves the building: short two-note chime, lower than build_done."""
    n = samples(0.8)
    x = np.zeros(n)
    for k, note in enumerate((67, 74)):
        m = samples(0.6)
        at = samples(0.09 * k)
        x[at:at + m] += hit(fm(midi(note), 2.0, 1.0 * exp_decay(m, 0.08), m) * exp_decay(m, 0.22))
    return _trim(_mono_room(x, r, 0.8, 0.25))


def research_done(r, v):
    """Technology unlocked: glassy shimmer climbing a fifth."""
    n = samples(1.8)
    x = np.zeros(n)
    for k, note in enumerate((79, 86, 91, 98)):
        m = samples(1.3)
        at = samples(0.06 * k)
        x[at:at + m] += hit((sine(midi(note), m) + 0.4 * sine(midi(note) * 2.01, m)) * exp_decay(m, 0.35) * 0.6)
    return _trim(_mono_room(x, r, 1.5, 0.45))


# Harvest ------------------------------------------------------------------------------------------

def harvest_farm(r, v):
    """Hoe in soft soil: a dull thump and a short earthy scrape."""
    n = samples(0.35)
    x = lowpass(noise(n, r), 900 + 150 * v) * exp_decay(n, 0.05)
    m = samples(0.08)
    x[:m] += hit(sine(110 + 12 * v, m) * exp_decay(m, 0.02) * 0.8)
    scrape = bandpass(noise(n, r), 2500, 1.2) * np.exp(-((np.arange(n) / SR - 0.09) / 0.04) ** 2) * 0.35
    return _trim(x + scrape)


# Weapons ------------------------------------------------------------------------------------------

def shot_infantry(r, v):
    """Rifle shot: sharp crack, short body, a little room."""
    n = samples(0.4)
    crack_n = samples(0.012)
    x = np.zeros(n)
    x[:crack_n] += noise(crack_n, r) * np.linspace(1, 0.3, crack_n)
    body = lowpass(noise(n, r), 2200 + 400 * v) * exp_decay(n, 0.035)
    x += body * 0.9 + sine(140 - 10 * v, n) * exp_decay(n, 0.02) * 0.6
    x = soft_clip(x * 1.5, 2)
    return _trim(_mono_room(x, r, 0.6, 0.25))


def shot_tank(r, v):
    """Tank gun: deep boom with a pressure punch and a long rumble."""
    n = samples(1.4)
    t = np.arange(n) / SR
    boom = sine(55 * np.exp(-t / 0.15) + 38 + 4 * v, n) * exp_decay(n, 0.18)
    blast = lowpass(noise(n, r), 1400) * exp_decay(n, 0.07)
    crack = highpass(noise(n, r), 2500) * exp_decay(n, 0.01) * 0.5
    rumble = lowpass(noise(n, r), 180) * exp_decay(n, 0.5) * 1.5
    x = soft_clip(boom * 1.2 + blast + crack + rumble, 2.5)
    return _trim(_mono_room(x, r, 1.2, 0.2))


def shot_artillery(r, v):
    """Howitzer: bigger and longer than the tank, with a rolling echo."""
    n = samples(2.2)
    t = np.arange(n) / SR
    boom = sine(45 * np.exp(-t / 0.2) + 30 + 3 * v, n) * exp_decay(n, 0.3)
    blast = lowpass(noise(n, r), 900) * exp_decay(n, 0.12)
    rumble = lowpass(noise(n, r), 120) * exp_decay(n, 0.9) * 2
    x = soft_clip(boom * 1.4 + blast + rumble, 3)
    echo = np.zeros(n)
    d = samples(0.33)
    echo[d:] = lowpass(x[:-d], 600) * 0.35
    return _trim(_mono_room(x + echo, r, 1.6, 0.25))


def shot_drone(r, v):
    """Drone energy bolt: a fast descending zap."""
    n = samples(0.3)
    t = np.arange(n) / SR
    f = (2400 + 300 * v) * np.exp(-t / 0.05) + 300
    x = (square(f, n, 6) * 0.5 + saw(f * 1.01, n, harmonics=10) * 0.5) * exp_decay(n, 0.07)
    x = svf_sweep(x, 6000 * np.exp(-t / 0.08) + 400, 0.4)
    return _trim(_mono_room(x, r, 0.4, 0.2))


def shot_sniper(r, v):
    """Marksman rifle: a harder, louder crack than the infantry rifle, with a long tail rolling over the ground."""
    n = samples(1.1)
    t = np.arange(n) / SR
    crack_n = samples(0.008)
    x = np.zeros(n)
    x[:crack_n] += highpass(noise(crack_n, r), 1500) * np.linspace(1, 0.4, crack_n) * 1.4
    body = lowpass(noise(n, r), 3000 + 300 * v) * exp_decay(n, 0.05)
    thump = sine(110 * np.exp(-t / 0.06) + 70 - 6 * v, n) * exp_decay(n, 0.05) * 0.9
    tail = lowpass(noise(n, r), 500) * exp_decay(n, 0.35) * 0.6
    x = soft_clip(x + body + thump + tail, 2.2)
    echo = np.zeros(n)
    d = samples(0.21)
    echo[d:] = lowpass(x[:-d], 1200) * 0.25
    return _trim(_mono_room(x + echo, r, 1.1, 0.3))


def shot_recon(r, v):
    """Light machine gun on the scout car: a quick burst of three dry pops."""
    n = samples(0.5)
    x = np.zeros(n)
    for k in range(3):
        m = samples(0.09)
        at = samples(0.075 * k + 0.004 * v * k)
        pop = bandpass(noise(m, r), 1800 + 200 * v, 1.2) * exp_decay(m, 0.018)
        pop += sine(180 - 15 * k, m) * exp_decay(m, 0.015) * 0.5
        x[at:at + m] += hit(pop) * (1 - 0.12 * k)
    x = soft_clip(x * 1.6, 2)
    return _trim(_mono_room(x, r, 0.5, 0.2))


def shot_antiair(r, v):
    """Twin anti-air cannon: two fast, deep thuds with a metallic bite."""
    n = samples(0.7)
    t = np.arange(n) / SR
    x = np.zeros(n)
    for k in range(2):
        m = samples(0.3)
        at = samples(0.11 * k)
        tm = t[:m]
        thud = sine(95 * np.exp(-tm / 0.04) + 60 + 5 * v, m) * exp_decay(m, 0.05)
        bite = bandpass(noise(m, r), 2600, 2) * exp_decay(m, 0.015) * 0.6
        x[at:at + m] += hit(thud + bite + lowpass(noise(m, r), 900) * exp_decay(m, 0.04) * 0.6)
    x = soft_clip(x * 1.4, 2)
    return _trim(_mono_room(x, r, 0.9, 0.2))


def heal(r, v):
    """Medic at work: a soft rising two-note chime, bright and short, nothing like a weapon."""
    n = samples(0.45)
    x = np.zeros(n)
    for k, note in enumerate([(79, 84), (81, 86), (77, 84)][v]):
        m = samples(0.25)
        at = samples(0.09 * k)
        x[at:at + m] += hit(sine(midi(note), m) * adsr(m, 0.008, 0.05, 0.5, 0.12) * 0.5
                            + sine(midi(note) * 2, m) * exp_decay(m, 0.05) * 0.12)
    return _trim(_mono_room(x, r, 0.5, 0.25))


def ack_sniper(r, v):
    """Two quiet clicks of a bolt, then a low radio murmur: discreet."""
    n = samples(0.4)
    x = np.zeros(n)
    for k in range(2):
        m = samples(0.03)
        at = samples(0.07 * k)
        x[at:at + m] += hit(bandpass(noise(m, r), 4200 - 600 * k, 3) * exp_decay(m, 0.006))
    m = samples(0.2)
    at = samples(0.17)
    x[at:at + m] += hit(bandpass(square(midi(55 + 2 * v), m, 4), 900, 1) * adsr(m, 0.01, 0.04, 0.6, 0.05) * 0.35)
    return _trim(_mono_room(x, r, 0.3, 0.15))


def ack_medic(r, v):
    """Bright two-tone call: friendly and unmistakably not a soldier."""
    n = samples(0.4)
    x = np.zeros(n)
    for k, note in enumerate([(76, 81), (81, 76), (79, 83)][v]):
        m = samples(0.14)
        at = samples(0.12 * k)
        x[at:at + m] += hit(fm(midi(note), 2.0, 0.6 * exp_decay(m, 0.04), m) * adsr(m, 0.005, 0.03, 0.6, 0.05) * 0.5)
    return _trim(_mono_room(x, r, 0.3, 0.15))


def ack_recon(r, v):
    """Small engine revving up quickly: nervous and light."""
    n = samples(0.5)
    t = np.arange(n) / SR
    f = 70 + 90 * (1 - np.exp(-t / 0.12)) + 8 * v
    x = saw(f, n, harmonics=12) * adsr(n, 0.02, 0.1, 0.7, 0.15) * 0.6
    x += lowpass(noise(n, r), 600) * 0.15
    return _trim(lowpass(x, 2200))


def ack_antiair(r, v):
    """Radar beeps over a heavy idle: a sensor that locks on."""
    n = samples(0.5)
    x = saw(48 + 3 * v, n, harmonics=8) * 0.3 * adsr(n, 0.03, 0.1, 0.8, 0.1)
    for k in range(2 + v % 2):
        m = samples(0.05)
        at = samples(0.08 + 0.1 * k)
        x[at:at + m] += hit(sine(1900, m) * 0.4)
    return _trim(lowpass(x, 3000))


def impact_bullet(r, v):
    """Small-arms hits: a dry tick on metal or concrete."""
    n = samples(0.18)
    x = bandpass(noise(n, r), 3200 + 700 * v, 2.5) * exp_decay(n, 0.012)
    ping = sine(2800 + 500 * v, n) * exp_decay(n, 0.03) * 0.25
    return _trim(x + ping)


def impact_shell(r, v):
    """Shell landing: short explosion with dirt falling."""
    n = samples(1.0)
    t = np.arange(n) / SR
    x = sine(70 * np.exp(-t / 0.1) + 35, n) * exp_decay(n, 0.12)
    x += lowpass(noise(n, r), 1800) * exp_decay(n, 0.09)
    debris = bandpass(noise(n, r), 3500, 1) * np.exp(-((t - 0.25 - 0.05 * v) / 0.12) ** 2) * 0.25
    x = soft_clip(x * 1.5 + debris, 2)
    return _trim(_mono_room(x, r, 0.8, 0.2))


def explosion_building(r, v):
    """Collapse of a building: big blast, crumbling debris, low rumble that lingers."""
    n = samples(3.2)
    t = np.arange(n) / SR
    blast = sine(50 * np.exp(-t / 0.25) + 28, n) * exp_decay(n, 0.35) * 1.3
    blast += lowpass(noise(n, r), 1200) * exp_decay(n, 0.25)
    rumble = lowpass(noise(n, r), 100) * exp_decay(n, 1.2) * 2.5
    crumble = np.zeros(n)
    for _ in range(40):
        at = int(r.uniform(0.15, 2.2) * SR)
        m = samples(r.uniform(0.02, 0.08))
        if at + m < n:
            crumble[at:at + m] += hit(bandpass(noise(m, r), r.uniform(600, 3000), 3) * exp_decay(m, 0.015) * r.uniform(0.2, 0.6) * np.exp(-at / SR / 1.2))
    x = soft_clip(blast + rumble + crumble, 2.5)
    return _trim(_mono_room(x, r, 2.0, 0.3))


# Alerts (heard wherever the camera is) --------------------------------------------------------------

def alert_attack(r, v):
    """We are under attack: urgent two-tone siren sweep, twice."""
    n = samples(1.1)
    x = np.zeros(n)
    for k in range(2):
        m = samples(0.42)
        at = samples(0.5 * k)
        f = np.linspace(midi(76), midi(81), m)
        x[at:at + m] += hit((square(f, m, 8) * 0.5 + saw(f / 2, m, 10) * 0.3) * adsr(m, 0.01, 0.05, 0.8, 0.12))
    x = lowpass(x, 3500)
    return _trim(_mono_room(x, r, 0.6, 0.2))


def alert_resources(r, v):
    """Not enough resources: a short low buzz, two flat notes."""
    n = samples(0.45)
    x = np.zeros(n)
    for k in range(2):
        m = samples(0.14)
        at = samples(0.17 * k)
        x[at:at + m] += hit(square(midi(52 - k), m, 10) * adsr(m, 0.005, 0.03, 0.7, 0.04) * 0.5)
    return _trim(lowpass(x, 1800))


def alert_genius(r, v):
    """A genius can be hosted: rising harp-like shimmer, hopeful."""
    n = samples(2.4)
    x = np.zeros(n)
    for k, note in enumerate((67, 71, 74, 79, 83, 86)):
        m = samples(1.6)
        at = samples(0.11 * k)
        x[at:at + m] += hit(fm(midi(note), 1.0, 0.8 * exp_decay(m, 0.2), m) * exp_decay(m, 0.5) * 0.6)
    return _trim(_mono_room(x, r, 2.0, 0.4))


def alert_planetary(r, v):
    """An opponent started the Planetary project: deep bell over an ominous swell."""
    n = samples(3.5)
    t = np.arange(n) / SR
    bell = fm(midi(38), 1.4, 4 * exp_decay(n, 0.5), n) * exp_decay(n, 1.2)
    swell = sum(saw(midi(note), n, harmonics=10) for note in (26, 33, 38.1)) * adsr(n, 1.2, 0.5, 0.6, 1.2) * 0.25
    swell = lowpass(swell, 500)
    tick = bandpass(noise(n, r), 4000, 4) * (np.sin(2 * np.pi * 2 * t) > 0.95) * 0.1
    return _trim(_mono_room(bell + swell + tick, r, 2.5, 0.35))


def planetary_own(r, v):
    """We started the Planetary project: wide, confident brass-like chord."""
    n = samples(2.8)
    x = sum(saw(midi(note) * (1 + d), n, harmonics=16) for note in (48, 55, 64, 67) for d in (-0.003, 0.003))
    x = lowpass(x * adsr(n, 0.25, 0.4, 0.7, 1.2), 1800) * 0.3
    return _trim(_mono_room(x, r, 2.2, 0.35))


def alert_warning(r, v):
    """Unrest, flood, climate threshold: a soft descending minor third, three times."""
    n = samples(1.3)
    x = np.zeros(n)
    for k in range(3):
        for j, note in enumerate((70, 67)):
            m = samples(0.16)
            at = samples(0.4 * k + 0.13 * j)
            x[at:at + m] += hit(sine(midi(note), m) * adsr(m, 0.01, 0.03, 0.6, 0.08) * (0.6 - 0.12 * k))
    return _trim(_mono_room(x, r, 0.6, 0.2))


SOUNDS = {
    "ack_worker": (3, ack_worker),
    "ack_infantry": (3, ack_infantry),
    "ack_tank": (3, ack_tank),
    "ack_drone": (3, ack_drone),
    "ack_artillery": (2, ack_artillery),
    "build_place": (1, build_place),
    "build_done": (1, build_done),
    "unit_ready": (1, unit_ready),
    "research_done": (1, research_done),
    "harvest_farm": (3, harvest_farm),
    "shot_infantry": (3, shot_infantry),
    "shot_tank": (2, shot_tank),
    "shot_artillery": (2, shot_artillery),
    "shot_drone": (3, shot_drone),
    "shot_sniper": (2, shot_sniper),
    "shot_recon": (3, shot_recon),
    "shot_antiair": (2, shot_antiair),
    "heal": (3, heal),
    "ack_sniper": (2, ack_sniper),
    "ack_medic": (3, ack_medic),
    "ack_recon": (2, ack_recon),
    "ack_antiair": (2, ack_antiair),
    "impact_bullet": (3, impact_bullet),
    "impact_shell": (3, impact_shell),
    "explosion_building": (2, explosion_building),
    "alert_attack": (1, alert_attack),
    "alert_resources": (1, alert_resources),
    "alert_genius": (1, alert_genius),
    "alert_planetary": (1, alert_planetary),
    "planetary_own": (1, planetary_own),
    "alert_warning": (1, alert_warning),
}
