using System.Collections.Generic;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.World;

namespace Simpiens.Core.Session.Layouts
{
    /// <summary>
    /// Floor 2: The Sunken Galleries (Epic 12, D2.4, Q1, Q5).
    /// Winding-Delve multi-part layout with mirrored east-west macro flow: the Deep Sanctum and Warden of the Deep stand at
    /// the far east edge, Biting Chill zones guard Tier-2 Darkstone Ore / Pale Moss / Glowstone seams, and free food in the
    /// Fungal Terrace is intentionally scarcer (2 plots, yield 3, slower regrowth) than on Floor 1.
    /// </summary>
    public static class Floor2Layout
    {
        public const byte PlazaSectorId = 1;
        public const byte FungalTerraceSectorId = 3;
        public const byte DarkstoneRiftSectorId = 4;
        public const byte PaleConservatorySectorId = 5;
        public const byte ObsidianVeinSectorId = 6;
        public const byte CryptCatacombsSectorId = 7;
        public const byte DeepRampSectorId = 8;
        public const byte FrostCisternSectorId = 9;
        public const byte GlacialChasmSectorId = 10;
        public const byte AbyssalVaultSectorId = 11;
        public const byte WorkshopAlcoveSectorId = 12;
        public const byte GuildVaultSectorId = 13;
        public const byte DeepSanctumSectorId = 14;

        // Biting Chill hazards (Epic 12, D2.1, Q5): countered by Warm Cloak (ChillResistance +0.75)
        public static readonly SectorHazard FrostCisternHazard = new SectorHazard(HazardKind.BitingChill, 1.1f);
        public static readonly SectorHazard GlacialChasmHazard = new SectorHazard(HazardKind.BitingChill, 1.3f);
        public static readonly SectorHazard AbyssalVaultHazard = new SectorHazard(HazardKind.BitingChill, 1.7f);

        public const string Stall = "hub.stall";
        public const string Hearth = "hub.hearth";
        public const string Forge = "workshop.forge";
        public const string Still = "workshop.still";
        public const string DrillYard = "guildhall.yard";
        public const string Bar = "tavern.bar";
        public const string Kitchen = "tavern.kitchen";
        public const string BrewBarrel = "tavern.barrel";
        public const string TavernHall = "tavern.hall";
        public const string BunkhouseBuilding = "bunkhouse.building";
        public const string Barracks = "guildhall.barracks";
        public const string SquareLot = "square.lot";
        public const string HearthVenue = "venue.hearth";
        public const string StallVenue = "venue.stall";
        public const string GardenVenue = "venue.garden";
        public const string YardVenue = "venue.yard";
        public const string TavernVenue = "venue.tavern";
        public const string VaultSeam = "vault.seam";
        public const string StalkerCrypt = "lair.crypt";
        public const string GolemVein = "lair.vein";
        public const string SanctumGuard = "lair.sanctum-guard";
        public const string GateLair = "lair.gate";
        public const string DescentGate = "sanctum.gate";

        public const uint FoodRegrowTicks = 600; // scarcer & slower than Floor 1 (300t)
        public const int FoodPlotYield = 3;      // lower yield than Floor 1 (4)
        public const uint MossRegrowTicks = 700;
        public const uint DarkstoneRegrowTicks = 1000;
        public const uint GlowstoneRegrowTicks = 6000;
        public const int VaultSeamYield = 4;

        public const float StationRadius = 1.5f;
        public const float DummyRadius = 1.0f;
        public const int SpawnPointCount = 12;
        public const int BunkCount = 12;
        public const int GuildBunkCount = 8;

        // Horizontal mirror helper keeping Floor 2 geometrically watertight with distinct east-west progression
        private static Vec2 MP(float x, float y) => new Vec2(-x, y);
        private static RectF MR(float x, float y, float w, float h) => new RectF(-x - w, y, w, h);

        public static readonly IReadOnlyList<Vec2> YardDummies = new[]
        {
            MP(10.0f, -24.8f), MP(12.5f, -25.2f), MP(10.8f, -27.2f)
        };
        public static string YardDummy(int index) => $"guildhall.dummy.{index + 1}";

        public static readonly RectF TavernHallFootprint = MR(-10f, 8f, 13f, 10f);
        public static readonly IReadOnlyList<Vec2> TavernTables = new[] { MP(-6.5f, 11.5f), MP(-1.5f, 14.5f) };
        public static readonly IReadOnlyList<Vec2> TavernStools = new[]
        {
            MP(-8.3f, 11.5f), MP(-4.7f, 11.5f), MP(-6.5f, 9.7f), MP(-6.5f, 13.3f),
            MP(-3.3f, 14.5f), MP(0.3f, 14.5f), MP(-1.5f, 12.7f), MP(-1.5f, 16.3f),
        };
        public static string TavernStool(int stool) => $"tavern.stool.{stool + 1}";

        public static readonly IReadOnlyList<Vec2> Doors = new[]
        {
            MP(-23f, 9f),
            MP(-3f, 8f),
            MP(15f, 6f),
            MP(-12f, 3f),
            MP(8f, 1f),
            MP(-3f, -6f),
            MP(4f, -12f),
            MP(-16f, -4f),
            MP(23f, -8f),
            MP(-23f, -18f),
            MP(4f, -18f),
            MP(8f, -21f),
            MP(-26f, 13f),
            MP(7f, 18f),
        };

        private static MapDefinition _definition;
        public static MapDefinition Definition => _definition ??= Build();

        private static MapDefinition Build()
        {
            var b = new MapDefinitionBuilder("Floor2", new RectF(-28f, -32f, 70f, 62f));

            void WallRunM(float x1, float y1, float x2, float y2) => b.WallRun(MP(x1, y1), MP(x2, y2));
            void WallM(float x, float y, float w, float h) => b.Wall(MR(x, y, w, h));

            // --- Fungal Terrace (north) ---
            WallRunM(-1f, 18f, -1f, 29f);
            WallRunM(-1f, 29f, 11f, 29f);
            WallRunM(11f, 25f, 11f, 29f);
            WallRunM(11f, 25f, 15f, 25f);
            WallRunM(15f, 18f, 15f, 25f);
            WallRunM(10f, 18f, 15f, 18f);

            // --- Sunken Plaza margins ---
            WallRunM(-10f, 18f, 4f, 18f);
            WallRunM(-10f, 6f, -10f, 18f);
            WallRunM(10f, 6f, 10f, 18f);
            WallRunM(-12f, 6f, -10f, 6f);
            WallRunM(-12f, -16f, -12f, 0f);
            WallRunM(8f, 4f, 8f, 6f);
            WallRunM(8f, 6f, 10f, 6f);
            WallRunM(8f, -18f, 8f, -2f);

            // --- Plaza south & Deep Ramp ---
            WallRunM(-12f, -6f, -10f, -6f);
            WallRunM(-10f, -12f, -10f, -6f);
            WallRunM(-10f, -12f, 1f, -12f);
            WallRunM(7f, -12f, 8f, -12f);
            WallRunM(-6f, -18f, -6f, -12f);
            WallRunM(-10f, -18f, 1f, -18f);
            WallRunM(7f, -18f, 14f, -18f);

            // --- Workshop Alcove & Guild Vault ---
            WallRunM(-10f, -25f, -10f, -18f);
            WallRunM(-10f, -25f, 8f, -25f);
            WallRunM(8f, -29f, 8f, -24f);
            WallRunM(8f, -29f, 14f, -29f);
            WallRunM(14f, -30f, 14f, -29f);
            WallRunM(14f, -30f, 25f, -30f);
            WallRunM(25f, -30f, 25f, -19f);
            WallRunM(14f, -19f, 28f, -19f);
            WallRunM(14f, -19f, 14f, -18f);

            // --- The Deep Sanctum (far east) ---
            WallRunM(-42f, 3f, -42f, 17f);
            WallRunM(-42f, 17f, -34f, 17f);
            WallRunM(-34f, 17f, -34f, 19f);
            WallRunM(-34f, 19f, -26f, 19f);
            WallRunM(-42f, 3f, -34f, 3f);
            WallRunM(-34f, 3f, -34f, 9f);
            WallRunM(-34f, 9f, -26f, 9f);

            // --- Obsidian Vein (north-east) ---
            WallRunM(-26f, 16f, -26f, 22f);
            WallRunM(-26f, 9f, -26f, 10f);
            WallRunM(-26f, 22f, -20f, 22f);
            WallRunM(-20f, 20f, -20f, 22f);
            WallRunM(-20f, 20f, -10f, 20f);
            WallRunM(-10f, 18f, -10f, 20f);
            WallRunM(-20f, 6f, -12f, 6f);
            WallRunM(-20f, 6f, -20f, 9f);

            // --- Darkstone Rift (east of plaza) ---
            WallRunM(-26f, -1f, -26f, 9f);
            WallRunM(-26f, -1f, -20f, -1f);
            WallRunM(-20f, -4f, -20f, -1f);
            WallRunM(-20f, -4f, -19f, -4f);
            WallRunM(-13f, -4f, -12f, -4f);
            WallRunM(-22f, -1f, -22f, 1f);

            // --- Frost Cistern (south-east, BitingChill) ---
            WallRunM(-26f, -8f, -20f, -8f);
            WallRunM(-20f, -8f, -20f, -4f);
            WallRunM(-26f, -18f, -26f, -8f);
            WallRunM(-20f, -18f, -20f, -16f);
            WallRunM(-20f, -16f, -12f, -16f);

            // --- Abyssal Vault (far south-east, BitingChill) ---
            WallRunM(-32f, -18f, -26f, -18f);
            WallRunM(-20f, -18f, -14f, -18f);
            WallRunM(-32f, -25f, -32f, -18f);
            WallRunM(-32f, -25f, -26f, -25f);
            WallRunM(-26f, -25f, -26f, -24f);
            WallRunM(-26f, -24f, -14f, -24f);
            WallRunM(-14f, -24f, -14f, -18f);

            // --- Crypt Catacombs (north-west) ---
            WallRunM(10f, 18f, 22f, 18f);
            WallRunM(22f, 18f, 22f, 21f);
            WallRunM(22f, 21f, 28f, 21f);
            WallRunM(28f, 8f, 28f, 21f);
            WallRunM(22f, 8f, 28f, 8f);
            WallRunM(22f, 6f, 22f, 8f);
            WallRunM(18f, 6f, 22f, 6f);
            WallRunM(10f, 6f, 12f, 6f);

            // --- Pale Conservatory (west of plaza) ---
            WallRunM(19f, 4f, 19f, 6f);
            WallRunM(19f, 4f, 26f, 4f);
            WallRunM(26f, -8f, 26f, 4f);
            WallRunM(8f, -6f, 19f, -6f);
            WallRunM(19f, -8f, 19f, -6f);
            WallRunM(19f, -8f, 20f, -8f);
            WallRunM(21f, 2f, 21f, 4f);

            // --- Glacial Chasm (south-west, BitingChill) ---
            WallRunM(26f, -8f, 28f, -8f);
            WallRunM(28f, -19f, 28f, -8f);
            WallRunM(8f, -16f, 19f, -16f);
            WallRunM(19f, -19f, 19f, -16f);
            WallRunM(22f, -19f, 22f, -17f);

            // --- Solid exterior rock filling every void ---
            WallM(-42f, 17f, 8f, 13f);
            WallM(-34f, 19f, 8f, 11f);
            WallM(-26f, 22f, 6f, 8f);
            WallM(-20f, 20f, 10f, 10f);
            WallM(-10f, 18f, 9f, 12f);
            WallM(-1f, 29f, 16f, 1f);
            WallM(11f, 25f, 17f, 5f);
            WallM(15f, 21f, 13f, 4f);
            WallM(15f, 18f, 7f, 3f);
            WallM(19f, 4f, 3f, 2f);
            WallM(22f, 4f, 4f, 4f);
            WallM(26f, -8f, 2f, 16f);
            WallM(25f, -32f, 3f, 13f);
            WallM(-42f, -32f, 10f, 35f);
            WallM(-34f, -32f, 2f, 41f);
            WallM(-32f, -18f, 6f, 27f);
            WallM(-32f, -32f, 6f, 7f);
            WallM(-26f, -8f, 6f, 7f);
            WallM(-26f, -32f, 6f, 8f);
            WallM(-20f, -18f, 8f, 2f);
            WallM(-20f, -32f, 6f, 8f);
            WallM(-14f, -32f, 4f, 14f);
            WallM(-12f, -18f, 2f, 12f);
            WallM(-10f, -18f, 4f, 6f);
            WallM(-10f, -32f, 18f, 7f);
            WallM(8f, -18f, 6f, 2f);
            WallM(14f, -19f, 5f, 3f);
            WallM(8f, -32f, 6f, 3f);
            WallM(14f, -32f, 11f, 2f);

            // --- Sectors (13 stepped Floor 2 zones) ---
            b.Sector(PlazaSectorId, "Sunken Plaza", "The relocated outpost plaza deep beneath the Upper Outpost.",
                new[] { MR(-12f, -6f, 20f, 12f), MR(-10f, 6f, 20f, 12f), MR(-10f, -12f, 18f, 6f) }, MP(-2f, 0.5f), 1f);
            b.Sector(FungalTerraceSectorId, "Fungal Terrace", "Cold stone beds yielding scarce rations in the dark.",
                new[] { MR(-1f, 18f, 12f, 11f), MR(11f, 18f, 4f, 7f) });
            b.Sector(DarkstoneRiftSectorId, "Darkstone Rift", "Dense darkstone seams east of the sunken plaza.",
                new[] { MR(-20f, -4f, 8f, 10f), MR(-26f, -1f, 6f, 10f) });
            b.Sector(PaleConservatorySectorId, "Pale Conservatory", "Frost-rimmed stone chambers where pale moss clings.",
                new[] { MR(8f, -6f, 11f, 12f), MR(19f, -8f, 7f, 12f) });
            b.Sector(ObsidianVeinSectorId, "Obsidian Vein", "Uncharted darkstone gallery guarded by obsidian golems.",
                new[] { MR(-20f, 6f, 10f, 14f), MR(-26f, 9f, 6f, 13f) }, MP(-18f, 12f), 1f, startsExplored: false);
            b.Sector(CryptCatacombsSectorId, "Crypt Catacombs", "Uncharted burial halls prowled by crypt stalkers.",
                new[] { MR(10f, 6f, 12f, 12f), MR(22f, 8f, 6f, 13f) }, MP(15f, 11f), 1f, startsExplored: false);
            b.Sector(DeepRampSectorId, "Deep Ramp", "Where the descent stairs open onto Floor 2.",
                MR(-6f, -18f, 14f, 6f));
            b.Sector(FrostCisternSectorId, "Frost Cistern", "Freezing subterranean cistern swept by biting chill.",
                new[] { MR(-20f, -16f, 8f, 12f), MR(-26f, -18f, 6f, 10f) }, hazard: FrostCisternHazard);
            b.Sector(GlacialChasmSectorId, "Glacial Chasm", "Uncharted crystal rift bitter with freezing drafts.",
                new[] { MR(8f, -16f, 11f, 10f), MR(19f, -19f, 9f, 11f) }, MP(15f, -12f), 1f, startsExplored: false, hazard: GlacialChasmHazard);
            b.Sector(AbyssalVaultSectorId, "Abyssal Vault", "Deep frozen vault rich in darkstone and glowstone. Too cold to brave uncloaked.",
                new[] { MR(-26f, -24f, 12f, 6f), MR(-32f, -25f, 6f, 7f) }, MP(-22f, -21f), 1f, startsExplored: false, hazard: AbyssalVaultHazard);
            b.Sector(WorkshopAlcoveSectorId, "Workshop Alcove", "Stone alcove fitted for a forge and a still.",
                MR(-10f, -25f, 18f, 7f), facility: true);
            b.Sector(GuildVaultSectorId, "Guild Vault", "The relocated guild barracks and training vault.",
                new[] { MR(14f, -30f, 11f, 11f), MR(8f, -29f, 6f, 11f) }, facility: true);
            b.Sector(DeepSanctumSectorId, "The Deep Sanctum", "Ancient hall where the Warden of the Deep keeps the final gate.",
                new[] { MR(-34f, 9f, 8f, 10f), MR(-42f, 3f, 8f, 14f) }, MP(-27.8f, 13.5f), 1.5f, startsExplored: false);

            // --- Grounds ---
            b.Ground(PlazaSectorId, GroundKind.Worked)
             .Ground(FungalTerraceSectorId, GroundKind.Damp, density: 100)
             .Ground(DarkstoneRiftSectorId, GroundKind.Rubble, density: 130)
             .Ground(ObsidianVeinSectorId, GroundKind.Crystal, density: 85)
             .Ground(PaleConservatorySectorId, GroundKind.Overgrown, density: 110)
             .Ground(CryptCatacombsSectorId, GroundKind.Ancient, density: 120)
             .Ground(DeepRampSectorId, GroundKind.Dirt)
             .Ground(FrostCisternSectorId, GroundKind.Damp)
             .Ground(GlacialChasmSectorId, GroundKind.Crystal)
             .Ground(AbyssalVaultSectorId, GroundKind.Ancient, density: 80)
             .Ground(WorkshopAlcoveSectorId, GroundKind.Worked, density: 130)
             .Ground(GuildVaultSectorId, GroundKind.Worked, density: 70)
             .Ground(DeepSanctumSectorId, GroundKind.Ancient);

            // --- Square props & buildings ---
            b.Poi(Stall, PoiKind.Stall, MP(-6f, 2.5f), 3.0f);
            b.Poi(Hearth, PoiKind.Hearth, MP(1.5f, -2.5f), 3.0f);
            b.Building(TavernHall, BuildingKind.TavernHall, TavernHallFootprint, Doors[1]);
            b.Building(BunkhouseBuilding, BuildingKind.Bunkhouse, MR(-10f, -12f, 11f, 6f), Doors[5]);
            b.Lot(SquareLot, MR(-12f, -6f, 6f, 6f), MP(-6f, -3f));
            b.Building(Barracks, BuildingKind.Barracks, MR(15f, -30f, 10f, 7f), MP(19f, -23f));

            for (int i = 0; i < BunkCount; i++)
                b.Furniture($"bunk.{i + 1}", FurnitureKind.Bunk, MP(-8.5f + (i % 6) * 1.5f, i < 6 ? -8.5f : -10.5f));
            for (int i = 0; i < GuildBunkCount; i++)
                b.Furniture($"barracks.{i + 1}", FurnitureKind.GuildBunk, MP(17f + (i % 4) * 1.5f, i < 4 ? -25.5f : -27.5f));

            b.CaravanRoute(MP(4f, -16.5f), Doors[6], MP(5f, 0f), MP(-3.5f, 2f));

            // --- Stations ---
            b.Station(Forge, StationKind.Forge, MP(-5f, -21f), StationRadius);
            b.Station(Still, StationKind.Still, MP(-1f, -21f), StationRadius);
            b.Station(DrillYard, StationKind.DrillYard, MP(11.5f, -26f), StationRadius);
            b.Station(Bar, StationKind.Bar, MP(1.5f, 10.5f), StationRadius);
            b.Station(Kitchen, StationKind.Kitchen, MP(1.5f, 16.3f), StationRadius);
            b.Station(BrewBarrel, StationKind.BrewBarrel, MP(-8.3f, 16.3f), StationRadius);
            for (int i = 0; i < YardDummies.Count; i++)
                b.Station(YardDummy(i), StationKind.TrainingDummy, YardDummies[i], DummyRadius);

            // --- Venues ---
            b.Venue(HearthVenue, MP(1.5f, -2.5f), 3f, null, new[] { Simpiens.Simulation.Life.Activity.Fireside });
            b.Venue(StallVenue, MP(-6f, 2.5f), 3f, new[] { MP(-8f, 3.8f), MP(-6.7f, 4.2f), MP(-5.3f, 4.2f), MP(-4f, 3.8f) },
                new[] { Simpiens.Simulation.Life.Activity.Browse });
            b.Venue(GardenVenue, MP(6f, 23.5f), 6f,
                new[] { MP(0.5f, 20f), MP(1f, 27f), MP(6f, 27.5f), MP(9.5f, 26f), MP(13f, 23f), MP(11f, 19.5f) },
                new[] { Simpiens.Simulation.Life.Activity.Walk });
            b.Venue(YardVenue, MP(11.5f, -26f), 2.5f, new[] { YardDummies[0], YardDummies[1], YardDummies[2] },
                new[] { Simpiens.Simulation.Life.Activity.Spar }, access: VenueAccess.GuildMembers, station: DrillYard);

            for (int t = 0; t < TavernTables.Count; t++) b.Furniture($"tavern.table.{t + 1}", FurnitureKind.Table, TavernTables[t]);
            var stools = new string[TavernStools.Count];
            for (int s = 0; s < TavernStools.Count; s++)
            {
                stools[s] = TavernStool(s);
                b.Furniture(stools[s], FurnitureKind.Stool, TavernStools[s]);
            }
            b.Venue(TavernVenue, MP(-4f, 13f), 5f, null,
                new[] { Simpiens.Simulation.Life.Activity.Ale, Simpiens.Simulation.Life.Activity.Supper, Simpiens.Simulation.Life.Activity.Dice },
                station: Bar, seatedOn: stools);

            // --- Decor slots ---
            b.DecorSlot("tavern.decor.door", TavernHall, DecorPlace.Wall, MP(-6.7f, 8.9f), DecorKind.Lantern);
            b.DecorSlot("tavern.decor.rug", TavernHall, DecorPlace.Floor, MP(-4.1f, 13.1f), DecorKind.Rug);
            b.DecorSlot("tavern.decor.north", TavernHall, DecorPlace.Wall, MP(-4.6f, 17.1f), DecorKind.Banner);
            b.DecorSlot("tavern.decor.west", TavernHall, DecorPlace.Wall, MP(-9.1f, 13.4f));
            b.DecorSlot("tavern.decor.corner", TavernHall, DecorPlace.Corner, MP(-9f, 9f));
            b.DecorSlot("tavern.decor.east", TavernHall, DecorPlace.Wall, MP(2.1f, 13.6f));
            b.DecorSlot("bunkhouse.decor.door", BunkhouseBuilding, DecorPlace.Wall, MP(-7.4f, -6.9f), DecorKind.Lantern);
            b.DecorSlot("bunkhouse.decor.west", BunkhouseBuilding, DecorPlace.Wall, MP(-9.1f, -9.3f));
            b.DecorSlot("bunkhouse.decor.corner", BunkhouseBuilding, DecorPlace.Corner, MP(0f, -11f));
            b.DecorSlot("barracks.decor.east", Barracks, DecorPlace.Wall, MP(24.1f, -27.4f), DecorKind.Banner);
            b.DecorSlot("barracks.decor.corner", Barracks, DecorPlace.Corner, MP(16f, -29f));

            // --- Spawn points ---
            for (int i = 0; i < SpawnPointCount; i++)
                b.Poi($"ramp.spawn.{i + 1}", PoiKind.SpawnPoint, MP(-4f + (i % 6) * 1.8f, i < 6 ? -14f : -16f));

            // --- Resources: SCARCE free food (only 2 plots, yield 3, regrow 600t) ---
            b.Node("terrace.1", MP(3f, 22.5f), ItemType.Ration, FoodPlotYield, FoodRegrowTicks);
            b.Node("terrace.2", MP(10.5f, 21.5f), ItemType.Ration, FoodPlotYield, FoodRegrowTicks);

            // --- Resources: Tier-2 & baseline materials ---
            b.Node("rift.1", MP(-23.5f, 3.5f), ItemType.DarkstoneOre, 3, DarkstoneRegrowTicks);
            b.Node("rift.2", MP(-18.5f, -1.5f), ItemType.DarkstoneOre, 3, DarkstoneRegrowTicks);
            b.Node("rift.3", MP(-14.5f, 3.0f), ItemType.IronOre, 3, Floor1Layout.OreRegrowTicks);
            b.Node("conservatory.1", MP(12f, 2.5f), ItemType.PaleMoss, 3, MossRegrowTicks);
            b.Node("conservatory.2", MP(17.5f, -2.0f), ItemType.PaleMoss, 3, MossRegrowTicks);
            b.Node("conservatory.3", MP(23.5f, 1.0f), ItemType.MedicinalHerb, 3, Floor1Layout.HerbRegrowTicks);

            // --- Resources: uncharted frontier sectors ---
            b.Node("obsidian.1", MP(-13f, 15f), ItemType.DarkstoneOre, 6, DarkstoneRegrowTicks);
            b.Node("obsidian.2", MP(-22.5f, 11.5f), ItemType.DarkstoneOre, 6, DarkstoneRegrowTicks);
            b.Node("obsidian.3", MP(-22.5f, 19.5f), ItemType.DarkstoneOre, 6, DarkstoneRegrowTicks);
            b.Node("crypt.1", MP(13f, 14.5f), ItemType.PaleMoss, 6, MossRegrowTicks);
            b.Node("crypt.2", MP(18f, 9.5f), ItemType.PaleMoss, 6, MossRegrowTicks);
            b.Node("crypt.3", MP(24.5f, 14f), ItemType.PaleMoss, 6, MossRegrowTicks);

            // --- Resources: BitingChill hazard sectors ---
            b.Node("cistern.1", MP(-14.5f, -7.5f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node("cistern.2", MP(-23.5f, -11.5f), ItemType.PaleMoss, 3, MossRegrowTicks);
            b.Node("cistern.3", MP(-16f, -13.5f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node("chasm.1", MP(24.5f, -11.5f), ItemType.DarkstoneOre, 4, DarkstoneRegrowTicks);
            b.Node("chasm.2", MP(11f, -10.5f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node("chasm.3", MP(25.0f, -16.5f), ItemType.Glowstone, 1, GlowstoneRegrowTicks);
            b.Node(VaultSeam, MP(-29.5f, -21.5f), ItemType.Glowstone, VaultSeamYield, GlowstoneRegrowTicks);
            b.Node("vault.ds1", MP(-22.0f, -21.0f), ItemType.DarkstoneOre, 5, DarkstoneRegrowTicks);
            b.Node("vault.ds2", MP(-17.0f, -21.5f), ItemType.DarkstoneOre, 5, DarkstoneRegrowTicks);

            // --- Floor 2 Lairs & Final Boss Gate ---
            b.Lair(StalkerCrypt, CreatureKind.CryptStalker, MP(24.5f, 17.5f));
            b.Lair(GolemVein, CreatureKind.ObsidianGolem, MP(-14.5f, 17.5f));
            b.Lair(SanctumGuard, CreatureKind.ObsidianGolem, MP(-37f, 11.5f));
            b.Lair(GateLair, CreatureKind.WardenOfTheDeep, MP(-38.5f, 6.5f), guardsGate: true);
            b.Poi(DescentGate, PoiKind.DescentGate, MP(-40.5f, 6.5f), 1.5f);

            // --- Labels ---
            b.Label("Sunken Plaza", MP(0f, 4.6f), new Rgba(0.75f, 0.85f, 0.98f));
            b.Label("Fungal Terrace", MP(5f, 27.6f), new Rgba(0.55f, 0.85f, 0.78f));
            b.Label("Darkstone Rift", MP(-17f, 4.6f), new Rgba(0.72f, 0.7f, 0.88f));
            b.Label("Pale Conservatory", MP(14.5f, 4.6f), new Rgba(0.65f, 0.9f, 0.85f));
            b.Label("Obsidian Vein", MP(-17f, 18.4f), new Rgba(0.65f, 0.62f, 0.9f));
            b.Label("Crypt Catacombs", MP(16f, 16.4f), new Rgba(0.68f, 0.65f, 0.78f));
            b.Label("Deep Ramp", MP(0.5f, -13.4f), new Rgba(0.8f, 0.8f, 0.88f));
            b.Label("Frost Cistern", MP(-17f, -5.6f), new Rgba(0.52f, 0.85f, 1f));
            b.Label("Glacial Chasm", MP(14.5f, -7.4f), new Rgba(0.58f, 0.9f, 1f));
            b.Label("Abyssal Vault", MP(-20f, -19.4f), new Rgba(0.45f, 0.78f, 0.98f));
            b.Label("Workshop Alcove", MP(-2f, -19.4f), new Rgba(0.9f, 0.75f, 0.55f));
            b.Label("Guild Vault", MP(14.5f, -21.4f), new Rgba(0.78f, 0.68f, 0.95f));
            b.Label("The Deep Sanctum", MP(-31.5f, 17.4f), new Rgba(0.78f, 0.72f, 0.95f));

            // --- Set pieces ---
            b.Landmark("landmark.well", LandmarkKind.Well, MP(1.5f, 4.5f));
            b.Landmark("landmark.barrow", LandmarkKind.Wheelbarrow, MP(8.5f, 25.5f), flip: true);
            b.Landmark("landmark.cart", LandmarkKind.MineCart, MP(-24.5f, 1.5f), flip: true);
            b.Landmark("landmark.shoring", LandmarkKind.CollapsedTimber, MP(-18.5f, 14.5f));
            b.Landmark("landmark.stump", LandmarkKind.MossyStump, MP(10.5f, -4.5f));
            b.Landmark("landmark.pillar", LandmarkKind.RuinPillar, MP(20.5f, 15.5f), flip: true);
            b.Landmark("landmark.waystone", LandmarkKind.Waystone, MP(-4.5f, -15.0f));
            b.Landmark("landmark.grate", LandmarkKind.DrainGrate, MP(-24.5f, -9.5f));
            b.Landmark("landmark.spire", LandmarkKind.CrystalSpire, MP(10.5f, -13.5f));
            b.Landmark("landmark.sunken-pillar", LandmarkKind.RuinPillar, MP(-16.5f, -21.5f));
            b.Landmark("landmark.lumber", LandmarkKind.TimberStack, MP(1.5f, -23.0f), flip: true);
            b.Landmark("landmark.rack", LandmarkKind.WeaponRack, MP(22.5f, -21.0f), flip: true);
            b.Landmark("landmark.statue", LandmarkKind.FallenStatue, MP(-30.5f, 15.5f), flip: true);

            return b.Build();
        }
    }
}
