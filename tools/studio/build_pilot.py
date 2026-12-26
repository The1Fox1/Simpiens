#!/usr/bin/env python3
"""End-to-end ART-3 Modular Asset Builder (Blender -> Aseprite Lua -> Sprite Linter -> Review Strips).

Produces all 13 committed Tactics Ogre-scale .aseprite assets under art-src/:
  Crawlers (32x48, 28 frames = 14 SE + 14 NE across idle/walk/work/seated/sleep/collapsed):
    - art-src/crawlers/crawler_body.aseprite        (shadow + body)
    - art-src/crawlers/crawler_trousers.aseprite    (body)
    - art-src/crawlers/crawler_tunic.aseprite       (body)
    - art-src/crawlers/crawler_hair_short.aseprite  (body)
    - art-src/crawlers/crawler_hair_long.aseprite   (body)
    - art-src/crawlers/crawler_tabard.aseprite      (body)
    - art-src/crawlers/crawler_armour_coat.aseprite (body)
    - art-src/crawlers/crawler_helm_iron.aseprite   (body)
    - art-src/crawlers/crawler_tool_pickaxe.aseprite (body)
    - art-src/crawlers/crawler_weapon_blade.aseprite (body)
    - art-src/crawlers/crawler_weapon_bow.aseprite   (body)
  Props & Architecture (64x32 scale):
    - art-src/props/pilot_forge.aseprite            (64x56, 3 frames: unlit + lit0..1, shadow+body+emissive)
    - art-src/terrain/pilot_stone_wall.aseprite     (64x68, 2 frames: full + cutaway, body)
"""

from __future__ import annotations

import subprocess
import sys
from pathlib import Path
from typing import List

from studio_config import find_blender, find_repo_root, load_gpl_palette
from studio_generate import pack_aseprite
from studio_lint import lint_aseprite
from studio_review import build_review_sheet

UMBER_OUTLINE = [30, 25, 22]

# 14 frames per angle: idle(2), walk(4), work(4), seated(1), sleep(2), collapsed(1)
HALF_DURATIONS = [420, 420, 145, 145, 145, 145, 135, 135, 135, 135, 500, 650, 650, 1000]
CRAWLER_DURATIONS = HALF_DURATIONS + HALF_DURATIONS

CRAWLER_TAGS = [
    {"name": "idle_se",      "from": 0,  "to": 1,  "direction": "forward"},
    {"name": "walk_se",      "from": 2,  "to": 5,  "direction": "forward"},
    {"name": "work_se",      "from": 6,  "to": 9,  "direction": "forward"},
    {"name": "seated_se",    "from": 10, "to": 10, "direction": "forward"},
    {"name": "sleep_se",     "from": 11, "to": 12, "direction": "forward"},
    {"name": "collapsed_se", "from": 13, "to": 13, "direction": "forward"},
    {"name": "idle_ne",      "from": 14, "to": 15, "direction": "forward"},
    {"name": "walk_ne",      "from": 16, "to": 19, "direction": "forward"},
    {"name": "work_ne",      "from": 20, "to": 23, "direction": "forward"},
    {"name": "seated_ne",    "from": 24, "to": 24, "direction": "forward"},
    {"name": "sleep_ne",     "from": 25, "to": 26, "direction": "forward"},
    {"name": "collapsed_ne", "from": 27, "to": 27, "direction": "forward"},
]

FRAME_COUNT = 28


def _sorted_frames(folder: Path, expected: int) -> List[str]:
    files = sorted(folder.glob("f*.png"))
    if len(files) != expected:
        raise RuntimeError(f"Expected {expected} PNG frames in {folder}, found {len(files)}")
    return [str(p) for p in files]


def main() -> int:
    root = find_repo_root()
    blender = find_blender(root)
    if not blender:
        raise RuntimeError("Blender binary not found.")

    rig_out = root / "art-src" / "scratch" / "art3_rig"
    props_out = root / "art-src" / "scratch" / "art3_props"
    blend_path = root / "art-src" / "blender" / "crawler_pilot.blend"

    print("=== [1/4] Rendering Full 11-Layer Tactics Ogre 32x48 Modular Crawler Rig in Blender ===")
    subprocess.run(
        [
            str(blender),
            "-b",
            "--python",
            str(root / "art-src" / "blender" / "render_iso_rig.py"),
            "--",
            "--out-dir",
            str(rig_out),
            "--save-blend",
            str(blend_path),
        ],
        check=True,
    )

    print("=== [2/4] Rendering Tactics Ogre 64x56 Forge & 64x68 Stone Wall Plates in Blender ===")
    subprocess.run(
        [
            str(blender),
            "-b",
            "--python",
            str(root / "art-src" / "blender" / "render_iso_props.py"),
            "--",
            "--out-dir",
            str(props_out),
        ],
        check=True,
    )

    print("=== [3/4] Post-Processing & Packing 13 .aseprite Sources via Headless Aseprite Lua ===")
    crawlers_dir = root / "art-src" / "crawlers"
    props_dir = root / "art-src" / "props"
    terrain_dir = root / "art-src" / "terrain"

    body_ase = pack_aseprite(
        root,
        crawlers_dir / "crawler_body.aseprite",
        width=32,
        height=48,
        pivot=[16, 44],
        durations_ms=CRAWLER_DURATIONS,
        tags=CRAWLER_TAGS,
        layers=[
            {
                "name": "shadow",
                "frames": _sorted_frames(rig_out / "shadow", FRAME_COUNT),
                "quantize": False,
                "alpha_threshold": None,
                "strip_orphans": False,
                "outline_rgb": None,
                "visible": True,
            },
            {
                "name": "body",
                "frames": _sorted_frames(rig_out / "body", FRAME_COUNT),
                "quantize": True,
                "alpha_threshold": 128,
                "strip_orphans": True,
                "outline_rgb": UMBER_OUTLINE,
                "visible": True,
            },
        ],
    )

    single_layers = [
        ("crawler_trousers", "trousers", False),
        ("crawler_tunic", "tunic", False),
        ("crawler_hair_short", "hair_short", False),
        ("crawler_hair_long", "hair_long", False),
        ("crawler_tabard", "tabard", True),
        ("crawler_armour_coat", "armour_coat", False),
        ("crawler_helm_iron", "helm_iron", False),
        ("crawler_tool_pickaxe", "tool_pickaxe", True),
        ("crawler_weapon_blade", "weapon_blade", True),
        ("crawler_weapon_bow", "weapon_bow", True),
    ]
    crawler_ases = [(body_ase, 44, False)]
    for out_stem, src_dir, allow_empty in single_layers:
        ase = pack_aseprite(
            root,
            crawlers_dir / f"{out_stem}.aseprite",
            width=32,
            height=48,
            pivot=[16, 44],
            durations_ms=CRAWLER_DURATIONS,
            tags=CRAWLER_TAGS,
            layers=[
                {
                    "name": "body",
                    "frames": _sorted_frames(rig_out / src_dir, FRAME_COUNT),
                    "quantize": True,
                    "alpha_threshold": 128,
                    "strip_orphans": True,
                    "outline_rgb": UMBER_OUTLINE,
                    "visible": True,
                },
            ],
        )
        crawler_ases.append((ase, None, allow_empty))

    forge_ase = pack_aseprite(
        root,
        props_dir / "pilot_forge.aseprite",
        width=64,
        height=56,
        pivot=[32, 41],
        durations_ms=[500, 180, 180],
        tags=[
            {"name": "unlit", "from": 0, "to": 0, "direction": "forward"},
            {"name": "lit", "from": 1, "to": 2, "direction": "forward"},
        ],
        layers=[
            {
                "name": "shadow",
                "frames": _sorted_frames(props_out / "pilot_forge" / "shadow", 3),
                "quantize": False,
                "alpha_threshold": None,
                "strip_orphans": False,
                "outline_rgb": None,
                "visible": True,
            },
            {
                "name": "body",
                "frames": _sorted_frames(props_out / "pilot_forge" / "body", 3),
                "quantize": True,
                "alpha_threshold": 128,
                "strip_orphans": True,
                "outline_rgb": UMBER_OUTLINE,
                "visible": True,
            },
            {
                "name": "emissive",
                "frames": _sorted_frames(props_out / "pilot_forge" / "emissive", 3),
                "quantize": True,
                "alpha_threshold": 128,
                "strip_orphans": False,
                "outline_rgb": None,
                "visible": False,
            },
        ],
    )

    wall_ase = pack_aseprite(
        root,
        terrain_dir / "pilot_stone_wall.aseprite",
        width=64,
        height=68,
        pivot=[32, 52],
        durations_ms=[1000, 1000],
        tags=[
            {"name": "full", "from": 0, "to": 0, "direction": "forward"},
            {"name": "cutaway", "from": 1, "to": 1, "direction": "forward"},
        ],
        layers=[
            {
                "name": "body",
                "frames": _sorted_frames(props_out / "pilot_stone_wall" / "body", 2),
                "quantize": True,
                "alpha_threshold": 128,
                "strip_orphans": True,
                "outline_rgb": None,
                "visible": True,
            },
        ],
    )

    print("=== [4/4] Running Automated Sprite Quality Gate (studio_lint.py) ===")
    pal_set = {(r, g, b) for r, g, b, _ in load_gpl_palette(root / "art-src" / "palettes" / "hearthlight.gpl")}
    lint_specs = [(p, 32, 48, ["body"], py, False, ae) for (p, py, ae) in crawler_ases]
    lint_specs.extend([
        (forge_ase, 64, 56, ["body"], 53, True, False),
        (forge_ase, 64, 56, ["emissive"], None, False, True),
        (wall_ase, 64, 68, ["body"], None, True, False),
    ])

    failed = False
    for path, w, h, layers, py, iso_fp, allow_empty in lint_specs:
        res = lint_aseprite(
            path,
            pal_set,
            expected_width=w,
            expected_height=h,
            solid_layers=layers,
            expected_pivot_y=py,
            check_iso_footprint=iso_fp,
            allow_empty_frames=allow_empty,
        )
        status = "PASS" if res["passed"] else "FAIL"
        print(f"  [{status}] {path.name} ({','.join(layers)}): warnings={len(res['warnings'])} errors={len(res['errors'])}")
        for e in res["errors"]:
            print(f"    ERROR: {e}")
        for wrn in res["warnings"]:
            print(f"    WARN:  {wrn}")
        if not res["passed"]:
            failed = True

    review_dir = root / "art-src" / "scratch" / "reviews"
    for p in [body_ase, forge_ase, wall_ase]:
        build_review_sheet(p, review_dir / f"{p.stem}_review.png")

    if failed:
        print("ART-3 LINT FAILED!", file=sys.stderr)
        return 1
    print("ART3_BUILD_OK: all 13 .aseprite assets built and linted cleanly!")
    return 0


if __name__ == "__main__":
    sys.exit(main())
