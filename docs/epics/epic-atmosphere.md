# Epic ATMOSPHERE: 2D Lighting, Combat Juice, Zoom & Fog

- **Status**: ACTIVE (2026-12-16). Plan 1 (`ATM-1`) drafted and under way on `feat/atmosphere`.
- **Track**: Independent (Milestone 6A: Playability & Atmosphere Pass, following [Epic UI-6](epic-ui-6.md) and preceding `Epic AUDIO`).
- **Source**: [Critical Product, UX & Visual Polish Review](../reviews/game-critique-and-polish.md) §3 (2026-12-15), accepted by the producer ("I accept this restructure..."). Also absorbs the desktop whole-step zoom work from [Epic CLIENT](epic-client.md) §4.
- **Builds on**: `Epic CLIENT` (WorldRenderer, CameraRig, SpriteSheets), `Epic PLACES` (DressingLayer, NightTint, NightLights, Landmarks, Winding Delve fog), `Epic UI-6` (Map-first play).
- **Complexity** ([rubric](../../.agents/rules/complexity-grading.md)): **Possibly Complex** as an epic (3 `Possibly Complex` plans; pure `Simpiens.Presentation` and `Simpiens.Client` visual & camera polish with zero core simulation behaviour changes or save format bumps).

---

## 0. Producer Intent & Scope Boundaries

Following `Epic UI-6`, the simulation's clarity and diagnostics are surfaced on the Map view. **Epic ATMOSPHERE** transforms visual atmosphere and live game feel purely in C# / KNI rendering without waiting for external PNG/Aseprite asset replacement (`Epic ART`):
1. **Views read, never write:** Zero core simulation behaviour changes; `dotnet run --project dotnet/Simpiens.Host -- golden check` stays **3/3 unchanged**; `SessionSaveHeader.CurrentFormatVersion` stays **17**.
2. **Engine parity & zero allocations:** Every XNA type stays XNA 4 standard so `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame` builds with **0 warnings**. Hot render/scene paths stay **0 bytes/frame** (`FrameAllocationTests`), and `FrameTimeGateTests` + `AtlasIndependenceTests` hold.
3. **Motion gating:** World camera micro-shake respects `ClientOptions.UiMotion` (active in the live desktop build, deterministic/off in render & test suites so baselines never drift mid-shake).

---

## 1. User Stories

| # | As a player, I want… | So that… | Milestone |
| :-: | :--- | :--- | :-: |
| 1 | night and dusk/dawn to use a warm 2D multiplicative lightmap with additive glow and live firelight flicker | hearths, lanterns, active forges/stills, and crystal spires genuinely illuminate rooms instead of washing out under a muddy grey alpha veil | `ATM-1` |
| 2 | emissive cores on flames, coals, lanterns, crystals, and boss eyes at night | active torches, furnaces, and bosses read clearly in dark chambers | `ATM-1` |
| 3 | crisp hit-flash + compact health bars when injured, directional slash arcs, rotated trailing projectiles, floating popups (`+gold`, damage), particles, and boss slam screen shake | watching fights, mining, smithing, and stall trading feels responsive and alive | `ATM-2` |
| 4 | crisp zoom tiers (no mixed-pixel shimmer), zoom-fading landmark-safe map labels, plank floor variants without moiré, and feathered mist fog shrouds | the outpost reads like cohesive handcrafted pixel art at every zoom level | `ATM-3` |

---

## 2. Milestones & Complexity Stamps

| Milestone | Scope | Gate | Complexity |
| :--- | :--- | :--- | :--- |
| **ATM-1** (Plan 1) | **2D Multiplicative Lightmap, Firelight Flicker & Emissive Accents:** Half-res `RenderTarget2D` 2D lightmap (dusk warm-peach, night deep-indigo, dawn cool-blue) + additive `DrawRole.Light` pools composited over the world via multiplicative blend; subtle additive bloom pass; deterministic `NightLights.Flicker` on fires/lamps; active lit `Forge`/`Still` station lights; `DrawRole.Emissive` glowing cores over hearths, lit stations, light decor/landmarks, and bosses. | `AtmosphereLightingTests`, `NightTintTests`, `LandmarkTests`, `FrameAllocationTests`, `golden check` 3/3, MonoGame 0 warnings, inspected night container renders | **Possibly Complex** |
| **ATM-2** (Plan 2) | **Combat & Economy Juice:** `EntityView.CrawlerHealth` (presentation-only readout) for compact injured health bars on hurt crawlers + `100ms` crisp hit-flash replacing flat red blob; directional melee slash arcs; rotated shots (`atan2`) with fading trails + impact sparks; pooled floating world popups (`+gold`, damage, heals, milestones); lightweight pooled particles (dirt dust, ore/forge sparks, alchemy steam, healing motes, bleeding drops); damped boss-slam camera micro-shake gated by `ClientOptions.UiMotion`. | Unit + render + `FrameAllocationTests` 0 bytes + `FrameTimeGateTests` + `golden check` 3/3 + inspected combat/trade renders | **Possibly Complex** |
| **ATM-3** (Plan 3) | **Crisp Zoom, Zoom-Responsive Labels, Plank Variants, Textured Fog & Gate (`ATM-G`):** Whole-pixel zoom steps in `CameraRig` / `CameraInput` eliminating non-integer texel shimmer; smooth room-label fade when zoomed close + hazard pill backings + landmark-clear label anchors; 4 isometric/top-down plank floor variants killing tavern/bunkhouse moiré (`BuildingSprites` / `DressingLayer`); `64×64` multi-octave feathered mist shroud (`FogCloud`); `ATM-G` live gate, `AtlasIndependenceTests` 0 px diff, container full pass & close-out. | Live `ATM-G` gate, `AtlasIndependenceTests`, `FrameAllocationTests`, `FrameTimeGateTests`, `dotnet test`, `golden check` 3/3, MonoGame 0 warnings, container renders exact | **Possibly Complex** |

---

## 3. Definition of Done

1. **Automated Coverage:** All lightmap, ambient curve, flicker, combat juice, particle/popup pooling, zoom snapping, plank variant, and fog tests pass in `Simpiens.Client.Tests`.
2. **Invariants & Parity:**
   - `dotnet run --project dotnet/Simpiens.Host -- golden check` passes **3/3 unchanged**; `Simpiens.Core.Tests` passes **100%**.
   - `SessionSaveHeader.CurrentFormatVersion` remains **17**; `FrameAllocationTests` stays **0 bytes**.
   - `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame` compiles with **0 warnings**.
   - `scripts/test-client-in-container.sh` passes **100%** after visually inspected baseline updates.
3. **Docs Reconciled:** `docs/ROADMAP.md` updated first, then this spec (`COMPLETED`), `.agents/curentfocus.txt`, and `.agents/architecture_history.md`.

---

## 4. Out of Scope (Owned by Later Epics)

- Ambient loops, music stems & sound effects → `Epic AUDIO`
- Title screen, multi-slot saves, onboarding checklist & settings UI → `Epic SHELL`
- PNG/Aseprite import pipeline, directional facing, bespoke `32×32`+ hero props/bosses & auto-tiled walls → `Epic ART` (`Epic CLIENT M7`)
