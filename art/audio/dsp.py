"""Small numpy DSP kit for the game's synthesized sounds: oscillators, envelopes, filters, reverb.

Everything is deterministic: randomness always comes from a seeded numpy Generator, so the same
script always writes the same samples (art/audio/build.sh is reproducible like art/build.sh).
Music is rendered "circularly": notes and reverb tails that pass the end of the loop wrap to its
start, so a track loops without a seam.
"""
from __future__ import annotations

import numpy as np

SR = 44100


def seconds(n: int) -> float:
    return n / SR


def samples(sec: float) -> int:
    return int(round(sec * SR))


def time(sec: float) -> np.ndarray:
    return np.arange(samples(sec)) / SR


def rng(seed: int) -> np.random.Generator:
    return np.random.default_rng(seed)


def midi(note: float) -> float:
    return 440.0 * 2.0 ** ((note - 69) / 12)


def db(x: float) -> float:
    return 10 ** (x / 20)


# Oscillators -------------------------------------------------------------------------------------

def phase(freq, n: int) -> np.ndarray:
    """Running phase in cycles for a constant or per-sample frequency."""
    f = np.broadcast_to(np.asarray(freq, dtype=np.float64), (n,))
    return np.cumsum(f) / SR


def sine(freq, n: int, ph: float = 0.0) -> np.ndarray:
    return np.sin(2 * np.pi * (phase(freq, n) + ph))


def saw(freq, n: int, ph: float = 0.0, harmonics: int = 24) -> np.ndarray:
    """Band-limited sawtooth by additive synthesis: no aliasing, soft enough for pads."""
    p = phase(freq, n) + ph
    f0 = float(np.max(np.asarray(freq)))
    out = np.zeros(n)
    for k in range(1, harmonics + 1):
        if f0 * k > SR * 0.45:
            break
        out += np.sin(2 * np.pi * k * p) / k
    return out * (2 / np.pi)


def square(freq, n: int, harmonics: int = 15) -> np.ndarray:
    p = phase(freq, n)
    f0 = float(np.max(np.asarray(freq)))
    out = np.zeros(n)
    for k in range(1, 2 * harmonics, 2):
        if f0 * k > SR * 0.45:
            break
        out += np.sin(2 * np.pi * k * p) / k
    return out * (4 / np.pi)


def fm(carrier, ratio: float, index, n: int) -> np.ndarray:
    """Two-operator FM: bells (ratio 3.5, index decaying), metallic hits, radio chirps."""
    mod = np.sin(2 * np.pi * phase(np.asarray(carrier) * ratio, n)) * index
    return np.sin(2 * np.pi * phase(carrier, n) + mod)


def noise(n: int, r: np.random.Generator) -> np.ndarray:
    return r.uniform(-1, 1, n)


# Envelopes ---------------------------------------------------------------------------------------

def exp_decay(n: int, tau: float) -> np.ndarray:
    return np.exp(-np.arange(n) / SR / tau)


def adsr(n: int, a: float, d: float, s: float, r: float) -> np.ndarray:
    """Attack, decay, sustain level, release (seconds); the release ends the buffer."""
    na, nd, nr = samples(a), samples(d), samples(r)
    ns = max(n - na - nd - nr, 0)
    env = np.concatenate([
        np.linspace(0, 1, na, endpoint=False) ** 1.5 if na else np.zeros(0),
        1 - (1 - s) * (1 - np.exp(-5 * np.linspace(0, 1, nd, endpoint=False))) if nd else np.zeros(0),
        np.full(ns, s),
        s * np.linspace(1, 0, nr) ** 2 if nr else np.zeros(0),
    ])
    return np.pad(env, (0, max(n - len(env), 0)))[:n]


def fade(x: np.ndarray, fin: float = 0.002, fout: float = 0.01) -> np.ndarray:
    """Short fades so a sound never starts or stops on a click."""
    x = x.copy()
    a, b = min(samples(fin), len(x) // 2), min(samples(fout), len(x) // 2)
    if a:
        x[:a] *= np.linspace(0, 1, a)[:, None] if x.ndim == 2 else np.linspace(0, 1, a)
    if b:
        x[-b:] *= np.linspace(1, 0, b)[:, None] if x.ndim == 2 else np.linspace(1, 0, b)
    return x


# Filters -----------------------------------------------------------------------------------------

def _spectral(x: np.ndarray, gain_of_freq) -> np.ndarray:
    """Zero-phase static filter in the frequency domain (circular: fine for loops and padded hits)."""
    n = x.shape[0]
    spec = np.fft.rfft(x, axis=0)
    f = np.fft.rfftfreq(n, 1 / SR)
    g = gain_of_freq(f)
    if x.ndim == 2:
        g = g[:, None]
    return np.fft.irfft(spec * g, n=n, axis=0)


def lowpass(x: np.ndarray, cutoff: float, order: int = 2) -> np.ndarray:
    return _spectral(x, lambda f: 1 / np.sqrt(1 + (f / cutoff) ** (2 * order)))


def highpass(x: np.ndarray, cutoff: float, order: int = 2) -> np.ndarray:
    return _spectral(x, lambda f: 1 / np.sqrt(1 + (cutoff / np.maximum(f, 1e-3)) ** (2 * order)))


def bandpass(x: np.ndarray, center: float, q: float = 2.0) -> np.ndarray:
    return _spectral(x, lambda f: 1 / np.sqrt(1 + (q * (f / center - center / np.maximum(f, 1e-3))) ** 2))


def pad_tail(x: np.ndarray, sec: float) -> np.ndarray:
    """Room for a filter or reverb tail before a circular operation on a one-shot."""
    pad = [(0, samples(sec))] + ([(0, 0)] if x.ndim == 2 else [])
    return np.pad(x, pad)


def svf_sweep(x: np.ndarray, cutoff: np.ndarray, res: float = 0.3) -> np.ndarray:
    """Resonant state-variable lowpass with a per-sample cutoff (zaps, servo whines). Short sounds only."""
    lp = bp = 0.0
    out = np.empty_like(x)
    damp = 2 * (1 - res)
    fs = 2 * np.sin(np.pi * np.clip(cutoff, 20, SR / 6) / SR)
    for i in range(len(x)):
        hp = x[i] - lp - damp * bp
        bp += fs[i] * hp
        lp += fs[i] * bp
        out[i] = lp
    return out


# Space -------------------------------------------------------------------------------------------

def impulse_response(sec: float, r: np.random.Generator, damping: float = 3000.0, stereo: bool = True) -> np.ndarray:
    """Exponentially decaying noise that also gets darker over time: a plausible hall."""
    n = samples(sec)
    t = np.arange(2 * n) / SR
    ch = []
    for _ in range(2 if stereo else 1):
        # Built twice as long then cut: the zero-phase filter would wrap the loud start onto the end.
        early = noise(2 * n, r) * np.exp(-t / (sec / 6.9))
        dark = lowpass(early, damping)
        bright_part = early - dark
        ch.append(fade((dark + bright_part * np.exp(-t / 0.08))[:n], 0, 0.05))
    ir = np.stack(ch, axis=1) if stereo else ch[0]
    ir[0] = 0
    return ir / np.sqrt(np.sum(ir ** 2, axis=0))


def convolve_circular(x: np.ndarray, ir: np.ndarray) -> np.ndarray:
    """Circular convolution: the tail of the last notes wraps onto the start of the loop."""
    n = x.shape[0]
    if x.ndim == 1 and ir.ndim == 2:
        x = np.stack([x, x], axis=1)
    irp = np.zeros((n,) + ir.shape[1:])
    irp[: min(len(ir), n)] = ir[:n]
    return np.fft.irfft(np.fft.rfft(x, axis=0) * np.fft.rfft(irp, axis=0), n=n, axis=0)


def reverb(x: np.ndarray, ir: np.ndarray, wet: float) -> np.ndarray:
    dry = np.stack([x, x], axis=1) if x.ndim == 1 and ir.ndim == 2 else x
    return dry * (1 - wet * 0.5) + convolve_circular(x, ir) * wet


def pan(x: np.ndarray, p: float) -> np.ndarray:
    """Constant-power pan, p in [-1, 1]."""
    a = (p + 1) * np.pi / 4
    return np.stack([x * np.cos(a), x * np.sin(a)], axis=1)


def add_wrapped(buf: np.ndarray, x: np.ndarray, at: int) -> None:
    """Mixes x into the loop buffer at sample `at`, wrapping whatever passes the end."""
    n = buf.shape[0]
    idx = (at + np.arange(x.shape[0])) % n
    np.add.at(buf, idx, x)


def soft_clip(x: np.ndarray, drive: float = 1.0) -> np.ndarray:
    return np.tanh(x * drive) / np.tanh(drive)


# Levels ------------------------------------------------------------------------------------------

def normalize_peak(x: np.ndarray, peak_db: float = -1.0) -> np.ndarray:
    x = x - np.mean(x, axis=0)
    m = np.max(np.abs(x))
    return x if m == 0 else x * (db(peak_db) / m)


def normalize_rms(x: np.ndarray, rms_db: float, peak_ceiling_db: float = -1.0) -> np.ndarray:
    """Loudness target for music, never above the peak ceiling."""
    x = x - np.mean(x, axis=0)
    rms = np.sqrt(np.mean(x ** 2))
    x = x * (db(rms_db) / rms)
    m = np.max(np.abs(x))
    if m > db(peak_ceiling_db):
        x = soft_limit(x, db(peak_ceiling_db))
    return x


def soft_limit(x: np.ndarray, ceiling: float) -> np.ndarray:
    """Gentle knee above half the ceiling, then a final scale so the peak sits on the ceiling."""
    knee = ceiling * 0.5
    a = np.abs(x)
    over = a > knee
    y = x.copy()
    y[over] = np.sign(x[over]) * (knee + (ceiling - knee) * np.tanh((a[over] - knee) / (ceiling - knee)))
    m = np.max(np.abs(y))
    return y * (ceiling / m) if m > ceiling else y
