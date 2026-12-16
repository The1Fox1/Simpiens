# The Places Model: Zones, Buildings, Furniture and Stations

The rules and measurements of the outpost's places ([Epic PLACES](epics/epic-places.md)), kept up to date as each milestone lands, as [`life-model.md`](life-model.md) is for the life core and [`skills-model.md`](skills-model.md) for skills.

## 1. The vocabulary (Epic PLACES plan 1, G.1)

What each word means in the code and in the player's words. "Zone" is the player's word for a sector (the epic's Q9); code keeps `Sector`.

| Word | Is | Is not | In the code |
| :--- | :--- | :--- | :--- |
| **Zone** | A walled region of the floor with a name, fog of war, maybe a hazard; where bounties point and the dashboard's floor list groups crawlers | A building; furniture | `SectorDefinition` |
| **Building** | A walled structure inside one zone: a footprint, doors, a name and sign, a floor and wall style, an interior. It hosts stations, furniture, decor and venues. Built by the player on a lot (plan 2), or standing from the start (the bunkhouse) | A zone (no fog of its own, no hazard, no bounties); a station; a business | `BuildingDefinition` (plan 1, B.1) |
| **Lot** | A building's place in a zone before it's built: its footprint, doors and size, drawn as foundations | A building | A `BuildingDefinition` of kind None (plan 1, B.2) |
| **Station** | A fixture where a crawler works: crafts (forge, still, cooking station, brew barrel), serves (a bar), or practises (a training dummy). It has a kind, a place and a reach, a build state, and a worker's slot and shifts | A building (no walls, no door, no name on the map); a venue (it offers no free time by itself); a business; furniture; a store of goods (it works from the stall's stock) | `StationDefinition`, `StationTable` (revised in plan 2: §2) |
| **Furniture** | An object crawlers use without working at it: tables, benches, chairs and stools (seats), bunks and beds, shelves | A station (no work, no worker); decor (it has a use) | `FurnitureTable`, placements (plan 1, F.1) |
| **Decor** | An object that only looks: lanterns and torches, banners, rugs, plants, trophies, a sign. It has a beauty | Furniture; a station | `DecorTable` (plan 3) |
| **Venue** | What a place offers for free time: its activities, seats, hours and who may come. It may belong to a building (the tavern hall's evening), to a zone (the Garden's walk, the hearth's fireside) or to a yard | A building (the Garden's walk needs no walls); a station | `VenueDefinition` |
| **Business** | A building whose venue and stations a staff keeps: the tavern is its hall, its bar, kitchen and barrel, its venue, its keeper and cook, its hours and menu | One station | Today `StationKind.Tavern` with its venue and keeper; a building kind from plan 2 |

## 2. What a station is, and who reads its kind (plan 1's G.1; revised in plan 2's T.1)

**The table** (`StationTable`, `Simulation/Items/`) has a row per `StationKind`. Kinds are never reused, since stations are saved by kind. Each row holds the kind's word, title and description; **the work it does** (`StationWork`: Craft, to order from recipes; Serve, keeping a venue open; Practise, guild members drilling); **who does it** (`StationWorker`: an artisan the player hires on shifts, or nobody); its cost line; and its art key. The two columns replaced `TakesArtisan` and `HasRecipes` (plan 2's D2, the epic's F1).

| Kind | Work | Worker | Cost | Where on Floor 1 |
| :--- | :--- | :--- | ---: | :--- |
| Forge (1) | Craft | an artisan | 300g | the workshop row, open-air |
| Still (2) | Craft | an artisan | 300g | the workshop row, open-air |
| DrillYard (3) | Practise | nobody | 200g | the guildhall, open-air |
| Bar (4, the tavern until plan 2) | Serve | an artisan (the keeper) | 200g | the tavern hall |
| Kitchen (5) | Craft | an artisan (the cook) | 150g | the tavern hall |
| BrewBarrel (6) | Craft | nobody: its batch ferments by itself | 100g | the tavern hall |

**Who reads the columns:**
- **The work-station handler** makes when the work is Craft.
- **The workshops** keep an artisan on shift without an order unless its station crafts, and work every built craft station with no worker once a tick (`TickUnworked`).
- **Hiring** is only where an artisan works (`WorkshopRules`).
- **A venue** opens when kept, unless nobody works its station (`VenueRules`).
- **`Drill`** finds practice by the row's work, not the kind.
- **The station window** offers hiring where an artisan works, and orders where the station crafts.

A building kind lists the station kinds it hosts (`BuildingKindDefinition.Hosts`, plan 2's D8); a station outside every building stands open-air.

**Still to come:** a building's venue naming its building rather than its station; training dummies for the drill yard (plan 3); cooking and brewing as skills (LIFE-3).

## 3. The map's walkable ground (measured 2026-11-25 at plan 1's P.1; re-measured on the re-laid floor 2026-11-27, plan 2's M.3)

The baseline for every step that changes walls or furniture is `MapMeasureTests.MeasureTheMap` (explicit, on `MapMeasure` in `Simpiens.Testing.Core/World`). The walk runs from the measured zone's travel point to each zone's, along the static grid as A* walks it: eight ways, never cutting a corner, a diagonal counting √2. A zone of several rectangles is counted over its parts.

**Floor 1 since plan 2:** 1,772 walkable cells in 13 zones (and the fallback). Its cells are one unit, and a wall is written inflated by a pawn's radius (0.25), so a solid one unit wide blocks the cells either side of it as well. Before plan 2 it had 15 zones, with walks from the hub's centre.

| Zone | Cells, plan 1 | Cells now | Walk, plan 1 | Walk now | Why it moved |
| :--- | ---: | ---: | ---: | ---: | :--- |
| Outpost Square | 156 + 148 + 64 | 418 | 0.0 | 0.0 | the hub, the tavern's room and the bunkhouse's room, one zone; the hall, the bunkhouse and the lot stand in it |
| Ore Quarry | 152 | 112 | 16.8 | 16.8 | four units narrower: the square took them |
| Herb Grove | 152 | 152 | 16.8 | 18.8 | the square's travel point is two units west of the hub's centre |
| Road Gate | 64 | 64 | 17.2 | 18.1 | |
| Deep Seam | 148 | 128 | 25.1 | 23.5 | two units narrower; its travel target anchored where it was |
| Workshop Row | 63 | 64 | 23.2 | 24.1 | |
| Overgrowth | 144 | 124 | 24.5 | 26.9 | two units narrower; its travel target anchored where it was |
| Glow Caves | 144 | 144 | 25.3 | 27.3 | the travel point |
| Garden | 144 | 112 | 25.7 | 26.3 | 14 × 11, off-centre over the square's north-east, reached from the square |
| The Sump | 148 | 128 | 25.9 | 26.7 | two units narrower |
| The Old Stair | 144 | 144 | 30.7 | 28.7 | |
| Guildhall | 59 | 122 | 33.5 | 36.7 | 12 deep; its barracks a building in its south-east corner |
| The Drowned Gallery | 60 | 60 | 34.9 | 35.2 | |

**Re-measured in plan 4 ("The Winding Delve", 2026-12-14):** multi-part uncharted and hazard zones enabled (`MapDefinitionBuilder`, `FogOfWar`, `HazardEffects`), and every zone outside `Outpost Square` (`418` cells, `0.0` walk) re-laid into stepped two-part geometry with staggered 4-cell doorways, corner rock spurs, and full exterior rock fill (`1,851` walkable cells total): `Ore Quarry` `98` cells (`14.4` walk), `Herb Grove` `164` (`15.0`), `Road Gate` `56` (`17.1`), `The Sump` `112` (`24.2`), `Overgrowth` `164` (`24.5`), `Workshop Row` `88` (`25.5`), `Garden` `114` (`25.9`), `Deep Seam` `166` (`32.5`), `The Old Stair` `136` (`33.7`), `Glow Caves` `147` (`37.9`), `The Drowned Gallery` `72` (`39.1`), `Guildhall` `116` (`39.6`).

**Doors:** all twelve between zones are 4 walkable cells wide, the guildhall's included; it was 3. The square opens onto the Ore Quarry, the Herb Grove, the Road Gate and the Garden. The buildings' doors (the hall's, the bunkhouse's) join a building to its zone.

## 4. Buildings and lots (Epic PLACES plan 1, B.1)

- **A building is map data** (`BuildingDefinition`, `MapDefinitionBuilder.Building`, `.Lot`): its key, its kind, the zone it stands in wholly, its footprint (its walls' centre lines, on whole units, at least 4 × 4), its doors (centres on its edges, each a gap of `BuildingDefinition.DoorSpan` = 6 between the wall cells either side, as the map's doors are; the first its main door) and its sign (on the main door's edge, a cell past its post, toward the edge's middle). At most 32 a map.
- **Its walls are written once,** in `Build()` after every other wall: a unit cell at a time along its four edges, less its doors' gaps and any cell a wall already covers, merged into runs. A building standing on a zone's walls and doors adds none and leaves the nav grid as it was; against one wall of its zone, it adds the other three sides. `WallCellsAdded` says how many it added.
- **The builder refuses** a building in no zone or across two, overlapping another (sharing a wall is allowed), with no door, a door off its edges, on or crowding a corner, or overlapping another door, a kind too big for its lot, a footprint off whole units, or a kind with no row.
- **Where am I?** `MapDefinition.BuildingAt(position)`: the index of the building whose inside (within its walls' faces, not on them nor in a doorway) holds the point, or -1.
- **Its sign** stands past the main door's post toward the edge's middle. It goes past the other post when that spot falls in another building (plan 2's M.3: the bunkhouse stands against the square's lot).
- **Stations it hosts** (plan 2's D8): a row lists them; the builder refuses a station inside a building that doesn't host its kind. The tavern hall (3) hosts the bar, the kitchen and the brew barrel.
- **Its zone may be several rectangles** (plan 2's D10): `SectorDefinition`'s parts, `InParts`, `Bounds` their box, the travel target the main part's centre (or its anchor). A building lies inside one part. Plan 4 (The Winding Delve) lifted the explored/non-hazard restriction: `FogOfWar` draws inset part rectangles plus seam bridges without alpha double-blending, and `HazardEffects` places animations per part clear of solid walls.
- **The building table** (`Simulation/Places/BuildingTable`): a row per `BuildingKind` (never reused; None is the empty lot) with its words, the lot it needs, its walls and floor (`WallMaterial`, `FloorMaterial`) and its art key. Lots by their footprint's area: small under 64, medium under 128, large from 128 (`BuildingTable.SizeOf`). Code asks the row (`BuildingNamesTests`).
- **On the map's wall grid** (B.2): a footprint's edges and its doors lie where the map's walls do (`MapDefinition.WallAlignment`, `AlignmentOf`): whole units on Floor 1, half units in y on the Dev Map. The tile layer reads the same alignment (`MapTileLayer.CellOrigin`), so a building's wall is drawn one cell thick.
- **Its look** (B.3, B.4): each tile has a material (`MapTile.Material`). A wall on a building's edge takes the building's walls: timber, or foundations for a lot, a low course of stone. A floor inside it, or across its doorway, takes its floor: planks, or bare ground for a lot. A zone's walls stay stone and its floor flagstone. The art keys go by material (`ArtKeys.TileWallOf`, `TileWallLowOf`, `TileFloorOf`, from `BuildingSprites`, in both view modes). The sign is a post (`decor/sign`) standing outside the main door, a cell out. The building's name (`LabelKind.Building`) is a size under its zone's, hidden with it or where it would overlap. It isn't drawn when the zone already bears the name.
- **Floor 1's buildings** (B.5): the bunkhouse, on the Bunkhouse zone's walls and doors (`Floor1Layout.BunkhouseBuilding`), its main door the hub's and its sign in the hub. It adds no wall, so the nav grid and golden held. The Dev Map's building yard (zone 11, below the pens) holds a barracks and an empty lot, each with its door on its north edge.

## 5. Furniture (Epic PLACES plan 1, F.1)

- **The furniture table** (`Simulation/Places/FurnitureTable`): a row per `FurnitureKind` (never reused) with its words, its footprint in world units (width along x, depth along y), whether it blocks movement (only a table, in plan 1), its seats and beds as offsets from its centre, whom its beds are for (`BedFor`: residents or the guild), its beauty and comfort (-10 to 10, read from plan 3) and its art key. Plan 1's rows: table (1 × 1, blocks), bench (1.8 × 0.6, two seats), chair (0.7, one seat), stool (0.6, one seat), bunk and guild bunk (1 × 1, a bed each).
- **A placement is map data** (`FurnitureDefinition`, `MapDefinitionBuilder.Furniture`): its key, kind, centre and whether it is turned a quarter (its footprint's sides and its seats' and beds' offsets swapped), with the zone and the building it stands in. Its seats and beds in the world: `SeatAt(i)`, `BedAt(i)`.
- **The builder refuses** a piece in a wall (a zone's or a building's), in no zone, over another piece, of a kind with no row, or with a key taken. Code asks the row (`FurnitureNamesTests`).
- **Beds** (F.2, D13): `MapDefinition.Beds` lists every bed in the order its bunk is spawned, the bunk POIs first (a map not moved over), then the furniture's (a piece with one bed gives it the piece's key). The session host spawns the furniture's after its POIs; cognition's refuge reads residents' beds from it. Floor 1's twelve bunks and the barracks' eight are furniture, with the keys and places they had as POIs, so every entity keeps its id.
- **Seats from furniture** (F.3, D14): a venue may seat its crawlers on furniture (`MapDefinitionBuilder.Venue(..., seatedOn:)`, `VenueDefinition.SeatedOn`): its seats are its pieces' seats in its order, and cognition reads them as before. A venue of standing spots keeps its own (the Garden's walk, the stall's browsing, the yard). The tavern's are its eight stools round two tables.
- **Furniture that blocks** (F.4, D15): a piece whose row blocks (a table) is written into the static nav grid as a wall is, inflated by a pawn's radius, so a one-unit table takes the 3 × 3 cells round it and its seats stand 1.8 out. The anomaly detector counts it as an obstacle; the save's map fingerprint mixes it with the beds. Floor 1 after F.4: 1,772 walkable cells, the tavern's 130, every walk from the hub as in §3.
- **Its look** (F.5): `FurnitureSprites` draws a table, a stool, a chair and a bench in warm wood, one sprite for both view modes, under `furniture/<art key>` in both art tables. A blocking piece stands as a prop sorted by depth. A seat lies with the floor marks, under whoever sits on it. A bunk is drawn by its bed's entity, as before.
- **One crawler a seat** (F.6, the epic's F4): a sitting spell at a venue seated on furniture claims its seat as it arrives (`Seating`, `IIntentExecutionContext.TryClaimSeat`). The crawler then takes its last steps onto the seat's point (`RecreateIntentHandler.SettleDistance`, 0.05), so the others see the seat taken. A seat another holds fails the intent, and the crawler chooses again. Claims live on the main thread and are checked every tick, before the snapshot, against the active intents. A claim lasts only while its holder is at a spell on that seat. It goes when the crawler leaves the outpost, and it isn't saved (work in progress, like a bunk's claim). A venue's standing spots aren't claimed: the stall's browsing and the yard's sparring are as they were.

## 6. Plan 1's gate (C.1, 2026-11-26)
- **The tests:** core 423/423 (golden 3/3 among them; the gate seeds' day; `AnEveningAtTheTavern` with its seats checked); client 569/569 in the pinned image, renders byte for byte.
- **The soak:** 21 of 21 within their pace bands on the default seeds (fair, greedy, generous, guild, crafting, hunting, tavern).
- **The map:** 1,772 walkable cells (P.1's 1,790 less the two tables' 18), only the tavern's changed (148 to 130), every walk from the hub as in §3.
- **The day** (`MeasureACrawlersDay`, the 23 gate seeds, three days, no player): as Epic LIFE-1's gate to the tenth of an hour (work 8.2 h, hands-on 3.0; the hearth 4.7 h; leisure 0.9 h; rest 7.6 h; awake between sleeps 16.3 h, p10 15.3, p90 17.0; a sleep 7.8 h; 0.9 flips a resident-day; no plan unfound). With no player the tavern isn't built, so nothing of plan 1's reaches these days.
- **Cost** (`PopulationScalingProbe`, Release, alternating twice with `main` at `4134c53`, load 2.4 to 3.9): 16 crawlers 17.3k ticks a second against 16.7–17.4k; 24 crawlers 14.1–14.9k against 13.6–15.0k; 48 crawlers 5.9k against 5.8–5.9k. The 12-crawler case, first in each process and carrying its warm-up, read 12.5–13.0k against 14.6–15.1k.

## 7. Designing a map's places: no perfect geometry (the producer's P3, 2026-11-27)
A map should read as grown, not drawn from above. The producer chose the outpost square's B over A for plan 2: "humans hate 'prefect gemoetry' in maps because it feels incredibly unrealistic". From plan 2's map pass on, every map change follows these rules:
- **Places differ in size.** Neighbouring rooms and buildings aren't one size, and a building fills its zone wall to wall only where it must.
- **Nothing lines up by default.** A building is set back from its zone's walls by different amounts on different sides, and two buildings aren't flush with each other.
- **Doors sit off-centre,** wherever the way in and the paths inside call for them.
- **A zone's edge may jog,** and a change takes space where a neighbour has some to spare, instead of moving every room out by the same amount.
- **The grid stays.** Walls lie on the map's wall grid (axis-aligned cells), so the variety comes from sizes, offsets, setbacks and jogs, not angles.
- **Judged on a drawing:** a map change goes to the producer as a drawing before it is built, with the walks it changes against §3's baseline.

**The limit today:** a zone is one rectangle (the epic's F5), so a zone's edge can jog only once a zone can be made of several rectangles. Plan 2's draft proposes how far its map pass goes.

**Applied in plan 2** (M.1, M.3): the square takes its room from its neighbours rather than pushing them out, so no room moved. Its three rectangles jog on both sides. No two buildings share a size (13 × 10, 11 × 6, 6 × 6, 10 × 7), each leans on a different pair of walls, and each door sits off-centre. The tables and the Garden's plots are offset. The first try moved the whole west block, and every walk there grew by about 10; a measure of the walks belongs beside every drawing.

## 8. The tavern hall's stations, and plan 2's gate (2026-11-27)
- **The kitchen** (a cook, 14:00 to 22:00 by the tavern player) makes stew, two from a ration and a herb in an hour. **The brew barrel**, worked by nobody, takes two herbs as its batch starts and ferments eight game hours into four ale.
- **Keep-stocked orders** (`WorkshopRules.KeepStocked`) never run out. No make starts while the stall holds the good's keep level (`WorkshopRules.KeepLevel`): the caravan's limit for it (ale 12, stew 8), else `WorkshopTuning.KeepStockedLevel`, 8. The stall's stock has no cap of its own.
- **The caravan's wholesale is the fallback:** ale while no barrel stands, stew while no kitchen has a cook hired (`CaravanTerms.ReplacedBy`, `ISupplyHost.StationWorks`).
- **On seed 5** (`ATavernMakesItsSupper`): the bar on day 1; the keeper, the kitchen and the cook on day 2; the barrel early on day 3. By day 4 the kitchen had made 3 batches (6 stew) and the barrel 4 (16 ale); the tavern's wholesale stopped once both worked (56g then and at the end).
- **The gate:**
  - **The tests:** core 386/386 with golden 3/3 and the gate seeds' day on all 23; client 570/570 in the pinned image.
  - **The soak:** 21/21 on the default seeds. The tavern profile's wholesale was 24g where its kitchen and barrel stood by day 3, against 56-60g.
  - **The crafting band:** a quit for pay on 16 of seeds 1-40 (13 before), the band proposed at 0.4 (the epic's F6).
  - **The day** (`MeasureACrawlersDay`, no player, 23 gate seeds): work 8.0 h, hands-on 3.0, leisure 0.9, rest 7.5, a sleep 7.9 h, each within 0.2 h of plan 1's gate.
  - **Cost** (`PopulationScalingProbe` beside `main` at `13795a6`): 16 crawlers 18.8-20.4k ticks a second against 17.3-17.6k; 24 crawlers 15.6-17.5k against 14.8-15.0k; 48 crawlers 6.2k against 5.8-5.9k. After a warm-up, 12 crawlers ran 25.0-37.5k against 24.0-37.0k; the probe's first case carries the JIT's warm-up.

## 9. Businesses, and plan 3's gate (Epic PLACES plan 3, 2026-11-29 to 2026-11-30)
**A business** is a building kind with business hours (`BuildingKindDefinition.BusinessHours`): a resident owns it and runs its stations, its venue and its own till and shelf. The tavern hall is the first: its hours 18:00 to 02:00, its owner an innkeeper.

| Part | How it works | Where |
| :--- | :--- | :--- |
| The record | One per business building: its owner, its account (the stall's record, never the market's), the day it last took its takings; saved in its own block, format 16 | `BusinessState`, `BusinessService`, `BusinessSave` |
| Its owner | Drawn among residents who could take it at the start and at 06:00 when unowned, weighted 1 + 2 × sociability + loyalty; keeps the serving station as its own hand on the hours; leaving or dying, hands the business to the staff member it liked best, or it closes | `DrawOwners`, `Open`, `OwnerLeaving` |
| Its till | Seeded once with 400g (`BusinessSeed`); pays its staff at closing; the owner takes what's past a 90g reserve, saving toward its next build | `BusinessTuning`, `TakeProfit` |
| Its shelf | What its venue serves and its stations make, at the session's terms (ale 4g, stew 10g); the stall trades neither; the caravan tops up what it sells; the owner buys its stations' inputs from the stall when its makers' hours begin (14:00) | `LayOutShelf`, `BuyInputs`, `SupplyService.RestockBusinesses` |
| Its staff | The workshops' artisans with the owner as employer, one crew: the bar's two (the innkeeper and a server), the kitchen's cook; hired once an hour by who likes the owner best, at their asking wage | `ArtisanContract.Employer`, `HireStaff`, `StaffHours` |
| Its stations | Built from the till when it holds the price and the reserve (into `BusinessConstruction`), ordered to keep the shelf stocked; the player can't build, hire or order there | `Invest`, `WorkshopRules.Check.Business` |
| Service | A patron orders as it sits and waits (20 game minutes, then "Waited and nobody served me"); the oldest order goes to a hand on shift at the bar, the server first; the hand carries the item from the shelf to the seat, where the patron pays the till and its spell begins | `TableOrder`, `ServeOrder`, `ServeIntent` |

**Plan 3's gate (C.1):**
- **The tests:** core 390/390 run (39 explicit not run), golden 3/3 re-recorded twice (the tavern, then the softened arrears, each in its own commit), the gate seeds' day on all 23; client 572/572 in the pinned image, the renders and picture pins re-recorded there.
- **The soak:** 21 of 21 within their bands. The `tavern` profile opens on night one (first kept about t5,200), about 23 hours over three days, 7–9 served a seed.
- **The live scenarios with no player, seed 5:** `AnInnkeepersEvening` (open at 18:14 on night one, a server hired at 12:00, 15 served for 96g, 33g of wages from the till, the takings taken twice); `ATavernMakesItsSupper` (the kitchen at 07:00 and the barrel at 08:00, 3 stew makes and 5 ale batches, 9 ales and 10 suppers in the evening); `AnEveningAtTheTavern` (plan 2's checks at the tables and the door).
- **The day** (`MeasureACrawlersDay`, 23 seeds), against plan 2's gate: asleep at 02:00 82% (91%), work 7.0 h (7.8 h), goals not found 416 a resident-day (594), flips 17 (31), pairs met a day 66 (66). The tavern and its staff keep the evening to 02:00.
- **Cost:** `PopulationScalingProbe` beside the branch's start (plan 2's close-out), two runs each in a quiet sitting: 12 crawlers 18.3k ticks/s (16.4k), 16 crawlers 15.3k (19.7k; the start itself measured 21.2k and 18.2k), 24 crawlers 15.1k (16.1k), 48 crawlers 5.94k (6.08k). At 48, the stress point, 2% slower: a business's tick, its orders and its hands' serving cost little.
- **The economy's change:** the stall's arrears softened and its upkeep lowered at the producer's word (F9; [`docs/economy-model.md`](economy-model.md), §5 and its last section).

## 10. Decor and a place's beauty (Epic PLACES plan 4, E.1–E.5, 2026-11-30)
| Piece | What it is | Code |
| :--- | :--- | :--- |
| Decor | A kind of piece that makes a place pleasant: lantern (beauty 2, light 3 units), torch (1, light 4), banner (3), rug (3, lies flat), potted plant (2), trophy (4); its footprint and where it may stand (floor, wall, corner). Never blocks | `DecorKind`, `DecorTable` |
| A slot | Where one piece may stand inside a building: on a wall (within 1.2 of one edge's centre line), in a corner (of two) or on the floor (of none); turned on a west or east wall; never in a door's way (3 units), on a table or on another slot, with room for every kind that fits it. A building kind's row names how many (bunkhouse 3, barracks 2, tavern hall 6, a lot none) | `DecorSlotDefinition`, `MapDefinitionBuilder.DecorSlot` |
| The decor in place | The piece in each slot, starting with the map's (Floor 1: the tavern hall's lantern by its door, rug between its tables and banner, three slots empty; the bunkhouse's lantern, two empty; the barracks' banner, one empty) | `DecorService` (`SimulationManager.Decor`) |
| A place's beauty | The beauty of the furniture and decor inside a building × 30 over its floor area, rounded half away from zero, within -10..10; computed, never saved; carried by the snapshot. A venue's place is the building its centre stands in, a zone's 0. Floor 1 from the start: the tavern hall 2, the bunkhouse 1, the barracks 1, the lot 0 | `PlaceRules`, `SharedWorldSnapshot.BeautyOf`, `VenueBeauty` |
| Its thought | A spell ended at a venue in a place of beauty 3 or more: "A pleasant room" (+2, 6 hours); -3 or less: "A dreary room" (-1, 6 hours) | `Thought.APleasantRoom`, `ADrearyRoom`, `RecreateIntentHandler` |
| The player decorates | A piece bought for a free slot it fits, paid from the stall's treasury into the `Decor` sink (torch 15g to trophy 60g), or taken out with no refund; refused, nothing changes. Saved in its own block (format 17); the frames carry it to the scene | `PlaceDecorCommand`, `TakeOutDecorCommand`, `DecorRules`, `DecorTuning`, `DecorSave` |
| Its weight on leisure | A venue's score × (1 + 0.25 × its place's beauty / 10): a room at 10 draws a quarter more, at -10 a quarter less | `LifeTuning.BeautyWeight`, `Leisure.Score` |

**The night** (N.1–N.2, presentation only, from the frames' tick): no shade by day; dusk deepens it from 18:00 to 21:00; night holds to 05:00; dawn lifts it by 06:00 (`NightTint`, a deep blue at 0.55 at its deepest). Under it each light glows: a lantern 3 units, a torch 4, the hearth's fire 4.5, the bar's lamp 3 (`DecorTable`'s light, `NightLights`).

## 11. The living floor, the yard's dummies, the player's words, and plan 4's gate (Epic PLACES plan 4, 2026-12-01 to 2026-12-15)
- **The living floor** (`Dressing/`): six presentation layers (`DressingLayer`, `ScenePen`, `DressingKit`) across all 8 `GroundKind` rows (`Worked`, `Garden`, `Rubble`, `Damp`, `Overgrown`, `Crystal`, `Dirt`, `Ancient`) and 13 Floor 1 zones: 6-variant ground tiles with slow value noise and hazard red-lean, pixel-art wall foot shadows & ragged priority fringes (`AtlasIndependenceTests` 0 diff), `ClearMask` least-cost walk trees darkened to 80%/90%, contrast-bounded `ScatterField`, dressed stone wall variants, `AmbientLife` (wind sway, zone motes, hearth smoke), and 12 hand-drawn `LandmarkKind` set pieces (`13` on Floor 1, non-blocking, off the clear mask, `CrystalSpire` glowing at night). Tuned 1.35× fuller and louder at L.0.
- **Training dummies** (`Y.1–Y.2`): `StationKind.TrainingDummy` (`WorkshopTuning.DummyCost` 50g), three plots in Guildhall's yard (`Floor1Layout.YardDummies`) with `YardVenue` seats moved to their positions; `Drilling` tracks per-dummy occupancy (`IsStationOccupied`) and `Drill.TryFindDummy` assigns one crawler per free dummy.
- **What the player reads** (`W.1–W.3`): `PlaceTexts` (place names beside doing and `BeautyReason`), `THE FLOOR` building cards under explored zones (`SectorPanelModel.Buildings`, `DashboardModel.FindBuildingOnMap`), and `BuildingWindow` + `BuildingPick` for inspecting owner/staff/stations/beauty and buying or taking out decor (`DecorPlayer` in hosting/scenarios).
- **The Winding Delve**: Floor 1 outer zones re-laid into stepped two-part rooms with staggered 4-cell doorways, wing rock spurs, and solid exterior rock fill (`1,851` walkable cells across `13` zones, §3).
- **Plan 4's gate (`G.1–G.2`):**
  - **Live scenarios:** `APleasantRoom` (`Seed 1`), `TheYardIsDrilled` (`Seed 13`), `PlacesTogether` (`Seed 424242`, 10 days + mid-evening save/load).
  - **Tests & builds:** Core `402/402`, container Client `651/651`, golden `3/3`, MonoGame `0` warnings / `0` errors.
  - **The soak:** `21/21` within pace bands (with M.1 by-exception adjustments: `EconomySoak.GuildTreasuryMax` `1200 -> 1400g` and `generous` broke check `< WorkingCapital + UpkeepPerVisit` `130g`); `tavern` open `23.0–23.2 h`, served `5–6` for `24–42g`, wholesale `32–44g`; F6 crafting `40/40` seeds made goods with `0` unpaid quits.
  - **Cost** (`PopulationScalingProbe`, `Release`, 2 runs after The Winding Delve): 12 crawlers `6.22–6.58k` (cold first-in-process warmup), 16 crawlers `14.6–15.8k`, 24 crawlers `18.3–19.5k`, 48 crawlers `7.27–7.32k` ticks/s (`ledger balanced True`; faster at 48 than plan 3's `5.94–6.08k`).

The scene draws a standing piece as a prop sorted by depth, and a rug from above at its footprint under the floor transform (`DrawItem.OnFloor`), as the fog's cloud is.
