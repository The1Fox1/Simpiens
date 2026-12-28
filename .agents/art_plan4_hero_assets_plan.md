# Epic ART Plan 4 (`ART-4`): Pipeline Completion & Hero Asset Replacement

- **Branch:** `feat/art4-hero-assets` (cut from merged `main` at `f746fad9`, PR #44)
- **Complexity:** Possibly Complex (split into two sequential `Possibly Complex` sub-plans: `ART-4A` and `ART-4B`)
- **Epic:** [`docs/epics/epic-art.md`](../docs/epics/epic-art.md)
- **Hard Invariants:**
  - `Simpiens.Core` remains 100% untouched (`simpiens golden check` = 3/3 exact, save format `18`, `Simpiens.Core.Tests` 437/437).
  - `ViewMode.TopDown` (and all TopDown `PicturePinTests`, `ArtCatalogTests["top-down"]`, and TopDown Mesa baselines) remains 100% bit-exact untouched.
  - `Simpiens.Presentation` has zero XNA references; KNI & MonoGame build with 0 warnings / 0 errors.
  - `AtlasLayout.Pack` fits inside `2048×2048` in both `TallestFirst` and `Reversed` orders; `AtlasIndependenceTests` exact; `FrameAllocationTests` = 0 bytes/frame.

---

## Sub-Plan `ART-4A` — Asset Pipeline Completion & Generic Baked Override Engine
**Complexity:** Possibly Complex *(DONE 2026-12-26 on `feat/art4-hero-assets`)*

- [x] **A4.1 — CI Baker Gate** `[Basic]`
  - Added `dotnet run --project dotnet/Simpiens.ArtBaker -c Release --no-build -- --check` to `.github/workflows/dotnet.yml` immediately after `Build` and before `Test the core`.
- [x] **A4.2 — Generic `BakedArtOverlays` & `IsometricArtTable.AddOrBaked`** `[Possibly Complex: generic baked overlay pipeline across Presentation & WorldScene]`
  - Created zero-alloc `dotnet/Simpiens.Presentation/Art/Baked/BakedArtOverlays.cs` indexing `BakedSprites` overrides per `ArtId` (body/composite, optional shadow, optional emissive, optional `unlit`/`lit` state tags).
  - Added `IsometricArtTable.AddOrBaked(...)` and routed all replaceable isometric entries through it (props, stations, walls, nodes, creatures, bosses, gates, caravan, furniture, decor, landmarks).
  - Removed hardcoded Forge fields/methods from `ModularCrawlerArt.cs` and wired generic `_bakedOverlays` into `WorldScene` (`AddStation`, `AddEmissives`, `AddProp`, `AddStall`, `AddGates`, `AddCaravan`, `AddFurniture`, `AddDecor`, `AddBuildings`, `AddCreature`).
- [x] **A4.3 — Atlas Headroom Upgrade (`DrawSheet.Bodies`)** `[Possibly Complex: new DrawSheet.Bodies sheet across Presentation, Client & tests]`
  - Moved TopDown-only `BodySlots` (`1,664` blank cells) out of `SpriteSheets.World` onto dedicated `DrawSheet.Bodies` (`SpriteSheets.Bodies`) so Isometric keeps 1 single world texture batch with massive `2048×2048` headroom for `ART-4B`.
  - Updated `ArtPiece.WithSprite(sprite, sheet)`, `CrawlerBodies`, `WorldScene`, `ClientGraphics`, `IsometricArtTests`, `CrawlerBodiesTests`, `BodyMapReviewTests`, `ModularCrawlerTests`, `StationsOnTheMapTests`, and added `StudioArtTests` checks for headroom, zero-alloc overlays, and generic Forge rendering.
- [x] **A4.4 — Incremental Manifest-Driven Orchestrator** `[Basic]`
  - Created `art-src/studio-recipes.json` and `tools/studio/studio_build.py` (SHA-256 input/output cache in `art-src/scratch/.build-cache.json`, `--list`, `--only`, `--force`, `--lint-only`, `--no-bake`, `--review`, always linting via `studio_lint.py` and baking/checking via `Simpiens.ArtBaker`).
  - Turned `tools/studio/build_pilot.py` into a thin backwards-compatible wrapper delegating to `studio_build.py`.

---

## Sub-Plan `ART-4B` — Hero Asset Replacement, Auto-Tiled Architecture & Cutscenes *(DONE 2026-12-27 on `feat/art4-hero-assets`; ready for review/merge)*
**Complexity:** Possibly Complex

- [x] **Wave 1 — Creatures, Bosses & Descent Gate** `[Possibly Complex]` *(DONE 2026-12-26)*
  - 7 Lane B studio `.aseprite` hero replacements (`art4_wave1_creatures_gate`): Burrow Rat (`32×32`), Stone Beetle (`36×32`), Cave Spinner (`40×36`), Matriarch (`48×48`), Gatekeeper (`72×80`), and angled Descent Gate Sealed & Open (`96×96`, `pivot=[48,74]`, unclipped bottom threshold).
- [x] **Wave 2 — Outpost Props, Stations, Nodes, Furniture, Decor & Caravan** `[Possibly Complex]` *(DONE 2026-12-26)*
  - 25 Lane B studio `.aseprite` hero replacements: Wave 2A (`art4_wave2_outpost_props`, 14 assets: Hearth, 4 Resource Nodes, Stall, Bunk, Still, Bar, Brew Barrel, Kitchen, Drill Yard, Training Dummy, Caravan) and Wave 2B (`art4_wave2b_furnishings`, 11 assets: Sign, Table, Stool, Chair, Bench, Lantern, Torch, Banner, Plant, Trophy, Cairn).
  - Exact integer pivot normalization in `ArtBakeEngine.cs`; `TryAddBakedEmissive` hooks in `WorldScene.cs` for `EntityType.Resource` and `Caravan`; `61/61` lint PASS; `BakedArtPack.bin` `45` assets / `513` frames (`72,484` B, hash `17565500947807577388UL`); `748/748` clean container Client (**0** changed TopDown baselines), `437/437` Core, `3/3` golden, KNI & MonoGame `0` warnings.
- [x] **Wave 3 — Auto-Tiled Walls/Pillars, 12 Landmarks, `48×48` Creature Cards & `320×180` Cutscenes** `[Possibly Complex]` *(DONE 2026-12-27)*
  - 12 Retro Diffusion isometric floor landmarks (`art-src/landmarks/`), 5 full-bleed `48×48` RD creature portrait cards (`art-src/portraits/`), 3 `320×180` RD cutscene backdrops (`art-src/cutscenes/`) paired with `2×` modular paper-doll characters (`ModularCrawlerArt.ResolveForCutscene`), and 8 seamless Blender auto-tiled stone/timber wall & corner/doorway pillar tiles (`art-src/blender/render_iso_architecture.py`, `DressingLayer.IsWallPillar`).
  - Patched `studio_generate.py` for async `202` task polling; excluded `backdrop`/`card` categories from `SpriteSheets.World` via `BakedArtPack.WorldSprites`; spend `$4.12` RD (`$0.88` remaining); `90/90` lint PASS; `BakedArtPack.bin` `73` assets / `553` frames (`172,512` B, hash `3030439887276235686UL`); `749/749` clean container Client (**0** changed TopDown baselines), `437/437` Core, `3/3` golden, KNI & MonoGame `0` warnings.
- [x] **Crawler Rounding, Faces & Hairstyles Polish Pass** `[Possibly Complex]` *(DONE 2026-12-27)*
  - Subtle organic rounding (`create_ellipsoid`/`create_capsule`) across modular `32×48` rig in `art-src/blender/render_iso_rig.py`; pixel-exact `crawler_face` pass (1×2 px SE awake eyes, closed eyelids on `sleep`/`collapsed`, empty on NE); `crawler_beard`, `crawler_hair_ponytail`, `crawler_hair_curls`, `crawler_hair_mohawk`, refined `crawler_hair_short`/`crawler_hair_long` + `shaved`.
  - Zero-alloc `LookCatalog.Option(...)` mapping in `ModularCrawlerArt.cs`, painter's order wired into `WorldScene.cs` & `CutsceneArt.cs`, `StudioArtTests` 3× lineup & `ModularCrawlerTests.ResolveMapsAllLookCatalogHairStylesAndFacialHair`; `95/95` lint PASS; `BakedArtPack.bin` `78` assets / `693` frames (`180,776` B, hash `12297859789330641484UL`); `750/750` clean container Client (**0** changed TopDown baselines), `437/437` Core, `3/3` golden, KNI & MonoGame `0` warnings.
- [x] **Cutscene Bust Portraits Pass — Option 1B/1A** `[Possibly Complex]` *(DONE 2026-12-27)*
  - Replaced standing isometric `32×48` CG pawns with 3 Retro Diffusion `64×80` eye-level story busts (`bust_tara`, `bust_bob`, `bust_guild`, `$0.60` RD spend / `$0.28` remaining) mounted on `DrawSheet.Backdrop` (`SpriteSheets.World` untouched) plus 4 deterministic framed `52×52` `PortraitKit.BakeFramed` fallback busts; docked flush behind `CutsceneTextBox`'s top border (`BustScale = 2f`, `BustBaseY = 283f`, `InactiveDropY = 4f`, `SlotX = 92f / 548f`).
  - Removed unused `ModularCrawlerArt.ResolveForCutscene`; updated `CutsceneScreenTests` & `StudioArtTests`; `98/98` lint PASS; `BakedArtPack.bin` `81` assets / `696` frames (`187,951` B, hash `3998800216060859027UL`); `750/750` clean container Client (**0** changed map baselines, **0** `PicturePinTests` changes), `437/437` Core, `3/3` golden, KNI & MonoGame `0` warnings.
