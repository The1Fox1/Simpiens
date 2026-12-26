#!/usr/bin/env python3
"""Headless Blender 5.2 LTS Lane B Rig Renderer — Full Tactics Ogre 32x48 11-Layer Modular Crawler (Epic ART Plan 3, ART-3A).

Builds a deterministic parametric low-poly Tactics Ogre-proportioned adventurer rig with 11 Holdout-occluded
modular paper-doll layers and saves art-src/blender/crawler_rig.blend:
  - shadow         (ground contact shadow)
  - body           (neutral skin head/neck/hands + dark leather boots; tinted by LookPalettes.SkinOf)
  - trousers       (neutral leg trousers; tinted by LookPalettes.SecondaryOf)
  - tunic          (flared Tactics Ogre surcoat + shoulder mantle + belt; tinted by LookPalettes.PrimaryOf)
  - hair_short     (cropped adventurer hair; tinted by LookPalettes.HairOf)
  - hair_long      (longer tousled hair; tinted by LookPalettes.HairOf)
  - tabard         (guild surcoat tabard & gold emblem over tunic)
  - helm_iron      (neutral-steel bevelled kettle-helm + brass band + nasal guard; tinted by Worn.Head)
  - armour_coat    (neutral pauldrons & breastplate cuirass/coat; tinted by Worn.Body)
  - tool_pickaxe   (oak + steel delver pickaxe)
  - weapon_blade   (neutral-steel sword + buckler; tinted by Worn.Hand melee)
  - weapon_bow     (oak recurve shortbow + arrow; for Worn.Hand ranged)

Renders 28 orthographic 2:1 isometric frames per layer (14 SE front-right + 14 NE back-right):
  idle (2f), walk (4f), work (4f), seated (1f), sleep (2f), collapsed (1f).
"""

from __future__ import annotations

import argparse
import math
import sys
from pathlib import Path
from typing import Dict, List, Tuple

import bmesh
import bpy
from mathutils import Euler, Vector

PX_WORLD = math.sqrt(2.0) / 64.0
CANVAS_W = 32
CANVAS_H = 48
PIVOT_X = 16
PIVOT_Y = 44


def parse_args() -> argparse.Namespace:
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--out-dir", type=Path, required=True)
    parser.add_argument("--save-blend", type=Path, default=None)
    return parser.parse_args(argv)


def clear_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def srgb_to_linear(c: float) -> float:
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def rgb_lin(r: int, g: int, b: int) -> Tuple[float, float, float, float]:
    return (srgb_to_linear(r / 255.0), srgb_to_linear(g / 255.0), srgb_to_linear(b / 255.0), 1.0)


def make_toon_material(name: str, stops: List[Tuple[float, Tuple[int, int, int]]]) -> bpy.types.Material:
    mat = bpy.data.materials.new(name)
    nt = mat.node_tree
    nt.nodes.clear()
    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    diff.inputs["Color"].default_value = (1.0, 1.0, 1.0, 1.0)
    s2r = nt.nodes.new("ShaderNodeShaderToRGB")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = "CONSTANT"
    elems = ramp.color_ramp.elements
    while len(elems) > 1:
        elems.remove(elems[-1])
    elems[0].position = stops[0][0]
    elems[0].color = rgb_lin(*stops[0][1])
    for pos, rgb in stops[1:]:
        e = elems.new(pos)
        e.color = rgb_lin(*rgb)
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Strength"].default_value = 1.0
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(diff.outputs["BSDF"], s2r.inputs["Shader"])
    nt.links.new(s2r.outputs["Color"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], em.inputs["Color"])
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    return mat


def make_holdout_material() -> bpy.types.Material:
    mat = bpy.data.materials.new("Mat_Holdout")
    nt = mat.node_tree
    nt.nodes.clear()
    h = nt.nodes.new("ShaderNodeHoldout")
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(h.outputs["Holdout"], out.inputs["Surface"])
    return mat


def make_shadow_material() -> bpy.types.Material:
    mat = bpy.data.materials.new("Mat_ContactShadow")
    nt = mat.node_tree
    nt.nodes.clear()
    transp = nt.nodes.new("ShaderNodeBsdfTransparent")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = rgb_lin(20, 18, 22)
    mix = nt.nodes.new("ShaderNodeMixShader")
    mix.inputs["Fac"].default_value = 0.48
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(transp.outputs["BSDF"], mix.inputs[1])
    nt.links.new(em.outputs["Emission"], mix.inputs[2])
    nt.links.new(mix.outputs["Shader"], out.inputs["Surface"])
    if hasattr(mat, "blend_method"):
        mat.blend_method = "BLEND"
    return mat


def create_box(
    name: str,
    size: Tuple[float, float, float],
    offset: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    taper_top: Tuple[float, float] = (1.0, 1.0),
    taper_bot: Tuple[float, float] = (1.0, 1.0),
    bevel: float = 0.0,
    material: bpy.types.Material | None = None,
) -> bpy.types.Object:
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    sx, sy, sz = size
    ox, oy, oz = offset
    for v in bm.verts:
        tx, ty = taper_top if v.co.z > 0 else taper_bot
        v.co.x = v.co.x * sx * tx + ox
        v.co.y = v.co.y * sy * ty + oy
        v.co.z = v.co.z * sz + oz
    if bevel > 0.0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if material:
        obj.data.materials.append(material)
    return obj


def create_cylinder(
    name: str,
    radius_top: float,
    radius_bot: float,
    depth: float,
    segments: int = 8,
    offset: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    material: bpy.types.Material | None = None,
) -> bpy.types.Object:
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cone(
        bm, cap_ends=True, cap_tris=False, segments=segments,
        radius1=radius_bot, radius2=radius_top, depth=depth,
    )
    ox, oy, oz = offset
    for v in bm.verts:
        v.co.x += ox
        v.co.y += oy
        v.co.z += oz
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if material:
        obj.data.materials.append(material)
    return obj


def create_empty(name: str, location: Tuple[float, float, float], parent: bpy.types.Object | None = None) -> bpy.types.Object:
    emp = bpy.data.objects.new(name, None)
    emp.location = location
    bpy.context.scene.collection.objects.link(emp)
    if parent:
        emp.parent = parent
    return emp


def setup_scene_and_camera() -> bpy.types.Object:
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = CANVAS_W
    scene.render.resolution_y = CANVAS_H
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.filter_size = 0.01
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "8"
    if hasattr(scene.eevee, "taa_render_samples"):
        scene.eevee.taa_render_samples = 1
    if hasattr(scene.eevee, "use_shadows"):
        scene.eevee.use_shadows = False

    world = bpy.data.worlds.new("SimpiensWorld")
    scene.world = world
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.04, 0.04, 0.05, 1.0)
        bg.inputs["Strength"].default_value = 0.2

    cam_data = bpy.data.cameras.new("IsoCam")
    cam_data.type = "ORTHO"
    cam_data.sensor_fit = "HORIZONTAL"
    cam_data.ortho_scale = CANVAS_W * PX_WORLD
    cam_data.clip_start = 0.1
    cam_data.clip_end = 100.0
    cam = bpy.data.objects.new("IsoCam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam

    rot = Euler((math.radians(60.0), 0.0, math.radians(45.0)), "XYZ")
    cam.rotation_euler = rot
    forward = rot.to_matrix() @ Vector((0.0, 0.0, -1.0))
    up = rot.to_matrix() @ Vector((0.0, 1.0, 0.0))
    shift_px = (PIVOT_Y + 0.5) - (CANVAS_H * 0.5)
    target = up * (shift_px * PX_WORLD)
    cam.location = target - forward * 10.0

    sun_data = bpy.data.lights.new("HearthKeySun", type="SUN")
    sun_data.energy = 3.2
    sun = bpy.data.objects.new("HearthKeySun", sun_data)
    scene.collection.objects.link(sun)
    sun.rotation_euler = Euler((math.radians(42.0), math.radians(-18.0), math.radians(15.0)), "XYZ")

    fill_data = bpy.data.lights.new("SlateFillSun", type="SUN")
    fill_data.energy = 0.45
    fill = bpy.data.objects.new("SlateFillSun", fill_data)
    scene.collection.objects.link(fill)
    fill.rotation_euler = Euler((math.radians(65.0), math.radians(25.0), math.radians(-145.0)), "XYZ")
    return cam


def build_rig() -> Tuple[Dict[str, bpy.types.Object], Dict[str, List[bpy.types.Object]], Dict[bpy.types.Object, bpy.types.Material]]:
    # Neutral paper-doll tint ramps (indices 51..56 of hearthlight.gpl) for zero-shader in-engine DrawItem.Tint
    mat_neutral_skin = make_toon_material(
        "Mat_NeutralBody",
        [(0.00, (160, 158, 156)), (0.28, (194, 192, 190)), (0.54, (222, 220, 218)), (0.80, (242, 240, 238))],
    )
    mat_neutral_cloth = make_toon_material(
        "Mat_NeutralCloth",
        [(0.00, (128, 126, 124)), (0.24, (160, 158, 156)), (0.50, (222, 220, 218)), (0.78, (255, 255, 255))],
    )
    mat_neutral_metal = make_toon_material(
        "Mat_NeutralMetal",
        [(0.00, (128, 126, 124)), (0.26, (160, 158, 156)), (0.54, (222, 220, 218)), (0.82, (255, 255, 255))],
    )
    mat_boots = make_toon_material(
        "Mat_Boots",
        [(0.00, (54, 36, 22)), (0.35, (82, 54, 32)), (0.72, (114, 76, 44))],
    )
    mat_belt = make_toon_material(
        "Mat_LeatherBelt",
        [(0.00, (54, 36, 22)), (0.42, (82, 54, 32)), (0.78, (176, 132, 46))],
    )
    mat_steel = make_toon_material(
        "Mat_ForgedSteel",
        [(0.00, (48, 54, 64)), (0.28, (76, 84, 98)), (0.56, (112, 122, 138)), (0.78, (156, 168, 184)), (0.92, (204, 214, 226))],
    )
    mat_brass = make_toon_material(
        "Mat_BrassTrim",
        [(0.00, (114, 76, 44)), (0.45, (176, 132, 46)), (0.82, (248, 184, 62))],
    )
    mat_oak = make_toon_material(
        "Mat_OakHaft",
        [(0.00, (54, 36, 22)), (0.38, (114, 76, 44)), (0.74, (178, 134, 86))],
    )
    mat_guild_navy = make_toon_material(
        "Mat_GuildTabard",
        [(0.00, (36, 52, 76)), (0.35, (54, 80, 112)), (0.72, (76, 116, 148))],
    )
    mat_shadow = make_shadow_material()

    root = create_empty("RigRoot", (0.0, 0.0, 0.0))
    pelvis = create_empty("Pelvis", (0.0, 0.0, 0.34), parent=root)
    torso = create_empty("Torso", (0.0, 0.0, 0.04), parent=pelvis)
    head_j = create_empty("HeadJoint", (0.0, 0.0, 0.31), parent=torso)

    hip_l = create_empty("HipL", (-0.075, 0.0, -0.02), parent=pelvis)
    hip_r = create_empty("HipR", (0.075, 0.0, -0.02), parent=pelvis)
    knee_l = create_empty("KneeL", (0.0, 0.0, -0.15), parent=hip_l)
    knee_r = create_empty("KneeR", (0.0, 0.0, -0.15), parent=hip_r)

    sh_l = create_empty("ShoulderL", (-0.155, 0.0, 0.25), parent=torso)
    sh_r = create_empty("ShoulderR", (0.155, 0.0, 0.25), parent=torso)
    elb_l = create_empty("ElbowL", (0.0, 0.0, -0.13), parent=sh_l)
    elb_r = create_empty("ElbowR", (0.0, 0.0, -0.13), parent=sh_r)
    hand_l = create_empty("HandL", (0.0, 0.02, -0.12), parent=elb_l)
    hand_r = create_empty("HandR", (0.0, 0.02, -0.12), parent=elb_r)

    joints = {
        "root": root, "pelvis": pelvis, "torso": torso, "head": head_j,
        "hip_l": hip_l, "hip_r": hip_r, "knee_l": knee_l, "knee_r": knee_r,
        "sh_l": sh_l, "sh_r": sh_r, "elb_l": elb_l, "elb_r": elb_r,
        "hand_l": hand_l, "hand_r": hand_r,
    }

    layers: Dict[str, List[bpy.types.Object]] = {
        "shadow": [], "body": [], "trousers": [], "tunic": [],
        "hair_short": [], "hair_long": [], "tabard": [],
        "helm_iron": [], "armour_coat": [],
        "tool_pickaxe": [], "weapon_blade": [], "weapon_bow": [],
    }
    orig_mats: Dict[bpy.types.Object, bpy.types.Material] = {}

    def attach(layer_name: str, obj: bpy.types.Object, parent: bpy.types.Object, mat: bpy.types.Material) -> None:
        obj.parent = parent
        layers[layer_name].append(obj)
        orig_mats[obj] = mat

    # --- LAYER 0: Contact Shadow ---
    shad = create_cylinder("ContactShadow", 0.22, 0.22, 0.008, segments=16, offset=(0.0, 0.0, 0.004), material=mat_shadow)
    shad.scale = (1.05, 0.92, 1.0)
    attach("shadow", shad, root, mat_shadow)

    # --- LAYER 1: Base Body (skin head/neck/forearms + boots) ---
    attach("body", create_box("Body_Head", (0.184, 0.186, 0.204), offset=(0.0, 0.0, 0.100), taper_top=(0.94, 0.94), taper_bot=(0.82, 0.86), bevel=0.036, material=mat_neutral_skin), head_j, mat_neutral_skin)
    attach("body", create_box("Body_Nose", (0.034, 0.042, 0.042), offset=(0.0, 0.098, 0.094), bevel=0.008, material=mat_neutral_skin), head_j, mat_neutral_skin)
    attach("body", create_cylinder("Body_Neck", 0.056, 0.068, 0.075, segments=8, offset=(0.0, 0.0, 0.005), material=mat_neutral_skin), head_j, mat_neutral_skin)
    attach("body", create_box("Body_Core", (0.195, 0.14, 0.265), offset=(0.0, 0.0, 0.135), taper_top=(1.08, 1.05), taper_bot=(0.90, 0.92), bevel=0.02, material=mat_neutral_skin), torso, mat_neutral_skin)
    for side, knee in [("L", knee_l), ("R", knee_r)]:
        attach("body", create_box(f"Body_BootCalf{side}", (0.092, 0.098, 0.155), offset=(0.0, 0.0, -0.072), taper_top=(1.08, 1.08), taper_bot=(0.92, 0.92), bevel=0.014, material=mat_boots), knee, mat_boots)
        attach("body", create_box(f"Body_BootFoot{side}", (0.098, 0.152, 0.058), offset=(0.0, 0.034, -0.142), taper_top=(0.90, 0.86), bevel=0.012, material=mat_boots), knee, mat_boots)
    for side, sh, elb in [("L", sh_l, elb_l), ("R", sh_r, elb_r)]:
        attach("body", create_box(f"Body_UpperArm{side}", (0.082, 0.084, 0.148), offset=(0.0, 0.0, -0.065), taper_top=(1.08, 1.08), taper_bot=(0.92, 0.92), bevel=0.014, material=mat_neutral_skin), sh, mat_neutral_skin)
        attach("body", create_box(f"Body_Forearm{side}", (0.074, 0.078, 0.128), offset=(0.0, 0.0, -0.055), taper_top=(1.0, 1.0), taper_bot=(0.88, 0.88), bevel=0.012, material=mat_neutral_skin), elb, mat_neutral_skin)
        attach("body", create_box(f"Body_Hand{side}", (0.078, 0.082, 0.068), offset=(0.0, 0.012, -0.115), bevel=0.014, material=mat_boots), elb, mat_boots)

    # --- LAYER 2: Trousers (tinted by LookPalettes.SecondaryOf) ---
    attach("trousers", create_box("Trousers_Pelvis", (0.215, 0.155, 0.105), offset=(0.0, 0.0, 0.0), taper_top=(0.96, 0.96), taper_bot=(0.92, 0.92), bevel=0.02, material=mat_neutral_cloth), pelvis, mat_neutral_cloth)
    for side, hip in [("L", hip_l), ("R", hip_r)]:
        attach("trousers", create_box(f"Trousers_Thigh{side}", (0.102, 0.108, 0.188), offset=(0.0, 0.0, -0.065), taper_top=(1.06, 1.06), taper_bot=(0.92, 0.92), bevel=0.016, material=mat_neutral_cloth), hip, mat_neutral_cloth)

    # --- LAYER 3: Tactics Ogre Tunic, Shoulder Mantle & Waist Belt (tinted by LookPalettes.PrimaryOf) ---
    attach("tunic", create_box("Tunic_Chest", (0.245, 0.175, 0.255), offset=(0.0, 0.0, 0.14), taper_top=(1.12, 1.05), taper_bot=(0.86, 0.90), bevel=0.02, material=mat_neutral_cloth), torso, mat_neutral_cloth)
    attach("tunic", create_box("Tunic_Skirt", (0.242, 0.186, 0.155), offset=(0.0, 0.0, -0.03), taper_top=(0.88, 0.86), taper_bot=(1.18, 1.16), bevel=0.015, material=mat_neutral_cloth), pelvis, mat_neutral_cloth)
    attach("tunic", create_box("Tunic_Mantle", (0.345, 0.222, 0.102), offset=(0.0, -0.018, 0.238), taper_top=(0.86, 0.85), taper_bot=(1.08, 1.08), bevel=0.024, material=mat_neutral_cloth), torso, mat_neutral_cloth)
    cape_back = create_box("Tunic_CapeBack", (0.255, 0.06, 0.235), offset=(0.0, -0.105, 0.12), taper_top=(0.90, 0.85), taper_bot=(1.18, 1.0), bevel=0.012, material=mat_neutral_cloth)
    cape_back.rotation_euler = Euler((math.radians(10.0), 0.0, 0.0), "XYZ")
    attach("tunic", cape_back, torso, mat_neutral_cloth)
    for side, sh in [("L", sh_l), ("R", sh_r)]:
        attach("tunic", create_box(f"Tunic_Sleeve{side}", (0.098, 0.10, 0.125), offset=(0.0, 0.0, -0.045), taper_top=(1.15, 1.12), taper_bot=(0.94, 0.94), bevel=0.014, material=mat_neutral_cloth), sh, mat_neutral_cloth)
    attach("tunic", create_box("Tunic_Belt", (0.250, 0.188, 0.046), offset=(0.0, 0.0, 0.042), bevel=0.008, material=mat_belt), pelvis, mat_belt)
    attach("tunic", create_box("Tunic_Buckle", (0.065, 0.034, 0.052), offset=(0.0, 0.096, 0.042), bevel=0.005, material=mat_brass), pelvis, mat_brass)

    # --- LAYER 4A: Short Adventurer Hair (leaves 3/4 face & eyes crisp and clear) ---
    attach("hair_short", create_box("HairShort_Crown", (0.196, 0.200, 0.088), offset=(0.0, -0.010, 0.178), taper_top=(0.88, 0.88), taper_bot=(1.02, 1.02), bevel=0.026, material=mat_neutral_cloth), head_j, mat_neutral_cloth)
    attach("hair_short", create_box("HairShort_Back", (0.194, 0.092, 0.140), offset=(0.0, -0.072, 0.108), taper_top=(0.96, 1.0), taper_bot=(0.88, 0.92), bevel=0.02, material=mat_neutral_cloth), head_j, mat_neutral_cloth)
    attach("hair_short", create_box("HairShort_Fringe", (0.145, 0.036, 0.032), offset=(0.0, 0.086, 0.172), bevel=0.008, material=mat_neutral_cloth), head_j, mat_neutral_cloth)

    # --- LAYER 4B: Long Flowing Adventurer Hair (swept behind cheeks so face reads cleanly) ---
    attach("hair_long", create_box("HairLong_Crown", (0.206, 0.210, 0.096), offset=(0.0, 0.002, 0.180), taper_top=(0.88, 0.88), taper_bot=(1.04, 1.04), bevel=0.026, material=mat_neutral_cloth), head_j, mat_neutral_cloth)
    attach("hair_long", create_box("HairLong_LocksBack", (0.222, 0.105, 0.235), offset=(0.0, -0.078, 0.062), taper_top=(0.92, 0.95), taper_bot=(1.15, 1.0), bevel=0.022, material=mat_neutral_cloth), head_j, mat_neutral_cloth)
    attach("hair_long", create_box("HairLong_SideL", (0.052, 0.080, 0.165), offset=(-0.096, -0.028, 0.088), bevel=0.012, material=mat_neutral_cloth), head_j, mat_neutral_cloth)
    attach("hair_long", create_box("HairLong_SideR", (0.052, 0.080, 0.165), offset=(0.096, -0.028, 0.088), bevel=0.012, material=mat_neutral_cloth), head_j, mat_neutral_cloth)

    # --- LAYER 5: Guild Tabard (navy surcoat front/back sash draping cleanly over tunic & cuirass) ---
    attach("tabard", create_box("Tabard_Front", (0.150, 0.040, 0.35), offset=(0.0, 0.114, 0.11), taper_top=(0.94, 1.0), taper_bot=(1.08, 1.0), bevel=0.008, material=mat_guild_navy), torso, mat_guild_navy)
    attach("tabard", create_box("Tabard_Back", (0.160, 0.040, 0.35), offset=(0.0, -0.120, 0.11), taper_top=(0.94, 1.0), taper_bot=(1.08, 1.0), bevel=0.008, material=mat_guild_navy), torso, mat_guild_navy)
    attach("tabard", create_box("Tabard_CrestF", (0.072, 0.024, 0.084), offset=(0.0, 0.132, 0.165), bevel=0.006, material=mat_brass), torso, mat_brass)
    attach("tabard", create_box("Tabard_CrestB", (0.072, 0.024, 0.084), offset=(0.0, -0.138, 0.165), bevel=0.006, material=mat_brass), torso, mat_brass)

    # --- LAYER 6: Modular Armour / Coat Overlay (neutral pauldrons & breastplate tinted by Worn.Body) ---
    attach("armour_coat", create_box("Armour_Cuirass", (0.275, 0.200, 0.235), offset=(0.0, 0.0, 0.155), taper_top=(1.10, 1.05), taper_bot=(0.88, 0.90), bevel=0.024, material=mat_neutral_metal), torso, mat_neutral_metal)
    attach("armour_coat", create_box("Armour_PauldronL", (0.135, 0.150, 0.118), offset=(-0.032, 0.0, 0.022), taper_top=(0.86, 0.88), taper_bot=(1.12, 1.12), bevel=0.022, material=mat_neutral_metal), sh_l, mat_neutral_metal)
    attach("armour_coat", create_box("Armour_PauldronR", (0.135, 0.150, 0.118), offset=(0.032, 0.0, 0.022), taper_top=(0.86, 0.88), taper_bot=(1.12, 1.12), bevel=0.022, material=mat_neutral_metal), sh_r, mat_neutral_metal)
    attach("armour_coat", create_box("Armour_Trim", (0.260, 0.195, 0.042), offset=(0.0, 0.0, 0.048), bevel=0.006, material=mat_brass), pelvis, mat_brass)

    # --- LAYER 7: Modular Iron Kettle-Helm (neutral steel dome + brass band so Worn.Head tints cleanly) ---
    attach("helm_iron", create_cylinder("Helm_Dome", 0.076, 0.114, 0.130, segments=10, offset=(0.0, 0.0, 0.190), material=mat_neutral_metal), head_j, mat_neutral_metal)
    attach("helm_iron", create_cylinder("Helm_Crown", 0.026, 0.076, 0.042, segments=10, offset=(0.0, 0.0, 0.264), material=mat_neutral_metal), head_j, mat_neutral_metal)
    attach("helm_iron", create_cylinder("Helm_Brim", 0.118, 0.140, 0.036, segments=12, offset=(0.0, 0.0, 0.140), material=mat_neutral_metal), head_j, mat_neutral_metal)
    attach("helm_iron", create_cylinder("Helm_BrassBand", 0.118, 0.122, 0.026, segments=10, offset=(0.0, 0.0, 0.158), material=mat_brass), head_j, mat_brass)
    attach("helm_iron", create_box("Helm_Nasal", (0.028, 0.034, 0.078), offset=(0.0, 0.110, 0.116), bevel=0.004, material=mat_neutral_metal), head_j, mat_neutral_metal)
    attach("helm_iron", create_box("Helm_NeckGuard", (0.172, 0.055, 0.072), offset=(0.0, -0.088, 0.098), taper_top=(0.9, 1.0), taper_bot=(1.08, 1.0), bevel=0.008, material=mat_neutral_metal), head_j, mat_neutral_metal)

    # --- LAYER 8A: Delver's Pickaxe (HandR, angled cleanly outside torso silhouette) ---
    pick_piv = create_empty("PickPivot", (0.082, 0.055, 0.005), parent=hand_r)
    pick_piv.rotation_euler = Euler((math.radians(24.0), math.radians(-38.0), math.radians(16.0)), "XYZ")
    attach("tool_pickaxe", create_cylinder("Pick_Haft", 0.028, 0.030, 0.50, segments=6, offset=(0.0, 0.0, 0.17), material=mat_oak), pick_piv, mat_oak)
    attach("tool_pickaxe", create_box("Pick_Socket", (0.076, 0.082, 0.076), offset=(0.0, 0.0, 0.39), bevel=0.01, material=mat_steel), pick_piv, mat_steel)
    spike = create_box("Pick_Spike", (0.048, 0.210, 0.060), offset=(0.0, 0.122, 0.382), taper_top=(0.75, 0.95), taper_bot=(0.50, 0.85), bevel=0.008, material=mat_steel)
    spike.rotation_euler = Euler((math.radians(-16.0), 0.0, 0.0), "XYZ")
    attach("tool_pickaxe", spike, pick_piv, mat_steel)
    adze = create_box("Pick_Adze", (0.072, 0.132, 0.046), offset=(0.0, -0.095, 0.386), bevel=0.006, material=mat_steel)
    adze.rotation_euler = Euler((math.radians(14.0), 0.0, 0.0), "XYZ")
    attach("tool_pickaxe", adze, pick_piv, mat_steel)

    # --- LAYER 8B: Melee Sword + Round Buckler (HandR + ElbowL, crisp Tactics Ogre stance) ---
    sword_piv = create_empty("SwordPivot", (0.082, 0.055, 0.005), parent=hand_r)
    sword_piv.rotation_euler = Euler((math.radians(22.0), math.radians(-36.0), math.radians(12.0)), "XYZ")
    attach("weapon_blade", create_cylinder("Sword_Grip", 0.026, 0.028, 0.14, segments=6, offset=(0.0, 0.0, 0.02), material=mat_oak), sword_piv, mat_oak)
    attach("weapon_blade", create_box("Sword_Guard", (0.155, 0.046, 0.040), offset=(0.0, 0.0, 0.10), bevel=0.006, material=mat_brass), sword_piv, mat_brass)
    attach("weapon_blade", create_box("Sword_Blade", (0.068, 0.036, 0.48), offset=(0.0, 0.0, 0.36), taper_top=(0.30, 0.60), taper_bot=(1.0, 1.0), bevel=0.006, material=mat_neutral_metal), sword_piv, mat_neutral_metal)
    # Round buckler strapped outward on left forearm so chest tabard stays clearly visible
    buckler = create_cylinder("Buckler_Rim", 0.140, 0.140, 0.038, segments=10, offset=(-0.096, 0.055, -0.045), material=mat_oak)
    buckler.rotation_euler = Euler((math.radians(15.0), math.radians(78.0), 0.0), "XYZ")
    attach("weapon_blade", buckler, elb_l, mat_oak)
    boss = create_cylinder("Buckler_Boss", 0.054, 0.060, 0.050, segments=8, offset=(-0.108, 0.055, -0.045), material=mat_brass)
    boss.rotation_euler = Euler((math.radians(15.0), math.radians(78.0), 0.0), "XYZ")
    attach("weapon_blade", boss, elb_l, mat_brass)

    # --- LAYER 8C: Recurve Oak Shortbow (HandL, held proudly clear of tunic silhouette) ---
    bow_piv = create_empty("BowPivot", (-0.088, 0.092, 0.015), parent=hand_l)
    bow_piv.rotation_euler = Euler((math.radians(12.0), math.radians(18.0), math.radians(-10.0)), "XYZ")
    attach("weapon_bow", create_box("Bow_Riser", (0.044, 0.054, 0.18), offset=(0.0, 0.025, 0.0), bevel=0.006, material=mat_oak), bow_piv, mat_oak)
    limb_u = create_box("Bow_LimbUp", (0.040, 0.048, 0.27), offset=(0.0, -0.028, 0.19), taper_top=(0.72, 0.72), bevel=0.005, material=mat_oak)
    limb_u.rotation_euler = Euler((math.radians(-26.0), 0.0, 0.0), "XYZ")
    attach("weapon_bow", limb_u, bow_piv, mat_oak)
    limb_d = create_box("Bow_LimbDn", (0.040, 0.048, 0.27), offset=(0.0, -0.028, -0.19), taper_bot=(0.72, 0.72), bevel=0.005, material=mat_oak)
    limb_d.rotation_euler = Euler((math.radians(26.0), 0.0, 0.0), "XYZ")
    attach("weapon_bow", limb_d, bow_piv, mat_oak)
    attach("weapon_bow", create_box("Bow_String", (0.018, 0.020, 0.56), offset=(0.0, -0.090, 0.0), material=mat_neutral_cloth), bow_piv, mat_neutral_cloth)
    attach("weapon_bow", create_box("Bow_Arrow", (0.024, 0.34, 0.024), offset=(0.028, 0.06, 0.02), material=mat_steel), bow_piv, mat_steel)

    return joints, layers, orig_mats


def apply_pose(joints: Dict[str, bpy.types.Object], anim: str, frame: int, facing_deg: float) -> None:
    for j in joints.values():
        j.rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
    joints["root"].location = Vector((0.0, 0.0, 0.0))
    joints["root"].rotation_euler = Euler((0.0, 0.0, math.radians(facing_deg)), "XYZ")
    joints["pelvis"].location = Vector((0.0, 0.0, 0.34))

    def rot(name: str, rx: float = 0.0, ry: float = 0.0, rz: float = 0.0) -> None:
        joints[name].rotation_euler = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ")

    if anim == "idle":
        bob = 0.0 if frame == 0 else 0.016
        joints["pelvis"].location.z = 0.34 + bob
        rot("torso", rx=3.0 if frame == 0 else 1.0, rz=-6.0)
        rot("head", rx=-2.0, rz=8.0)
        rot("hip_l", rx=-6.0, rz=-5.0)
        rot("hip_r", rx=6.0, rz=5.0)
        rot("knee_l", rx=6.0)
        rot("knee_r", rx=4.0)
        rot("sh_l", rx=12.0, ry=-10.0)
        rot("elb_l", rx=24.0)
        rot("sh_r", rx=26.0 if frame == 0 else 32.0, ry=24.0)
        rot("elb_r", rx=42.0 if frame == 0 else 48.0)

    elif anim == "walk":
        phase = [
            (0.325, 8.0, -8.0,  34.0, 10.0, -30.0, 22.0, -28.0, 26.0,  34.0, 42.0),
            (0.358, 5.0,  0.0,   4.0,  4.0,  12.0, 46.0,   4.0, 18.0,  20.0, 38.0),
            (0.325, 8.0,  8.0, -30.0, 22.0,  34.0, 10.0,  34.0, 32.0,   4.0, 36.0),
            (0.358, 5.0,  0.0,  12.0, 46.0,   4.0,  4.0,  -4.0, 20.0,  24.0, 40.0),
        ][frame % 4]
        joints["pelvis"].location.z = phase[0]
        rot("torso", rx=phase[1], rz=phase[2])
        rot("head", rx=-phase[1] * 0.5, rz=-phase[2] * 0.4)
        rot("hip_l", rx=phase[3])
        rot("knee_l", rx=phase[4])
        rot("hip_r", rx=phase[5])
        rot("knee_r", rx=phase[6])
        rot("sh_l", rx=phase[7], ry=-10.0)
        rot("elb_l", rx=phase[8])
        rot("sh_r", rx=phase[9], ry=24.0)
        rot("elb_r", rx=phase[10])

    elif anim == "work":
        phase = [
            (0.348, -10.0, -18.0, 14.0, 12.0, -14.0, 16.0, 42.0, 38.0, 112.0, 42.0),
            (0.362, -16.0, -24.0, 18.0,  8.0, -18.0, 14.0, 64.0, 42.0, 142.0, 30.0),
            (0.315,  24.0,  16.0, 24.0, 26.0, -20.0, 28.0, 14.0, 26.0,  26.0, 18.0),
            (0.335,  10.0,   6.0, 12.0, 16.0, -10.0, 18.0, 20.0, 28.0,  58.0, 36.0),
        ][frame % 4]
        joints["pelvis"].location.z = phase[0]
        rot("torso", rx=phase[1], rz=phase[2])
        rot("head", rx=-phase[1] * 0.4, rz=-phase[2] * 0.3)
        rot("hip_l", rx=phase[3])
        rot("knee_l", rx=phase[4])
        rot("hip_r", rx=phase[5])
        rot("knee_r", rx=phase[6])
        rot("sh_l", rx=phase[7], ry=-14.0)
        rot("elb_l", rx=phase[8])
        rot("sh_r", rx=phase[9], ry=26.0)
        rot("elb_r", rx=phase[10])

    elif anim == "seated":
        # Sitting upright on tavern stool/bench
        joints["pelvis"].location = Vector((0.0, -0.02, 0.24))
        rot("torso", rx=4.0)
        rot("head", rx=-3.0, rz=4.0)
        rot("hip_l", rx=80.0, rz=-8.0)
        rot("knee_l", rx=-82.0)
        rot("hip_r", rx=80.0, rz=8.0)
        rot("knee_r", rx=-82.0)
        rot("sh_l", rx=34.0, ry=-8.0)
        rot("elb_l", rx=56.0)
        rot("sh_r", rx=34.0, ry=16.0)
        rot("elb_r", rx=52.0)

    elif anim == "sleep":
        # Lying supine in bunk with gentle chest breathing, cleanly centered above pivot (zero bottom clip)
        breath = 0.0 if frame == 0 else 0.014
        joints["pelvis"].location = Vector((0.0, -0.08, 0.26 + breath))
        rot("pelvis", rx=-84.0)
        rot("torso", rx=4.0 + (2.0 if frame == 1 else 0.0))
        rot("head", rx=16.0)
        rot("hip_l", rx=6.0, rz=-4.0)
        rot("hip_r", rx=6.0, rz=4.0)
        rot("sh_l", rx=10.0, ry=-12.0)
        rot("elb_l", rx=26.0)
        rot("sh_r", rx=10.0, ry=12.0)
        rot("elb_r", rx=26.0)

    elif anim == "collapsed":
        # Fallen on side on the dungeon floor (classic RPG KO pose, cleanly inside canvas above pivot)
        joints["pelvis"].location = Vector((0.0, -0.06, 0.27))
        rot("pelvis", rx=-72.0, ry=32.0)
        rot("torso", rx=12.0, rz=-14.0)
        rot("head", rx=18.0, rz=-20.0)
        rot("hip_l", rx=26.0, rz=-12.0)
        rot("knee_l", rx=-38.0)
        rot("hip_r", rx=-6.0, rz=10.0)
        rot("knee_r", rx=-16.0)
        rot("sh_l", rx=48.0, ry=-24.0)
        rot("elb_l", rx=36.0)
        rot("sh_r", rx=38.0, ry=28.0)
        rot("elb_r", rx=32.0)


def set_layer_pass(
    target_layer: str,
    holdout_layers: List[str],
    layers: Dict[str, List[bpy.types.Object]],
    orig_mats: Dict[bpy.types.Object, bpy.types.Material],
    mat_holdout: bpy.types.Material,
) -> None:
    for lname, objs in layers.items():
        if lname == target_layer:
            for obj in objs:
                obj.hide_render = False
                obj.data.materials[0] = orig_mats[obj]
        elif lname in holdout_layers:
            for obj in objs:
                obj.hide_render = False
                obj.data.materials[0] = mat_holdout
        else:
            for obj in objs:
                obj.hide_render = True


def main() -> int:
    args = parse_args()
    out_dir: Path = args.out_dir
    out_dir.mkdir(parents=True, exist_ok=True)

    clear_scene()
    setup_scene_and_camera()
    joints, layers, orig_mats = build_rig()
    mat_holdout = make_holdout_material()

    if args.save_blend:
        args.save_blend.parent.mkdir(parents=True, exist_ok=True)
        apply_pose(joints, "idle", 0, -90.0)
        bpy.ops.wm.save_as_mainfile(filepath=str(args.save_blend))

    angle_specs = [("se", -90.0), ("ne", 0.0)]
    anim_specs = [("idle", 2), ("walk", 4), ("work", 4), ("seated", 1), ("sleep", 2), ("collapsed", 1)]
    pass_specs = [
        ("shadow", []),
        ("body", []),
        ("trousers", ["body"]),
        ("tunic", ["body", "trousers"]),
        ("hair_short", ["body", "trousers", "tunic"]),
        ("hair_long", ["body", "trousers", "tunic"]),
        ("tabard", ["body", "trousers", "tunic"]),
        ("armour_coat", ["body", "trousers", "tunic"]),
        ("helm_iron", ["body", "trousers", "tunic", "armour_coat"]),
        ("tool_pickaxe", ["body", "trousers", "tunic", "armour_coat", "helm_iron"]),
        ("weapon_blade", ["body", "trousers", "tunic", "armour_coat", "helm_iron"]),
        ("weapon_bow", ["body", "trousers", "tunic", "armour_coat", "helm_iron"]),
    ]

    scene = bpy.context.scene
    frame_global = 0
    for angle_name, facing_deg in angle_specs:
        for anim_name, frame_count in anim_specs:
            for f_idx in range(frame_count):
                apply_pose(joints, anim_name, f_idx, facing_deg)
                bpy.context.view_layer.update()
                for layer_name, holdouts in pass_specs:
                    set_layer_pass(layer_name, holdouts, layers, orig_mats, mat_holdout)
                    layer_dir = out_dir / layer_name
                    layer_dir.mkdir(parents=True, exist_ok=True)
                    scene.render.filepath = str(layer_dir / f"f{frame_global:02d}_{angle_name}_{anim_name}_{f_idx}.png")
                    bpy.ops.render.render(write_still=True)
                frame_global += 1

    print(f"BLENDER_RIG_OK: rendered {frame_global} frames x {len(pass_specs)} passes -> {out_dir}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
