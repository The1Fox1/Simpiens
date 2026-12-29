#!/usr/bin/env python3
"""Incremental manifest-driven Agentic Asset Studio orchestrator (Epic ART Plan 4, ART-4A).

Reads:
  - art-src/studio-recipes.json  (group render/pack recipes & lint rules)
  - art-src/art-manifest.json    (committed asset manifest baked by Simpiens.ArtBaker)

Supports:
  --list         Show recipe groups, asset IDs, lanes, and cache status.
  --only <name>  Build only groups matching group name or asset ID.
  --force        Ignore SHA-256 build cache and rebuild matching groups.
  --lint-only    Skip rendering/packing; run studio_lint.py + Simpiens.ArtBaker --check.
  --no-bake      Skip invoking Simpiens.ArtBaker.
  --review       Emit 1x/2x/4x review sheets to art-src/scratch/reviews/.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import subprocess
import sys
from pathlib import Path
from typing import Any, Dict, List, Optional, Tuple

from studio_config import find_blender, find_repo_root, load_gpl_palette
from studio_generate import pack_aseprite
from studio_lint import lint_aseprite
from studio_review import build_review_sheet

RECIPES_REL = Path("art-src/studio-recipes.json")
MANIFEST_REL = Path("art-src/art-manifest.json")
CACHE_REL = Path("art-src/scratch/.build-cache.json")


def _sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def _group_fingerprint(root: Path, recipes: Dict[str, Any], group: Dict[str, Any]) -> str:
    h = hashlib.sha256()
    palette_path = root / recipes["palette"]
    h.update(b"palette:")
    h.update(_sha256_file(palette_path).encode("ascii"))
    h.update(b"\nrecipe:")
    h.update(json.dumps(group, sort_keys=True, separators=(",", ":")).encode("utf-8"))
    for rel in sorted(group.get("inputs", [])):
        p = root / rel
        h.update(f"\ninput:{rel}:".encode("utf-8"))
        if p.exists():
            h.update(_sha256_file(p).encode("ascii"))
        else:
            h.update(b"MISSING")
    return h.hexdigest()


def _load_json(path: Path) -> Dict[str, Any]:
    return json.loads(path.read_text(encoding="utf-8"))


def _save_cache(path: Path, cache: Dict[str, Any]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(cache, indent=2, sort_keys=True) + "\n", encoding="utf-8")


def _is_cache_hit(root: Path, cache: Dict[str, Any], group: Dict[str, Any], fingerprint: str) -> Tuple[bool, str]:
    name = group["group"]
    entry = cache.get("groups", {}).get(name)
    if not entry:
        return False, "no cache entry"
    if entry.get("fingerprint") != fingerprint:
        return False, "input/recipe changed"
    cached_outputs = entry.get("outputs", {})
    for asset in group.get("assets", []):
        rel = asset["output"]
        p = root / rel
        if not p.exists():
            return False, f"missing output {rel}"
        if cached_outputs.get(rel) != _sha256_file(p):
            return False, f"output hash drifted {rel}"
    return True, "up to date"


def _sorted_frames(folder: Path, expected: int) -> List[str]:
    files = sorted(folder.glob("f*.png"))
    if len(files) != expected:
        raise RuntimeError(f"Expected {expected} PNG frames in {folder}, found {len(files)}")
    return [str(p) for p in files]


def _resolve_ref(value: Any, defaults: Dict[str, Any]) -> Any:
    if isinstance(value, str) and value.startswith("@"):
        key = value[1:]
        if key not in defaults:
            raise KeyError(f"Unknown recipe default reference '{value}'")
        return defaults[key]
    return value


def _build_blender_group(root: Path, recipes: Dict[str, Any], group: Dict[str, Any]) -> List[Path]:
    blender = find_blender(root)
    if not blender:
        raise RuntimeError("Blender binary not found.")

    script = root / group["script"]
    out_dir = root / group["outDir"]
    cmd = [str(blender), "-b", "--python", str(script), "--", "--out-dir", str(out_dir)]
    if group.get("saveBlend"):
        cmd.extend(["--save-blend", str(root / group["saveBlend"])])

    print(f"  [BLENDER] {group['group']}: {script.relative_to(root)}")
    env = os.environ.copy()
    for var in ("WAYLAND_DISPLAY", "EGL_PLATFORM", "DISPLAY"):
        env.pop(var, None)
    subprocess.run(cmd, env=env, check=True)

    defaults = recipes.get("defaults", {})
    outline_rgb = recipes.get("outlineRgb", [30, 25, 22])
    built: List[Path] = []
    for asset in group["assets"]:
        out_path = root / asset["output"]
        frame_count = int(asset["frameCount"])
        durations = _resolve_ref(asset["durationsMs"], defaults)
        tags = _resolve_ref(asset["tags"], defaults)
        layers = []
        for layer in asset["layers"]:
            layers.append(
                {
                    "name": layer["name"],
                    "frames": _sorted_frames(out_dir / layer["src"], frame_count),
                    "quantize": bool(layer.get("quantize", True)),
                    "alpha_threshold": layer.get("alphaThreshold", 128),
                    "strip_orphans": bool(layer.get("stripOrphans", False)),
                    "outline_rgb": outline_rgb if layer.get("outline", False) else None,
                    "visible": bool(layer.get("visible", True)),
                }
            )
        ase = pack_aseprite(
            root,
            out_path,
            width=int(asset["width"]),
            height=int(asset["height"]),
            pivot=asset["pivot"],
            durations_ms=durations,
            tags=tags,
            layers=layers,
        )
        built.append(ase)
    return built


def _build_retro_diffusion_group(root: Path, group: Dict[str, Any]) -> List[Path]:
    built: List[Path] = []
    for asset in group["assets"]:
        brief = root / asset["brief"]
        out_path = root / asset["output"]
        cmd = [sys.executable, str(root / "tools" / "studio" / "studio_generate.py"), "--brief", str(brief), "--id", str(asset["id"])]
        print(f"  [RD-V2] {asset['id']}: {brief.relative_to(root)}")
        subprocess.run(cmd, check=True)
        built.append(out_path)
    return built


def _lint_all_assets(root: Path, recipes: Dict[str, Any], manifest: Dict[str, Any]) -> bool:
    palette_path = root / recipes["palette"]
    pal_set = {(r, g, b) for r, g, b, _ in load_gpl_palette(palette_path)}

    recipe_by_id: Dict[str, Dict[str, Any]] = {}
    for g in recipes.get("groups", []):
        for a in g.get("assets", []):
            recipe_by_id[a["id"]] = a

    checks = 0
    failed = False
    for entry in manifest.get("assets", []):
        asset_id = entry["id"]
        path = root / "art-src" / entry["source"]
        w = int(entry["expectedWidth"])
        h = int(entry["expectedHeight"])
        recipe = recipe_by_id.get(asset_id)
        lint_specs = recipe.get("lint", []) if recipe else [{"solidLayers": ["body"], "expectedPivotY": None, "checkIsoFootprint": False, "allowEmptyFrames": False}]
        for spec in lint_specs:
            checks += 1
            res = lint_aseprite(
                path,
                pal_set,
                expected_width=w,
                expected_height=h,
                solid_layers=spec["solidLayers"],
                expected_pivot_y=spec.get("expectedPivotY"),
                check_iso_footprint=bool(spec.get("checkIsoFootprint", False)),
                allow_empty_frames=bool(spec.get("allowEmptyFrames", False)),
            )
            status = "PASS" if res["passed"] else "FAIL"
            print(f"  [{status}] {path.name} ({','.join(spec['solidLayers'])}): warnings={len(res['warnings'])} errors={len(res['errors'])}")
            for err in res["errors"]:
                print(f"    ERROR: {err}")
            for wrn in res["warnings"]:
                print(f"    WARN:  {wrn}")
            if not res["passed"]:
                failed = True

    print(f"Lint summary: {checks} checks, {'FAILED' if failed else 'ALL PASS'}")
    return not failed


def _run_art_baker(root: Path, check_only: bool) -> int:
    cmd = ["dotnet", "run", "--project", str(root / "dotnet" / "Simpiens.ArtBaker"), "-c", "Release"]
    if check_only:
        cmd.extend(["--", "--check"])
    print(f"=== Running Simpiens.ArtBaker {'--check' if check_only else '(bake)'} ===")
    return subprocess.run(cmd, cwd=root, check=False).returncode


def main(argv: Optional[List[str]] = None) -> int:
    parser = argparse.ArgumentParser(description="Incremental manifest-driven Simpiens Asset Studio builder.")
    parser.add_argument("--list", action="store_true", help="List recipe groups, asset IDs, and cache status.")
    parser.add_argument("--only", action="append", default=[], help="Restrict build to matching group name or asset ID.")
    parser.add_argument("--force", action="store_true", help="Ignore cache and rebuild selected groups.")
    parser.add_argument("--lint-only", action="store_true", help="Skip builds; run studio_lint.py and Simpiens.ArtBaker --check.")
    parser.add_argument("--no-bake", action="store_true", help="Skip invoking Simpiens.ArtBaker.")
    parser.add_argument("--review", action="store_true", help="Generate 1x/2x/4x visual review strips.")
    args = parser.parse_args(argv)

    root = find_repo_root()
    recipes = _load_json(root / RECIPES_REL)
    manifest = _load_json(root / MANIFEST_REL)
    cache_path = root / CACHE_REL
    cache = _load_json(cache_path) if cache_path.exists() else {"version": 1, "groups": {}}

    groups = recipes.get("groups", [])
    if args.list:
        for g in groups:
            fp = _group_fingerprint(root, recipes, g)
            hit, reason = _is_cache_hit(root, cache, g, fp)
            state = "CACHED" if hit else f"STALE ({reason})"
            asset_ids = ", ".join(a["id"] for a in g.get("assets", []))
            print(f"{g['group']} [{g['lane']}] - {state}\n  assets: {asset_ids}")
        return 0

    built_paths: List[Path] = []
    if not args.lint_only:
        only_set = set(args.only)
        selected = []
        for g in groups:
            if not only_set or g["group"] in only_set or any(a["id"] in only_set for a in g.get("assets", [])):
                selected.append(g)
        if only_set and not selected:
            print(f"No recipe group or asset matched --only={sorted(only_set)}", file=sys.stderr)
            return 2

        print(f"=== [1/3] Building {len(selected)} studio group(s) ===")
        for g in selected:
            fp = _group_fingerprint(root, recipes, g)
            hit, reason = _is_cache_hit(root, cache, g, fp)
            if hit and not args.force:
                print(f"  [CACHE HIT] {g['group']} ({reason})")
                continue
            print(f"  [BUILD] {g['group']} ({'forced' if args.force else reason})")
            lane = g.get("lane", "manual")
            if lane == "blender":
                built_paths.extend(_build_blender_group(root, recipes, g))
            elif lane == "retro_diffusion":
                built_paths.extend(_build_retro_diffusion_group(root, g))
            elif lane == "manual":
                print(f"  [MANUAL] Skipping generation for {g['group']}")
            else:
                raise RuntimeError(f"Unsupported studio lane '{lane}' in group '{g['group']}'")

            outputs = {}
            for a in g.get("assets", []):
                rel = a["output"]
                outputs[rel] = _sha256_file(root / rel)
            cache.setdefault("groups", {})[g["group"]] = {"fingerprint": fp, "outputs": outputs}
            _save_cache(cache_path, cache)

    print("=== [2/3] Running Automated Sprite Quality Gate (studio_lint.py) ===")
    if not _lint_all_assets(root, recipes, manifest):
        return 1

    if args.review:
        review_dir = root / "art-src" / "scratch" / "reviews"
        review_targets = built_paths if built_paths else [root / "art-src" / "crawlers" / "crawler_body.aseprite", root / "art-src" / "props" / "pilot_forge.aseprite", root / "art-src" / "terrain" / "pilot_stone_wall.aseprite"]
        print(f"=== Generating {len(review_targets)} review strip(s) ===")
        for p in review_targets:
            if p.exists():
                build_review_sheet(p, review_dir / f"{p.stem}_review.png")

    if not args.no_bake:
        print("=== [3/3] Baking / Checking Pack ===")
        rc = _run_art_baker(root, check_only=args.lint_only)
        if rc != 0:
            return rc

    print("STUDIO_BUILD_OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
