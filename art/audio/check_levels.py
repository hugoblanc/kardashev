"""Checks every sound of game/assets/audio/ without listening: decodes the Ogg files as the game will.

Fails (exit 1) on: clipping, true peak above -0.5 dBFS (4x oversampled), silent file, DC offset,
music loops with a seam (jump between the last and first sample), match stems of different lengths,
or calm + tension summed above 0 dBFS. Prints a table of peak, true peak and RMS levels.
Usage: python3 art/audio/check_levels.py
"""
from __future__ import annotations

import sys
from pathlib import Path

import numpy as np
import soundfile as sf

ROOT = Path(__file__).resolve().parents[2]
AUDIO = ROOT / "game" / "assets" / "audio"
TRUE_PEAK_MAX = -0.5
CC0_TRUE_PEAK_MAX = 0.0


def dbfs(x: float) -> float:
    return 20 * np.log10(max(x, 1e-12))


def true_peak(x: np.ndarray) -> float:
    """Peak of the 4x band-limited upsampled signal: catches inter-sample overs a DAC would produce."""
    n = x.shape[0]
    spec = np.fft.rfft(x, axis=0)
    up = np.fft.irfft(spec, n=4 * n, axis=0) * 4
    return float(np.max(np.abs(up)))


def is_loop(path: Path) -> bool:
    return path.parent.name == "music" and path.stem not in ("victory", "defeat")


def main() -> int:
    failures = []
    rows = []
    lengths: dict[str, dict[str, int]] = {}
    files = sorted(AUDIO.rglob("*.ogg"))
    if not files:
        print("aucun fichier audio")
        return 1
    for path in files:
        x, sr = sf.read(path, always_2d=True)
        rel = path.relative_to(AUDIO)
        peak = float(np.max(np.abs(x)))
        tp = true_peak(x)
        rms = float(np.sqrt(np.mean(x ** 2)))
        dc = float(np.max(np.abs(np.mean(x, axis=0))))
        clipped = int(np.sum(np.abs(x) >= 0.999))
        rows.append((str(rel), x.shape[1], len(x) / sr, dbfs(peak), dbfs(tp), dbfs(rms)))
        limit = CC0_TRUE_PEAK_MAX if rel.parts[0] == "cc0" else TRUE_PEAK_MAX
        if clipped:
            failures.append(f"{rel}: {clipped} échantillons saturés")
        if dbfs(tp) > limit:
            failures.append(f"{rel}: crête vraie {dbfs(tp):.2f} dBFS > {limit}")
        if dbfs(rms) < -50:
            failures.append(f"{rel}: quasi silencieux ({dbfs(rms):.1f} dBFS RMS)")
        if dc > 0.01:
            failures.append(f"{rel}: composante continue {dc:.3f}")
        if sr != 44100:
            failures.append(f"{rel}: fréquence {sr} Hz (44100 attendu)")
        if is_loop(path):
            # A seamless loop jumps from its last sample to its first no more than between two typical neighbours.
            step = np.abs(np.diff(x, axis=0))
            seam = float(np.max(np.abs(x[0] - x[-1])))
            if seam > max(4 * np.percentile(step, 99.9), 0.02):
                failures.append(f"{rel}: raccord de boucle audible (saut {seam:.3f})")
            if "_" in path.stem and path.stem.rsplit("_", 1)[1] in ("calm", "tension"):
                track, stem = path.stem.rsplit("_", 1)
                lengths.setdefault(track, {})[stem] = len(x)
    for track, stems in lengths.items():
        if len(set(stems.values())) > 1:
            failures.append(f"music/{track}: pistes de longueurs différentes {stems}")
        if len(stems) == 2:
            a, _ = sf.read(AUDIO / "music" / f"{track}_calm.ogg", always_2d=True)
            b, _ = sf.read(AUDIO / "music" / f"{track}_tension.ogg", always_2d=True)
            m = min(len(a), len(b))
            both = dbfs(float(np.max(np.abs(a[:m] + b[:m]))))
            rows.append((f"music/{track} (calme + tension)", 2, m / 44100, both, both, dbfs(float(np.sqrt(np.mean((a[:m] + b[:m]) ** 2))))))
            if both > 0:
                failures.append(f"music/{track}: calme + tension saturent ensemble ({both:.2f} dBFS)")

    print(f"{'fichier':48} {'can':>3} {'durée':>7} {'crête':>7} {'vraie':>7} {'RMS':>7}")
    for name, ch, dur, p, tp, rms in rows:
        print(f"{name:48} {ch:>3} {dur:>6.2f}s {p:>7.1f} {tp:>7.1f} {rms:>7.1f}")
    print(f"{len(files)} fichiers")
    for f in failures:
        print("ÉCHEC", f)
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
