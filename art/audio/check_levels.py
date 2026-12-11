"""Checks every sound of game/assets/audio/ without listening: decodes the Ogg files as the game will.

Fails (exit 1) on: clipping, true peak above -0.5 dBFS (4x oversampled), silent file, DC offset, a loop
(music, ambience) with a seam (jump between the last and first sample), match stems of different lengths,
calm + tension summed above 0 dBFS, and for the generated sounds (fx, voice, ambience, see tools/gen-sfx.py):
loudness off its target (unless the true peak held it back), or a late start (silence before the attack).
Prints a table of peak, true peak, RMS and loudness.
Usage: python3 art/audio/check_levels.py
"""
from __future__ import annotations

import sys
from pathlib import Path

import numpy as np
import soundfile as sf

from measure import dbfs, measure, true_peak  # noqa: F401  (true_peak is imported from here by build.py)

ROOT = Path(__file__).resolve().parents[2]
AUDIO = ROOT / "game" / "assets" / "audio"
TRUE_PEAK_MAX = -0.5
# Generated sounds: loudest 400 ms at -16 LUFS for one-shots, integrated -20 LUFS for ambiences (tools/gen-sfx.py).
ONE_SHOT_TARGET, LOOP_TARGET, LOUDNESS_TOLERANCE = -16.0, -20.0, 1.5
# A file whose gain stopped at the true peak ceiling (a short click or crack, waves on a shore) may stay under its target.
TP_LIMITED = -2.5
# Longest silence before the attack of an effect (ms), 10 ms of zero margin included. Not for voices: a sigh or a breath may open the line.
MAX_LEAD_MS = {"fx": 30.0}
# Level of the first and last 5 ms (dBFS): above it, the file starts or stops on a click (measure.edge_db).
MAX_EDGE_DB = -45.0


def is_loop(path: Path) -> bool:
    return path.parent.name == "ambience" or (path.parent.name == "music" and path.stem not in ("victory", "defeat"))


def generated_failures(path: Path, rel: Path) -> list[str]:
    folder = rel.parts[0]
    if folder not in ("fx", "voice", "ambience"):
        return []
    m = measure(path, AUDIO)
    out = []
    if folder == "ambience":
        if m.lufs_i > LOOP_TARGET + LOUDNESS_TOLERANCE or (m.lufs_i < LOOP_TARGET - LOUDNESS_TOLERANCE and m.true_peak_db < TP_LIMITED):
            out.append(f"{rel}: loudness intégrée {m.lufs_i:.1f} LUFS (cible {LOOP_TARGET})")
        return out
    if m.lufs_m_max > ONE_SHOT_TARGET + LOUDNESS_TOLERANCE or (m.lufs_m_max < ONE_SHOT_TARGET - LOUDNESS_TOLERANCE and m.true_peak_db < TP_LIMITED):
        out.append(f"{rel}: loudness {m.lufs_m_max:.1f} LUFS (cible {ONE_SHOT_TARGET})")
    if folder in MAX_LEAD_MS and m.lead_ms > MAX_LEAD_MS[folder]:
        out.append(f"{rel}: {m.lead_ms:.0f} ms de silence avant l'attaque")
    if m.edge_db > MAX_EDGE_DB:
        out.append(f"{rel}: {m.edge_db:.0f} dBFS dans les 5 premières ou dernières ms (clic)")
    # Only voices: in an effect, a short separate burst is part of the sound (a second drum hit, a stone falling).
    if folder == "voice" and m.bursts:
        out.append(f"{rel}: {m.bursts} rafale(s) isolée(s) au bord (artefact de génération)")
    return out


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
        if clipped:
            failures.append(f"{rel}: {clipped} échantillons saturés")
        if dbfs(tp) > TRUE_PEAK_MAX:
            failures.append(f"{rel}: crête vraie {dbfs(tp):.2f} dBFS > {TRUE_PEAK_MAX}")
        if dbfs(rms) < -50:
            failures.append(f"{rel}: quasi silencieux ({dbfs(rms):.1f} dBFS RMS)")
        if dc > 0.01:
            failures.append(f"{rel}: composante continue {dc:.3f}")
        if sr != 44100:
            failures.append(f"{rel}: fréquence {sr} Hz (44100 attendu)")
        failures += generated_failures(path, rel)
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
