using System.Collections.Generic;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.World;

namespace Simpiens.Core.Session.Layouts
{
    /// <summary>
    /// The Outpost Floor (Epic MAP Revision 2, §2.2; Epic PLACES plan 2, M.3; re-laid outside the Outpost Square as
    /// "The Winding Delve" in Epic PLACES plan 4): one connected floor where crawlers work, sell, eat, socialize and sleep.
    /// Every outer zone uses stepped two-part geometry, staggered doorways, asymmetric resource nodes/lairs, and carved
    /// rock spurs while leaving the Outpost Square and its buildings intact.
    ///
    ///  x: -42   -32   -26   -20   -12 -10  -1   4  8 10 15    22   28
    ///   y 29                                +-------+
    ///   y 25                                |Garden +--+
    ///   y 22                +---------------+          |
    ///   y 20                | Deep Seam     +----+--D--+-------+
    ///   y 17 +------+-------+  (hollow)     | [Hall]    | Over-+---+
    ///        | Old  |       D               |           |growth|   |
    ///   y  9 | Stair|       +----+---D------+  Square   +--+--D+---+
    ///   y  6 +gate--+       |Ore |     #    D           | Herb     |
    ///   y  3 +------+       |Quar+-+        | [lot] $ * D  Grove   +--+
    ///   y -1                +------+--------+           |    #        |
    ///   y -4                       +----D---+[Bunks]    +-------D-----+--+
    ///   y -8                +------+  Sump  |  yard  +--+ Glow     #     |
    ///   y-12                |   #  |        +-+--D---+  |  Caves         |
    ///   y-18         +------+---+--D---+      |RoadGate |      #         |
    ///   y-20         | Drowned  |      +------+----D----+--+-------------+
    ///   y-25         |  Gallery |      | Workshop  D  Guild|    |
    ///   y-30         +----------+      +-----------+  hall |[Barracks]|
    ///                                              +-------+----------+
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
        public static readonly IReadOnlyList<Vec2> YardDummies = new[] { new Vec2(10.0f, -24.8f), new Vec2(12.5f, -25.2f), new Vec2(10.8f, -27.2f) };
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
            new Vec2(-23f, 9f),   // Deep Seam - Ore Quarry
            new Vec2(-3f, 8f),    // the tavern hall's door, onto the square (Epic PLACES plan 2, M.3)
            new Vec2(15f, 6f),    // Overgrowth - Herb Grove
            new Vec2(-12f, 3f),   // Ore Quarry - Square, beside the stall
            new Vec2(8f, 1f),     // Square - Herb Grove
            new Vec2(-3f, -6f),   // the bunkhouse's door, onto the square (M.3)
            new Vec2(4f, -12f),   // Square - Road Gate: the yard inside the gate
            new Vec2(-16f, -4f),  // Ore Quarry - The Sump
            new Vec2(23f, -8f),   // Herb Grove - Glow Caves
            new Vec2(-23f, -18f), // The Sump - The Drowned Gallery (Epic 10 G5)
            new Vec2(4f, -18f),   // Road Gate - Workshop Row (Epic 10 Part 2): the lane runs on from the gate
            new Vec2(8f, -21f),   // Workshop Row - Guildhall
            new Vec2(-26f, 13f),  // Deep Seam - Old Stair (Epic 10 Part 3, K10.1)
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
            // Playable bounds encompass the L-shaped outer zones ("The Winding Delve", Epic PLACES plan 4)
            var b = new MapDefinitionBuilder("Floor1", new RectF(-42f, -32f, 70f, 62f));

            // --- Garden (x: -1..11, y: 18..29 & x: 11..15, y: 18..25) ---
            b.WallRun(new Vec2(-1f, 18f), new Vec2(-1f, 29f));
            b.WallRun(new Vec2(-1f, 29f), new Vec2(11f, 29f));
            b.WallRun(new Vec2(11f, 25f), new Vec2(11f, 29f));
            b.WallRun(new Vec2(11f, 25f), new Vec2(15f, 25f));
            b.WallRun(new Vec2(15f, 18f), new Vec2(15f, 25f));
            b.WallRun(new Vec2(10f, 18f), new Vec2(15f, 18f)); // Square-Garden door gap x: 4..10

            // --- Outpost Square north & west / east margins ---
            b.WallRun(new Vec2(-10f, 18f), new Vec2(4f, 18f));
            b.WallRun(new Vec2(-10f, 6f), new Vec2(-10f, 18f));
            b.WallRun(new Vec2(10f, 6f), new Vec2(10f, 18f));
            b.WallRun(new Vec2(-12f, 6f), new Vec2(-10f, 6f));
            b.WallRun(new Vec2(-12f, -16f), new Vec2(-12f, 0f)); // Square-Quarry door gap y: 0..6; extends south to seal Sump east wall
            b.WallRun(new Vec2(8f, 4f), new Vec2(8f, 6f));
            b.WallRun(new Vec2(8f, 6f), new Vec2(10f, 6f));
            b.WallRun(new Vec2(8f, -18f), new Vec2(8f, -2f)); // Square-HerbGrove door gap y: -2..4; seals GlowCaves west wall

            // --- Square south & Road Gate (x: -6..8, y: -18..-12) ---
            b.WallRun(new Vec2(-12f, -6f), new Vec2(-10f, -6f));
            b.WallRun(new Vec2(-10f, -12f), new Vec2(-10f, -6f));
            b.WallRun(new Vec2(-10f, -12f), new Vec2(1f, -12f)); // Square-Gate door gap x: 1..7
            b.WallRun(new Vec2(7f, -12f), new Vec2(8f, -12f));
            b.WallRun(new Vec2(-6f, -18f), new Vec2(-6f, -12f));
            b.WallRun(new Vec2(-10f, -18f), new Vec2(1f, -18f)); // Gate-Workshop door gap x: 1..7
            b.WallRun(new Vec2(7f, -18f), new Vec2(14f, -18f));

            // --- Workshop Row (x: -10..8, y: -25..-18) & Guildhall (x: 8..14, y: -29..-18 & x: 14..25, y: -30..-19) ---
            b.WallRun(new Vec2(-10f, -25f), new Vec2(-10f, -18f));
            b.WallRun(new Vec2(-10f, -25f), new Vec2(8f, -25f));
            b.WallRun(new Vec2(8f, -29f), new Vec2(8f, -24f)); // Workshop-Guildhall door gap y: -24..-18
            b.WallRun(new Vec2(8f, -29f), new Vec2(14f, -29f));
            b.WallRun(new Vec2(14f, -30f), new Vec2(14f, -29f));
            b.WallRun(new Vec2(14f, -30f), new Vec2(25f, -30f));
            b.WallRun(new Vec2(25f, -30f), new Vec2(25f, -19f));
            b.WallRun(new Vec2(14f, -19f), new Vec2(28f, -19f));
            b.WallRun(new Vec2(14f, -19f), new Vec2(14f, -18f));

            // --- Old Stair (x: -34..-26, y: 9..19 & x: -42..-34, y: 3..17) ---
            b.WallRun(new Vec2(-42f, 3f), new Vec2(-42f, 17f));
            b.WallRun(new Vec2(-42f, 17f), new Vec2(-34f, 17f));
            b.WallRun(new Vec2(-34f, 17f), new Vec2(-34f, 19f));
            b.WallRun(new Vec2(-34f, 19f), new Vec2(-26f, 19f));
            b.WallRun(new Vec2(-42f, 3f), new Vec2(-34f, 3f));
            b.WallRun(new Vec2(-34f, 3f), new Vec2(-34f, 9f));
            b.WallRun(new Vec2(-34f, 9f), new Vec2(-26f, 9f));

            // --- Deep Seam (x: -20..-10, y: 6..20 & x: -26..-20, y: 9..22) ---
            b.WallRun(new Vec2(-26f, 16f), new Vec2(-26f, 22f)); // Seam-Stair door gap y: 10..16
            b.WallRun(new Vec2(-26f, 9f), new Vec2(-26f, 10f));
            b.WallRun(new Vec2(-26f, 22f), new Vec2(-20f, 22f));
            b.WallRun(new Vec2(-20f, 20f), new Vec2(-20f, 22f));
            b.WallRun(new Vec2(-20f, 20f), new Vec2(-10f, 20f));
            b.WallRun(new Vec2(-10f, 18f), new Vec2(-10f, 20f));
            b.WallRun(new Vec2(-20f, 6f), new Vec2(-12f, 6f));   // solid boundary above Quarry P0
            b.WallRun(new Vec2(-20f, 6f), new Vec2(-20f, 9f));   // step edge between Quarry P0 and P1

            // --- Ore Quarry (x: -20..-12, y: -4..6 & x: -26..-20, y: -1..9) — door [0] gap open across x: -26..-20 on y = 9 ---
            b.WallRun(new Vec2(-26f, -1f), new Vec2(-26f, 9f));
            b.WallRun(new Vec2(-26f, -1f), new Vec2(-20f, -1f));
            b.WallRun(new Vec2(-20f, -4f), new Vec2(-20f, -1f));
            b.WallRun(new Vec2(-20f, -4f), new Vec2(-19f, -4f)); // Quarry-Sump door gap x: -19..-13
            b.WallRun(new Vec2(-13f, -4f), new Vec2(-12f, -4f));
            b.WallRun(new Vec2(-22f, -1f), new Vec2(-22f, 1f));  // natural rock spur in Ore Quarry wing

            // --- The Sump (x: -20..-12, y: -16..-4 & x: -26..-20, y: -18..-8) ---
            b.WallRun(new Vec2(-26f, -8f), new Vec2(-20f, -8f));
            b.WallRun(new Vec2(-20f, -8f), new Vec2(-20f, -4f));
            b.WallRun(new Vec2(-26f, -18f), new Vec2(-26f, -8f)); // seals Sump P1 west
            b.WallRun(new Vec2(-20f, -18f), new Vec2(-20f, -16f));
            b.WallRun(new Vec2(-20f, -16f), new Vec2(-12f, -16f)); // south of Sump P0

            // --- The Drowned Gallery (x: -26..-14, y: -24..-18 & x: -32..-26, y: -25..-18) — door [9] gap open across x: -26..-20 on y = -18 ---
            b.WallRun(new Vec2(-32f, -18f), new Vec2(-26f, -18f));
            b.WallRun(new Vec2(-20f, -18f), new Vec2(-14f, -18f));
            b.WallRun(new Vec2(-32f, -25f), new Vec2(-32f, -18f));
            b.WallRun(new Vec2(-32f, -25f), new Vec2(-26f, -25f));
            b.WallRun(new Vec2(-26f, -25f), new Vec2(-26f, -24f));
            b.WallRun(new Vec2(-26f, -24f), new Vec2(-14f, -24f));
            b.WallRun(new Vec2(-14f, -24f), new Vec2(-14f, -18f));

            // --- Overgrowth (x: 10..22, y: 6..18 & x: 22..28, y: 8..21) ---
            b.WallRun(new Vec2(10f, 18f), new Vec2(22f, 18f));
            b.WallRun(new Vec2(22f, 18f), new Vec2(22f, 21f));
            b.WallRun(new Vec2(22f, 21f), new Vec2(28f, 21f));
            b.WallRun(new Vec2(28f, 8f), new Vec2(28f, 21f));
            b.WallRun(new Vec2(22f, 8f), new Vec2(28f, 8f));
            b.WallRun(new Vec2(22f, 6f), new Vec2(22f, 8f));
            b.WallRun(new Vec2(18f, 6f), new Vec2(22f, 6f));   // Overgrowth-Grove door gap x: 12..18
            b.WallRun(new Vec2(10f, 6f), new Vec2(12f, 6f));

            // --- Herb Grove (x: 8..19, y: -6..6 & x: 19..26, y: -8..4) ---
            b.WallRun(new Vec2(19f, 4f), new Vec2(19f, 6f));
            b.WallRun(new Vec2(19f, 4f), new Vec2(26f, 4f));
            b.WallRun(new Vec2(26f, -8f), new Vec2(26f, 4f));
            b.WallRun(new Vec2(8f, -6f), new Vec2(19f, -6f));   // solid boundary above Glow Caves P0
            b.WallRun(new Vec2(19f, -8f), new Vec2(19f, -6f));  // step edge between Glow Caves P0 and Grove P1
            b.WallRun(new Vec2(19f, -8f), new Vec2(20f, -8f));  // Grove-Caves door gap x: 20..26
            b.WallRun(new Vec2(21f, 2f), new Vec2(21f, 4f));    // natural rock spur in Herb Grove wing

            // --- Glow Caves (x: 8..19, y: -16..-6 & x: 19..28, y: -19..-8) ---
            b.WallRun(new Vec2(26f, -8f), new Vec2(28f, -8f));
            b.WallRun(new Vec2(28f, -19f), new Vec2(28f, -8f));
            b.WallRun(new Vec2(8f, -16f), new Vec2(19f, -16f));
            b.WallRun(new Vec2(19f, -19f), new Vec2(19f, -16f));
            b.WallRun(new Vec2(22f, -19f), new Vec2(22f, -17f)); // natural rock spur in Glow Caves wing

            // --- Solid rock filling every exterior void inside PlayableBounds (-42..28, -32..30) ---
            b.Wall(new RectF(-42f, 17f, 8f, 13f));
            b.Wall(new RectF(-34f, 19f, 8f, 11f));
            b.Wall(new RectF(-26f, 22f, 6f, 8f));
            b.Wall(new RectF(-20f, 20f, 10f, 10f));
            b.Wall(new RectF(-10f, 18f, 9f, 12f));
            b.Wall(new RectF(-1f, 29f, 16f, 1f));
            b.Wall(new RectF(11f, 25f, 17f, 5f));
            b.Wall(new RectF(15f, 21f, 13f, 4f));
            b.Wall(new RectF(15f, 18f, 7f, 3f));
            b.Wall(new RectF(19f, 4f, 3f, 2f));
            b.Wall(new RectF(22f, 4f, 4f, 4f));
            b.Wall(new RectF(26f, -8f, 2f, 16f));
            b.Wall(new RectF(25f, -32f, 3f, 13f));
            b.Wall(new RectF(-42f, -32f, 10f, 35f));
            b.Wall(new RectF(-34f, -32f, 2f, 41f));
            b.Wall(new RectF(-32f, -18f, 6f, 27f));
            b.Wall(new RectF(-32f, -32f, 6f, 7f));
            b.Wall(new RectF(-26f, -8f, 6f, 7f));
            b.Wall(new RectF(-26f, -32f, 6f, 8f));
            b.Wall(new RectF(-20f, -18f, 8f, 2f));
            b.Wall(new RectF(-20f, -32f, 6f, 8f));
            b.Wall(new RectF(-14f, -32f, 4f, 14f));
            b.Wall(new RectF(-12f, -18f, 2f, 12f));
            b.Wall(new RectF(-10f, -18f, 4f, 6f));
            b.Wall(new RectF(-10f, -32f, 18f, 7f));
            b.Wall(new RectF(8f, -18f, 6f, 2f));
            b.Wall(new RectF(14f, -19f, 5f, 3f));
            b.Wall(new RectF(8f, -32f, 6f, 3f));
            b.Wall(new RectF(14f, -32f, 11f, 2f));

            // --- Sectors (13 stepped zones; rectangles meet on wall centre lines; no overlaps) ---
            b.Sector(SquareSectorId, "Outpost Square", "The outpost's square: the stall, the common hearth, the tavern hall and the bunkhouse, round an open yard.",
                new[] { new RectF(-12f, -6f, 20f, 12f), new RectF(-10f, 6f, 20f, 12f), new RectF(-10f, -12f, 18f, 6f) }, new Vec2(-2f, 0.5f), 1f);
            b.Sector(GardenSectorId, "Garden", "Ration plots that regrow between harvests: the outpost's baseline food.",
                new[] { new RectF(-1f, 18f, 12f, 11f), new RectF(11f, 18f, 4f, 7f) });
            b.Sector(OreQuarrySectorId, "Ore Quarry", "Worked iron veins stepping northwest of the square.",
                new[] { new RectF(-20f, -4f, 8f, 10f), new RectF(-26f, -1f, 6f, 10f) });
            b.Sector(HerbGroveSectorId, "Herb Grove", "Medicinal herb patches winding east of the square.",
                new[] { new RectF(8f, -6f, 11f, 12f), new RectF(19f, -8f, 7f, 12f) });
            b.Sector(DeepSeamSectorId, "Deep Seam", "Uncharted rich iron seams beyond the quarry.",
                new[] { new RectF(-20f, 6f, 10f, 14f), new RectF(-26f, 9f, 6f, 13f) }, new Vec2(-18f, 12f), 1f, startsExplored: false);
            b.Sector(OvergrowthSectorId, "Overgrowth", "Uncharted overgrown ruins curling beyond the grove, thick with herbs.",
                new[] { new RectF(10f, 6f, 12f, 12f), new RectF(22f, 8f, 6f, 13f) }, new Vec2(15f, 11f), 1f, startsExplored: false);
            b.Sector(RoadGateSectorId, "Road Gate", "Where the road meets the outpost; crawlers arrive here.",
                new RectF(-6f, -18f, 14f, 6f));
            b.Sector(SumpSectorId, "The Sump", "A flooded pit under the quarry. Its foul air sickens whoever lingers; glowstone crusts its walls.",
                new[] { new RectF(-20f, -16f, 8f, 12f), new RectF(-26f, -18f, 6f, 10f) }, hazard: SumpHazard);
            b.Sector(GlowCavesSectorId, "Glow Caves", "Stepped crystal caverns under the grove, lit by glowstone. Loose rock falls on whoever stays.",
                new[] { new RectF(8f, -16f, 11f, 10f), new RectF(19f, -19f, 9f, 11f) }, hazard: GlowCavesHazard);
            b.Sector(DrownedGallerySectorId, "The Drowned Gallery", "A long flooded drift below the Sump. Too dangerous to go alone; a rich glowstone seam rewards a party.",
                new[] { new RectF(-26f, -24f, 12f, 6f), new RectF(-32f, -25f, 6f, 7f) }, hazard: DrownedGalleryHazard);
            b.Sector(WorkshopRowSectorId, "Workshop Row", "Plots for a forge and a still, where trusted hands turn the stall's salvage into tools, gear and draughts.",
                new RectF(-10f, -25f, 18f, 7f), facility: true);
            b.Sector(GuildhallSectorId, "Guildhall", "The guild's own hall past the workshop row: its barracks, where members sleep, and a yard by the door.",
                new[] { new RectF(14f, -30f, 11f, 11f), new RectF(8f, -29f, 6f, 11f) }, facility: true);
            b.Sector(OldStairSectorId, "The Old Stair", "A bent ancient stairwell at the floor's west edge, sealed by a great gate. Spinners web its approach, and something of stone keeps the gate.",
                new[] { new RectF(-34f, 9f, 8f, 10f), new RectF(-42f, 3f, 8f, 14f) }, new Vec2(-27.8f, 13.5f), 1.5f, startsExplored: false);

            // --- The zones' grounds (Epic PLACES plan 4, L.1) ---
            b.Ground(SquareSectorId, GroundKind.Worked)
             .Ground(GardenSectorId, GroundKind.Garden)
             .Ground(OreQuarrySectorId, GroundKind.Rubble, density: 135)
             .Ground(DeepSeamSectorId, GroundKind.Rubble, density: 70)
             .Ground(HerbGroveSectorId, GroundKind.Overgrown)
             .Ground(OvergrowthSectorId, GroundKind.Overgrown, density: 150)
             .Ground(RoadGateSectorId, GroundKind.Dirt)
             .Ground(SumpSectorId, GroundKind.Damp)
             .Ground(GlowCavesSectorId, GroundKind.Crystal)
             .Ground(DrownedGallerySectorId, GroundKind.Damp, density: 60)
             .Ground(WorkshopRowSectorId, GroundKind.Worked, density: 140)
             .Ground(GuildhallSectorId, GroundKind.Worked, density: 70)
             .Ground(OldStairSectorId, GroundKind.Ancient);

            // --- The square: the stall and the hearth in the open, east of the bunkhouse ---
            b.Poi(Stall, PoiKind.Stall, new Vec2(-6f, 2.5f), 3.0f);
            b.Poi(Hearth, PoiKind.Hearth, new Vec2(1.5f, -2.5f), 3.0f);

            // --- The buildings ---
            b.Building(TavernHall, Simpiens.Simulation.Places.BuildingKind.TavernHall, TavernHallFootprint, Doors[1]);
            b.Building(BunkhouseBuilding, Simpiens.Simulation.Places.BuildingKind.Bunkhouse, new RectF(-10f, -12f, 11f, 6f), Doors[5]);
            b.Lot(SquareLot, new RectF(-12f, -6f, 6f, 6f), new Vec2(-6f, -3f));
            b.Building(Barracks, Simpiens.Simulation.Places.BuildingKind.Barracks, new RectF(15f, -30f, 10f, 7f), new Vec2(19f, -23f));

            // --- The bunkhouse's bunks ---
            for (int i = 0; i < BunkCount; i++)
            {
                b.Furniture($"bunk.{i + 1}", Simpiens.Simulation.Places.FurnitureKind.Bunk, new Vec2(-8.5f + (i % 6) * 1.5f, i < 6 ? -8.5f : -10.5f));
            }

            // --- The barracks' bunks ---
            for (int i = 0; i < GuildBunkCount; i++)
            {
                b.Furniture($"barracks.{i + 1}", Simpiens.Simulation.Places.FurnitureKind.GuildBunk, new Vec2(17f + (i % 4) * 1.5f, i < 4 ? -25.5f : -27.5f));
            }

            // --- The trade caravan's way in ---
            b.CaravanRoute(new Vec2(4f, -16.5f), Doors[6], new Vec2(5f, 0f), new Vec2(-3.5f, 2f));

            // --- Workshop row ---
            b.Station(Forge, StationKind.Forge, new Vec2(-5f, -21f), StationRadius);
            b.Station(Still, StationKind.Still, new Vec2(-1f, -21f), StationRadius);

            // --- The guildhall's yard ---
            b.Station(DrillYard, StationKind.DrillYard, new Vec2(11.5f, -26f), StationRadius);

            // --- The tavern hall's stations ---
            b.Station(Bar, StationKind.Bar, new Vec2(1.5f, 10.5f), StationRadius);
            b.Station(Kitchen, StationKind.Kitchen, new Vec2(1.5f, 16.3f), StationRadius);
            b.Station(BrewBarrel, StationKind.BrewBarrel, new Vec2(-8.3f, 16.3f), StationRadius);

            // --- The guildhall yard's dummies (after the tavern's stations so saved indices stay aligned) ---
            for (int i = 0; i < YardDummies.Count; i++) b.Station(YardDummy(i), StationKind.TrainingDummy, YardDummies[i], DummyRadius);

            // --- Venues ---
            b.Venue(HearthVenue, new Vec2(1.5f, -2.5f), 3f, null, new[] { Simpiens.Simulation.Life.Activity.Fireside });
            b.Venue(StallVenue, new Vec2(-6f, 2.5f), 3f, new[] { new Vec2(-8f, 3.8f), new Vec2(-6.7f, 4.2f), new Vec2(-5.3f, 4.2f), new Vec2(-4f, 3.8f) },
                new[] { Simpiens.Simulation.Life.Activity.Browse });
            b.Venue(GardenVenue, new Vec2(6f, 23.5f), 6f,
                new[] { new Vec2(0.5f, 20f), new Vec2(1f, 27f), new Vec2(6f, 27.5f), new Vec2(9.5f, 26f), new Vec2(13f, 23f), new Vec2(11f, 19.5f) },
                new[] { Simpiens.Simulation.Life.Activity.Walk });
            b.Venue(YardVenue, new Vec2(11.5f, -26f), 2.5f, new[] { YardDummies[0], YardDummies[1], YardDummies[2] },
                new[] { Simpiens.Simulation.Life.Activity.Spar }, access: VenueAccess.GuildMembers, station: DrillYard);

            for (int t = 0; t < TavernTables.Count; t++) b.Furniture($"tavern.table.{t + 1}", Simpiens.Simulation.Places.FurnitureKind.Table, TavernTables[t]);
            var stools = new string[TavernStools.Count];
            for (int s = 0; s < TavernStools.Count; s++)
            {
                stools[s] = TavernStool(s);
                b.Furniture(stools[s], Simpiens.Simulation.Places.FurnitureKind.Stool, TavernStools[s]);
            }
            b.Venue(TavernVenue, new Vec2(-4f, 13f), 5f, null,
                new[] { Simpiens.Simulation.Life.Activity.Ale, Simpiens.Simulation.Life.Activity.Supper, Simpiens.Simulation.Life.Activity.Dice },
                station: Bar, seatedOn: stools);

            // --- Decor slots ---
            b.DecorSlot("tavern.decor.door", TavernHall, DecorPlace.Wall, new Vec2(-6.7f, 8.9f), DecorKind.Lantern);
            b.DecorSlot("tavern.decor.rug", TavernHall, DecorPlace.Floor, new Vec2(-4.1f, 13.1f), DecorKind.Rug);
            b.DecorSlot("tavern.decor.north", TavernHall, DecorPlace.Wall, new Vec2(-4.6f, 17.1f), DecorKind.Banner);
            b.DecorSlot("tavern.decor.west", TavernHall, DecorPlace.Wall, new Vec2(-9.1f, 13.4f));
            b.DecorSlot("tavern.decor.corner", TavernHall, DecorPlace.Corner, new Vec2(-9f, 9f));
            b.DecorSlot("tavern.decor.east", TavernHall, DecorPlace.Wall, new Vec2(2.1f, 13.6f));
            b.DecorSlot("bunkhouse.decor.door", BunkhouseBuilding, DecorPlace.Wall, new Vec2(-7.4f, -6.9f), DecorKind.Lantern);
            b.DecorSlot("bunkhouse.decor.west", BunkhouseBuilding, DecorPlace.Wall, new Vec2(-9.1f, -9.3f));
            b.DecorSlot("bunkhouse.decor.corner", BunkhouseBuilding, DecorPlace.Corner, new Vec2(0f, -11f));
            b.DecorSlot("barracks.decor.east", Barracks, DecorPlace.Wall, new Vec2(24.1f, -27.4f), DecorKind.Banner);
            b.DecorSlot("barracks.decor.corner", Barracks, DecorPlace.Corner, new Vec2(16f, -29f));

            // --- Road Gate spawn points ---
            for (int i = 0; i < SpawnPointCount; i++)
            {
                b.Poi($"gate.spawn.{i + 1}", PoiKind.SpawnPoint, new Vec2(-4f + (i % 6) * 1.8f, i < 6 ? -14f : -16f));
            }

            // --- Resources: asymmetric plots/veins matching the stepped rooms ---
            b.Node("garden.1", new Vec2(2f, 23f), ItemType.Ration, FoodPlotYield, FoodRegrowTicks);
            b.Node("garden.2", new Vec2(4.5f, 21f), ItemType.Ration, FoodPlotYield, FoodRegrowTicks);
            b.Node("garden.3", new Vec2(8f, 21.5f), ItemType.Ration, FoodPlotYield, FoodRegrowTicks);
            b.Node("garden.4", new Vec2(12.5f, 21.5f), ItemType.Ration, FoodPlotYield, FoodRegrowTicks);
            b.Node("quarry.1", new Vec2(-23.5f, 3.5f), ItemType.IronOre, 3, OreRegrowTicks);
            b.Node("quarry.2", new Vec2(-18.5f, -1.5f), ItemType.IronOre, 3, OreRegrowTicks);
            b.Node("quarry.3", new Vec2(-14.5f, 3.0f), ItemType.IronOre, 3, OreRegrowTicks);
            b.Node("grove.1", new Vec2(12f, 2.5f), ItemType.MedicinalHerb, 3, HerbRegrowTicks);
            b.Node("grove.2", new Vec2(17.5f, -2.0f), ItemType.MedicinalHerb, 3, HerbRegrowTicks);
            b.Node("grove.3", new Vec2(23.5f, 1.0f), ItemType.MedicinalHerb, 3, HerbRegrowTicks);

            // --- Resources: frontier sectors ---
            b.Node("seam.1", new Vec2(-13f, 15f), ItemType.IronOre, 6, OreRegrowTicks);
            b.Node("seam.2", new Vec2(-22.5f, 11.5f), ItemType.IronOre, 6, OreRegrowTicks);
            b.Node("seam.3", new Vec2(-22.5f, 19.5f), ItemType.IronOre, 6, OreRegrowTicks);
            b.Node("overgrowth.1", new Vec2(13f, 14.5f), ItemType.MedicinalHerb, 6, HerbRegrowTicks);
            b.Node("overgrowth.2", new Vec2(18f, 9.5f), ItemType.MedicinalHerb, 6, HerbRegrowTicks);
            b.Node("overgrowth.3", new Vec2(24.5f, 14f), ItemType.MedicinalHerb, 6, HerbRegrowTicks);

            // --- Resources: hazard sectors ---
            b.Node("sump.1", new Vec2(-14.5f, -7.5f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node("sump.2", new Vec2(-23.5f, -11.5f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node("sump.3", new Vec2(-16f, -13.5f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node("caves.1", new Vec2(24.5f, -11.5f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node("caves.2", new Vec2(11f, -10.5f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node("caves.3", new Vec2(25.0f, -16.5f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node(GallerySeam, new Vec2(-29.5f, -21.5f), ItemType.Glowstone, GallerySeamYield, GlowstoneRegrowTicks);

            // --- Lairs & descent gate ---
            b.Lair(RatWarren, Simpiens.Simulation.Creatures.CreatureKind.BurrowRat, new Vec2(24.5f, 17.5f), boss: Simpiens.Simulation.Creatures.CreatureKind.Matriarch);
            b.Lair(BeetleHollow, Simpiens.Simulation.Creatures.CreatureKind.StoneBeetle, new Vec2(-14.5f, 17.5f));
            b.Lair(SpinnerWeb, Simpiens.Simulation.Creatures.CreatureKind.CaveSpinner, new Vec2(-37f, 11.5f));
            b.Lair(GateLair, Simpiens.Simulation.Creatures.CreatureKind.Gatekeeper, new Vec2(-38.5f, 6.5f), guardsGate: true);
            b.Poi(DescentGate, PoiKind.DescentGate, new Vec2(-40.5f, 6.5f), 1.5f);

            // --- Labels ---
            b.Label("Outpost Square", new Vec2(0f, 4.6f), new Rgba(0.95f, 0.85f, 0.4f));
            b.Label("Garden", new Vec2(5f, 27.6f), new Rgba(0.45f, 0.9f, 0.45f));
            b.Label("Ore Quarry", new Vec2(-17f, 4.6f), new Rgba(0.95f, 0.55f, 0.2f));
            b.Label("Herb Grove", new Vec2(14.5f, 4.6f), new Rgba(0.45f, 0.9f, 0.8f));
            b.Label("Deep Seam", new Vec2(-17f, 18.4f), new Rgba(0.8f, 0.5f, 0.3f));
            b.Label("Overgrowth", new Vec2(16f, 16.4f), new Rgba(0.35f, 0.75f, 0.6f));
            b.Label("Road Gate", new Vec2(0.5f, -13.4f), new Rgba(0.8f, 0.8f, 0.8f));
            b.Label("The Sump", new Vec2(-17f, -5.6f), new Rgba(0.65f, 0.7f, 0.35f));
            b.Label("Glow Caves", new Vec2(14.5f, -7.4f), new Rgba(0.55f, 0.85f, 1f));
            b.Label("The Drowned Gallery", new Vec2(-20f, -19.4f), new Rgba(0.35f, 0.6f, 0.8f));
            b.Label("Workshop Row", new Vec2(-2f, -19.4f), new Rgba(0.95f, 0.7f, 0.45f));
            b.Label("Guildhall", new Vec2(14.5f, -21.4f), new Rgba(0.75f, 0.65f, 0.95f));
            b.Label("The Old Stair", new Vec2(-31.5f, 17.4f), new Rgba(0.7f, 0.62f, 0.55f));

            // --- Set pieces ---
            b.Landmark("landmark.well", LandmarkKind.Well, new Vec2(1.5f, 4.5f));
            b.Landmark("landmark.barrow", LandmarkKind.Wheelbarrow, new Vec2(8.5f, 25.5f));
            b.Landmark("landmark.cart", LandmarkKind.MineCart, new Vec2(-24.5f, 1.5f));
            b.Landmark("landmark.shoring", LandmarkKind.CollapsedTimber, new Vec2(-18.5f, 14.5f));
            b.Landmark("landmark.stump", LandmarkKind.MossyStump, new Vec2(10.5f, -4.5f));
            b.Landmark("landmark.pillar", LandmarkKind.RuinPillar, new Vec2(20.5f, 15.5f));
            b.Landmark("landmark.waystone", LandmarkKind.Waystone, new Vec2(-4.5f, -15.0f));
            b.Landmark("landmark.grate", LandmarkKind.DrainGrate, new Vec2(-24.5f, -9.5f));
            b.Landmark("landmark.spire", LandmarkKind.CrystalSpire, new Vec2(10.5f, -13.5f));
            b.Landmark("landmark.sunken-pillar", LandmarkKind.RuinPillar, new Vec2(-16.5f, -21.5f), flip: true);
            b.Landmark("landmark.lumber", LandmarkKind.TimberStack, new Vec2(1.5f, -23.0f));
            b.Landmark("landmark.rack", LandmarkKind.WeaponRack, new Vec2(22.5f, -21.0f));
            b.Landmark("landmark.statue", LandmarkKind.FallenStatue, new Vec2(-30.5f, 15.5f));

            more?.Invoke(b);
            return b.Build();
        }
    }
}
