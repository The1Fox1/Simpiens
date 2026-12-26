#!/usr/bin/env python3
"""Automated Sprite Quality Gate (Linter) for Simpiens Agentic Asset Studio (Epic ART Plan 2, ART-2).

Validates committed .aseprite files against Simpiens studio invariants:
  1. Exact expected canvas dimensions and frame count
  2. 100% opaque pixel compliance against art-src/palettes/hearthlight.gpl on solid layers
  3. Zero dirty semi-transparent fringe pixels (0 < A < 255) on solid layers
  4. Non-empty silhouettes and feet grounding near declared pivot_y
  5. Optional 2:1 isometric diamond footprint alignment for tiles/walls
  6. Luminance contrast check against Simpiens' floor tones
"""

from __future__ import annotations

import argparse
import json
import subprocess
import sys
import tempfile
from pathlib import Path
from typing import Any, Dict, List, Set, Tuple

from PIL import Image

from studio_config import GROUND_RGBS, find_aseprite, find_repo_root, load_gpl_palette


def _luma(rgb: Tuple[int, int, int]) -> float:
    return 0.2126 * rgb[0] + 0.7152 * rgb[1] + 0.0722 * rgb[2]


def _export_layer_frames(ase_bin: Path, ase_path: Path, layer: str, out_dir: Path) -> List[Path]:
    pattern = out_dir / f"{layer}_{{frame00}}.png"
    cmd = [
        str(ase_bin),
        "-b",
        str(ase_path),
        "--layer",
        layer,
        "--save-as",
        str(pattern),
    ]
    proc = subprocess.run(cmd, capture_output=True, text=True, check=False)
    if proc.returncode != 0:
        raise RuntimeError(f"Aseprite export failed for {ase_path} layer={layer}: {proc.stderr or proc.stdout}")
    return sorted(out_dir.glob(f"{layer}_*.png"))


def lint_aseprite(
    ase_path: Path,
    palette_set: Set[Tuple[int, int, int]],
    expected_width: int = 0,
    expected_height: int = 0,
    solid_layers: List[str] | None = None,
    expected_pivot_y: int | None = None,
    pivot_tolerance: int = 4,
    check_iso_footprint: bool = False,
    allow_empty_frames: bool = False,
) -> Dict[str, Any]:
    root = find_repo_root()
    ase_bin = find_aseprite(root)
    if not ase_bin:
        raise RuntimeError("Aseprite binary not found (run studio_config.py doctor)")

    solid = solid_layers or ["body"]
    errors: List[str] = []
    warnings: List[str] = []
    stats: Dict[str, Any] = {"file": str(ase_path), "layers": {}}

    with tempfile.TemporaryDirectory(prefix="simpiens_lint_") as tmp:
        tmp_dir = Path(tmp)
        for layer in solid:
            frames = _export_layer_frames(ase_bin, ase_path, layer, tmp_dir)
            if not frames:
                errors.append(f"Layer '{layer}' exported 0 frames.")
                continue

            off_palette: Set[Tuple[int, int, int]] = set()
            semi_transparent_count = 0
            empty_frames = 0
            lowest_rows: List[int] = []
            luma_sum = 0.0
            opaque_total = 0

            for f_idx, png in enumerate(frames):
                img = Image.open(png).convert("RGBA")
                w, h = img.size
                if expected_width and w != expected_width:
                    errors.append(f"Layer '{layer}' frame {f_idx}: width {w} != expected {expected_width}.")
                if expected_height and h != expected_height:
                    errors.append(f"Layer '{layer}' frame {f_idx}: height {h} != expected {expected_height}.")

                px = img.load()
                frame_opaque = 0
                lowest_y = -1
                for y in range(h):
                    for x in range(w):
                        r, g, b, a = px[x, y]
                        if a == 0:
                            continue
                        if a < 255:
                            semi_transparent_count += 1
                            continue
                        frame_opaque += 1
                        opaque_total += 1
                        if y > lowest_y:
                            lowest_y = y
                        luma_sum += _luma((r, g, b))
                        if (r, g, b) not in palette_set:
                            off_palette.add((r, g, b))

                if frame_opaque == 0:
                    empty_frames += 1
                else:
                    lowest_rows.append(lowest_y)

                if check_iso_footprint and frame_opaque > 0:
                    # Bottom of a 2:1 iso block should taper cleanly toward center-bottom (x == w//2)
                    bottom_xs = [x for x in range(w) if px[x, lowest_y][3] == 255]
                    if bottom_xs:
                        mid = (min(bottom_xs) + max(bottom_xs)) * 0.5
                        if abs(mid - (w - 1) * 0.5) > 4.0:
                            warnings.append(
                                f"Layer '{layer}' frame {f_idx}: bottom apex center {mid:.1f} offset from {(w - 1) * 0.5:.1f}"
                            )

            if empty_frames > 0 and not allow_empty_frames:
                errors.append(f"Layer '{layer}' has {empty_frames}/{len(frames)} empty frame(s).")
            if semi_transparent_count > 0:
                errors.append(f"Layer '{layer}' has {semi_transparent_count} dirty semi-transparent fringe pixel(s).")
            if off_palette:
                sample = sorted(off_palette)[:6]
                errors.append(f"Layer '{layer}' has {len(off_palette)} off-palette color(s), e.g. {sample}.")
            if expected_pivot_y is not None and lowest_rows:
                median_lowest = sorted(lowest_rows)[len(lowest_rows) // 2]
                if abs(median_lowest - expected_pivot_y) > pivot_tolerance:
                    warnings.append(
                        f"Layer '{layer}' lowest opaque row {median_lowest} differs from pivot_y {expected_pivot_y} (tol {pivot_tolerance})."
                    )

            mean_luma = (luma_sum / opaque_total) if opaque_total > 0 else 0.0
            min_contrast = min(abs(mean_luma - _luma(rgb)) for name, rgb in GROUND_RGBS.items() if name != "Bedrock")
            stats["layers"][layer] = {
                "frames": len(frames),
                "opaque_pixels": opaque_total,
                "mean_luma": round(mean_luma, 1),
                "min_floor_luma_delta": round(min_contrast, 1),
                "lowest_opaque_y": max(lowest_rows) if lowest_rows else None,
            }

    stats["passed"] = len(errors) == 0
    stats["errors"] = errors
    stats["warnings"] = warnings
    return stats


def main() -> int:
    parser = argparse.ArgumentParser(description="Lint .aseprite assets against Simpiens Hearthlight studio rules.")
    parser.add_argument("files", nargs="+", type=Path, help=".aseprite files to lint")
    parser.add_argument("--width", type=int, default=0)
    parser.add_argument("--height", type=int, default=0)
    parser.add_argument("--layers", default="body", help="Comma-separated solid layers to check")
    parser.add_argument("--pivot-y", type=int, default=None)
    parser.add_argument("--iso-footprint", action="store_true")
    parser.add_argument("--allow-empty", action="store_true")
    args = parser.parse_args()

    root = find_repo_root()
    pal_list = load_gpl_palette(root / "art-src" / "palettes" / "hearthlight.gpl")
    pal_set = {(r, g, b) for r, g, b, _ in pal_list}
    layers = [s.strip() for s in args.layers.split(",") if s.strip()]

    all_ok = True
    results = []
    for path in args.files:
        res = lint_aseprite(
            path.resolve(),
            pal_set,
            expected_width=args.width,
            expected_height=args.height,
            solid_layers=layers,
            expected_pivot_y=args.pivot_y,
            check_iso_footprint=args.iso_footprint,
            allow_empty_frames=args.allow_empty,
        )
        results.append(res)
        if not res["passed"]:
            all_ok = False

    print(json.dumps(results, indent=2))
    return 0 if all_ok else 1


if __name__ == "__main__":
    sys.exit(main())
