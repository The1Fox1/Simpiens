#!/usr/bin/env python3
"""Headless Blender 5.2 LTS Renderer — ART-4B Wave 2A: Outpost Props, Nodes, Stations & Caravan.

Renders 14 Tactics Ogre-scale 2:1 isometric studio hero assets (shadow + body + optional emissive):
  1. prop_hearth           (48x44, pivot=[24, 34], 4f idle, emissive)
  2. node_berry_bush       (40x36, pivot=[20, 30], 1f idle)
  3. node_ore_vein         (44x38, pivot=[22, 31], 1f idle)
  4. node_herb_patch       (40x34, pivot=[20, 28], 1f idle)
  5. node_glowstone        (44x44, pivot=[22, 35], 2f idle, emissive)
  6. prop_stall            (96x64, pivot=[48, 40], 1f idle)
  7. prop_bunk             (48x38, pivot=[24, 26], 1f idle)
  8. prop_still            (64x56, pivot=[32, 42], 3f unlit/lit, emissive)
  9. prop_bar              (64x54, pivot=[32, 38], 1f idle, emissive)
 10. prop_brew_barrel      (40x42, pivot=[20, 33], 1f idle)
 11. prop_kitchen          (52x50, pivot=[26, 37], 3f unlit/lit, emissive)
 12. prop_drill_yard       (64x58, pivot=[32, 43], 1f idle)
 13. prop_training_dummy   (36x44, pivot=[18, 38], 1f idle)
 14. prop_caravan          (64x52, pivot=[32, 42], 4f move, emissive)
"""

from __future__ import annotations

import argparse
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from iso_studio_common import (  # noqa: E402
    PassBucket,
    add_box,
    add_cylinder,
    add_ellipsoid,
    make_empty,
    make_flat_emissive,
    make_holdout,
    make_shadow,
    make_shadow_ellipse,
    make_toon,
    mat_brass,
    mat_copper,
    mat_crimson,
    mat_foliage,
    mat_iron,
    mat_linen,
    mat_moss,
    mat_oak,
    mat_oak_dark,
    mat_slate_blue,
    mat_stone_cool,
    mat_stone_dark,
    mat_stone_warm,
    mat_straw,
    setup_iso_scene,
)


def parse_args() -> argparse.Namespace:
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--out-dir", type=Path, required=True)
    return parser.parse_args(argv)


def render_hearth(out_dir: Path) -> None:
    setup_iso_scene(48, 44, pivot_y=34)
    b = PassBucket(make_holdout())
    mat_st = mat_stone_warm()
    mat_dk = mat_stone_dark()
    mat_log = mat_oak_dark()
    em_deep = make_flat_emissive("HearthDeep", (194, 74, 28))
    em_mid = make_flat_emissive("HearthMid", (232, 128, 38))
    em_hot = make_flat_emissive("HearthHot", (248, 184, 62))
    em_core = make_flat_emissive("HearthCore", (254, 228, 132))

    b.add_shadow(make_shadow_ellipse(0.38, 0.30, make_shadow(), (0.01, -0.01, 0.005)))
    # Oval ring of weathered cobbles
    for k in range(10):
        ang = k * (math.tau / 10.0)
        b.add_body(add_box(f"Cobble_{k}", (0.14, 0.12, 0.10), (math.cos(ang) * 0.28, math.sin(ang) * 0.24, 0.05), mat_st if k % 2 == 0 else mat_dk, bevel=0.02, rot_deg=(0.0, 0.0, math.degrees(ang))))
    b.add_body(add_cylinder("AshPit", 0.24, 0.22, 0.04, (0.0, 0.0, 0.02), mat_dk, segments=10))
    # Crossed charred logs
    b.add_body(add_cylinder("Log1", 0.045, 0.042, 0.38, (0.0, 0.0, 0.09), mat_log, segments=7, rot_deg=(68.0, 0.0, 22.0)))
    b.add_body(add_cylinder("Log2", 0.045, 0.042, 0.38, (0.0, 0.0, 0.09), mat_log, segments=7, rot_deg=(68.0, 0.0, 118.0)))
    b.add_body(add_cylinder("Log3", 0.038, 0.032, 0.30, (0.03, -0.02, 0.11), mat_log, segments=7, rot_deg=(58.0, 12.0, -45.0)))

    b.add_emissive(add_ellipsoid("CoalBed", (0.16, 0.14, 0.06), (0.0, 0.0, 0.075), em_deep, subdivisions=1))
    fl_a = b.add_emissive(add_box("FlameA", (0.14, 0.14, 0.22), (-0.02, 0.02, 0.21), em_mid, taper_top=(0.25, 0.25), bevel=0.01))
    fl_b = b.add_emissive(add_box("FlameB", (0.10, 0.10, 0.19), (0.04, -0.03, 0.20), em_hot, taper_top=(0.25, 0.25), bevel=0.01))
    fl_c = b.add_emissive(add_box("FlameC", (0.07, 0.07, 0.13), (0.0, 0.0, 0.19), em_core, taper_top=(0.25, 0.25), bevel=0.008))
    spark = b.add_emissive(add_box("Spark", (0.032, 0.032, 0.032), (0.02, 0.02, 0.38), em_core))

    target = out_dir / "prop_hearth"
    poses = [
        ((1.0, 1.0, 1.0), (-0.02, 0.02, 0.21), (1.0, 1.0, 0.9), (0.04, -0.03, 0.20), (0.02, 0.02, 0.38)),
        ((0.85, 0.9, 1.24), (0.01, 0.01, 0.23), (1.1, 1.0, 1.05), (-0.04, 0.02, 0.22), (-0.04, 0.01, 0.44)),
        ((1.12, 1.05, 0.92), (-0.03, -0.01, 0.20), (0.9, 0.9, 1.2), (0.03, 0.02, 0.23), (0.05, -0.02, 0.41)),
        ((0.92, 0.88, 1.15), (0.02, 0.02, 0.22), (1.0, 1.0, 0.85), (-0.02, -0.03, 0.19), (-0.01, 0.04, 0.46)),
    ]
    for f, (sa, la, sb, lb, sp) in enumerate(poses):
        fl_a.scale, fl_a.location = sa, la
        fl_b.scale, fl_b.location = sb, lb
        fl_c.scale = (0.95 + (f % 2) * 0.15, 0.95 + (f % 2) * 0.15, 0.9 + ((f + 1) % 2) * 0.22)
        spark.location = sp
        b.render_frame(target, f, f"idle{f}")


def render_berry_bush(out_dir: Path) -> None:
    setup_iso_scene(40, 36, pivot_y=30)
    b = PassBucket(make_holdout())
    mat_fol = mat_foliage()
    mat_wood = mat_oak_dark()
    mat_berry = make_toon("Berry", [(0.0, (124, 24, 34)), (0.45, (196, 48, 52)), (0.85, (238, 102, 88))])

    b.add_shadow(make_shadow_ellipse(0.30, 0.22, make_shadow(), (0.02, -0.01, 0.005)))
    b.add_body(add_cylinder("Stem1", 0.05, 0.035, 0.18, (-0.04, 0.02, 0.09), mat_wood, segments=6, rot_deg=(8.0, -10.0, 0.0)))
    b.add_body(add_cylinder("Stem2", 0.04, 0.03, 0.15, (0.05, -0.03, 0.075), mat_wood, segments=6, rot_deg=(-8.0, 12.0, 0.0)))
    for name, rad, loc in [
        ("LeafC", (0.21, 0.19, 0.17), (0.0, 0.0, 0.24)),
        ("LeafL", (0.14, 0.14, 0.13), (-0.14, -0.04, 0.18)),
        ("LeafR", (0.15, 0.14, 0.13), (0.13, 0.05, 0.19)),
        ("LeafF", (0.13, 0.12, 0.11), (0.04, -0.14, 0.17)),
        ("LeafT", (0.12, 0.11, 0.10), (-0.02, 0.03, 0.34)),
    ]:
        b.add_body(add_ellipsoid(name, rad, loc, mat_fol, subdivisions=2))
    for i, loc in enumerate([
        (-0.14, -0.18, 0.21), (0.09, -0.22, 0.23), (0.22, -0.05, 0.22),
        (-0.05, -0.20, 0.31), (0.11, 0.08, 0.33), (-0.19, 0.02, 0.27),
        (0.02, -0.11, 0.40), (0.14, -0.13, 0.29), (-0.09, -0.09, 0.36),
    ]):
        b.add_body(add_ellipsoid(f"Berry{i}", (0.044, 0.044, 0.044), loc, mat_berry, subdivisions=1))
    b.render_frame(out_dir / "node_berry_bush", 0, "idle0", has_emissive_pass=False)


def render_ore_vein(out_dir: Path) -> None:
    setup_iso_scene(44, 38, pivot_y=31)
    b = PassBucket(make_holdout())
    mat_rock = mat_stone_dark()
    mat_mid = mat_stone_cool()
    mat_ore = make_toon("IronOre", [(0.0, (56, 76, 108)), (0.38, (96, 128, 170)), (0.72, (152, 184, 218)), (0.90, (206, 224, 240))])

    b.add_shadow(make_shadow_ellipse(0.35, 0.24, make_shadow(), (0.02, -0.01, 0.005)))
    b.add_body(add_box("RockMain", (0.42, 0.34, 0.34), (-0.03, 0.04, 0.17), mat_rock, taper_top=(0.68, 0.62), bevel=0.04, rot_deg=(4.0, -5.0, 14.0)))
    b.add_body(add_box("RockSide", (0.28, 0.24, 0.22), (0.16, -0.08, 0.11), mat_mid, taper_top=(0.72, 0.70), bevel=0.03, rot_deg=(-4.0, 6.0, -18.0)))
    b.add_body(add_box("RockBack", (0.24, 0.22, 0.26), (-0.16, -0.08, 0.13), mat_mid, taper_top=(0.55, 0.65), bevel=0.03))
    # Gleaming blue-steel ore seams & loose nuggets
    for i, (sz, loc, rt) in enumerate([
        ((0.16, 0.06, 0.11), (-0.02, -0.11, 0.22), (10.0, -16.0, 12.0)),
        ((0.11, 0.06, 0.14), (0.12, -0.14, 0.14), (-8.0, 22.0, -14.0)),
        ((0.09, 0.08, 0.07), (0.24, -0.18, 0.04), (0.0, 0.0, 32.0)),
        ((0.08, 0.07, 0.06), (-0.19, -0.20, 0.035), (0.0, 0.0, -24.0)),
    ]):
        b.add_body(add_box(f"Ore{i}", sz, loc, mat_ore, taper_top=(0.7, 0.7), bevel=0.014, rot_deg=rt))
    b.render_frame(out_dir / "node_ore_vein", 0, "idle0", has_emissive_pass=False)


def render_herb_patch(out_dir: Path) -> None:
    setup_iso_scene(40, 34, pivot_y=28)
    b = PassBucket(make_holdout())
    mat_st = mat_stone_warm()
    mat_sage = make_toon("Sage", [(0.0, (44, 72, 54)), (0.40, (78, 120, 84)), (0.78, (124, 166, 114))])
    mat_petal = make_toon("Blossom", [(0.0, (194, 166, 98)), (0.50, (238, 220, 152)), (0.86, (252, 246, 214))])

    b.add_shadow(make_shadow_ellipse(0.30, 0.22, make_shadow(), (0.02, -0.01, 0.005)))
    b.add_body(add_box("Rock1", (0.20, 0.16, 0.10), (-0.09, 0.08, 0.05), mat_st, bevel=0.025))
    b.add_body(add_box("Rock2", (0.14, 0.12, 0.07), (0.12, -0.08, 0.035), mat_st, bevel=0.02))
    for k in range(7):
        ang = k * (math.tau / 7.0)
        b.add_body(add_box(f"Frond{k}", (0.18, 0.07, 0.03), (math.cos(ang) * 0.12, math.sin(ang) * 0.11, 0.11), mat_sage, taper_top=(0.55, 0.55), bevel=0.008, rot_deg=(18.0, -26.0, math.degrees(ang))))
    for i, loc in enumerate([(-0.08, -0.04, 0.19), (0.09, 0.03, 0.20), (0.0, -0.10, 0.18), (0.03, 0.09, 0.22)]):
        b.add_body(add_cylinder(f"Stalk{i}", 0.016, 0.012, 0.12, (loc[0], loc[1], loc[2] - 0.06), mat_sage, segments=5))
        b.add_body(add_ellipsoid(f"Bloom{i}", (0.042, 0.042, 0.030), loc, mat_petal, subdivisions=1))
    b.render_frame(out_dir / "node_herb_patch", 0, "idle0", has_emissive_pass=False)


def render_glowstone(out_dir: Path) -> None:
    setup_iso_scene(44, 44, pivot_y=35)
    b = PassBucket(make_holdout())
    mat_rock = mat_stone_dark()
    em_amber = make_flat_emissive("GlowAmber", (232, 148, 44))
    em_gold = make_flat_emissive("GlowGold", (254, 218, 102))

    b.add_shadow(make_shadow_ellipse(0.32, 0.24, make_shadow(), (0.02, -0.01, 0.005)))
    b.add_body(add_box("Base", (0.40, 0.32, 0.14), (0.0, 0.0, 0.07), mat_rock, taper_top=(0.76, 0.72), bevel=0.03))
    c1 = b.add_emissive(add_cylinder("Spire1", 0.095, 0.012, 0.56, (-0.02, 0.02, 0.34), em_gold, segments=6, rot_deg=(8.0, -10.0, 12.0)))
    c2 = b.add_emissive(add_cylinder("Spire2", 0.075, 0.010, 0.40, (0.12, -0.04, 0.24), em_amber, segments=6, rot_deg=(-14.0, 22.0, -18.0)))
    c3 = b.add_emissive(add_cylinder("Spire3", 0.068, 0.010, 0.34, (-0.13, -0.07, 0.21), em_amber, segments=6, rot_deg=(-18.0, -24.0, 20.0)))
    c4 = b.add_emissive(add_cylinder("Spire4", 0.052, 0.008, 0.24, (0.05, 0.11, 0.19), em_gold, segments=6, rot_deg=(16.0, 10.0, 0.0)))

    target = out_dir / "node_glowstone"
    for f, sc in enumerate([1.0, 1.07]):
        for c in (c1, c2, c3, c4):
            c.scale = (sc, sc, 1.0 + (sc - 1.0) * 0.5)
        b.render_frame(target, f, f"idle{f}")


def render_stall(out_dir: Path) -> None:
    """96x64 merchant stall matching 2-tile diamond footprint; keeps front counter shelf clear for DisplaySlots."""
    setup_iso_scene(96, 64, pivot_y=40)
    b = PassBucket(make_holdout())
    mat_w = mat_oak()
    mat_wd = mat_oak_dark()
    mat_cr = mat_crimson()
    mat_li = mat_linen()
    mat_ir = mat_iron()

    b.add_shadow(make_shadow_ellipse(0.76, 0.42, make_shadow(), (0.02, -0.02, 0.005)))
    # Heavy counter desk along diagonal/front axis matching DisplaySlots
    b.add_body(add_box("CounterBase", (1.28, 0.44, 0.32), (0.0, 0.02, 0.16), mat_wd, bevel=0.016))
    b.add_body(add_box("CounterTop", (1.36, 0.52, 0.07), (0.0, 0.02, 0.34), mat_w, bevel=0.012))
    # Corner timber posts
    for sx in (-0.60, 0.60):
        for sy in (-0.20, 0.24):
            b.add_body(add_box(f"Post_{sx}_{sy}", (0.075, 0.075, 0.78), (sx, sy, 0.44), mat_wd, bevel=0.008))
    # Striped pitched cloth awning raised high so wares on counter are fully visible
    stripes = 7
    sw = 1.44 / stripes
    for i in range(stripes):
        sx = -0.72 + (i + 0.5) * sw
        b.add_body(add_box(f"Awning_{i}", (sw * 0.99, 0.66, 0.06), (sx, 0.04, 0.84), mat_cr if i % 2 == 0 else mat_li, rot_deg=(16.0, 0.0, 0.0), bevel=0.008))
        b.add_body(add_box(f"Valance_{i}", (sw * 0.99, 0.06, 0.10), (sx, -0.27, 0.72), mat_cr if i % 2 == 0 else mat_li, bevel=0.006))
    # Side supply crate
    b.add_body(add_box("Crate", (0.24, 0.24, 0.22), (0.76, -0.02, 0.11), mat_w, bevel=0.01))
    b.add_body(add_box("CrateStrap", (0.25, 0.25, 0.04), (0.76, -0.02, 0.16), mat_ir))
    b.render_frame(out_dir / "prop_stall", 0, "idle0", has_emissive_pass=False)


def render_bunk(out_dir: Path) -> None:
    setup_iso_scene(48, 38, pivot_y=26)
    b = PassBucket(make_holdout())
    mat_w = mat_oak()
    mat_wd = mat_oak_dark()
    mat_bl = mat_slate_blue()
    mat_li = mat_linen()
    mat_st = mat_straw()

    b.add_shadow(make_shadow_ellipse(0.38, 0.24, make_shadow(), (0.02, -0.02, 0.005)))
    b.add_body(add_box("Frame", (0.68, 0.42, 0.10), (0.0, 0.0, 0.14), mat_wd, bevel=0.012))
    for sx in (-0.30, 0.30):
        for sy in (-0.17, 0.17):
            b.add_body(add_box(f"Leg_{sx}_{sy}", (0.065, 0.065, 0.14), (sx, sy, 0.07), mat_wd))
    b.add_body(add_box("Headboard", (0.07, 0.44, 0.36), (-0.32, 0.0, 0.24), mat_w, bevel=0.012))
    b.add_body(add_box("Footboard", (0.065, 0.42, 0.24), (0.32, 0.0, 0.18), mat_w, bevel=0.012))
    b.add_body(add_box("Mattress", (0.58, 0.36, 0.08), (0.0, 0.0, 0.21), mat_st, bevel=0.014))
    b.add_body(add_box("Blanket", (0.40, 0.38, 0.08), (0.09, 0.0, 0.245), mat_bl, bevel=0.016))
    b.add_body(add_box("Pillow", (0.16, 0.26, 0.075), (-0.19, 0.0, 0.275), mat_li, bevel=0.018))
    b.render_frame(out_dir / "prop_bunk", 0, "idle0", has_emissive_pass=False)


def render_still(out_dir: Path) -> None:
    setup_iso_scene(64, 56, pivot_y=42)
    b = PassBucket(make_holdout())
    mat_st = mat_stone_warm()
    mat_dk = mat_stone_dark()
    mat_cp = mat_copper()
    mat_w = mat_oak()
    mat_ir = mat_iron()
    mat_fl = make_toon("FlaskGlass", [(0.0, (56, 118, 96)), (0.5, (108, 194, 152)), (0.88, (186, 238, 206))])
    em_mid = make_flat_emissive("StillFireMid", (232, 128, 38))
    em_hot = make_flat_emissive("StillFireHot", (254, 214, 96))

    b.add_shadow(make_shadow_ellipse(0.56, 0.40, make_shadow(), (0.02, -0.02, 0.005)))
    still_root = make_empty("StillRoot")
    still_root.scale = (1.22, 1.22, 1.22)
    b.add_body(add_box("Plinth", (0.76, 0.64, 0.14), (-0.04, 0.04, 0.07), mat_st, bevel=0.014, parent=still_root))
    b.add_body(add_box("BurnerBase", (0.40, 0.40, 0.20), (-0.14, 0.08, 0.24), mat_st, bevel=0.014, parent=still_root))
    b.add_body(add_box("FireOpening", (0.20, 0.06, 0.13), (-0.14, -0.10, 0.22), mat_dk, parent=still_root))
    # Copper alembic boiler + dome + swan-neck coil
    b.add_body(add_cylinder("Boiler", 0.19, 0.18, 0.24, (-0.14, 0.08, 0.46), mat_cp, segments=12, parent=still_root))
    b.add_body(add_ellipsoid("Dome", (0.18, 0.18, 0.16), (-0.14, 0.08, 0.58), mat_cp, subdivisions=2, parent=still_root))
    b.add_body(add_cylinder("Neck", 0.04, 0.03, 0.34, (0.04, 0.04, 0.64), mat_cp, segments=8, rot_deg=(0.0, 68.0, -14.0), parent=still_root))
    # Wooden cooling vat + iron bands + draught flasks
    b.add_body(add_cylinder("Vat", 0.16, 0.17, 0.32, (0.20, -0.06, 0.30), mat_w, segments=10, parent=still_root))
    b.add_body(add_cylinder("VatBand1", 0.168, 0.168, 0.035, (0.20, -0.06, 0.24), mat_ir, segments=10, parent=still_root))
    b.add_body(add_cylinder("VatBand2", 0.174, 0.174, 0.035, (0.20, -0.06, 0.38), mat_ir, segments=10, parent=still_root))
    b.add_body(add_cylinder("Flask1", 0.055, 0.025, 0.14, (0.05, -0.22, 0.21), mat_fl, segments=8, parent=still_root))
    b.add_body(add_cylinder("Flask2", 0.045, 0.020, 0.11, (0.17, -0.24, 0.19), mat_fl, segments=8, parent=still_root))

    fg = b.add_emissive(add_box("BurnerGlow", (0.16, 0.05, 0.10), (-0.14, -0.11, 0.21), em_mid, parent=still_root))
    fh = b.add_emissive(add_box("BurnerCore", (0.09, 0.055, 0.07), (-0.14, -0.115, 0.21), em_hot, parent=still_root))
    target = out_dir / "prop_still"
    for f, (mode, lit, sy) in enumerate([("unlit", False, 1.0), ("lit0", True, 1.0), ("lit1", True, 1.25)]):
        fh.scale = (1.0, 1.0, sy)
        fg.scale = (1.0 + (0.08 if f == 2 else 0.0), 1.0, 1.0)
        b.render_frame(target, f, mode, emissive_active=lit)


def render_bar(out_dir: Path) -> None:
    setup_iso_scene(64, 54, pivot_y=38)
    b = PassBucket(make_holdout())
    mat_w = mat_oak()
    mat_wd = mat_oak_dark()
    mat_br = mat_brass()
    mat_ir = mat_iron()
    mat_pewter = mat_stone_cool()
    em_lamp = make_flat_emissive("BarLamp", (254, 212, 98))

    b.add_shadow(make_shadow_ellipse(0.46, 0.28, make_shadow(), (0.02, -0.02, 0.005)))
    b.add_body(add_box("BarBody", (0.88, 0.44, 0.34), (0.0, 0.0, 0.17), mat_wd, bevel=0.015))
    b.add_body(add_box("BarTop", (0.96, 0.52, 0.07), (0.0, 0.0, 0.36), mat_w, bevel=0.012))
    b.add_body(add_cylinder("FootRail", 0.02, 0.02, 0.84, (0.0, -0.25, 0.06), mat_br, segments=6, rot_deg=(0.0, 90.0, 0.0)))
    # Cradled ale keg on left
    b.add_body(add_cylinder("Keg", 0.14, 0.14, 0.24, (-0.28, 0.02, 0.52), mat_w, segments=10, rot_deg=(90.0, 0.0, 0.0)))
    b.add_body(add_cylinder("KegBand1", 0.146, 0.146, 0.03, (-0.28, -0.05, 0.52), mat_ir, segments=10, rot_deg=(90.0, 0.0, 0.0)))
    b.add_body(add_cylinder("KegBand2", 0.146, 0.146, 0.03, (-0.28, 0.09, 0.52), mat_ir, segments=10, rot_deg=(90.0, 0.0, 0.0)))
    # Pewter tankards
    b.add_body(add_cylinder("Mug1", 0.045, 0.042, 0.11, (0.02, -0.06, 0.45), mat_pewter, segments=7))
    b.add_body(add_cylinder("Mug2", 0.042, 0.040, 0.10, (0.14, 0.02, 0.445), mat_pewter, segments=7))
    # Glowing counter lantern
    b.add_body(add_cylinder("LanternBase", 0.078, 0.062, 0.06, (0.31, -0.02, 0.42), mat_ir, segments=6))
    b.add_emissive(add_box("LanternGlass", (0.135, 0.135, 0.18), (0.31, -0.02, 0.54), em_lamp, bevel=0.01))
    b.add_body(add_cylinder("LanternCap", 0.095, 0.025, 0.075, (0.31, -0.02, 0.65), mat_ir, segments=6))
    b.render_frame(out_dir / "prop_bar", 0, "idle0")


def render_brew_barrel(out_dir: Path) -> None:
    setup_iso_scene(40, 42, pivot_y=33)
    b = PassBucket(make_holdout())
    mat_w = mat_oak()
    mat_wd = mat_oak_dark()
    mat_ir = mat_iron()
    mat_br = mat_brass()

    b.add_shadow(make_shadow_ellipse(0.28, 0.22, make_shadow(), (0.02, -0.01, 0.005)))
    b.add_body(add_box("CradleL", (0.08, 0.34, 0.14), (-0.12, 0.0, 0.07), mat_wd, bevel=0.01))
    b.add_body(add_box("CradleR", (0.08, 0.34, 0.14), (0.12, 0.0, 0.07), mat_wd, bevel=0.01))
    b.add_body(add_cylinder("Barrel", 0.17, 0.17, 0.38, (0.0, 0.0, 0.31), mat_w, segments=10))
    for bz in (0.18, 0.31, 0.44):
        b.add_body(add_cylinder(f"Band_{bz}", 0.178, 0.178, 0.035, (0.0, 0.0, bz), mat_ir, segments=10))
    b.add_body(add_cylinder("Spigot", 0.022, 0.018, 0.10, (0.0, -0.20, 0.21), mat_br, segments=6, rot_deg=(90.0, 0.0, 0.0)))
    b.add_body(add_cylinder("Bucket", 0.08, 0.095, 0.13, (0.0, -0.24, 0.065), mat_wd, segments=8))
    b.render_frame(out_dir / "prop_brew_barrel", 0, "idle0", has_emissive_pass=False)


def render_kitchen(out_dir: Path) -> None:
    setup_iso_scene(52, 50, pivot_y=37)
    b = PassBucket(make_holdout())
    mat_st = mat_stone_warm()
    mat_dk = mat_stone_dark()
    mat_ir = mat_iron()
    mat_w = mat_oak()
    mat_stew = make_toon("Stew", [(0.0, (124, 68, 32)), (0.5, (186, 114, 52)), (0.85, (224, 162, 82))])
    em_mid = make_flat_emissive("KitFireMid", (232, 128, 38))
    em_hot = make_flat_emissive("KitFireHot", (254, 214, 96))

    b.add_shadow(make_shadow_ellipse(0.38, 0.28, make_shadow(), (0.02, -0.02, 0.005)))
    b.add_body(add_box("Hearth", (0.60, 0.48, 0.34), (-0.04, 0.02, 0.17), mat_st, bevel=0.014))
    b.add_body(add_box("FireRecess", (0.28, 0.08, 0.18), (-0.04, -0.20, 0.15), mat_dk))
    b.add_body(add_box("Grate", (0.62, 0.50, 0.045), (-0.04, 0.02, 0.35), mat_ir, bevel=0.008))
    # Cast iron cauldron + simmering stew
    b.add_body(add_ellipsoid("Cauldron", (0.18, 0.18, 0.14), (-0.06, 0.02, 0.46), mat_ir, subdivisions=2))
    b.add_body(add_cylinder("StewSurface", 0.14, 0.14, 0.04, (-0.06, 0.02, 0.55), mat_stew, segments=10))
    # Prep shelf on right
    b.add_body(add_box("Shelf", (0.26, 0.42, 0.05), (0.31, 0.02, 0.28), mat_w, bevel=0.008))
    b.add_body(add_box("ShelfLeg", (0.06, 0.38, 0.26), (0.40, 0.02, 0.13), mat_w))
    b.add_body(add_cylinder("Loaf", 0.06, 0.05, 0.06, (0.31, -0.04, 0.33), mat_stew, segments=7))

    fg = b.add_emissive(add_box("KitGlow", (0.22, 0.05, 0.12), (-0.04, -0.22, 0.14), em_mid))
    fh = b.add_emissive(add_box("KitCore", (0.12, 0.055, 0.08), (-0.04, -0.225, 0.14), em_hot))
    target = out_dir / "prop_kitchen"
    for f, (mode, lit, sy) in enumerate([("unlit", False, 1.0), ("lit0", True, 1.0), ("lit1", True, 1.25)]):
        fh.scale = (1.0, 1.0, sy)
        fg.scale = (1.0 + (0.08 if f == 2 else 0.0), 1.0, 1.0)
        b.render_frame(target, f, mode, emissive_active=lit)


def render_drill_yard(out_dir: Path) -> None:
    setup_iso_scene(64, 58, pivot_y=43)
    b = PassBucket(make_holdout())
    mat_sand = mat_straw()
    mat_wd = mat_oak_dark()
    mat_w = mat_oak()
    mat_ir = mat_iron()
    mat_cr = mat_crimson()

    b.add_shadow(make_shadow_ellipse(0.55, 0.40, make_shadow(), (0.02, -0.02, 0.005)))
    dy_root = make_empty("DrillRoot")
    dy_root.scale = (1.18, 1.18, 1.18)
    b.add_body(add_box("Dais", (0.84, 0.68, 0.07), (0.0, 0.0, 0.035), mat_sand, bevel=0.014, parent=dy_root))
    b.add_body(add_box("TrimF", (0.88, 0.06, 0.09), (0.0, -0.34, 0.045), mat_wd, parent=dy_root))
    b.add_body(add_box("TrimR", (0.06, 0.72, 0.09), (0.42, 0.0, 0.045), mat_wd, parent=dy_root))
    # Practice post
    b.add_body(add_cylinder("Post", 0.06, 0.06, 0.62, (-0.16, 0.08, 0.36), mat_wd, segments=8, parent=dy_root))
    b.add_body(add_cylinder("StrawWrap", 0.10, 0.10, 0.28, (-0.16, 0.08, 0.44), mat_sand, segments=8, parent=dy_root))
    b.add_body(add_box("CrossArm", (0.34, 0.055, 0.055), (-0.16, 0.08, 0.56), mat_wd, parent=dy_root))
    # Weapon rack on right
    b.add_body(add_box("RackBase", (0.36, 0.16, 0.06), (0.20, -0.10, 0.10), mat_wd, parent=dy_root))
    b.add_body(add_box("RackPostL", (0.05, 0.05, 0.46), (0.06, -0.10, 0.31), mat_wd, parent=dy_root))
    b.add_body(add_box("RackPostR", (0.05, 0.05, 0.46), (0.34, -0.10, 0.31), mat_wd, parent=dy_root))
    b.add_body(add_box("RackBar", (0.36, 0.05, 0.05), (0.20, -0.10, 0.48), mat_wd, parent=dy_root))
    b.add_body(add_cylinder("Spear", 0.018, 0.018, 0.66, (0.14, -0.10, 0.42), mat_w, segments=6, parent=dy_root))
    b.add_body(add_box("Blade", (0.04, 0.02, 0.42), (0.26, -0.10, 0.34), mat_ir, parent=dy_root))
    b.add_body(add_cylinder("Shield", 0.14, 0.14, 0.045, (0.20, -0.17, 0.26), mat_cr, segments=10, rot_deg=(78.0, 0.0, 0.0), parent=dy_root))
    b.render_frame(out_dir / "prop_drill_yard", 0, "idle0", has_emissive_pass=False)


def render_training_dummy(out_dir: Path) -> None:
    setup_iso_scene(36, 44, pivot_y=38)
    b = PassBucket(make_holdout())
    mat_wd = mat_oak_dark()
    mat_st = mat_straw()
    mat_leather = mat_oak()

    b.add_shadow(make_shadow_ellipse(0.24, 0.18, make_shadow(), (0.01, -0.01, 0.005)))
    b.add_body(add_box("BaseA", (0.36, 0.07, 0.05), (0.0, 0.0, 0.025), mat_wd))
    b.add_body(add_box("BaseB", (0.07, 0.36, 0.05), (0.0, 0.0, 0.025), mat_wd))
    b.add_body(add_cylinder("Pole", 0.042, 0.042, 0.54, (0.0, 0.0, 0.29), mat_wd, segments=7))
    b.add_body(add_cylinder("Torso", 0.12, 0.14, 0.30, (0.0, 0.0, 0.38), mat_st, segments=8))
    b.add_body(add_box("Belt", (0.26, 0.26, 0.05), (0.0, 0.0, 0.28), mat_leather, bevel=0.01))
    b.add_body(add_box("Arms", (0.44, 0.06, 0.06), (0.0, 0.0, 0.45), mat_wd))
    b.add_body(add_ellipsoid("Head", (0.10, 0.10, 0.11), (0.0, 0.0, 0.62), mat_st, subdivisions=2))
    b.render_frame(out_dir / "prop_training_dummy", 0, "idle0", has_emissive_pass=False)


def render_caravan(out_dir: Path) -> None:
    """64x52 canvas-hooped merchant supply cart with 4-frame rotating spoked wheels & swinging glowing lantern."""
    setup_iso_scene(64, 52, pivot_y=42)
    b = PassBucket(make_holdout())
    mat_w = mat_oak()
    mat_wd = mat_oak_dark()
    mat_li = mat_linen()
    mat_ir = mat_iron()
    mat_br = mat_brass()
    em_lamp = make_flat_emissive("CaravanLamp", (254, 212, 98))

    b.add_shadow(make_shadow_ellipse(0.46, 0.28, make_shadow(), (0.02, -0.02, 0.005)))
    root = make_empty("CaravanRoot")
    root.rotation_euler = (0.0, 0.0, math.radians(16.0))

    bed = make_empty("Bed", (0.0, 0.0, 0.24), root)
    b.add_body(add_box("Chassis", (0.76, 0.48, 0.14), (0.0, 0.0, 0.02), mat_wd, bevel=0.012, parent=bed))
    b.add_body(add_box("SideL", (0.74, 0.04, 0.14), (0.0, 0.22, 0.14), mat_w, parent=bed))
    b.add_body(add_box("SideR", (0.74, 0.04, 0.14), (0.0, -0.22, 0.14), mat_w, parent=bed))
    # Canvas hoop canopy
    b.add_body(add_cylinder("Canopy", 0.26, 0.26, 0.68, (-0.02, 0.0, 0.30), mat_li, segments=10, rot_deg=(0.0, 90.0, 0.0), parent=bed))
    for hx in (-0.28, 0.0, 0.28):
        b.add_body(add_cylinder(f"Hoop_{hx}", 0.27, 0.27, 0.035, (hx, 0.0, 0.30), mat_wd, segments=10, rot_deg=(0.0, 90.0, 0.0), parent=bed))
    # Pulling shafts
    b.add_body(add_box("ShaftL", (0.34, 0.04, 0.04), (0.50, 0.15, -0.01), mat_w, parent=bed))
    b.add_body(add_box("ShaftR", (0.34, 0.04, 0.04), (0.50, -0.15, -0.01), mat_w, parent=bed))
    # Swinging front brass lantern
    lamp = make_empty("Lamp", (0.39, -0.20, 0.32), bed)
    b.add_body(add_box("LampHook", (0.06, 0.04, 0.04), (-0.03, 0.0, 0.05), mat_ir, parent=lamp))
    b.add_emissive(add_box("LampCore", (0.08, 0.08, 0.11), (0.0, 0.0, -0.02), em_lamp, parent=lamp))
    b.add_body(add_box("LampCap", (0.10, 0.10, 0.04), (0.0, 0.0, 0.04), mat_br, parent=lamp))

    wheels = []
    for name, wx, wy in [("FL", 0.20, 0.26), ("FR", 0.20, -0.26), ("BL", -0.22, 0.26), ("BR", -0.22, -0.26)]:
        w = make_empty(f"Wheel_{name}", (wx, wy, 0.15), root)
        b.add_body(add_cylinder(f"Rim_{name}", 0.15, 0.15, 0.055, (0.0, 0.0, 0.0), mat_wd, segments=10, rot_deg=(90.0, 0.0, 0.0), parent=w))
        b.add_body(add_cylinder(f"Hub_{name}", 0.048, 0.048, 0.075, (0.0, 0.0, 0.0), mat_ir, segments=6, rot_deg=(90.0, 0.0, 0.0), parent=w))
        b.add_body(add_box(f"SpokeA_{name}", (0.28, 0.03, 0.03), (0.0, 0.0, 0.0), mat_w, parent=w))
        b.add_body(add_box(f"SpokeB_{name}", (0.03, 0.03, 0.28), (0.0, 0.0, 0.0), mat_w, parent=w))
        wheels.append(w)

    target = out_dir / "prop_caravan"
    for f, (bob, ang, sway) in enumerate([(0.0, 0.0, -6.0), (0.018, 22.5, 0.0), (0.0, 45.0, 6.0), (0.018, 67.5, 0.0)]):
        bed.location = (0.0, 0.0, 0.24 + bob)
        lamp.rotation_euler = (math.radians(sway), 0.0, 0.0)
        for w in wheels:
            w.rotation_euler = (0.0, math.radians(ang), 0.0)
        b.render_frame(target, f, f"move{f}")


def main() -> int:
    args = parse_args()
    out_dir: Path = args.out_dir
    out_dir.mkdir(parents=True, exist_ok=True)
    render_hearth(out_dir)
    render_berry_bush(out_dir)
    render_ore_vein(out_dir)
    render_herb_patch(out_dir)
    render_glowstone(out_dir)
    render_stall(out_dir)
    render_bunk(out_dir)
    render_still(out_dir)
    render_bar(out_dir)
    render_brew_barrel(out_dir)
    render_kitchen(out_dir)
    render_drill_yard(out_dir)
    render_training_dummy(out_dir)
    render_caravan(out_dir)
    print(f"BLENDER_WAVE2A_OK: rendered 14 outpost hero props/nodes/stations/caravan -> {out_dir}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
