#!/usr/bin/env python3
"""Headless Blender 5.2 LTS Renderer — ART-4B Wave 1: Creatures, Bosses & Angled Descent Gate.

Renders 7 Tactics Ogre-scale 2:1 isometric studio hero assets (shadow + body + emissive passes):
  1. creature_burrow_rat    (32x32, pivot=[16, 28], 4f move)
  2. creature_stone_beetle  (36x32, pivot=[18, 28], 4f move)
  3. creature_cave_spinner  (40x36, pivot=[20, 31], 4f move)
  4. boss_matriarch         (48x48, pivot=[24, 42], 4f move)
  5. boss_gatekeeper        (72x80, pivot=[36, 70], 4f move)
  6. prop_gate_sealed       (96x80, pivot=[48, 68], 2f idle pulsing rune seal)
  7. prop_gate_open         (96x80, pivot=[48, 68], 1f idle breached archway + stairs)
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
    mat_iron,
    mat_moss,
    mat_stone_dark,
    mat_stone_warm,
    setup_iso_scene,
)


def parse_args() -> argparse.Namespace:
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--out-dir", type=Path, required=True)
    return parser.parse_args(argv)


def render_burrow_rat(out_dir: Path) -> None:
    """32x32 facing SE (+X/+Y -> screen right)."""
    setup_iso_scene(32, 32, pivot_y=28)
    mat_hold = make_holdout()
    b = PassBucket(mat_hold)

    mat_fur = make_toon("RatFur", [(0.0, (66, 52, 46)), (0.35, (108, 90, 78)), (0.72, (148, 126, 110)), (0.90, (184, 162, 142))])
    mat_belly = make_toon("RatBelly", [(0.0, (124, 108, 96)), (0.5, (176, 158, 140)), (0.85, (212, 196, 176))])
    mat_pink = make_toon("RatPink", [(0.0, (148, 86, 88)), (0.45, (204, 132, 132)), (0.82, (232, 168, 164))])
    mat_eye = make_flat_emissive("RatEye", (236, 58, 50))

    b.add_shadow(make_shadow_ellipse(0.24, 0.14, make_shadow(), (0.01, 0.0, 0.005)))
    root = make_empty("RatRoot")
    # Face screen right (+X, +Y slightly turned toward +X so SE profile reads crisply)
    root.rotation_euler = (0.0, 0.0, math.radians(18.0))

    torso = make_empty("Torso", (0.0, 0.0, 0.13), root)
    b.add_body(add_ellipsoid("Body", (0.20, 0.115, 0.11), (-0.02, 0.0, 0.0), mat_fur, parent=torso))
    b.add_body(add_ellipsoid("Haunch", (0.12, 0.12, 0.11), (-0.11, 0.0, -0.01), mat_fur, parent=torso))
    b.add_body(add_ellipsoid("Belly", (0.14, 0.09, 0.065), (-0.01, 0.0, -0.065), mat_belly, parent=torso))

    head = make_empty("Head", (0.16, 0.0, 0.03), torso)
    b.add_body(add_ellipsoid("Skull", (0.105, 0.085, 0.075), (0.02, 0.0, 0.0), mat_fur, parent=head))
    b.add_body(add_cylinder("Snout", 0.062, 0.022, 0.11, (0.115, 0.0, -0.018), mat_fur, segments=8, rot_deg=(0.0, 96.0, 0.0), parent=head))
    b.add_body(add_ellipsoid("Nose", (0.024, 0.024, 0.022), (0.175, 0.0, -0.024), mat_pink, subdivisions=1, parent=head))
    b.add_body(add_ellipsoid("EarL", (0.028, 0.048, 0.052), (-0.01, 0.068, 0.068), mat_pink, subdivisions=1, rot_deg=(-20.0, -15.0, 10.0), parent=head))
    b.add_body(add_ellipsoid("EarR", (0.028, 0.048, 0.052), (-0.01, -0.068, 0.068), mat_pink, subdivisions=1, rot_deg=(20.0, -15.0, -10.0), parent=head))
    b.add_emissive(add_ellipsoid("EyeR", (0.022, 0.022, 0.022), (0.075, -0.062, 0.018), mat_eye, subdivisions=1, parent=head))
    b.add_emissive(add_ellipsoid("EyeL", (0.020, 0.020, 0.020), (0.075, 0.060, 0.018), mat_eye, subdivisions=1, parent=head))

    # Curling pink tail
    tail_a = b.add_body(add_cylinder("TailA", 0.028, 0.019, 0.14, (-0.23, 0.01, -0.01), mat_pink, segments=6, rot_deg=(0.0, -104.0, 12.0), parent=torso))
    tail_b = b.add_body(add_cylinder("TailB", 0.019, 0.010, 0.14, (-0.34, 0.04, 0.01), mat_pink, segments=6, rot_deg=(0.0, -76.0, 26.0), parent=torso))

    # 4 legs
    legs = []
    for name, lx, ly in [("FL", 0.10, 0.075), ("FR", 0.10, -0.075), ("BL", -0.11, 0.085), ("BR", -0.11, -0.085)]:
        legs.append(b.add_body(add_box(f"Leg_{name}", (0.055, 0.045, 0.085), (lx, ly, -0.095), mat_pink, bevel=0.01, parent=torso)))

    target = out_dir / "creature_burrow_rat"
    for f, (bob, stride, tail_w) in enumerate([(0.0, 0.045, 0.03), (0.02, 0.0, -0.02), (0.0, -0.045, -0.03), (0.02, 0.0, 0.02)]):
        torso.location = (0.0, 0.0, 0.13 + bob)
        legs[0].location.x = 0.10 + stride
        legs[1].location.x = 0.10 - stride
        legs[2].location.x = -0.11 - stride
        legs[3].location.x = -0.11 + stride
        tail_a.location.y = 0.01 + tail_w * 0.5
        tail_b.location.y = 0.04 + tail_w
        b.render_frame(target, f, f"move{f}")


def render_stone_beetle(out_dir: Path) -> None:
    """36x32 armored slate beetle with moss flecks and horn mandibles."""
    setup_iso_scene(36, 32, pivot_y=28)
    b = PassBucket(make_holdout())

    mat_shell = make_toon("BeetleShell", [(0.0, (42, 46, 56)), (0.30, (70, 78, 92)), (0.62, (108, 118, 134)), (0.86, (158, 170, 186))])
    mat_under = make_toon("BeetleUnder", [(0.0, (28, 28, 36)), (0.55, (52, 54, 62))])
    mat_horn = make_toon("BeetleHorn", [(0.0, (112, 86, 44)), (0.45, (168, 136, 82)), (0.82, (214, 186, 126))])
    mat_m = mat_moss()
    mat_eye = make_flat_emissive("BeetleEye", (248, 192, 62))

    b.add_shadow(make_shadow_ellipse(0.28, 0.20, make_shadow(), (0.01, 0.0, 0.005)))
    root = make_empty("BeetleRoot")
    root.rotation_euler = (0.0, 0.0, math.radians(16.0))

    shell = make_empty("Shell", (0.0, 0.0, 0.145), root)
    b.add_body(add_ellipsoid("Under", (0.21, 0.155, 0.075), (-0.01, 0.0, -0.045), mat_under, subdivisions=2, parent=shell))
    b.add_body(add_ellipsoid("CarapaceBack", (0.195, 0.17, 0.13), (-0.06, 0.0, 0.02), mat_shell, subdivisions=2, parent=shell))
    b.add_body(add_ellipsoid("CarapaceMid", (0.14, 0.15, 0.12), (0.07, 0.0, 0.015), mat_shell, subdivisions=2, parent=shell))
    # Stone ridge crest & moss patches
    b.add_body(add_box("Ridge", (0.22, 0.04, 0.045), (-0.05, 0.0, 0.13), mat_shell, bevel=0.01, parent=shell))
    b.add_body(add_box("Moss1", (0.09, 0.08, 0.03), (-0.11, -0.07, 0.11), mat_m, bevel=0.008, parent=shell))
    b.add_body(add_box("Moss2", (0.07, 0.06, 0.028), (-0.02, 0.09, 0.115), mat_m, bevel=0.008, parent=shell))

    # Head & curved horn mandibles
    b.add_body(add_box("Head", (0.11, 0.15, 0.09), (0.19, 0.0, -0.01), mat_under, bevel=0.015, parent=shell))
    b.add_body(add_cylinder("HornL", 0.028, 0.009, 0.12, (0.27, 0.055, -0.02), mat_horn, segments=6, rot_deg=(12.0, 78.0, -18.0), parent=shell))
    b.add_body(add_cylinder("HornR", 0.028, 0.009, 0.12, (0.27, -0.055, -0.02), mat_horn, segments=6, rot_deg=(-12.0, 78.0, 18.0), parent=shell))
    b.add_emissive(add_ellipsoid("EyeR", (0.024, 0.024, 0.022), (0.22, -0.078, 0.008), mat_eye, subdivisions=1, parent=shell))
    b.add_emissive(add_ellipsoid("EyeL", (0.022, 0.022, 0.020), (0.22, 0.078, 0.008), mat_eye, subdivisions=1, parent=shell))

    # 6 sturdy chitin legs
    legs = []
    for side, ly in [("L", 0.165), ("R", -0.165)]:
        for idx, lx in enumerate([0.11, 0.0, -0.11]):
            legs.append(b.add_body(add_box(f"Leg_{side}_{idx}", (0.045, 0.08, 0.06), (lx, ly, -0.095), mat_under, bevel=0.008, rot_deg=(28.0 if ly > 0 else -28.0, 0.0, 0.0), parent=shell)))

    target = out_dir / "creature_stone_beetle"
    for f, (bob, step) in enumerate([(0.0, 0.032), (0.015, 0.0), (0.0, -0.032), (0.015, 0.0)]):
        shell.location = (0.0, 0.0, 0.145 + bob)
        for i, leg in enumerate(legs):
            base_x = [0.11, 0.0, -0.11][i % 3]
            sign = 1.0 if ((i % 2) == 0) ^ (i >= 3) else -1.0
            leg.location.x = base_x + step * sign
        b.render_frame(target, f, f"move{f}")


def render_cave_spinner(out_dir: Path) -> None:
    """40x36 bulbous lavender-violet cave spider with glowing toxic-green eyes and 8 angled legs."""
    setup_iso_scene(40, 36, pivot_y=31)
    b = PassBucket(make_holdout())

    mat_abd = make_toon("SpinAbd", [(0.0, (78, 66, 104)), (0.38, (124, 110, 154)), (0.74, (176, 166, 202)), (0.92, (212, 204, 228))])
    mat_spot = make_toon("SpinSpot", [(0.0, (54, 34, 86)), (0.50, (98, 62, 142)), (0.85, (132, 92, 174))])
    mat_leg = make_toon("SpinLeg", [(0.0, (58, 46, 74)), (0.42, (98, 82, 118)), (0.80, (142, 126, 162))])
    mat_eye = make_flat_emissive("SpinEye", (150, 244, 120))

    b.add_shadow(make_shadow_ellipse(0.32, 0.24, make_shadow(), (0.01, 0.0, 0.005)))
    root = make_empty("SpinRoot", (-0.03, -0.02, 0.0))
    root.rotation_euler = (0.0, 0.0, math.radians(15.0))

    body = make_empty("Body", (0.0, 0.0, 0.17), root)
    b.add_body(add_ellipsoid("Abdomen", (0.18, 0.15, 0.13), (-0.12, 0.0, 0.045), mat_abd, subdivisions=2, parent=body))
    b.add_body(add_ellipsoid("Spot1", (0.08, 0.07, 0.04), (-0.12, 0.0, 0.155), mat_spot, subdivisions=1, parent=body))
    b.add_body(add_ellipsoid("Spot2", (0.065, 0.06, 0.04), (-0.16, -0.085, 0.105), mat_spot, subdivisions=1, parent=body))
    b.add_body(add_ellipsoid("Spot3", (0.06, 0.06, 0.04), (-0.05, 0.09, 0.105), mat_spot, subdivisions=1, parent=body))
    b.add_body(add_ellipsoid("Cephalo", (0.105, 0.095, 0.075), (0.11, 0.0, -0.01), mat_leg, subdivisions=2, parent=body))
    # Cluster of toxic-green eyes
    for idx, (ex, ey, ez, er) in enumerate([(0.20, -0.03, 0.015, 0.026), (0.20, 0.03, 0.015, 0.026), (0.185, -0.065, -0.005, 0.019), (0.185, 0.065, -0.005, 0.019)]):
        b.add_emissive(add_ellipsoid(f"Eye{idx}", (er, er, er), (ex, ey, ez), mat_eye, subdivisions=1, parent=body))

    # 8 two-segment legs
    leg_pivots = []
    for side, sy in [("L", 1.0), ("R", -1.0)]:
        for idx, yaw in enumerate([48.0, 16.0, -16.0, -48.0]):
            piv = make_empty(f"Leg_{side}_{idx}", (0.06 + (1.5 - idx) * 0.025, sy * 0.08, -0.01), body)
            piv.rotation_euler = (0.0, 0.0, math.radians(yaw * sy))
            b.add_body(add_cylinder(f"Femur_{side}_{idx}", 0.022, 0.018, 0.19, (0.0, sy * 0.085, 0.045), mat_leg, segments=6, rot_deg=(sy * 62.0, 0.0, 0.0), parent=piv))
            b.add_body(add_cylinder(f"Tibia_{side}_{idx}", 0.018, 0.009, 0.24, (0.0, sy * 0.195, -0.035), mat_leg, segments=6, rot_deg=(sy * -22.0, 0.0, 0.0), parent=piv))
            leg_pivots.append((piv, sy, idx))

    target = out_dir / "creature_cave_spinner"
    for f, (bob, lift) in enumerate([(0.0, 1.0), (0.022, 0.0), (0.0, -1.0), (0.022, 0.0)]):
        body.location = (0.0, 0.0, 0.17 + bob)
        for piv, sy, idx in leg_pivots:
            alt = 1.0 if ((idx % 2 == 0) ^ (sy < 0)) else -1.0
            piv.rotation_euler.x = math.radians(11.0 * lift * alt * sy)
        b.render_frame(target, f, f"move{f}")


def render_matriarch(out_dir: Path) -> None:
    """48x48 heavy grizzled grey-violet broodmother rat boss with silver mane ruff."""
    setup_iso_scene(48, 48, pivot_y=42)
    b = PassBucket(make_holdout())

    mat_fur = make_toon("MatFur", [(0.0, (54, 48, 64)), (0.34, (86, 78, 98)), (0.68, (124, 114, 136)), (0.88, (164, 156, 178))])
    mat_ruff = make_toon("MatRuff", [(0.0, (120, 118, 134)), (0.42, (178, 176, 194)), (0.82, (226, 224, 238))])
    mat_pink = make_toon("MatPink", [(0.0, (132, 72, 76)), (0.45, (186, 114, 118)), (0.85, (218, 148, 148))])
    mat_eye = make_flat_emissive("MatEye", (250, 74, 52))

    b.add_shadow(make_shadow_ellipse(0.38, 0.23, make_shadow(), (-0.02, -0.02, 0.005)))
    root = make_empty("MatRoot", (-0.04, -0.04, 0.0))
    root.rotation_euler = (0.0, 0.0, math.radians(18.0))

    torso = make_empty("Torso", (0.0, 0.0, 0.22), root)
    b.add_body(add_ellipsoid("Body", (0.29, 0.19, 0.175), (-0.03, 0.0, 0.0), mat_fur, parent=torso))
    b.add_body(add_ellipsoid("Haunch", (0.19, 0.20, 0.18), (-0.17, 0.0, -0.01), mat_fur, parent=torso))
    # Silver broodmother ruff & spine ridges
    b.add_body(add_ellipsoid("Ruff", (0.16, 0.22, 0.19), (0.13, 0.0, 0.055), mat_ruff, parent=torso))
    for k in range(3):
        b.add_body(add_box(f"Spine{k}", (0.10, 0.05, 0.09), (0.02 - k * 0.11, 0.0, 0.165 - k * 0.015), mat_ruff, taper_top=(0.4, 0.4), bevel=0.01, parent=torso))

    head = make_empty("Head", (0.25, 0.0, 0.05), torso)
    b.add_body(add_ellipsoid("Skull", (0.15, 0.125, 0.11), (0.02, 0.0, 0.0), mat_fur, parent=head))
    b.add_body(add_cylinder("Snout", 0.09, 0.032, 0.16, (0.165, 0.0, -0.025), mat_fur, segments=8, rot_deg=(0.0, 96.0, 0.0), parent=head))
    b.add_body(add_ellipsoid("Nose", (0.034, 0.034, 0.030), (0.25, 0.0, -0.032), mat_pink, subdivisions=1, parent=head))
    b.add_body(add_ellipsoid("EarL", (0.04, 0.068, 0.075), (-0.01, 0.10, 0.10), mat_pink, subdivisions=1, rot_deg=(-20.0, -15.0, 12.0), parent=head))
    b.add_body(add_ellipsoid("EarR", (0.04, 0.068, 0.075), (-0.01, -0.10, 0.10), mat_pink, subdivisions=1, rot_deg=(20.0, -15.0, -12.0), parent=head))
    b.add_emissive(add_ellipsoid("EyeR", (0.030, 0.030, 0.030), (0.11, -0.09, 0.028), mat_eye, subdivisions=1, parent=head))
    b.add_emissive(add_ellipsoid("EyeL", (0.026, 0.026, 0.026), (0.11, 0.09, 0.028), mat_eye, subdivisions=1, parent=head))

    # Whip tail
    tail_a = b.add_body(add_cylinder("TailA", 0.046, 0.030, 0.22, (-0.34, 0.02, -0.02), mat_pink, segments=7, rot_deg=(0.0, -102.0, 14.0), parent=torso))
    tail_b = b.add_body(add_cylinder("TailB", 0.030, 0.014, 0.20, (-0.50, 0.07, 0.02), mat_pink, segments=6, rot_deg=(0.0, -72.0, 28.0), parent=torso))

    legs = []
    for name, lx, ly in [("FL", 0.14, 0.12), ("FR", 0.14, -0.12), ("BL", -0.16, 0.14), ("BR", -0.16, -0.14)]:
        legs.append(b.add_body(add_box(f"Leg_{name}", (0.085, 0.072, 0.14), (lx, ly, -0.155), mat_fur, bevel=0.016, parent=torso)))

    target = out_dir / "boss_matriarch"
    for f, (bob, stride, tw) in enumerate([(0.0, 0.068, 0.04), (0.032, 0.0, -0.03), (0.0, -0.068, -0.04), (0.032, 0.0, 0.03)]):
        torso.location = (0.0, 0.0, 0.22 + bob)
        legs[0].location.x = 0.14 + stride
        legs[1].location.x = 0.14 - stride
        legs[2].location.x = -0.16 - stride
        legs[3].location.x = -0.16 + stride
        tail_a.location.y = 0.02 + tw * 0.5
        tail_b.location.y = 0.07 + tw
        b.render_frame(target, f, f"move{f}")


def render_gatekeeper(out_dir: Path) -> None:
    """72x80 towering ancient stone colossus boss with moss pauldrons & glowing ember core."""
    setup_iso_scene(72, 80, pivot_y=70)
    b = PassBucket(make_holdout())

    mat_stone = mat_stone_warm()
    mat_dark = mat_stone_dark()
    mat_m = mat_moss()
    mat_ember_mid = make_flat_emissive("GkEmberMid", (232, 128, 38))
    mat_ember_hot = make_flat_emissive("GkEmberHot", (254, 212, 88))

    b.add_shadow(make_shadow_ellipse(0.48, 0.34, make_shadow(), (0.02, -0.02, 0.006)))
    root = make_empty("GkRoot")
    root.rotation_euler = (0.0, 0.0, math.radians(15.0))

    pelvis = make_empty("Pelvis", (0.0, 0.0, 0.56), root)
    b.add_body(add_box("Waist", (0.34, 0.42, 0.18), (0.0, 0.0, 0.0), mat_dark, bevel=0.015, parent=pelvis))
    b.add_emissive(add_box("CoreCrackLow", (0.06, 0.14, 0.12), (0.16, 0.0, 0.04), mat_ember_mid, parent=pelvis))

    leg_l = make_empty("LegL", (0.0, 0.18, -0.04), pelvis)
    leg_r = make_empty("LegR", (0.0, -0.18, -0.04), pelvis)
    for leg in (leg_l, leg_r):
        b.add_body(add_box("Thigh", (0.20, 0.20, 0.26), (0.0, 0.0, -0.15), mat_stone, bevel=0.015, parent=leg))
        b.add_body(add_box("Shin", (0.24, 0.23, 0.28), (0.02, 0.0, -0.38), mat_stone, taper_top=(0.86, 0.86), bevel=0.015, parent=leg))

    torso = make_empty("Torso", (0.0, 0.0, 0.10), pelvis)
    b.add_body(add_box("Chest", (0.44, 0.62, 0.48), (0.0, 0.0, 0.26), mat_stone, taper_top=(1.08, 1.12), bevel=0.024, parent=torso))
    b.add_body(add_box("BreastPlate", (0.10, 0.38, 0.30), (0.21, 0.0, 0.29), mat_stone, bevel=0.015, parent=torso))
    # Glowing core heart fissure
    b.add_emissive(add_box("CoreGlowOuter", (0.05, 0.18, 0.16), (0.255, 0.0, 0.28), mat_ember_mid, bevel=0.008, parent=torso))
    b.add_emissive(add_box("CoreGlowInner", (0.055, 0.09, 0.10), (0.265, 0.0, 0.29), mat_ember_hot, bevel=0.005, parent=torso))

    # Moss-draped monolithic slab pauldrons
    for side, sy in [("L", 1.0), ("R", -1.0)]:
        b.add_body(add_box(f"Pauldron_{side}", (0.34, 0.26, 0.26), (0.0, sy * 0.40, 0.44), mat_stone, taper_top=(0.85, 0.85), bevel=0.02, parent=torso))
        b.add_body(add_box(f"Moss_{side}", (0.28, 0.22, 0.08), (0.0, sy * 0.40, 0.565), mat_m, bevel=0.014, parent=torso))

    # Crowned carved stone head
    b.add_body(add_box("Head", (0.26, 0.28, 0.24), (0.04, 0.0, 0.62), mat_stone, bevel=0.018, parent=torso))
    b.add_body(add_box("Brow", (0.29, 0.30, 0.065), (0.06, 0.0, 0.72), mat_dark, bevel=0.01, parent=torso))
    b.add_body(add_box("CrownL", (0.09, 0.08, 0.10), (0.04, 0.10, 0.78), mat_stone, taper_top=(0.6, 0.6), parent=torso))
    b.add_body(add_box("CrownR", (0.09, 0.08, 0.10), (0.04, -0.10, 0.78), mat_stone, taper_top=(0.6, 0.6), parent=torso))
    b.add_body(add_box("CrownC", (0.10, 0.09, 0.13), (0.06, 0.0, 0.80), mat_stone, taper_top=(0.5, 0.5), parent=torso))
    b.add_emissive(add_box("VisorGlow", (0.05, 0.18, 0.048), (0.165, 0.0, 0.64), mat_ember_hot, parent=torso))

    # Heavy columnar arms & stone fists
    arm_l = make_empty("ArmL", (0.0, 0.44, 0.38), torso)
    arm_r = make_empty("ArmR", (0.0, -0.44, 0.38), torso)
    for arm in (arm_l, arm_r):
        b.add_body(add_box("UpperArm", (0.20, 0.19, 0.28), (0.0, 0.0, -0.16), mat_dark, bevel=0.014, parent=arm))
        b.add_body(add_box("Forearm", (0.25, 0.24, 0.34), (0.05, 0.0, -0.42), mat_stone, bevel=0.018, parent=arm))
        b.add_emissive(add_box("WristCrack", (0.04, 0.16, 0.04), (0.16, 0.0, -0.40), mat_ember_mid, parent=arm))

    target = out_dir / "boss_gatekeeper"
    for f, (bob, swing) in enumerate([(0.0, 0.09), (0.03, 0.0), (0.0, -0.09), (0.03, 0.0)]):
        pelvis.location = (0.0, 0.0, 0.56 + bob)
        leg_l.location.x = swing * 0.9
        leg_r.location.x = -swing * 0.9
        arm_l.location.x = -swing * 1.1
        arm_r.location.x = swing * 1.1
        b.render_frame(target, f, f"move{f}")


def render_gate(out_dir: Path, opened: bool) -> None:
    """96x96 monumental 2:1 angled weathered stone Descent Gate (sealed 2f pulsing seal, open 1f breached stairs)."""
    setup_iso_scene(96, 96, pivot_y=74)
    b = PassBucket(make_holdout())

    mat_stone = mat_stone_warm()
    mat_dark = mat_stone_dark()
    mat_ir = mat_iron()
    mat_br = mat_brass()
    mat_m = mat_moss()
    mat_ember_mid = make_flat_emissive("GateEmberMid", (228, 114, 34))
    mat_ember_hot = make_flat_emissive("GateEmberHot", (254, 214, 96))
    mat_abyss = make_toon("Abyss", [(0.0, (10, 10, 16)), (1.0, (14, 14, 22))])

    b.add_shadow(make_shadow_ellipse(0.86, 0.42, make_shadow(), (0.04, -0.06, 0.006)))

    # Stone foundation plinth & threshold
    b.add_body(add_box("Threshold", (1.68, 0.58, 0.14), (0.0, 0.0, 0.07), mat_stone, bevel=0.018))
    b.add_body(add_box("StepFront", (1.42, 0.24, 0.08), (0.0, -0.34, 0.04), mat_stone, bevel=0.012))

    # Massive side pillars
    for side, sx in [("L", -0.62), ("R", 0.62)]:
        b.add_body(add_box(f"Pillar_{side}", (0.38, 0.46, 1.06), (sx, 0.02, 0.66), mat_stone, bevel=0.02))
        b.add_body(add_box(f"PillarBase_{side}", (0.46, 0.52, 0.16), (sx, 0.02, 0.20), mat_dark, bevel=0.015))
        b.add_body(add_box(f"PillarCap_{side}", (0.46, 0.54, 0.12), (sx, 0.02, 1.22), mat_stone, bevel=0.015))

    # Heavy lintel & stepped keystone arch
    b.add_body(add_box("Lintel", (1.66, 0.52, 0.22), (0.0, 0.02, 1.36), mat_stone, bevel=0.02))
    b.add_body(add_box("ArchCrown", (1.16, 0.48, 0.16), (0.0, 0.02, 1.54), mat_stone, taper_top=(0.76, 0.92), bevel=0.018))
    b.add_body(add_box("Keystone", (0.28, 0.54, 0.30), (0.0, 0.01, 1.44), mat_stone, taper_top=(0.82, 1.0), bevel=0.016))
    b.add_body(add_box("MossL", (0.32, 0.16, 0.08), (-0.54, -0.22, 1.48), mat_m, bevel=0.014))
    b.add_body(add_box("MossR", (0.22, 0.14, 0.08), (0.58, -0.20, 0.92), mat_m, bevel=0.012))

    if not opened:
        # Riveted iron double doors
        b.add_body(add_box("DoorL", (0.43, 0.12, 1.02), (-0.225, 0.02, 0.65), mat_ir, bevel=0.01))
        b.add_body(add_box("DoorR", (0.43, 0.12, 1.02), (0.225, 0.02, 0.65), mat_ir, bevel=0.01))
        b.add_body(add_box("Seam", (0.05, 0.14, 1.02), (0.0, 0.01, 0.65), mat_dark))
        for rz in (0.34, 0.64, 0.94):
            b.add_body(add_box(f"Band_{rz}", (0.86, 0.15, 0.06), (0.0, 0.01, rz), mat_br, bevel=0.006))
            for rx in (-0.34, -0.14, 0.14, 0.34):
                b.add_body(add_box(f"Rivet_{rz}_{rx}", (0.05, 0.18, 0.05), (rx, 0.01, rz), mat_br))

        # Pulsing molten ember rune seal
        seal_outer = b.add_emissive(add_ellipsoid("SealOuter", (0.19, 0.05, 0.24), (0.0, -0.05, 0.66), mat_ember_mid, subdivisions=1))
        seal_inner = b.add_emissive(add_ellipsoid("SealInner", (0.10, 0.055, 0.14), (0.0, -0.06, 0.66), mat_ember_hot, subdivisions=1))
        key_glow = b.add_emissive(add_box("KeyRune", (0.08, 0.05, 0.16), (0.0, -0.265, 1.44), mat_ember_mid))

        target = out_dir / "prop_gate_sealed"
        for f, scale in enumerate([1.0, 1.18]):
            seal_outer.scale = (scale, 1.0, scale)
            seal_inner.scale = (scale, 1.0, scale)
            key_glow.scale = (1.0, 1.0, scale)
            b.render_frame(target, f, f"idle{f}")
    else:
        # Abyssal opening with descending stone stairs & wrenched iron door swung wide left
        b.add_body(add_box("AbyssBack", (0.88, 0.10, 1.06), (0.0, 0.16, 0.66), mat_abyss))
        for s in range(4):
            b.add_body(add_box(f"Stair{s}", (0.84 - s * 0.10, 0.14, 0.09), (0.0, 0.04 + s * 0.02, 0.20 + s * 0.09), mat_stone if s % 2 == 0 else mat_dark, bevel=0.008))
        # Left door swung open outward
        b.add_body(add_box("DoorOpenL", (0.42, 0.10, 0.98), (-0.54, -0.26, 0.64), mat_ir, bevel=0.01, rot_deg=(0.0, 0.0, -68.0)))
        b.add_body(add_box("DoorOpenBand", (0.40, 0.13, 0.06), (-0.54, -0.26, 0.72), mat_br, rot_deg=(0.0, 0.0, -68.0)))
        # Faint glowing threshold rune embers
        b.add_emissive(add_box("RuneL", (0.12, 0.08, 0.04), (-0.30, -0.18, 0.15), mat_ember_mid))
        b.add_emissive(add_box("RuneR", (0.12, 0.08, 0.04), (0.30, -0.18, 0.15), mat_ember_hot))

        target = out_dir / "prop_gate_open"
        b.render_frame(target, 0, "idle0")


def main() -> int:
    args = parse_args()
    out_dir: Path = args.out_dir
    out_dir.mkdir(parents=True, exist_ok=True)
    render_burrow_rat(out_dir)
    render_stone_beetle(out_dir)
    render_cave_spinner(out_dir)
    render_matriarch(out_dir)
    render_gatekeeper(out_dir)
    render_gate(out_dir, opened=False)
    render_gate(out_dir, opened=True)
    print(f"BLENDER_WAVE1_OK: rendered 7 creature/boss/gate hero assets -> {out_dir}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
