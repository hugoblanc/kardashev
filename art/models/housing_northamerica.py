"""Variante régionale de housing.py, style « northamerica » (art/lib/architecture.py)."""

import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import housing  # noqa: E402

housing.build("northamerica")
