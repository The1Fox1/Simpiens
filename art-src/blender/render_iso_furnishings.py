#!/usr/bin/env python3
"""Headless Blender 5.2 LTS Renderer — ART-4B Wave 2B: Furnishings, Decor, Sign & Cairn.

Renders 11 Tactics Ogre-scale 2:1 isometric studio hero assets (shadow + body + optional emissive):
  1. decor_sign         (32x40, pivot=[16, 35], 1f idle)
  2. furniture_table    (44x36, pivot=[22, 26], 1f idle)
  3. furniture_stool    (24x24, pivot=[12, 18], 1f idle)
  4. furniture_chair    (28x32, pivot=[14, 24], 1f idle)
  5. furniture_bench    (64x36, pivot=[32, 26], 1f idle)
  6. decor_lantern      (28x36, pivot=[14, 31], 2f idle, emissive)
  7. decor_torch        (24x38, pivot=[12, 33], 2f idle, emissive)
  8. decor_banner       (32x44, pivot=[16, 38], 1f idle)
  9. decor_plant        (30x34, pivot=[15, 29], 1f idle)
 10. decor_trophy       (32x36, pivot=[16, 31], 1f idle)
 11. prop_cairn         (36x32, pivot=[18, 26], 1f idle)
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from iso_studio_common import (  # noqa: E402
    PassBucket,
    add_box,
    add_cylinder,
    add_ellipsoid,
    make_flat_emissive,
    make_holdout,
    make_shadow,
    make_shadow_ellipse,
    make_toon,
    mat_brass,
    mat_crimson,
    mat_foliage,
    mat_iron,
    mat_oak,
    mat_oak_dark,
    mat_stone_cool,
    mat_stone_dark,
    mat_stone_warm,
    setup_iso_scene,
)


def parse_args() -> argparse.Namespace:
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--out-dir", type=Path, required=True)
    return parser.parse_args(argv)


def render_sign(out_dir: Path) -> None:
    setup_iso_scene(32, 40, pivot_y=35)
    b = PassBucket(make_holdout())
    b.add_shadow(make_shadow_ellipse(0.18, 0.14, make_shadow(), (0.01, -0.01, 0.005)))
    b.add_body(add_box("Post", (0.08, 0.08, 0.62), (-0.08, 0.02, 0.31), mat_oak_dark(), bevel=0.008))
    b.add_body(add_box("Bracket", (0.30, 0.045, 0.045), (0.05, 0.02, 0.56), mat_iron()))
    b.add_body(add_box("Board", (0.28, 0.05, 0.20), (0.09, 0.02, 0.42), mat_oak(), bevel=0.01))
    b.add_body(add_box("Trim", (0.30, 0.055, 0.04), (0.09, 0.02, 0.50), mat_brass()))
    b.render_frame(out_dir / "decor_sign", 0, "idle0", has_emissive_pass=False)


def render_table(out_dir: Path) -> None:
    setup_iso_scene(44, 36, pivot_y=26)
    b = PassBucket(make_holdout())
    b.add_shadow(make_shadow_ellipse(0.32, 0.24, make_shadow(), (0.02, -0.02, 0.005)))
    mat_w = mat_oak()
    mat_wd = mat_oak_dark()
    b.add_body(add_box("Top", (0.56, 0.44, 0.06), (0.0, 0.0, 0.28), mat_w, bevel=0.012))
    for sx in (-0.21, 0.21):
        for sy in (-0.15, 0.15):
            b.add_body(add_box(f"Leg_{sx}_{sy}", (0.06, 0.06, 0.26), (sx, sy, 0.13), mat_wd))
    b.add_body(add_box("CrossBar", (0.42, 0.05, 0.05), (0.0, 0.0, 0.09), mat_wd))
    b.add_body(add_cylinder("Tankard", 0.042, 0.038, 0.09, (0.12, -0.06, 0.35), mat_stone_cool(), segments=7))
    b.render_frame(out_dir / "furniture_table", 0, "idle0", has_emissive_pass=False)


def render_stool(out_dir: Path) -> None:
    setup_iso_scene(24, 24, pivot_y=18)
    b = PassBucket(make_holdout())
    b.add_shadow(make_shadow_ellipse(0.16, 0.12, make_shadow(), (0.01, -0.01, 0.005)))
    b.add_body(add_cylinder("Seat", 0.125, 0.125, 0.048, (0.0, 0.0, 0.19), mat_oak(), segments=8))
    for lx, ly in [(-0.07, -0.06), (0.07, -0.06), (-0.07, 0.06), (0.07, 0.06)]:
        b.add_body(add_cylinder(f"Leg_{lx}_{ly}", 0.022, 0.025, 0.18, (lx, ly, 0.09), mat_oak_dark(), segments=5))
    b.render_frame(out_dir / "furniture_stool", 0, "idle0", has_emissive_pass=False)


def render_chair(out_dir: Path) -> None:
    setup_iso_scene(28, 32, pivot_y=24)
    b = PassBucket(make_holdout())
    b.add_shadow(make_shadow_ellipse(0.19, 0.15, make_shadow(), (0.01, -0.01, 0.005)))
    mat_w = mat_oak()
    mat_wd = mat_oak_dark()
    b.add_body(add_box("Seat", (0.26, 0.24, 0.05), (0.0, 0.0, 0.19), mat_w, bevel=0.01))
    for sx in (-0.10, 0.10):
        for sy in (-0.09, 0.09):
            b.add_body(add_box(f"Leg_{sx}_{sy}", (0.045, 0.045, 0.18), (sx, sy, 0.09), mat_wd))
    b.add_body(add_box("BackL", (0.045, 0.045, 0.26), (-0.10, 0.09, 0.34), mat_wd))
    b.add_body(add_box("BackR", (0.045, 0.045, 0.26), (0.10, 0.09, 0.34), mat_wd))
    b.add_body(add_box("BackRail", (0.24, 0.04, 0.09), (0.0, 0.09, 0.39), mat_w, bevel=0.008))
    b.render_frame(out_dir / "furniture_chair", 0, "idle0", has_emissive_pass=False)


def render_bench(out_dir: Path) -> None:
    setup_iso_scene(64, 36, pivot_y=26)
    b = PassBucket(make_holdout())
    b.add_shadow(make_shadow_ellipse(0.46, 0.22, make_shadow(), (0.02, -0.02, 0.005)))
    b.add_body(add_box("Plank", (0.96, 0.26, 0.055), (0.0, 0.0, 0.20), mat_oak(), bevel=0.012))
    for sx in (-0.36, 0.36):
        b.add_body(add_box(f"Trestle_{sx}", (0.075, 0.24, 0.18), (sx, 0.0, 0.09), mat_oak_dark(), bevel=0.008))
    b.add_body(add_box("Stretcher", (0.72, 0.05, 0.05), (0.0, 0.0, 0.08), mat_oak_dark()))
    b.render_frame(out_dir / "furniture_bench", 0, "idle0", has_emissive_pass=False)


def render_lantern(out_dir: Path) -> None:
    setup_iso_scene(28, 36, pivot_y=31)
    b = PassBucket(make_holdout())
    mat_ir = mat_iron()
    em_warm = make_flat_emissive("LanWarm", (248, 184, 62))
    em_hot = make_flat_emissive("LanHot", (254, 228, 132))
    b.add_shadow(make_shadow_ellipse(0.16, 0.12, make_shadow(), (0.01, -0.01, 0.005)))
    b.add_body(add_cylinder("Foot", 0.10, 0.06, 0.06, (0.0, 0.0, 0.03), mat_ir, segments=6))
    b.add_body(add_cylinder("Post", 0.032, 0.028, 0.36, (0.0, 0.0, 0.22), mat_ir, segments=6))
    core = b.add_emissive(add_box("Glass", (0.11, 0.11, 0.15), (0.0, 0.0, 0.45), em_warm, bevel=0.008))
    spark = b.add_emissive(add_box("Core", (0.06, 0.06, 0.08), (0.0, 0.0, 0.45), em_hot))
    b.add_body(add_cylinder("Cap", 0.10, 0.025, 0.07, (0.0, 0.0, 0.55), mat_ir, segments=6))
    target = out_dir / "decor_lantern"
    for f, sc in enumerate([1.0, 1.12]):
        spark.scale = (sc, sc, sc)
        core.scale = (1.0, 1.0, 1.0)
        b.render_frame(target, f, f"idle{f}")


def render_torch(out_dir: Path) -> None:
    setup_iso_scene(24, 38, pivot_y=33)
    b = PassBucket(make_holdout())
    mat_ir = mat_iron()
    em_mid = make_flat_emissive("TorchMid", (232, 128, 38))
    em_hot = make_flat_emissive("TorchHot", (254, 214, 96))
    b.add_shadow(make_shadow_ellipse(0.14, 0.11, make_shadow(), (0.01, -0.01, 0.005)))
    b.add_body(add_cylinder("Foot", 0.09, 0.05, 0.05, (0.0, 0.0, 0.025), mat_ir, segments=6))
    b.add_body(add_cylinder("Shaft", 0.028, 0.032, 0.40, (0.0, 0.0, 0.24), mat_ir, segments=6))
    b.add_body(add_cylinder("Bowl", 0.05, 0.095, 0.09, (0.0, 0.0, 0.46), mat_ir, segments=7))
    fa = b.add_emissive(add_box("FlameA", (0.09, 0.09, 0.16), (0.0, 0.0, 0.56), em_mid, taper_top=(0.25, 0.25), bevel=0.008))
    fb = b.add_emissive(add_box("FlameB", (0.055, 0.055, 0.11), (0.01, -0.01, 0.55), em_hot, taper_top=(0.25, 0.25), bevel=0.006))
    target = out_dir / "decor_torch"
    for f, (sz, sx) in enumerate([(1.0, 1.0), (1.24, 0.88)]):
        fa.scale = (sx, sx, sz)
        fb.scale = (1.1, 1.1, 1.0 if f == 0 else 1.2)
        b.render_frame(target, f, f"idle{f}")


def render_banner(out_dir: Path) -> None:
    setup_iso_scene(32, 44, pivot_y=38)
    b = PassBucket(make_holdout())
    mat_ir = mat_iron()
    mat_cr = mat_crimson()
    mat_br = mat_brass()
    b.add_shadow(make_shadow_ellipse(0.18, 0.14, make_shadow(), (0.01, -0.01, 0.005)))
    b.add_body(add_cylinder("Base", 0.11, 0.07, 0.06, (0.0, 0.0, 0.03), mat_ir, segments=6))
    b.add_body(add_cylinder("Pole", 0.028, 0.024, 0.72, (0.0, 0.04, 0.39), mat_ir, segments=6))
    b.add_body(add_box("CrossBar", (0.34, 0.04, 0.04), (0.0, 0.04, 0.68), mat_br))
    b.add_body(add_box("Cloth", (0.28, 0.045, 0.42), (0.0, 0.01, 0.46), mat_cr, taper_top=(1.0, 1.0), bevel=0.008))
    b.add_body(add_box("TailL", (0.12, 0.045, 0.11), (-0.08, 0.01, 0.22), mat_cr, taper_top=(1.0, 1.0)))
    b.add_body(add_box("TailR", (0.12, 0.045, 0.11), (0.08, 0.01, 0.22), mat_cr, taper_top=(1.0, 1.0)))
    b.add_body(add_box("Emblem", (0.11, 0.055, 0.15), (0.0, 0.005, 0.50), mat_br, bevel=0.006))
    b.render_frame(out_dir / "decor_banner", 0, "idle0", has_emissive_pass=False)


def render_plant(out_dir: Path) -> None:
    setup_iso_scene(30, 34, pivot_y=29)
    b = PassBucket(make_holdout())
    mat_pot = make_toon("Terracotta", [(0.0, (108, 56, 36)), (0.42, (158, 84, 52)), (0.82, (196, 114, 72))])
    mat_fol = mat_foliage()
    b.add_shadow(make_shadow_ellipse(0.18, 0.14, make_shadow(), (0.01, -0.01, 0.005)))
    b.add_body(add_cylinder("Pot", 0.10, 0.145, 0.22, (0.0, 0.0, 0.11), mat_pot, segments=8))
    b.add_body(add_cylinder("Rim", 0.155, 0.155, 0.04, (0.0, 0.0, 0.21), mat_pot, segments=8))
    for i, (rad, loc) in enumerate([
        ((0.12, 0.12, 0.10), (0.0, 0.0, 0.30)),
        ((0.10, 0.08, 0.09), (-0.09, -0.04, 0.34)),
        ((0.10, 0.08, 0.09), (0.09, 0.03, 0.35)),
        ((0.08, 0.09, 0.11), (0.0, 0.02, 0.40)),
    ]):
        b.add_body(add_ellipsoid(f"Fern{i}", rad, loc, mat_fol, subdivisions=1))
    b.render_frame(out_dir / "decor_plant", 0, "idle0", has_emissive_pass=False)


def render_trophy(out_dir: Path) -> None:
    setup_iso_scene(32, 36, pivot_y=31)
    b = PassBucket(make_holdout())
    mat_st = mat_stone_warm()
    mat_ch = mat_stone_dark()
    mat_br = mat_brass()
    b.add_shadow(make_shadow_ellipse(0.20, 0.16, make_shadow(), (0.01, -0.01, 0.005)))
    b.add_body(add_box("Pedestal", (0.28, 0.24, 0.30), (0.0, 0.0, 0.15), mat_st, bevel=0.014))
    b.add_body(add_box("Plaque", (0.14, 0.04, 0.08), (0.0, -0.125, 0.16), mat_br))
    b.add_body(add_ellipsoid("Carapace", (0.14, 0.11, 0.11), (0.0, 0.0, 0.40), mat_ch, subdivisions=2))
    b.add_body(add_cylinder("HornL", 0.025, 0.008, 0.13, (-0.06, -0.06, 0.49), mat_br, segments=6, rot_deg=(-20.0, -18.0, 0.0)))
    b.add_body(add_cylinder("HornR", 0.025, 0.008, 0.13, (0.06, -0.06, 0.49), mat_br, segments=6, rot_deg=(-20.0, 18.0, 0.0)))
    b.render_frame(out_dir / "decor_trophy", 0, "idle0", has_emissive_pass=False)


def render_cairn(out_dir: Path) -> None:
    setup_iso_scene(36, 32, pivot_y=26)
    b = PassBucket(make_holdout())
    mat_st = mat_stone_warm()
    mat_dk = mat_stone_dark()
    mat_ir = mat_iron()
    mat_br = mat_brass()
    b.add_shadow(make_shadow_ellipse(0.26, 0.20, make_shadow(), (0.01, -0.01, 0.005)))
    b.add_body(add_box("Stone1", (0.34, 0.28, 0.10), (-0.02, 0.02, 0.05), mat_dk, bevel=0.024))
    b.add_body(add_box("Stone2", (0.24, 0.20, 0.09), (-0.03, 0.02, 0.14), mat_st, bevel=0.02))
    b.add_body(add_box("Stone3", (0.14, 0.13, 0.08), (-0.02, 0.02, 0.22), mat_dk, bevel=0.018))
    # Memorial sword planted upright
    b.add_body(add_box("SwordBlade", (0.045, 0.02, 0.34), (0.14, -0.06, 0.20), mat_ir, rot_deg=(0.0, 10.0, 0.0)))
    b.add_body(add_box("SwordGuard", (0.15, 0.04, 0.03), (0.16, -0.06, 0.35), mat_br, rot_deg=(0.0, 10.0, 0.0)))
    b.add_body(add_box("SwordGrip", (0.035, 0.035, 0.10), (0.17, -0.06, 0.41), mat_oak_dark(), rot_deg=(0.0, 10.0, 0.0)))
    b.render_frame(out_dir / "prop_cairn", 0, "idle0", has_emissive_pass=False)


def main() -> int:
    args = parse_args()
    out_dir: Path = args.out_dir
    out_dir.mkdir(parents=True, exist_ok=True)
    render_sign(out_dir)
    render_table(out_dir)
    render_stool(out_dir)
    render_chair(out_dir)
    render_bench(out_dir)
    render_lantern(out_dir)
    render_torch(out_dir)
    render_banner(out_dir)
    render_plant(out_dir)
    render_trophy(out_dir)
    render_cairn(out_dir)
    print(f"BLENDER_WAVE2B_OK: rendered 11 furnishings/decor/sign/cairn hero assets -> {out_dir}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
