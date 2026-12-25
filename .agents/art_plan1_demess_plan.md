# Epic ART — Plan 1: Phase 1 De-Mess Pass (`ART-1`)

- **Status:** In progress on `feat/art-demess` (cut from `main` at `d8edee8a` after PR #41 merged Epic LIFE-3).
- **Complexity:** **Possibly Complex** *(touches sprite generators, palette/value hierarchy, isometric rendering motion, art/picture pins, and container baselines across `Simpiens.Presentation` and `Simpiens.Client.Tests`; zero simulation/save changes).*

---

## Phase A — Architecture, Palette & Seamless Walls
**Complexity:** **Possibly Complex** *(re-colours void rock, stone/timber walls, and wall dressing; changes all map renders).*

1. **A.1 Deep bedrock void rock & Hearthlight stone/timber walls** `[Possibly Complex: art generation & palette tuning]`
   - Darken `IsometricSprites.RockPixels` from noisy mid-grey to deep subterranean basalt bedrock (`~10%` luma) so dungeon rooms frame cleanly.
   - Replace screaming Tailwind `#94A3B8` stone wall caps with warm weathered dungeon stone, darker cutaway caps on `Iso_Wall_Low`, warm lit left / cool shaded right faces, and remove per-tile perimeter dark boxes (`edge`) from `IsometricSprites.WallPixels` and `BuildingSprites.TimberBlock` so consecutive wall tiles merge into continuous masonry and timber runs instead of Lego blocks.
   - Refine `IsometricSprites.Shadow` into a two-tier soft dark-indigo contact ellipse (core + feathered rim).
2. **A.2 Soften ambient dust motes & organic Foul Air puffs** `[Basic]`
   - Soften `AmbientSprites` motes (warm biome-matched tints, lower alpha so they stop reading as white dead pixels).
   - Upgrade `HazardSprites.Puff` from flat circles to multi-lobe billowing pixel smoke wisps.

## Phase B — Resource Nodes, Campfire, Hero Props, Rug & Grounding Shadows
**Complexity:** **Possibly Complex** *(replaces 4 node clones, campfire, 5 isometric prop cubes, rug, and adds contact shadows across furniture/hall/decor/gate sprites).*

3. **B.1 Retire `PatternBerryBush` clones with 4 distinct node silhouettes** `[Basic]`
   - Replace `Resource_BerryBush`, `Resource_OreVein`, `Resource_HerbPatch`, and `Resource_Glowstone` in `ProceduralSprites.cs` with 4 unique Hearthlight silhouettes (leafy berry shrub, jagged iron-streaked rock outcrop, organic herb stems with blossoms, faceted amber crystal cluster on dark stone) with grounded contact shadows.
4. **B.2 True 2:1 isometric campfire hearth** `[Basic]`
   - Redraw `Anchor_Campfire_0` / `Anchor_Campfire_1` as a perspective oval stone firepit with crossed charred logs, ember bed, 2-frame rising flames, and base shadow (retiring the 90° top-down wheel).
5. **B.3 Detailed isometric Forge, Bar, Stall, Bunk & StationPlot + proportional Stall wares** `[Possibly Complex: multi-prop isometric pixel art & catalog display config]`
   - Upgrade `Iso_Forge` (masonry base, recessed firebox arch, glowing ember pit, side iron anvil, shadow), `Iso_Bar` (panelled oak bar with overhanging polished lip, proper mugs with handles & foam, shadow), `Iso_Stall` (oak counter panelling, draped weathered burgundy/linen cloth, corner canopy posts, shadow), `Iso_Bunk` (wooden bedposts/headboard, shaded pillow, muted wool quilt folds, shadow), and `Iso_StationPlot` (crisp oak stakes & hemp rope).
   - Switch `IsometricArtTable.DisplayPicture` to `ItemPicture.Carried` (`8×8` compact wares) with aligned `DisplaySlots` so goods are proportional beside crawlers.
6. **B.4 Native 2:1 isometric Rug & universal prop contact shadows** `[Possibly Complex: new isometric rug sprite & scene floor placement]`
   - Add native 2:1 diamond woven `DecorSprites.IsoRug` (`64×32`, drawn pixel-snapped in isometric, avoiding affine shear; top-down keeps `Decor_Rug` on-floor).
   - Bake soft dark-indigo contact shadows and softer hue-shifted shading into `FurnitureSprites`, `HallSprites`, `BuildingSprites.Sign`, `DecorSprites` (`Lantern`, `Plant`), and `GateSprites` (plus weathered arch bevels).

## Phase C — Shaded Crawlers, Upgraded Bosses/Creatures & Mixel-Free Motion
**Complexity:** **Possibly Complex** *(3-tone ramp shading in `BodyKit`, upgraded `Gatekeeper` & creatures, crisp isometric pixel motion in `WorldScene`).*

7. **C.1 3-tone directional shading in `BodyKit`** `[Possibly Complex: zero-alloc body baking & BodyKitTests contract]`
   - Apply top-left directional 3-tone ramp shading (`SpriteKit.RampOf`) across skin, shirt/coat, trousers, hair, and helm inside `BodyKit.BakeFrame` (keeping `0` bytes allocation and sleeping blanket unchanged), lifting shoulder highlights so dark-clad crawlers read clearly over dark dungeon floors.
   - Update `BodyKitTests` coat check to accept the coat's 3-tone ramp tones.
8. **C.2 Upgraded Gatekeeper & creature shading** `[Basic]`
   - Upgrade `CreatureSprites` Gatekeeper (`32×32`) from a symmetrical grey tin-man to an asymmetric weathered stone colossus with moss-draped pauldrons, multi-tone masonry shading, glowing ember torso fissures, and grounded shadow; polish Rat, Beetle, Spinner, and Matriarch shading.
9. **C.3 Mixel-free crisp pixel motion in Isometric view** `[Possibly Complex: WorldScene pose rendering & tests]`
   - In `WorldScene.AddCrawler`, when rendering in `IsometricProjection`, keep standing sprites at crisp `1:1` scale (`scaleX = 1, scaleY = 1`) and `0°` rotation, replacing sub-pixel tilt/squash with crisp integer `1px` vertical pixel-bob on `Z` during active walk/work/panic states (leaving `TopDown` parity tests intact).
   - Disable `PropHearth` fractional scale pulse in `IsometricArtTable` (keep 6 Hz flame animation) and update `ArtCatalogTests` isometric pin cleanly.

## Phase D — Verification, Visual Inspection & Close-out
**Complexity:** **Possibly Complex** *(art pins, picture pins, container renders, visual inspection, full test & build gates).*

10. **D.1 Unit & visual regression coverage (`DeMessPassTests`)** `[Basic]`
    - Add `DeMessPassTests` verifying distinct node silhouettes, seamless wall edges, crisp mixel-free isometric crawler draws, proportional stall wares, and 0-byte steady draw allocations.
11. **D.2 Re-record pins & inspect container renders** `[Possibly Complex: visual QA across all changed baselines]`
    - Run `SIMPIENS_RECORD_ART=1`, update `PicturePinTests`, run `scripts/test-client-in-container.sh --record`, visually inspect `art-sheet.png` and key updated renders (`render-iso-t300.png`, `render-iso-t400-zoomed-selected.png`, `render-iso-workshop-row.png`, `render-iso-gate-t300.png`, `render-iso-night-t6800.png`) via `read_file`, then verify clean container run passes 100%.
12. **D.3 Full Verification Gate & Plan Close-out** `[Basic]`
    - Verify `dotnet test dotnet/Simpiens.slnx`, `simpiens golden check` (3/3), `MonoGame` build (0 warnings), clean container client suite (100%), reconcile docs (`docs/ROADMAP.md`, `docs/epics/epic-art.md`, `.agents/curentfocus.txt`, `.agents/architecture_history.md`), delete this working plan, and commit cleanly on `feat/art-demess`.
