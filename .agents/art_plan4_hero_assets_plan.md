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

## Sub-Plan `ART-4B` — Hero Asset Replacement, Auto-Tiled Architecture & Cutscenes *(queued after `ART-4A`)*
**Complexity:** Possibly Complex

- [ ] **Wave 1 — Creatures, Bosses & Descent Gate** `[Possibly Complex]`
  - Studio `.aseprite` hero replacements for Rat, Beetle, Spider, Spinner, Matriarch, Gatekeeper, and angled Descent Gate (Sealed & Open).
- [ ] **Wave 2 — Outpost Props, Stations, Nodes, Furniture, Decor, Caravan & Landmarks** `[Possibly Complex]`
  - Studio `.aseprite` hero replacements for Hearth, 4 Resource Nodes, Still, Bar, Stall, Bunk, Drill Yard, Brew Barrel, Kitchen, Training Dummy, Caravan, Furniture/Decor, and Landmarks.
- [ ] **Wave 3 — Auto-Tiled Walls/Doorways/Arches, `64×64` Portraits & Cutscenes** `[Possibly Complex]`
  - Wire `pilot_stone_wall` plus corners/doorways/arches, upgrade portraits to `64×64`, and replace blown-up hard cutscenes with in-engine staged scenes or unified-scale key art.
