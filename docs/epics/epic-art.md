# Epic ART: Asset Pipeline, Tactics Ogre Pixel Budget & Visual Craft

- **Status**: `ACTIVE` (2026-12-25 on `feat/art-demess` — Plan 1 `ART-1` De-Mess Pass under way).
- **Track**: Independent (Milestone 6B: Pre-Alpha Productization & Visual Craft, resuming `Epic CLIENT M7`).
- **Source**: Producer directive (2026-12-25): immediate code-only De-Mess Pass, expansion to *Tactics Ogre*-scale pixel budgets, and an Agentic Aseprite Asset Studio blueprint.
- **Builds on**: `Epic CLIENT` (ArtCatalog, SpriteSheets, AtlasLayout, IsometricProjection), `Epic PLACES` (DressingLayer, Landmarks, Buildings), `Epic ATMOSPHERE` (2D multiplicative night lighting, combat juice, crisp zoom).
- **Complexity** ([rubric](../../.agents/rules/complexity-grading.md)): **Very Complex** as an epic (split into `Possibly Complex` plans below).

---

## 0. Producer Intent & Invariants

1. **Views read, never write:** Zero core simulation behaviour changes; `simpiens golden check` stays **3/3 unchanged**; `SessionSaveHeader.CurrentFormatVersion` stays **18**.
2. **Engine-free Presentation & MonoGame parity:** `Simpiens.Presentation` holds no XNA reference; `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame` builds with **0 warnings**; `FrameAllocationTests` stays **0 bytes/frame**; `AtlasLayout` respects the mobile-safe texture budget.
3. **Visual Direction (2026-12-25):**
   - **Immediate (`ART-1`):** Eliminate the "cheap and messy" prototype tells purely in C# — unified Hearthlight & Deep Stone palette, seamless wall runs, distinct resource nodes, detailed grounded isometric props, shaded crawlers, and mixel-free isometric motion.
   - **Long-term (`ART-2`–`ART-4`):** Expand pixel budget to *Tactics Ogre*-class tactical isometric fidelity (`64×32` ground tiles or high-density standing sprites, `32×48` 4-way directional modular paper-doll crawlers with 4-frame animations, `48×48`–`96×96` hero props/bosses) backed by an `.aseprite` pipeline (`AsepriteDotNet`) and an Agentic Asset Studio workflow.

---

## 1. Milestones & Complexity Stamps

| Milestone | Scope | Gate | Complexity |
| :--- | :--- | :--- | :--- |
| **ART-1** (Plan 1) | **Phase 1 De-Mess Pass:** Unified Hearthlight & Deep Stone palette (dark bedrock void rock, muted warm weathered stone walls, darkened cutaway wall caps), seamless wall runs (removing per-tile Lego brick outlines on stone/timber walls), 4 distinct resource node silhouettes retiring `PatternBerryBush` clones, true 2:1 isometric campfire hearth, detailed isometric Forge/Bar/Stall/Bunk/StationPlot, proportional `8×8` Stall wares, native 2:1 isometric Rug, universal grounded contact shadows (Furniture, Hall stations, Signs, Decor, Gate, Nodes), 3-tone directional `BodyKit` shading, upgraded Gatekeeper & creature shading, mixel-free crisp isometric crawler motion, softened ambient motes & organic Foul Air wisps. | `DeMessPassTests`, `ArtPinTests`, `PicturePinTests`, `AtlasIndependenceTests`, `FrameAllocationTests` 0 bytes, `golden check` 3/3, MonoGame 0 warnings, clean container renders visually inspected | **Possibly Complex** |
| **ART-2** (Plan 2) | **Aseprite / PNG Pipeline (`CLIENT M7`) & Studio Tooling:** `AsepriteDotNet` build-time baker (`Simpiens.ArtBaker`) converting `.aseprite` layers/tags/slices into deterministic `PixelSprite` / manifest packages inside `Simpiens.Presentation`, plus Agentic Asset Studio scripts (palette enforcer, iso-grid validator, review-sheet compositor). | Baker determinism tests, sample `.aseprite` round-trip, `ArtPinTests` + `AtlasLayoutTests` pass | **Possibly Complex** |
| **ART-3** (Plan 3) | **Tactics Ogre Pixel Budget & Modular Paper-Doll Rig:** Upgrade `IsometricProjection` / `IsometricArtTable` to expanded art-pixel budget (`64×32` tiles, `32×48` characters), replace `BodySlots` pre-baking with modular paper-doll layers (base body + outfit/armour + hair/helm + held weapon/tool) on the shared World sheet, 4-way isometric facing (2 drawn angles + horizontal flip), variable-length 4-frame walk/work/attack animation loops. | Directional facing & animation tests, `FrameAllocationTests` 0 bytes, `FrameTimeGateTests`, `AtlasLayoutTests` within budget | **Very Complex** *(split into `Possibly Complex` sub-plans; developer supervised)* |
| **ART-4** (Plan 4) | **Hero Asset Replacement, Auto-Tiled Architecture & Cutscenes:** Studio-produced Aseprite hero sprites for all crawlers, stations, creatures, bosses (Matriarch, Gatekeeper), angled Descent Gate, doorway arches/auto-tiled walls, `48×48` creature portraits, and replacing blown-up hard cutscenes with in-engine staged scenes or unified-scale key art. | Visual inspection pass, full container client gate, `golden check` 3/3 | **Possibly Complex** |

---

## 2. Acceptance Checklist (Delivered Work Only)

*(Plan 1 `ART-1` in progress on `feat/art-demess`.)*
