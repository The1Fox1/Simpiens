# Epic ATMOSPHERE Plan 1: 2D Multiplicative Lightmap, Firelight Flicker & Emissive Accents (`ATM-1`)

- **Branch:** `feat/atmosphere`
- **Epic:** [docs/epics/epic-atmosphere.md](../docs/epics/epic-atmosphere.md)
- **Complexity:** Possibly Complex (multi-pass `RenderTarget2D` multiplicative/additive lighting pipeline across `Simpiens.Presentation` and `Simpiens.Client` with zero-alloc & MonoGame parity invariants)
- **Invariants:** Core `golden check` 3/3 unchanged; save format `17` unchanged; `FrameAllocationTests` 0 bytes; `AtlasIndependenceTests` 0 px diff; MonoGame 0 warnings; daytime pixel renders unchanged.

---

## Phase 1: Presentation Lightmap Model, Ambient Curves & Flicker (`Simpiens.Presentation`) — **Possibly Complex**
1. **Add emissive role/layer** `[Basic]` — `DrawRole.Emissive = 11`, `RenderLayer.Emissive = 29` (between `RenderLayer.Light = 28` and `RenderLayer.Labels = 30`), map in `IsometricProjection` and `TopDownProjection`, grow `ScenePen._layers`.
2. **Add time-of-day ambient colours** `[Basic]` — Keep `NightTint.ShadeAt`/`DarknessAt` intact (`NightTintTests`), add `DayAmbient`, `DuskAmbient`, `NightAmbient`, `DawnAmbient`, `Ambient(float)`, `AmbientAt(long)`.
3. **Add firelight flicker & station light rules** `[Possibly Complex: deterministic station lighting without breaking t=0 tests]` — `NightLights.Flicker(Vec2, float)` returning `1f` at `viewSeconds <= 0f`, `Ember`/`StillGlow` colours, `NightLights.TryOfStation(kind, built, lit, ...)`.
4. **Update `WorldScene` night & emissive emitters** `[Possibly Complex: WorldScene light & emissive pass]` — Expose `HasNightLighting` / `NightAmbient`, emit flickered `DrawRole.Light` pools including built+lit Forges/Stills, and emit `DrawRole.Emissive` cores over hearth, lit Forge/Still, light-giving decor/landmarks, and boss creatures.

## Phase 2: Client Half-Res Lightmap & Multiplicative Composite (`Simpiens.Client`) — **Possibly Complex**
1. **Thread `RenderDestination` across captures and screens** `[Basic]` — `SimpiensGame.RenderDestination`, `FrameCapture.Read`, `PlayScreen.Draw`, `WorldView.Draw`.
2. **Implement half-res `RenderTarget2D` 2D lightmap & composite in `WorldRenderer`** `[Possibly Complex: XNA 4 multiplicative + additive blend states & transform]` — Lazily allocate/resize `(w/2, h/2)` `_lightmap`, draw `DrawRole.Light` additively over `NightAmbient`, rebind destination target, multiply `_lightmap` over world at `DrawRole.Night`, add soft glow bloom halo at `DrawRole.Light`, add `DrawRole.Emissive` cores at `DrawRole.Emissive`. Zero change when `HasNightLighting == false`.

## Phase 3: Verification, Visual Inspection & Commits — **Possibly Complex**
1. **Add `AtmosphereLightingTests.cs`** `[Possibly Complex: unit + offscreen render verification]` — Verify `NightTint.AmbientAt`, `NightLights.Flicker`, `TryOfStation`, `WorldScene.HasNightLighting`/`Emissive`, dark-vs-lit pixel contrast at night, and daytime invariance.
2. **Run builds, tests & container baseline record** `[Basic]` — Build `Simpiens.slnx` + MonoGame (0 warnings), run `golden check` (3/3), run targeted tests + `scripts/test-client-in-container.sh --record`.
3. **Visually inspect every changed PNG & verify clean container pass** `[Possibly Complex: tuning ambient/boost if too dark or washed out]` — Inspect `render-iso-night-t6800.png`, `render-iso-tavern-night-t6800.png`, `render-outpost-expedition.png` (and any other changed renders), confirm zero daytime changes, re-run `scripts/test-client-in-container.sh` cleanly, and commit code + baselines in two clean commits before handing back for Plan 2.
