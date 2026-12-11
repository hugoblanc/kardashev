"""Writes the synthesized music to game/assets/audio/music/ (Ogg Vorbis).

Sound effects, voices and ambiences are not synthesized any more: tools/gen-sfx.py makes them with ElevenLabs.
Usage: python3 art/audio/build.py [name...]   (no name: everything; a name is a track or a stinger)
Needs numpy and soundfile (python3 -m pip install --user numpy soundfile).
"""
from __future__ import annotations

import sys
from pathlib import Path

import numpy as np
import soundfile as sf

import music
from check_levels import true_peak
from dsp import SR, db

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "game" / "assets" / "audio"
# libsndfile: 0 = best Vorbis quality, 1 = smallest. Music is stereo and long, so a bit lean.
MUSIC_QUALITY = 0.6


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


if __name__ == "__main__":
    build_music(set(sys.argv[1:]) or None)
