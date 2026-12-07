"""Generated music: sober electronic ambient, futuristic and a little melancholic.

Each piece is a seamless loop (rendered circularly, see dsp.add_wrapped). Match tracks have two
stems of the exact same length: "calm" always plays, "tension" (pulse, drums, darker ostinato) is
faded in by the client when the local player is fighting. Both stems share one gain, so calm +
tension at full volume stays under the peak ceiling.
"""
from __future__ import annotations

from dataclasses import dataclass, field

import numpy as np

from dsp import (SR, add_wrapped, adsr, bandpass, fade, exp_decay, fm, highpass, impulse_response, lowpass, midi, noise, pan,
                 normalize_rms, reverb, samples, saw, sine, soft_clip, db)


@dataclass
class Track:
    name: str
    bpm: float
    bars: int
    # One chord per `chord_bars` bars, as MIDI notes, lowest first.
    chords: list[list[int]]
    chord_bars: int = 2
    seed: int = 1
    bells: float = 0.5
    arp_density: float = 0.35
    pad_cutoff: float = 1400.0
    tension: bool = True
    rms_db: float = -19.0
    extra: dict = field(default_factory=dict)

    @property
    def beat(self) -> float:
        return 60.0 / self.bpm

    @property
    def length(self) -> int:
        return samples(self.bars * 4 * self.beat)


# Instruments ---------------------------------------------------------------------------------------

def pad_note(note: float, dur: float, r: np.random.Generator) -> np.ndarray:
    n = samples(dur + 2.0)
    x = np.zeros((n, 2))
    for k, detune in enumerate((-0.006, 0.0, 0.0055)):
        v = saw(midi(note) * (1 + detune), n, ph=r.uniform(), harmonics=18)
        x += pan(v, (k - 1) * 0.6)
    env = adsr(n, min(1.2, dur * 0.4), 0.8, 0.75, 2.0)
    return x * env[:, None] / 3


def bell_note(note: float, r: np.random.Generator, length: float = 3.0) -> np.ndarray:
    n = samples(length)
    x = fm(midi(note), 3.5, 2.2 * exp_decay(n, 0.25), n) * exp_decay(n, 0.9)
    x += 0.25 * sine(midi(note) * 2, n) * exp_decay(n, 0.4)
    return pan(x, r.uniform(-0.5, 0.5))


def bass_note(note: float, dur: float) -> np.ndarray:
    n = samples(dur + 0.3)
    x = sine(midi(note), n) + 0.3 * saw(midi(note), n, harmonics=6)
    x = x * adsr(n, 0.05, 0.3, 0.8, 0.3)
    return pan(lowpass(x, 260), 0)


def pluck_note(note: float, dur: float, r: np.random.Generator, cutoff: float) -> np.ndarray:
    n = samples(dur + 0.4)
    x = saw(midi(note), n, harmonics=14) * exp_decay(n, dur * 0.6)
    return pan(lowpass(x, cutoff), r.uniform(-0.3, 0.3))


def kick(r: np.random.Generator) -> np.ndarray:
    n = samples(0.45)
    t = np.arange(n) / SR
    x = sine(48 + 70 * np.exp(-t / 0.03), n) * exp_decay(n, 0.13)
    return pan(soft_clip(x * 1.4, 1.5), 0)


def hat(r: np.random.Generator, open_: bool = False) -> np.ndarray:
    n = samples(0.25 if open_ else 0.06)
    x = highpass(noise(n, r), 7000) * exp_decay(n, 0.06 if open_ else 0.012)
    return pan(x, r.uniform(-0.4, 0.4))


def snap(r: np.random.Generator) -> np.ndarray:
    n = samples(0.3)
    x = bandpass(noise(n, r), 1800, 1.2) * exp_decay(n, 0.05) + sine(190, n) * exp_decay(n, 0.04) * 0.5
    return pan(x, 0)


def wind(length: int, r: np.random.Generator, cutoff: float, cycles: int) -> np.ndarray:
    """Soft filtered noise whose swell completes whole cycles in the loop, so it wraps cleanly."""
    t = np.arange(length) / length
    ch = []
    for k in range(2):
        nz = lowpass(noise(length, r), cutoff, 2)
        ch.append(nz * (0.55 + 0.45 * np.sin(2 * np.pi * cycles * t + k * 1.3)))
    return np.stack(ch, axis=1)


def place(buf: np.ndarray, x: np.ndarray, at: int) -> None:
    """Mixes a note into the loop with a faded tail: a decay cut at -20 dB would click."""
    add_wrapped(buf, fade(x, 0.002, min(0.3, len(x) / SR / 3)), at)


# Rendering -----------------------------------------------------------------------------------------

def render_calm(tr: Track, r: np.random.Generator) -> np.ndarray:
    L = tr.length
    buf = np.zeros((L, 2))
    pads = np.zeros((L, 2))
    chord_len = tr.chord_bars * 4 * tr.beat
    n_chords = tr.bars // tr.chord_bars
    for c in range(n_chords):
        chord = tr.chords[c % len(tr.chords)]
        at = samples(c * chord_len)
        for note in chord[1:]:
            place(pads, pad_note(note, chord_len, r), at)
        place(buf, bass_note(chord[0] - 12, chord_len) * 0.55, at)
    pads = lowpass(pads, tr.pad_cutoff, 2) * 0.32
    buf += pads

    # Arpeggio of soft plucks over the chord tones, with seeded rests.
    step = tr.beat / 2
    for s in range(tr.bars * 8):
        if r.uniform() > tr.arp_density:
            continue
        chord = tr.chords[int(s * step // chord_len) % len(tr.chords)]
        note = r.choice(chord[1:]) + 12 * r.choice([0, 1], p=[0.6, 0.4])
        place(buf, pluck_note(note, step * 2, r, 1800) * 0.13, samples(s * step))

    # Sparse bells: a slow melody on chord tones, one every bar or two.
    if tr.bells > 0:
        for bar in range(tr.bars):
            if r.uniform() > tr.bells:
                continue
            chord = tr.chords[int(bar * 4 * tr.beat // chord_len) % len(tr.chords)]
            note = r.choice(chord[1:]) + 24
            offset = r.choice([0, 1, 2, 2.5, 3]) * tr.beat
            place(buf, bell_note(note, r) * 0.12, samples(bar * 4 * tr.beat + offset))

    buf += wind(L, r, 500, max(1, tr.bars // 8)) * 0.03
    ir = impulse_response(4.5, r, damping=2600)
    return reverb(buf, ir, 0.45)


def render_tension(tr: Track, r: np.random.Generator) -> np.ndarray:
    L = tr.length
    buf = np.zeros((L, 2))
    chord_len = tr.chord_bars * 4 * tr.beat
    eighth = tr.beat / 2
    for s in range(tr.bars * 8):
        t0 = s * eighth
        chord = tr.chords[int(t0 // chord_len) % len(tr.chords)]
        root = chord[0] - 12
        # Driving eighth-note ostinato: root, root, fifth, octave.
        note = root + [0, 0, 7, 12][s % 4]
        place(buf, pluck_note(note, eighth, r, 700) * 0.42, samples(t0))
        if s % 2 == 0:
            place(buf, hat(r) * (0.16 if s % 4 else 0.1), samples(t0))
        else:
            place(buf, hat(r) * 0.12, samples(t0))
    for b in range(tr.bars * 4):
        t0 = b * tr.beat
        if b % 4 in (0, 2) or (b % 8 == 7):
            place(buf, kick(r) * 0.75, samples(t0))
        if b % 4 == 3 and b % 16 != 15:
            place(buf, snap(r) * 0.28, samples(t0))
        if b % 16 == 15:
            place(buf, hat(r, True) * 0.22, samples(t0 + tr.beat / 2))
    # Dark sustained fifth an octave down, for weight.
    for c in range(tr.bars // tr.chord_bars):
        chord = tr.chords[c % len(tr.chords)]
        drone = pad_note(chord[0] - 12, chord_len, r) + pad_note(chord[0] - 5, chord_len, r)
        place(buf, lowpass(drone, 500) * 0.18, samples(c * chord_len))
    ir = impulse_response(2.0, r, damping=3000)
    return reverb(buf, ir, 0.2)


def render(tr: Track) -> dict[str, np.ndarray]:
    """Returns the named stems of a track, levelled together: one gain for all of them, set so the
    full mix reaches the loudness target without passing the peak ceiling."""
    r = np.random.default_rng(tr.seed)
    stems = {"calm": render_calm(tr, r)}
    if tr.tension:
        stems["tension"] = render_tension(tr, np.random.default_rng(tr.seed + 1000)) * 1.6
    stems = {k: s - s.mean(axis=0) for k, s in stems.items()}
    mix = sum(stems.values())
    gain = db(tr.rms_db) / np.sqrt(np.mean(mix ** 2))
    gain = min(gain, db(-1.5) / np.max(np.abs(mix)))
    return {k: s * gain for k, s in stems.items()}


# Keys: menu in A minor, then D minor, E minor and F# minor in the match, maj7 and add9 colours.
TRACKS = [
    Track("menu", bpm=66, bars=16, chord_bars=4, seed=11, bells=0.55, arp_density=0.12, pad_cutoff=1100, tension=False, rms_db=-20,
          chords=[[57, 60, 64, 67, 71], [53, 57, 60, 64, 67], [48, 55, 59, 62, 64], [52, 55, 59, 62, 66]]),
    Track("match_aube", bpm=78, bars=24, chord_bars=2, seed=21, bells=0.35, arp_density=0.38, pad_cutoff=1500,
          chords=[[50, 57, 60, 64, 65], [46, 53, 57, 60, 62], [53, 57, 60, 64, 67], [48, 55, 60, 62, 64],
                  [50, 57, 60, 64, 65], [46, 53, 57, 62, 65]]),
    Track("match_reseau", bpm=86, bars=24, chord_bars=2, seed=31, bells=0.25, arp_density=0.5, pad_cutoff=1700,
          chords=[[52, 59, 62, 66, 67], [48, 55, 59, 62, 64], [55, 59, 62, 66, 69], [50, 57, 62, 64, 66]]),
    Track("match_horizon", bpm=72, bars=20, chord_bars=2, seed=41, bells=0.45, arp_density=0.3, pad_cutoff=1300,
          chords=[[54, 61, 64, 68, 69], [50, 57, 61, 64, 66], [57, 61, 64, 68, 71], [52, 59, 64, 66, 68], [49, 56, 61, 64, 68]]),
]


def stingers() -> dict[str, np.ndarray]:
    """Victory and defeat: short non-looping cues played on the music bus at the end of a match."""
    r = np.random.default_rng(77)
    out = {}
    for name, chords, cutoff in (
        ("victory", [[48, 55, 60, 64, 67], [53, 57, 60, 65, 69], [48, 55, 64, 67, 72, 76]], 2600),
        ("defeat", [[45, 52, 57, 60, 64], [41, 48, 53, 56, 60], [40, 47, 52, 55, 59]], 1100),
    ):
        dur = 2.2
        L = samples(dur * len(chords) + 5)
        buf = np.zeros((L, 2))
        for k, chord in enumerate(chords):
            at = samples(k * dur * (0.6 if name == "victory" else 1))
            hold = dur * (2.5 if k == len(chords) - 1 else 1)
            for note in chord[1:]:
                x = pad_note(note, hold, r)
                buf[at:at + len(x)] += fade(x, 0.002, 0.3)[: L - at]
            b = bass_note(chord[0] - 12, hold) * 0.6
            buf[at:at + len(b)] += fade(b, 0.002, 0.3)[: L - at]
            bell = bell_note(chord[-1] + 12, r, 4) * 0.25
            buf[at:at + len(bell)] += fade(bell, 0.002, 0.3)[: L - at]
        buf = lowpass(buf, cutoff)
        ir = impulse_response(4.0, r, damping=2600)
        buf = reverb(np.pad(buf, ((0, samples(4)), (0, 0))), ir, 0.4)
        tail = np.abs(buf).max(axis=1) > 1e-4 * np.abs(buf).max()
        buf = buf[: int(np.nonzero(tail)[0][-1]) + 1]
        buf[-samples(0.5):] *= np.linspace(1, 0, samples(0.5))[:, None]
        out[name] = normalize_rms(buf, -18, -1.5)
    return out
