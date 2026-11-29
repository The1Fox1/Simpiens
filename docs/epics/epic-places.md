# Epic PLACES: Buildings, Furnishings and the Outpost's Look

- **Status**: ACTIVE (2026-11-25, at the producer's "Proceed" on plan 1; its questions Q1–Q9 at their defaults). Drafted the same day at the producer's request: "Please write up an Epic to introduce venues / buildings, furniture / decor / environmental ascetics, and clarify what a 'station' really is and is not." **Plan 1**, Groundwork, buildings and furniture (PL0–PL2), drafted 2026-11-25 at the producer's "Write the first implementation plan for PLACES", under way the same day, done through its gate 2026-11-26 and closed out 2026-11-27 at the producer's "Proceed" (the plan is deleted; its decisions are below, §0's D1–D16). The look at the bunkhouse and the tavern's tables read as passed; the outpost square for plan 2 is B, without perfect geometry (S1, the producer's P3), and the guildhall deepens for the barracks (S2, the default): [the look's page](https://claude.ai/artifact/3KCKNGXkco7DoL2ZCAkw9M). Merged into `main` as PR #30 the same day, at the producer's "PR, merge then draft plan 2". **Plan 2**, Stations and the tavern hall (PL3–PL4), drafted the same day and done and closed out the same day, the producer away ("Once Plan 2 is drafted you will proceed with development and attempt to finish it"). The plan is deleted; its decisions are §0's plan 2 D1–D16. It delivered the station table's work and worker, the tavern hall with its bar, kitchen and self-working brew barrel, zones of several rectangles and Floor 1 re-laid round the outpost square; its look's page holds the drawing and captures of the running client: [the look's page](https://claude.ai/artifact/1bbs7GjJmssHWidMs64gnL). Its PR waits for the producer's word. Running it, the producer found the tavern never opens without the player and has no owner or server: "I ran the sim and noticed that no one entered the tavern but also realized we have no tavern owner and no tavern server" (2026-11-28). **Plan 3**, The innkeeper's tavern, was drafted on the same branch from their answers (P4, P5): [`.agents/places_tavern_plan.md`](../../.agents/places_tavern_plan.md). Under way since 2026-11-29 ("Proceed with plan 3"); one PR for plans 2 and 3. **Plan 4**, The look and the gate (PL5, PL6, PLG), follows.
- **Why now:** Epic LIFE-1's close-out found that the tavern doesn't read as a tavern (its F23). The sim has no buildings: a sector is the only walled enclosure, so the tavern took a whole sector, and inside it only the counter is drawn. Its eight seats are invisible points, and crawlers drinking together look like a crowd on bare floor beside the hub.
- **Track**: Track A (Core Simulation & Cognition Engine), with its client work done here, as in Epic 11 and Epic LIFE-1.
- **Milestone**: Production Milestone 6, A Living Outpost (proposed: between Epic LIFE-1 and Epic LIFE-2; the producer's call, §0 Q8).
- **Preceding**: [Epic LIFE-1](epic-life-1.md) (venues as map data, the tavern as a station, Recreate, the seated pose). **Following** (proposed): Epic LIFE-2 (talk, gifts and bonds happen in places), then LIFE-3 and Epic 12.
- **Builds on:**
  - **The map:** `MapDefinition` (sectors, walls rasterized into the static nav grid, POIs, stations, venues, lairs, labels), `Floor1Layout`, the map validators; the isometric view's cutaway of walls in front of rooms (`WallStyle`).
  - **The workshops:** `StationTable` and `StationKind` (forge, still, drill yard, tavern), `WorkshopService` (built, ordered, the current make), artisans on shifts, `RecipeBook`, the stall's stock.
  - **The life core:** venues (`VenueDefinition`: seats, activities, hours, access, the station they need), Recreate and the leisure score, thoughts and mood, the seated pose and activity icons.
  - **The art:** sprite generators, both view modes' art tables, the art pins and the renders in the pinned image.
- **Complexity** ([rubric](../../.agents/rules/complexity-grading.md)): **Very Complex** as an epic. It adds a level to the map model (buildings inside zones), moves the tavern, refactors what a station is, and draws a new family of art in two view modes. Each milestone is stamped in §2.4; the plans split the Very Complex ones.

---

## 0. Producer intent, decisions and questions

**The producer's notes (2026-11-25):**
> I see the issue. The tavern goers are at what was previously the hearth. A tavern is a building, as a user they would have no idea that these crawlers were in a "tavern" when they are simply congregating and drinking together.
>
> Do we not have a concept for "buildings" in our sim? It might benefit us to make a distinction between a "zone" and a "building" both of which should have walls but many buildings can exist in a zone.

> I agree that stations should not be conflated with buildings. A building/venue should be able to host different stations such as a tavern hosting a central bar, cooking station, brew barrel, etc.

**Decided by the producer:**
- **P1. Zones and buildings are different things.** A zone (today's sector) is a walled region of the floor; a building is a walled structure inside a zone, and a zone may hold many.
- **P2. A station is not a building.** A building hosts stations, several of different kinds: a tavern's central bar, cooking station and brew barrel.
- **P3. No perfect geometry in maps** (2026-11-27, answering plan 1's S1 with B, the wider outpost square, over A, the square at today's width):
  > The outpost square, for plan 2 should go with design B. Your recommendation with plan A follows a "perfect geometry" where everything is perfectly square, which makes sense as an LLM but humans hate "prefect gemoetry" in maps because it feels incredibly unrealistic.

  A map should read as grown, not drawn from above. Places come in different sizes. They aren't lined up with one another or flush with their zone's walls. Doors sit off-centre, and a zone's edge may jog. The walls stay on the map's grid, so the variety comes from sizes, offsets, setbacks and jogs, not from angles. The rule binds every map change from plan 2's map pass on (`docs/places-model.md` §7).

  **My verdict: agreed.** A put buildings across the full width of the column, so the plan was symmetrical. That suits a barracks yard, not a frontier outpost built up a hall at a time. Variety also helps the player: a distinct shape is a landmark, and today's identical 16 × 12 rooms all look alike from the camera. B also has the empty lot that plan 2's build command needs on Floor 1, which A lacked and I underweighted. But B as I drew it is still too regular: buildings sit flush in the square's corners, and every side room moves out exactly four units. Plan 2's map pass redraws it under P3. Where a neighbouring room has space to spare, the square takes that space instead of pushing the room out, so fewer walks change than a uniform shift would cause.

- **P4. The tavern is a resident innkeeper's business** (2026-11-28, after running plan 2: "I ran the sim and noticed that no one entered the tavern but also realized we have no tavern owner and no tavern server"). The producer chose "A resident innkeeper owns it" over the tavern staying the player's, staffed from day 1 or opened by the player. It is an NPC business from day 1: the innkeeper runs it, keeps the takings, and pays the staff and the caravan's wholesale. It supersedes the player's tavern (LIFE-1 plan 2's T.3, plan 2's D9 and D13). Plan 3.
- **P5. A server brings orders** (2026-11-28): patrons sit and order; a server carries the ale from the bar, or the stew from the kitchen, to their stool, and their drink or meal starts when it arrives. The keeper pours at the bar. Plan 3.

### The questions (defaults proposed; the producer answers by exception)
- **Q1. Where buildings stand: fixed lots or the player's choice?** *Default: fixed lots in the map.* A building's footprint, walls and doors are map data from the start, drawn as an empty lot (foundations) until it's built. The player chooses whether and what to build on a lot, not where. Free placement means changing walkable ground at runtime, re-planning paths and saving walls; it waits for the dev map designer, and the lot data is what it would place.
- **Q2. Does a lot take any building, or one kind?** *Default: a lot has a size and takes any building kind that fits it* (a tavern hall needs a large lot; a smithy, a medium one). A lot fixed to one kind is simpler but turns every building into a map edit.
- **Q3. Roofs?** *Default: none.* The outpost is underground on Floor 1: a building is a walled hall with a door and a sign, and its front walls cut away in the isometric view as rooms' do today.
- **Q4. Does the tavern make what it serves?** *Default: yes, in steps.* Its bar serves (a keeper's work); its cooking station cooks supper from rations and herbs (a recipe, a cook's work); its brew barrel brews ale over time from herbs (a slow recipe). The caravan's wholesale ale and stew stay as the fallback while nobody cooks or brews. This deepens the economy, so the soak's bands are re-measured (§3).
- **Q5. Who furnishes and decorates?** *Default: a building kind comes with what its work needs* (a tavern hall with its bar, two tables and their benches) *and decor is the player's to add*, bought from the workshop window within the building's room for it. A full furniture editor waits for the map designer.
- **Q6. Do looks matter to crawlers?** *Default: yes, a little.* Each furniture and decor kind has a beauty and a comfort; a place's beauty (its decor and furniture over its floor) is felt as a thought after a spell there ("A pleasant room") and weighs the leisure score. RimWorld's room impressiveness is the model, at a smaller scale.
- **Q7. Which of today's places become buildings?** *Default:* the tavern first (it moves from its own sector into a hall in a zone, and the Garden can move back beside the hub); the bunkhouse and the guildhall's barracks become buildings in their zones in the same map pass; the forge and the still stay open stations on Workshop Row, with a smithy building as a later option.
- **Q8. When?** *Default: before Epic LIFE-2.* LIFE-2's talk, gifts and bonds need places with character (the tavern, later homes), and LIFE-3's artisans build on clarified stations. It is Milestone 6 work: the outpost living.
- **Q9. "Zone" in the player's words?** *Default: yes.* The dashboard's "THE FLOOR" lists zones, and a building is named inside one ("The Tavern, in the Outpost Hub"). Code keeps `Sector` (renaming it would touch every system for no gain); the docs say "zone (a sector in code)".

### Plan 1's decisions (D1–D16, at their defaults; as delivered)
- **D1. What plan 1 delivers:** buildings as map data, standing from the start (Floor 1's bunkhouse) or as lots (on the Dev Map), and furniture. The player's build command for a lot, a building's saved state, the revised station table and the tavern's move are plan 2's. The save format stays 15: the raise moves to plan 2 with the first saved building state (A7).
- **D2. A building's data** (`BuildingDefinition`): its key, kind (`BuildingKind`, None for an empty lot), zone, footprint, doors (gaps of `BuildingDefinition.DoorSpan` = 6, the first its main door), lot size (by the footprint's area) and sign. *As delivered:* footprints and doors lie on the map's wall grid (`MapDefinition.WallAlignment`: whole units on Floor 1, half units in y on the Dev Map), not always on whole units. Whole-unit walls on a half-unit map drew two cells thick.
- **D3. Walls from a footprint, written once:** its edges less its doors and less any cell a wall already covers, so a building on a zone's walls adds none.
- **D4. Building kinds are a table** (`BuildingTable`, `Simulation/Places/`): the bunkhouse and the barracks, with an empty lot as None. *As delivered:* the furniture a kind comes with waits for plan 2's build command, which is its first reader.
- **D5. A lot is a building of kind None,** drawn as foundations (a low course of stone, bare ground). The Dev Map's pens were too small, so it gained a closed building yard below them, with a barracks and an empty lot.
- **D6. Floor 1's first building is the bunkhouse,** on its room's walls and doors: no wall moved, golden held. The barracks waits for plan 2's map pass (S2: the guildhall's row deepened).
- **D7. The outpost square** for plan 2's map pass: the producer chose **B**, the wider square with the tavern hall, the bunkhouse and an empty lot standing in it, drawn without perfect geometry (P3).
- **D8. `MapDefinition.BuildingAt(position)`:** the building whose inside holds a point, walls and doorways excluded; at most 32 a map. Read by the views and the validators; cognition reads it from plan 2.
- **D9. Materials by cell** (`MapTile.Material`): a wall on a building's edge takes its walls (timber, foundations), a floor inside it or across its doorway its floor (planks, bare); a zone's stay stone and flagstone. *As delivered:* a door is a gap with the building's floor as its threshold. There's no frame sprite, because the cutaway lowers front walls and posts wouldn't show.
- **D10. A sign and a name.** *As delivered:* the sign is a post standing outside the main door, a cell out, rather than a plaque on the wall, which would float over a cut-away wall. The building's name (`LabelKind.Building`) is a size under its zone's, hidden where it would overlap, and isn't drawn when the zone already bears the name.
- **D11. Furniture kinds are a table** (`FurnitureTable`): table, bench, chair, stool, bunk and guild bunk. *As delivered:* footprints are in world units (a stool is 0.6 across), not cells. A piece may be turned a quarter. Seats and beds are offsets, and `BedFor` says whose beds they are. Beauty and comfort are columns, read from plan 3.
- **D12. Placements are map data** (`MapDefinitionBuilder.Furniture`). The builder refuses a piece in a wall, in no zone, over another piece or with a key already taken. The validators check that seats and beds stand on open cells of the built grid.
- **D13. Bunks became furniture.** `MapDefinition.Beds` lists the POI bunks, then the furniture's beds, in spawn order, so every entity id held. Cognition's refuge reads the list.
- **D14. A venue's seats can come from furniture** (`Venue(..., seatedOn:)`, `VenueDefinition.SeatedOn`): the tavern's eight stools round its two tables.
- **D15. A table blocks; seats don't.** A blocking piece is rasterized as a wall, inflated the same, so a one-unit table takes 3 × 3 cells. The tavern's stools stand 1.8 out, and its venue's radius is 4.75.
- **D16. A seat is one crawler's** (F.6, this epic's F4). A sitting spell at a venue seated on furniture claims its seat as it arrives (`Seating`, beside `Lodging`) and settles onto the seat's point. A seat another holds fails the intent, and the crawler chooses again. A claim lasts only while its holder is at a spell on that seat. It goes when the crawler leaves the outpost, and it isn't saved. A venue's standing spots (the stall's browsing, the yard) aren't claimed.

### Plan 2's decisions (D1–D16, defaults by exception, the producer away; as delivered)
- **D1. What plan 2 delivered, and what waits.**
  - **Delivered:** stations clarified; the tavern hall with its bar, kitchen and barrel; the cook; the map pass.
  - **Waits for the first kind built on a lot** (LIFE-2's homes or a smithy): the build command for a lot, a building's saved state and the save's raise. Placing a kind's furniture at runtime would change the nav grid that cognition's pathfinding reads off the main thread, so the tavern hall stands from the start, as the bunkhouse does.
  - **Waits for plan 3:** training dummies. **For LIFE-3:** cooking and brewing as skills.
  - The save format stays 15.
- **D2. A station kind says its work and its worker** (`StationWork`: craft, serve, practise; `StationWorker`: an artisan, or nobody), replacing `TakesArtisan` and `HasRecipes` in every reader; golden didn't move.
- **D3. The bar** is the tavern station renamed, its id 4 kept, its site `tavern.bar`, its cost the tavern's (200g).
- **D4. The kitchen** (5): it crafts with a cook, stew two from a ration and a herb in an hour; 150g.
- **D5. The brew barrel** (6): it crafts with nobody. Its batch takes two herbs as it starts and ferments eight game hours into four ale (`WorkshopService.TickUnworked`, on the main thread after the crews' shifts); 100g.
- **D6. Keep-stocked orders** never run out. No make starts while the stall holds the good's keep level (the caravan's limit for it, else `WorkshopTuning.KeepStockedLevel`, 8). *As delivered:* the draft's "a finished make waits for room" had no cap behind it, since the stall's stock has none; the keep level is the cap. The station window's count steps past 20 to "keep".
- **D7. The caravan's ale and stew are the fallback:** ale while no barrel stands, stew while no kitchen has a cook hired (`CaravanTerms.ReplacedBy`). *As delivered:* "kept" was the draft's word, but a caravan's visit is a moment and the cook may be off shift.
- **D8. Building kinds host stations** (`BuildingKindDefinition.Hosts`); a station in a building that doesn't host it is refused; one outside every building stands open-air.
- **D9. The tavern hall** (3): a large lot, timber and planks, hosting the bar, kitchen and barrel; on Floor 1 it stands from the start, with its tables and stools.
- **D10. A zone may be several rectangles** (resolving F5): `SectorDefinition`'s parts; the builder refuses parts that overlap or don't touch, and a zone of several that starts uncharted or is a hazard (the fog and the hazards' effects draw a rectangle a zone).
- **D11. The map pass: B under P3.** The Outpost Square is three rectangles, the hub, the tavern's room and the bunkhouse's room as one zone. In it stand the tavern hall (13 × 10), the bunkhouse (11 × 6) and an empty lot (6 × 6), with the stall and the hearth in the open. The Garden is off-centre, reached from the square. *As delivered:* the draft moved the west block west by 8, which lengthened every west walk by about 10. Instead the square takes its room from its neighbours: four units of the quarry, two each of the Deep Seam, the Sump and the Overgrowth. No room moved, and the walks stay within about 3 units.
- **D12. The guildhall deepened to 12,** the barracks a building (10 × 7) in its south-east corner, its door the workshop row's whole east end (4 cells, from 3).
- **D13. The tavern player** builds the bar and keeper, then the kitchen, a cook (14:00 to 22:00) and the barrel, both kept stocked.
- **D14. The look:** `HallSprites` draws the kitchen and the brew barrel, one sprite each for both view modes; the bar keeps the tavern's counter (`Prop_Bar`, `Iso_Bar`).
- **D15. A crawler knows the outpost's beds on arrival** (found at M.3). A crawler plans sleep only to a bunk it remembers, and in its own building beside the yard nobody passed the bunkhouse's bunks. On 11 of 23 gate seeds nobody slept in one. `SessionHost.KnowTheBeds` gives every arriving crawler the residents' beds.
- **D16. A path cut short doesn't end where its walker wouldn't go** (found at M.3). A path search that gives up returns the reachable point nearest its goal; on seed 7 that was the Drowned Gallery. `BuildTravelIntentAsync` refuses a cut-short path ending where the crawler wouldn't go alone.

---

## 1. Goal
A player can tell where a crawler is and what it's doing by looking. A tavern is a building with walls, a door, a sign, tables and a bar; crawlers walk in through its door, sit at its tables and are served at its bar. Each word for a place means one thing (zone, building, venue, station, furniture, decor), and code, data and the player's words agree.

---

## 2. Design

### 2.1 The vocabulary: what each thing is, and is not

| Word | Is | Is not | Today |
| :--- | :--- | :--- | :--- |
| **Zone** | A walled region of the floor with a name, fog of war, maybe a hazard; where bounties point and the dashboard's floor list groups crawlers | A building; furniture | `SectorDefinition` (sector in code) |
| **Building** | A walled structure inside one zone: a footprint, doors, a name and sign, a floor and wall style, an interior. It hosts stations, furniture, decor and venues. Built by the player on a lot, or standing from the start (the bunkhouse) | A zone (it has no fog of its own, no hazard, no bounties); a station; a business | Missing (the tavern is a whole sector) |
| **Lot** | A building's place in a zone before it's built: its footprint, doors and size, drawn as foundations | A building | Missing (stations have sites) |
| **Station** | A fixture where a crawler works: crafts (forge, still, cooking station, brew barrel), serves (a bar), or practises (a training dummy). It has a kind (its work, recipes or service, who may work it, its cost, its art), a place and a reach, a build state, and a worker's slot and shifts | A building (no walls, no door, no name on the map); a venue (it offers no free time by itself); a business; furniture; a store of goods (it works from the stall's stock) | `StationDefinition`, `StationTable`; but `Tavern` and `DrillYard` are station kinds standing for a business and a yard (F1) |
| **Furniture** | An object crawlers use without working at it: tables, benches, chairs and stools (seats), bunks and beds, shelves | A station (no work, no worker); decor (it has a use) | Bunks are POIs; seats are invisible points in a venue |
| **Decor** | An object that only looks: lanterns and torches, banners, rugs, plants, trophies, a sign. It has a beauty | Furniture; a station | Missing (the hearth's ring and the hazards' animations are the nearest) |
| **Venue** | What a place offers for free time: its activities, seats, hours and who may come. It may belong to a building (the tavern hall's evening), to a zone (the Garden's walk, the hearth's fireside) or to a yard | A building (the Garden's walk needs no walls); a station | `VenueDefinition`, with seats of its own and the one station it needs |
| **Business** | A building whose venue and stations a staff keeps: the tavern is its hall, its bar, kitchen and barrel, its venue, its keeper and cook, its hours and menu | One station | `StationKind.Tavern` plus its venue and keeper |

**My verdict on the producer's "building/venue":** keep the two words apart. A building is the structure; a venue is the free time a place offers. Most venues worth visiting will live in buildings, but the Garden's walk and the hearth's fireside need no walls, and a building may hold work and no leisure at all (a smithy).

### 2.2 Positions (they bind this epic)
- **Buildings are map data** (Q1): a lot's footprint, doors and size are in the map; walls are rasterized into the static nav grid with the zone's walls, so nothing walkable changes at runtime. An unbuilt lot is drawn as foundations and walked through as an empty room.
- **One zone each:** a building lies wholly inside one zone; a zone holds any number; buildings never overlap; every building has a door onto its zone.
- **Stations belong to a place:** a station stands in a building or, open-air, in a zone. A building kind lists the stations it hosts.
- **Seats are furniture:** a venue's seats come from the chairs, benches and stools at its tables, so what a crawler sits on is drawn. The seated pose sits on them.
- **Venues belong to a place:** a building's venue opens while its building stands and its service station is staffed (today's "kept" tavern), within its hours.
- **Every new system is a table:** building kinds, furniture kinds, decor kinds, and the station table revised; ids never reused; names guarded by a names test, as `DeedNamesTests` does. Code asks the row, never the kind.
- **Looks are measured, not hand-tuned per place:** beauty and comfort are columns on the furniture and decor rows, and a place's beauty is computed from what stands in it.

### 2.3 Architecture and rules
- **A1. The map gains buildings.** `BuildingDefinition` (key, zone, footprint, doors, lot size, wall and floor style, sign position, the stations, furniture and decor placed in it) beside `SectorDefinition`; the builder writes its walls with the zone's. A building's state (built, its kind, its staff) lives with the workshops' state and is saved in its block.
- **A2. Where am I?** `MapDefinition.BuildingAt(position)` and the snapshot's copy answer which building a point is in, for the views ("At the Tavern"), venues and validators. Fog, hazards, charting and bounties keep reading zones.
- **A3. The station table, clarified.** A station kind's row says what work it does (craft, serve, practise), its recipes or service, who works it (an artisan's skill, a keeper, a guild member at drill) and what building kinds may host it. `Tavern` becomes the bar (its id kept: stations are saved by kind); the drill yard becomes a yard (a venue) with training dummies (stations of the practise kind).
- **A4. Furniture and decor are tables and map data.** `FurnitureTable` (its word, footprint, whether it blocks, its seats and their facing, beauty, comfort, art key) and `DecorTable` (its word, footprint, beauty, art key, a light if it glows); placements in buildings and zones. Furniture that blocks is a static obstacle in the nav grid; small decor doesn't block.
- **A5. The art follows the tables.** A row per kind in both view modes' tables; generators for walls by style (timber, stone), floors (planks, flagstones), doors, signs, furniture and decor; the art pins and renders re-recorded after a look.
- **A6. Looks reach crawlers through the life core** (Q6): a place's beauty is a thought after a spell there and a factor on the leisure score, through the motive model and the thought table; nothing reads a building's kind to decide.
- **A7. Save:** buildings' state and placed decor are saved; the format is raised once, at the milestone that adds them (PL1), and the tavern's move is a map change (a respawn rebuilds it; an old save is refused by its map fingerprint, as today).

### 2.4 Milestones

| Milestone | What the player sees | Core (engine-free simulation) | Client (KNI) | Complexity | Live scenario |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **PL0. Groundwork** | Nothing new; LIFE-1's two rough edges mended (the day log's waking line, the map card's day off) | The vocabulary in code and docs; every reader of a station kind found and listed (F1); `BuildingAt` with no buildings yet; the validators' shape | The map card's day-off line | Possibly Complex | Golden unchanged |
| **PL1. Buildings and lots** | Buildings with walls, doors and signs inside zones; empty lots as foundations | `BuildingDefinition`, the building kinds' table, lots, walls into the nav grid, doors, validators (one zone, no overlap, doors reachable, every room connected); the bunkhouse and the barracks as buildings; save format raised | Walls by style, floors, doors, signs, foundations; labels for buildings; cutaway of front walls | Very Complex (a map model, nav and the save: split in its plan) | The gate seeds' day holds with the bunkhouse and barracks as buildings; crawlers sleep in them through their doors |
| **PL2. Furniture** | Tables, benches, chairs, bunks and shelves drawn; crawlers sit on chairs | The furniture table; placements; seats from furniture (venues read them); blocking furniture in the nav grid; bunks as furniture | Furniture art in both modes; the seated pose on a seat | Possibly Complex | `AnEveningAtTheTavern`'s crawlers sit on drawn seats |
| **PL3. Stations, clarified** | The tavern hall with its bar, cooking station and brew barrel; the drill yard as a yard with dummies | The station table revised (work, service, practice; who works it; where it may stand); a building hosts several stations; the bar serves, the kitchen cooks supper, the barrel brews ale (Q4); the keeper at the bar, a cook at the kitchen | Station art for each kind; the station window lists a building's stations and their staff | Very Complex (the workshops, the economy and the tavern's move: split in its plan) | `ATavernMakesItsSupper`: on the real outpost with the tavern player, the cook cooks stew from the stall's goods, the bar serves it in the evening, and the ledger balances |
| **PL4. The tavern moves** | The tavern is a hall in a zone, with its door, sign, tables and bar; crawlers walk in through the door | The map pass (Q7): the tavern hall on a lot in a zone, the Garden beside the hub again if the producer wants it back; scenario seeds re-picked | Renders re-recorded | Possibly Complex | `AnEveningAtTheTavern` by its door: residents enter the hall, sit, are served, and leave |
| **PL5. Decor and the look of a place** | Lanterns, banners, rugs and plants; a building's look; at night, lamps glow | The decor table; placements; beauty and comfort; a place's beauty computed; its thought and its weight on leisure (Q6); the player buys decor for a building (Q5) | Decor art; a night tint over the floor with lamps' light (the outpost has a night since LIFE-1); the building window's beauty | Possibly Complex | `APleasantRoom`: a decorated tavern hall draws more evenings than a bare one on the same seed, and its guests think "A pleasant room" |
| **PL6. What the player reads** | "At the Tavern" on cards and in the dossier; the floor list shows buildings in their zones; a building window | The models: a crawler's place in words; buildings in the zone panel | Gum: cards, the dossier, the floor list, the building window | Possibly Complex | Presentation tests and renders |
| **PLG. The gate** | PLACES played through | Every scenario together with a save mid-evening; the gate seeds; the soak's bands with the tavern making its own; cost at 12, 24 and 48 crawlers | The producer's play session | Possibly Complex | `PlacesTogether`: the tavern built on a lot, staffed, decorated, cooking and serving, and its guests' thoughts, on one seed, saved and played on |

**Order:** PL0, then buildings (PL1) and furniture (PL2), so stations (PL3) have a building to stand in; the tavern moves (PL4) once its hall and stations exist; decor (PL5) and the player's words (PL6) follow, then the gate.

**The producer's looks:** PL1 (a building and a lot), PL3 and PL4 (the tavern hall), PL5 (a decorated room at night); then the play session at PLG.

**Plans (proposed, one PR each):** 1. Groundwork, buildings and furniture (PL0–PL2); 2. Stations and the tavern (PL3–PL4); 3. The look and the gate (PL5, PL6, PLG). *Since 2026-11-28:* four plans. 3 is The innkeeper's tavern (P4, P5), in one PR with plan 2, and 4 is The look and the gate. About 18–28 agent days in all.

**Plan 2's changes to this section** (its D1, default by exception): the build command for a lot, a building's saved state and the save's raise wait for the first kind built on a lot, and PLG's `PlacesTogether` reads "the tavern hall staffed", not "built on a lot". Training dummies move to plan 3, cooking and brewing as skills to LIFE-3.

**Plan 1's changes to this section** (its decisions, defaults by exception; they move to §0 as their steps land):
- **The save's raise moves to plan 2** (its D1): plan 1's buildings and lots are map data only, and the first saved building state is plan 2's build command for a lot. A7 and PL1's row read "plan 2" for the raise.
- **The barracks moves to plan 2's map pass** (its D6): the guildhall is six units deep, too shallow for a building in its half. Plan 1 makes the bunkhouse a building on its room's walls, so no wall moves, and sketches an outpost square for plan 2 (its D7, S.1). The producer chose B (S1, P3): a wider square with the tavern hall, the bunkhouse and an empty lot standing in it, drawn without perfect geometry. The guildhall's row deepens for the barracks (S2, at its default).

---

## 3. Definition of Done
Done means the places emerge in the live outpost with nothing injected (ROADMAP §1B); a scripted player acts only through typed commands.
- **Mechanism:** validators for each table (building kinds, furniture, decor, the revised stations), the map's buildings (one zone, no overlap, doors reachable, rooms connected), seats from furniture, a building's beauty, the save's round trip.
- **Live, headless:** the scenarios in §2.4's last column, and every one together at the gate (`PlacesTogether`).
- **Golden:** unchanged through PL0; every map or behaviour change re-records golden in its own commit, with the gate seeds' day held and scenario seeds re-picked where a moment moves.
- **The economy:** the ledger balances with the tavern's own cooking and brewing; the soak's `tavern` profile re-measured, its bands set by the producer.
- **The look:** each milestone's art looked at on the art review sheet before the pins are recorded; renders recorded in the pinned image.
- **Docs:** the roadmap first, then this file's status, then the focus file; `architecture_history.md`; a `docs/places-model.md` for the tables' numbers; `AGENTS.md` (recipes: a building kind, a furniture kind, a decor kind, a station kind as revised).

## 4. Acceptance checklist (delivered work only)
**Plan 1, Groundwork, buildings and furniture** (PL0–PL2, closed out 2026-11-27):
- [x] **PL0, groundwork:** the vocabulary and every reader of a station kind (`docs/places-model.md` §1–§2, F1's list); the map card's "Today: a day off." (`InspectorModel.IntentionLine`); the day log opens when the crawler got up (`CrawlerLife.WokeAt`, byte 292). Golden unchanged.
- [x] **PL1, buildings and lots** (as plan 1 scoped it, D1): buildings and lots as map data on the map's wall grid, their walls written once, `BuildingAt`, the building table, the builder's refusals and `BuildingValidator`; walls and floors by material, signs and buildings' names, in both view modes; the Dev Map's building yard; the bunkhouse, Floor 1's first building. Live: the gate seeds' day held with the bunkhouse a building.
- [x] **PL2, furniture:** the furniture table and placements (`FurnitureValidator`), bunks as furniture in the same spawn order, the tavern's seats on eight stools round two tables, a table that blocks, furniture's look in both view modes, one crawler a seat (`SeatingValidator`). Live: `AnEveningAtTheTavern`, 7,018 crawler-ticks seated at the tables over three days on seed 5, every one on its own stool, nobody ever inside a table.
- [x] **The gate:** core 423/423 with golden; client 569/569 in the pinned image; the soak 21/21; the map, the day and the cost in `docs/places-model.md` §6.

**Deferred from PL1** (to plan 2 of this epic): the save's raise with a building's state; the barracks as a building (the map pass, S2). The barracks was delivered in plan 2; the save's raise moved on with the build command for a lot (§5).

**Plan 2, Stations and the tavern hall** (PL3–PL4, closed out 2026-11-27):
- [x] **PL3, stations clarified:** a station kind's work and worker; the bar; the kitchen and its cook; the brew barrel, which works by itself; keep-stocked orders and the window's "keep"; the caravan's ale and stew as the fallback; building kinds hosting stations and the tavern hall's row. `UnworkedStationValidator`, `StationsValidator`, `TavernMenuValidator`, `BuildingValidator`.
- [x] **PL4, the tavern moves:** zones of several rectangles; Floor 1 re-laid round the outpost square (B under P3), the tavern hall, the bunkhouse and a lot in it; the guildhall 12 deep, the barracks a building. Golden re-recorded once; thirteen scenarios re-picked once.
- [x] **The DoDs, live:** `ATavernMakesItsSupper` (the cook cooks stew, the barrel brews ale, both served in the evening, the wholesale stops); `AnEveningAtTheTavern` by the hall's door (every crawler walks in through its doorway and sits on its own stool); the gate seeds' day on all 23 seeds.
- [x] **The look:** the hall's stations drawn; renders and picture pins re-recorded in the pinned image; [the look's page](https://claude.ai/artifact/1bbs7GjJmssHWidMs64gnL).
- [x] **The gate:** core 386/386 with golden; client 570/570 in the pinned image; the soak 21/21; the day as at plan 1's; no measurable cost (`docs/places-model.md` §8).

## 5. Deferred and out of scope
| Item | Where it goes |
| :--- | :--- |
| Free placement of buildings and furniture by the player, a build mode | The dev map designer (Milestone 7's tools); lots are what it would place |
| Homes: a crawler's own room, its keepsakes on a shelf | Epic LIFE-2 (keepsakes) or LIFE-3 (aspirations), on PL1's buildings |
| A smithy and an apothecary as buildings for the forge and the still | After PL3, the producer's call (Q7) |
| Cleanliness, wear and repairs of furniture | Not planned |
| Roofs | Not planned (Q3: underground) |
| The build command for a lot, a building's saved state and the save's raise (plan 2's D1) | The first building kind built on a lot: LIFE-2's homes or a smithy |
| Training dummies for the drill yard (plan 2's D1) | Plan 3 of this epic, with decor |
| Cooking and brewing as skills (plan 2's D1) | Epic LIFE-3, with artisans' careers |

## 6. Risks
| Risk | Mitigation |
| :--- | :--- |
| Walls inside zones change paths everywhere, and every scenario's moments with them | Map changes land in their own steps with golden and one re-pick round each; the validators prove every room is connected before anything moves |
| The floor runs out of room for lots | The producer's word of 2026-11-24: the map may grow past the window; the camera pans |
| In-house cooking and brewing unbalance the tavern's and the stall's economy | The caravan's wholesale stays as the fallback; the soak re-measured; the producer sets the bands (Q4) |
| Furniture that blocks crowds the tavern's doorway | Blocking is a column per furniture kind; doors validated reachable with every piece placed; the anomaly detector's day checks |
| Decor's beauty becomes a number nobody notices | It is felt as a thought with a reason the dossier shows, and measured: `APleasantRoom` must show more evenings in a decorated hall |
| Art for two view modes doubles the work | Generators and rows, as items and creatures are; isometric reuses top-down's patterns where it can |

## 7. Findings
- **F1. Station kinds stand for different things** (read while drafting, 2026-11-25). `StationKind` holds a workstation (the forge, the still), a yard (the drill yard: "no recipes and no artisan; guild members drill there") and a business (the tavern: "kept by a keeper on its shifts; no recipes; a venue for the evening"). The venue reads its station's built and kept state, and the scripted players find stations by kind (`TavernPlayer`, `GuildPlayer`, `EconomySoak`). Owner: PL0 lists every reader, PL3 revises the table [Very Complex, split]. PL0's list is in `docs/places-model.md` §2 (16 readers, each with plan 2's change).
- **F2. Seats are invisible** (Epic LIFE-1's F23). A venue's seats are points with no furniture under them; the seated pose sits on bare floor. Owner: PL2 [Possibly Complex].
- **F3. The outpost has a night but no darkness.** Since Epic LIFE-1 the outpost sleeps at night, and the header's glyph turns to a moon, but the floor is drawn as at noon. Owner: PL5, with lamps' light [Possibly Complex].
- **Carried from Epic LIFE-1's F23:** the day log's waking line uses the waking hour, not when the crawler left its bed; the map's crawler card doesn't say it's a day off. Owner: PL0 [Basic]. Resolved in plan 1's G.2 and G.3.
- **F4. Seats were shared** (found by plan 1's F.5 look, 2026-11-26). A crawler took the free seat nearest it as judged by who sat there, nobody claimed one, and its walk ended within half a unit of it, so crawlers choosing at once picked the same seat and sat bunched near it while other seats stood empty. Drawn stools made it plain (under Epic LIFE-1 it read as a group sitting close). Resolved in plan 1's F.6: a sitting spell claims its seat on arrival (one crawler a seat, as a bunk holds one sleeper) and settles on its point; `AnEveningAtTheTavern` checks every seated crawler is on its own stool.
- **F5. A zone is one rectangle** (found at plan 1's close-out, 2026-11-27, against the producer's P3). `SectorDefinition.Bounds` is a single `RectF`. Floor 1 is a grid of identical 16 × 12 rooms (the bottom row 16 × 6), and a zone's edge can't jog. Within that, P3's variety can come only from rooms and buildings of different sizes and offsets. A zone made of several rectangles would let the square, and later any room, take an irregular shape. About a dozen places read a zone's bounds (sector lookup, fog, hazard effects, the scene, facility zones, targeting, the save's fingerprint). Owner: plan 2's draft proposes how far its map pass goes, with this as an option [Possibly Complex]. **Resolved** in plan 2's M.2 (D10): a zone may be several rectangles, and the outpost square is three.
- **F6. The crafting soak's unpaid quits rose** (plan 2's C.1, 2026-11-27). On the re-laid floor a quit for want of pay came on 16 of seeds 1-40, against 13 at LIFE-1's R.10; goods on 35. The walks moved by up to 3 units, and the stall stands beside the quarry's door. `EconomySoak.CraftingUnpaidQuitShare` is proposed at 0.4, from 0.35, by exception. Owner: the producer's call on the band; the whole-loop economy (Epic 10's F14s) [Possibly Complex].
