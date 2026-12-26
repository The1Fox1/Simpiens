# Epic ART Plan 3 (`ART-3`): *Tactics Ogre* `64×32` Pixel Budget & Live 4-Way Modular Paper-Doll Crawlers

- **Epic:** [docs/epics/epic-art.md](../docs/epics/epic-art.md) (`ACTIVE`; Plan 1 merged PR #42 `26d1188e`, Plan 2 merged PR #43 `3f1d2a86`)
- **Branch:** `feat/art3-tactics-ogre` (branched from `main` `3f1d2a86`)
- **Status:** Active at producer go (2026-12-25: "Merge the current PR and proceed with ART-3").
- **Complexity:** **Possibly Complex** per sub-plan *(Epic `ART-3` is `Very Complex` as a whole; split cleanly per `.agents/rules/complexity-grading.md` into two sequential `Possibly Complex` sub-plans: `ART-3A` asset library + 4-way facing engine, then `ART-3B` `64×32` isometric projection switch + live `WorldScene` paper-doll rendering + visual container gate).*

---

## 0. Invariants & Guardrails
1. **Zero `Simpiens.Core` edits:** `simpiens golden check` stays **3/3 exact**; `Simpiens.Core.Tests` stays **437/437**; save format stays **18**.
2. **TopDown view 100% preserved:** `ViewMode.TopDown`, `TopDownArtTable`, `BodySlots`, `BodyKit`, `PortraitKit`, and all TopDown `PicturePinTests` & `ArtCatalogTests["top-down"]` remain untouched.
3. **Atlas & Zero-Alloc Discipline:** `SpriteSheets.World` (with native `64×32` isometric tiles/walls + baked `32×48` modular crawler layers + baked `64×56` Forge) stays well inside `AtlasLayout.MaxTextureSize = 2048` in both `TallestFirst` and `Reversed` orders; `FrameAllocationTests` and steady-frame modular crawler drawing allocate **`0` bytes**; KNI & MonoGame compile with **0 warnings**.
4. **Honest visual QA:** Inspect every key live *Tactics Ogre* container render via `read_file` before closing out.

---

## Sub-Plan `ART-3A` — Complete 11-Layer Modular Crawler Library & 4-Way Facing Engine
**Complexity:** **Possibly Complex** *(expanding the Blender 5.2 parametric rig to 11 Holdout-occluded layers across 6 pose states + zero-alloc directional facing in `CrawlerAppearance` + `ModularCrawlerArt` index registry).*

- **A3.1 Expand Blender `32×48` Modular Crawler Rig to Complete Simpiens Set** `[Possibly Complex: 11 Holdout-occluded modular layers across 6 states × 2 angles]`
  - Update `art-src/blender/render_iso_rig.py` to generate **28 frames** per modular asset (`14` SE front-right + `14` NE back-right: `idle` 2f, `walk` 4f, `work` 4f, `seated` 1f, `sleep` 2f, `collapsed` 1f) across **11 cleanly separated `.aseprite` files**:
    1. `crawler_body.aseprite` (`shadow` + `body`: neutral skin/face/arms/neck + leather boots; tinted by `LookPalettes.SkinOf`)
    2. `crawler_trousers.aseprite` (`body`: neutral trousers; tinted by `LookPalettes.SecondaryOf`)
    3. `crawler_tunic.aseprite` (`body`: *Tactics Ogre* flared surcoat + shoulder mantle + leather belt & brass buckle; tinted by `LookPalettes.PrimaryOf`)
    4. `crawler_hair_short.aseprite` (`body`: cropped neutral hair cap; tinted by `LookPalettes.HairOf`)
    5. `crawler_hair_long.aseprite` (`body`: longer tousled neutral hair; tinted by `LookPalettes.HairOf`)
    6. `crawler_tabard.aseprite` (`body`: guild surcoat tabard & gold crest trim over tunic for `Standing == GuildMember`)
    7. `crawler_helm_iron.aseprite` (`body`: sleek steel kettle-helm + brass band + nasal guard for `Worn.Head`)
    8. `crawler_armour_coat.aseprite` (`body`: padded pauldrons & chest cuirass/coat overlay for `Worn.Body`, neutral-ramped so `ItemArt` primary colors tint leather/chitin/hazard suits!)
    9. `crawler_tool_pickaxe.aseprite` (`body`: oak + steel pickaxe for harvesting & tool wear)
    10. `crawler_weapon_blade.aseprite` (`body`: forged short-sword + buckler for melee weapons)
    11. `crawler_weapon_bow.aseprite` (`body`: recurve oak shortbow for ranged weapons)
  - Update `tools/studio/build_pilot.py` (generating all 11 crawler `.aseprite` layers + `pilot_forge.aseprite` + `pilot_stone_wall.aseprite`), lint 100% via `studio_lint.py` (`0` errors, `0` warnings), update `art-src/art-manifest.json`, bake with `Simpiens.ArtBaker` + verify `--check`.

- **A3.2 4-Way Crawler Directional Facing & Variable-Frame Timing (`CrawlerAppearance.cs`)** `[Possibly Complex: zero-alloc screen-velocity facing tracking with hysteresis]`
  - Add `CrawlerFacing : byte` (`SouthEast = 0, SouthWest = 1, NorthEast = 2, NorthWest = 3`) with `IsBack(facing)` and `FlipX(facing)`.
  - Extend `CrawlerAppearance` with zero-alloc `AdvanceFacing(WorldViewFrames frames, IViewProjection projection)` and `FacingOf(EntityId id)` (tracking screen-space `(dx, dy)` movement deltas across ticks; preserving last facing when stopped; seeding initial deterministic facing from `entity.Id`).
  - Add `ModularFrame(int fromFrame, int frameCount, float fps, float viewSeconds, EntityId id)` giving smooth 4-frame animation loops with per-crawler phase offset so groups never step in robotic lockstep.

- **A3.3 `ModularCrawlerArt` Registry & Unit Tests (`ModularCrawlerTests.cs`)** `[Basic]`
  - Mount `BakedSprites.Pack.AllSprites` onto `SpriteSheets.World` (at the end after `BodySlots`, keeping all existing indices intact!) and create `Simpiens.Presentation/Art/People/ModularCrawlerArt.cs` pre-resolving every baked layer's `SpriteSheets.World` sprite indices once at startup (`0` allocs per frame).
  - Add `dotnet/Simpiens.Client.Tests/ModularCrawlerTests.cs` covering 4-way facing transitions, pose-to-tag mapping, look/hair/gear/tabard/weapon layer composition, atlas headroom, and `0`-byte emission.

---

## Sub-Plan `ART-3B` — `64×32` *Tactics Ogre* Projection, Native `64×32` Floors/Walls & Live `WorldScene` Rendering
**Complexity:** **Possibly Complex** *(raising `IsometricSprites.TileWidth`/`TileHeight` to `64×32`, scaling procedural isometric tiles/walls/props + legacy catalog sizes cleanly, wiring live multi-layer crawlers & baked Forge into `WorldScene`, and verifying all live container renders).*

- **A3.4 Native `64×32` Isometric Budget (`IsometricSprites`, `GroundSprites`, `ShadowSprites`, `BuildingSprites`, `WallSprites`, `DecorSprites`, `IsometricArtTable`)** `[Possibly Complex: scaling procedural isometric tiles/walls/props cleanly to 64x32 with zero seams or atlas overflow]`
  - Update `IsometricSprites`: `TileWidth = 64`, `TileHeight = 32`, `WallRise = 36`, `LowWallRise = 10`, plus proportional `64×32`-scale dimensions for Bunk, Stall, Still, Bar, Plot, DrillYard, Shadow, and SelectionRing (scaled brick courses, timber planks, and smooth ground/roof detail).
  - Update `DecorSprites.IsoRug` to native `128×64` (2×2 cells on `64×32` tiles, zero affine shear!).
  - Update `BuildingSprites` (`FoundationsRise = 10`, crisp `64×32` plank floorboards & `64×68` vertical-plank timber walls) and `WallSprites` (scaled dressing features on `64×68` / `64×42`).
  - Update `IsometricArtTable`:
    - `Standing = 32f`, proportional offsets/heights (`NameHeight = 1.65f`, `CarryHeight = 1.80f`, `BadgeHeight = 1.50f`, `ThoughtHeight = 1.50f`, `RideHeight = 0.70f`);
    - Mount baked `64×56` `pilot_forge` (`unlit` / `lit` animated frames) directly as `ArtKeys.PropForge` (or lit/unlit selection in `WorldScene`);
    - Scale not-yet-replaced legacy `16×16` procedural sprites (nodes, furniture, creatures, items, scatter, landmarks, hazards, gate) cleanly at exact integer `2×` art-pixel size so everything matches the `64×32` world scale with zero mixels until `ART-4` replaces them with native studio `.aseprite` files!

- **A3.5 Live 4-Way Modular Paper-Doll Crawlers & Baked Forge Emissives in `WorldScene.cs`** `[Possibly Complex: zero-alloc multi-layer AddCrawler + HurtCoat flash + baked Forge night emissive]`
  - In `WorldScene.Build`: call `Appearance.AdvanceFacing(frames, Projection)`.
  - In `WorldScene.AddCrawler`: when `Projection is IsometricProjection && ModularCrawlerArt.IsReady`:
    - Emit the zero-alloc 4-way `32×48` modular paper-doll stack (`shadow -> body [Skin] -> trousers [Secondary] -> tunic [Primary] -> armour/coat [Worn.Body] -> tabard [Guild] -> hair [Hair] or helm [Worn.Head] -> held pickaxe/blade/bow`), pixel-snapped (`SnapToPixel = true`), mirrored via `FlipX` for `SW`/`NW`, sharing `Pick`, and flashing crisp `HurtCoat` silhouette over `body` + `tunic` on hits;
    - Collapsed/carried crawlers draw their native `collapsed` prone pose (`0°` rotation, no blurry `90°` rotated sprite!).
  - In `WorldScene.AddStations` & `AddEmissives`: use baked `64×56` Forge frames (`unlit` when unlit, animated `lit` frames when lit) and render its baked `emissive` fire/firebox sprite crisply over the night lightmap!

- **A3.6 Update Tests, Re-Record Pins & Visually Inspect Live *Tactics Ogre* Renders** `[Possibly Complex: visual QA & tuning across live Outpost shots]`
  - Update `IsometricArtTests`, `ArtCatalogTests["isometric"]`, `DeMessPassTests`, `StudioArtTests`, `ArtPinTests` (`SIMPIENS_RECORD_ART=1`), and isometric `PicturePinTests` (confirming TopDown pins remain unchanged!).
  - Run `scripts/test-client-in-container.sh --record` and inspect live *Tactics Ogre* renders (`render-iso-t300.png`, `render-iso-t400-zoomed-selected.png`, `render-iso-workshop-row.png`, `render-iso-gate-t300.png`, `render-iso-night-t6800.png`, `render-iso-tavern-night-t6800.png`, `render-iso-t300-walls-full.png`, `render-iso-hurt-t11100-zoomed.png`) via `read_file`; refine any rough edges before final verification.

- **A3.7 Full Verification Gate & Close-Out** `[Basic]`
  - Clean `scripts/test-client-in-container.sh` (100% PASS, `0` alloc bytes, `AtlasIndependenceTests` clean, `FrameTimeGateTests` green), `Simpiens.Core.Tests` (**437/437**), `simpiens golden check` (**3/3 exact**), `Simpiens.ArtBaker --check` (**OK**), KNI & MonoGame **0 warnings**.
  - Commit cleanly, reconcile docs (`ROADMAP.md` -> `epic-art.md` -> `curentfocus.txt` -> `architecture_history.md`), delete this working plan, and present before/after live *Tactics Ogre* screenshots.
