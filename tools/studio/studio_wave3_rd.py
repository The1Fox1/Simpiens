#!/usr/bin/env python3
"""Wave 3 Lane A (Retro Diffusion API v2) generator, candidate review compositor, and Aseprite packer.

Usage:
  python3 tools/studio/studio_wave3_rd.py --generate art-src/briefs/wave3_landmarks.yaml [--force]
  python3 tools/studio/studio_wave3_rd.py --pack art-src/briefs/wave3_landmarks.yaml --picks '{"landmark_well": 0, ...}'
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any, Dict, List, Optional, Tuple

import yaml
from PIL import Image, ImageDraw

from studio_config import find_repo_root, GROUND_RGBS
from studio_generate import generate_from_brief, pack_aseprite


def _alpha_bbox(img: Image.Image, thresh: int = 16) -> Optional[Tuple[int, int, int, int]]:
    rgba = img.convert("RGBA")
    alpha = rgba.split()[3]
    mask = alpha.point(lambda a: 255 if a >= thresh else 0)
    return mask.getbbox()


def _fit_landmark_canvas(
    src_img: Image.Image,
    target_w: int,
    target_h: int,
    pivot: List[int],
    is_flat: bool = False,
) -> Image.Image:
    """Crops non-transparent content and fits cleanly onto target canvas without fractional blur."""
    rgba = src_img.convert("RGBA")
    bbox = _alpha_bbox(rgba, thresh=64)
    if bbox is None:
        return Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
    crop = rgba.crop(bbox)
    cw, ch = crop.size

    # Reserve 1px outline margin on all sides and bottom shadow margin for standing props
    pad_x = 2
    pad_top = 2
    pad_bottom = 2 if is_flat else max(2, target_h - pivot[1] - 2)
    avail_w = max(8, target_w - 2 * pad_x)
    avail_h = max(8, target_h - pad_top - pad_bottom)

    if cw > avail_w or ch > avail_h:
        scale = min(avail_w / cw, avail_h / ch)
        nw = max(1, int(round(cw * scale)))
        nh = max(1, int(round(ch * scale)))
        crop = crop.resize((nw, nh), Image.Resampling.NEAREST)
        cw, ch = crop.size

    out = Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
    dest_x = (target_w - cw) // 2
    if is_flat:
        dest_y = (target_h - ch) // 2
    else:
        foot_y = min(target_h - 3, pivot[1] + 1)
        dest_y = max(1, foot_y - ch)
    out.paste(crop, (dest_x, dest_y), crop)
    return out


def _make_shadow_layer(body_img: Image.Image, target_w: int, target_h: int, pivot: List[int]) -> Image.Image:
    """Synthesizes a soft translucent 2:1 elliptical contact shadow grounded beneath the prop."""
    shadow = Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
    bbox = _alpha_bbox(body_img, thresh=128)
    if bbox is None:
        return shadow
    x0, y0, x1, y1 = bbox
    rx = max(6, int((x1 - x0) * 0.44))
    ry = max(3, int(rx * 0.42))
    cx = (x0 + x1) // 2
    cy = min(target_h - 2, max(pivot[1], y1 - 2))
    draw = ImageDraw.Draw(shadow)
    draw.ellipse((cx - rx, cy - ry, cx + rx, cy + ry), fill=(12, 10, 16, 92))
    return shadow


def _make_emissive_layer(body_img: Image.Image) -> Image.Image:
    """Extracts bright cyan/teal/amber luminous pixels onto a sidecar emissive layer."""
    rgba = body_img.convert("RGBA")
    out = Image.new("RGBA", rgba.size, (0, 0, 0, 0))
    src_px = rgba.load()
    dst_px = out.load()
    w, h = rgba.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = src_px[x, y]
            if a < 128:
                continue
            lum = 0.299 * r + 0.587 * g + 0.114 * b
            is_cyan_glow = (g > 155 and b > 165 and b >= r + 35)
            is_hot_glow = (lum > 195 and (b > 180 or r > 210))
            if is_cyan_glow or is_hot_glow:
                dst_px[x, y] = (r, g, b, 255)
    return out


def _build_candidates_sheet(brief_path: Path, assets: List[Dict[str, Any]], repo_root: Path) -> Path:
    """Renders a labeled side-by-side contact sheet comparing candidate 0 vs candidate 1 for every asset."""
    sheet_name = brief_path.stem
    out_path = repo_root / "art-src" / "scratch" / "candidates" / f"{sheet_name}_candidates.png"
    out_path.parent.mkdir(parents=True, exist_ok=True)

    category = assets[0].get("category", "landmark")
    is_backdrop = category == "backdrop"
    scale = 2 if is_backdrop else (3 if category == "card" else 2)
    cell_w = int(assets[0]["width"]) * scale + 24
    cell_h = int(assets[0]["height"]) * scale + 36
    max_imgs = max(int(a.get("num_images", 2)) for a in assets)

    cols = max_imgs
    rows = len(assets)
    pad = 16
    sheet_w = pad + cols * (cell_w + pad)
    sheet_h = 40 + rows * (cell_h + pad) + pad

    canvas = Image.new("RGBA", (sheet_w, sheet_h), (24, 24, 32, 255))
    draw = ImageDraw.Draw(canvas)
    draw.text((pad, 12), f"{sheet_name} — Candidate Review Sheet (cand 0 vs cand 1)", fill=(248, 184, 62, 255))

    floor_bg = GROUND_RGBS["Worked"] if category == "landmark" else (32, 30, 38)
    for r, asset in enumerate(assets):
        aid = asset["id"]
        cand_dir = repo_root / "art-src" / "scratch" / "candidates" / aid
        ry = 40 + r * (cell_h + pad)
        for c in range(max_imgs):
            cx = pad + c * (cell_w + pad)
            draw.rectangle((cx, ry, cx + cell_w, ry + cell_h), fill=(*floor_bg, 255), outline=(72, 68, 60, 255))
            cand_png = cand_dir / f"candidate_{c:02d}.png"
            label = f"{aid} [cand {c}]"
            if cand_png.exists():
                im = Image.open(cand_png).convert("RGBA")
                scaled = im.resize((im.width * scale, im.height * scale), Image.Resampling.NEAREST)
                px = cx + (cell_w - scaled.width) // 2
                py = ry + 22 + (cell_h - 26 - scaled.height) // 2
                canvas.paste(scaled, (px, py), scaled)
            else:
                label += " (MISSING)"
            draw.text((cx + 8, ry + 5), label, fill=(240, 236, 224, 255))

    canvas.save(out_path)
    print(f"CANDIDATE_SHEET: {out_path} ({canvas.width}x{canvas.height})")
    return out_path


def cmd_generate(brief_path: Path, only_id: Optional[str], force: bool, repo_root: Path) -> int:
    doc = yaml.safe_load(brief_path.read_text(encoding="utf-8"))
    assets = [a for a in doc.get("assets", []) if a.get("lane") == "lane_a" and (not only_id or a.get("id") == only_id)]
    if not assets:
        print(f"No matching Lane A briefs in {brief_path}", file=sys.stderr)
        return 1

    for asset in assets:
        aid = asset["id"]
        cand0 = repo_root / "art-src" / "scratch" / "candidates" / aid / "candidate_00.png"
        if cand0.exists() and not force:
            print(f"[CACHE HIT] {aid}: {cand0} already exists (use --force to regenerate)")
            continue
        print(f"[RD GENERATE] {aid} ({asset['width']}x{asset['height']}, style={asset.get('rd_style')}, n={asset.get('num_images', 2)})...")
        generate_from_brief(asset, repo_root, dry_run=False)

    all_assets = [a for a in doc.get("assets", []) if a.get("lane") == "lane_a"]
    _build_candidates_sheet(brief_path, all_assets, repo_root)
    return 0


def cmd_pack(brief_path: Path, picks: Dict[str, int], repo_root: Path) -> int:
    doc = yaml.safe_load(brief_path.read_text(encoding="utf-8"))
    assets = [a for a in doc.get("assets", []) if a.get("lane") == "lane_a"]
    prep_root = repo_root / "art-src" / "scratch" / "wave3_packed"
    prep_root.mkdir(parents=True, exist_ok=True)

    for asset in assets:
        aid = asset["id"]
        pick_idx = int(picks.get(aid, 0))
        cand_png = repo_root / "art-src" / "scratch" / "candidates" / aid / f"candidate_{pick_idx:02d}.png"
        if not cand_png.exists():
            raise FileNotFoundError(f"Missing candidate PNG for {aid} (pick={pick_idx}): {cand_png}")

        category = asset.get("category", "landmark")
        tw = int(asset.get("target_w", asset["width"]))
        th = int(asset.get("target_h", asset["height"]))
        pivot = [int(p) for p in asset.get("pivot", [tw // 2, th // 2])]
        out_ase = repo_root / asset["output"]
        asset_prep = prep_root / aid
        body_dir = asset_prep / "body"
        body_dir.mkdir(parents=True, exist_ok=True)
        for old in body_dir.glob("*.png"):
            old.unlink()

        src_img = Image.open(cand_png).convert("RGBA")
        layers: List[Dict[str, Any]] = []

        if category == "landmark":
            is_flat = aid == "landmark_drain_grate"
            fitted = _fit_landmark_canvas(src_img, tw, th, pivot, is_flat=is_flat)
            fitted.save(body_dir / "f00_idle0.png")

            if asset.get("has_shadow", True):
                sh_dir = asset_prep / "shadow"
                sh_dir.mkdir(parents=True, exist_ok=True)
                for old in sh_dir.glob("*.png"):
                    old.unlink()
                sh_img = _make_shadow_layer(fitted, tw, th, pivot)
                sh_img.save(sh_dir / "f00_idle0.png")
                layers.append({
                    "name": "shadow",
                    "frames": [str(sh_dir / "f00_idle0.png")],
                    "quantize": False,
                    "alpha_threshold": None,
                    "strip_orphans": False,
                    "outline_rgb": None,
                    "visible": True,
                })

            layers.append({
                "name": "body",
                "frames": [str(body_dir / "f00_idle0.png")],
                "quantize": True,
                "alpha_threshold": 128,
                "strip_orphans": True,
                "outline_rgb": [30, 25, 22],
                "visible": True,
            })

            if asset.get("has_emissive", False):
                em_dir = asset_prep / "emissive"
                em_dir.mkdir(parents=True, exist_ok=True)
                for old in em_dir.glob("*.png"):
                    old.unlink()
                em_img = _make_emissive_layer(fitted)
                em_img.save(em_dir / "f00_idle0.png")
                layers.append({
                    "name": "emissive",
                    "frames": [str(em_dir / "f00_idle0.png")],
                    "quantize": True,
                    "alpha_threshold": 128,
                    "strip_orphans": False,
                    "outline_rgb": None,
                    "visible": False,
                })
        else:
            # Opaque card (48x48) or cutscene backdrop (320x180)
            if category == "card":
                # Strip accidental white/near-white framing bars from model output before fitting 48x48
                px = src_img.load()
                sw, sh = src_img.size
                def _is_white_row(y: int) -> bool:
                    hits = sum(1 for x in range(sw) if px[x, y][0] >= 232 and px[x, y][1] >= 232 and px[x, y][2] >= 232)
                    return hits >= int(sw * 0.78)
                def _is_white_col(x: int) -> bool:
                    hits = sum(1 for y in range(sh) if px[x, y][0] >= 232 and px[x, y][1] >= 232 and px[x, y][2] >= 232)
                    return hits >= int(sh * 0.78)
                top, bot, left, right = 0, sh - 1, 0, sw - 1
                while top < bot and _is_white_row(top):
                    top += 1
                while bot > top and _is_white_row(bot):
                    bot -= 1
                while left < right and _is_white_col(left):
                    left += 1
                while right > left and _is_white_col(right):
                    right -= 1
                if top > 0 or left > 0 or bot < sh - 1 or right < sw - 1:
                    src_img = src_img.crop((left, top, right + 1, bot + 1))
            if src_img.size != (tw, th):
                src_img = src_img.resize((tw, th), Image.Resampling.NEAREST)
            opaque = Image.new("RGBA", (tw, th), (0, 0, 0, 255))
            opaque.paste(src_img, (0, 0), src_img)
            opaque.save(body_dir / "f00_idle0.png")
            layers.append({
                "name": "body",
                "frames": [str(body_dir / "f00_idle0.png")],
                "quantize": True,
                "alpha_threshold": None,
                "strip_orphans": False,
                "outline_rgb": None,
                "visible": True,
            })

        pack_aseprite(
            repo_root=repo_root,
            out_ase=out_ase,
            width=tw,
            height=th,
            pivot=pivot,
            durations_ms=[1000],
            tags=[{"name": "idle", "from": 0, "to": 0, "direction": "forward"}],
            layers=layers,
        )
        print(f"[PACKED] {aid} (cand {pick_idx}) -> {out_ase}")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description="Wave 3 Retro Diffusion generator & Aseprite packer.")
    parser.add_argument("--generate", type=Path, help="Generate candidates from YAML brief")
    parser.add_argument("--pack", type=Path, help="Pack chosen candidates from YAML brief into .aseprite")
    parser.add_argument("--picks", help="JSON object mapping asset_id -> candidate index")
    parser.add_argument("--id", help="Optional single asset id for --generate")
    parser.add_argument("--force", action="store_true", help="Regenerate even if candidates exist")
    args = parser.parse_args()

    root = find_repo_root()
    if args.generate:
        return cmd_generate(args.generate, args.id, args.force, root)
    if args.pack:
        picks = json.loads(args.picks) if args.picks else {}
        return cmd_pack(args.pack, picks, root)
    parser.error("Specify --generate or --pack.")
    return 1


if __name__ == "__main__":
    sys.exit(main())
