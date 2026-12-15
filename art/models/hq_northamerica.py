"""Variante régionale de hq.py, style « northamerica » (art/lib/architecture.py)."""

import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import hq  # noqa: E402

hq.build("northamerica")
