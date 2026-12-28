#!/usr/bin/env python3
"""Headless Blender 5.2 LTS Isometric Architectural Wall & Pillar Renderer (Epic ART Plan 4, ART-4B Wave 3D).

Renders seamless 64x32-base masonry & timber wall runs plus corner/doorway piers matching pilot_stone_wall geometry:
  - wall_stone             (64x68, pivot=[32,52], full rise=36px)
  - wall_stone_low         (64x42, pivot=[32,26], cutaway rise=10px)
  - wall_stone_pillar      (64x68, pivot=[32,52], chamfered stone corner/doorway pier)
  - wall_stone_pillar_low  (64x42, pivot=[32,26], cutaway stone pier stub)
  - wall_timber            (64x68, pivot=[32,52], dark-oak plank-and-beam building wall)
  - wall_timber_low        (64x42, pivot=[32,26], cutaway timber stub)
  - wall_timber_pillar     (64x68, pivot=[32,52], mortised oak corner/doorway post w/ iron straps)
  - wall_timber_pillar_low (64x42, pivot=[32,26], cutaway oak post stub)
"""

from __future__ import annotations

import argparse
import math
import sys
from pathlib import Path

import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
from iso_studio_common import (
    PX_WORLD,
    add_box,
    make_toon,
    setup_iso_scene,
)


def parse_args() -> argparse.Namespace:
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--out-dir", type=Path, required=True)
    return parser.parse_args(argv)

Z_PER_PX = PX_WORLD / math.sin(math.radians(60.0))


def _save_single(out_dir: Path, asset_id: str, tag: str = "idle0") -> None:
    pdir = out_dir / asset_id / "body"
    pdir.mkdir(parents=True, exist_ok=True)
    bpy.context.scene.render.filepath = str(pdir / f"f00_{tag}.png")
    bpy.ops.render.render(write_still=True)


def _stone_mats(is_cut: bool):
    mat_stone = make_toon(
        "ArchStone",
        [
            (0.00, (52, 54, 62)),
            (0.24, (70, 72, 80)),
            (0.50, (90, 89, 88)),
            (0.74, (116, 112, 104)),
            (0.90, (144, 136, 122)),
        ],
    )
    mat_warm = make_toon(
        "ArchStoneWarm",
        [
            (0.00, (52, 54, 62)),
            (0.24, (70, 72, 80)),
            (0.50, (116, 112, 104)),
            (0.82, (144, 136, 122)),
        ],
    )
    mat_cap = make_toon(
        "ArchStoneCap",
        [(0.0, (52, 54, 62)), (0.5, (70, 72, 80))]
        if is_cut
        else [(0.0, (90, 89, 88)), (0.5, (144, 136, 122)), (0.85, (172, 162, 144))],
    )
    mat_mortar = make_toon("ArchMortar", [(0.0, (30, 25, 22)), (0.6, (52, 54, 62))])
    mat_moss = make_toon("ArchMoss", [(0.0, (42, 62, 38)), (0.45, (64, 90, 50)), (0.8, (92, 122, 64))])
    mat_iron = make_toon("ArchIron", [(0.0, (44, 48, 56)), (0.45, (78, 86, 98)), (0.85, (124, 134, 148))])
    return mat_stone, mat_warm, mat_cap, mat_mortar, mat_moss, mat_iron


def _timber_mats(is_cut: bool):
    mat_plank = make_toon(
        "TimberPlank",
        [
            (0.00, (54, 36, 22)),
            (0.32, (84, 56, 34)),
            (0.62, (116, 78, 44)),
            (0.86, (146, 102, 58)),
        ],
    )
    mat_plank_alt = make_toon(
        "TimberPlankAlt",
        [
            (0.00, (48, 32, 20)),
            (0.35, (74, 48, 30)),
            (0.66, (104, 68, 38)),
            (0.88, (134, 92, 52)),
        ],
    )
    mat_beam = make_toon(
        "TimberBeam",
        [(0.0, (38, 28, 22)), (0.55, (58, 42, 30))]
        if is_cut
        else [(0.0, (44, 30, 20)), (0.45, (72, 48, 30)), (0.82, (106, 72, 42))],
    )
    mat_core = make_toon("TimberCore", [(0.0, (30, 25, 22)), (0.6, (44, 30, 20))])
    mat_iron = make_toon("TimberIron", [(0.0, (40, 44, 52)), (0.45, (74, 82, 94)), (0.88, (118, 128, 142))])
    return mat_plank, mat_plank_alt, mat_beam, mat_core, mat_iron


def render_stone_wall(out_dir: Path, is_cut: bool) -> None:
    asset_id = "wall_stone_low" if is_cut else "wall_stone"
    w, h, py, rise_px = (64, 42, 26, 10) if is_cut else (64, 68, 52, 36)
    setup_iso_scene(w, h, pivot_y=py)
    mat_stone, mat_warm, mat_cap, mat_mortar, mat_moss, _ = _stone_mats(is_cut)

    total_h = rise_px * Z_PER_PX
    add_box("MortarCore", (0.95, 0.95, total_h * 0.96), (0.0, 0.0, total_h * 0.48), mat_mortar)

    courses = 1 if is_cut else 4
    course_h = (total_h * 0.87) / courses
    for c in range(courses):
        cz = course_h * (c + 0.5)
        if c % 2 == 0:
            spans = [(-0.255, 0.48), (0.255, 0.48)]
        else:
            spans = [(-0.375, 0.24), (0.0, 0.48), (0.375, 0.24)]
        for ix, (bx, bw) in enumerate(spans):
            for iy, (by, bh) in enumerate(spans):
                use_mat = mat_warm if ((c + ix + iy) % 3 == 0) else mat_stone
                add_box(f"Stone_{c}_{ix}_{iy}", (bw, bh, course_h * 0.93), (bx, by, cz), use_mat, bevel=0.008)

    cap_h = total_h * (0.22 if is_cut else 0.14)
    add_box("CopingCap", (1.0, 1.0, cap_h), (0.0, 0.0, total_h - cap_h * 0.5), mat_cap, bevel=0.012)
    if not is_cut:
        add_box("MossA", (0.18, 0.05, 0.06), (-0.22, -0.49, total_h * 0.78), mat_moss, bevel=0.01)
        add_box("MossB", (0.12, 0.05, 0.05), (0.24, -0.49, total_h * 0.25), mat_moss, bevel=0.008)
    _save_single(out_dir, asset_id)


def render_stone_pillar(out_dir: Path, is_cut: bool) -> None:
    asset_id = "wall_stone_pillar_low" if is_cut else "wall_stone_pillar"
    w, h, py, rise_px = (64, 42, 26, 10) if is_cut else (64, 68, 52, 36)
    setup_iso_scene(w, h, pivot_y=py)
    mat_stone, mat_warm, mat_cap, mat_mortar, mat_moss, mat_iron = _stone_mats(is_cut)

    total_h = rise_px * Z_PER_PX
    # Base flush footprint ensures tight corner joins with adjacent walls
    add_box("BasePlinth", (1.0, 1.0, total_h * (0.38 if is_cut else 0.18)), (0.0, 0.0, total_h * (0.19 if is_cut else 0.09)), mat_warm, bevel=0.012)
    add_box("ShaftCore", (0.86, 0.86, total_h * 0.88), (0.0, 0.0, total_h * 0.48), mat_mortar)
    add_box("PierBody", (0.94, 0.94, total_h * (0.48 if is_cut else 0.68)), (0.0, 0.0, total_h * (0.56 if is_cut else 0.50)), mat_stone, bevel=0.025)

    # Raised vertical corner quoins on all four edges
    quoin_h = total_h * (0.42 if is_cut else 0.64)
    quoin_z = total_h * (0.55 if is_cut else 0.50)
    for sx in (-0.42, 0.42):
        for sy in (-0.42, 0.42):
            add_box(f"Quoin_{sx}_{sy}", (0.19, 0.19, quoin_h), (sx, sy, quoin_z), mat_warm, bevel=0.01)

    if not is_cut:
        # Iron sconce collar band mid-shaft
        add_box("IronCollar", (0.98, 0.98, total_h * 0.06), (0.0, 0.0, total_h * 0.58), mat_iron, bevel=0.006)
        add_box("MossCorner", (0.18, 0.08, 0.06), (-0.34, -0.47, total_h * 0.22), mat_moss, bevel=0.008)

    cap_h = total_h * (0.28 if is_cut else 0.16)
    add_box("CapSlab", (1.0, 1.0, cap_h * 0.68), (0.0, 0.0, total_h - cap_h * 0.62), mat_cap, bevel=0.014)
    add_box("CapCrown", (0.86, 0.86, cap_h * 0.42), (0.0, 0.0, total_h - cap_h * 0.18), mat_cap, taper_top=(0.9, 0.9), bevel=0.012)
    _save_single(out_dir, asset_id)


def render_timber_wall(out_dir: Path, is_cut: bool) -> None:
    asset_id = "wall_timber_low" if is_cut else "wall_timber"
    w, h, py, rise_px = (64, 42, 26, 10) if is_cut else (64, 68, 52, 36)
    setup_iso_scene(w, h, pivot_y=py)
    mat_plank, mat_alt, mat_beam, mat_core, mat_iron = _timber_mats(is_cut)

    total_h = rise_px * Z_PER_PX
    add_box("Core", (0.96, 0.96, total_h * 0.96), (0.0, 0.0, total_h * 0.48), mat_core)

    # Bottom stone/oak sill & top plate beam
    sill_h = total_h * (0.26 if is_cut else 0.14)
    top_h = total_h * (0.24 if is_cut else 0.13)
    add_box("BottomSill", (1.0, 1.0, sill_h), (0.0, 0.0, sill_h * 0.5), mat_beam, bevel=0.01)

    # Vertical heavy oak planks on all 4 sides
    plank_h = total_h - sill_h - top_h
    plank_z = sill_h + plank_h * 0.5
    n_planks = 5
    step = 1.0 / n_planks
    for i in range(n_planks):
        pos = -0.5 + step * (i + 0.5)
        m = mat_plank if i % 2 == 0 else mat_alt
        add_box(f"PlankFX_{i}", (step * 0.94, 0.98, plank_h * 1.02), (pos, 0.0, plank_z), m, bevel=0.006)
        add_box(f"PlankFY_{i}", (0.98, step * 0.94, plank_h * 1.02), (0.0, pos, plank_z), m, bevel=0.006)

    if not is_cut:
        # Mid horizontal rail + iron nailheads
        add_box("MidRail", (1.0, 1.0, total_h * 0.08), (0.0, 0.0, total_h * 0.48), mat_beam, bevel=0.008)
        for p in (-0.30, 0.0, 0.30):
            add_box(f"NailX_{p}", (0.05, 1.01, 0.05), (p, 0.0, total_h * 0.48), mat_iron)
            add_box(f"NailY_{p}", (1.01, 0.05, 0.05), (0.0, p, total_h * 0.48), mat_iron)

    add_box("TopPlate", (1.0, 1.0, top_h), (0.0, 0.0, total_h - top_h * 0.5), mat_beam, bevel=0.012)
    _save_single(out_dir, asset_id)


def render_timber_pillar(out_dir: Path, is_cut: bool) -> None:
    asset_id = "wall_timber_pillar_low" if is_cut else "wall_timber_pillar"
    w, h, py, rise_px = (64, 42, 26, 10) if is_cut else (64, 68, 52, 36)
    setup_iso_scene(w, h, pivot_y=py)
    mat_plank, mat_alt, mat_beam, mat_core, mat_iron = _timber_mats(is_cut)

    total_h = rise_px * Z_PER_PX
    add_box("PostBase", (1.0, 1.0, total_h * (0.35 if is_cut else 0.16)), (0.0, 0.0, total_h * (0.175 if is_cut else 0.08)), mat_core, bevel=0.012)
    add_box("PostCore", (0.94, 0.94, total_h * (0.50 if is_cut else 0.72)), (0.0, 0.0, total_h * (0.55 if is_cut else 0.49)), mat_plank, bevel=0.02)
    for sx in (-0.42, 0.42):
        for sy in (-0.42, 0.42):
            add_box(f"CornerTimber_{sx}_{sy}", (0.20, 0.20, total_h * (0.48 if is_cut else 0.72)), (sx, sy, total_h * (0.55 if is_cut else 0.49)), mat_alt, bevel=0.01)

    if not is_cut:
        for rz in (0.28, 0.68):
            add_box(f"IronStrap_{rz}", (1.0, 1.0, total_h * 0.07), (0.0, 0.0, total_h * rz), mat_iron, bevel=0.006)
    else:
        add_box("IronCapStrap", (0.98, 0.98, total_h * 0.12), (0.0, 0.0, total_h * 0.56), mat_iron, bevel=0.006)

    cap_h = total_h * (0.28 if is_cut else 0.16)
    add_box("CorbelCap", (1.0, 1.0, cap_h), (0.0, 0.0, total_h - cap_h * 0.5), mat_beam, bevel=0.014)
    _save_single(out_dir, asset_id)


def main() -> int:
    args = parse_args()
    out_dir: Path = args.out_dir
    out_dir.mkdir(parents=True, exist_ok=True)
    render_stone_wall(out_dir, is_cut=False)
    render_stone_wall(out_dir, is_cut=True)
    render_stone_pillar(out_dir, is_cut=False)
    render_stone_pillar(out_dir, is_cut=True)
    render_timber_wall(out_dir, is_cut=False)
    render_timber_wall(out_dir, is_cut=True)
    render_timber_pillar(out_dir, is_cut=False)
    render_timber_pillar(out_dir, is_cut=True)
    print(f"BLENDER_WAVE3_ARCH_OK: rendered 8 wall & pillar tiles -> {out_dir}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
