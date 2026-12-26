#!/usr/bin/env python3
"""Headless Blender 5.2 LTS Lane B Rig Renderer — Tactics Ogre 32x48 4-Way Modular Crawler (Epic ART Plan 2, ART-2).

Builds a deterministic parametric low-poly Tactics Ogre-proportioned adventurer rig plus modular Iron Helm
and Delver's Pickaxe, saves art-src/blender/crawler_pilot.blend, and renders pixel-exact Holdout-occluded
32x48 orthographic 2:1 isometric passes across SE (front-right) and NE (back-right) angles:
  - idle (2 frames)
  - walk (4 frames)
  - harvest (4 frames)
across 5 layers: shadow, body (neutral tint ramp), tunic (neutral tint ramp), helm_iron (steel+brass), tool_pickaxe (oak+iron).

Invoked via:
  blender -b --python art-src/blender/render_iso_rig.py -- --out-dir <scratch_dir> [--save-blend <path>]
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

# Exact 2:1 orthographic isometric projection matching Simpiens' 64x32 tile scale:
# 1 world unit XY diagonal = sqrt(2) world units = 64 px -> 1 px = sqrt(2) / 64 world units.
PX_WORLD = math.sqrt(2.0) / 64.0
CANVAS_W = 32
CANVAS_H = 48
PIVOT_X = 16
PIVOT_Y = 44  # feet grounded 4 px above bottom edge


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


def make_toon_material(
    name: str,
    stops: List[Tuple[float, Tuple[int, int, int]]],
) -> bpy.types.Material:
    """Crisp stepped 3/4-tone pixel-art shader via EEVEE ShaderToRGB -> Constant ColorRamp -> Emission."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    diff.inputs["Color"].default_value = (1.0, 1.0, 1.0, 1.0)
    s2r = nt.nodes.new("ShaderNodeShaderToRGB")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = "CONSTANT"

    # Configure stops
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
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    h = nt.nodes.new("ShaderNodeHoldout")
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(h.outputs["Holdout"], out.inputs["Surface"])
    return mat


def make_shadow_material() -> bpy.types.Material:
    mat = bpy.data.materials.new("Mat_ContactShadow")
    mat.use_nodes = True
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
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segments,
        radius1=radius_bot,
        radius2=radius_top,
        depth=depth,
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
    scene.render.filter_size = 0.01  # crisp nearest-neighbor-like hard edges
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "8"
    if hasattr(scene.eevee, "taa_render_samples"):
        scene.eevee.taa_render_samples = 1
    if hasattr(scene.eevee, "use_shadows"):
        scene.eevee.use_shadows = False

    # World: flat dark cool ambient so shadowed sides fall cleanly into lowest ramp stop
    world = bpy.data.worlds.new("SimpiensWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.04, 0.04, 0.05, 1.0)
        bg.inputs["Strength"].default_value = 0.2

    # Orthographic 2:1 isometric camera:
    # Looking down at 30 deg from horizon -> Euler X = 60 deg, Z = 45 deg.
    # Screen +Y projects world +Z by sin(60 deg) = 0.8660254.
    # Place target Z so origin (0,0,0) lands at exact canvas row PIVOT_Y (from top).
    # Canvas center is row CANVAS_H / 2 = 24. Origin is (PIVOT_Y - 24) = 20 px below center.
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
    # Forward view axis (local -Z) in world coords
    forward = rot.to_matrix() @ Vector((0.0, 0.0, -1.0))
    # Screen up axis (local +Y) in world coords
    up = rot.to_matrix() @ Vector((0.0, 1.0, 0.0))
    # Shift target UP along screen +Y so feet (0,0,0) sit at row PIVOT_Y from top
    shift_px = (PIVOT_Y + 0.5) - (CANVAS_H * 0.5)
    target = up * (shift_px * PX_WORLD)
    cam.location = target - forward * 10.0

    # Key light from screen TOP-LEFT (Simpiens Hearthlight light direction)
    # Screen right = (+cos45, +sin45, 0) -> screen left = (-0.707, -0.707, 0)
    # Place Sun shining from upper-left-front toward lower-right-back
    sun_data = bpy.data.lights.new("HearthKeySun", type="SUN")
    sun_data.energy = 3.2
    sun_data.color = (1.0, 1.0, 1.0)
    sun = bpy.data.objects.new("HearthKeySun", sun_data)
    scene.collection.objects.link(sun)
    sun.rotation_euler = Euler((math.radians(42.0), math.radians(-18.0), math.radians(15.0)), "XYZ")

    # Gentle cool fill from opposite side so midtones separate cleanly from deep shadow
    fill_data = bpy.data.lights.new("SlateFillSun", type="SUN")
    fill_data.energy = 0.45
    fill_data.color = (1.0, 1.0, 1.0)
    fill = bpy.data.objects.new("SlateFillSun", fill_data)
    scene.collection.objects.link(fill)
    fill.rotation_euler = Euler((math.radians(65.0), math.radians(25.0), math.radians(-145.0)), "XYZ")

    return cam


def build_rig() -> Tuple[Dict[str, bpy.types.Object], Dict[str, List[bpy.types.Object]], Dict[bpy.types.Object, bpy.types.Material]]:
    """Constructs the Tactics Ogre-proportioned modular humanoid rig and returns (joints, layer_objects, original_mats)."""
    # Hearthlight palette ramps:
    # Neutral paper-doll tint ramp (indices 51..56 of hearthlight.gpl) for in-engine DrawItem.Tint recoloring
    mat_neutral_skin = make_toon_material(
        "Mat_NeutralBody",
        [
            (0.00, (160, 158, 156)),
            (0.28, (194, 192, 190)),
            (0.54, (222, 220, 218)),
            (0.80, (242, 240, 238)),
        ],
    )
    mat_neutral_tunic = make_toon_material(
        "Mat_NeutralTunic",
        [
            (0.00, (128, 126, 124)),
            (0.24, (160, 158, 156)),
            (0.50, (222, 220, 218)),
            (0.78, (255, 255, 255)),
        ],
    )
    mat_boots = make_toon_material(
        "Mat_Boots",
        [
            (0.00, (54, 36, 22)),
            (0.35, (82, 54, 32)),
            (0.72, (114, 76, 44)),
        ],
    )
    mat_belt = make_toon_material(
        "Mat_LeatherBelt",
        [
            (0.00, (54, 36, 22)),
            (0.42, (82, 54, 32)),
            (0.78, (176, 132, 46)),
        ],
    )
    mat_steel = make_toon_material(
        "Mat_ForgedSteel",
        [
            (0.00, (48, 54, 64)),
            (0.28, (76, 84, 98)),
            (0.56, (112, 122, 138)),
            (0.78, (156, 168, 184)),
            (0.92, (204, 214, 226)),
        ],
    )
    mat_brass = make_toon_material(
        "Mat_BrassTrim",
        [
            (0.00, (114, 76, 44)),
            (0.45, (176, 132, 46)),
            (0.82, (248, 184, 62)),
        ],
    )
    mat_oak = make_toon_material(
        "Mat_OakHaft",
        [
            (0.00, (54, 36, 22)),
            (0.38, (114, 76, 44)),
            (0.74, (178, 134, 86)),
        ],
    )
    mat_shadow = make_shadow_material()

    # Joint hierarchy: Character faces +Y in local space (rotated at Root for SE / NE screen facing)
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
    hand_r = create_empty("HandR", (0.0, 0.02, -0.12), parent=elb_r)

    joints = {
        "root": root,
        "pelvis": pelvis,
        "torso": torso,
        "head": head_j,
        "hip_l": hip_l,
        "hip_r": hip_r,
        "knee_l": knee_l,
        "knee_r": knee_r,
        "sh_l": sh_l,
        "sh_r": sh_r,
        "elb_l": elb_l,
        "elb_r": elb_r,
        "hand_r": hand_r,
    }

    layers: Dict[str, List[bpy.types.Object]] = {
        "shadow": [],
        "body": [],
        "tunic": [],
        "helm_iron": [],
        "tool_pickaxe": [],
    }
    orig_mats: Dict[bpy.types.Object, bpy.types.Material] = {}

    def attach(layer_name: str, obj: bpy.types.Object, parent: bpy.types.Object, mat: bpy.types.Material) -> None:
        obj.parent = parent
        layers[layer_name].append(obj)
        orig_mats[obj] = mat

    # --- LAYER 0: Ground Contact Shadow ---
    shad = create_cylinder("ContactShadow", 0.22, 0.22, 0.008, segments=16, offset=(0.0, 0.0, 0.004), material=mat_shadow)
    shad.scale = (1.05, 0.92, 1.0)
    attach("shadow", shad, root, mat_shadow)

    # --- LAYER 1: Base Body (head, neck, hands, thighs, boots) ---
    # Head: classic Tactics Ogre heroic stylized head with clean brow/cheek volume
    head_mesh = create_box("Body_Head", (0.172, 0.178, 0.188), offset=(0.0, 0.0, 0.095), taper_top=(0.94, 0.94), taper_bot=(0.80, 0.84), bevel=0.036, material=mat_neutral_skin)
    attach("body", head_mesh, head_j, mat_neutral_skin)
    nose = create_box("Body_Nose", (0.034, 0.042, 0.042), offset=(0.0, 0.092, 0.090), bevel=0.008, material=mat_neutral_skin)
    attach("body", nose, head_j, mat_neutral_skin)
    neck = create_cylinder("Body_Neck", 0.056, 0.068, 0.075, segments=8, offset=(0.0, 0.0, 0.005), material=mat_neutral_skin)
    attach("body", neck, head_j, mat_neutral_skin)

    # Inner torso & seamless pelvis bridge so legs never show gaps during stride
    core = create_box("Body_Core", (0.20, 0.145, 0.27), offset=(0.0, 0.0, 0.135), taper_top=(1.08, 1.05), taper_bot=(0.90, 0.92), bevel=0.02, material=mat_neutral_skin)
    attach("body", core, torso, mat_neutral_skin)
    pelvis_mesh = create_box("Body_Pelvis", (0.21, 0.15, 0.10), offset=(0.0, 0.0, 0.0), taper_top=(0.96, 0.96), taper_bot=(0.92, 0.92), bevel=0.02, material=mat_neutral_skin)
    attach("body", pelvis_mesh, pelvis, mat_neutral_skin)

    # Legs (connected trousers upper + sturdy cuffed adventurer boots)
    for side, hip, knee in [("L", hip_l, knee_l), ("R", hip_r, knee_r)]:
        thigh = create_box(f"Body_Thigh{side}", (0.098, 0.104, 0.185), offset=(0.0, 0.0, -0.065), taper_top=(1.06, 1.06), taper_bot=(0.90, 0.90), bevel=0.016, material=mat_neutral_skin)
        attach("body", thigh, hip, mat_neutral_skin)
        boot_calf = create_box(f"Body_BootCalf{side}", (0.092, 0.098, 0.155), offset=(0.0, 0.0, -0.072), taper_top=(1.08, 1.08), taper_bot=(0.92, 0.92), bevel=0.014, material=mat_boots)
        attach("body", boot_calf, knee, mat_boots)
        boot_foot = create_box(f"Body_BootFoot{side}", (0.098, 0.152, 0.058), offset=(0.0, 0.034, -0.142), taper_top=(0.90, 0.86), bevel=0.012, material=mat_boots)
        attach("body", boot_foot, knee, mat_boots)

    # Arms + Gloves
    for side, sh, elb in [("L", sh_l, elb_l), ("R", sh_r, elb_r)]:
        uarm = create_box(f"Body_UpperArm{side}", (0.082, 0.084, 0.148), offset=(0.0, 0.0, -0.065), taper_top=(1.08, 1.08), taper_bot=(0.92, 0.92), bevel=0.014, material=mat_neutral_skin)
        attach("body", uarm, sh, mat_neutral_skin)
        farm = create_box(f"Body_Forearm{side}", (0.074, 0.078, 0.128), offset=(0.0, 0.0, -0.055), taper_top=(1.0, 1.0), taper_bot=(0.88, 0.88), bevel=0.012, material=mat_neutral_skin)
        attach("body", farm, elb, mat_neutral_skin)
        glove = create_box(f"Body_Hand{side}", (0.078, 0.082, 0.068), offset=(0.0, 0.012, -0.115), bevel=0.014, material=mat_boots)
        attach("body", glove, elb, mat_boots)

    # --- LAYER 2: Tactics Ogre Flared Tunic, Shoulder Mantle & Waist Belt ---
    tunic_chest = create_box("Tunic_Chest", (0.245, 0.175, 0.255), offset=(0.0, 0.0, 0.14), taper_top=(1.12, 1.05), taper_bot=(0.86, 0.90), bevel=0.02, material=mat_neutral_tunic)
    attach("tunic", tunic_chest, torso, mat_neutral_tunic)
    # Flared Tactics Ogre surcoat skirt below belt
    tunic_skirt = create_box("Tunic_Skirt", (0.24, 0.185, 0.155), offset=(0.0, 0.0, -0.03), taper_top=(0.88, 0.86), taper_bot=(1.18, 1.16), bevel=0.015, material=mat_neutral_tunic)
    attach("tunic", tunic_skirt, pelvis, mat_neutral_tunic)
    # Broad Tactics Ogre shoulder mantle / short cloak capelet
    mantle = create_box("Tunic_Mantle", (0.35, 0.225, 0.115), offset=(0.0, -0.018, 0.245), taper_top=(0.86, 0.85), taper_bot=(1.08, 1.08), bevel=0.025, material=mat_neutral_tunic)
    attach("tunic", mantle, torso, mat_neutral_tunic)
    # Short back cape flap so NE (back) view has an iconic Tactics Ogre layered silhouette
    cape_back = create_box("Tunic_CapeBack", (0.26, 0.06, 0.24), offset=(0.0, -0.105, 0.12), taper_top=(0.90, 0.85), taper_bot=(1.18, 1.0), bevel=0.012, material=mat_neutral_tunic)
    cape_back.rotation_euler = Euler((math.radians(10.0), 0.0, 0.0), "XYZ")
    attach("tunic", cape_back, torso, mat_neutral_tunic)
    # Sleeves over upper arms
    for side, sh in [("L", sh_l), ("R", sh_r)]:
        sleeve = create_box(f"Tunic_Sleeve{side}", (0.098, 0.10, 0.125), offset=(0.0, 0.0, -0.045), taper_top=(1.15, 1.12), taper_bot=(0.94, 0.94), bevel=0.014, material=mat_neutral_tunic)
        attach("tunic", sleeve, sh, mat_neutral_tunic)
    # Belt & brass buckle
    belt = create_box("Tunic_Belt", (0.248, 0.185, 0.046), offset=(0.0, 0.0, 0.042), bevel=0.008, material=mat_belt)
    attach("tunic", belt, pelvis, mat_belt)
    buckle = create_box("Tunic_Buckle", (0.065, 0.032, 0.052), offset=(0.0, 0.095, 0.042), bevel=0.005, material=mat_brass)
    attach("tunic", buckle, pelvis, mat_brass)

    # --- LAYER 3: Modular Iron Kettle-Helm (Sleek Tactics Ogre Steel Dome + Brass Band + Nasal Guard) ---
    helm_dome = create_cylinder("Helm_Dome", 0.072, 0.110, 0.130, segments=10, offset=(0.0, 0.0, 0.175), material=mat_steel)
    attach("helm_iron", helm_dome, head_j, mat_steel)
    helm_crown = create_cylinder("Helm_Crown", 0.024, 0.074, 0.042, segments=10, offset=(0.0, 0.0, 0.250), material=mat_steel)
    attach("helm_iron", helm_crown, head_j, mat_steel)
    helm_brim = create_cylinder("Helm_Brim", 0.114, 0.136, 0.036, segments=12, offset=(0.0, 0.0, 0.125), material=mat_steel)
    attach("helm_iron", helm_brim, head_j, mat_steel)
    helm_band = create_cylinder("Helm_BrassBand", 0.114, 0.118, 0.026, segments=10, offset=(0.0, 0.0, 0.144), material=mat_brass)
    attach("helm_iron", helm_band, head_j, mat_brass)
    helm_nasal = create_box("Helm_Nasal", (0.028, 0.034, 0.082), offset=(0.0, 0.104, 0.102), bevel=0.004, material=mat_steel)
    attach("helm_iron", helm_nasal, head_j, mat_steel)
    helm_neckguard = create_box("Helm_NeckGuard", (0.165, 0.055, 0.068), offset=(0.0, -0.084, 0.086), taper_top=(0.9, 1.0), taper_bot=(1.08, 1.0), bevel=0.008, material=mat_steel)
    attach("helm_iron", helm_neckguard, head_j, mat_steel)

    # --- LAYER 4: Modular Delver's Pickaxe (Held clear at right side in idle/walk, full overhead arc in harvest) ---
    tool_pivot = create_empty("ToolPivot", (0.055, 0.04, -0.015), parent=hand_r)
    tool_pivot.rotation_euler = Euler((math.radians(38.0), math.radians(-22.0), math.radians(12.0)), "XYZ")
    haft = create_cylinder("Pickaxe_Haft", 0.026, 0.028, 0.48, segments=6, offset=(0.0, 0.0, 0.16), material=mat_oak)
    attach("tool_pickaxe", haft, tool_pivot, mat_oak)
    socket = create_box("Pickaxe_Socket", (0.072, 0.078, 0.072), offset=(0.0, 0.0, 0.37), bevel=0.01, material=mat_steel)
    attach("tool_pickaxe", socket, tool_pivot, mat_steel)
    # Front curved pick spike (pointing forward +Y of tool pivot)
    spike = create_box("Pickaxe_Spike", (0.044, 0.195, 0.056), offset=(0.0, 0.115, 0.362), taper_top=(0.75, 0.95), taper_bot=(0.50, 0.85), bevel=0.008, material=mat_steel)
    spike.rotation_euler = Euler((math.radians(-16.0), 0.0, 0.0), "XYZ")
    attach("tool_pickaxe", spike, tool_pivot, mat_steel)
    # Back flat adze blade
    adze = create_box("Pickaxe_Adze", (0.068, 0.125, 0.042), offset=(0.0, -0.090, 0.366), bevel=0.006, material=mat_steel)
    adze.rotation_euler = Euler((math.radians(14.0), 0.0, 0.0), "XYZ")
    attach("tool_pickaxe", adze, tool_pivot, mat_steel)

    return joints, layers, orig_mats


def apply_pose(joints: Dict[str, bpy.types.Object], anim: str, frame: int, facing_deg: float) -> None:
    """Applies crisp tactical-RPG keyframe poses (idle 2fr, walk 4fr, harvest 4fr)."""
    # Reset all joints
    for j in joints.values():
        j.rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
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
        # 4-frame contact / passing / contact / passing loop
        phase = [
            # (pelvis_z, torso_rx, torso_rz, hip_l, knee_l, hip_r, knee_r, sh_l, elb_l, sh_r, elb_r)
            (0.325, 8.0, -8.0,  34.0,  10.0, -30.0,  22.0, -28.0, 26.0,  34.0, 42.0),  # 0: L forward contact
            (0.358, 5.0,  0.0,   4.0,   4.0,  12.0,  46.0,   4.0, 18.0,  20.0, 38.0),  # 1: L passing (high)
            (0.325, 8.0,  8.0, -30.0,  22.0,  34.0,  10.0,  34.0, 32.0,   4.0, 36.0),  # 2: R forward contact
            (0.358, 5.0,  0.0,  12.0,  46.0,   4.0,   4.0,  -4.0, 20.0,  24.0, 40.0),  # 3: R passing (high)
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

    elif anim == "harvest":
        # 4-frame expressive overhead pickaxe swing: wind-up -> high apex -> strike down -> recovery
        phase = [
            # (pelvis_z, torso_rx, torso_rz, hip_l, knee_l, hip_r, knee_r, sh_l, elb_l, sh_r, elb_r)
            (0.348, -10.0, -18.0,  14.0, 12.0, -14.0, 16.0,  42.0, 38.0, 112.0, 42.0),  # 0: wind-up
            (0.362, -16.0, -24.0,  18.0,  8.0, -18.0, 14.0,  64.0, 42.0, 142.0, 30.0),  # 1: overhead apex
            (0.315,  24.0,  16.0,  24.0, 26.0, -20.0, 28.0,  14.0, 26.0,  26.0, 18.0),  # 2: strike impact
            (0.335,  10.0,   6.0,  12.0, 16.0, -10.0, 18.0,  20.0, 28.0,  58.0, 36.0),  # 3: recovery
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


def set_layer_pass(
    target_layer: str,
    holdout_layers: List[str],
    layers: Dict[str, List[bpy.types.Object]],
    orig_mats: Dict[bpy.types.Object, bpy.types.Material],
    mat_holdout: bpy.types.Material,
) -> None:
    """Shows only target_layer with its real material and assigns Holdout to occluding layers."""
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
        apply_pose(joints, "idle", 0, -45.0)
        bpy.ops.wm.save_as_mainfile(filepath=str(args.save_blend))

    # Angles: camera looks from (-X,+Y,+Z) toward origin along (-sin45, +cos45) -> wait:
    # With cam Euler (60, 0, 45), cam local +X (screen right) = (+0.707, +0.707, 0),
    # cam local -Z (view forward) = (-0.612, +0.612, -0.5) -> camera is at (+X, -Y, +Z) looking toward (-X, +Y, -Z)!
    # So screen-front-right (SE) = pointing toward (+X, 0) or (0, -Y) => character +Y faces (+1, 0) => Z-rot = -90 deg (SE down-right)!
    # Wait: let's check both angles mathematically:
    # Cam local +X (screen right) = (+0.707, +0.707, 0)
    # Cam local -Y (screen down)  = (+0.354, -0.354, -0.866)
    # A unit vector along world +X = (1, 0, 0) projects to:
    #   screen_x = +0.707 (RIGHT), screen_down = +0.354 (DOWN) => EXACTLY SE (down-right)!
    # A unit vector along world +Y = (0, 1, 0) projects to:
    #   screen_x = +0.707 (RIGHT), screen_down = -0.354 (UP)   => EXACTLY NE (up-right)!
    # Since rig front is local +Y:
    #   Z-rot = -90 deg rotates local +Y to world +X => SE (front-right, facing down-right!)
    #   Z-rot =   0 deg keeps   local +Y at world +Y => NE (back-right, facing up-right!)
    angle_specs = [
        ("se", -90.0),
        ("ne", 0.0),
    ]
    anim_specs = [
        ("idle", 2),
        ("walk", 4),
        ("harvest", 4),
    ]
    pass_specs = [
        ("shadow", []),
        ("body", []),
        ("tunic", ["body"]),
        ("helm_iron", ["body", "tunic"]),
        ("tool_pickaxe", ["body", "tunic", "helm_iron"]),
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
