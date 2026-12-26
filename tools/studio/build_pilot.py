#!/usr/bin/env python3
"""Backwards-compatible entrypoint delegating to manifest-driven studio_build.py (ART-4A)."""

from __future__ import annotations

import sys

from studio_build import main

if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
