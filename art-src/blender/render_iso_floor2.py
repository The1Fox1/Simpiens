#!/usr/bin/env python3
"""Headless Blender 5.2 LTS Renderer - Epic 12 D3.4: Floor 2 ("The Sunken Galleries") Hero Assets.

Renders 10 offline Lane B ($0 spend) assets aligned with hearthlight.gpl and Tactics Ogre 64x32 scale:
  World sprites (shadow + body + emissive passes, 2:1 orthographic isometric):
    1. creature_crypt_stalker     (40x40, pivot=[20, 35], 4f move)
    2. creature_obsidian_golem    (48x52, pivot=[24, 46], 4f move)
    3. boss_warden_of_the_deep    (76x84, pivot=[38, 74], 4f move)
    4. node_darkstone             (44x42, pivot=[22, 34], 1f idle)
    5. node_pale_moss             (40x36, pivot=[20, 29], 1f idle)
  Creature portrait cards (48x48, body pass, perspective bust over sunken backdrop):
    6. card_crypt_stalker
    7. card_obsidian_golem
    8. card_warden_of_the_deep
  Widescreen cutscene backdrops (320x180, body pass, perspective diorama):
    9. backdrop_descent
   10. backdrop_victory
"""

from __future__ import annotations

import argparse
import math
import sys
from pathlib import Path
from typing import Tuple

sys.path.insert(0, str(Path(__file__).resolve().parent))

import bpy  # noqa: E402
from mathutils import Euler, Vector  # noqa: E402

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
    mat_stone_cool,
    mat_stone_dark,
    rgb_lin,
    setup_iso_scene,
)


def parse_args() -> argparse.Namespace:
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--out-dir", type=Path, required=True)
    return parser.parse_args(argv)


# --- Floor 2 Toon Materials ---
def mat_bone_pale() -> bpy.types.Material:
    return make_toon("BonePale", [(0.0, (78, 86, 102)), (0.34, (132, 144, 162)), (0.68, (186, 198, 212)), (0.88, (224, 232, 238))])


def mat_stalker_slate() -> bpy.types.Material:
    return make_toon("StalkerSlate", [(0.0, (28, 32, 46)), (0.36, (52, 60, 82)), (0.68, (82, 94, 124)), (0.88, (118, 134, 168))])


def mat_obsidian() -> bpy.types.Material:
    return make_toon("Obsidian", [(0.0, (34, 34, 52)), (0.30, (56, 54, 82)), (0.62, (92, 86, 126)), (0.86, (142, 134, 178))])


def mat_frost_plate() -> bpy.types.Material:
    return make_toon("FrostPlate", [(0.0, (46, 68, 96)), (0.35, (76, 114, 148)), (0.68, (124, 174, 206)), (0.88, (192, 226, 240))])


def mat_pale_moss_mat() -> bpy.types.Material:
    return make_toon("PaleMoss", [(0.0, (42, 74, 72)), (0.35, (74, 126, 118)), (0.68, (122, 186, 172)), (0.88, (176, 226, 214))])


def mat_darkstone_crystal() -> bpy.types.Material:
    return make_toon("DarkstoneCrystal", [(0.0, (34, 26, 56)), (0.34, (64, 48, 102)), (0.68, (108, 78, 160)), (0.88, (162, 128, 216))])


def mat_ice_glow() -> bpy.types.Material:
    return make_flat_emissive("IceGlow", (128, 226, 248))


def mat_violet_glow() -> bpy.types.Material:
    return make_flat_emissive("VioletGlow", (184, 118, 246))


def mat_gold_glow() -> bpy.types.Material:
    return make_flat_emissive("GoldGlow", (248, 206, 108))


# --- Geometry Builders (reused by world sprites & cards) ---
def build_crypt_stalker(b: PassBucket, include_shadow: bool = True):
    mat_b = mat_bone_pale()
    mat_s = mat_stalker_slate()
    mat_eye = mat_ice_glow()
    if include_shadow:
        b.add_shadow(make_shadow_ellipse(0.30, 0.18, make_shadow(), (0.01, 0.0, 0.005)))

    root = make_empty("StalkerRoot", (-0.06, -0.02, 0.0))
    root.rotation_euler = (0.0, 0.0, math.radians(18.0))
    torso = make_empty("Torso", (0.0, 0.0, 0.24), root)

    b.add_body(add_ellipsoid("Ribcage", (0.20, 0.14, 0.16), (-0.02, 0.0, 0.02), mat_b, subdivisions=2, parent=torso))
    b.add_body(add_ellipsoid("Hunch", (0.16, 0.15, 0.13), (-0.09, 0.0, 0.12), mat_s, subdivisions=2, parent=torso))
    b.add_body(add_box("Spine1", (0.08, 0.06, 0.14), (-0.14, 0.0, 0.20), mat_b, taper_top=(0.3, 0.3), rot_deg=(0.0, -32.0, 0.0), parent=torso))
    b.add_body(add_box("Spine2", (0.07, 0.05, 0.11), (-0.21, 0.0, 0.10), mat_b, taper_top=(0.3, 0.3), rot_deg=(0.0, -52.0, 0.0), parent=torso))
    b.add_body(add_ellipsoid("Pelvis", (0.13, 0.11, 0.09), (-0.14, 0.0, -0.09), mat_s, subdivisions=1, parent=torso))

    head = make_empty("Head", (0.16, 0.0, 0.08), torso)
    b.add_body(add_ellipsoid("Skull", (0.13, 0.10, 0.10), (0.02, 0.0, 0.0), mat_b, subdivisions=2, parent=head))
    b.add_body(add_box("Jaw", (0.10, 0.08, 0.06), (0.08, 0.0, -0.06), mat_b, taper_top=(0.6, 0.6), parent=head))
    b.add_body(add_box("CrestL", (0.12, 0.03, 0.05), (-0.04, 0.07, 0.07), mat_s, taper_top=(0.2, 0.2), rot_deg=(-18.0, -28.0, 0.0), parent=head))
    b.add_body(add_box("CrestR", (0.12, 0.03, 0.05), (-0.04, -0.07, 0.07), mat_s, taper_top=(0.2, 0.2), rot_deg=(18.0, -28.0, 0.0), parent=head))
    b.add_emissive(add_ellipsoid("EyeR", (0.028, 0.026, 0.026), (0.105, -0.062, 0.025), mat_eye, subdivisions=1, parent=head))
    b.add_emissive(add_ellipsoid("EyeL", (0.026, 0.024, 0.024), (0.105, 0.062, 0.025), mat_eye, subdivisions=1, parent=head))

    # Scythe arms
    arm_l = make_empty("ArmL", (0.09, 0.15, 0.02), torso)
    arm_r = make_empty("ArmR", (0.09, -0.15, 0.02), torso)
    for arm, sign in [(arm_l, 1.0), (arm_r, -1.0)]:
        b.add_body(add_cylinder("Upper", 0.042, 0.032, 0.18, (0.06, sign * 0.03, -0.04), mat_s, segments=6, rot_deg=(0.0, 62.0, 0.0), parent=arm))
        b.add_body(add_box("Scythe", (0.20, 0.028, 0.065), (0.18, sign * 0.04, -0.08), mat_b, taper_top=(0.18, 0.5), rot_deg=(0.0, 26.0, 0.0), parent=arm))

    # Hind legs
    leg_l = b.add_body(add_cylinder("LegL", 0.05, 0.035, 0.22, (-0.12, 0.10, -0.14), mat_s, segments=6, rot_deg=(0.0, 12.0, 0.0), parent=torso))
    leg_r = b.add_body(add_cylinder("LegR", 0.05, 0.035, 0.22, (-0.12, -0.10, -0.14), mat_s, segments=6, rot_deg=(0.0, -12.0, 0.0), parent=torso))
    return torso, arm_l, arm_r, leg_l, leg_r


def build_obsidian_golem(b: PassBucket, include_shadow: bool = True):
    mat_obs = mat_obsidian()
    mat_st = mat_stone_cool()
    mat_glow = mat_violet_glow()
    if include_shadow:
        b.add_shadow(make_shadow_ellipse(0.36, 0.24, make_shadow(), (0.01, 0.0, 0.005)))

    root = make_empty("GolemRoot")
    root.rotation_euler = (0.0, 0.0, math.radians(16.0))
    body = make_empty("GolemBody", (0.0, 0.0, 0.34), root)

    b.add_body(add_box("Chest", (0.38, 0.42, 0.34), (0.0, 0.0, 0.06), mat_obs, taper_top=(1.18, 1.15), bevel=0.045, parent=body))
    b.add_body(add_box("Waist", (0.24, 0.28, 0.14), (-0.01, 0.0, -0.15), mat_st, bevel=0.02, parent=body))
    b.add_body(add_box("ShoulderL", (0.22, 0.20, 0.22), (0.02, 0.27, 0.15), mat_obs, taper_top=(0.8, 0.8), bevel=0.035, rot_deg=(-12.0, 0.0, 0.0), parent=body))
    b.add_body(add_box("ShoulderR", (0.22, 0.20, 0.22), (0.02, -0.27, 0.15), mat_obs, taper_top=(0.8, 0.8), bevel=0.035, rot_deg=(12.0, 0.0, 0.0), parent=body))
    # Glowing core rune & seams (both front +X and right -Y side so emissive pops in iso SE view)
    b.add_emissive(add_ellipsoid("Core", (0.075, 0.11, 0.11), (0.20, -0.02, 0.06), mat_glow, subdivisions=1, parent=body))
    b.add_emissive(add_box("SeamL", (0.055, 0.045, 0.18), (0.20, 0.14, 0.10), mat_glow, rot_deg=(0.0, 0.0, 12.0), parent=body))
    b.add_emissive(add_box("SeamR", (0.055, 0.045, 0.18), (0.20, -0.14, 0.10), mat_glow, rot_deg=(0.0, 0.0, -12.0), parent=body))
    b.add_emissive(add_box("SideRune", (0.14, 0.04, 0.06), (0.02, -0.22, 0.06), mat_glow, parent=body))

    # Recessed monolith head
    b.add_body(add_box("Head", (0.20, 0.22, 0.18), (0.06, 0.0, 0.27), mat_obs, taper_top=(0.78, 0.82), bevel=0.025, parent=body))
    b.add_emissive(add_box("Visor", (0.05, 0.15, 0.048), (0.165, 0.0, 0.28), mat_glow, parent=body))

    # Heavy slab arms
    arm_l = b.add_body(add_box("ArmL", (0.18, 0.17, 0.34), (0.06, 0.31, -0.04), mat_obs, taper_top=(0.82, 0.82), bevel=0.03, parent=body))
    arm_r = b.add_body(add_box("ArmR", (0.18, 0.17, 0.34), (0.06, -0.31, -0.04), mat_obs, taper_top=(0.82, 0.82), bevel=0.03, parent=body))

    # Pillar legs
    leg_l = b.add_body(add_box("LegL", (0.16, 0.15, 0.22), (-0.01, 0.12, -0.24), mat_obs, bevel=0.025, parent=body))
    leg_r = b.add_body(add_box("LegR", (0.16, 0.15, 0.22), (-0.01, -0.12, -0.24), mat_obs, bevel=0.025, parent=body))
    return body, arm_l, arm_r, leg_l, leg_r


def build_warden(b: PassBucket, include_shadow: bool = True):
    mat_obs = mat_obsidian()
    mat_fr = mat_frost_plate()
    mat_ir = mat_iron()
    mat_br = mat_brass()
    mat_cyan = mat_ice_glow()
    mat_vio = mat_violet_glow()
    if include_shadow:
        b.add_shadow(make_shadow_ellipse(0.56, 0.38, make_shadow(), (0.02, 0.0, 0.006)))

    root = make_empty("WardenRoot")
    root.rotation_euler = (0.0, 0.0, math.radians(15.0))
    body = make_empty("WardenBody", (0.0, 0.0, 0.56), root)

    # Armored torso & frost pauldrons
    b.add_body(add_box("Cuirass", (0.50, 0.58, 0.54), (0.0, 0.0, 0.08), mat_obs, taper_top=(1.18, 1.20), bevel=0.055, parent=body))
    b.add_body(add_box("ChestPlate", (0.44, 0.44, 0.34), (0.10, 0.0, 0.12), mat_fr, bevel=0.035, parent=body))
    b.add_body(add_box("Mantle", (0.42, 0.68, 0.22), (-0.12, 0.0, 0.28), mat_obs, taper_top=(0.8, 0.9), bevel=0.03, parent=body))
    b.add_body(add_box("Belt", (0.42, 0.48, 0.10), (0.0, 0.0, -0.18), mat_br, bevel=0.015, parent=body))
    b.add_body(add_box("PauldronL", (0.30, 0.28, 0.28), (0.02, 0.38, 0.24), mat_fr, taper_top=(0.75, 0.72), bevel=0.04, rot_deg=(-18.0, 0.0, 0.0), parent=body))
    b.add_body(add_box("PauldronR", (0.30, 0.28, 0.28), (0.02, -0.38, 0.24), mat_fr, taper_top=(0.75, 0.72), bevel=0.04, rot_deg=(18.0, 0.0, 0.0), parent=body))
    b.add_body(add_box("Tasset", (0.28, 0.46, 0.24), (0.06, 0.0, -0.30), mat_fr, taper_top=(0.9, 1.05), bevel=0.02, parent=body))

    # Glowing chest core & shoulder runes
    b.add_emissive(add_ellipsoid("CoreGem", (0.07, 0.11, 0.12), (0.31, 0.0, 0.12), mat_cyan, subdivisions=1, parent=body))
    b.add_emissive(add_box("CoreRing", (0.035, 0.04, 0.22), (0.30, 0.16, 0.16), mat_vio, parent=body))
    b.add_emissive(add_box("CoreRingR", (0.035, 0.04, 0.22), (0.30, -0.16, 0.16), mat_vio, parent=body))

    # Crowned horned helm
    head = make_empty("HelmRoot", (0.06, 0.0, 0.44), body)
    b.add_body(add_box("Helm", (0.28, 0.28, 0.28), (0.0, 0.0, 0.0), mat_obs, taper_top=(0.82, 0.85), bevel=0.03, parent=head))
    b.add_body(add_box("CrownBand", (0.31, 0.31, 0.07), (0.0, 0.0, 0.10), mat_br, bevel=0.01, parent=head))
    b.add_body(add_box("HornL", (0.10, 0.09, 0.28), (-0.02, 0.18, 0.18), mat_fr, taper_top=(0.2, 0.2), rot_deg=(-28.0, -10.0, 0.0), parent=head))
    b.add_body(add_box("HornR", (0.10, 0.09, 0.28), (-0.02, -0.18, 0.18), mat_fr, taper_top=(0.2, 0.2), rot_deg=(28.0, -10.0, 0.0), parent=head))
    b.add_body(add_box("CrownSpike", (0.07, 0.07, 0.18), (0.08, 0.0, 0.20), mat_br, taper_top=(0.2, 0.2), parent=head))
    b.add_emissive(add_box("EyeSlit", (0.04, 0.19, 0.048), (0.145, 0.0, 0.01), mat_cyan, parent=head))

    # Arms + runed halberd
    arm_l = b.add_body(add_box("ArmL", (0.20, 0.20, 0.46), (0.06, 0.42, -0.02), mat_obs, bevel=0.03, parent=body))
    arm_r = make_empty("ArmR", (0.10, -0.42, 0.06), body)
    b.add_body(add_box("ArmRGauntlet", (0.20, 0.20, 0.44), (0.0, 0.0, -0.10), mat_obs, bevel=0.03, parent=arm_r))
    b.add_body(add_cylinder("Shaft", 0.042, 0.038, 1.12, (0.18, -0.06, 0.18), mat_ir, segments=8, rot_deg=(0.0, 14.0, 0.0), parent=arm_r))
    b.add_body(add_box("Blade", (0.28, 0.048, 0.36), (0.32, -0.06, 0.56), mat_fr, taper_top=(0.45, 0.7), bevel=0.01, rot_deg=(0.0, 14.0, 0.0), parent=arm_r))
    b.add_emissive(add_box("BladeRune", (0.06, 0.062, 0.20), (0.32, -0.06, 0.56), mat_cyan, rot_deg=(0.0, 14.0, 0.0), parent=arm_r))

    # Heavy greaves
    leg_l = b.add_body(add_box("LegL", (0.22, 0.20, 0.36), (-0.02, 0.17, -0.38), mat_obs, bevel=0.025, parent=body))
    leg_r = b.add_body(add_box("LegR", (0.22, 0.20, 0.36), (-0.02, -0.17, -0.38), mat_obs, bevel=0.025, parent=body))
    return body, arm_l, arm_r, leg_l, leg_r


# --- World Sprites ---
def render_crypt_stalker(out_dir: Path) -> None:
    setup_iso_scene(40, 40, pivot_y=35)
    b = PassBucket(make_holdout())
    torso, arm_l, arm_r, leg_l, leg_r = build_crypt_stalker(b)
    target = out_dir / "creature_crypt_stalker"
    for f, (bob, swing, stride) in enumerate([(0.0, 0.14, 0.04), (0.03, 0.0, 0.0), (0.0, -0.14, -0.04), (0.03, 0.0, 0.0)]):
        torso.location.z = 0.24 + bob
        arm_l.rotation_euler.y = swing
        arm_r.rotation_euler.y = -swing
        leg_l.location.x = -0.12 + stride
        leg_r.location.x = -0.12 - stride
        b.render_frame(target, f, f"move{f}")


def render_obsidian_golem(out_dir: Path) -> None:
    setup_iso_scene(48, 52, pivot_y=46)
    b = PassBucket(make_holdout())
    body, arm_l, arm_r, leg_l, leg_r = build_obsidian_golem(b)
    target = out_dir / "creature_obsidian_golem"
    for f, (bob, swing, stride) in enumerate([(0.0, 0.04, 0.04), (0.025, 0.0, 0.0), (0.0, -0.04, -0.04), (0.025, 0.0, 0.0)]):
        body.location.z = 0.34 + bob
        arm_l.location.z = -0.04 + swing
        arm_r.location.z = -0.04 - swing
        leg_l.location.x = -0.01 + stride
        leg_r.location.x = -0.01 - stride
        b.render_frame(target, f, f"move{f}")


def render_warden(out_dir: Path) -> None:
    setup_iso_scene(76, 84, pivot_y=74)
    b = PassBucket(make_holdout())
    body, arm_l, arm_r, leg_l, leg_r = build_warden(b)
    target = out_dir / "boss_warden_of_the_deep"
    for f, (bob, hrot, stride) in enumerate([(0.0, 0.08, 0.04), (0.03, 0.0, 0.0), (0.0, -0.08, -0.04), (0.03, 0.0, 0.0)]):
        body.location.z = 0.56 + bob
        arm_r.rotation_euler.y = hrot
        leg_l.location.x = -0.02 + stride
        leg_r.location.x = -0.02 - stride
        b.render_frame(target, f, f"move{f}")


def render_node_darkstone(out_dir: Path) -> None:
    setup_iso_scene(44, 42, pivot_y=34)
    b = PassBucket(make_holdout())
    mat_obs = mat_obsidian()
    mat_cr = mat_darkstone_crystal()
    mat_glow = mat_violet_glow()

    b.add_shadow(make_shadow_ellipse(0.36, 0.22, make_shadow(), (0.01, 0.0, 0.005)))
    b.add_body(add_box("BaseRock", (0.48, 0.42, 0.20), (0.0, 0.0, 0.09), mat_obs, taper_top=(0.82, 0.78), bevel=0.04))
    b.add_body(add_box("MainCrystal", (0.20, 0.18, 0.46), (-0.04, 0.02, 0.28), mat_cr, taper_top=(0.24, 0.24), bevel=0.015, rot_deg=(8.0, -10.0, 12.0)))
    b.add_body(add_box("SideCrystalA", (0.14, 0.14, 0.34), (0.14, -0.08, 0.20), mat_cr, taper_top=(0.22, 0.22), rot_deg=(-18.0, 14.0, -10.0)))
    b.add_body(add_box("SideCrystalB", (0.12, 0.12, 0.26), (-0.16, -0.10, 0.17), mat_obs, taper_top=(0.30, 0.30), rot_deg=(-14.0, -20.0, 8.0)))
    b.add_emissive(add_box("VeinA", (0.045, 0.045, 0.22), (0.02, 0.08, 0.30), mat_glow, rot_deg=(8.0, -10.0, 12.0)))
    b.add_emissive(add_box("VeinB", (0.04, 0.04, 0.14), (0.16, -0.02, 0.22), mat_glow, rot_deg=(-18.0, 14.0, -10.0)))
    b.render_frame(out_dir / "node_darkstone", 0, "idle0")


def render_node_pale_moss(out_dir: Path) -> None:
    setup_iso_scene(40, 36, pivot_y=29)
    b = PassBucket(make_holdout())
    mat_st = mat_stone_cool()
    mat_ms = mat_pale_moss_mat()
    mat_glow = mat_ice_glow()

    b.add_shadow(make_shadow_ellipse(0.32, 0.20, make_shadow(), (0.01, 0.0, 0.005)))
    b.add_body(add_box("StoneShelf", (0.44, 0.38, 0.16), (0.0, 0.0, 0.08), mat_st, taper_top=(0.86, 0.84), bevel=0.035))
    b.add_body(add_ellipsoid("MossCap", (0.24, 0.20, 0.12), (-0.02, 0.02, 0.18), mat_ms, subdivisions=2))
    b.add_body(add_ellipsoid("MossPuffA", (0.14, 0.12, 0.10), (0.14, -0.06, 0.15), mat_ms, subdivisions=1))
    b.add_body(add_ellipsoid("MossPuffB", (0.12, 0.11, 0.09), (-0.14, -0.08, 0.14), mat_ms, subdivisions=1))
    b.add_body(add_ellipsoid("CapTop", (0.11, 0.10, 0.08), (0.0, 0.06, 0.28), mat_ms, subdivisions=1))
    b.add_emissive(add_ellipsoid("SporeA", (0.032, 0.032, 0.032), (0.05, 0.12, 0.26), mat_glow, subdivisions=1))
    b.add_emissive(add_ellipsoid("SporeB", (0.026, 0.026, 0.026), (-0.08, -0.06, 0.22), mat_glow, subdivisions=1))
    b.render_frame(out_dir / "node_pale_moss", 0, "idle0")


# --- Perspective Portrait Cards & Cutscene Backdrops ---
def setup_persp_scene(width: int, height: int, bg_rgb: Tuple[int, int, int], cam_loc, cam_target, lens: float = 42.0) -> bpy.types.Scene:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = width
    scene.render.resolution_y = height
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = False
    scene.render.filter_size = 0.01
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    if hasattr(scene.eevee, "taa_render_samples"):
        scene.eevee.taa_render_samples = 1
    if hasattr(scene.eevee, "use_shadows"):
        scene.eevee.use_shadows = False

    world = bpy.data.worlds.new("CardWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = rgb_lin(*bg_rgb)
        bg.inputs["Strength"].default_value = 1.0

    cam_data = bpy.data.cameras.new("PerspCam")
    cam_data.type = "PERSP"
    cam_data.lens = lens
    cam = bpy.data.objects.new("PerspCam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.location = Vector(cam_loc)
    direction = Vector(cam_target) - cam.location
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    sun_data = bpy.data.lights.new("KeySun", type="SUN")
    sun_data.energy = 3.2
    sun = bpy.data.objects.new("KeySun", sun_data)
    scene.collection.objects.link(sun)
    sun.rotation_euler = Euler((math.radians(48.0), math.radians(-28.0), math.radians(-18.0)), "XYZ")
    return scene


def render_card(out_dir: Path, asset_id: str, builder, cam_loc, cam_target, bg_rgb: Tuple[int, int, int]) -> None:
    setup_persp_scene(48, 48, bg_rgb, cam_loc, cam_target, lens=50.0)
    b = PassBucket(make_holdout())
    builder(b, include_shadow=False)
    pdir = out_dir / asset_id / "body"
    pdir.mkdir(parents=True, exist_ok=True)
    bpy.context.scene.render.filepath = str(pdir / "f00_idle0.png")
    bpy.ops.render.render(write_still=True)


def render_backdrop_descent(out_dir: Path) -> None:
    scene = setup_persp_scene(320, 180, (18, 24, 38), (0.0, -5.8, 4.4), (0.0, 4.2, -0.8), lens=24.0)
    mat_st = mat_stone_cool()
    mat_dk = mat_stone_dark()
    mat_obs = mat_obsidian()
    mat_br = mat_brass()
    mat_warm = mat_gold_glow()
    mat_ice = mat_ice_glow()
    mat_vio = mat_violet_glow()

    # Descending carved stone staircase
    for i in range(9):
        add_box(f"Step{i}", (3.4, 0.9, 0.35), (0.0, -2.0 + i * 0.85, 1.0 - i * 0.32), mat_st, bevel=0.02)

    # Side vaulted pillars & arches framing the abyss
    for side in (-1.0, 1.0):
        for j in range(4):
            y = -1.2 + j * 2.6
            z = 1.6 - j * 0.25
            add_box(f"Pillar_{side}_{j}", (0.8, 0.8, 5.2), (side * 2.6, y, z), mat_dk, bevel=0.04)
            add_box(f"Cap_{side}_{j}", (1.1, 1.0, 0.4), (side * 2.6, y, z + 2.6), mat_st)
        add_box(f"ArchBeam_{side}", (3.2, 10.5, 0.6), (side * 1.4, 2.4, 4.0), mat_obs, rot_deg=(0.0, side * 18.0, 0.0))

    # Lanterns at the stair mouth (warm Hearthlight above, icy glow below)
    for side in (-1.0, 1.0):
        add_cylinder(f"LampPost_{side}", 0.08, 0.06, 1.5, (side * 2.0, -1.6, 1.8), mat_br, segments=6)
        add_ellipsoid(f"Lantern_{side}", (0.22, 0.22, 0.26), (side * 2.0, -1.6, 2.6), mat_warm, subdivisions=1)

    # Distant glowing Darkstone & Frost formations in the Sunken Galleries
    add_box("FarCrystalL", (0.8, 0.8, 2.6), (-1.8, 6.2, -0.8), mat_ice, taper_top=(0.2, 0.2), rot_deg=(0.0, 12.0, 0.0))
    add_box("FarCrystalR", (0.9, 0.9, 3.0), (1.9, 6.8, -0.9), mat_vio, taper_top=(0.2, 0.2), rot_deg=(0.0, -14.0, 0.0))
    add_box("FarArch", (7.5, 0.8, 5.2), (0.0, 8.2, 0.8), mat_obs)

    pdir = out_dir / "backdrop_descent" / "body"
    pdir.mkdir(parents=True, exist_ok=True)
    scene.render.filepath = str(pdir / "f00_idle0.png")
    bpy.ops.render.render(write_still=True)


def render_backdrop_victory(out_dir: Path) -> None:
    scene = setup_persp_scene(320, 180, (24, 34, 54), (0.0, -6.5, 1.8), (0.0, 4.0, 1.3), lens=26.0)
    mat_st = mat_stone_cool()
    mat_fr = mat_frost_plate()
    mat_obs = mat_obsidian()
    mat_br = mat_brass()
    mat_gold = mat_gold_glow()
    mat_ice = mat_ice_glow()

    # Sanctum dais & grand floor
    add_box("Floor", (12.0, 14.0, 0.4), (0.0, 2.0, -0.2), mat_obs)
    add_box("Dais1", (5.4, 4.4, 0.35), (0.0, 3.0, 0.18), mat_st, bevel=0.03)
    add_box("Dais2", (3.6, 2.8, 0.35), (0.0, 3.2, 0.50), mat_fr, bevel=0.03)

    # Tall triumphant pillars flanking the conquered gate
    for side in (-1.0, 1.0):
        for j in range(3):
            y = -0.8 + j * 2.9
            add_box(f"Col_{side}_{j}", (0.75, 0.75, 5.8), (side * 3.1, y, 2.8), mat_st, bevel=0.04)
            add_box(f"Band_{side}_{j}", (0.90, 0.90, 0.24), (side * 3.1, y, 1.4), mat_br)
            add_ellipsoid(f"Brazier_{side}_{j}", (0.20, 0.20, 0.24), (side * 2.2, y, 0.85), mat_gold, subdivisions=1)

    # Broken archway glowing with golden & frost light rays
    add_box("GateL", (0.9, 0.9, 4.2), (-1.4, 5.6, 2.1), mat_obs, bevel=0.04)
    add_box("GateR", (0.9, 0.9, 4.2), (1.4, 5.6, 2.1), mat_obs, bevel=0.04)
    add_box("GateTop", (4.0, 1.0, 0.8), (0.0, 5.6, 4.3), mat_br, bevel=0.04)
    add_box("PortalLight", (2.0, 0.2, 3.6), (0.0, 5.8, 2.0), mat_gold)
    add_box("SunBeamL", (0.45, 0.2, 4.0), (-0.75, 4.4, 2.1), mat_ice, rot_deg=(12.0, 16.0, 0.0))
    add_box("SunBeamR", (0.45, 0.2, 4.0), (0.75, 4.4, 2.1), mat_ice, rot_deg=(12.0, -16.0, 0.0))

    # Fallen runic crest on the dais
    add_box("FallenCrest", (1.2, 0.6, 0.16), (0.0, 2.6, 0.78), mat_br, rot_deg=(8.0, 0.0, 22.0))

    pdir = out_dir / "backdrop_victory" / "body"
    pdir.mkdir(parents=True, exist_ok=True)
    scene.render.filepath = str(pdir / "f00_idle0.png")
    bpy.ops.render.render(write_still=True)


def main() -> None:
    args = parse_args()
    out_dir = args.out_dir
    out_dir.mkdir(parents=True, exist_ok=True)

    render_crypt_stalker(out_dir)
    render_obsidian_golem(out_dir)
    render_warden(out_dir)
    render_node_darkstone(out_dir)
    render_node_pale_moss(out_dir)

    render_card(out_dir, "card_crypt_stalker", build_crypt_stalker, (0.95, 0.65, 0.42), (0.02, 0.0, 0.28), (22, 26, 40))
    render_card(out_dir, "card_obsidian_golem", build_obsidian_golem, (1.18, 0.78, 0.68), (0.04, 0.0, 0.46), (26, 22, 42))
    render_card(out_dir, "card_warden_of_the_deep", build_warden, (1.68, 0.96, 1.06), (0.06, 0.0, 0.76), (20, 28, 46))

    render_backdrop_descent(out_dir)
    render_backdrop_victory(out_dir)
    print(f"Rendered 10 Epic 12 Floor 2 assets to {out_dir}")


if __name__ == "__main__":
    main()
