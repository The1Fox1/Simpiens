using System.Collections.Generic;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.World;

namespace Simpiens.Core.Session.Layouts
{
    /// <summary>
    /// The Outpost Floor (Epic MAP Revision 2, §2.2): one connected floor where crawlers work, sell, eat, socialize
    /// and sleep. Near work sectors start explored; the two frontier sectors start shrouded, sit behind the near
    /// sectors, and hold richer nodes. Re-laid round the Outpost Square (Epic PLACES plan 2, M.3, D11: B, drawn without
    /// perfect geometry, the producer's P3): the hub, the tavern's room and the bunkhouse's became one zone of three
    /// rectangles, the tavern hall, the bunkhouse and an empty lot standing in it. The square took its room from its
    /// neighbours where they had some to spare (four from the Ore Quarry, two each from the Deep Seam, the Sump and the
    /// Overgrowth), so no room moved; the guildhall deepened for the barracks (S2).
    ///
    ///  x: -40      -24    -12-10   -1  4  8 10 13   24
    ///   y 29                         +-------+          the Garden, off-centre over the square's north-east,
    ///                                |Garden |          reached from the square by its own door
    ///   y 18   +----------+--------+-----D--+---------+
    ///          |Old Stair D Deep   |[Hall]   |Overgr. |  the tavern hall in the square's north-west, the way to
    ///   y  6   +-gate-----+--D--+--+  Square +-+--D----+  the Garden east of it
    ///          |  (rock)  | Ore D[lot] $   * D  Herb   |  the stall ($) and the hearth (*) in the open; the lot
    ///   y -6   |          +--D--+-+[Bunks]  +---D-----+  in the west, the bunkhouse in the south
    ///          |          | The Sump|   yard |  Glow   |
    ///   y-12   |          |         +-+--D---+  Caves  |
    ///          |          |           |RoadGate|        |
    ///   y-18   |          +---D-------+---D----+--------+
    ///          |          | Drowned   |Workshop D  Guild |  the guildhall 12 deep, the barracks in its east
    ///   y-24   +----------+-Gallery---+--Row---+  hall  |
    ///   y-30                                   +--------+
    ///
    /// Wall centre lines sit on whole units; every doorway leaves at least 3 walkable cells after body inflation.
    /// </summary>
    public static class Floor1Layout
    {
        /// <summary>The Outpost Square (Epic PLACES plan 2, M.3, D11): the hub, the tavern's room and the bunkhouse's, one zone of three rectangles. Its id is the hub's.</summary>
        public const byte SquareSectorId = 1;
        // 2, the Bunkhouse's room, and 15, the Tavern's, are retired: the square took them (Epic PLACES plan 2, M.3)
        public const byte GardenSectorId = 3;
        public const byte OreQuarrySectorId = 4;
        public const byte HerbGroveSectorId = 5;
        public const byte DeepSeamSectorId = 6;
        public const byte OvergrowthSectorId = 7;
        public const byte RoadGateSectorId = 8;
        public const byte SumpSectorId = 9;
        public const byte GlowCavesSectorId = 10;
        public const byte DrownedGallerySectorId = 11;
        public const byte WorkshopRowSectorId = 12;
        public const byte GuildhallSectorId = 13;
        public const byte OldStairSectorId = 14;

        /// <summary>
        /// The hazard sectors' danger (Epic 10 G2): health lost per second by a crawler standing in them. On the 24-hour day
        /// (Epic 10 Part 2, T3.2a) a quarter of Part 1's figures, since ventures last game hours: the Sump about 32 health a
        /// game hour, the Glow Caves 42.
        /// </summary>
        public static readonly SectorHazard SumpHazard = new SectorHazard(HazardKind.FoulAir, 0.75f);
        public static readonly SectorHazard GlowCavesHazard = new SectorHazard(HazardKind.FallingRock, 1f);

        /// <summary>1.5 health a second, 0.75 with gear: past the 1 a second a crawler braves alone (Vitality.LoneHazardLimit), so only an expedition goes (Epic 10 G5, D11).</summary>
        public static readonly SectorHazard DrownedGalleryHazard = new SectorHazard(HazardKind.Flooding, 1.5f);

        /// <summary>The Gallery's one rich glowstone seam (D11), at its far west end: a party crosses the flood to reach it.</summary>
        public const string GallerySeam = "gallery.seam";

        /// <summary>The burrow rats' warren in the Overgrowth (Epic 10 Part 3, K2.1), headed by the Matriarch (K10.2a).</summary>
        public const string RatWarren = "lair.warren";
        /// <summary>The stone beetles' hollow in the Deep Seam (K2.1).</summary>
        public const string BeetleHollow = "lair.hollow";
        /// <summary>The cave spinners' web on the Old Stair's approach (Epic 10 Part 3, K10.1).</summary>
        public const string SpinnerWeb = "lair.web";
        /// <summary>The Gatekeeper's place before the sealed gate (K10.1): it guards the gate, charted with its sector.</summary>
        public const string GateLair = "lair.gate";
        /// <summary>The sealed descent gate in the Old Stair's west wall (K10.1, Q13).</summary>
        public const string DescentGate = "oldstair.gate";
        public const int GallerySeamYield = 4;
        public const uint GlowstoneRegrowTicks = 6000; // ten minutes: rare (Epic 10 G2)

        /// <summary>
        /// The Garden (review §3.3 D6): 4 plots of 4 rations, regrowing in 300 ticks. On the 24-hour day crawlers buy nine
        /// meals in ten at the stall, and regrowing in 1 or 12 game hours made no difference (Epic 10 Part 2, T4.2, D26),
        /// so the Garden stays the quick fallback it was.
        /// </summary>
        public const uint FoodRegrowTicks = 300;
        public const int FoodPlotYield = 4;
        public const uint HerbRegrowTicks = 600;
        public const uint OreRegrowTicks = 900;

        public const string Stall = "hub.stall";
        public const string Hearth = "hub.hearth";

        /// <summary>Where the forge and the still may be built (Epic 10 Part 2, Q2, Q10): the workshop row's west half, clear of the lane.</summary>
        public const string Forge = "workshop.forge";
        public const string Still = "workshop.still";
        /// <summary>The guildhall's drill yard (Epic 11, S3.4, D10): in the hall's west half, inside the door.</summary>
        public const string DrillYard = "guildhall.yard";

        /// <summary>The training dummies standing in the guildhall's yard (Epic PLACES plan 4, Y.1, D8), their venue's seats.</summary>
        public const float DummyRadius = 1.0f;
        public static readonly IReadOnlyList<Vec2> YardDummies = new[] { new Vec2(10.0f, -24.8f), new Vec2(12.7f, -25.2f), new Vec2(10.5f, -27.8f) };
        public static string YardDummy(int index) => $"guildhall.dummy.{index + 1}";

        /// <summary>The tavern hall's stations (Epic PLACES plan 2, T.2, T.4, T.5): the bar, the kitchen, the brew barrel.</summary>
        public const string Bar = "tavern.bar", Kitchen = "tavern.kitchen", BrewBarrel = "tavern.barrel";

        /// <summary>The venues' keys (Epic LIFE-1 plan 2, L2.3, D13): where free time goes.</summary>
        public const string HearthVenue = "venue.hearth", StallVenue = "venue.stall", GardenVenue = "venue.garden", YardVenue = "venue.yard", TavernVenue = "venue.tavern";

        /// <summary>The buildings (Epic PLACES plan 1, B.5; plan 2, M.3): the tavern hall, the bunkhouse and the barracks; the square's empty lot.</summary>
        public const string TavernHall = "tavern.hall", BunkhouseBuilding = "bunkhouse.building", Barracks = "guildhall.barracks", SquareLot = "square.lot";

        /// <summary>The tavern hall's footprint (M.3): in the square's north-west, against its walls.</summary>
        public static readonly RectF TavernHallFootprint = new RectF(-10f, 8f, 13f, 10f);

        /// <summary>
        /// The tavern's furniture (Epic PLACES plan 1, F.3, D14; in the hall since plan 2's M.3): two tables, not in a line (P3), each with
        /// four stools round it (west, east, south, north), its seats the venue's in that order. A table blocks (F.4, D15), written into
        /// the nav grid as a wall is, so it takes the 3 x 3 cells round it: its stools stand 1.8 out, on the first open cells. Written
        /// out, not added to their tables' centres (a float sum can round an ulp the other way).
        /// </summary>
        public static readonly IReadOnlyList<Vec2> TavernTables = new[] { new Vec2(-6.5f, 11.5f), new Vec2(-1.5f, 14.5f) };

        public static readonly IReadOnlyList<Vec2> TavernStools = new[]
        {
            new Vec2(-8.3f, 11.5f), new Vec2(-4.7f, 11.5f), new Vec2(-6.5f, 9.7f), new Vec2(-6.5f, 13.3f),
            new Vec2(-3.3f, 14.5f), new Vec2(0.3f, 14.5f), new Vec2(-1.5f, 12.7f), new Vec2(-1.5f, 16.3f),
        };

        /// <summary>The tavern's stools' keys, its seats' order.</summary>
        public static string TavernStool(int stool) => $"tavern.stool.{stool + 1}";

        public const float StationRadius = 1.5f;
        public const int SpawnPointCount = 12;

        /// <summary>A bunk per resident (Epic 10 Part 2, T2.3, D21): on the 24-hour day a sleeper holds its bunk about 8 hours.</summary>
        public const int BunkCount = 12;

        /// <summary>The guild's barracks (Epic 10 Part 2, W5.2, D62): a bunk kept for each of its eight members, by D21's reckoning.</summary>
        public const int GuildBunkCount = 8;

        /// <summary>Doorway centres (on wall centre lines), the buildings' main doors among them. Validators and scenarios read doors from here.</summary>
        public static readonly IReadOnlyList<Vec2> Doors = new[]
        {
            new Vec2(-16f, 6f),   // Deep Seam - Ore Quarry
            new Vec2(-3f, 8f),    // the tavern hall's door, onto the square (Epic PLACES plan 2, M.3; the tavern room's until then)
            new Vec2(16f, 6f),    // Overgrowth - Herb Grove
            new Vec2(-12f, 3f),   // Ore Quarry - Square, beside the stall
            new Vec2(8f, 3f),     // Square - Herb Grove
            new Vec2(-3f, -6f),   // the bunkhouse's door, onto the square (M.3; the hub's door into its room until then)
            new Vec2(4f, -12f),   // Square - Road Gate: the yard inside the gate
            new Vec2(-16f, -6f),  // Ore Quarry - The Sump
            new Vec2(16f, -6f),   // Herb Grove - Glow Caves
            new Vec2(-16f, -18f), // The Sump - The Drowned Gallery (Epic 10 G5)
            new Vec2(4f, -18f),   // Road Gate - Workshop Row (Epic 10 Part 2): the lane runs on from the gate
            new Vec2(8f, -21f),   // Workshop Row - Guildhall: the row's whole east end (M.3, D12; three cells wide until then)
            new Vec2(-24f, 9f),   // Deep Seam - Old Stair (Epic 10 Part 3, K10.1): low in the Deep Seam's west wall, clear of the hollow's reach
            new Vec2(7f, 18f),    // Square - Garden (M.3): at the end of the way past the hall
        };

        public static Vec2 HubBunkhouseDoor => Doors[5];

        private static MapDefinition _definition;

        /// <summary>Built once; definitions are immutable.</summary>
        public static MapDefinition Definition => _definition ??= Build();

        /// <summary>Tests only: the floor with <paramref name="more"/> added (a lair the floor doesn't have yet: K8.3's spinners).</summary>
        internal static MapDefinition BuildWith(System.Action<MapDefinitionBuilder> more) => Build(more);

        private static MapDefinition Build(System.Action<MapDefinitionBuilder> more = null)
        {
            // The floor grew west for the Old Stair (Epic 10 Part 3, K10.1), north for the Garden (Epic LIFE-1 plan 2, T.2), and south for
            // the guildhall (Epic PLACES plan 2, M.3): it may grow past what a window shows whole (the producer, 2026-11-24); the camera
            // frames it at 1:1 and pans
            var b = new MapDefinitionBuilder("Floor1", new RectF(-40f, -30f, 64f, 60f));

            // --- The top line, y = 18: the Old Stair's and the Deep Seam's tops, the square's north wall with the Garden's door (x 4..10),
            // the Overgrowth's top ---
            b.WallRun(new Vec2(-40f, 18f), new Vec2(4f, 18f));
            b.WallRun(new Vec2(10f, 18f), new Vec2(24f, 18f));
            // The Garden (M.3): off-centre over the square's north-east, a room of its own; beside it the north strip is rock
            b.WallRun(new Vec2(-1f, 18f), new Vec2(-1f, 29f));
            b.WallRun(new Vec2(13f, 18f), new Vec2(13f, 29f));
            b.WallRun(new Vec2(-1f, 29f), new Vec2(13f, 29f));
            b.Wall(new RectF(-40f, 18f, 39f, 12f));
            b.Wall(new RectF(13f, 18f, 11f, 12f));
            b.Wall(new RectF(-1f, 29f, 14f, 1f));

            // --- The Old Stair (Epic 10 Part 3, K10.1): at the floor's west edge, its one door low in the Deep Seam's west wall (y 6..12),
            // out of the beetle hollow's reach; below it, solid rock ---
            b.WallRun(new Vec2(-24f, -24f), new Vec2(-24f, 6f));
            b.WallRun(new Vec2(-24f, 12f), new Vec2(-24f, 17f));
            b.WallRun(new Vec2(-40f, 6f), new Vec2(-24f, 6f));
            b.WallRun(new Vec2(-40f, 6f), new Vec2(-40f, 17f));
            b.Wall(new RectF(-40f, -30f, 16f, 36f));

            // --- y = 6: the Deep Seam over the Ore Quarry (door x -19..-13) and over the square's west end (x -12..-10); the Herb Grove under
            // the square's north-east corner (x 8..10) and under the Overgrowth (door x 13..19) ---
            b.WallRun(new Vec2(-24f, 6f), new Vec2(-19f, 6f));
            b.WallRun(new Vec2(-13f, 6f), new Vec2(-10f, 6f));
            b.WallRun(new Vec2(8f, 6f), new Vec2(13f, 6f));
            b.WallRun(new Vec2(19f, 6f), new Vec2(24f, 6f));
            // The square's north part between the Deep Seam (x -10) and the Overgrowth (x 10): no doors to the frontier
            b.WallRun(new Vec2(-10f, 6f), new Vec2(-10f, 18f));
            b.WallRun(new Vec2(10f, 6f), new Vec2(10f, 18f));
            // Its middle part: the Ore Quarry's door (y 0..6), beside the stall, and the Herb Grove's (y 0..6)
            b.WallRun(new Vec2(-12f, -6f), new Vec2(-12f, 0f));
            b.WallRun(new Vec2(8f, -6f), new Vec2(8f, 0f));

            // --- y = -6: the Ore Quarry over the Sump (door x -19..-13), and the Sump under the square's west end (x -12..-10); the Herb
            // Grove over the Glow Caves (door x 13..19). Between x -10 and 8 the square runs on south: the line is open, but for the
            // bunkhouse's and the lot's walls ---
            b.WallRun(new Vec2(-24f, -6f), new Vec2(-19f, -6f));
            b.WallRun(new Vec2(-13f, -6f), new Vec2(-10f, -6f));
            b.WallRun(new Vec2(8f, -6f), new Vec2(13f, -6f));
            b.WallRun(new Vec2(19f, -6f), new Vec2(24f, -6f));

            // --- The square's south part, the yard inside the Road Gate (y -12..-6), the Sump on its west, the Glow Caves on its east; the
            // Road Gate below it, its door in line with the lane ---
            b.WallRun(new Vec2(-10f, -18f), new Vec2(-10f, -6f));
            b.WallRun(new Vec2(8f, -18f), new Vec2(8f, -6f));
            b.WallRun(new Vec2(-10f, -12f), new Vec2(1f, -12f));
            b.WallRun(new Vec2(7f, -12f), new Vec2(8f, -12f));
            b.WallRun(new Vec2(-8f, -18f), new Vec2(-8f, -12f));
            b.Wall(new RectF(-10f, -18f, 2f, 6f));

            // --- y = -18: the Sump over the Drowned Gallery (door x -19..-13); the Road Gate over the workshop row (door x 1..7, the lane);
            // the Glow Caves over the guildhall, solid: the guildhall is reached only through the workshop row, never through a hazard ---
            b.WallRun(new Vec2(-24f, -18f), new Vec2(-19f, -18f));
            b.WallRun(new Vec2(-13f, -18f), new Vec2(1f, -18f));
            b.WallRun(new Vec2(7f, -18f), new Vec2(24f, -18f));

            // --- The bottom rows: the Drowned Gallery and the workshop row, 6 deep (y -24..-18); the guildhall 12 deep (y -30..-18, S2), open
            // to the workshop row along the row's whole east end; rock under the row and the Gallery ---
            b.WallRun(new Vec2(-8f, -24f), new Vec2(-8f, -18f));
            b.WallRun(new Vec2(-24f, -24f), new Vec2(8f, -24f));
            b.WallRun(new Vec2(8f, -30f), new Vec2(8f, -24f));
            b.WallRun(new Vec2(8f, -30f), new Vec2(24f, -30f));
            b.WallRun(new Vec2(24f, -30f), new Vec2(24f, 17f));
            b.Wall(new RectF(-24f, -30f, 32f, 6f));

            // --- Sectors (rectangles meet on wall centre lines; no overlaps) ---
            // The Outpost Square (M.3, D11): its middle part first, the old hub taking four units of the quarry; its north part, the tavern's
            // quarter, two of the Deep Seam's and two of the Overgrowth's; its south part, the yard inside the gate, two of the Sump's. Its
            // travel target is the open ground between the stall and the hearth
            b.Sector(SquareSectorId, "Outpost Square", "The outpost's square: the stall, the common hearth, the tavern hall and the bunkhouse, round an open yard.",
                new[] { new RectF(-12f, -6f, 20f, 12f), new RectF(-10f, 6f, 20f, 12f), new RectF(-10f, -12f, 18f, 6f) }, new Vec2(-2f, 0.5f), 1f);
            b.Sector(GardenSectorId, "Garden", "Ration plots that regrow between harvests: the outpost's baseline food.",
                new RectF(-1f, 18f, 14f, 11f)); // off-centre over the square's north-east since Epic PLACES plan 2's M.3
            b.Sector(OreQuarrySectorId, "Ore Quarry", "Worked iron veins a short walk west of the square.",
                new RectF(-24f, -6f, 12f, 12f));
            b.Sector(HerbGroveSectorId, "Herb Grove", "Medicinal herb patches a short walk east of the square.",
                new RectF(8f, -6f, 16f, 12f));
            b.Sector(DeepSeamSectorId, "Deep Seam", "Uncharted rich iron seams beyond the quarry.",
                new RectF(-24f, 6f, 14f, 12f), new Vec2(-16f, 12f), 1f, startsExplored: false); // its travel target where it was: two units narrower, its centre moved toward the hollow (M.3)
            b.Sector(OvergrowthSectorId, "Overgrowth", "Uncharted overgrown ruins beyond the grove, thick with herbs.",
                new RectF(10f, 6f, 14f, 12f), new Vec2(16f, 12f), 1f, startsExplored: false); // likewise: its centre moved into the warren's reach (M.3)
            b.Sector(RoadGateSectorId, "Road Gate", "Where the road meets the outpost; crawlers arrive here.",
                new RectF(-8f, -18f, 16f, 6f));
            b.Sector(SumpSectorId, "The Sump", "A flooded pit under the quarry. Its foul air sickens whoever lingers; glowstone crusts its walls.",
                new RectF(-24f, -18f, 14f, 12f), hazard: SumpHazard);
            b.Sector(GlowCavesSectorId, "Glow Caves", "Unstable caves under the grove, lit by glowstone. Loose rock falls on whoever stays.",
                new RectF(8f, -18f, 16f, 12f), hazard: GlowCavesHazard);
            b.Sector(DrownedGallerySectorId, "The Drowned Gallery", "A flooded gallery below the Sump, its air thick with water. Too dangerous to go alone; a rich glowstone seam rewards a party.",
                new RectF(-24f, -24f, 16f, 6f), hazard: DrownedGalleryHazard);
            b.Sector(WorkshopRowSectorId, "Workshop Row", "Plots for a forge and a still, where trusted hands turn the stall's salvage into tools, gear and draughts.",
                new RectF(-8f, -24f, 16f, 6f), facility: true);
            b.Sector(GuildhallSectorId, "Guildhall", "The guild's own hall past the workshop row: its barracks, where members sleep, and a yard by the door.",
                new RectF(8f, -30f, 16f, 12f), facility: true);
            // The Old Stair (Epic 10 Part 3, K10.1, Q13): at the floor's west edge, reached through the Deep Seam, uncharted at the
            // start; its survey point inside the door, out of the web's reach and sight
            b.Sector(OldStairSectorId, "The Old Stair", "An ancient stairwell at the floor's edge, sealed by a great gate. Spinners web its approach, and something of stone keeps the gate.",
                new RectF(-40f, 6f, 16f, 12f), new Vec2(-26.5f, 9f), 1.5f, startsExplored: false); // a radius, so the anchor is the scouts' target (K10.6: the centre lies in the web's reach)

            // --- The zones' grounds (Epic PLACES plan 4, L.1): what the client dresses each floor as, its scatter in percent of its kind's ---
            b.Ground(SquareSectorId, GroundKind.Worked)
             .Ground(GardenSectorId, GroundKind.Garden)
             .Ground(OreQuarrySectorId, GroundKind.Rubble)
             .Ground(DeepSeamSectorId, GroundKind.Rubble, density: 70) // darker and sparser, past the worked veins
             .Ground(HerbGroveSectorId, GroundKind.Overgrown)
             .Ground(OvergrowthSectorId, GroundKind.Overgrown, density: 150) // thick with it
             .Ground(RoadGateSectorId, GroundKind.Dirt)
             .Ground(SumpSectorId, GroundKind.Damp)
             .Ground(GlowCavesSectorId, GroundKind.Crystal)
             .Ground(DrownedGallerySectorId, GroundKind.Damp, density: 60) // flooded: little lies above the water
             .Ground(WorkshopRowSectorId, GroundKind.Worked, density: 140) // offcuts and slag by the plots
             .Ground(GuildhallSectorId, GroundKind.Worked, density: 70) // swept
             .Ground(OldStairSectorId, GroundKind.Ancient);

            // --- The square: the stall and the hearth in the open, east of the bunkhouse ---
            b.Poi(Stall, PoiKind.Stall, new Vec2(-6f, 2.5f), 3.0f);
            b.Poi(Hearth, PoiKind.Hearth, new Vec2(1.5f, -2.5f), 3.0f);

            // --- The buildings (Epic PLACES plan 2, M.3, D9, D11, D12; P3): no two of a size, set back unevenly, their doors off-centre.
            // The tavern hall against the square's north-west walls, its door on its south side; the bunkhouse in the yard's south-west
            // corner, its door on its north side, where the old bunkhouse stood; the empty lot in the square's west corner against it,
            // its door facing the stall; the barracks in the guildhall's south-east corner, its door facing the yard ---
            b.Building(TavernHall, Simpiens.Simulation.Places.BuildingKind.TavernHall, TavernHallFootprint, Doors[1]);
            b.Building(BunkhouseBuilding, Simpiens.Simulation.Places.BuildingKind.Bunkhouse, new RectF(-10f, -12f, 11f, 6f), Doors[5]);
            b.Lot(SquareLot, new RectF(-12f, -6f, 6f, 6f), new Vec2(-6f, -3f));
            b.Building(Barracks, Simpiens.Simulation.Places.BuildingKind.Barracks, new RectF(14f, -30f, 10f, 7f), new Vec2(18f, -23f));

            // --- The bunkhouse's bunks (furniture since Epic PLACES plan 1, F.2, D13): two rows of six, 1.5 apart, the walkable strip along
            // the door's wall kept free (a sleeper lies in its bunk for hours: Epic 10 Part 2, T4.2) and an aisle between the rows ---
            for (int i = 0; i < BunkCount; i++)
            {
                b.Furniture($"bunk.{i + 1}", Simpiens.Simulation.Places.FurnitureKind.Bunk, new Vec2(-8.5f + (i % 6) * 1.5f, i < 6 ? -8.5f : -10.5f));
            }

            // --- The barracks: two rows of four, laid out as the bunkhouse is, a bunk kept for each member (Epic 10 Part 2, W5.2, D62) ---
            for (int i = 0; i < GuildBunkCount; i++)
            {
                b.Furniture($"barracks.{i + 1}", Simpiens.Simulation.Places.FurnitureKind.GuildBunk, new Vec2(16f + (i % 4) * 1.5f, i < 4 ? -25.5f : -27.5f));
            }

            // --- The trade caravan's way in (Epic 10 Part 2, the stretch, D70): from the Road Gate's south end up the lane, through the
            // gate's door, across the yard to the stall's east side; out the same way ---
            b.CaravanRoute(new Vec2(4f, -16.5f), Doors[6], new Vec2(5f, 0f), new Vec2(-3.5f, 2f));

            // --- Workshop row: where the forge and the still may be built (Epic 10 Part 2), west of the lane ---
            b.Station(Forge, StationKind.Forge, new Vec2(-5f, -21f), StationRadius);
            b.Station(Still, StationKind.Still, new Vec2(-1f, -21f), StationRadius);

            // --- The guildhall's yard (Epic 11, S3.4, D10): a drill yard may be built there, inside the hall's door, west of the barracks ---
            b.Station(DrillYard, StationKind.DrillYard, new Vec2(11.5f, -26f), StationRadius);

            // --- The tavern hall's stations (Epic PLACES plan 2, D9): the bar on its east side, the kitchen in its north-east corner, the brew
            // barrel in its north-west ---
            b.Station(Bar, StationKind.Bar, new Vec2(1.5f, 10.5f), StationRadius);
            b.Station(Kitchen, StationKind.Kitchen, new Vec2(1.5f, 16.3f), StationRadius);
            b.Station(BrewBarrel, StationKind.BrewBarrel, new Vec2(-8.3f, 16.3f), StationRadius);

            // --- The guildhall yard's training dummies (Epic PLACES plan 4, Y.1, D8): appended after the first six stations so existing indices hold ---
            for (int i = 0; i < YardDummies.Count; i++) b.Station(YardDummy(i), StationKind.TrainingDummy, YardDummies[i], DummyRadius);

            // --- Venues (Epic LIFE-1 plan 2, L2.3, D13): where free time goes, what each offers, its seats. The hearth's fireside is
            // GatherAtAnchor's; Recreate takes the rest. Open at all hours (D26), the yard while the drill yard stands, for the guild's
            // members ---
            b.Venue(HearthVenue, new Vec2(1.5f, -2.5f), 3f, null, new[] { Simpiens.Simulation.Life.Activity.Fireside });
            b.Venue(StallVenue, new Vec2(-6f, 2.5f), 3f, new[] { new Vec2(-8f, 3.8f), new Vec2(-6.7f, 4.2f), new Vec2(-5.3f, 4.2f), new Vec2(-4f, 3.8f) },
                new[] { Simpiens.Simulation.Life.Activity.Browse }); // browsed from the north: the lot's wall is close on its south
            b.Venue(GardenVenue, new Vec2(6f, 24f), 6f,
                new[] { new Vec2(0.5f, 20f), new Vec2(1f, 27f), new Vec2(6f, 27.5f), new Vec2(11f, 27f), new Vec2(11.5f, 20.5f), new Vec2(9.5f, 19.5f) },
                new[] { Simpiens.Simulation.Life.Activity.Walk });
            b.Venue(YardVenue, new Vec2(11.5f, -26f), 2.5f, new[] { YardDummies[0], YardDummies[1], YardDummies[2] },
                new[] { Simpiens.Simulation.Life.Activity.Spar }, access: VenueAccess.GuildMembers, station: DrillYard);
            // The tavern (in its hall since M.3): two tables of four; open while its bar stands and its keeper is at it on shift. Its seats
            // are its stools (Epic PLACES plan 1, F.3, D14)
            for (int t = 0; t < TavernTables.Count; t++) b.Furniture($"tavern.table.{t + 1}", Simpiens.Simulation.Places.FurnitureKind.Table, TavernTables[t]);
            var stools = new string[TavernStools.Count];
            for (int s = 0; s < TavernStools.Count; s++)
            {
                stools[s] = TavernStool(s);
                b.Furniture(stools[s], Simpiens.Simulation.Places.FurnitureKind.Stool, TavernStools[s]);
            }
            b.Venue(TavernVenue, new Vec2(-4f, 13f), 5f, null, // round its stools and their seats' reach (F.4): company counts within it
                new[] { Simpiens.Simulation.Life.Activity.Ale, Simpiens.Simulation.Life.Activity.Supper, Simpiens.Simulation.Life.Activity.Dice },
                station: Bar, seatedOn: stools);

            // --- Decor slots (Epic PLACES plan 4, E.2, D3; P3): a few pieces in place from the start, the rest for the player to fill. Set
            // in from the walls by uneven steps, none in a door's way. The tavern hall: a lantern on the south wall west of its door, a rug
            // between its tables, a banner on its north wall; its west and east walls and its south-west corner empty. The bunkhouse: a
            // lantern on its north wall west of its door; its west wall and south-east corner empty. The barracks: the guild's banner on
            // its east wall; its south-west corner empty ---
            b.DecorSlot("tavern.decor.door", TavernHall, DecorPlace.Wall, new Vec2(-6.7f, 8.9f), DecorKind.Lantern);
            b.DecorSlot("tavern.decor.rug", TavernHall, DecorPlace.Floor, new Vec2(-4.1f, 13.1f), DecorKind.Rug);
            b.DecorSlot("tavern.decor.north", TavernHall, DecorPlace.Wall, new Vec2(-4.6f, 17.1f), DecorKind.Banner);
            b.DecorSlot("tavern.decor.west", TavernHall, DecorPlace.Wall, new Vec2(-9.1f, 13.4f));
            b.DecorSlot("tavern.decor.corner", TavernHall, DecorPlace.Corner, new Vec2(-9f, 9f));
            b.DecorSlot("tavern.decor.east", TavernHall, DecorPlace.Wall, new Vec2(2.1f, 13.6f));
            b.DecorSlot("bunkhouse.decor.door", BunkhouseBuilding, DecorPlace.Wall, new Vec2(-7.4f, -6.9f), DecorKind.Lantern);
            b.DecorSlot("bunkhouse.decor.west", BunkhouseBuilding, DecorPlace.Wall, new Vec2(-9.1f, -9.3f));
            b.DecorSlot("bunkhouse.decor.corner", BunkhouseBuilding, DecorPlace.Corner, new Vec2(0f, -11f));
            b.DecorSlot("barracks.decor.east", Barracks, DecorPlace.Wall, new Vec2(23.1f, -27.4f), DecorKind.Banner);
            b.DecorSlot("barracks.decor.corner", Barracks, DecorPlace.Corner, new Vec2(15f, -29f));

            // --- Road Gate spawn points: two rows of six ---
            for (int i = 0; i < SpawnPointCount; i++)
            {
                b.Poi($"gate.spawn.{i + 1}", PoiKind.SpawnPoint, new Vec2(-5f + (i % 6) * 2f, i < 6 ? -14f : -16f));
            }

            // --- Resources: near sectors (explored); the Garden's plots strewn, not in a row ---
            b.Node("garden.1", new Vec2(2f, 23f), ItemType.Ration, FoodPlotYield, FoodRegrowTicks);
            b.Node("garden.2", new Vec2(4.5f, 21f), ItemType.Ration, FoodPlotYield, FoodRegrowTicks);
            b.Node("garden.3", new Vec2(8f, 21.5f), ItemType.Ration, FoodPlotYield, FoodRegrowTicks);
            b.Node("garden.4", new Vec2(10.5f, 24.5f), ItemType.Ration, FoodPlotYield, FoodRegrowTicks);
            b.Node("quarry.1", new Vec2(-20f, 2f), ItemType.IronOre, 3, OreRegrowTicks);
            b.Node("quarry.2", new Vec2(-16f, -2f), ItemType.IronOre, 3, OreRegrowTicks);
            b.Node("quarry.3", new Vec2(-14.5f, 2.5f), ItemType.IronOre, 3, OreRegrowTicks); // in from the wall the square took (M.3)
            b.Node("grove.1", new Vec2(12f, 2f), ItemType.MedicinalHerb, 3, HerbRegrowTicks);
            b.Node("grove.2", new Vec2(16f, -2f), ItemType.MedicinalHerb, 3, HerbRegrowTicks);
            b.Node("grove.3", new Vec2(20f, 2f), ItemType.MedicinalHerb, 3, HerbRegrowTicks);
            // --- Resources: frontier sectors (shrouded, richer) ---
            b.Node("seam.1", new Vec2(-20f, 14f), ItemType.IronOre, 6, OreRegrowTicks);
            b.Node("seam.2", new Vec2(-16f, 10f), ItemType.IronOre, 6, OreRegrowTicks);
            b.Node("seam.3", new Vec2(-12f, 14f), ItemType.IronOre, 6, OreRegrowTicks);
            b.Node("overgrowth.1", new Vec2(12f, 14f), ItemType.MedicinalHerb, 6, HerbRegrowTicks);
            b.Node("overgrowth.2", new Vec2(16f, 10f), ItemType.MedicinalHerb, 6, HerbRegrowTicks);
            b.Node("overgrowth.3", new Vec2(20f, 14f), ItemType.MedicinalHerb, 6, HerbRegrowTicks);
            // --- Resources: hazard sectors (Epic 10 G2): the rare salvage, for whoever dares ---
            b.Node("sump.1", new Vec2(-20f, -10f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node("sump.2", new Vec2(-13f, -14f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node("sump.3", new Vec2(-20f, -15f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node("caves.1", new Vec2(20f, -10f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node("caves.2", new Vec2(13f, -14f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node("caves.3", new Vec2(20f, -15f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node(GallerySeam, new Vec2(-21f, -21f), ItemType.Glowstone, GallerySeamYield, GlowstoneRegrowTicks); // only an expedition works it (D11)

            // --- Lairs (Epic 10 Part 3, K2.1; Q5): rats in the Overgrowth, beetles in the Deep Seam, each in its far corner, in sight of one
            // node (overgrowth.3, seam.1) and out of reach of the other two ---
            b.Lair(RatWarren, Simpiens.Simulation.Creatures.CreatureKind.BurrowRat, new Vec2(21f, 16f), boss: Simpiens.Simulation.Creatures.CreatureKind.Matriarch); // the Matriarch heads it (K10.2a, Q13)
            b.Lair(BeetleHollow, Simpiens.Simulation.Creatures.CreatureKind.StoneBeetle, new Vec2(-21f, 16f));
            // The Old Stair (K10.1): the spinners' web on the approach, whose reach the way from the door to the gate crosses (the survey
            // point stays 9 from its heart, out of its reach and sight); the Gatekeeper before the gate, which it guards: charted with the
            // sector, and emptied for good it breaches the gate (Q13)
            b.Lair(SpinnerWeb, Simpiens.Simulation.Creatures.CreatureKind.CaveSpinner, new Vec2(-34f, 14f));
            b.Lair(GateLair, Simpiens.Simulation.Creatures.CreatureKind.Gatekeeper, new Vec2(-37f, 9.5f), guardsGate: true);
            b.Poi(DescentGate, PoiKind.DescentGate, new Vec2(-39f, 9.5f), 1.5f); // inside the room, so its fog hides the gate until it is charted (K10.5c)

            // --- Labels (zone names near each zone's top edge; the buildings are named by their signs) ---
            b.Label("Outpost Square", new Vec2(0f, 4.6f), new Rgba(0.95f, 0.85f, 0.4f));
            b.Label("Garden", new Vec2(6f, 27.6f), new Rgba(0.45f, 0.9f, 0.45f));
            b.Label("Ore Quarry", new Vec2(-18f, 4.6f), new Rgba(0.95f, 0.55f, 0.2f));
            b.Label("Herb Grove", new Vec2(16f, 4.6f), new Rgba(0.45f, 0.9f, 0.8f));
            b.Label("Deep Seam", new Vec2(-17f, 16.6f), new Rgba(0.8f, 0.5f, 0.3f));
            b.Label("Overgrowth", new Vec2(17f, 16.6f), new Rgba(0.35f, 0.75f, 0.6f));
            b.Label("Road Gate", new Vec2(0f, -13.4f), new Rgba(0.8f, 0.8f, 0.8f));
            b.Label("The Sump", new Vec2(-17f, -7.4f), new Rgba(0.65f, 0.7f, 0.35f));
            b.Label("Glow Caves", new Vec2(16f, -7.4f), new Rgba(0.55f, 0.85f, 1f));
            b.Label("The Drowned Gallery", new Vec2(-16f, -19.4f), new Rgba(0.35f, 0.6f, 0.8f));
            b.Label("Workshop Row", new Vec2(-3f, -19.4f), new Rgba(0.95f, 0.7f, 0.45f));
            b.Label("Guildhall", new Vec2(13f, -19.4f), new Rgba(0.75f, 0.65f, 0.95f));
            b.Label("The Old Stair", new Vec2(-32f, 16.6f), new Rgba(0.7f, 0.62f, 0.55f));

            // --- Set pieces (Epic PLACES plan 4, L.7): non-blocking landmarks off the clear mask, one per zone ---
            b.Landmark("landmark.well", LandmarkKind.Well, new Vec2(1.5f, 4.5f));
            b.Landmark("landmark.barrow", LandmarkKind.Wheelbarrow, new Vec2(8.5f, 25.5f));
            b.Landmark("landmark.cart", LandmarkKind.MineCart, new Vec2(-21.5f, -3.5f));
            b.Landmark("landmark.shoring", LandmarkKind.CollapsedTimber, new Vec2(-12.5f, 8.5f));
            b.Landmark("landmark.stump", LandmarkKind.MossyStump, new Vec2(21.0f, -3.5f));
            b.Landmark("landmark.pillar", LandmarkKind.RuinPillar, new Vec2(21.0f, 8.5f));
            b.Landmark("landmark.waystone", LandmarkKind.Waystone, new Vec2(-6.5f, -15.0f));
            b.Landmark("landmark.grate", LandmarkKind.DrainGrate, new Vec2(-12.5f, -9.5f));
            b.Landmark("landmark.spire", LandmarkKind.CrystalSpire, new Vec2(11.0f, -9.5f));
            b.Landmark("landmark.sunken-pillar", LandmarkKind.RuinPillar, new Vec2(-11.5f, -21.0f), flip: true);
            b.Landmark("landmark.lumber", LandmarkKind.TimberStack, new Vec2(1.5f, -22.5f));
            b.Landmark("landmark.rack", LandmarkKind.WeaponRack, new Vec2(20.5f, -20.5f));
            b.Landmark("landmark.statue", LandmarkKind.FallenStatue, new Vec2(-28.0f, 15.0f));

            more?.Invoke(b);
            return b.Build();
        }
    }
}
