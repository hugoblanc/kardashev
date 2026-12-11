"""Measures, without listening, whether the match music shares one theme: key, tempo, and how closely each piece
replays the harmony of the theme's statement.

For every piece: the key (Krumhansl-Schmuckler on the mean chroma), the tempo (autocorrelation of the onset
envelope), the brightness (spectral centroid) and stereo width, and a "theme" score: the best mean cosine similarity
between the theme's beat-synchronous chroma (its statement, tools/gen-sfx.py THEME_RANGE_MS) and any stretch of the
piece of the same number of beats, over every offset and transposition. Unrelated music in the same key scores lower
than a piece that replays the theme: the reference column runs the same score on files outside the theme, if given.
Usage: python3 art/audio/theme_check.py [--theme age1_calm.ogg] [--range 22,52] [--ref FILE...]
Measured 11/12: every piece 0.90 to 0.93, the old synthesized music 0.74 to 0.81 (under 0.85 means another tune).
"""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

import numpy as np
import soundfile as sf

ROOT = Path(__file__).resolve().parents[2]
MUSIC = ROOT / "game" / "assets" / "audio" / "music"
SR = 22050
NOTES = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"]
MAJOR = np.array([6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88])
MINOR = np.array([6.33, 2.68, 3.52, 5.38, 2.60, 3.53, 2.54, 4.75, 3.98, 2.69, 3.34, 3.17])
FRAME, HOP = 4096, 1024


def load(path: Path) -> tuple[np.ndarray, float]:
    x, sr = sf.read(path, always_2d=True)
    width = float(np.std(x[:, 0] - x[:, 1]) / max(np.std(x[:, 0] + x[:, 1]), 1e-9)) if x.shape[1] == 2 else 0.0
    mono = x.mean(axis=1)
    k = sr // SR if sr % SR == 0 else 2
    return mono[::k] if k > 1 else mono, width


def spectrogram(x: np.ndarray) -> np.ndarray:
    n = 1 + (len(x) - FRAME) // HOP
    idx = np.arange(FRAME)[None, :] + HOP * np.arange(n)[:, None]
    return np.abs(np.fft.rfft(x[idx] * np.hanning(FRAME), axis=1))


def chroma(spec: np.ndarray) -> np.ndarray:
    freqs = np.fft.rfftfreq(FRAME, 1 / SR)
    keep = (freqs > 55) & (freqs < 2000)
    pc = (np.round(12 * np.log2(freqs[keep] / 440.0)) + 9) % 12
    out = np.zeros((spec.shape[0], 12))
    for c in range(12):
        out[:, c] = spec[:, keep][:, pc == c].sum(axis=1)
    return out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9)


def key_of(mean_chroma: np.ndarray) -> str:
    best = max(((np.corrcoef(np.roll(prof, k), mean_chroma)[0, 1], f"{NOTES[k]} {name}")
                for prof, name in ((MAJOR, "majeur"), (MINOR, "mineur")) for k in range(12)))
    return best[1]


def onset_envelope(spec: np.ndarray) -> np.ndarray:
    flux = np.maximum(np.diff(np.log1p(spec), axis=0), 0).sum(axis=1)
    return flux - np.convolve(flux, np.ones(16) / 16, mode="same")


def tempo(env: np.ndarray) -> float:
    """Beats per minute between 60 and 160, from the autocorrelation of the onset envelope."""
    env = env - env.mean()
    ac = np.correlate(env, env, mode="full")[len(env) - 1:]
    fps = SR / HOP
    lags = np.arange(len(ac))
    ok = (lags >= fps * 60 / 160) & (lags <= fps * 60 / 60)
    lag = lags[ok][np.argmax(ac[ok])]
    return 60 * fps / lag


def beat_chroma(ch: np.ndarray, bpm: float) -> np.ndarray:
    per = SR / HOP * 60 / bpm
    n = int(len(ch) / per)
    out = np.array([ch[int(i * per):max(int((i + 1) * per), int(i * per) + 1)].mean(axis=0) for i in range(n)])
    return out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9)


def theme_score(theme: np.ndarray, piece: np.ndarray) -> float:
    """Best mean similarity of the theme's beats to a stretch of the piece, over offsets and transpositions."""
    n = len(theme)
    if len(piece) < n:
        return float("nan")
    best = 0.0
    for t in range(12):
        rolled = np.roll(theme, t, axis=1)
        for off in range(len(piece) - n + 1):
            best = max(best, float(np.mean(np.sum(rolled * piece[off:off + n], axis=1))))
    return best


def analyse(path: Path) -> dict:
    x, width = load(path)
    spec = spectrogram(x)
    ch = chroma(spec)
    env = onset_envelope(spec)
    bpm = tempo(env)
    freqs = np.fft.rfftfreq(FRAME, 1 / SR)
    power = spec ** 2
    centroid = float((power * freqs).sum() / max(power.sum(), 1e-9))
    return {"path": path, "seconds": len(x) / SR, "key": key_of(ch.mean(axis=0)), "bpm": bpm, "centroid": centroid,
            "width": width, "chroma": ch}


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--theme", default="age1_calm.ogg")
    ap.add_argument("--range", default="22,52", help="seconds of the theme's statement")
    ap.add_argument("--ref", nargs="*", default=[], help="files outside the theme, for comparison")
    args = ap.parse_args()
    start, end = (float(v) for v in args.range.split(","))
    theme = analyse(MUSIC / args.theme)
    a, b = int(start * SR / HOP), int(end * SR / HOP)
    # Each side is cut at its own beat (the piece below at its tempo), so phrases line up whatever the tempo.
    theme_beats = beat_chroma(theme["chroma"][a:b], theme["bpm"])
    pieces = [MUSIC / f for f in sorted(p.name for p in MUSIC.glob("*.ogg"))] + [Path(r) for r in args.ref]
    print(f"thème : {args.theme} de {start:.0f} à {end:.0f} s, {len(theme_beats)} temps à {theme['bpm']:.0f} BPM")
    print(f"{'fichier':28} {'durée':>6} {'tonalité':>10} {'BPM':>5} {'centr':>6} {'largeur':>7} {'thème':>6}")
    for p in pieces:
        r = analyse(p)
        score = theme_score(theme_beats, beat_chroma(r["chroma"], r["bpm"]))
        tag = "" if p.parent == MUSIC else "  (référence)"
        print(f"{p.name:28} {r['seconds']:>5.0f}s {r['key']:>10} {r['bpm']:>5.0f} {r['centroid']:>6.0f} {r['width']:>7.2f} {score:>6.3f}{tag}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
