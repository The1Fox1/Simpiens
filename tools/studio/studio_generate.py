#!/usr/bin/env python3
"""Lane A Pixel-Native Generator (Retro Diffusion API v2) for Simpiens Agentic Asset Studio (Epic ART Plan 2, ART-2).

Reads declarative briefs from art-src/briefs/*.yaml, encodes art-src/palettes/hearthlight.gpl into a base64
input_palette PNG swatch, calls POST https://api.retrodiffusion.ai/v2/inferences (with X-RD-Token + Idempotency-Key),
saves candidate PNGs into art-src/scratch/candidates/<id>/, and optionally runs studio_postprocess.lua + studio_lint.py.
"""

from __future__ import annotations

import argparse
import base64
import hashlib
import json
import subprocess
import sys
import tempfile
import time
from pathlib import Path
from typing import Any, Dict, List, Optional

import requests
import yaml

from studio_config import (
    find_aseprite,
    find_repo_root,
    get_secret,
    write_palette_swatch_png,
)

API_BASE = "https://api.retrodiffusion.ai"


def _encode_png_b64(path: Path) -> str:
    return base64.b64encode(path.read_bytes()).decode("ascii")


def build_payload(brief: Dict[str, Any], palette_png: Path, num_images: Optional[int] = None, seed: Optional[int] = None) -> Dict[str, Any]:
    payload: Dict[str, Any] = {
        "prompt": brief["prompt"].strip(),
        "prompt_style": brief.get("rd_style", "rd_pro__default"),
        "width": int(brief["width"]),
        "height": int(brief["height"]),
        "num_images": int(num_images or brief.get("num_images", 2)),
        "input_palette": _encode_png_b64(palette_png),
    }
    if brief.get("remove_bg", True):
        payload["remove_bg"] = True
    if seed is not None or brief.get("seed") is not None:
        payload["seed"] = int(seed if seed is not None else brief["seed"])
    if brief.get("tile_x"):
        payload["tile_x"] = True
    if brief.get("tile_y"):
        payload["tile_y"] = True
    return payload


def list_styles(token: str) -> int:
    resp = requests.get(
        f"{API_BASE}/v2/styles/selector",
        headers={"X-RD-Token": token},
        timeout=30,
    )
    resp.raise_for_status()
    print(json.dumps(resp.json(), indent=2))
    return 0


def generate_from_brief(
    brief: Dict[str, Any],
    repo_root: Path,
    dry_run: bool = False,
    num_images: Optional[int] = None,
    seed: Optional[int] = None,
) -> List[Path]:
    asset_id = brief["id"]
    pal_gpl = repo_root / "art-src" / "palettes" / "hearthlight.gpl"
    scratch_dir = repo_root / "art-src" / "scratch" / "candidates" / asset_id
    scratch_dir.mkdir(parents=True, exist_ok=True)
    pal_png = scratch_dir / "_hearthlight_palette.png"
    write_palette_swatch_png(pal_gpl, pal_png)

    payload = build_payload(brief, pal_png, num_images=num_images, seed=seed)
    idem_hash = hashlib.sha256(json.dumps(payload, sort_keys=True).encode("utf-8")).hexdigest()[:32]
    idem_key = f"simpiens-v2-{asset_id}-{idem_hash}"

    if dry_run:
        redacted = dict(payload)
        redacted["input_palette"] = f"<base64 PNG {len(payload['input_palette'])} chars from {pal_gpl.name}>"
        print(json.dumps({"dry_run": True, "endpoint": f"{API_BASE}/v2/inferences", "idempotency_key": idem_key, "payload": redacted}, indent=2))
        return []

    token = get_secret("RETRO_DIFFUSION_API_KEY", repo_root)
    if not token:
        raise RuntimeError(
            "RETRO_DIFFUSION_API_KEY is not set. Export it or add RETRO_DIFFUSION_API_KEY=... to .env.studio, "
            "or run with --dry-run to validate the request payload offline."
        )

    headers = {
        "X-RD-Token": token,
        "Content-Type": "application/json",
        "Idempotency-Key": idem_key,
    }
    resp = requests.post(f"{API_BASE}/v2/inferences", headers=headers, json=payload, timeout=120)
    resp.raise_for_status()
    data = resp.json()

    task_id = data.get("task_id")
    status_str = str(data.get("status", "")).lower()
    if resp.status_code == 202 or (task_id and status_str in ("accepted", "queued", "pending", "processing", "running")):
        if not task_id:
            raise RuntimeError(f"Retro Diffusion returned 202 without task_id: {data}")
        deadline = time.monotonic() + 180.0
        while True:
            if time.monotonic() > deadline:
                raise RuntimeError(f"Timed out polling Retro Diffusion task {task_id} for {asset_id}")
            poll = requests.get(
                f"{API_BASE}/v2/inferences/tasks/{task_id}",
                headers={"X-RD-Token": token},
                timeout=30,
            )
            poll.raise_for_status()
            data = poll.json()
            status_str = str(data.get("status", "")).lower()
            if status_str in ("completed", "succeeded", "done", "success"):
                break
            if status_str in ("failed", "error", "cancelled", "canceled"):
                raise RuntimeError(f"Retro Diffusion task {task_id} failed for {asset_id}: {data.get('error') or data}")
            time.sleep(1.5)

    sources: List[Dict[str, Any]] = [data]
    for k in ("result", "output", "data"):
        sub = data.get(k)
        if isinstance(sub, dict):
            sources.append(sub)

    b64_images: List[str] = []
    img_urls: List[str] = []
    for src in sources:
        for k in ("base64_images", "images"):
            val = src.get(k)
            if isinstance(val, list) and val and isinstance(val[0], str):
                if val[0].startswith("http://") or val[0].startswith("https://"):
                    img_urls.extend(val)
                else:
                    b64_images.extend(val)
        for k in ("output_urls", "image_urls", "urls", "output_images"):
            val = src.get(k)
            if isinstance(val, list) and val and isinstance(val[0], str):
                if val[0].startswith("http://") or val[0].startswith("https://"):
                    img_urls.extend(val)
                elif not b64_images:
                    b64_images.extend(val)
        if b64_images or img_urls:
            break

    saved: List[Path] = []
    for idx, img_b64 in enumerate(b64_images):
        raw_b64 = img_b64.split(",", 1)[1] if img_b64.startswith("data:") and "," in img_b64 else img_b64
        out_path = scratch_dir / f"candidate_{idx:02d}.png"
        out_path.write_bytes(base64.b64decode(raw_b64))
        saved.append(out_path)
    if not saved and img_urls:
        for idx, url in enumerate(img_urls):
            dl = requests.get(url, timeout=60)
            dl.raise_for_status()
            out_path = scratch_dir / f"candidate_{idx:02d}.png"
            out_path.write_bytes(dl.content)
            saved.append(out_path)

    if not saved:
        raise RuntimeError(f"Retro Diffusion returned 0 images for {asset_id} (task_id={task_id}): {json.dumps(data)[:1200]}")

    cost_src = next((s for s in sources if any(c in s for c in ("balance_cost", "credit_cost", "remaining_balance", "remaining_credits"))), data)
    meta = {
        "id": asset_id,
        "task_id": task_id,
        "balance_cost": cost_src.get("balance_cost"),
        "remaining_balance": cost_src.get("remaining_balance"),
        "credit_cost": cost_src.get("credit_cost"),
        "remaining_credits": cost_src.get("remaining_credits"),
        "candidates": [str(p) for p in saved],
    }
    (scratch_dir / "generation_meta.json").write_text(json.dumps(meta, indent=2), encoding="utf-8")
    print(json.dumps(meta, indent=2))
    return saved


def pack_aseprite(
    repo_root: Path,
    out_ase: Path,
    width: int,
    height: int,
    pivot: List[int],
    durations_ms: List[int],
    tags: List[Dict[str, Any]],
    layers: List[Dict[str, Any]],
) -> Path:
    """Invokes headless Aseprite studio_postprocess.lua with a generated JSON spec."""
    ase_bin = find_aseprite(repo_root)
    if not ase_bin:
        raise RuntimeError("Aseprite binary not found.")
    lua_script = repo_root / "tools" / "studio" / "studio_postprocess.lua"
    pal_gpl = repo_root / "art-src" / "palettes" / "hearthlight.gpl"
    out_ase.parent.mkdir(parents=True, exist_ok=True)

    spec = {
        "width": width,
        "height": height,
        "palette": str(pal_gpl),
        "out_ase": str(out_ase),
        "pivot": pivot,
        "durations_ms": durations_ms,
        "tags": tags,
        "layers": layers,
    }
    with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False, encoding="utf-8") as tf:
        json.dump(spec, tf, indent=2)
        spec_path = Path(tf.name)
    try:
        proc = subprocess.run(
            [str(ase_bin), "-b", "--script-param", f"spec={spec_path}", "--script", str(lua_script)],
            capture_output=True,
            text=True,
            check=False,
        )
        if proc.returncode != 0:
            raise RuntimeError(f"studio_postprocess.lua failed:\nSTDOUT: {proc.stdout}\nSTDERR: {proc.stderr}")
        if proc.stdout.strip():
            print(proc.stdout.strip())
    finally:
        spec_path.unlink(missing_ok=True)
    return out_ase


def main() -> int:
    parser = argparse.ArgumentParser(description="Generate Lane A pixel-art candidates via Retro Diffusion API v2.")
    parser.add_argument("--brief", type=Path, help="YAML brief file under art-src/briefs/")
    parser.add_argument("--id", help="Specific asset id inside brief YAML (default: all Lane A entries)")
    parser.add_argument("--dry-run", action="store_true", help="Validate brief & payload without calling the API")
    parser.add_argument("--styles", action="store_true", help="List available Retro Diffusion prompt_style presets")
    parser.add_argument("--num-images", type=int, default=None)
    parser.add_argument("--seed", type=int, default=None)
    args = parser.parse_args()

    root = find_repo_root()
    if args.styles:
        token = get_secret("RETRO_DIFFUSION_API_KEY", root)
        if not token:
            print("RETRO_DIFFUSION_API_KEY not set.", file=sys.stderr)
            return 1
        return list_styles(token)

    if not args.brief:
        parser.error("--brief is required unless --styles is passed.")

    doc = yaml.safe_load(args.brief.read_text(encoding="utf-8"))
    assets = doc.get("assets", [])
    selected = [a for a in assets if a.get("lane") == "lane_a" and (not args.id or a.get("id") == args.id)]
    if not selected:
        print(f"No matching Lane A briefs found in {args.brief} (id={args.id}).", file=sys.stderr)
        return 1

    for brief in selected:
        generate_from_brief(brief, root, dry_run=args.dry_run, num_images=args.num_images, seed=args.seed)
    return 0


if __name__ == "__main__":
    sys.exit(main())
