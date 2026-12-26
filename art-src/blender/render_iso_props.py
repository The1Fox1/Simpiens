#!/usr/bin/env python3
"""Headless Blender 5.2 LTS Isometric Prop & Architecture Renderer for ART-2 Pilot (Epic ART Plan 2, ART-2).

Renders high-detail Tactics Ogre 64x32-scale isometric props & walls with true 2:1 orthographic projection,
Hearthlight 3-tone stepped shading, and separated shadow/body/emissive passes:
  1. pilot_forge (64x56, 3 frames: unlit + 2 flickering lit fire frames, layers: shadow, body, emissive)
  2. pilot_stone_wall (64x68, 2 frames: full weathered masonry wall + cutaway stub, layers: body)

These serve as deterministic offline studio plates for ART-2 (and can be replaced 1:1 with Retro Diffusion API v2
outputs via tools/studio/studio_generate.py once RETRO_DIFFUSION_API_KEY is configured).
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


def parse_args() -> argparse.Namespace:
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--out-dir", type=Path, required=True)
    return parser.parse_args(argv)


def srgb_to_linear(c: float) -> float:
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def rgb_lin(r: int, g: int, b: int) -> Tuple[float, float, float, float]:
    return (srgb_to_linear(r / 255.0), srgb_to_linear(g / 255.0), srgb_to_linear(b / 255.0), 1.0)


def make_toon(name: str, stops: List[Tuple[float, Tuple[int, int, int]]]) -> bpy.types.Material:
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


def make_shadow() -> bpy.types.Material:
    mat = bpy.data.materials.new("Mat_Shadow")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = rgb_lin(18, 19, 25)
    mix = nt.nodes.new("ShaderNodeMixShader")
    mix.inputs["Fac"].default_value = 0.45
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(tr.outputs["BSDF"], mix.inputs[1])
    nt.links.new(em.outputs["Emission"], mix.inputs[2])
    nt.links.new(mix.outputs["Shader"], out.inputs["Surface"])
    if hasattr(mat, "blend_method"):
        mat.blend_method = "BLEND"
    return mat


def add_box(
    name: str,
    size: Tuple[float, float, float],
    loc: Tuple[float, float, float],
    mat: bpy.types.Material,
    taper_top: Tuple[float, float] = (1.0, 1.0),
    bevel: float = 0.0,
) -> bpy.types.Object:
    mesh = bpy.data.meshes.new(name)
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
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = loc
    obj.data.materials.append(mat)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def setup_iso_scene(width: int, height: int, pivot_y: int) -> None:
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

    world = bpy.data.worlds.new("PropWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.04, 0.04, 0.05, 1.0)
        bg.inputs["Strength"].default_value = 0.2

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
    up = rot.to_matrix() @ Vector((0.0, 1.0, 0.0))
    shift_px = (pivot_y + 0.5) - (height * 0.5)
    target = up * (shift_px * PX_WORLD)
    cam.location = target - forward * 10.0

    # Key light favoring the LEFT isometric face (+X / -Y faces -> screen left is world -Y face, screen right is world +X face!)
    # Wait: with cam at (+X, -Y, +Z), screen LEFT face of a unit cube is the (-Y) face, screen RIGHT face is the (+X) face, TOP is (+Z)!
    # Aim sun from (-X, -Y, +Z) shining toward (+X, +Y, -Z) so TOP and LEFT (-Y) face are warm lit, RIGHT (+X) face is cool shaded!
    sun_data = bpy.data.lights.new("KeySun", type="SUN")
    sun_data.energy = 3.2
    sun = bpy.data.objects.new("KeySun", sun_data)
    scene.collection.objects.link(sun)
    sun.rotation_euler = Euler((math.radians(48.0), math.radians(-28.0), math.radians(-18.0)), "XYZ")


def render_forge(out_dir: Path) -> None:
    """64x56 Tactics Ogre isometric stone blacksmith forge (3 frames: unlit, lit0, lit1; layers: shadow, body, emissive)."""
    setup_iso_scene(64, 56, pivot_y=41)
    mat_stone = make_toon(
        "ForgeStone",
        [
            (0.00, (52, 54, 62)),
            (0.24, (70, 72, 80)),
            (0.52, (116, 112, 104)),
            (0.80, (144, 136, 122)),
        ],
    )
    mat_dark_stone = make_toon(
        "ForgeRecess",
        [
            (0.00, (30, 25, 22)),
            (0.50, (52, 54, 62)),
        ],
    )
    mat_iron = make_toon(
        "AnvilIron",
        [
            (0.00, (48, 54, 64)),
            (0.32, (76, 84, 98)),
            (0.62, (112, 122, 138)),
            (0.84, (156, 168, 184)),
        ],
    )
    mat_oak = make_toon(
        "AnvilStump",
        [
            (0.00, (54, 36, 22)),
            (0.40, (114, 76, 44)),
            (0.75, (146, 102, 60)),
        ],
    )
    mat_ash = make_toon("ColdAsh", [(0.0, (48, 54, 64)), (0.5, (70, 72, 80))])
    mat_ember_deep = make_flat_emissive("EmberDeep", (194, 74, 28))
    mat_ember_mid = make_flat_emissive("EmberMid", (232, 128, 38))
    mat_ember_hot = make_flat_emissive("EmberHot", (248, 184, 62))
    mat_ember_core = make_flat_emissive("EmberCore", (254, 228, 132))
    mat_hold = make_holdout()
    mat_shad = make_shadow()

    shadow_objs: List[bpy.types.Object] = []
    body_objs: List[bpy.types.Object] = []
    emissive_objs: List[bpy.types.Object] = []
    orig: Dict[bpy.types.Object, bpy.types.Material] = {}

    def reg(bucket: List[bpy.types.Object], obj: bpy.types.Object) -> bpy.types.Object:
        bucket.append(obj)
        orig[obj] = obj.data.materials[0]
        return obj

    # Grounded contact shadow diamond
    reg(shadow_objs, add_box("ForgeShadow", (0.98, 0.98, 0.01), (0.02, -0.02, 0.005), mat_shad))

    # Stepped masonry plinth & hearth body
    reg(body_objs, add_box("Plinth", (0.88, 0.88, 0.13), (-0.02, 0.02, 0.065), mat_stone, bevel=0.012))
    reg(body_objs, add_box("HearthBody", (0.76, 0.72, 0.39), (-0.06, 0.06, 0.32), mat_stone, bevel=0.015))
    # Chimney hood rising cleanly inside 64x56 top margin
    reg(body_objs, add_box("ChimneyBase", (0.34, 0.34, 0.24), (-0.24, 0.24, 0.62), mat_stone, taper_top=(0.82, 0.82), bevel=0.015))
    reg(body_objs, add_box("ChimneyCap", (0.33, 0.33, 0.065), (-0.24, 0.24, 0.76), mat_stone, bevel=0.01))
    # Stone hearth rim lip framing the firepit
    reg(body_objs, add_box("RimBack", (0.78, 0.12, 0.09), (-0.06, 0.36, 0.54), mat_stone, bevel=0.01))
    reg(body_objs, add_box("RimLeft", (0.12, 0.74, 0.09), (-0.38, 0.06, 0.54), mat_stone, bevel=0.01))
    reg(body_objs, add_box("RimFront", (0.78, 0.10, 0.08), (-0.06, -0.25, 0.53), mat_stone, bevel=0.01))
    reg(body_objs, add_box("RimRight", (0.10, 0.74, 0.08), (0.28, 0.06, 0.53), mat_stone, bevel=0.01))
    # Recessed dark firebox opening on front-left (-Y) face
    reg(body_objs, add_box("FireboxRecess", (0.26, 0.08, 0.20), (-0.08, -0.28, 0.23), mat_dark_stone))
    reg(body_objs, add_box("FireboxLintel", (0.34, 0.10, 0.06), (-0.08, -0.29, 0.36), mat_stone, bevel=0.008))

    # Oak stump + forged iron anvil on the front-right ledge (+X, -Y)
    reg(body_objs, add_box("AnvilBlock", (0.26, 0.24, 0.24), (0.30, -0.26, 0.12), mat_oak, bevel=0.012))
    reg(body_objs, add_box("AnvilWaist", (0.18, 0.14, 0.09), (0.30, -0.26, 0.28), mat_iron))
    reg(body_objs, add_box("AnvilFace", (0.28, 0.16, 0.09), (0.30, -0.26, 0.36), mat_iron, bevel=0.008))
    reg(body_objs, add_box("AnvilHorn", (0.14, 0.10, 0.06), (0.46, -0.26, 0.37), mat_iron, taper_top=(0.6, 0.5), bevel=0.006))

    # Cold ash bed (visible on frame 0 unlit)
    ash_bed = reg(body_objs, add_box("ColdAshBed", (0.48, 0.44, 0.06), (-0.05, 0.05, 0.52), mat_ash, bevel=0.01))

    # Glowing coals + flickering tongues (emissive layer, animated on frames 1..2)
    coals_base = reg(emissive_objs, add_box("CoalsBase", (0.46, 0.42, 0.07), (-0.05, 0.05, 0.53), mat_ember_deep, bevel=0.015))
    coals_mid = reg(emissive_objs, add_box("CoalsMid", (0.34, 0.30, 0.09), (-0.05, 0.05, 0.56), mat_ember_mid, taper_top=(0.75, 0.75), bevel=0.015))
    flame_a = reg(emissive_objs, add_box("FlameA", (0.16, 0.16, 0.18), (-0.08, 0.08, 0.64), mat_ember_hot, taper_top=(0.35, 0.35), bevel=0.01))
    flame_b = reg(emissive_objs, add_box("FlameB", (0.11, 0.11, 0.14), (0.04, 0.01, 0.62), mat_ember_core, taper_top=(0.30, 0.30), bevel=0.01))
    arch_glow = reg(emissive_objs, add_box("ArchGlow", (0.18, 0.04, 0.13), (-0.08, -0.305, 0.20), mat_ember_hot, taper_top=(0.7, 0.7), bevel=0.006))

    forge_dir = out_dir / "pilot_forge"
    scene = bpy.context.scene

    for f_idx, mode in enumerate(["unlit", "lit0", "lit1"]):
        lit = mode != "unlit"
        ash_bed.hide_render = lit
        if mode == "lit0":
            flame_a.location = (-0.08, 0.08, 0.64)
            flame_a.scale = (1.0, 1.0, 1.0)
            flame_b.location = (0.04, 0.01, 0.62)
            flame_b.scale = (1.0, 1.0, 1.0)
        elif mode == "lit1":
            flame_a.location = (-0.04, 0.04, 0.68)
            flame_a.scale = (0.85, 0.90, 1.25)
            flame_b.location = (-0.11, 0.10, 0.63)
            flame_b.scale = (1.15, 1.05, 0.90)

        for pass_name in ["shadow", "body", "emissive"]:
            for o in shadow_objs:
                o.hide_render = pass_name != "shadow"
                o.data.materials[0] = orig[o]
            for o in body_objs:
                if o is ash_bed:
                    o.hide_render = (pass_name == "shadow") or lit
                else:
                    o.hide_render = pass_name == "shadow"
                o.data.materials[0] = mat_hold if pass_name == "emissive" else orig[o]
            for o in emissive_objs:
                if pass_name == "emissive":
                    o.hide_render = not lit
                    o.data.materials[0] = orig[o]
                elif pass_name == "body":
                    o.hide_render = not lit
                    o.data.materials[0] = orig[o]
                else:
                    o.hide_render = True

            pdir = forge_dir / pass_name
            pdir.mkdir(parents=True, exist_ok=True)
            scene.render.filepath = str(pdir / f"f{f_idx:02d}_{mode}.png")
            bpy.ops.render.render(write_still=True)


def render_stone_wall(out_dir: Path) -> None:
    """64x68 Tactics Ogre weathered isometric stone wall (2 frames: full rise=36px, cutaway rise=10px)."""
    # Exact Z height for 36 vertical pixels: 36 * PX_WORLD / sin(60 deg)
    z_per_px = PX_WORLD / math.sin(math.radians(60.0))
    wall_dir = out_dir / "pilot_stone_wall" / "body"
    wall_dir.mkdir(parents=True, exist_ok=True)

    for f_idx, (mode, rise_px) in enumerate([("full", 36), ("cutaway", 10)]):
        setup_iso_scene(64, 68, pivot_y=52)
        is_cut = mode == "cutaway"
        mat_stone = make_toon(
            "WallStone",
            [
                (0.00, (52, 54, 62)),
                (0.24, (70, 72, 80)),
                (0.50, (90, 89, 88)),
                (0.74, (116, 112, 104)),
                (0.90, (144, 136, 122)),
            ],
        )
        mat_cap = make_toon(
            "WallCap",
            [(0.0, (52, 54, 62)), (0.5, (70, 72, 80))] if is_cut else [(0.0, (90, 89, 88)), (0.5, (144, 136, 122)), (0.85, (172, 162, 144))],
        )
        mat_moss = make_toon("WallMoss", [(0.0, (42, 62, 38)), (0.45, (64, 90, 50)), (0.8, (92, 122, 64))])
        mat_mortar = make_toon("WallMortar", [(0.0, (30, 25, 22)), (0.6, (52, 54, 62))])

        total_h = rise_px * z_per_px
        # Recessed mortar core so individual bevelled ashlar stones read with crisp seams
        add_box("MortarCore", (0.95, 0.95, total_h * 0.96), (0.0, 0.0, total_h * 0.48), mat_mortar)

        # Courses of flush staggered dressed ashlar masonry blocks (clean thin mortar seams, zero zebra bands)
        mat_stone_warm = make_toon(
            "WallStoneWarm",
            [
                (0.00, (52, 54, 62)),
                (0.24, (70, 72, 80)),
                (0.50, (116, 112, 104)),
                (0.82, (144, 136, 122)),
            ],
        )
        courses = 4 if not is_cut else 1
        course_h = (total_h * 0.87) / courses
        for c in range(courses):
            cz = course_h * (c + 0.5)
            if c % 2 == 0:
                # 2 broad ashlar blocks along each face, flush to +/-0.50 with crisp mortar groove
                spans = [(-0.255, 0.48), (0.255, 0.48)]
            else:
                # 3 staggered stones (half-block, full center, half-block) flush to +/-0.50
                spans = [(-0.375, 0.24), (0.0, 0.48), (0.375, 0.24)]
            for ix, (bx, bw) in enumerate(spans):
                for iy, (by, bh) in enumerate(spans):
                    use_mat = mat_stone_warm if ((c + ix + iy) % 3 == 0) else mat_stone
                    add_box(f"Stone_{c}_{ix}_{iy}", (bw, bh, course_h * 0.93), (bx, by, cz), use_mat, bevel=0.008)

        # Top bevelled coping cap slab
        cap_h = total_h * (0.14 if not is_cut else 0.22)
        add_box("CopingCap", (1.0, 1.0, cap_h), (0.0, 0.0, total_h - cap_h * 0.5), mat_cap, bevel=0.012)

        # Subtle organic moss tufts clinging near mortar joints on full wall
        if not is_cut:
            add_box("MossA", (0.18, 0.05, 0.06), (-0.22, -0.49, total_h * 0.78), mat_moss, bevel=0.01)
            add_box("MossB", (0.12, 0.05, 0.05), (0.24, -0.49, total_h * 0.25), mat_moss, bevel=0.008)

        scene = bpy.context.scene
        scene.render.filepath = str(wall_dir / f"f{f_idx:02d}_{mode}.png")
        bpy.ops.render.render(write_still=True)


def main() -> int:
    args = parse_args()
    out_dir: Path = args.out_dir
    out_dir.mkdir(parents=True, exist_ok=True)
    render_forge(out_dir)
    render_stone_wall(out_dir)
    print(f"BLENDER_PROPS_OK: rendered pilot_forge (64x56) and pilot_stone_wall (64x68) -> {out_dir}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
