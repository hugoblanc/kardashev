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


def dbfs(x: float) -> float:
    return 20 * np.log10(max(x, 1e-12))


def true_peak(x: np.ndarray) -> float:
    """Peak of the 4x band-limited upsampled signal: catches inter-sample overs a DAC would produce."""
    n = x.shape[0]
    up = np.fft.irfft(np.fft.rfft(x, axis=0), n=4 * n, axis=0) * 4
    return float(np.max(np.abs(up)))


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
        presence_pct=band(2000, 6000), air_pct=band(6000, sr / 2 + 1))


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
    print(f"{'fichier':44} {'can':>3} {'durée':>6} {'crête':>6} {'vraie':>6} {'M max':>6} {'I':>6} {'tête':>5} {'centr':>6} {'<200':>5} {'2-6k':>5} {'>6k':>5}")
    for r in rows:
        print(f"{r.file:44} {r.channels:>3} {r.seconds:>5.2f}s {r.peak_db:>6.1f} {r.true_peak_db:>6.1f} {r.lufs_m_max:>6.1f} {r.lufs_i:>6.1f} "
              f"{r.lead_ms:>4.0f}m {r.centroid_hz:>6.0f} {r.low_pct:>5.1f} {r.presence_pct:>5.1f} {r.air_pct:>5.1f}")
    if out_csv:
        with open(out_csv, "w", newline="") as f:
            w = csv.DictWriter(f, fieldnames=list(asdict(rows[0]).keys()))
            w.writeheader()
            for r in rows:
                w.writerow(asdict(r))
    return 0


if __name__ == "__main__":
    sys.exit(main())
