"""Variante régionale de hq.py, style « middleeast » (art/lib/architecture.py)."""

import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import hq  # noqa: E402

hq.build("middleeast")
