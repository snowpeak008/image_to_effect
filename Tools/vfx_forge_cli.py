#!/usr/bin/env python3
"""VFX-Forge v2.0 Backward-Compatible CLI Wrapper.

Delegates directly to the standard Python package `vfx_forge.cli` so legacy
invocations like `python Tools/vfx_forge_cli.py validate --recipe ...` continue
to work identically alongside `python -m vfx_forge.cli` and `vfx-forge`.
"""

from __future__ import annotations

import sys
from pathlib import Path

FORGE_ROOT = Path(__file__).resolve().parent.parent
if str(FORGE_ROOT) not in sys.path:
    sys.path.insert(0, str(FORGE_ROOT))

from vfx_forge.cli import main  # noqa: E402

if __name__ == "__main__":
    raise SystemExit(main())
