# Epic ART Plan 2 (`ART-2`): Agentic Aseprite Asset Studio & `Simpiens.ArtBaker`

- **Epic:** [docs/epics/epic-art.md](../docs/epics/epic-art.md) (`ACTIVE`; Plan 1 `ART-1` merged PR #42 `26d1188e`)
- **Branch:** `feat/art-studio` (branched from `main` `26d1188e`)
- **Status:** Drafted, awaiting producer go-ahead (`Proceed`).
- **Complexity:** **Possibly Complex** *(new offline .NET baker tool using `AsepriteDotNet 1.9.1`, pure-data `BakedSprites` loader in `Simpiens.Presentation`, headless Aseprite Lua + Blender `bpy` + Retro Diffusion studio scripts, and a 3-asset Tactics Ogre vertical pilot rendered in the container; zero changes to `Simpiens.Core` or live `32×16` Floor 1 baselines).*

---

## 0. Scope, Accepted Decisions & Guardrails

### Producer Decisions Locked In (`docs/epics/epic-art.md §0`)
- **D1 (Lane A Generator):** Retro Diffusion API v2 (`/v2/inferences`, strict `input_palette` lock).
- **D2 (Aseprite & Baker Split):** Local studio uses installed Steam DRM-free Linux Aseprite directly headless (`/home/bfox/.local/share/Steam/steamapps/common/Aseprite/aseprite`, verified `1.3.18.7-x64`, zero Steam harness). CI & builds never require Aseprite: committed `art-src/**/*.aseprite` sources bake offline into `Simpiens.Presentation` via **`Simpiens.ArtBaker`** (`AsepriteDotNet 1.9.1`, MIT).
- **D3 (*Tactics Ogre* Scale Target):** `64×32` ground tiles, `64×68` full / `64×42` cutaway walls, `32×48` 4-way (SE+NE + flip) 4-frame modular paper-doll crawlers, `32×32`–`64×64` props, `1:1` texel density.
- **D4 (Lane B Rig Engine):** Headless Blender (`5.2.4 LTS`, `/usr/bin/blender`, verified headless `CYCLES`/`BLENDER_WORKBENCH`/`BLENDER_EEVEE`) rendering pixel-aligned 2:1 orthographic modular layers directly into Aseprite post-processing.

### Hard Invariants for `ART-2`
1. **Zero `Simpiens.Core` edits:** `simpiens golden check` stays **3/3 exact**; `Simpiens.Core.Tests` stays **437/437**; save format stays **18**.
2. **Zero live map regressions:** `ART-2` does **not** switch Floor 1's live `32×16` projection (that belongs to `ART-3`, so tiles and crawlers scale together at 1:1). All 38 existing Mesa baselines and `PicturePinTests` remain **100% unchanged**; the new `ART-2` Tactics Ogre pilot assets are proven via dedicated `BakedArt` loader APIs, `StudioArtTests`, and a new `render-output/studio-pilot-sheet.png` KNI render!
3. **Engine-free Presentation & Zero-Alloc Parity:** `Simpiens.Presentation` stays 100% XNA-free, loads baked sprites with zero runtime `.aseprite` parsing and `0` GC allocs per frame (`FrameAllocationTests` = `0` bytes), compiles under both KNI and MonoGame with **0 warnings**, and packs cleanly within `AtlasLayout.MaxTextureSize = 2048`.
4. **No secrets committed:** `RETRO_DIFFUSION_API_KEY` is read from environment or gitignored `.env.studio` only.

---

## Phase A — Master Palette & `Simpiens.ArtBaker` (`AsepriteDotNet 1.9.1`)
**Complexity:** **Possibly Complex** *(new offline CLI project in `Simpiens.slnx` modeled on `Simpiens.FontBaker`, plus binary/manifest loading into `Simpiens.Presentation`).*

- **A2.1 Master Hearthlight Palette & Repo Layout** `[Basic]`
  - Create `art-src/palettes/hearthlight.gpl` (48–64 color GIMP/Aseprite palette matching Simpiens' Hearthlight & Deep Stone ramps: deep bedrock charcoal, warm lit stone, cool shaded slate, weathered oak timber, Hearthlight amber/ember fire, muted foliage/herb/moss, iron/steel/gold/chitin/crimson/indigo accents, warm umber outlines `#1E1916` / `#28221D`, plus neutral greyscale tint-ramps for modular paper-doll layers).
  - Add `.gitignore` rules for `.env.studio`, `art-src/scratch/`, and `tools/studio/__pycache__/`.
  - Add `AsepriteDotNetVersion = 1.9.1` to `dotnet/Directory.Build.props`.

- **A2.2 Offline `Simpiens.ArtBaker` CLI Project** `[Possibly Complex: new build tool parsing Aseprite tags, layers & slices deterministically]`
  - Add `dotnet/Simpiens.ArtBaker/Simpiens.ArtBaker.csproj` (`net10.0`, `Exe`, references `AsepriteDotNet $(AsepriteDotNetVersion)` and `Simpiens.Presentation`; add to `dotnet/Simpiens.slnx`, matching `Simpiens.FontBaker`'s conventions).
  - Read `art-src/art-manifest.json` defining each source `.aseprite` entry: `id`, `source`, `category`, `layers` (optional per-layer extraction: e.g. `body`, `shadow`, `emissive`), `tags` (animation tags + frame durations), `pivotSlice` (reads Aseprite `Slice` pivot or defaults to bottom-center feet).
  - Extract raw RGBA32 pixel frames deterministically via `AsepriteDotNet.IO.AsepriteFileLoader` (zero timestamps, stable sort order, strict validation that every referenced tag/layer/slice exists and frame dimensions match manifest).
  - Write compact deterministic baked blobs + C# registry (`dotnet/Simpiens.Presentation/Art/Baked/BakedArtPack.bin` embedded resource + generated `BakedArtManifest.g.cs`) so `Simpiens.Presentation` decodes every baked `PixelSprite`, animation tag frame list, FPS, and normalized `PivotX`/`PivotY` with zero external libraries and zero runtime `.aseprite` I/O.
  - Support `--check` mode (verifies committed baked output matches `art-src/**/*.aseprite` byte-for-byte — suitable for CI!).

- **A2.3 `Simpiens.Presentation` Baked Art Loader & Override Hook** `[Possibly Complex: clean ArtCatalog integration without breaking existing ArtPinTests]`
  - Add `BakedSprites` & `BakedArtEntry` in `Simpiens.Presentation/Art/Baked/BakedSprites.cs`: loads embedded `BakedArtPack.bin` lazily once at startup into `PixelSprite` instances (zero per-frame allocs, zero XNA references).
  - Add optional `BakedArtOverrides` resolution helper so `ART-3`/`ART-4` can override any `ArtKey` in `IsometricArtTable` by simply adding an entry to `art-manifest.json` while keeping procedural fallbacks intact for unreplaced keys.
  - Verify `dotnet build dotnet/Simpiens.slnx` and `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame` = `0` warnings.

---

## Phase B — Two-Lane Agentic Aseprite Asset Studio (`tools/studio/`)
**Complexity:** **Possibly Complex** *(orchestrating 3 local runtimes: headless Aseprite 1.3.18.7 Lua, Blender 5.2.4 LTS `bpy`, and Retro Diffusion API v2 HTTP client, plus automated pixel linting).*

- **A2.4 Studio Config, Aseprite Headless Lua Post-Processor & Sprite Linter** `[Possibly Complex: deterministic Aseprite Lua quantization, layer separation & isometric geometry checks]`
  - `tools/studio/studio_config.py`: auto-discovers Aseprite (`ASEPRITE_BIN` env → `~/.local/share/Steam/steamapps/common/Aseprite/aseprite` → PATH), Blender (`BLENDER_BIN` → `/usr/bin/blender`), `art-src/palettes/hearthlight.gpl`, and optional `RETRO_DIFFUSION_API_KEY` (env or `.env.studio`). Includes `studio_doctor` subcommand verifying every local tool in 2 seconds.
  - `tools/studio/studio_postprocess.lua`: runs under `aseprite -b --script` taking `--script-param` inputs (`in_dir`/`in_png`, `out_ase`, `palette`, `width`, `height`, `pivot_x`, `pivot_y`, `tags_json`, `outline_hex`, `emissive_dir`, `shadow_dir`, `indexed`).
    - Loads frame PNGs into clean named layers (`shadow`, `body`, `emissive`), snaps solid layers strictly to `hearthlight.gpl`, hard-thresholds alpha (`<128 -> 0`, `>=128 -> 255`) on `body`/`emissive`, strips stray isolated 1px orphan noise, optionally applies clean 1px warm umber outline (`#1E1916`), creates named animation `Tag`s with exact millisecond durations, creates the `pivot` `Slice` at `(pivot_x, pivot_y)`, and saves `.aseprite`.
  - `tools/studio/studio_lint.py`: automated hard quality gate inspecting `.aseprite` (via Aseprite export or Python binary/PNG check) and reporting structured JSON pass/fail:
    - Exact expected dimensions & frame count;
    - **100%** opaque pixel compliance against `hearthlight.gpl` on `body` layer;
    - **0** dirty semi-transparent fringe pixels (`0 < A < 255`) on solid layers;
    - Non-empty silhouette & feet grounded within 1px of `pivot` slice;
    - 2:1 isometric diamond footprint alignment check (for `tile`/`wall` briefs);
    - Contrast delta (`>= threshold`) against all 8 Simpiens `GroundKind` average floor colors.
  - `tools/studio/studio_review.py`: renders a clean `1× / 2× / 4×` sprite inspection sheet placing each frame over dark bedrock, cobble, planks, moss, and slate backgrounds for fast agent VLM and producer review.

- **A2.5 Lane A Generator — Retro Diffusion API v2 Client (`tools/studio/studio_generate.py`)** `[Basic]`
  - Clean Python CLI reading declarative briefs from `art-src/briefs/*.yaml` (`key`, `size`, `prompt`, `rd_style`, `palette`, `footprint_ref`, `count`, `seed`).
  - Calls Retro Diffusion `/v2/inferences` with `input_palette` encoded from `hearthlight.gpl` (and optional `input_image` 2:1 diamond guide), saves `N` candidate PNGs under `art-src/scratch/candidates/<id>/`, logs credit cost per call, and automatically chains `studio_postprocess.lua` + `studio_lint.py` + `studio_review.py`.
  - Includes `--dry-run` (validates request payloads, palette encoding, and briefs offline without spending credits when `RETRO_DIFFUSION_API_KEY` is unset).

- **A2.6 Lane B Generator — Headless Blender `5.2.4 LTS` Modular *Tactics Ogre* Crawler Rig (`art-src/blender/`)** `[Possibly Complex: parametric 3D rig, true 2:1 orthographic isometric camera, zero-AA 3-tone toon shader & separate pixel-locked paper-doll passes]`
  - `art-src/blender/render_iso_rig.py`: builds a deterministic parametric low-poly *Tactics Ogre*-proportioned humanoid rig (`~1:5` head-to-body ratio, articulated shoulders/arms/legs/torso/head) plus modular **Iron Helm** and **Pickaxe** meshes completely from reproducible Python `bpy` code (also saves `art-src/blender/crawler_pilot.blend` so you can open and tweak it visually in Blender GUI anytime!).
  - Camera locked to true 2:1 orthographic isometric (`elevation = arctan(sin(30°))` → `54.7356°` from Z / `30°` dimetric or exact `60°` X-tilt giving exact `2:1` screen diamond; verified mathematically by rendering a unit ground square and checking its `64×32` pixel diamond ratio!).
  - Lighting locked to Simpiens top-left warm Hearthlight sun + cool shadow bounce using `BLENDER_EEVEE` (`film.filter_size = 0.01`, transparent film, stepped 3-tone `ShaderToRGB -> ColorRamp` neutral greyscale ramps on body/tunic so `DrawItem.Tint` recolors every crawler cleanly in-engine!).
  - Renders **2 angles (`se`, `ne`)** × **2 loops (`walk` 4 frames, `harvest` 4 frames) + `idle` (2 frames)** into separate, pixel-exact holdout-occluded PNG layers (`shadow`, `body_base`, `tunic`, `helm_iron`, `tool_pickaxe`) at `32×48` — so when stacked in KNI `SpriteBatch`, the helm never clips behind the head and the pickaxe swings cleanly across the body!
  - Automatically runs `studio_postprocess.lua` → `art-src/crawlers/pilot_crawler_*.aseprite` and `studio_lint.py`.

---

## Phase C — 3-Asset *Tactics Ogre* Vertical Pilot & In-Engine Verification
**Complexity:** **Possibly Complex** *(end-to-end proof through Blender/Aseprite/Retro Diffusion -> `Simpiens.ArtBaker` -> KNI renderer -> container visual inspection).*

- **A2.7 Run the 3-Asset Vertical Pilot & Bake** `[Possibly Complex: visual iteration + VLM self-critique loop]`
  - **Lane B Pilot (`$0`, runs locally immediately):** Generate, post-process, lint, and bake `pilot_crawler_body.aseprite`, `pilot_crawler_tunic.aseprite`, `pilot_iron_helm.aseprite`, and `pilot_pickaxe.aseprite` (`32×48`, SE+NE, `idle` + 4-fr `walk` + 4-fr `harvest`) into `art-src/crawlers/` + `BakedArtPack.bin`.
  - **Lane A Pilot (`pilot_forge.aseprite` `64×56` lit/unlit + emissive layer, `pilot_stone_wall.aseprite` `64×68` full + `64×42` cutaway):**
    - If `RETRO_DIFFUSION_API_KEY` is configured at execution time: run live Retro Diffusion API v2 generation (`<= $2` spend), iterate with VLM critique, post-process via Aseprite Lua, lint, and bake.
    - If `RETRO_DIFFUSION_API_KEY` is not yet configured: generate crisp deterministic placeholder/Blender isometric plates through the **exact same** Aseprite Lua post-processor (`shadow`/`body`/`emissive` layers, `unlit`/`lit` tags, `pivot` slices), linter, and `Simpiens.ArtBaker` — leaving `studio_generate.py` ready for one-command Retro Diffusion replacement the instant the key is added!

- **A2.8 `StudioArtTests`, In-Engine Pilot Render Sheet & Full Gate** `[Possibly Complex: KNI offscreen render test & zero-alloc verification]`
  - Add `dotnet/Simpiens.Client.Tests/StudioArtTests.cs`:
    - Verifies `BakedSprites` loads all pilot sprites, tags, frame rates, and pivots cleanly without XNA or Aseprite installed;
    - Verifies `Simpiens.ArtBaker` deterministic round-trip (re-baking produces byte-identical output);
    - Verifies `AtlasLayout` packs the entire existing `World` sheet **plus** the baked Tactics Ogre pilot sprites comfortably inside `2048×2048`;
    - Verifies drawing a 4-layer modular `32×48` Tactics Ogre crawler (`shadow + body + tunic + helm + pickaxe`) with `DrawItem.Tint` allocates **`0 bytes`** (`AllocationCheck.AssertZero`);
    - Renders `render-output/studio-pilot-sheet.png` inside KNI showing: the `32×48` modular crawler across all 4 facing directions (`SE`, `SW` flipped, `NE`, `NW` flipped) and all 4 walk/harvest frames in 3 different tinted crawler palettes, beside the `64×56` Forge (lit + night emissive) and `64×68` / `64×42` Stone Wall tiles!
  - Visually inspect `container-output/render-output/studio-pilot-sheet.png` via `read_file` and refine the Blender rig / Aseprite post-processor until the pixel art genuinely reads as crisp *Tactics Ogre* quality!
  - Run full verification gate:
    - `dotnet build dotnet/Simpiens.slnx` & `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame` (`0` warnings);
    - `dotnet test dotnet/Simpiens.Core.Tests` (**437/437**);
    - `dotnet run --project dotnet/Simpiens.Host -- golden check` (**3/3 exact**);
    - `scripts/test-client-in-container.sh` (**100% PASS**, `0` changed legacy Mesa baselines, `0` alloc bytes).

- **A2.9 Close-Out & Documentation Reconciliation** `[Basic]`
  - Commit cleanly (`feat(art-studio): ...`), update `docs/ROADMAP.md` -> `docs/epics/epic-art.md` -> `.agents/curentfocus.txt` -> `.agents/architecture_history.md`, delete this working plan, and present `studio-pilot-sheet.png` for producer review before drafting `ART-3`.
