"""Objective measures of a sound file, for ears that cannot listen: loudness, peaks, timing, rough spectrum.

Loudness follows EBU R128 through ffmpeg's ebur128 filter. A sound effect is judged by its loudest
momentary loudness (400 ms window, "M max"): integrated loudness means little for a 0.2 s hit. A loop
(ambience, music) is judged by its integrated loudness. Mono files are measured as dual mono, since the
game plays them on both speakers.
Usage: python3 art/audio/measure.py FILE_OR_DIR... [--csv OUT.csv]
"""
from __future__ import annotations

import csv
import re
import subprocess
import sys
from dataclasses import asdict, dataclass
from pathlib import Path

import numpy as np
import soundfile as sf


@dataclass
class Measure:
    file: str
    channels: int
    seconds: float
    peak_db: float
    true_peak_db: float
    lufs_m_max: float
    lufs_i: float
    lead_ms: float
    centroid_hz: float
    low_pct: float
    mid_pct: float
    presence_pct: float
    air_pct: float
    edge_db: float
    bursts: int


def dbfs(x: float) -> float:
    return 20 * np.log10(max(x, 1e-12))


def true_peak(x: np.ndarray) -> float:
    """Peak of the 4x band-limited upsampled signal: catches inter-sample overs a DAC would produce."""
    n = x.shape[0]
    up = np.fft.irfft(np.fft.rfft(x, axis=0), n=4 * n, axis=0) * 4
    return float(np.max(np.abs(up)))


# Edges of a one-shot (see edge_db, edge_bursts): what a player hears as a click or a glitch.
FRAME_MS, SILENT_DB, BURST_MAX_MS, GAP_MIN_MS = 5, -45.0, 80, 25


def frames_db(mono: np.ndarray, sr: int) -> np.ndarray:
    """RMS level (dBFS) of consecutive 5 ms frames."""
    n = int(sr * FRAME_MS / 1000)
    k = len(mono) // n
    if k == 0:
        return np.array([dbfs(float(np.sqrt(np.mean(mono ** 2))))])
    rms = np.sqrt(np.mean(mono[: k * n].reshape(k, n) ** 2, axis=1))
    return 20 * np.log10(np.maximum(rms, 1e-12))


def edge_db(mono: np.ndarray, sr: int) -> float:
    """Loudest of the first and last 5 ms: above -45 dBFS a file starts or stops on a click."""
    f = frames_db(mono, sr)
    return float(max(f[0], f[-1]))


def edge_bursts(mono: np.ndarray, sr: int) -> list[tuple[int, int]]:
    """
    Isolated bursts at either end, as (first, last) frame: a run of sound shorter than 80 ms, cut off from the rest by
    at least 25 ms under -45 dBFS. ElevenLabs sometimes leaves such a blip before or after the speech.
    """
    loud = frames_db(mono, sr) > SILENT_DB
    runs, i = [], 0
    while i < len(loud):
        if loud[i]:
            j = i
            while j + 1 < len(loud) and loud[j + 1]:
                j += 1
            runs.append((i, j))
            i = j + 1
        else:
            i += 1
    # Runs closer than the gap are one sound (a breath flickering around the threshold, the syllables of a word).
    merged = []
    for r in runs:
        if merged and (r[0] - merged[-1][1] - 1) * FRAME_MS < GAP_MIN_MS:
            merged[-1] = (merged[-1][0], r[1])
        else:
            merged.append(r)
    runs = merged
    if len(runs) < 2:
        return []
    short = lambda r: (r[1] - r[0] + 1) * FRAME_MS < BURST_MAX_MS
    gap = lambda a, b: (b[0] - a[1] - 1) * FRAME_MS >= GAP_MIN_MS
    out = []
    if short(runs[0]) and gap(runs[0], runs[1]):
        out.append(runs[0])
    if short(runs[-1]) and gap(runs[-2], runs[-1]):
        out.append(runs[-1])
    return out


def pitch_track(mono: np.ndarray, sr: int, lo: float = 60, hi: float = 500) -> np.ndarray:
    """
    Fundamental frequency (Hz) of each 40 ms frame, every 10 ms, by YIN (de Cheveigné and Kawahara, 2002) on the signal
    low-passed at 1 kHz and taken to 8 kHz; 0 where unvoiced or quiet. A raised or shouted voice, rich in harmonics, fools
    a plain autocorrelation; YIN's cumulative normalized difference does not.
    """
    step = max(1, sr // 8000)
    spec = np.fft.rfft(mono)
    spec[np.fft.rfftfreq(len(mono), 1 / sr) > 1000] = 0
    x = np.fft.irfft(spec, len(mono))[::step]
    rate = sr / step
    n, hop = int(0.04 * rate), int(0.01 * rate)
    t_min, t_max = int(rate / hi), int(rate / lo)
    if len(x) < n + t_max:
        return np.zeros(0)
    peak = np.max(np.abs(x)) or 1.0
    out = []
    for at in range(0, len(x) - n - t_max, hop):
        f = x[at:at + n + t_max]
        if np.sqrt(np.mean(f[:n] ** 2)) < peak * 0.03:
            out.append(0.0)
            continue
        d = np.array([np.sum((f[:n] - f[tau:tau + n]) ** 2) for tau in range(t_max + 1)])
        cmnd = d[1:] * np.arange(1, t_max + 1) / (np.cumsum(d[1:]) + 1e-12)
        below = np.nonzero(cmnd[t_min - 1:] < 0.2)[0]
        if not len(below):
            out.append(0.0)
            continue
        tau = below[0] + t_min
        while tau < t_max and cmnd[tau] < cmnd[tau - 1]:
            tau += 1
        out.append(rate / tau)
    return np.array(out)


def tone(mono: np.ndarray, sr: int) -> dict:
    """
    What makes a line sound light or grave, in numbers: median pitch, its spread (standard deviation, semitones), how much
    it rises from the first to the last third of the voiced frames (semitones: a cheerful or questioning line rises),
    the voiced time, and the voiced share of the loud frames (a whisper or a hoarse breath scores under 0.3, a spoken
    line 0.4 to 0.8, measured 11/12). A grave, pressing line is low, narrow, falling, short and voiced.
    """
    f0 = pitch_track(mono, sr)
    hop = int(0.01 * sr)
    rms = np.array([np.sqrt(np.mean(mono[i * hop:i * hop + 4 * hop] ** 2)) for i in range(len(f0))])
    loud = rms > (np.max(rms) if len(rms) else 0) * 0.1
    share = float(np.mean(f0[loud] > 0)) if loud.any() else 0.0
    v = f0[f0 > 0]
    if len(v) < 6:
        return {"median_hz": 0.0, "spread_st": 0.0, "rise_st": 0.0, "voiced_s": len(v) * 0.01, "voiced_share": share}
    st = 12 * np.log2(v / np.median(v))
    third = len(st) // 3
    return {"median_hz": float(np.median(v)), "spread_st": float(np.std(st)),
            "rise_st": float(np.median(st[-third:]) - np.median(st[:third])), "voiced_s": len(v) * 0.01,
            "voiced_share": share}


def loudness(path: Path, mono: bool) -> tuple[float, float]:
    """(momentary max, integrated) in LUFS. Half a second of silence is appended so a short hit fills a window."""
    opts = "framelog=verbose" + (":dualmono=true" if mono else "")
    out = subprocess.run(["ffmpeg", "-nostats", "-hide_banner", "-loglevel", "verbose", "-i", str(path), "-af", f"apad=pad_dur=0.5,ebur128={opts}", "-f", "null", "-"],
                         capture_output=True, text=True).stderr
    m = [float(v) for v in re.findall(r"\bM:\s*(-?[\d.]+)", out)]
    i = re.findall(r"I:\s*(-?[\d.]+) LUFS", out)
    return (max(m) if m else -120.0, float(i[-1]) if i else -70.0)


def measure(path: Path, root: Path | None = None) -> Measure:
    x, sr = sf.read(path, always_2d=True)
    mono = x.mean(axis=1)
    peak = float(np.max(np.abs(x)))
    above = np.nonzero(np.abs(mono) > peak * 10 ** (-30 / 20))[0]
    lead = above[0] / sr * 1000 if len(above) else 0.0
    spec = np.abs(np.fft.rfft(mono)) ** 2
    freqs = np.fft.rfftfreq(len(mono), 1 / sr)
    total = float(spec.sum()) or 1.0
    band = lambda lo, hi: 100 * float(spec[(freqs >= lo) & (freqs < hi)].sum()) / total
    m_max, integ = loudness(path, x.shape[1] == 1)
    return Measure(
        file=str(path.relative_to(root)) if root else path.name, channels=x.shape[1], seconds=len(x) / sr,
        peak_db=dbfs(peak), true_peak_db=dbfs(true_peak(x)), lufs_m_max=m_max, lufs_i=integ, lead_ms=lead,
        centroid_hz=float((freqs * spec).sum() / total), low_pct=band(0, 200), mid_pct=band(200, 2000),
        presence_pct=band(2000, 6000), air_pct=band(6000, sr / 2 + 1),
        edge_db=edge_db(mono, sr), bursts=len(edge_bursts(mono, sr)))


def files_of(args: list[str]) -> list[tuple[Path, Path]]:
    out = []
    for a in args:
        p = Path(a)
        out += [(f, p) for f in sorted(p.rglob("*.ogg"))] if p.is_dir() else [(p, p.parent)]
    return out


def main() -> int:
    args = sys.argv[1:]
    out_csv = None
    if "--csv" in args:
        k = args.index("--csv")
        out_csv = args[k + 1]
        del args[k:k + 2]
    rows = [measure(f, root) for f, root in files_of(args)]
    print(f"{'fichier':44} {'can':>3} {'durée':>6} {'crête':>6} {'vraie':>6} {'M max':>6} {'I':>6} {'tête':>5} {'centr':>6} {'<200':>5} {'2-6k':>5} {'>6k':>5} {'bord':>6} {'raf':>3}")
    for r in rows:
        print(f"{r.file:44} {r.channels:>3} {r.seconds:>5.2f}s {r.peak_db:>6.1f} {r.true_peak_db:>6.1f} {r.lufs_m_max:>6.1f} {r.lufs_i:>6.1f} "
              f"{r.lead_ms:>4.0f}m {r.centroid_hz:>6.0f} {r.low_pct:>5.1f} {r.presence_pct:>5.1f} {r.air_pct:>5.1f} {r.edge_db:>6.1f} {r.bursts:>3}")
    if out_csv:
        with open(out_csv, "w", newline="") as f:
            w = csv.DictWriter(f, fieldnames=list(asdict(rows[0]).keys()))
            w.writeheader()
            for r in rows:
                w.writerow(asdict(r))
    return 0


if __name__ == "__main__":
    sys.exit(main())
