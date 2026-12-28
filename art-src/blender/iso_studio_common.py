#!/usr/bin/env python3
"""Shared headless Blender 5.2 LTS helpers for Simpiens ART-4B Tactics Ogre 64x32 isometric assets.

Camera conventions match render_iso_rig.py and render_iso_props.py:
  - Orthographic 2:1 isometric angle: Euler((60 deg, 0, 45 deg), 'XYZ')
  - Texel density: PX_WORLD = sqrt(2) / 64 (1 tile = 64x32 px)
  - Screen RIGHT = world (+1, +1, 0); Screen DOWN = world (+1, -1, 0); Screen SE = world (+1, 0, 0)
  - Warm top-left key sun favoring TOP (+Z) and LEFT (-Y) faces, shading RIGHT (+X) face cool.
"""

from __future__ import annotations

import math
from pathlib import Path
from typing import Dict, List, Optional, Sequence, Tuple

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

PX_WORLD = math.sqrt(2.0) / 64.0


def srgb_to_linear(c: float) -> float:
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def rgb_lin(r: int, g: int, b: int) -> Tuple[float, float, float, float]:
    return (srgb_to_linear(r / 255.0), srgb_to_linear(g / 255.0), srgb_to_linear(b / 255.0), 1.0)


def make_toon(name: str, stops: Sequence[Tuple[float, Tuple[int, int, int]]]) -> bpy.types.Material:
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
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
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(diff.outputs["BSDF"], s2r.inputs["Shader"])
    nt.links.new(s2r.outputs["Color"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], em.inputs["Color"])
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    return mat


def make_flat_emissive(name: str, rgb: Tuple[int, int, int]) -> bpy.types.Material:
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = rgb_lin(*rgb)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    return mat


def make_holdout() -> bpy.types.Material:
    mat = bpy.data.materials.new("Mat_Holdout")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    h = nt.nodes.new("ShaderNodeHoldout")
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(h.outputs["Holdout"], out.inputs["Surface"])
    return mat


def make_shadow(alpha: float = 0.44) -> bpy.types.Material:
    mat = bpy.data.materials.new("Mat_Shadow")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = rgb_lin(18, 19, 25)
    mix = nt.nodes.new("ShaderNodeMixShader")
    mix.inputs["Fac"].default_value = alpha
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(tr.outputs["BSDF"], mix.inputs[1])
    nt.links.new(em.outputs["Emission"], mix.inputs[2])
    nt.links.new(mix.outputs["Shader"], out.inputs["Surface"])
    if hasattr(mat, "blend_method"):
        mat.blend_method = "BLEND"
    return mat


def setup_iso_scene(width: int, height: int, pivot_y: int, pivot_x: Optional[int] = None) -> bpy.types.Scene:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = width
    scene.render.resolution_y = height
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.filter_size = 0.01
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    if hasattr(scene.eevee, "taa_render_samples"):
        scene.eevee.taa_render_samples = 1
    if hasattr(scene.eevee, "use_shadows"):
        scene.eevee.use_shadows = False

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.04, 0.04, 0.05, 1.0)
        bg.inputs["Strength"].default_value = 0.22

    cam_data = bpy.data.cameras.new("IsoCam")
    cam_data.type = "ORTHO"
    cam_data.sensor_fit = "HORIZONTAL"
    cam_data.ortho_scale = width * PX_WORLD
    cam = bpy.data.objects.new("IsoCam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam

    rot = Euler((math.radians(60.0), 0.0, math.radians(45.0)), "XYZ")
    cam.rotation_euler = rot
    forward = rot.to_matrix() @ Vector((0.0, 0.0, -1.0))
    right = rot.to_matrix() @ Vector((1.0, 0.0, 0.0))
    up = rot.to_matrix() @ Vector((0.0, 1.0, 0.0))

    px = width * 0.5 if pivot_x is None else pivot_x + 0.5
    shift_x = (width * 0.5) - px
    shift_y = (pivot_y + 0.5) - (height * 0.5)
    target = right * (shift_x * PX_WORLD) + up * (shift_y * PX_WORLD)
    cam.location = target - forward * 12.0

    sun_data = bpy.data.lights.new("KeySun", type="SUN")
    sun_data.energy = 3.2
    sun = bpy.data.objects.new("KeySun", sun_data)
    scene.collection.objects.link(sun)
    sun.rotation_euler = Euler((math.radians(48.0), math.radians(-28.0), math.radians(-18.0)), "XYZ")
    return scene


def _link_obj(name: str, bm: bmesh.types.BMesh, loc: Tuple[float, float, float], rot_deg: Tuple[float, float, float], mat: bpy.types.Material, parent: Optional[bpy.types.Object] = None) -> bpy.types.Object:
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = loc
    obj.rotation_euler = Euler((math.radians(rot_deg[0]), math.radians(rot_deg[1]), math.radians(rot_deg[2])), "XYZ")
    obj.data.materials.append(mat)
    bpy.context.scene.collection.objects.link(obj)
    if parent is not None:
        obj.parent = parent
    return obj


def add_box(
    name: str,
    size: Tuple[float, float, float],
    loc: Tuple[float, float, float],
    mat: bpy.types.Material,
    taper_top: Tuple[float, float] = (1.0, 1.0),
    bevel: float = 0.0,
    rot_deg: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    parent: Optional[bpy.types.Object] = None,
) -> bpy.types.Object:
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    sx, sy, sz = size
    for v in bm.verts:
        tx, ty = taper_top if v.co.z > 0 else (1.0, 1.0)
        v.co.x *= sx * tx
        v.co.y *= sy * ty
        v.co.z *= sz
    if bevel > 0.0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
    return _link_obj(name, bm, loc, rot_deg, mat, parent)


def add_cylinder(
    name: str,
    r_bottom: float,
    r_top: float,
    depth: float,
    loc: Tuple[float, float, float],
    mat: bpy.types.Material,
    segments: int = 10,
    rot_deg: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    parent: Optional[bpy.types.Object] = None,
) -> bpy.types.Object:
    bm = bmesh.new()
    bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segments,
        radius1=r_bottom,
        radius2=r_top,
        depth=depth,
    )
    return _link_obj(name, bm, loc, rot_deg, mat, parent)


def add_ellipsoid(
    name: str,
    radii: Tuple[float, float, float],
    loc: Tuple[float, float, float],
    mat: bpy.types.Material,
    subdivisions: int = 2,
    rot_deg: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    parent: Optional[bpy.types.Object] = None,
) -> bpy.types.Object:
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdivisions, radius=1.0)
    rx, ry, rz = radii
    for v in bm.verts:
        v.co.x *= rx
        v.co.y *= ry
        v.co.z *= rz
    return _link_obj(name, bm, loc, rot_deg, mat, parent)


def add_shadow_disc(rx: float, ry: float, mat: bpy.types.Material, loc: Tuple[float, float, float] = (0.0, 0.0, 0.005)) -> bpy.types.Object:
    return add_cylinder("ShadowDisc", 1.0, 1.0, 0.008, loc, mat, segments=16)


def make_shadow_ellipse(rx: float, ry: float, mat: bpy.types.Material, loc: Tuple[float, float, float] = (0.02, -0.02, 0.006)) -> bpy.types.Object:
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=16, radius1=1.0, radius2=1.0, depth=0.008)
    for v in bm.verts:
        v.co.x *= rx
        v.co.y *= ry
    return _link_obj("ShadowEllipse", bm, loc, (0.0, 0.0, 0.0), mat)


def make_empty(name: str, loc: Tuple[float, float, float] = (0.0, 0.0, 0.0), parent: Optional[bpy.types.Object] = None) -> bpy.types.Object:
    emp = bpy.data.objects.new(name, None)
    emp.location = loc
    bpy.context.scene.collection.objects.link(emp)
    if parent is not None:
        emp.parent = parent
    return emp


class PassBucket:
    """Tracks shadow, body, and emissive objects for crisp separated multi-pass renders."""

    def __init__(self, mat_hold: bpy.types.Material) -> None:
        self.mat_hold = mat_hold
        self.shadow: List[bpy.types.Object] = []
        self.body: List[bpy.types.Object] = []
        self.emissive: List[bpy.types.Object] = []
        self.orig_mat: Dict[bpy.types.Object, bpy.types.Material] = {}

    def add_shadow(self, obj: bpy.types.Object) -> bpy.types.Object:
        self.shadow.append(obj)
        self.orig_mat[obj] = obj.data.materials[0]
        return obj

    def add_body(self, obj: bpy.types.Object) -> bpy.types.Object:
        self.body.append(obj)
        self.orig_mat[obj] = obj.data.materials[0]
        return obj

    def add_emissive(self, obj: bpy.types.Object) -> bpy.types.Object:
        self.emissive.append(obj)
        self.orig_mat[obj] = obj.data.materials[0]
        return obj

    def render_frame(
        self,
        out_dir: Path,
        frame_idx: int,
        label: str,
        emissive_active: bool = True,
        has_emissive_pass: bool = True,
        hidden_override: Optional[set] = None,
    ) -> None:
        hidden = hidden_override or set()
        scene = bpy.context.scene
        passes = ["shadow", "body", "emissive"] if has_emissive_pass else ["shadow", "body"]
        for pass_name in passes:
            for o in self.shadow:
                o.hide_render = (pass_name != "shadow") or (o in hidden)
                o.data.materials[0] = self.orig_mat[o]
            for o in self.body:
                o.hide_render = (pass_name == "shadow") or (o in hidden)
                o.data.materials[0] = self.mat_hold if pass_name == "emissive" else self.orig_mat[o]
            for o in self.emissive:
                if o in hidden or not emissive_active:
                    o.hide_render = True
                elif pass_name == "emissive":
                    o.hide_render = False
                    o.data.materials[0] = self.orig_mat[o]
                elif pass_name == "body":
                    o.hide_render = False
                    o.data.materials[0] = self.orig_mat[o]
                else:
                    o.hide_render = True

            pdir = out_dir / pass_name
            pdir.mkdir(parents=True, exist_ok=True)
            scene.render.filepath = str(pdir / f"f{frame_idx:02d}_{label}.png")
            bpy.ops.render.render(write_still=True)


# Reusable Hearthlight & Deep Stone toon ramps (strictly aligned with art-src/palettes/hearthlight.gpl)
def mat_stone_warm() -> bpy.types.Material:
    return make_toon("StoneWarm", [(0.00, (52, 54, 62)), (0.24, (70, 72, 80)), (0.50, (116, 112, 104)), (0.80, (144, 136, 122))])


def mat_stone_cool() -> bpy.types.Material:
    return make_toon("StoneCool", [(0.00, (38, 40, 48)), (0.28, (62, 66, 76)), (0.58, (94, 100, 112)), (0.84, (128, 134, 146))])


def mat_stone_dark() -> bpy.types.Material:
    return make_toon("StoneDark", [(0.00, (24, 24, 30)), (0.45, (48, 50, 58)), (0.82, (74, 76, 86))])


def mat_oak() -> bpy.types.Material:
    return make_toon("Oak", [(0.00, (54, 36, 22)), (0.28, (88, 58, 34)), (0.60, (124, 84, 48)), (0.85, (154, 110, 66))])


def mat_oak_dark() -> bpy.types.Material:
    return make_toon("OakDark", [(0.00, (38, 26, 18)), (0.40, (66, 44, 28)), (0.78, (96, 66, 40))])


def mat_iron() -> bpy.types.Material:
    return make_toon("Iron", [(0.00, (40, 44, 54)), (0.30, (68, 74, 88)), (0.62, (104, 114, 130)), (0.85, (152, 164, 180))])


def mat_brass() -> bpy.types.Material:
    return make_toon("Brass", [(0.00, (98, 70, 32)), (0.35, (160, 118, 50)), (0.68, (214, 168, 74)), (0.88, (242, 206, 112))])


def mat_copper() -> bpy.types.Material:
    return make_toon("Copper", [(0.00, (92, 46, 30)), (0.32, (148, 76, 46)), (0.64, (198, 114, 68)), (0.86, (230, 152, 98))])


def mat_moss() -> bpy.types.Material:
    return make_toon("Moss", [(0.00, (38, 56, 34)), (0.38, (64, 92, 50)), (0.74, (96, 128, 66))])


def mat_foliage() -> bpy.types.Material:
    return make_toon("Foliage", [(0.00, (34, 54, 34)), (0.34, (58, 90, 48)), (0.66, (86, 124, 64)), (0.88, (118, 156, 84))])


def mat_linen() -> bpy.types.Material:
    return make_toon("Linen", [(0.00, (124, 114, 100)), (0.36, (176, 164, 144)), (0.70, (216, 206, 186)), (0.90, (238, 230, 212))])


def mat_crimson() -> bpy.types.Material:
    return make_toon("Crimson", [(0.00, (82, 26, 28)), (0.35, (136, 42, 40)), (0.68, (186, 66, 56)), (0.88, (218, 98, 82))])


def mat_slate_blue() -> bpy.types.Material:
    return make_toon("SlateBlue", [(0.00, (38, 52, 74)), (0.36, (64, 86, 118)), (0.70, (96, 124, 158)), (0.88, (132, 160, 192))])


def mat_straw() -> bpy.types.Material:
    return make_toon("Straw", [(0.00, (112, 86, 44)), (0.35, (164, 130, 68)), (0.70, (206, 170, 96)), (0.90, (228, 198, 126))])
