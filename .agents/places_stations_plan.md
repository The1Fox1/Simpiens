# Epic PLACES plan 2: Stations and the tavern hall (PL3–PL4)

This is a working document (AGENTS.md, Documentation Protocol 6), the second of Epic PLACES' three plans, written 2026-11-27 at the producer's "PR, merge then draft plan 2", after plan 1 merged as PR #30. The producer then went away: "Once Plan 2 is drafted you will proceed with development and attempt to finish it."
- **The design** is the epic, [`docs/epics/epic-places.md`](../docs/epics/epic-places.md): its positions P1–P3 (P3: no perfect geometry in maps), its rules A1–A7, plan 1's decisions D1–D16 and the findings F1 and F5. The rules and numbers so far are in [`docs/places-model.md`](../docs/places-model.md).
- **This plan's decisions** (D1–D14) are defaults: the producer answers by exception. Each moves to the epic's §0 when its step lands.
- **The producer is away.** Its stops become pages to look at on their return; nothing waits for them but the merge. The map drawing (M.1) is published before the map is built, and building on it is data, so their look can still move it.
- **Complexity:** Very Complex as a whole: the station table refactored under every reader, a station that works by itself, the economy's tavern changed, a whole-floor map pass with every scenario's seed, and art. It is split below so that every step is Basic or Possibly Complex; none needs supervision.
- **Scope:**
  - **PL3, stations clarified:** the station table's work and worker; the bar (today's tavern station); the kitchen and its cook; the brew barrel, which works by itself; keep-stocked orders; the caravan's ale and stew as the fallback; building kinds that host stations, and the tavern hall's row.
  - **PL4, the tavern moves:** zones of several rectangles (F5); the outpost square, B drawn under P3, with the tavern hall, the bunkhouse and an empty lot standing in it; the guildhall deepened, with the barracks a building (S2); every scenario's seed re-picked.
  - **The look:** the bar, the kitchen and the barrel drawn in both view modes; the station window's words from the rows; the renders of the new floor.
- **Branch:** `feat/places-stations`, from `main` after PR #30. One PR into `main` at the end, a commit per step.
- **Estimate:** 8–12 agent days: the hand-over half a day, stations 3–4, the map pass 3–4, the DoD, the look and the gate 2–3.
- **The producer's stops:** the map drawing (M.1) and the look at the tavern hall (after V.2), both pages for their return; the merge.
- **The checks:**
  - golden unchanged through every step that only refactors or adds data the floor doesn't use (T.1, T.2, T.3, T.6, M.2); a step that changes behaviour or the map re-records it in its own commit, with the gate seeds' day held and scenario seeds re-picked once, after the map pass;
  - the art pins and renders re-recorded after a look, in their own commits, the renders in the pinned image;
  - `ATavernMakesItsSupper` and `AnEveningAtTheTavern` by the hall's door, live on the real outpost; the gate seeds' day on the new floor; the soak's tavern profile re-measured.

## 0. What `main` hands over (checked at P.1)
- **Stations:** `StationTable` (`Simulation/Items/`), a row per `StationKind`: Forge (1), Still (2), DrillYard (3), Tavern (4), with `TakesArtisan`, `HasRecipes`, a cost line and an art key. `WorkshopService` keeps a `StationState` per map station in map order (built, order, progress, held output, crew), saved in the workshops' block. Work happens only when an artisan works the station (`WorkStationIntentHandler` → `WorkshopService.Work` → `Crafting.Work`). Recipes (`RecipeBook`) are one per item, with an output count.
- **The tavern:** a station (`tavern.counter`, kind Tavern) the player builds for `WorkshopTuning.TavernCost` and staffs with a keeper on shifts; its venue opens while it stands and is kept (`VenueRules`). Ale and stew are bought from the stall's stock as a spell begins; the caravan supplies them wholesale while a tavern stands (`CaravanTerms.ForStation`).
- **The map:** Floor 1, 15 zones, each a single rectangle (`SectorDefinition.Bounds`; F5); the bunkhouse a building on its room's walls; the tavern's room off the hub, with two tables and eight stools; the guildhall six units deep, its barracks eight guild bunks as furniture and its door three cells wide.
- **Plan 1's numbers:** 1,772 walkable cells; walks from the hub in `docs/places-model.md` §3; core 423, client 569, soak 21/21.
- **The save:** format 15. Plan 2 changes no saved layout (D1).

## 1. Decisions proposed (defaults; the producer answers by exception)
- **D1. What plan 2 delivers, and what waits.** Plan 2 delivers stations clarified, the tavern hall with its bar, kitchen and barrel, the cook, and the map pass. Three things wait:
  - **The build command for a lot,** with a building's saved state and the save's raise. Building on a lot places the kind's furniture, and a table blocks. Blocking cells appearing at runtime would change the nav grid that cognition's pathfinding reads off the main thread, which is threading work (Very Complex). No building kind needs it yet. It waits for the first kind built on a lot (LIFE-2's homes or a smithy), and the epic's gate (PLG) reads "the tavern hall staffed" instead of "built on a lot". The square's empty lot stays foundations until then.
  - **Training dummies** for the drill yard: plan 3, with decor. The drill yard keeps its row, as a station of the practise kind.
  - **Cooking and brewing as skills:** LIFE-3, with artisans' careers. A new skill changes every seed's draw, and the cook works at the numbers before skills, as a hand at level 0 does.
  - **So the save format stays 15.**
- **D2. The station table says what work a kind does and who does it** (the epic's A3, F1). `TakesArtisan` and `HasRecipes` become two columns:
  - `Work`: Craft (makes to order from recipes), Serve (keeps a venue open), Practise (guild members drill there);
  - `Worker`: Artisan (hired, on shifts) or None (nobody: the drill yard, or a craft station that works by itself, D5).

  Every reader in `docs/places-model.md` §2 moves to the columns, and golden doesn't move.
- **D3. The bar is the tavern station renamed.** `StationKind` 4 keeps its id (stations are saved by kind), with the row "bar", "Bar" ("Where the keeper serves ale and stew on the hours you set"), Serve, Artisan, the art key `bar`. The site key becomes `tavern.bar`, and the cost line is the bar's at the tavern's price.
- **D4. The kitchen** (`StationKind.Kitchen`, 5): Craft, Artisan (the cook), with a recipe for Stew: 2 from a ration and a herb, an hour's work, challenge 3. Its cost is a line in `WorkshopTuning`. It is a forge with another recipe: crafting, wages, shifts and grade follow.
- **D5. The brew barrel** (`StationKind.BrewBarrel`, 6): Craft, no worker. A batch takes its inputs from the stall's stock as it starts, ferments for eight game hours with nobody, and puts 4 ale into the stall's stock: Ale from 2 herbs, challenge 2. `WorkshopService.TickUnworked` works every built Craft station whose row has no worker, on the main thread, in map order, once a tick. It goes through `Crafting.Work` at Standard grade and the pace before skills. The numbers are placeholders, measured by the soak.
- **D6. Keep stocked.** An order of `WorkshopRules.KeepStocked` makes (`ushort.MaxValue`) never runs out. No make starts while the stall holds the good's keep level (`WorkshopRules.KeepLevel`): the caravan's limit for it when the caravan brings it (ale 12, stew 8), else `WorkshopTuning.KeepStockedLevel` (8). A make under way finishes. The station window offers it beside a count, and the tavern player orders both the kitchen and the barrel to keep stocked.
  - *Amended at T.4:* drafted as "a finished make waits for room", but the stall's stock has no cap (`Crafting.HasRoom` only checks that the stall trades the good), so a keep-stocked kitchen would have turned every ration into stew. The keep level is the cap.
- **D7. The caravan's ale and stew are the fallback** (the epic's Q4). `CaravanTerms` gains the station whose work replaces the wholesale: ale while no barrel stands, stew while no kitchen has a cook hired (amended at T.6 from "kept": a visit is a moment, and the cook may be off shift). The tavern's menu still needs the bar standing (`ForStation`).
- **D8. Building kinds host stations.** `BuildingTable`'s rows gain `Hosts` (the station kinds a building of that kind may hold). The builder refuses a station inside a building that doesn't host its kind. A station outside every building stands open-air in its zone (the forge, the still, the drill yard).
- **D9. The tavern hall** (`BuildingKind.TavernHall`, 3): a large lot, timber walls and plank floor, hosting the bar, the kitchen and the barrel. On Floor 1 it stands from the start, as the bunkhouse does (D1), with its tables and stools. The player builds and staffs its stations. Its venue opens while its bar is built and kept, as the tavern's did.
- **D10. A zone of several rectangles** (F5). `SectorDefinition` gains its parts, rectangles that meet on wall centre lines; `Bounds` stays their bounding box. Every reader of a zone's place moves to the parts:
  - `Contains` and the builder's checks (a building or venue in one zone, a footprint inside one part);
  - the fog, hazard effects and the scene's zone label;
  - facility zones, targeting's point in a zone, the validators, the map measure and the save's fingerprint.

  A one-rectangle zone is as before, so golden doesn't move.
- **D11. The map pass: B under P3** (S1). The hub, the tavern's room and the bunkhouse's room become one zone, the Outpost Square (zone id 1 kept; the Bunkhouse's 2 and the Tavern's 15 are retired). It is about 24 units wide at its widest: the west block (the Ore Quarry, Deep Seam, Sump, Drowned Gallery and Old Stair, with what is in them) moves west by 8, and the space it leaves is shared out unevenly, row by row, between the square and its neighbours. In the square:
  - the tavern hall in the north-west, with its bar, kitchen and barrel sites and its tables and stools;
  - the bunkhouse building with its twelve bunks;
  - an empty lot;
  - the hearth and the stall in the open, and the lane from the Road Gate.

  The Garden stays north of the square, offset, reached from the square itself. Under P3, no two buildings share a size, a setback or a line, doors sit off-centre, and the square's edge jogs. M.1 draws it first, with the walks it changes.
  - *Amended at M.1:* the west block doesn't move. The square takes its room from its neighbours (four units of the quarry, two each of the Deep Seam, the Sump and the Overgrowth), as the epic's P3 verdict said it would; moving the block lengthened every west walk by about 10.
- **D12. The guildhall deepened, the barracks a building** (S2). The guildhall alone deepens to 12 units (the floor grows south by 6), with its door widened to the map's six. The barracks is a building in its east part, with the eight guild bunks; the drill yard stands open-air inside the door.
- **D13. The tavern player** builds the bar first, as it built the tavern, and hires its keeper. Then it builds the kitchen and the barrel, hires a cook and orders both to keep stocked, each when the treasury holds its price and its reserve.
- **D15. A crawler knows the outpost's beds on arrival** (found at M.3). A crawler plans its sleep only to a bunk it remembers. In the old layout the gate-to-hub lane ran through the bunkhouse, so everyone saw its bunks; in its own building beside the yard, nobody passed them, and on 11 of the 23 gate seeds nobody slept in a bunk. Every crawler now arrives remembering the residents' beds (`SessionHost.KnowTheBeds`, as a scout's survey is received), and sleeping there keeps the memory fresh. A member knows its kept bunk from its contract, as before.
- **D16. A path cut short doesn't end where its walker wouldn't go** (found at M.3). A long path search that gives up returns the reachable point nearest its goal; on seed 7 a bold crawler's way round from the quarry ended in the Drowned Gallery, an expedition's. `ResourceTargeting.BuildTravelIntentAsync` refuses a cut-short path whose end the crawler wouldn't enter alone (`Vitality.WouldEnterAt`), as it refuses one through a lair's reach.
- **D14. The look.** Props for the bar, the kitchen and the barrel, built and as plots, in both view modes; the station window's title and description from the rows; the floor's renders re-recorded after the map pass.

## 2. The milestones, phased

### P. The hand-over (half a day)
**Complexity:** Basic.
- [x] **P.1 The hand-over checked** [Basic: docs]
  - Check §0 against `main` after PR #30; record any difference as a finding (the epic's §7, F6 onward).
  - **Done:** §0 held, checked against the code while drafting (the readers of the station columns: the work-station handler, the workshops, hiring, venues, the station window, plus `Drill` by kind); no finding.

### T. Stations clarified: PL3 (3–4 days)
**Complexity:** Possibly Complex: a refactor under every reader of a station kind, a station that works by itself, and the economy's tavern; each step below is at most Possibly Complex.
- [x] **T.1 The station table's work and worker** (D2) [Possibly Complex: a refactor across core and hosting; golden unchanged]
  - `StationWork` and `StationWorker` on each row; `TakesArtisan` and `HasRecipes` give way to them in every reader listed in `docs/places-model.md` §2 (`WorkshopRules`, `WorkshopService`, `WorkStationIntentHandler`, `VenueRules`, `Drill`, the station window).
  - **The checks:** `StationsValidator` (every row's work and worker; recipes exactly where the work is Craft); golden; the full core suite.
  - **Done:** `StationWork` (Craft, Serve, Practise) and `StationWorker` (Artisan, None) replace `TakesArtisan` and `HasRecipes`; `WorkStationIntentHandler`, `WorkshopService` (on shift without an order), `WorkshopRules` (hiring), `VenueRules` (kept), `Drill` (by the work, not the kind) and the station window read them. `StationsValidator` checks that a kind crafts exactly when the book has its recipes, what serves has a worker, and where members practise nobody is hired. Golden 3/3; core 423/423.
- [x] **T.2 The bar** (D3) [Basic: a rename with its art key; golden unchanged]
  - `StationKind.Tavern` becomes `Bar`, id 4 kept; its row's words and art key; the site key `tavern.bar`; the cost line; the art rows under `prop/bar`; every reader by name.
  - **The checks:** the full core and client suites; golden (the site key is in the map's fingerprint, not the world's hash).
  - **Done:** `StationKind.Bar` (4), its row "bar", "Bar", art key `bar`; `StationCost.Bar` and `WorkshopTuning.BarCost` (200g, the tavern's); the site key `tavern.bar` (`Floor1Layout.Bar`); `prop/bar` in both art tables (the sprites keep their names until V.1 redraws them). Golden 3/3; core 423/423; client 569/569.
- [x] **T.3 Building kinds host stations** (D8, D9) [Possibly Complex: data and the builder's refusals; golden unchanged]
  - `BuildingKindDefinition.Hosts`; the tavern hall's row; the builder refuses a station in a building that doesn't host it; `MapDefinition.BuildingOf(station)`.
  - **The checks:** `BuildingValidator` (hosts; the refusal; a station's building); `BuildingNamesTests`.
  - **Done:** `BuildingKindDefinition.Hosts` and `CanHost`; `BuildingKind.TavernHall` (3), a large lot, timber and planks, hosting the bar (the kitchen and the barrel join it with their rows); the builder refuses a station inside a building that doesn't host its kind. No `BuildingOf`: a station's building is `BuildingAt(station.Position)`. The validators and names tests 116/116; golden 3/3.
- [x] **T.4 The brew barrel, a station that works by itself** (D5, D6) [Possibly Complex: a main-thread tick in the workshops; golden unchanged until a map has one]
  - *Re-split at T.4:* the barrel's row and recipe land with the tick, which needs a kind to prove it on; the kitchen is T.5.
  - The barrel's row, its ale's recipe and its cost; `WorkshopService.TickUnworked`, called each tick on the main thread, in map order, after the crews' shifts; `Crafting.Work` at Standard grade and the base pace; keep-stocked orders and their keep level. Proved on a test map before Floor 1 has a barrel.
  - **The checks:** `UnworkedStationValidator`: nobody hired; a batch takes its inputs, ferments its hours with nobody and stocks its output; nothing works an unbuilt or unordered station; a keep-stocked order never runs out, starts nothing at the keep level and starts again once it sells.
  - **Done:** `StationKind.BrewBarrel` (6; 5 left for the kitchen), Craft with nobody, `StationCost.Barrel` (100g); ale, four from two herbs over eight game hours; the tavern hall hosts it. `WorkshopService.TickUnworked` after the crews' shifts; `WorkshopRules.KeepStocked` and `KeepLevel` (the caravan's limit, else `WorkshopTuning.KeepStockedLevel`, 8), checked before a make starts, for artisans' stations too. `EntityVisuals` sized its station art by the count of kinds, not the largest id, and overflowed at the gap: fixed. `prop/brew-barrel` borrows the still's sprite until V.1. Golden 3/3; core 424/424 (`UnworkedStationValidator`'s 3 tests); client 569/569.
- [x] **T.5 The kitchen and the station window's keep-stocked order** (D4, D6) [Possibly Complex: a kind, a recipe, a cost; the window; the map gets the sites at M.3]
  - The kitchen's row, its stew recipe and its cost; the tavern hall hosts it; the station window's keep-stocked choice beside a count.
  - **The checks:** `StationsValidator`; `SkillsValidator` (a recipe's challenge); the station window's presentation tests.
  - **Done:** `StationKind.Kitchen` (5), Craft with a cook, `StationCost.Kitchen` (150g); stew, two from a ration and a herb, an hour's work; the tavern hall hosts it. With no skill for it, the cook works at the numbers before skills, and practice skips it (`Practise` ignores a work with no skill). The window's count steps past 20 to "keep" (`StationModel.KeepStockedStep`), and the order reads "Keeping stew stocked". It notes when the shelf is full, and an unworked station's note says what it waits for, not "hire an artisan". `prop/kitchen` borrows the forge's sprite until V.1. Golden 3/3; core 424/424; client 570/570 (`TheCountStepsPastItsMostToKeepItStocked`).
- [x] **T.6 The caravan's fallback** (D7) [Possibly Complex: the economy; golden unchanged while no kitchen or barrel stands]
  - `CaravanTerms`' replacing station and how (stands, kept); `SupplyService` skips a good while its replacement works.
  - **The checks:** `SupplyServiceValidator` (ale supplied with no barrel, not with one; stew with no kitchen kept, not with one); the ledger's conservation.
  - **Done:** `CaravanTerms.ReplacedBy` (ale by the barrel, stew by the kitchen) and `ISupplyHost.StationWorks`: built, and if an artisan works its kind, one hired. "Kept" was the draft's word, but a caravan's visit is a moment and the cook may be off shift, so a hired cook is what counts. `TavernMenuValidator`: with the barrel standing no ale comes; with the kitchen built but no cook stew still comes; with a cook hired none; the ledger balances, the cook's wage in its purse. Golden 3/3; core 424/424.

### M. The map pass: PL4 (3–4 days)
**Complexity:** Possibly Complex: a whole-floor map change and its re-picks; each step below is at most Possibly Complex.
- [x] **M.1 The outpost square, drawn under P3** (D11, D12) [Possibly Complex: a design; the producer's stop, published for their return]
  - A drawing of the new Floor 1 to its units, compared with today's: the square and its buildings, each footprint, door and sign; the moved west block; the Garden; the guildhall and its barracks. It comes with the walks from the square to every zone, against `docs/places-model.md` §3.
  - Checked against P3's rules in `docs/places-model.md` §7 before it's published. Published as a page; the build (M.3) follows at once, and the producer's look on return may move it.
  - **Done:** drawn from the layout's own data once every map check passed on it: https://claude.ai/artifact/1bbs7GjJmssHWidMs64gnL (the whole floor, the square close, P3's checks, the walks before and after).
    - **The first try moved the west block 8 units west,** as D11 drafted. The walks there grew by about 10 (the quarry 16.8 to 27.2, the Old Stair 30.7 to 41.1): the uniform push P3 should avoid.
    - **Redrawn,** the square takes its room from its neighbours instead: four units of the Ore Quarry, two each of the Deep Seam, the Sump and the Overgrowth. No room moved. The walks are within about 3 units of plan 1's, and the quarry's is the same, 16.8.
    - **The square** is a middle part 20 × 12 (the old hub, wider), a north part 20 × 12 (the tavern's quarter) and a south part 18 × 6 (the yard inside the gate).
    - **The buildings:** the tavern hall (13 × 10) in its north-west, with the bar, kitchen and barrel; the bunkhouse (11 × 6) where the old one stood, its door facing north; the empty lot (6 × 6) against it in the square's west corner. The stall and the hearth are in the open between them.
    - **Elsewhere:** the Garden is 14 × 11, off-centre, reached from the square. The guildhall is 12 deep, with the barracks (10 × 7) in its south-east corner and its door the workshop row's whole east end. All twelve doors between zones are 4 cells wide (the guildhall's was 3).
- [x] **M.2 A zone of several rectangles** (D10, F5) [Possibly Complex: about a dozen readers in core, presentation and tests; golden unchanged]
  - `SectorDefinition.Parts`; `Contains`; the builder (a sector's parts meet on wall lines and don't overlap another's; a building or furniture inside one part); the fog and hazard effects by part; the label and facility zones; targeting's point; the validators, `MapMeasure` and `SaveFingerprint`.
  - **The checks:** `MapDefinitionValidator` (a two-part zone: containment, the refusals); `SectorChartingValidator`; the fog's presentation tests with a two-part zone; golden.
  - **Done:** `SectorDefinition`'s parts (`PartCount`, `Part`, `InParts`; `Bounds` their box; `TargetPoint` the main part's centre); `MapDefinitionBuilder.Sector(..., RectF[] parts, ...)`. The builder refuses parts that overlap or touch none of the others, and a zone of several that starts uncharted or is a hazard. So the fog and the hazards' effects, drawn a rectangle a zone, never meet one, and they needed no change. A building lies inside one part; venues and furniture find their zone by its parts. Targeting's exploration point is the main part's; the fingerprint mixes the parts; `VenueValidator` and `MapMeasure` read them. `MapDefinitionValidator` Test 10. Golden 3/3; core 424/424; client 570/570.
- [x] **M.3 Floor 1 re-laid** (D9, D11, D12) [Possibly Complex: map data and its validators; golden re-recorded in M.4]
  - `Floor1Layout` as M.1 drew it: the square and its walls, the tavern hall (its bar, kitchen and barrel sites, its tables and stools), the bunkhouse building and its bunks, the empty lot, the hearth, the stall and the venues, the caravan's route, the moved west block with its nodes, lairs, doors, labels and survey points, the Garden, the deeper guildhall with the barracks building and the drill yard.
  - **The checks:** every map validator (`MapDefinitionValidator`, `BuildingValidator`, `FurnitureValidator`, `VenueValidator`, `WorldMapValidator`, `SectorChartingValidator`); `MapMeasureTests` (every zone walked to from the square); the tests that name the retired zones moved to the square or the buildings.
  - **Done:** as M.1 drew it.
    - **Names:** `Floor1Layout.SquareSectorId` (the hub's id 1; 2 and 15 retired); the buildings `TavernHall`, `BunkhouseBuilding`, `SquareLot`, `Barracks`; the hall's stations `Bar`, `Kitchen`, `BrewBarrel`.
    - **Small rules the layout called for:**
      - A building's sign goes past the door's other post when the usual spot lies in another building (`MapDefinitionBuilder.SignBeside`): the bunkhouse stands against the lot.
      - The Deep Seam's and the Overgrowth's travel targets are anchored where they were, since both rooms narrowed and their centres moved toward their lairs.
      - `MapMeasure` sums doors over parts.
    - **Checks moved to the new floor:** the map validators, door widths and overlaps by zone parts, building doors told from zone doors, the hall's stations; the charting fixture and the ranged-combat, leisure and exploration checks now read the layout.
    - **Two cognition fixes the gate seeds' day called for land next** (D15, D16). Golden and the seeded scenarios are re-recorded and re-picked in M.4.
- [x] **M.4 Golden and the scenarios on the new floor** [Possibly Complex: a behaviour change; re-picks]
  - Golden re-recorded in its own commit; the gate seeds' day; every scenario whose moment moved re-picked once, each summary naming its seed and the reason, in their own commit.
  - **The checks:** the full core suite; `docs/places-model.md` §3's table re-measured.
  - **Done:** golden re-recorded in its own commit, after the layout, D15 and D16. The tavern player's kitchen (D.1) landed first, so the scenarios were re-picked once, over seeds 1 to 64, eight at a time:
    - the boots proof 1 (the default seed until then); the death scenario and the friend's-death mood test, sharing, 1 (9);
    - the masterpiece 11 (5); the remembering outpost 2 (1); the beetle 2 (1); the carry 2 (1);
    - LifeOneTogether 2 (1); Part Three together 14 (8), its bleeding save 2 (1); Epic Eleven together 50 (59);
    - the workshop loop 62 (18; the first of 64 to play the whole loop and its save); the gate 1 (2); the geared and bare 1 (20261009).
    - **Not a seed:** `TheRightGearForTheRightHazard` failed on all 64, because a party's haul counts a glowstone picked up in the Sump on the way. It now judges trips in respirators against the seam's yield.
    - **Result:** core 385/386; the one left is the crafting soak's unpaid-quit band, C.1's measurement.

### D. The Definition of Done (1–2 days)
**Complexity:** Possibly Complex: live scenarios with nothing injected.
- [x] **D.1 The tavern player builds the hall's stations** (D13) [Possibly Complex: a scripted player through commands]
  - `TavernPlayer` builds the bar and hires its keeper, then the kitchen and the barrel, hires a cook and orders both to keep stocked.
  - **Done:** as planned, one command a tick. The cook works `TavernPlayer.CookShifts`, 14:00 to 22:00, so stew is on the shelf when the bar opens; hiring is the keeper's rule (the resident who likes the patron best among those who'd take the work). `ownKitchen: false` keeps a bar alone. On seed 5: the bar on day 1, the keeper, kitchen and cook on day 2, the barrel early on day 3.
- [x] **D.2 `ATavernMakesItsSupper`** [Possibly Complex: a live scenario]
  - On the real outpost with the tavern player, nothing injected: the cook cooks stew from the stall's rations and herbs, the barrel brews ale, both are served at the hall's tables in the evening, the caravan's wholesale stops for what is made in-house, and the ledger balances.
  - **Done:** on seed 5 over four game days: the hall's stations built and staffed; the kitchen made 3 batches (6 stew) and the barrel 4 (16 ale); suppers and ales served in the evening; the tavern's wholesale stopped once both worked (56g then and at the end); the days hold, the ledger balancing.
- [x] **D.3 `AnEveningAtTheTavern` by the hall's door** [Possibly Complex: a live scenario re-read]
  - Residents walk in through the hall's door (inside the hall by `BuildingAt` only after passing its doorway), sit on its stools, are served and leave; every seated crawler on its own stool.
  - **Done:** the scenario counts every step from outside the tavern hall into it (`BuildingAt`) and where the crawler stood the tick before: crawlers walked in at least three times, every one through the doorway. Its seated checks hold in the hall (every seated crawler on its own stool, nobody in a table), with the tavern player now building the kitchen and barrel too. Seed 5 unchanged.
- [x] **D.4 The gate seeds' day on the new floor** [Basic: an existing scenario re-read]
  - `TheOutpostsDayHoldsOnEverySeed` with the square, the hall and the barracks building; a sleeper's bunk in a building.
  - **Done:** it held on 12 of 23 seeds when the floor was first re-laid. The bunkhouse no longer stood on the way from the gate, so nobody saw its bunks (D15), and on seed 7 a cut-short path ended in the Drowned Gallery (D16). With both fixed it holds on all 23, in every full run since.

### V. The look (1 day)
**Complexity:** Possibly Complex: art in two view modes and renders.
- [x] **V.1 The hall's stations drawn** (D14) [Possibly Complex: art in two view modes; art pins after a look]
  - Props for the bar, the kitchen and the barrel, built and as plots; rows in both art tables; the station window's words.
  - **The checks:** `ArtCompletenessTests`, `AtlasLayoutTests`; the art review sheet looked at; the art pins re-recorded in their own commit.
  - **Done:** `HallSprites` (a new generator after the furniture's, so no earlier sprite's index moves): the kitchen, a stone hearth with an iron stewpot over its fire, and the brew barrel, a barrel in its cradle with a brass tap. Each is seen from the front and a little above, one sprite for both view modes, as the furniture is. The bar keeps the tavern's counter, renamed `Prop_Bar` and `Iso_Bar`; the top-down counter lost the small barrel behind it, now a station of its own. Plots draw as every station's do. The station window's words come from the rows (T.2, T.5). Looked at; the art pins re-recorded in their own commit.
- [x] **V.2 The new floor's renders, and the look** [Possibly Complex: renders; the producer's stop, published for their return]
  - Every render that shows Floor 1 re-recorded in the pinned image, and the picture pins with them, in their own commit; a page with captures of the running client (the square, the hall in the evening with its keeper and cook, the barracks) for the producer's look.
  - **Done:** 37 references re-recorded in the pinned image after a look, with the picture pins (items and labels). The hurt crawler's render moved to t2400, where a crawler is in the Sump on a whole second. The captures are on M.1's page, now the plan's look (same link): https://claude.ai/artifact/1bbs7GjJmssHWidMs64gnL. They show the hall on day 2 at 21:00 with its keeper at the bar, its cook at the kitchen and a crawler on a stool, top-down and isometric; the square; and the guildhall with its barracks. The client in the pinned image: 570/570.

### C. The gate and close-out (1–2 days)
**Complexity:** Possibly Complex: measuring.
- [x] **C.1 The gate** [Possibly Complex: measuring]
  - **The tests:** every test, the golden check, the gate seeds' day, the client's tests in the pinned image.
  - **The soak:** every profile's band on the final build; the tavern profile re-measured with the hall making its own (its bands the producer's, by exception).
  - **Measurements:** the map baseline re-run (the walks that changed and why); the day (`MeasureACrawlersDay`) against plan 1's gate.
  - **Cost:** `PopulationScalingProbe` at 16, 24 and 48 crawlers beside `main` at the branch's start, in a quiet sitting.
  - **Done:**
    - **The tests:** core 386/386 with golden 3/3 and the gate seeds' day on all 23; client 570/570 in the pinned image, renders byte for byte.
    - **The soak:** 21/21 within their pace bands on the default seeds. The tavern profile builds and keeps its bar on every seed, and its wholesale falls where the kitchen and barrel are built (24g on seed 2, against 56-60g).
    - **The crafting band:** a quit for pay came on 16 of seeds 1-40 (13 at LIFE-1's R.10), goods on 35. `CraftingUnpaidQuitShare` is proposed at 0.4 by exception, the epic's F6.
    - **The map:** 1,772 walkable cells, the walks within about 3 units of plan 1's (`docs/places-model.md` §3).
    - **The day** (`MeasureACrawlersDay`, no player, 23 gate seeds): work 8.0 h (8.2 at plan 1's gate), hands-on 3.0 (3.0), leisure 0.9 (0.9), rest 7.5 (7.6), a sleep 7.9 h (7.8).
    - **Cost:** `PopulationScalingProbe` beside `main` at `13795a6`, alternating twice: 16 crawlers 18.8-20.4k ticks a second against 17.3-17.6k; 24 crawlers 15.6-17.5k against 14.8-15.0k; 48 crawlers 6.2k against 5.8-5.9k. The 12-crawler case runs first and carries the JIT's warm-up (7.4-7.6k against 15.4-16.0k). Measured after a warm-up in one process, 12 crawlers run 25.0-37.5k against 24.0-37.0k. No measurable cost.
- [ ] **C.2 Close-out** [Basic: written from lists this plan holds]
  - **The docs, in order:** the roadmap first; the epic's status, §0 (D1–D14), §4 and §7; `docs/places-model.md` (§2 rewritten for the new table, §3 the new floor); `AGENTS.md` (the station table's columns in "Adding a station kind", stations hosted by buildings, a zone's parts, the tavern hall); the focus file and `.agents/architecture_history.md`.
  - **Delete this plan.**
  - **Open the PR** into `main` at the producer's word.

## 3. Risks (this plan's; the epic's §6 holds the rest)
- **The map pass moves every scenario's moment** (M.3, M.4). Every west-block coordinate moves together, by one offset, so walks within a room keep their lengths; the walks from the square change, and the re-picks are done once, after the map's last change.
- **Readers of a zone's rectangle** (M.2). A reader left on `Bounds` would treat an L-shaped zone's notch as inside it: `MapMeasure` counts cells by `Contains`, and the validators check seats and buildings by parts, so a stale reader shows as a count that moves.
- **A station that works by itself** (T.4) runs on the main thread in map order and reads nothing cognition writes; it is deterministic by construction, and a test map proves it before the floor has one.
- **The economy:** stew and ale made in-house use the stall's rations and herbs, which the still and hungry crawlers use too. The soak's bands and the herb stock show whether it starves anything; the numbers are placeholders until then.
- **The tables in the hall** keep plan 1's rules (a table takes 3 × 3 cells, stools 1.8 out), and the hall's doors are validated walkable with every piece placed.

## 4. What this plan leaves
- **Plan 3** (PL5, PL6, PLG): decor and a place's beauty (Q6), the player's decor (Q5), a night tint with lamps (F3), training dummies (D1), "At the Tavern" in cards and the dossier, the floor list's buildings, the building window, and the epic's gate.
- **Beyond the epic:** the build command for a lot, a building's saved state and the save's raise, with the first kind built on a lot (D1); cooking and brewing as skills (LIFE-3).
