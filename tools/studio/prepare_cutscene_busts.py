#!/usr/bin/env python3
"""Normalize selected Retro Diffusion 64x80 cutscene bust candidates and pack them into Hearthlight .aseprite files."""

from __future__ import annotations

import collections
import sys
from pathlib import Path
from typing import Dict, List, Tuple

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
from studio_config import find_repo_root
from studio_generate import pack_aseprite

W, H = 64, 80
SELECTIONS: List[Tuple[str, str, bool]] = [
    ("bust_tara", "candidate_00.png", False),
    ("bust_bob", "candidate_00.png", False),
    ("bust_guild", "candidate_00.png", False),
]


def strip_small_islands(img: Image.Image, min_pixels: int = 16) -> Image.Image:
    rgba = img.convert("RGBA")
    px = rgba.load()
    w, h = rgba.size
    visited = [[False] * w for _ in range(h)]
    removed = 0
    for y in range(h):
        for x in range(w):
            if visited[y][x] or px[x, y][3] < 128:
                continue
            comp: List[Tuple[int, int]] = []
            q = collections.deque([(x, y)])
            visited[y][x] = True
            while q:
                cx, cy = q.popleft()
                comp.append((cx, cy))
                for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                    nx, ny = cx + dx, cy + dy
                    if 0 <= nx < w and 0 <= ny < h and not visited[ny][nx] and px[nx, ny][3] >= 128:
                        visited[ny][nx] = True
                        q.append((nx, ny))
            if len(comp) < min_pixels:
                for cx, cy in comp:
                    px[cx, cy] = (0, 0, 0, 0)
                removed += len(comp)
    if removed:
        print(f"  stripped {removed} stray island pixel(s)")
    return rgba


def ground_flush_bottom(img: Image.Image) -> Image.Image:
    """Shift opaque bust vertically so its lowest row sits flush at y == H-1 (docked on dialogue box)."""
    rgba = img.convert("RGBA")
    assert rgba.size == (W, H), f"Expected {W}x{H}, got {rgba.size}"
    px = rgba.load()
    min_y, max_y = H, -1
    for y in range(H):
        for x in range(W):
            if px[x, y][3] >= 128:
                if y < min_y:
                    min_y = y
                if y > max_y:
                    max_y = y
    if max_y < 0:
        raise RuntimeError("Empty bust image")
    shift_y = (H - 1) - max_y
    if shift_y != 0:
        shifted = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        shifted.paste(rgba, (0, shift_y))
        rgba = shifted
    print(f"  bbox y=[{min_y}..{max_y}] -> shift_y={shift_y} (top={min_y + shift_y}, bottom={max_y + shift_y})")
    return rgba


def main() -> int:
    root = find_repo_root()
    scratch_root = root / "art-src" / "scratch" / "cutscene_busts"
    scratch_root.mkdir(parents=True, exist_ok=True)
    for asset_id, cand_name, flip_x in SELECTIONS:
        src = root / "art-src" / "scratch" / "candidates" / asset_id / cand_name
        img = Image.open(src).convert("RGBA")
        print(f"Preparing {asset_id} from {cand_name} (size={img.size}, flip_x={flip_x})")
        if flip_x:
            img = img.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        img = strip_small_islands(img)
        img = ground_flush_bottom(img)

        out_png = scratch_root / asset_id / "f00.png"
        out_png.parent.mkdir(parents=True, exist_ok=True)
        img.save(out_png)

        out_ase = root / "art-src" / "portraits" / f"{asset_id}.aseprite"
        pack_aseprite(
            root,
            out_ase,
            width=W,
            height=H,
            pivot=[W // 2, H],
            durations_ms=[1000],
            tags=[{"name": "idle", "from": 0, "to": 0, "direction": "forward"}],
            layers=[
                {
                    "name": "body",
                    "frames": [str(out_png)],
                    "quantize": True,
                    "alpha_threshold": 128,
                    "strip_orphans": True,
                    "outline": False,
                    "visible": True,
                }
            ],
        )
        print(f"  packed -> {out_ase}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
