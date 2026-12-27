#!/usr/bin/env python3
"""Headless Blender 5.2 LTS Lane B Rig Renderer — Full Tactics Ogre 32x48 16-Layer Modular Crawler (Epic ART Plan 4 Polish).

Builds a deterministic parametric subtly-rounded Tactics Ogre-proportioned adventurer rig with Holdout-occluded
modular paper-doll layers and saves art-src/blender/crawler_pilot.blend:
  - shadow         (ground contact shadow)
  - body           (neutral skin rounded head/neck/arms + leather boots; tinted by LookPalettes.SkinOf)
  - face           (pixel-exact 1x2 dark eyes on SE awake, closed eyelids on sleep/collapsed, empty on NE)
  - trousers       (neutral capsule trousers; tinted by LookPalettes.SecondaryOf)
  - tunic          (rounded Tactics Ogre surcoat + sloping shoulder mantle + belt; tinted by LookPalettes.PrimaryOf)
  - hair_short     (rounded cropped dome + side-swept fringe; tinted by LookPalettes.HairOf)
  - hair_long      (rounded crown + flowing locks framing cheeks; tinted by LookPalettes.HairOf)
  - hair_ponytail  (sleek crown + brass tie + curved trailing ponytail; tinted by LookPalettes.HairOf)
  - hair_curls     (sculpted cluster of soft rounded curls; tinted by LookPalettes.HairOf)
  - hair_mohawk    (bold central ridge over rounded crown; tinted by LookPalettes.HairOf)
  - beard          (rounded jaw beard & moustache for SE front views; tinted by LookPalettes.HairOf)
  - tabard         (guild surcoat tabard & gold emblem over tunic)
  - helm_iron      (neutral-steel kettle-helm dome + brass band + nasal guard; tinted by Worn.Head)
  - armour_coat    (neutral dome pauldrons & curved breastplate; tinted by Worn.Body)
  - tool_pickaxe   (oak + steel delver pickaxe)
  - weapon_blade   (neutral-steel sword + buckler; tinted by Worn.Hand melee)
  - weapon_bow     (oak recurve shortbow + arrow; for Worn.Hand ranged)

Renders 28 orthographic 2:1 isometric frames per layer (14 SE front-right + 14 NE back-right):
  idle (2f), walk (4f), work (4f), seated (1f), sleep (2f), collapsed (1f).
"""

from __future__ import annotations

import argparse
import math
import struct
import sys
import zlib
from pathlib import Path
from typing import Dict, List, Tuple

import bmesh
import bpy
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Euler, Matrix, Vector

PX_WORLD = math.sqrt(2.0) / 64.0
CANVAS_W = 32
CANVAS_H = 48
PIVOT_X = 16
PIVOT_Y = 44
EYE_RGB = (30, 25, 22)  # Hearthlight Umber Outline Deep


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
    smooth: bool = True,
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
    if smooth:
        for p in mesh.polygons:
            p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if material:
        obj.data.materials.append(material)
    return obj


def create_ellipsoid(
    name: str,
    radii: Tuple[float, float, float],
    offset: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    rot_euler: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    segments: int = 14,
    rings: int = 10,
    taper_bottom: float = 1.0,
    taper_top: float = 1.0,
    material: bpy.types.Material | None = None,
) -> bpy.types.Object:
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=1.0)
    rx, ry, rz = radii
    ox, oy, oz = offset
    rot_mat = Euler((math.radians(rot_euler[0]), math.radians(rot_euler[1]), math.radians(rot_euler[2])), "XYZ").to_matrix()
    for v in bm.verts:
        z_norm = v.co.z
        scale_xy = 1.0
        if z_norm < 0.0:
            scale_xy = 1.0 + (taper_bottom - 1.0) * (-z_norm)
        elif z_norm > 0.0:
            scale_xy = 1.0 + (taper_top - 1.0) * z_norm
        p = Vector((v.co.x * rx * scale_xy, v.co.y * ry * scale_xy, v.co.z * rz))
        p = rot_mat @ p
        v.co = Vector((p.x + ox, p.y + oy, p.z + oz))
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if material:
        obj.data.materials.append(material)
    return obj


def create_capsule(
    name: str,
    r_top: float,
    r_bot: float,
    depth: float,
    offset: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    rot_euler: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    segments: int = 12,
    cap_scale: float = 0.55,
    material: bpy.types.Material | None = None,
) -> bpy.types.Object:
    """Tapered rounded capsule with ellipsoid caps for smooth organic limbs, sleeves, boots, and hair locks."""
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=8, radius=1.0)
    half_d = max(0.001, depth * 0.5)
    ox, oy, oz = offset
    rot_mat = Euler((math.radians(rot_euler[0]), math.radians(rot_euler[1]), math.radians(rot_euler[2])), "XYZ").to_matrix()
    for v in bm.verts:
        z_raw = v.co.z
        # Stretch middle band to cylindrical body, compress poles to soft rounded caps
        if abs(z_raw) < 0.72:
            t = (z_raw + 0.72) / 1.44
            r = r_bot + (r_top - r_bot) * t
            z = (t - 0.5) * depth
            xy_scale = 1.0
        else:
            pole_t = (abs(z_raw) - 0.72) / 0.28
            sign = 1.0 if z_raw > 0.0 else -1.0
            r = r_top if sign > 0.0 else r_bot
            # Round radial profile softly toward cap tip
            xy_scale = math.sqrt(max(0.0, 1.0 - pole_t * pole_t * 0.92))
            z = sign * (half_d + r * cap_scale * math.sin(pole_t * math.pi * 0.5))
        # Normalize UV sphere horizontal ring radius out
        horiz = math.hypot(v.co.x, v.co.y)
        if horiz > 1e-6:
            nx, ny = v.co.x / horiz, v.co.y / horiz
        else:
            nx, ny = 0.0, 0.0
        p = Vector((nx * r * xy_scale, ny * r * xy_scale, z))
        p = rot_mat @ p
        v.co = Vector((p.x + ox, p.y + oy, p.z + oz))
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if material:
        obj.data.materials.append(material)
    return obj


def _png_chunk(tag: bytes, data: bytes) -> bytes:
    return struct.pack("!I", len(data)) + tag + data + struct.pack("!I", zlib.crc32(tag + data) & 0xFFFFFFFF)


def write_rgba_png(path: Path, width: int, height: int, pixels: List[Tuple[int, int, int, int]]) -> None:
    raw = bytearray()
    for y in range(height):
        raw.append(0)
        row_start = y * width
        for x in range(width):
            r, g, b, a = pixels[row_start + x]
            raw.extend((r, g, b, a))
    ihdr = struct.pack("!IIBBBBB", width, height, 8, 6, 0, 0, 0)
    idat = zlib.compress(bytes(raw), level=9)
    png = b"\x89PNG\r\n\x1a\n" + _png_chunk(b"IHDR", ihdr) + _png_chunk(b"IDAT", idat) + _png_chunk(b"IEND", b"")
    path.write_bytes(png)


def load_body_alpha_mask(body_png_path: Path) -> List[bool]:
    img = bpy.data.images.load(str(body_png_path), check_existing=False)
    try:
        w, h = img.size[0], img.size[1]
        raw = list(img.pixels[:])
        # Blender image pixels are bottom-to-top; convert to top-to-bottom row index
        mask = [False] * (w * h)
        for y in range(h):
            src_y = h - 1 - y
            for x in range(w):
                a = raw[(src_y * w + x) * 4 + 3]
                mask[y * w + x] = a >= 0.5
        return mask
    finally:
        bpy.data.images.remove(img)


def project_head_point(
    scene: bpy.types.Scene,
    cam: bpy.types.Object,
    head_mat: Matrix,
    local_pt: Tuple[float, float, float],
) -> Tuple[int, int, float, float]:
    world_pt = head_mat @ Vector(local_pt)
    co = world_to_camera_view(scene, cam, world_pt)
    fx = co.x * (CANVAS_W - 1)
    fy = (1.0 - co.y) * (CANVAS_H - 1)
    return int(round(fx)), int(round(fy)), fx, fy


def stamp_face_png(
    out_path: Path,
    scene: bpy.types.Scene,
    cam: bpy.types.Object,
    head_joint: bpy.types.Object,
    body_png_path: Path,
    is_back: bool,
    is_closed_eyes: bool,
    frame_label: str,
) -> None:
    pixels: List[Tuple[int, int, int, int]] = [(0, 0, 0, 0)] * (CANVAS_W * CANVAS_H)
    if is_back:
        write_rgba_png(out_path, CANVAS_W, CANVAS_H, pixels)
        return

    mask = load_body_alpha_mask(body_png_path)

    def inside_body(x: int, y: int) -> bool:
        return 0 <= x < CANVAS_W and 0 <= y < CANVAS_H and mask[y * CANVAS_W + x]

    def set_px(x: int, y: int, rgb: Tuple[int, int, int]) -> bool:
        if inside_body(x, y):
            pixels[y * CANVAS_W + x] = (rgb[0], rgb[1], rgb[2], 255)
            return True
        return False

    depsgraph = bpy.context.evaluated_depsgraph_get()
    head_mat = head_joint.evaluated_get(depsgraph).matrix_world.copy()

    # Anchor points on the front center of the rounded HeadJoint oval (local +Y = face forward)
    # Slightly below brow (z=0.088) so hair fringes and kettle-helm brims never overlap the eyes.
    p1x, p1y, f1x, f1y = project_head_point(scene, cam, head_mat, (-0.038, 0.100, 0.088))
    p2x, p2y, f2x, f2y = project_head_point(scene, cam, head_mat, (0.036, 0.100, 0.088))
    cx, cy, _, _ = project_head_point(scene, cam, head_mat, (0.0, 0.104, 0.088))

    # Sort viewer-left eye first
    if (f1x, f1y) <= (f2x, f2y):
        lx, ly, rx, ry = p1x, p1y, p2x, p2y
    else:
        lx, ly, rx, ry = p2x, p2y, p1x, p1y

    # Pull eyes inside opaque body alpha if a grazing angle clipped one
    def snap_inside(x: int, y: int) -> Tuple[int, int]:
        if inside_body(x, y):
            return x, y
        for step in (1, 2):
            for dx, dy in ((0, 0), (-1 if x > cx else 1, 0), (0, -1 if y > cy else 1), (1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx * step, y + dy * step
                if inside_body(nx, ny):
                    return nx, ny
        return cx, cy

    lx, ly = snap_inside(lx, ly)
    rx, ry = snap_inside(rx, ry)

    # Gently calm the isometric vertical eye tilt so both eyes sit on a natural 0-1 px slope (never a steep 2 px slant)
    if not is_closed_eyes and abs(ry - ly) > 1:
        mid_y = (ly + ry) // 2
        if inside_body(lx, mid_y) and inside_body(rx, mid_y):
            ly = mid_y
            ry = mid_y
        elif ry < ly and inside_body(rx, ly - 1):
            ry = ly - 1
        elif ly < ry and inside_body(lx, ry - 1):
            ly = ry - 1

    # Guarantee crisp visual separation between the two eyes in 3/4 view (at least 1 skin px gap)
    if rx - lx < 2:
        if inside_body(lx - 1, ly) and (rx - (lx - 1)) >= 2:
            lx -= 1
        elif inside_body(rx + 1, ry) and ((rx + 1) - lx) >= 2:
            rx += 1
        elif inside_body(lx - 1, ly) and inside_body(rx + 1, ry):
            lx -= 1
            rx += 1

    # Keep eyes away from the outer silhouette edge so warm skin surrounds them cleanly
    if not inside_body(lx - 1, ly) and inside_body(lx + 1, ly) and (rx - (lx + 1)) >= 2:
        lx += 1
    if not inside_body(rx + 1, ry) and inside_body(rx - 1, ry) and ((rx - 1) - lx) >= 2:
        rx -= 1

    stamped: List[Tuple[int, int]] = []
    if is_closed_eyes:
        # Sleep / collapsed: calm closed horizontal eyelids (1-2 px each, non-touching)
        for ex, ey in ((lx, ly), (rx, ry)):
            if set_px(ex, ey, EYE_RGB):
                stamped.append((ex, ey))
        # Extend outer eyelid pixel if it doesn't touch the other eye or silhouette edge
        if inside_body(lx - 1, ly) and abs((lx - 1) - rx) >= 2:
            if set_px(lx - 1, ly, EYE_RGB):
                stamped.append((lx - 1, ly))
        if inside_body(rx + 1, ry) and abs((rx + 1) - lx) >= 2:
            if set_px(rx + 1, ry, EYE_RGB):
                stamped.append((rx + 1, ry))
    else:
        # Awake SE front-facing poses: crisp 1x2 px dark-umber expressive eyes
        for ex, ey in ((lx, ly), (rx, ry)):
            if set_px(ex, ey, EYE_RGB):
                stamped.append((ex, ey))
            if set_px(ex, ey + 1, EYE_RGB):
                stamped.append((ex, ey + 1))
            elif set_px(ex, ey - 1, EYE_RGB):
                stamped.append((ex, ey - 1))

    write_rgba_png(out_path, CANVAS_W, CANVAS_H, pixels)
    print(f"  FACE {frame_label}: L=({lx},{ly}) R=({rx},{ry}) C=({cx},{cy}) px={len(stamped)} closed={is_closed_eyes}")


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
        "hair_short": [], "hair_long": [], "hair_ponytail": [], "hair_curls": [], "hair_mohawk": [],
        "beard": [], "tabard": [],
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

    # --- LAYER 1: Base Body (subtly rounded oval head/neck/limbs + rounded leather boots) ---
    attach("body", create_ellipsoid("Body_Head", (0.104, 0.106, 0.114), offset=(0.0, 0.0, 0.108), segments=14, rings=10, taper_bottom=0.84, material=mat_neutral_skin), head_j, mat_neutral_skin)
    attach("body", create_ellipsoid("Body_Nose", (0.017, 0.019, 0.021), offset=(0.0, 0.100, 0.096), segments=8, rings=6, material=mat_neutral_skin), head_j, mat_neutral_skin)
    attach("body", create_ellipsoid("Body_EarL", (0.018, 0.015, 0.025), offset=(-0.098, 0.004, 0.104), segments=8, rings=6, material=mat_neutral_skin), head_j, mat_neutral_skin)
    attach("body", create_ellipsoid("Body_EarR", (0.018, 0.015, 0.025), offset=(0.098, 0.004, 0.104), segments=8, rings=6, material=mat_neutral_skin), head_j, mat_neutral_skin)
    attach("body", create_cylinder("Body_Neck", 0.044, 0.056, 0.078, segments=10, offset=(0.0, 0.0, 0.008), material=mat_neutral_skin), head_j, mat_neutral_skin)
    attach("body", create_ellipsoid("Body_Core", (0.108, 0.078, 0.145), offset=(0.0, 0.0, 0.135), segments=12, rings=8, taper_bottom=0.88, material=mat_neutral_skin), torso, mat_neutral_skin)
    for side, knee in [("L", knee_l), ("R", knee_r)]:
        attach("body", create_capsule(f"Body_BootCalf{side}", 0.052, 0.046, 0.145, offset=(0.0, 0.0, -0.072), segments=10, material=mat_boots), knee, mat_boots)
        attach("body", create_ellipsoid(f"Body_BootFoot{side}", (0.052, 0.080, 0.033), offset=(0.0, 0.032, -0.140), segments=10, rings=8, material=mat_boots), knee, mat_boots)
    for side, sh, elb in [("L", sh_l, elb_l), ("R", sh_r, elb_r)]:
        attach("body", create_capsule(f"Body_UpperArm{side}", 0.046, 0.040, 0.128, offset=(0.0, 0.0, -0.064), segments=10, material=mat_neutral_skin), sh, mat_neutral_skin)
        attach("body", create_capsule(f"Body_Forearm{side}", 0.040, 0.036, 0.112, offset=(0.0, 0.0, -0.054), segments=10, material=mat_neutral_skin), elb, mat_neutral_skin)
        attach("body", create_ellipsoid(f"Body_Hand{side}", (0.042, 0.044, 0.038), offset=(0.0, 0.012, -0.115), segments=10, rings=8, material=mat_boots), elb, mat_boots)

    # --- LAYER 2: Trousers (rounded capsule legs, tinted by LookPalettes.SecondaryOf) ---
    attach("trousers", create_ellipsoid("Trousers_Pelvis", (0.116, 0.084, 0.068), offset=(0.0, 0.0, 0.002), segments=12, rings=8, material=mat_neutral_cloth), pelvis, mat_neutral_cloth)
    for side, hip in [("L", hip_l), ("R", hip_r)]:
        attach("trousers", create_capsule(f"Trousers_Thigh{side}", 0.056, 0.048, 0.165, offset=(0.0, 0.0, -0.065), segments=10, material=mat_neutral_cloth), hip, mat_neutral_cloth)

    # --- LAYER 3: Rounded Tactics Ogre Tunic, Sloping Mantle & Waist Belt (tinted by LookPalettes.PrimaryOf) ---
    attach("tunic", create_ellipsoid("Tunic_Chest", (0.138, 0.098, 0.148), offset=(0.0, 0.0, 0.142), segments=14, rings=10, taper_bottom=0.86, material=mat_neutral_cloth), torso, mat_neutral_cloth)
    attach("tunic", create_cylinder("Tunic_Skirt", 0.114, 0.148, 0.155, segments=14, offset=(0.0, 0.0, -0.030), material=mat_neutral_cloth), pelvis, mat_neutral_cloth)
    # Rounded sloping shoulder mantle eliminates boxy 90-degree brick shoulders
    attach("tunic", create_ellipsoid("Tunic_Mantle", (0.184, 0.120, 0.062), offset=(0.0, -0.014, 0.238), segments=14, rings=10, taper_top=0.92, material=mat_neutral_cloth), torso, mat_neutral_cloth)
    attach("tunic", create_ellipsoid("Tunic_CapeBack", (0.136, 0.038, 0.138), offset=(0.0, -0.102, 0.116), rot_euler=(10.0, 0.0, 0.0), segments=12, rings=8, taper_top=0.84, taper_bottom=1.10, material=mat_neutral_cloth), torso, mat_neutral_cloth)
    for side, sh in [("L", sh_l), ("R", sh_r)]:
        attach("tunic", create_capsule(f"Tunic_Sleeve{side}", 0.056, 0.048, 0.108, offset=(0.0, 0.0, -0.042), segments=10, material=mat_neutral_cloth), sh, mat_neutral_cloth)
    attach("tunic", create_cylinder("Tunic_Belt", 0.128, 0.130, 0.044, segments=14, offset=(0.0, 0.0, 0.042), material=mat_belt), pelvis, mat_belt)
    attach("tunic", create_box("Tunic_Buckle", (0.062, 0.034, 0.048), offset=(0.0, 0.114, 0.042), bevel=0.006, material=mat_brass), pelvis, mat_brass)

    # --- LAYER 4A: Short Adventurer Hair (crop / side-part: rounded dome + side-swept fringe cleanly above eye line) ---
    attach("hair_short", create_ellipsoid("HairShort_Crown", (0.112, 0.114, 0.066), offset=(0.0, -0.010, 0.180), segments=14, rings=8, taper_top=0.90, material=mat_neutral_cloth), head_j, mat_neutral_cloth)
    attach("hair_short", create_ellipsoid("HairShort_Back", (0.108, 0.072, 0.094), offset=(0.0, -0.056, 0.108), segments=12, rings=8, taper_bottom=0.88, material=mat_neutral_cloth), head_j, mat_neutral_cloth)
    attach("hair_short", create_ellipsoid("HairShort_Fringe", (0.086, 0.032, 0.024), offset=(-0.012, 0.076, 0.174), rot_euler=(0.0, 6.0, 0.0), segments=10, rings=6, material=mat_neutral_cloth), head_j, mat_neutral_cloth)

    # --- LAYER 4B: Long Flowing Hair (long / braids: rounded crown + flowing back mass + outer cheek locks) ---
    attach("hair_long", create_ellipsoid("HairLong_Crown", (0.115, 0.116, 0.070), offset=(0.0, -0.008, 0.182), segments=14, rings=8, taper_top=0.90, material=mat_neutral_cloth), head_j, mat_neutral_cloth)
    attach("hair_long", create_ellipsoid("HairLong_LocksBack", (0.122, 0.078, 0.145), offset=(0.0, -0.066, 0.054), segments=12, rings=10, taper_top=0.88, taper_bottom=1.08, material=mat_neutral_cloth), head_j, mat_neutral_cloth)
    attach("hair_long", create_capsule("HairLong_SideL", 0.029, 0.024, 0.155, offset=(-0.104, -0.020, 0.068), rot_euler=(6.0, 4.0, 0.0), segments=8, material=mat_neutral_cloth), head_j, mat_neutral_cloth)
    attach("hair_long", create_capsule("HairLong_SideR", 0.029, 0.024, 0.155, offset=(0.104, -0.020, 0.068), rot_euler=(6.0, -4.0, 0.0), segments=8, material=mat_neutral_cloth), head_j, mat_neutral_cloth)

    # --- LAYER 4C: Ponytail / Bun (sleek rounded crown + brass hair tie + arching tapered ponytail) ---
    attach("hair_ponytail", create_ellipsoid("HairPony_Crown", (0.111, 0.112, 0.066), offset=(0.0, -0.008, 0.180), segments=14, rings=8, taper_top=0.90, material=mat_neutral_cloth), head_j, mat_neutral_cloth)
    attach("hair_ponytail", create_ellipsoid("HairPony_Back", (0.104, 0.066, 0.088), offset=(0.0, -0.056, 0.116), segments=12, rings=8, material=mat_neutral_cloth), head_j, mat_neutral_cloth)
    attach("hair_ponytail", create_ellipsoid("HairPony_Band", (0.036, 0.028, 0.032), offset=(0.0, -0.118, 0.132), segments=8, rings=6, material=mat_brass), head_j, mat_brass)
    attach("hair_ponytail", create_capsule("HairPony_Tail", 0.042, 0.022, 0.185, offset=(0.0, -0.168, 0.052), rot_euler=(28.0, 0.0, 0.0), segments=10, material=mat_neutral_cloth), head_j, mat_neutral_cloth)

    # --- LAYER 4D: Curls / Coils (cluster of soft rounded puffs framing crown & temples, face open) ---
    attach("hair_curls", create_ellipsoid("HairCurls_Top", (0.112, 0.114, 0.068), offset=(0.0, -0.008, 0.186), segments=12, rings=8, material=mat_neutral_cloth), head_j, mat_neutral_cloth)
    curl_specs = [
        ("C1", (0.054, 0.052, 0.048), (-0.070, 0.028, 0.190)),
        ("C2", (0.056, 0.054, 0.050), (0.062, 0.030, 0.192)),
        ("C3", (0.060, 0.058, 0.056), (0.0, -0.012, 0.218)),
        ("C4", (0.052, 0.054, 0.052), (-0.098, -0.014, 0.156)),
        ("C5", (0.052, 0.054, 0.052), (0.098, -0.014, 0.156)),
        ("C6", (0.056, 0.058, 0.056), (-0.068, -0.078, 0.132)),
        ("C7", (0.056, 0.058, 0.056), (0.068, -0.078, 0.132)),
        ("C8", (0.064, 0.056, 0.062), (0.0, -0.092, 0.096)),
    ]
    for cname, radii, off in curl_specs:
        attach("hair_curls", create_ellipsoid(f"HairCurls_{cname}", radii, offset=off, segments=10, rings=7, material=mat_neutral_cloth), head_j, mat_neutral_cloth)

    # --- LAYER 4E: Mohawk (sculpted tapered central crest over shaved crown sides) ---
    mohawk_specs = [
        ("M1", (0.030, 0.044, 0.054), (0.0, 0.052, 0.228), (-18.0, 0.0, 0.0)),
        ("M2", (0.034, 0.052, 0.066), (0.0, 0.008, 0.246), (-6.0, 0.0, 0.0)),
        ("M3", (0.032, 0.052, 0.060), (0.0, -0.046, 0.228), (18.0, 0.0, 0.0)),
        ("M4", (0.028, 0.046, 0.050), (0.0, -0.088, 0.178), (48.0, 0.0, 0.0)),
        ("M5", (0.024, 0.040, 0.046), (0.0, -0.104, 0.120), (74.0, 0.0, 0.0)),
    ]
    for mname, radii, off, reul in mohawk_specs:
        attach("hair_mohawk", create_ellipsoid(f"HairMohawk_{mname}", radii, offset=off, rot_euler=reul, segments=10, rings=7, taper_top=0.65, material=mat_neutral_cloth), head_j, mat_neutral_cloth)

    # --- LAYER 4F: Beard & Moustache (snug lower jaw beard & moustache leaving crisp cheek skin under eyes) ---
    attach("beard", create_ellipsoid("Beard_Jaw", (0.082, 0.062, 0.056), offset=(0.0, 0.046, 0.020), segments=12, rings=8, taper_bottom=0.68, material=mat_neutral_cloth), head_j, mat_neutral_cloth)
    attach("beard", create_ellipsoid("Beard_Moustache", (0.054, 0.024, 0.016), offset=(0.0, 0.094, 0.048), segments=10, rings=6, material=mat_neutral_cloth), head_j, mat_neutral_cloth)

    # --- LAYER 5: Guild Tabard (navy surcoat front/back sash draping cleanly over rounded tunic & cuirass) ---
    attach("tabard", create_box("Tabard_Front", (0.148, 0.042, 0.34), offset=(0.0, 0.118, 0.112), taper_top=(0.92, 1.0), taper_bot=(1.08, 1.0), bevel=0.012, material=mat_guild_navy), torso, mat_guild_navy)
    attach("tabard", create_box("Tabard_Back", (0.156, 0.042, 0.34), offset=(0.0, -0.122, 0.112), taper_top=(0.92, 1.0), taper_bot=(1.08, 1.0), bevel=0.012, material=mat_guild_navy), torso, mat_guild_navy)
    attach("tabard", create_box("Tabard_CrestF", (0.072, 0.024, 0.082), offset=(0.0, 0.136, 0.165), bevel=0.008, material=mat_brass), torso, mat_brass)
    attach("tabard", create_box("Tabard_CrestB", (0.072, 0.024, 0.082), offset=(0.0, -0.140, 0.165), bevel=0.008, material=mat_brass), torso, mat_brass)

    # --- LAYER 6: Modular Armour / Coat Overlay (curved breastplate + dome-rounded pauldrons tinted by Worn.Body) ---
    attach("armour_coat", create_ellipsoid("Armour_Cuirass", (0.152, 0.110, 0.136), offset=(0.0, 0.0, 0.154), segments=14, rings=10, taper_bottom=0.88, material=mat_neutral_metal), torso, mat_neutral_metal)
    attach("armour_coat", create_ellipsoid("Armour_PauldronL", (0.078, 0.084, 0.068), offset=(-0.032, 0.0, 0.024), rot_euler=(0.0, 14.0, 0.0), segments=12, rings=8, material=mat_neutral_metal), sh_l, mat_neutral_metal)
    attach("armour_coat", create_ellipsoid("Armour_PauldronR", (0.078, 0.084, 0.068), offset=(0.032, 0.0, 0.024), rot_euler=(0.0, -14.0, 0.0), segments=12, rings=8, material=mat_neutral_metal), sh_r, mat_neutral_metal)
    attach("armour_coat", create_cylinder("Armour_Trim", 0.136, 0.140, 0.042, segments=14, offset=(0.0, 0.0, 0.048), material=mat_brass), pelvis, mat_brass)

    # --- LAYER 7: Modular Iron Kettle-Helm (rounded dome raised cleanly so SE eyes pop beneath brim) ---
    attach("helm_iron", create_ellipsoid("Helm_Dome", (0.118, 0.120, 0.086), offset=(0.0, -0.004, 0.210), segments=14, rings=10, taper_top=0.82, material=mat_neutral_metal), head_j, mat_neutral_metal)
    attach("helm_iron", create_ellipsoid("Helm_Crown", (0.036, 0.036, 0.028), offset=(0.0, 0.0, 0.286), segments=10, rings=6, material=mat_neutral_metal), head_j, mat_neutral_metal)
    attach("helm_iron", create_cylinder("Helm_Brim", 0.128, 0.152, 0.032, segments=14, offset=(0.0, -0.002, 0.172), material=mat_neutral_metal), head_j, mat_neutral_metal)
    attach("helm_iron", create_cylinder("Helm_BrassBand", 0.126, 0.130, 0.024, segments=14, offset=(0.0, -0.002, 0.186), material=mat_brass), head_j, mat_brass)
    attach("helm_iron", create_box("Helm_Nasal", (0.020, 0.026, 0.038), offset=(0.0, 0.112, 0.146), bevel=0.004, material=mat_neutral_metal), head_j, mat_neutral_metal)
    attach("helm_iron", create_ellipsoid("Helm_NeckGuard", (0.098, 0.038, 0.046), offset=(0.0, -0.092, 0.106), segments=10, rings=6, material=mat_neutral_metal), head_j, mat_neutral_metal)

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
        ("hair_ponytail", ["body", "trousers", "tunic"]),
        ("hair_curls", ["body", "trousers", "tunic"]),
        ("hair_mohawk", ["body", "trousers", "tunic"]),
        ("beard", ["body", "trousers", "tunic"]),
        ("tabard", ["body", "trousers", "tunic"]),
        ("armour_coat", ["body", "trousers", "tunic"]),
        ("helm_iron", ["body", "trousers", "tunic", "armour_coat"]),
        ("tool_pickaxe", ["body", "trousers", "tunic", "armour_coat", "helm_iron"]),
        ("weapon_blade", ["body", "trousers", "tunic", "armour_coat", "helm_iron"]),
        ("weapon_bow", ["body", "trousers", "tunic", "armour_coat", "helm_iron"]),
    ]

    scene = bpy.context.scene
    cam = scene.camera
    face_dir = out_dir / "face"
    face_dir.mkdir(parents=True, exist_ok=True)
    frame_global = 0
    for angle_name, facing_deg in angle_specs:
        is_back = angle_name == "ne"
        for anim_name, frame_count in anim_specs:
            is_closed_eyes = anim_name in ("sleep", "collapsed")
            for f_idx in range(frame_count):
                apply_pose(joints, anim_name, f_idx, facing_deg)
                bpy.context.view_layer.update()
                body_png = None
                for layer_name, holdouts in pass_specs:
                    set_layer_pass(layer_name, holdouts, layers, orig_mats, mat_holdout)
                    layer_dir = out_dir / layer_name
                    layer_dir.mkdir(parents=True, exist_ok=True)
                    frame_path = layer_dir / f"f{frame_global:02d}_{angle_name}_{anim_name}_{f_idx}.png"
                    scene.render.filepath = str(frame_path)
                    bpy.ops.render.render(write_still=True)
                    if layer_name == "body":
                        body_png = frame_path
                face_path = face_dir / f"f{frame_global:02d}_{angle_name}_{anim_name}_{f_idx}.png"
                assert body_png is not None
                stamp_face_png(
                    face_path,
                    scene,
                    cam,
                    joints["head"],
                    body_png,
                    is_back=is_back,
                    is_closed_eyes=is_closed_eyes,
                    frame_label=f"f{frame_global:02d}_{angle_name}_{anim_name}_{f_idx}",
                )
                frame_global += 1

    print(f"BLENDER_RIG_OK: rendered {frame_global} frames x {len(pass_specs) + 1} passes -> {out_dir}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
