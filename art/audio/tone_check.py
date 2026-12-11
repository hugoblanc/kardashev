"""Survey of the tone of every unit line and announcement, without listening (art/audio/measure.tone).

Reads the raw ElevenLabs downloads (before the radio, whose band-pass hides a low voice's pitch) and prints, per file:
median pitch, pitch spread, rise from the first to the last third, voiced time, and the pitch relative to the median
of the same voice. A line is flagged "léger ?" when it rises at the end and moves a lot (spread over 3.5 semitones and
rise over +2): the melody of a cheerful or questioning line, wrong for an alert or a soldier under fire.
Usage: python3 art/audio/tone_check.py [RAW_DIR] > table.tsv
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import numpy as np

from measure import tone

ROOT = Path(__file__).resolve().parents[2]
RAW = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "art" / "audio" / "elevenlabs" / "raw"
MANIFEST = json.loads((ROOT / "art" / "audio" / "elevenlabs" / "manifest.json").read_text())
SR = 44100


def read(path: Path) -> np.ndarray:
    import subprocess
    out = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(out, dtype=np.float32).astype(np.float64)


def main() -> int:
    rows = []
    for path in sorted((RAW / "voice").rglob("*.wav")):
        if ".take" in path.name:
            continue
        rel = path.relative_to(RAW).with_suffix(".ogg")
        info = MANIFEST["files"].get(str(rel), {})
        t = tone(read(path), SR)
        rows.append((str(rel), info.get("voice", ""), info.get("text", ""), t))
    by_voice: dict[str, list[float]] = {}
    for _, voice, _, t in rows:
        if t["median_hz"]:
            by_voice.setdefault(voice, []).append(t["median_hz"])
    print("fichier\tvoix\ttexte\thauteur Hz\técart voix (demi-tons)\tdispersion\tmontée\tvoisé s\talerte")
    for rel, voice, text, t in rows:
        ref = np.median(by_voice.get(voice, [t["median_hz"] or 1]))
        rel_st = 12 * np.log2(t["median_hz"] / ref) if t["median_hz"] else 0.0
        light = t["spread_st"] > 3.5 and t["rise_st"] > 2
        print(f"{rel}\t{voice}\t{text}\t{t['median_hz']:.0f}\t{rel_st:+.1f}\t{t['spread_st']:.1f}\t{t['rise_st']:+.1f}\t{t['voiced_s']:.2f}\t{'léger ?' if light else ''}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
