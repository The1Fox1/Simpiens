#!/usr/bin/env python3
"""End-to-end ART-2 Vertical Pilot Builder (Blender -> Aseprite Lua -> Sprite Linter -> Review Strips).

Produces the 6 committed Tactics Ogre-scale .aseprite pilot assets under art-src/:
  - art-src/crawlers/pilot_crawler_body.aseprite   (32x48, 20 frames, SE+NE idle/walk/harvest, shadow+body)
  - art-src/crawlers/pilot_crawler_tunic.aseprite  (32x48, 20 frames, SE+NE idle/walk/harvest, body)
  - art-src/crawlers/pilot_iron_helm.aseprite      (32x48, 20 frames, SE+NE idle/walk/harvest, body)
  - art-src/crawlers/pilot_pickaxe.aseprite        (32x48, 20 frames, SE+NE idle/walk/harvest, body)
  - art-src/props/pilot_forge.aseprite             (64x56, 3 frames, unlit/lit, shadow+body+emissive)
  - art-src/terrain/pilot_stone_wall.aseprite      (64x68, 2 frames, full/cutaway, body)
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

CRAWLER_DURATIONS = [
    # SE: idle(2), walk(4), harvest(4)
    420, 420, 150, 150, 150, 150, 140, 140, 140, 140,
    # NE: idle(2), walk(4), harvest(4)
    420, 420, 150, 150, 150, 150, 140, 140, 140, 140,
]

CRAWLER_TAGS = [
    {"name": "idle_se", "from": 0, "to": 1, "direction": "forward"},
    {"name": "walk_se", "from": 2, "to": 5, "direction": "forward"},
    {"name": "harvest_se", "from": 6, "to": 9, "direction": "forward"},
    {"name": "idle_ne", "from": 10, "to": 11, "direction": "forward"},
    {"name": "walk_ne", "from": 12, "to": 15, "direction": "forward"},
    {"name": "harvest_ne", "from": 16, "to": 19, "direction": "forward"},
]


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

    rig_out = root / "art-src" / "scratch" / "pilot_rig"
    props_out = root / "art-src" / "scratch" / "pilot_props"
    blend_path = root / "art-src" / "blender" / "crawler_pilot.blend"

    print("=== [1/4] Rendering Lane B Tactics Ogre 32x48 Modular Crawler Rig in Blender ===")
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

    print("=== [3/4] Post-Processing & Packing .aseprite Sources via Headless Aseprite Lua ===")
    crawlers_dir = root / "art-src" / "crawlers"
    props_dir = root / "art-src" / "props"
    terrain_dir = root / "art-src" / "terrain"

    body_ase = pack_aseprite(
        root,
        crawlers_dir / "pilot_crawler_body.aseprite",
        width=32,
        height=48,
        pivot=[16, 44],
        durations_ms=CRAWLER_DURATIONS,
        tags=CRAWLER_TAGS,
        layers=[
            {
                "name": "shadow",
                "frames": _sorted_frames(rig_out / "shadow", 20),
                "quantize": False,
                "alpha_threshold": None,
                "strip_orphans": False,
                "outline_rgb": None,
                "visible": True,
            },
            {
                "name": "body",
                "frames": _sorted_frames(rig_out / "body", 20),
                "quantize": True,
                "alpha_threshold": 128,
                "strip_orphans": True,
                "outline_rgb": UMBER_OUTLINE,
                "visible": True,
            },
        ],
    )

    tunic_ase = pack_aseprite(
        root,
        crawlers_dir / "pilot_crawler_tunic.aseprite",
        width=32,
        height=48,
        pivot=[16, 44],
        durations_ms=CRAWLER_DURATIONS,
        tags=CRAWLER_TAGS,
        layers=[
            {
                "name": "body",
                "frames": _sorted_frames(rig_out / "tunic", 20),
                "quantize": True,
                "alpha_threshold": 128,
                "strip_orphans": True,
                "outline_rgb": UMBER_OUTLINE,
                "visible": True,
            },
        ],
    )

    helm_ase = pack_aseprite(
        root,
        crawlers_dir / "pilot_iron_helm.aseprite",
        width=32,
        height=48,
        pivot=[16, 44],
        durations_ms=CRAWLER_DURATIONS,
        tags=CRAWLER_TAGS,
        layers=[
            {
                "name": "body",
                "frames": _sorted_frames(rig_out / "helm_iron", 20),
                "quantize": True,
                "alpha_threshold": 128,
                "strip_orphans": True,
                "outline_rgb": UMBER_OUTLINE,
                "visible": True,
            },
        ],
    )

    pickaxe_ase = pack_aseprite(
        root,
        crawlers_dir / "pilot_pickaxe.aseprite",
        width=32,
        height=48,
        pivot=[16, 44],
        durations_ms=CRAWLER_DURATIONS,
        tags=CRAWLER_TAGS,
        layers=[
            {
                "name": "body",
                "frames": _sorted_frames(rig_out / "tool_pickaxe", 20),
                "quantize": True,
                "alpha_threshold": 128,
                "strip_orphans": True,
                "outline_rgb": UMBER_OUTLINE,
                "visible": True,
            },
        ],
    )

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
                "outline_rgb": None,  # seamless modular wall edges (no Lego border!)
                "visible": True,
            },
        ],
    )

    print("=== [4/4] Running Automated Sprite Quality Gate (studio_lint.py) & Review Strips ===")
    pal_set = {(r, g, b) for r, g, b, _ in load_gpl_palette(root / "art-src" / "palettes" / "hearthlight.gpl")}
    lint_specs = [
        (body_ase, 32, 48, ["body"], 44, False, False),
        (tunic_ase, 32, 48, ["body"], None, False, False),
        (helm_ase, 32, 48, ["body"], None, False, False),
        (pickaxe_ase, 32, 48, ["body"], None, False, True),
        (forge_ase, 64, 56, ["body"], 53, True, False),
        (forge_ase, 64, 56, ["emissive"], None, False, True),
        (wall_ase, 64, 68, ["body"], None, True, False),
    ]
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
    for p in [body_ase, tunic_ase, helm_ase, pickaxe_ase, forge_ase, wall_ase]:
        build_review_sheet(p, review_dir / f"{p.stem}_review.png")

    if failed:
        print("PILOT LINT FAILED!", file=sys.stderr)
        return 1
    print("PILOT_BUILD_OK: all 6 .aseprite assets built, linted, and reviewed!")
    return 0


if __name__ == "__main__":
    sys.exit(main())
