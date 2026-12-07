"""Writes the synthesized sounds and music to game/assets/audio/ (Ogg Vorbis).

Usage: python3 art/audio/build.py [name...]   (no name: everything; a name is a sound, a track or a stinger)
Needs numpy and soundfile (python3 -m pip install --user numpy soundfile).
"""
from __future__ import annotations

import sys
from pathlib import Path

import numpy as np
import soundfile as sf

import music
import sfx
from check_levels import true_peak
from dsp import SR, db, normalize_peak

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "game" / "assets" / "audio"
# libsndfile: 0 = best Vorbis quality, 1 = smallest. Music is stereo and long, so a bit leaner.
SFX_QUALITY, MUSIC_QUALITY = 0.45, 0.6


def write(path: Path, data: np.ndarray, quality: float) -> None:
    """Encodes, then decodes to measure: Vorbis can overshoot on sharp transients, so a file whose
    decoded true peak passes -1 dBFS is scaled down and encoded again."""
    path.parent.mkdir(parents=True, exist_ok=True)
    for _ in range(4):
        sf.write(path, data.astype(np.float32), SR, format="OGG", subtype="VORBIS", compression_level=quality)
        decoded, _ = sf.read(path, always_2d=True)
        tp = true_peak(decoded)
        if tp <= db(-1.0):
            break
        data = data * (db(-1.3) / tp)
    print(f"[audio] {path.relative_to(ROOT)}  {len(data) / SR:.2f} s")


def build_sfx(names: set[str] | None) -> None:
    for name, (count, gen) in sfx.SOUNDS.items():
        if names is not None and name not in names:
            continue
        # Fewer variants than last time: the old extra files would still be picked by the game.
        for old in (OUT / "sfx").glob(f"{name}_*.ogg"):
            old.unlink()
        for v in range(count):
            r = np.random.default_rng(abs(hash_name(name)) + v)
            write(OUT / "sfx" / f"{name}_{v + 1}.ogg", normalize_peak(gen(r, v), -1.0), SFX_QUALITY)


def build_music(names: set[str] | None) -> None:
    for tr in music.TRACKS:
        if names is not None and tr.name not in names:
            continue
        for stem, data in music.render(tr).items():
            # A single-stem piece (the menu) is just <name>.ogg; match tracks are <name>_calm / <name>_tension.
            write(OUT / "music" / (f"{tr.name}_{stem}.ogg" if tr.tension else f"{tr.name}.ogg"), data, MUSIC_QUALITY)
    if names is None or names & {"victory", "defeat"}:
        for name, data in music.stingers().items():
            if names is None or name in names:
                write(OUT / "music" / f"{name}.ogg", data, MUSIC_QUALITY)


def hash_name(name: str) -> int:
    """Stable across runs (Python's hash() is salted per process)."""
    h = 2166136261
    for ch in name.encode():
        h = ((h ^ ch) * 16777619) & 0xFFFFFFFF
    return h


if __name__ == "__main__":
    wanted = set(sys.argv[1:]) or None
    build_sfx(wanted)
    build_music(wanted)
