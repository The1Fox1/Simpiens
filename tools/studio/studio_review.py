#!/usr/bin/env python3
"""Generates a 1x / 2x / 4x visual review strip for .aseprite assets over Simpiens floor tones."""

from __future__ import annotations

import argparse
import subprocess
import sys
import tempfile
from pathlib import Path
from typing import List, Tuple

from PIL import Image, ImageDraw

from studio_config import GROUND_RGBS, find_aseprite, find_repo_root


REVIEW_BACKGROUNDS: List[Tuple[str, Tuple[int, int, int]]] = [
    ("Bedrock", GROUND_RGBS["Bedrock"]),
    ("Worked", GROUND_RGBS["Worked"]),
    ("Planks", GROUND_RGBS["Planks"]),
    ("Overgrown", GROUND_RGBS["Overgrown"]),
    ("Crystal", GROUND_RGBS["Crystal"]),
]


def build_review_sheet(ase_path: Path, out_png: Path, max_frames: int = 10) -> Path:
    root = find_repo_root()
    ase_bin = find_aseprite(root)
    if not ase_bin:
        raise RuntimeError("Aseprite binary not found.")

    with tempfile.TemporaryDirectory(prefix="simpiens_review_") as tmp:
        tmp_dir = Path(tmp)
        pattern = tmp_dir / "frame_{frame00}.png"
        proc = subprocess.run(
            [str(ase_bin), "-b", str(ase_path), "--save-as", str(pattern)],
            capture_output=True,
            text=True,
            check=False,
        )
        if proc.returncode != 0:
            raise RuntimeError(f"Aseprite export failed: {proc.stderr or proc.stdout}")
        frames = [Image.open(p).convert("RGBA") for p in sorted(tmp_dir.glob("frame_*.png"))[:max_frames]]

    if not frames:
        raise RuntimeError(f"No frames exported from {ase_path}")

    fw, fh = frames[0].size
    pad = 10
    header_h = 24
    # Row 1: all frames at 2x on Bedrock; Row 2: frame 0 at 1x/2x/4x across 5 floor backgrounds
    row1_w = pad + len(frames) * (fw * 2 + pad)
    row2_w = pad + len(REVIEW_BACKGROUNDS) * (fw * 3 + pad)
    sheet_w = max(row1_w, row2_w, 420)
    sheet_h = header_h + fh * 2 + pad * 3 + fh * 4 + pad * 2

    canvas = Image.new("RGBA", (sheet_w, sheet_h), (24, 25, 32, 255))
    draw = ImageDraw.Draw(canvas)
    draw.text((pad, 6), f"{ase_path.name} ({fw}x{fh}, {len(frames)} frames)", fill=(248, 184, 62, 255))

    y = header_h + pad
    for idx, fr in enumerate(frames):
        x = pad + idx * (fw * 2 + pad)
        scaled = fr.resize((fw * 2, fh * 2), Image.Resampling.NEAREST)
        draw.rectangle([x - 1, y - 1, x + fw * 2, y + fh * 2], fill=(38, 40, 48, 255))
        canvas.alpha_composite(scaled, (x, y))

    y2 = y + fh * 2 + pad * 2
    first = frames[0]
    for b_idx, (name, rgb) in enumerate(REVIEW_BACKGROUNDS):
        cell_w = fw * 3
        cell_h = fh * 4
        x = pad + b_idx * (cell_w + pad)
        draw.rectangle([x, y2, x + cell_w, y2 + cell_h], fill=(rgb[0], rgb[1], rgb[2], 255))
        s1 = first
        s2 = first.resize((fw * 2, fh * 2), Image.Resampling.NEAREST)
        canvas.alpha_composite(s1, (x + 4, y2 + cell_h - fh - 6))
        canvas.alpha_composite(s2, (x + fw + 8, y2 + cell_h - fh * 2 - 6))
        draw.text((x + 4, y2 + 4), name, fill=(236, 226, 204, 255))

    out_png.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(out_png)
    return out_png


def main() -> int:
    parser = argparse.ArgumentParser(description="Create a 1x/2x/4x visual review sheet for an .aseprite asset.")
    parser.add_argument("ase_file", type=Path)
    parser.add_argument("-o", "--out", type=Path, required=True)
    args = parser.parse_args()
    out = build_review_sheet(args.ase_file.resolve(), args.out.resolve())
    print(f"REVIEW_OK: {out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
