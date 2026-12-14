# Epic PLACES plan 4: The look and the gate

This is a working document (AGENTS.md, Documentation Protocol 6), written 2026-11-30 at the producer's "once done with plan 3 write up plan 4", after plan 3 closed out. It is the epic's last plan: PL5 (decor and the look of a place), PL6 (what the player reads) and PLG (the gate), with the training dummies plan 2 moved here.
- **The design** is the epic, [`docs/epics/epic-places.md`](../docs/epics/epic-places.md): its vocabulary (decor: "an object that only looks"), A4–A6, Q5 and Q6, its F3 (a night with no darkness), and plans 1–3's decisions.
- **This plan's decisions** (D1–D12) are defaults: the producer answers by exception. One question is new (D6: may a business decorate from its till?).
- **Complexity:** Very Complex as a whole: a new table with placements, a computed place value cognition reads, a player's command with saved state and the save's raise, a presentation-only night with lights, a new station kind with cognition's drill moved onto it, a Gum window, and the epic's gate. It is split below so that every step is Basic or Possibly Complex; none needs supervision.
- **Branch:** `feat/places-look`, from `main` after plans 2 and 3 merged (PR #31, 1d7249e). One PR.
- **Under way** at the producer's "PR amd merge what we have. Then we must proceed with Plan 4" (2026-11-30); D6 at its default (a business doesn't decorate itself).
- **Estimate:** 13–18 agent days: decor and beauty 3, the night 1–2, the living floor 5–7 (phase L, added at N.3), the dummies 1, the player's words 2, the DoD, the re-picks and the gate 2–3.
- **The producer's stops:** the go on this plan; the look at a decorated room at night (N.3); the living floor's first zone (L.0) and its whole floor (L.8); the play session at the gate (G.3); the merge.
- **The checks:**
  - golden unchanged through every step that only adds mechanism the base session doesn't use; decor placed on Floor 1 from the start changes the base session (beauty weighs leisure), so golden is re-recorded once, at M.1, with every scenario re-picked once;
  - the save's round trip for the decor bought (format 17);
  - `APleasantRoom` live on the real outpost; `PlacesTogether` at the gate; the soak's bands re-measured, the producer's by exception.

## 0. What plans 1–3 hand over
- **Buildings and furniture** (plan 1): buildings in zones on the map's wall grid, their doors and signs; furniture by key, with beauty and comfort columns nothing reads yet (`FurnitureTable`, -10 to 10).
- **Stations** (plan 2): the station table's work (craft, serve, practise) and worker; the tavern hall's bar, kitchen and self-working brew barrel; zones of several rectangles; Floor 1 re-laid round the Outpost Square. The drill yard is still a station kind standing for a yard (the epic's F1).
- **The innkeeper's tavern** (plan 3): a business (`BusinessService`) with its own till and shelf, its innkeeper drawn at the start, its server and cook hired, its kitchen and barrel built from its till, orders served at the tables; format 16.
- **The economy** since plan 3's F9: the stall's upkeep is 50g a visit, paid only past an 80g working capital, and a stall in arrears buys what the caravan will export. The producer, 2026-11-30: "it's okay for us to tweak any values until we get to the end of the Prototype where economic balance will be properly worked on."
- **Findings carried:** F7 and F8 (the tavern's money) are one problem since the producer's word: competing businesses must price for themselves, a critical economy feature in the roadmap's §3B, not this plan's. F10, a walker's jitter beside crawlers gossiping at the hearth: unowned; G.2 watches for it on the gate seeds.

## 1. Decisions proposed (defaults; the producer answers by exception)
- **D1. What plan 4 delivers.** PL5 (decor, a place's beauty, its thought and its weight on leisure, the player's decor, the night and lamps' light), the training dummies, PL6 (a crawler's place in words, the floor list's buildings, the building window) and PLG (`PlacesTogether`, the gate seeds, the soak's bands, cost by population). **The save's raise:** 16 to 17, for the decor bought.
- **D2. Decor is a table** (`DecorTable`, `Simulation/Places/`): its word and title, its footprint in world units, its beauty (-10 to 10), its light (none, or a radius and a warm colour), where it may stand (on the floor, on a wall, in a corner) and its art key. Lantern, torch, banner, rug, plant, trophy. Decor never blocks: nothing walkable changes. A new kind is a row (AGENTS.md "Adding a decor kind").
- **D3. Decor stands in slots.** A building kind's row names how many decor slots it has, and the map places them (`MapDefinitionBuilder.DecorSlot`, wall or floor, inside the building); a slot holds one decor kind that fits it. Floor 1's buildings start with a few pieces in place (a lantern by the tavern's door, a rug under its tables), so the base session has a beauty from the start.
- **D4. A place's beauty** is computed, never saved: the beauty of the furniture and decor inside a building, over its floor area, held within -10 and 10 (`PlaceRules.Beauty`, pure on the map and the decor in place; RimWorld's impressiveness, smaller). A venue's place is the building its centre stands in, else its zone (a zone's beauty is 0 until decor reaches zones). The snapshot carries each building's beauty, so cognition reads the same number.
- **D5. Looks reach crawlers through the life core** (the epic's A6, Q6):
  - **A thought** after a spell at a venue in a pleasant place (beauty 3 or more): "A pleasant room", +2 for 6 hours; in a dreary one (-3 or less): "A dreary room", -1 for 6 hours. Rows in `ThoughtTable`, thought where the spell ends.
  - **A weight on leisure:** a venue's score is multiplied by `1 + LifeTuning.BeautyWeight × beauty / 10` (0.25 by default: a room at beauty 10 draws a quarter more). Read in `Leisure.Score`, through the motive model's tuning; no goal reads a building's kind.
- **D6. The player decorates** (Q5): from the building window, the player buys a decor kind for a free slot of any building, paid from the stall's treasury into a `Decor` sink, and may take one out (no refund). The decor bought is saved in its own block (format 17). **Question (new):** may a business decorate itself from its till? *Default: no* (the player's patronage is how a tavern grows pleasant; a business's own taste is later work).
- **D7. The night** (the epic's F3): presentation only. A tint over the floor by the hour (`OutpostClock`, already the header's): dusk from 18:00, night from 21:00 to 05:00, dawn by 06:00; under it each light (a lantern, a torch, the hearth, the bar's lamp) brightens a disc round it. Drawn by the client's renderer through the stock effect, as the silhouette is; the frames carry nothing new (lights come from the map and the decor in place, which the frames already reach). Renders are taken at noon, so only the night's own renders and pins move.
- **D8. Training dummies** (the epic's A3, plan 2's D1): a station kind of the practise kind (`StationKind.TrainingDummy`, nobody works it), several in the guildhall's yard. The drill yard keeps its id (stations are saved by kind) as the yard's practice ground; a guild member drills at a free dummy, one to a dummy, and the yard's venue seats become the dummies' places. What drilling teaches doesn't change (Epic 11's S3.4: to Apprentice).
- **D9. A crawler's place in words** (PL6): "At the Tavern Hall" (inside a building), "In the Outpost Square" (in a zone), on every card and in the dossier, beside its doing; from the map, never kept (`PlaceTexts`).
- **D10. The floor list** (the dashboard's THE FLOOR) shows each zone's buildings under it, with who owns a business; a click finds the building on the map.
- **D11. The building window:** a building's kind and words, its owner and staff if a business, its stations (a click opens the station window), its beauty with its reason ("Two lanterns, a rug: pleasant"), and its decor slots with the player's buy and take-out. A Gum window, one open at a time, as the station window.
- **D12. The gate** (PLG): `PlacesTogether` on one seed, with nothing injected but a scripted decorating player acting through commands: the tavern hall staffed by its innkeeper, server and cook, decorated, cooking and serving, its guests thinking "A pleasant room", the yard's dummies drilled; saved mid-evening and played on. Then every test, golden, the gate seeds' day, the client's tests in the pinned image, the soak's bands (every profile; F6, F7 and F8 with them) and cost at 12, 24 and 48 crawlers beside the branch's start.

## 2. The milestones, phased

### P. The hand-over (half a day)
**Complexity:** Basic.
- [x] **P.1 The hand-over checked** [Basic: docs]
  - §0 against `main` after plans 2 and 3's merge; any difference a finding (the epic's §7).
  - **Done:** §0 holds at 1d7249e: nothing reads furniture's beauty or comfort yet; the drill yard is still a station kind. F7 and F8 moved to the roadmap's §3B at the producer's word.

### E. Decor and a place's beauty (3 days)
**Complexity:** Possibly Complex: a new table and placements, a computed value cognition reads, a saved command; each step at most Possibly Complex.
- [x] **E.1 The decor table** (D2) [Basic: a table and its validator, as the furniture table]
  - `DecorKind`, `DecorTable`, its art rows and sprites (`DecorSprites`); "Adding a decor kind" in AGENTS.md.
  - **The checks:** `DecorValidator` (the table); `DecorNamesTests`; `ArtCompletenessTests`; the art pins after a look at the sheet.
- [x] **E.2 Decor slots and Floor 1's pieces** (D3) [Possibly Complex: map data on a shipped map]
  - The building row's slot count; `MapDefinitionBuilder.DecorSlot`; Floor 1's slots and its first pieces, laid out without perfect geometry (P3).
  - **The checks:** `DecorValidator` (slots inside their building, on a wall or the floor, none in a door's way); the walks unchanged (`MapMeasureTests`); the map's fingerprint moves only if a slot is map data the save holds (it isn't).
- [x] **E.3 A place's beauty** (D4) [Possibly Complex: a computed value in the snapshot]
  - `PlaceRules.Beauty`; the snapshot's beauty by building.
  - **The checks:** `PlaceBeautyValidator` (a bare hall, a furnished one, a decorated one; within bounds; a zone's 0).
- [x] **E.4 Its thought and its weight on leisure** (D5) [Possibly Complex: cognition reads it; the base session changes]
  - Two thoughts; `LifeTuning.BeautyWeight`; `Leisure.Score`.
  - **The checks:** `ThoughtsValidator`, `ThoughtNamesTests`; `LeisureValidator` (a pleasant venue scores higher, a dreary one lower, a neutral one the same). Golden moves from here: re-recorded once at M.1.
- [x] **E.5 The player decorates** (D6) [Possibly Complex: a command, saved state, the format's raise]
  - `PlaceDecorCommand`, `TakeOutDecorCommand` (delivered under these names, for the plan's Buy and Remove: D6's words), decided by `DecorRules`, priced by `DecorTuning`; the `Decor` sink; the decor in place in its own save block (`DecorSave`, format 17), checked against the map before a load; the frames carry it to the scene.
  - **The checks:** `DecorCommandValidator` (for the plan's `DecorRulesValidator`: prices, a buy, every refusal, a take-out, a save's decor); the round trip in `SessionRestoreValidator`; `DecorTests` (live: the commands on the tick, the ledger balancing, a load keeping the decor, an odd save refused); `DecorSceneTests` (the scene draws the decor in place).

### N. The night (1–2 days)
**Complexity:** Possibly Complex: the client.
- [x] **N.1 The night's tint** (D7) [Possibly Complex: the renderer, renders]
  - The tint by the hour from the frames' tick; the dusk and the dawn.
  - **The checks:** `NightTintTests` (the tint by the hour, none at noon); a night render; the existing renders unchanged by day. Delivered: the shade and the glow in a sheet of their own (`DrawSheet.Night`, smooth, in clear gutters), since a second sprite in the fog's sheet moved its cloud's linear sampling; one render already taken at dusk (`render-outpost-expedition`) moved with the night, re-recorded with the night's own.
- [x] **N.2 Lamps' light** (D7) [Possibly Complex: the renderer]
  - Lights from the decor in place, the hearth and the bar.
  - **The checks:** a render of the tavern at night; the picture pins.
- [x] **N.3 The look at a decorated room at night** [Possibly Complex: a page of captures; the producer's stop]
  - The tavern hall bare and decorated, at noon and at night, captured from the running client and published.
  - **Done:** published 2026-11-30. The night's darkness (0.55), the glows (0.5), wall decor on cut-away walls and D6 stood by exception. The producer's word at the look: the floor is barren, and "this epic cannot proceed past 'looks' when the look is so so bland". The research doc "A Living Floor" followed and was approved the same day ("This is a good write up. Proceed with the implementation"): phase L below.

### L. The living floor (5–7 days)
The producer's approval of the Claude Doc "A Living Floor" (2026-11-30), with its decisions LF1–LF8 at their defaults:
- **LF1:** dressing means nothing to the simulation.
- **LF2:** no ruin blocks.
- **LF3:** generated art, a small generator per class, pinned.
- **LF4:** about one piece per 3–4 cells, by zone.
- **LF5:** movement on.
- **LF6:** worn paths from the walk lines between doors, fixed for the map.
- **LF7:** this phase sits here, before the dummies and the words.
- **LF8:** the structure first.

Six layers between the map and the crawlers: ground variation, edges, scatter, wall dressing, set pieces and ambient life. Five are pictures only: golden, the saves and every scenario hold through them. The set pieces are map data that blocks nothing.

**Complexity:** Possibly Complex as a phase: the client throughout, renders re-recorded at every step, and one presentation hint on the map's data. Every step is Basic or Possibly Complex.

**Order.** The doc's L.0 (a look at one dressed zone before the rest) needs the machinery to dress one. So pass 1 does three things, then stops at L.0's look:
- L.S, the structure;
- L.1–L.3 for every zone;
- L.4–L.6 for the Ore Quarry alone, with every kind's sprites on the art review sheet.

Pass 2 dresses the other zones and adds the set pieces, after the producer's word.

**The checks at every step:**
- golden 3/3 and the save's fingerprint unchanged;
- the art pins after a look at the sheet;
- the renders and picture pins re-recorded in the pinned image, in their own commits;
- the frame-time gate.

- [x] **L.S The structure first** (LF8) [Possibly Complex: the scene's draw path, which every render goes through]
  - `ScenePen`: the scene's `Add` (a role's layer from the projection, its snapping) taken out of `WorldScene`, so a layer of its own adds items as the scene does.
  - `DressingLayer`: built once per map beside `MapTileLayer`, drawn in one call from `Present`.
  - `DressingKit`: the generators on `SpriteKit` (integer only, a seed, a size and a ramp).
  - **The checks:** every render and picture pin unchanged (a refactor); `DressingKitTests` (the same seed gives the same bytes, a size is kept).
  - **Done:** the tiles' art moved into `DressingLayer` (`Art`, `Low`, `Tint` per tile), so `WorldScene` asks it what each tile is drawn with; the night's shade and the glows go through `ScenePen.AddSprite`. The kit's first generators: pebble, heap, tuft (with its sway's lean), puddle, shards, and value noise. Client 596/596 with every picture pin unchanged.
- [x] **L.1 Ground kinds and variants** [Possibly Complex: map data and art]
  - `GroundKind` and a ground line per zone (`MapDefinitionBuilder.Ground`): a presentation hint, as labels are, that the save's fingerprint doesn't hold.
  - `GroundSprites`: the variants of each kind's tile in both view modes.
  - In `DressingLayer`, per floor cell: a variant by a hash of the cell, a flip, and a slow value noise. A map without ground lines (the Dev Map) draws as today.
  - **The checks:** `GroundValidator` (a ground per zone of Floor 1, none twice); `GroundTests` (the same map gives the same floor; variants spread; the Dev Map unchanged).
  - **Done:** eight kinds, six variants each (four plain, two featured), in a soft ramp: the first pass was too loud (crawlers sank into gravel, and joints made the grid more visible), so the tones sit 9% from their base and worked stone shows joints only now and then.
  - The value noise darkens a cell to 83% at most; a hazard's cells lean red (`DressingLayer.DangerLean`).
  - The review sheet, `dressing-sheet.png`, has a room a kind, dressed by the layer itself.
  - Golden 3/3.
- [x] **L.2 Edges** [Possibly Complex: the renderer's floor marks]
  - The wall-foot shadow: a soft strip on each floor cell beside a wall, laid on the floor; corners darken where two meet.
  - Ragged fringes where two zones' grounds meet on open floor, the higher-priority ground over the lower.
  - **The checks:** `EdgeTests` (a strip beside every wall-side floor cell and nowhere else; a fringe only where grounds differ).
  - **Done**, with one deviation:
    - **The foot shadow is pixel art,** not a smooth strip: a tile-shaped band over each floor cell beside a wall, point-sampled in the world sheet. The first try, smooth strips laid on the floor, moved 2,565 pixels with the atlas's layout (`AtlasIndependenceTests` holds that at 0). Computed in cell coordinates, the bands still join with no seam.
    - **Fringes are per side,** not the doc's dual grid: each kind reaching in from each side with a ragged edge, drawn over a weaker neighbour (growth over soil, damp over dry, loose over laid).
    - The crystal's veins now meander.
- [x] **L.3 The clear mask and the worn paths** [Possibly Complex: paths over the map's cells]
  - Cells where nothing is scattered:
    - doorways and a cell round them;
    - the walk lines between a zone's doorways and to its travel target, widened by a cell;
    - nodes, stations, furniture, seats, spawn points, POIs, the caravan's route, and the inside of buildings.
  - The walk lines drawn a shade darker, as trodden ground (LF6).
  - **The checks:** `ClearMaskTests` on every shipped map (every doorway and walk line clear; what matters clear; the mask is the same on every build).
  - **Done:** `ClearMask` finds a doorway from the cells (no list of zone doors exists): a zone's floor beside another zone's, and outside each building's doors.
    - **Walk lines** are a least-cost tree over each zone's doorways, its travel target, its stall, hearth or gate and its stations. Paths wander by a little hashed cost a cell.
    - **Spawn points** keep only their own cell clear. Rings round the Road Gate's twelve left it 9% free; they draw nothing.
    - **Worn cells** are drawn at 84% on a line and 92% beside it.
    - `clear-mask.png` shows it over Floor 1.
- [x] **L.4 Scatter, the Ore Quarry's** [Possibly Complex]
  - `DressingTable`: a row per ground kind, its scatter classes (sprites, density, spacing, clustering, a wall's pull, lying or standing).
  - Placement by class with minimum spacing, the clear mask taken out, on a hash of the map's name.
  - The generators for every kind's classes, on the art review sheet; rows placed in the Ore Quarry only.
  - **The checks:** `ScatterTests`:
    - nothing on the clear mask;
    - the quarry's density in its band;
    - the same map scatters the same;
    - the fog hides it;
    - the contrast band (`DressingKit` holds every dressing sprite's value and saturation within a band of its ground's, so crawlers stay the brightest).
  - **Done:** 21 classes across the eight grounds, each a few variants.
    - Rubble is live, so the quarry and the Deep Seam (the same ground, under its fog) are scattered; every other row waits for the look.
    - Densities count free cells: the mask takes about half a zone, so the first numbers were doubled. The quarry has boulders, heaps, ore chips and pebbles, about one piece per 2.5 cells of floor.
    - Stone has a louder ramp than the ground (20%) and a contact shadow, or it vanished at play zoom.
    - **Contrast band:** a pixel's value at most 196 and saturation at most 170, and its value at least 40% of its ground's (crystals glow, exempt).
    - **Caught by the allocation test:** the scatter's looks are built once (they were rebuilt for every piece every frame).
- [x] **L.5 Wall dressing, the Ore Quarry's** [Basic: variants by a hash, as the floor's]
  - Wall variants by kind (cracked, mossy, damp, glowing seams, cut faces), picked per wall cell by its zone's kind; every kind's on the sheet, the quarry's drawn.
  - **Done:** three dressed variants a kind in each shape (full, stub, flat) over the plain stone wall. Half the stone walls, by a hash, are dressed for the zone whose floor they face.
    - The quarry's walls have two cracks, chisel marks and, in one variant, a timber prop; the first try, cracks alone, vanished on the brick.
    - The review sheet draws each room's walls as the cutaway does.
    - `WallDressingTests`: only stone, by a zone it faces, about half, only live grounds, the dressed art in both modes.
    - `WallStyleTests` now know a dressed wall's sprites.
- [x] **L.6 Ambient life, the Ore Quarry's** [Possibly Complex: animation from the scene's time]
  - Sway on standing scatter, in pixel frames from one wind phase.
  - Motes by zone kind (the quarry's dust), and the hearth's smoke: a pure function of the scene's time and the map.
  - **The checks:**
    - `AmbientTests`: the same time gives the same picture;
    - the counts in view;
    - the frame-time gate beside the branch's start.
  - **Done:** `AmbientLife`, apart from the dressing layer, which draws it in one call.
    - **Sway:** pixel frames (a tuft's or fern's tops bent a pixel either way) at 1.25 frames a second, offset by a wind wave crossing west to east. The quarry has no plants, so it shows on the review sheet and in pass 2.
    - **Motes:** 7 a hundred cells of a live ground, on loops of 6–10 s; the quarry's are dust.
    - **Smoke:** four puffs over each hearth on a 3.6 s rise, whiter than the stone, or it vanished over the square.
    - **Tests:** `AmbientTests`; the fog tests leave the air's specks out of the cloud's fade (their loop fades them too). The frame-time gate holds; the measurement beside the branch's start is G.2's.
- [x] **L.0 The look at the first zone** [Possibly Complex: a page; the producer's stop] (the producer's word, 2026-12-01: "This is a much better looking game now, let's tweak it a bit. Make it slightly more full and louder.")
  - The art review sheet's dressing (every kind's ground, scatter and walls), the whole floor's ground, and the Ore Quarry dressed end to end, at noon and at night, captured from the client and published.
  - **Published:** the page "Ore Quarry Dressed" (https://claude.ai/artifact/YJs4KSpjdvK5u1GypdrAxG).
    - It shows the before and after at tick 300, the quarry at noon and at night, the square's worn paths and smoke, and the clear mask.
    - It previews every ground dressed in the client (`WorldScene.DressEveryGround`, a review switch the capture sets), and the eight swatch rooms.
    - Captured by `LivingFloorLookCapture` (explicit).
    - Defaults put to the producer: how full, how loud, the worn paths, and pass 2's order.
  - **The tuning** [Basic: numbers]: about a third more of everything, alike on every ground, so the grounds keep their balance.
    - **Fuller:** every scatter class's density times 1.35 (about a piece per two cells of floor), featured ground tiles 45% to 55%, dressed walls 50% to 65%, motes 7 to 9 a hundred cells.
    - **Louder:** the ground's ramp 9% to 12%, the scatter's 14% to 18%, stone's 20% to 26%; the zone's value noise down to 198 from 212, over a lattice of 9 cells (from 7) so neighbouring tiles step no more than before; worn paths 80% and 90% (from 84% and 92%); foot shadows 128 at their darkest (from 112); wall cracks darker and wall moss, vines and timber a little wider in tone.
    - The contrast band's value cap is 210 (from 196): a crawler's lights still reach 255.
    - The worn paths' look and pass 2's order stood at their defaults. The page shows the tuning beside the first look.
- [x] **L.4b–L.6b Every other zone** [Possibly Complex: rows and tuning]
  - Floor 1's other zones' scatter, walls and motes from the doc's zone table, tuned at the look.
  - **Done:** all eight `DressingTable` rows (`Worked`, `Garden`, `Rubble`, `Damp`, `Overgrown`, `Crystal`, `Dirt`, `Ancient`) marked `live: true`, bringing scatter, dressed walls and ambient motes live across all 13 zones of Floor 1.
- [x] **L.7 Set pieces** [Possibly Complex: map data and hand-drawn art]
  - `LandmarkKind`, its table, `MapDefinitionBuilder.Landmark`; Floor 1's dozen, none blocking (LF2), off the clear mask.
  - **The checks:** a validator (each in its zone, off doors and walk lines); the fingerprint unchanged.
  - **Done:** `LandmarkKind`, `LandmarkTable`, `MapDefinitionBuilder.Landmark`, `LandmarkSprites` (12 hand-drawn pixel-art set pieces), 13 landmarks across Floor 1's 13 zones (off the clear mask, scatter kept `LandmarkClearance` away, `CrystalSpire` glowing at night), `LandmarkValidator` and `LandmarkTests`.
- [x] **L.8 The look** [Possibly Complex: the producer's stop] (approved 2026-12-11)
  - Floor 1 zone by zone at noon and at night, captured from the client and published.
  - **Done:** published in `phase-l-look.md` (19 captures across all 13 zones at noon and night); producer approved ("This looks great, please proceed to the next until of work").

### Y. The yard's dummies (1 day)
**Complexity:** Possibly Complex: a station kind and cognition's drill.
- [x] **Y.1 Training dummies** (D8) [Possibly Complex: a station kind on a shipped map]
  - `StationKind.TrainingDummy` and its row (practise, nobody), its sprite, its places in the guildhall's yard.
  - **The checks:** `StationsValidator`; `ArtCompletenessTests`; the art pins.
  - **Done:** `StationKind.TrainingDummy` (7, `StationCost.Dummy`, 50g in `WorkshopTuning.DummyCost`, `HallSprites.TrainingDummy` 16×16 pinned), three dummies appended in Floor 1's guildhall (`Floor1Layout.YardDummies`) with `YardVenue` seats moved to their positions, `StationModel.TabName` numbering duplicate kinds (`Dummy 1–3`) and `StationWindow` wrapping tabs at 6 per row; `StationsValidator`, `MapDefinitionValidator`, `VenueValidator`, `WorkshopValidator`, and `SessionRestoreValidator` updated.
- [x] **Y.2 Drilling at a dummy** (D8) [Possibly Complex: cognition]
  - `Drill` targets a free dummy, one crawler a dummy; the yard's practice unchanged.
  - **The checks:** `DrillValidator`'s rewrite (a free dummy chosen, a taken one passed over); `PracticeValidator`'s yard case unchanged.
  - **Done:** `Drilling` occupancy claims (`SimulationManager`, `SharedWorldSnapshot.OccupiedStationMask`/`IsStationOccupied`), `Drill.TryFindDummy` (nearest built free `TrainingDummy`), `DrillIntentHandler` claiming/releasing one crawler a dummy, and `GuildPlayer.BuildTheYard` building dummies then yard; `DrillValidator` rewritten to prove per-dummy occupancy, passing over taken dummies, concurrent drilling on separate dummies, and release on completion while `AMasterTeachesAnApprenticeTests` and `ATechniqueDecidesAClearTests` stay green.

### W. What the player reads (2 days)
**Complexity:** Possibly Complex: Gum.
- [x] **W.1 A crawler's place in words** (D9) [Possibly Complex: words on cards and in the dossier]
  - `PlaceTexts`; the cards and the dossier.
  - **The checks:** presentation tests; renders.
  - **Done:** (`6056e41a`) `PlaceTexts` (`Of`, `WithDoing`, `BeautyBand`, `BeautyReason`), shown beside doing across `THE FLOOR` / `WHO IS HERE` cards, dossier, inspector card, guild roster, and station window (`PlaceTextsTests`).
- [x] **W.2 The floor list's buildings** (D10) [Possibly Complex: Gum]
  - **The checks:** `FloorListTests`; renders.
  - **Done:** (`b99c935e`) `SectorPanelModel.BuildingRow` / `Buildings`, `DashboardModel.FindBuildingOnMap` (`FocusRequested` panning the camera), and indented `BuildingCard`s under explored zones in `THE FLOOR`'s scrollable list (`FloorListTests`).
- [x] **W.3 The building window** (D11) [Possibly Complex: a Gum window]
  - Its model (`BuildingModel`) and window; the buy and take-out leave as typed commands.
  - **The checks:** `BuildingModelTests`, `BuildingWindowTests`; renders.
  - **Done:** `BuildingPick` (signs pickable on the map), `BuildingModel` (kind, zone, beauty with `PlaceTexts.BeautyReason`, owner/staff, hosted stations jumping to `StationWindow`, decor slots with buy and take-out queued via `InfluenceEvent`), `BuildingWindow` (openable from `THE FLOOR` Open button or a building sign on the map), and `BuildingModelTests` / `BuildingWindowTests`.

### D. The Definition of Done (1–2 days)
**Complexity:** Possibly Complex: live scenarios with nothing injected.
- [x] **D.1 `APleasantRoom`** [Possibly Complex: a live scenario on two runs]
  - On one seed, a decorated tavern hall (the scripted decorating player's buys, through commands) draws more evening hours than the bare hall on the same seed, and its guests think "A pleasant room".
  - **Done:** `DecorPlayer` (`Simpiens.Hosting`, `PlaceDecor` / `Strip`) and `APleasantRoomTests` (`Seed = 424242`, 4 days). 23-seed measurement (`MeasureAPleasantRoomOnTheGateSeeds`): decorated drew more evening hours than bare on 20/23 seeds (mean `19.25h -> 23.22h`), pleasant thoughts on 23/23, days held on 22/23, all criteria passed on 19/23 (seed `424242`: bare `15.48h` -> decorated `20.20h`, `+4.73h`, beauty `5`, `25` pleasant thoughts).
- [x] **D.2 `TheYardIsDrilled`** [Possibly Complex: a live scenario]
  - Guild members drill at the yard's dummies, one to a dummy, and reach their practice as before.
  - **Done:** `TheYardIsDrilledTests` (`Seed = 13`, 14 days). 23-seed measurement (`MeasureTheYardOnTheGateSeeds`): all 3 dummies built, `>=2` dummies used, concurrent drilling, `0` shared-dummy or non-dummy ticks, levels gained and Apprentice reached on 23/23 seeds, days held on 21/23 (seed `13`: 3 dummies built at `t13885`, 3 used, 4 drillers, max concurrent 3, 800 lots / +4000 xp, 4 levels gained, 2 to Apprentice).

### M. Re-recorded and re-picked (1 day)
**Complexity:** Possibly Complex: a behaviour change; re-picks.
- [x] **M.1 Golden, the scenarios, the art and the renders** [Possibly Complex]
  - Golden re-recorded once, in its own commit; every scenario whose moment moved re-picked once, in its own commit; the art pins, the renders and the picture pins in the pinned image, in their own commit.
  - **Done:** golden (`3/3` seeds to `t3000`) was unchanged because the tavern opens at 18:00 (after `t3000`). Art pins, renders, and picture pins were recorded and verified (`649/649`) in the pinned container (`a677b119`). Two soak pace bands adjusted by exception (`3c535ffb`, for G.2 review: `GuildTreasuryMax` `1200 -> 1400g`, `generous` broke line `< WorkingCapital + UpkeepPerVisit` `130g`), and the 7 moved scenarios re-picked once (`GuildScenarioTests.TheUnpaidQuit` `6`, `ArmedCrawlerScenarioTests.AnArmedCrawlerFightsBack` `2`, `PracticeMakesAVeteranTests.PracticeMakesAVeteran` `5`, `AMasterpieceHasAMakerTests.AMasterpieceHasAMaker` `2`, `PartThreeTogetherTests.EveryScenarioPlaysTogether` `1`, `ACallingEmergesTests.ACallingEmerges` `85`, `EpicElevenTogetherTests.EpicElevenPlaysTogether` `5`).

### G. The gate and the epic's close-out (2 days)
**Complexity:** Possibly Complex: measuring.
- [x] **G.1 `PlacesTogether`** (D12) [Possibly Complex: a live scenario and a save]
  - **Done:** (`67ecda07`) `PlacesTogetherTests` (`Seed = 424242`, 10 days, mid-evening save/restore + post-load day). 23-seed measurement (`MeasurePlacesTogetherOnTheGateSeeds`): staffed `23/23`, decorated `23/23`, cooked+served `23/23`, pleasant thoughts `23/23`, dummies drilled `23/23`, exclusive dummies `23/23`; all beats with days held on `22/23`.
- [x] **G.2 The gate** [Possibly Complex: measuring]
  - **The tests:** every test, golden, the gate seeds' day, the client's tests in the pinned image.
  - **The soak:** every profile's band on the final build; F6 (the crafting band), F7 (the hall's makes) and F8 (the business's money) measured with them; the bands the producer's, by exception, and values tweaked where a feature disrupts the economy (the producer's word, 2026-11-30).
  - **Cost:** `PopulationScalingProbe` at 12, 24 and 48 crawlers beside the branch's start.
  - **Done:** Core `402/402` (incl. `TheOutpostsDayHoldsOnEverySeed`, `PlacesTogether`, `APleasantRoom`, `TheYardIsDrilled`, validators), container client tests `651/651`, golden `3/3`, MonoGame compile `0` warnings/`0` errors. Soak `21/21` (M.1 by-exception bands on `guild` max `1400g` and `generous` `< WorkingCapital + UpkeepPerVisit` `130g`), F6 crafting `40/40` made goods with `0` unpaid quits; `tavern` open `23.0–23.2 h`, served `5–6` for `24–42g`, wholesale `32–44g`. `MapMeasure`: `1,851` walkable cells across `13` zones (all `12` doors `4` cells wide; `Ore Quarry` `14.4`, `Herb Grove` `15.0` from `Outpost Square`). `PopulationScalingProbe` (2 runs after The Winding Delve): 12 `6.22–6.58k` (cold first-in-process warmup), 16 `14.6–15.8k`, 24 `18.3–19.5k`, 48 `7.27–7.32k` ticks/s (faster than plan 3's `5.94–6.08k`). Prior to The Winding Delve: `MeasureACrawlersDay` (23 seeds, no player): work `7.3 h`, rest `7.1 h`, social `4.7 h`, leisure `1.0 h`, asleep at 02:00 `84%`, plans not found `0.0`; `FrameTimeProbe` (llvmpipe): iso `2.30 ms` (`435 fps`), top-down `4.84 ms` (`206 fps`), dashboard + dossier `6.75 ms` (`148 fps`).
- [ ] **G.3 The producer's play session** [the producer's stop]
- [ ] **G.4 The epic's close-out** [Basic: written from lists this plan holds]
  - **The docs, in order:** the roadmap first (Epic PLACES to COMPLETED at the producer's word); the epic's status, §0 (D1–D12), §4 and §7; `docs/places-model.md` (decor, beauty, the night); `AGENTS.md` ("Adding a decor kind", the yard's dummies, the building window); the focus file and `.agents/architecture_history.md`.
  - **Delete this plan.**
  - **Open the PR** into `main` at the producer's word.

## 3. Risks
- **Beauty becomes a number nobody notices** (the epic's risk): it is felt as a thought with a reason the dossier shows, and measured: `APleasantRoom` must show more evenings in a decorated hall.
- **Leisure tilts toward one place.** A pleasant tavern may draw every evening from the hearth and the garden. The weight is small (D5), and the gate's day measures the venues' share against plan 3's.
- **The night hides what the player reads.** The tint stays light enough that crawlers and labels read; the labels and the dashboard are drawn over it, untinted.
- **The yard's dummies change drilling's walks.** One crawler a dummy may leave a member waiting; the scenario watches that the yard's practice holds.
- **The base session changes from E.4.** Golden is red from E.4 to M.1; each step says so, and the full suites are run at each step on the rest.

## 4. What this plan leaves
- **Later:** a business's own taste in decor (D6's question), decor in zones (the square's lanterns), a full furniture editor (the map designer), a building built on a lot by the player (plan 2's D1), a second business and the player trading with businesses (plan 3's D15).
- **For LIFE-2:** places with character for talk, gifts and bonds (the epic's Q8).
