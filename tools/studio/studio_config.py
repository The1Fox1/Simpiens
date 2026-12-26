#!/usr/bin/env python3
"""Shared configuration, tool discovery, and Hearthlight palette helpers for the Simpiens Agentic Asset Studio."""

from __future__ import annotations

import json
import os
import shutil
import subprocess
import sys
from pathlib import Path
from typing import Dict, List, Optional, Tuple

from PIL import Image

# Simpiens 8 GroundKind base RGBs (mirroring Simpiens.Presentation.Art.GroundSprites.LookOf)
GROUND_RGBS: Dict[str, Tuple[int, int, int]] = {
    "Bedrock": (20, 21, 28),
    "Worked": (112, 106, 94),
    "Garden": (92, 70, 50),
    "Rubble": (108, 94, 78),
    "Damp": (66, 78, 76),
    "Overgrown": (72, 90, 56),
    "Crystal": (58, 56, 72),
    "Dirt": (118, 98, 74),
    "Ancient": (98, 96, 96),
    "Planks": (132, 96, 62),
}


def find_repo_root(start: Optional[Path] = None) -> Path:
    cur = (start or Path(__file__).resolve()).resolve()
    if cur.is_file():
        cur = cur.parent
    for parent in [cur, *cur.parents]:
        if (parent / "art-src" / "palettes" / "hearthlight.gpl").exists():
            return parent
    raise FileNotFoundError("Could not locate Simpiens repo root containing art-src/palettes/hearthlight.gpl")


def load_env_studio(repo_root: Path) -> Dict[str, str]:
    env_file = repo_root / ".env.studio"
    values: Dict[str, str] = {}
    if not env_file.exists():
        return values
    for raw in env_file.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if not line or line.startswith("#") or "=" not in line:
            continue
        k, v = line.split("=", 1)
        values[k.strip()] = v.strip().strip('"').strip("'")
    return values


def get_secret(name: str, repo_root: Optional[Path] = None) -> Optional[str]:
    if os.environ.get(name):
        return os.environ[name]
    root = repo_root or find_repo_root()
    return load_env_studio(root).get(name)


def find_aseprite(repo_root: Optional[Path] = None) -> Optional[Path]:
    env_val = get_secret("ASEPRITE_BIN", repo_root)
    candidates = []
    if env_val:
        candidates.append(Path(env_val).expanduser())
    home = Path.home()
    candidates.extend([
        home / ".local/share/Steam/steamapps/common/Aseprite/aseprite",
        home / ".steam/steam/steamapps/common/Aseprite/aseprite",
        home / ".steam/debian-installation/steamapps/common/Aseprite/aseprite",
        home / ".var/app/com.valvesoftware.Steam/.local/share/Steam/steamapps/common/Aseprite/aseprite",
    ])
    which = shutil.which("aseprite")
    if which:
        candidates.append(Path(which))
    for path in candidates:
        if path.is_file() and os.access(path, os.X_OK):
            return path
    return None


def find_blender(repo_root: Optional[Path] = None) -> Optional[Path]:
    env_val = get_secret("BLENDER_BIN", repo_root)
    if env_val:
        p = Path(env_val).expanduser()
        if p.is_file() and os.access(p, os.X_OK):
            return p
    which = shutil.which("blender")
    return Path(which) if which else None


def load_gpl_palette(gpl_path: Path) -> List[Tuple[int, int, int, str]]:
    colors: List[Tuple[int, int, int, str]] = []
    for raw in gpl_path.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if not line or line.startswith("#") or line.startswith(("GIMP", "Name:", "Columns:")):
            continue
        parts = line.split(None, 3)
        if len(parts) >= 3 and all(p.isdigit() for p in parts[:3]):
            r, g, b = int(parts[0]), int(parts[1]), int(parts[2])
            name = parts[3].strip() if len(parts) > 3 else f"rgb_{r}_{g}_{b}"
            colors.append((r, g, b, name))
    if not colors:
        raise ValueError(f"No colors parsed from GPL palette: {gpl_path}")
    return colors


def write_palette_swatch_png(gpl_path: Path, out_png: Path) -> Path:
    """Writes a 1px-tall palette strip PNG suitable for Retro Diffusion input_palette conditioning."""
    colors = load_gpl_palette(gpl_path)
    img = Image.new("RGB", (len(colors), 1))
    img.putdata([(r, g, b) for r, g, b, _ in colors])
    out_png.parent.mkdir(parents=True, exist_ok=True)
    img.save(out_png)
    return out_png


def _probe_version(cmd: List[str]) -> Optional[str]:
    try:
        proc = subprocess.run(cmd, capture_output=True, text=True, timeout=15, check=False)
        out = (proc.stdout or proc.stderr).strip().splitlines()
        return out[0] if out else f"exit={proc.returncode}"
    except Exception as ex:
        return f"error: {ex}"


def doctor() -> int:
    root = find_repo_root()
    pal_path = root / "art-src" / "palettes" / "hearthlight.gpl"
    pal = load_gpl_palette(pal_path)
    ase = find_aseprite(root)
    bl = find_blender(root)
    rd_key = get_secret("RETRO_DIFFUSION_API_KEY", root)
    report = {
        "repo_root": str(root),
        "palette": {"path": str(pal_path), "colors": len(pal)},
        "aseprite": {
            "path": str(ase) if ase else None,
            "version": _probe_version([str(ase), "-b", "--version"]) if ase else None,
        },
        "blender": {
            "path": str(bl) if bl else None,
            "version": _probe_version([str(bl), "--version"]) if bl else None,
        },
        "retro_diffusion_api_key_set": bool(rd_key),
    }
    print(json.dumps(report, indent=2))
    return 0 if (ase and bl and len(pal) > 0) else 1


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "doctor":
        sys.exit(doctor())
    print("Usage: studio_config.py doctor")
    sys.exit(0)
