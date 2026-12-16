using System.Collections.Generic;
using System;
using Simpiens.Cognition;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.World;
using Simpiens.Testing.Sessions;

namespace Simpiens.Testing.World
{
    /// <summary>
    /// Epic MAP Phase 1: plain-data map definitions. Builder invariants, wall rasterization (inflation, half-integer
    /// wall rows, base layer surviving dynamic-wall resets) and playable bounds.
    /// </summary>
    public class MapDefinitionValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[MapDefinitionValidator] Beginning map definition validation...");

            ValidateBuilderInvariants();
            ValidateWallRunInflation();
            ValidateHalfIntegerWallRows();
            ValidateBaseLayerSurvivesClear();
            ValidatePlayableBounds();
            ValidatePartitionSizing();
            ValidateFloor1Layout();
            ValidateFloor1LiveUse();
            ValidateDevMapLayout();
            ValidateZonesOfSeveralRectangles();

            TestLog.Log("<color=green>[MapDefinitionValidator] ALL 10 TESTS PASSED SUCCESSFULLY!</color>");
        }

        /// <summary>
        /// A zone of several rectangles (Epic PLACES plan 2, M.2, D10; uncharted &amp; hazardous enabled in plan 4): an L of two parts
        /// holds what is in either part and not its notch, its box is round both, its travel target is its main part's centre; a
        /// building stands inside one part; uncharted and hazardous multi-part zones build; overlapping or disconnected parts are refused.
        /// </summary>
        private void ValidateZonesOfSeveralRectangles()
        {
            var main = new RectF(-10f, -10f, 20f, 10f); // the L's foot, along the bottom
            var arm = new RectF(-10f, 0f, 10f, 10f);    // its upright, on the west
            MapDefinitionBuilder Map(params RectF[] parts) => new MapDefinitionBuilder("L", new RectF(-20f, -20f, 40f, 40f)).Sector(1, "L", "An L-shaped zone.", parts);
            var l = Map(main, arm).Build().Sectors[0];
            Assert(l.PartCount == 2 && l.InParts(new Vec2(5f, -5f)) && l.InParts(new Vec2(-5f, 5f)) && !l.InParts(new Vec2(5f, 5f)) && !l.Contains(new Vec2(5f, 5f)),
                "The L holds its foot and its upright, not its notch.");
            Assert(l.Bounds.XMin == -10f && l.Bounds.YMin == -10f && l.Bounds.Width == 20f && l.Bounds.Height == 20f && l.TargetPoint == main.Center, "Its box is round both; its travel target is its main part's centre.");
            var one = Map(main).Build().Sectors[0];
            Assert(one.PartCount == 1 && one.Part(0).Equals(main) && one.Bounds.Equals(main), "A zone of one rectangle is as before.");
            Assert(Map(main, arm).Building("hut", Simpiens.Simulation.Places.BuildingKind.Barracks, new RectF(-8f, 2f, 6f, 6f), new Vec2(-5f, 2f)).Build().Buildings.Count == 1,
                "A building stands inside one of its parts.");
            ExpectRefused(() => Map(main, new RectF(-10f, -5f, 10f, 15f)).Build(), "parts that overlap");
            ExpectRefused(() => Map(main, new RectF(-10f, 5f, 10f, 5f)).Build(), "a part that touches none of the others");
            var uncharted = new MapDefinitionBuilder("L", new RectF(-20f, -20f, 40f, 40f)).Sector(1, "L", "Uncharted.", new[] { main, arm }, startsExplored: false).Build().Sectors[0];
            Assert(!uncharted.StartsExplored && uncharted.PartCount == 2, "A zone of several rectangles may start uncharted.");
            var hazardous = new MapDefinitionBuilder("L", new RectF(-20f, -20f, 40f, 40f)).Sector(1, "L", "Foul.", new[] { main, arm }, hazard: new SectorHazard(HazardKind.FoulAir, 1f)).Build().Sectors[0];
            Assert(hazardous.Hazard.IsHazardous && hazardous.PartCount == 2, "A zone of several rectangles may be hazardous.");
            TestLog.Log("[PASS] Test 10: A zone of several rectangles holds its parts and not its notch; uncharted & hazardous parts build; overlapping or disconnected parts are refused.");
        }

        private static void ExpectRefused(System.Func<MapDefinition> build, string what)
        {
            try { build(); }
            catch (InvalidOperationException) { return; }
            throw new InvalidOperationException($"[MapDefinitionValidator] FAILED: the builder took {what}.");
        }

        private void ValidateBuilderInvariants()
        {
            var bounds = new RectF(-10f, -10f, 20f, 20f);

            ExpectThrows(() => new MapDefinitionBuilder("Dup", bounds)
                .Sector(1, "A", "", new RectF(0f, 0f, 1f, 1f))
                .Sector(1, "B", "", new RectF(2f, 2f, 1f, 1f))
                .Build(), "duplicate sector ids");

            ExpectThrows(() => new MapDefinitionBuilder("Zero", bounds)
                .Sector(0, "A", "", new RectF(0f, 0f, 1f, 1f))
                .Build(), "sector id 0 (reserved for the fallback)");

            ExpectThrows(() => new MapDefinitionBuilder("Keys", bounds)
                .Node("n", Vec2.Zero, ItemType.Ration, 1, 10)
                .Poi("n", PoiKind.Hearth, Vec2.One)
                .Build(), "duplicate keys across nodes and POIs");

            ExpectThrows(() => new MapDefinitionBuilder("Outside", bounds)
                .Node("far", new Vec2(50f, 0f), ItemType.Ration, 1, 10)
                .Build(), "a node outside the playable bounds");

            ExpectThrows(() => new MapDefinitionBuilder("Diagonal", bounds)
                .WallRun(new Vec2(0f, 0f), new Vec2(3f, 3f)), "a diagonal wall run");

            var def = new MapDefinitionBuilder("Ok", bounds)
                .Sector(3, "Three", "", new RectF(0f, 0f, 2f, 2f), new Vec2(1f, 1f), 0.5f, startsExplored: false)
                .Poi("stall", PoiKind.Stall, new Vec2(1f, 1f), 3f)
                .Build();
            Assert(def.TryGetSector(3, out var s) && !s.StartsExplored, "Sector 3 must be found and start shrouded.");
            Assert(def.TryGetSector(0, out var fallback) && fallback.Id == 0, "Id 0 resolves to the fallback sector.");
            Assert(def.TryGetFirstPoi(PoiKind.Stall, out var stall) && stall.Key == "stall", "Stall POI lookup by kind.");

            TestLog.Log("[PASS] Test 1: Builder rejects duplicate ids/keys, reserved id 0, out-of-bounds entries and diagonal walls.");
        }

        private void ValidateWallRunInflation()
        {
            // Vertical run at x = 0 from y = -2 to 2 on a 20x20 grid (cell edges on whole units)
            var def = new MapDefinitionBuilder("Run", new RectF(-10f, -10f, 20f, 20f))
                .WallRun(new Vec2(0f, -2f), new Vec2(0f, 2f))
                .Build();
            var grid = new StaticNavGrid(20, 20, 1f);
            WallRasterizer.Rasterize(def, grid);

            // Solid half extent 0.55 + body 0.25 = 0.8: cells [-1, 0) and [0, 1) blocked, [-2,-1) and [1,2) open
            Assert(!IsWalkable(grid, new Vec2(-0.5f, 0f)) && !IsWalkable(grid, new Vec2(0.5f, 0f)), "Cells either side of the wall centre line must be blocked.");
            Assert(IsWalkable(grid, new Vec2(-1.5f, 0f)) && IsWalkable(grid, new Vec2(1.5f, 0f)), "Cells beyond the inflated wall must stay open.");
            Assert(!IsWalkable(grid, new Vec2(0.5f, 2.5f)) && IsWalkable(grid, new Vec2(0.5f, 3.5f)), "The run's end cap is inflated by exactly one cell.");

            // Any pawn centre within solid + body radius of the wall must be blocked
            float reach = MapDefinitionBuilder.WallHalfExtent + NavConstants.PawnBodyRadius - 0.01f;
            for (int i = 0; i < 16; i++)
            {
                float a = i * SimMath.PI * 2f / 16f;
                var p = new Vec2(0f, 0f) + new Vec2(SimMath.Cos(a), SimMath.Sin(a)) * reach;
                Assert(!IsWalkable(grid, p), $"Point {p} within body reach of the wall must be blocked.");
            }

            TestLog.Log("[PASS] Test 2: Wall runs rasterize inflated by the pawn body radius.");
        }

        private void ValidateHalfIntegerWallRows()
        {
            // Legacy pen rows sit on half-integer y (3.5): one unit wall row must block three cell rows
            var def = new MapDefinitionBuilder("HalfRow", new RectF(-10f, -10f, 20f, 20f))
                .WallRun(new Vec2(-3f, 3.5f), new Vec2(3f, 3.5f))
                .Build();
            var grid = new StaticNavGrid(20, 20, 1f);
            WallRasterizer.Rasterize(def, grid);

            Assert(!IsWalkable(grid, new Vec2(0f, 2.5f)), "Row y in [2,3) blocked (3.5 - 0.8 = 2.7).");
            Assert(!IsWalkable(grid, new Vec2(0f, 3.5f)), "Row y in [3,4) blocked.");
            Assert(!IsWalkable(grid, new Vec2(0f, 4.5f)), "Row y in [4,5) blocked (3.5 + 0.8 = 4.3).");
            Assert(IsWalkable(grid, new Vec2(0f, 1.5f)) && IsWalkable(grid, new Vec2(0f, 5.5f)), "Rows beyond the inflated wall stay open.");

            TestLog.Log("[PASS] Test 3: Half-integer wall rows block the same three cell rows as legacy wall nodes.");
        }

        private void ValidateBaseLayerSurvivesClear()
        {
            var def = new MapDefinitionBuilder("Base", new RectF(-10f, -10f, 20f, 20f))
                .WallRun(new Vec2(2f, 0f), new Vec2(2f, 0f))
                .Build();
            var grid = new StaticNavGrid(20, 20, 1f);
            WallRasterizer.Rasterize(def, grid);

            // A dynamic wall elsewhere, then the dynamic reset that SpatialHashGrid performs when a wall disappears
            grid.WorldToCell(new Vec2(-4.5f, -4.5f), out int dx, out int dy);
            grid.SetWall(dx, dy);
            Assert(!grid.IsCellWalkable(dx, dy), "Dynamic wall must block its cell.");
            grid.Clear();

            Assert(grid.IsCellWalkable(dx, dy), "Clear() must remove dynamic walls.");
            Assert(!IsWalkable(grid, new Vec2(2.5f, 0f)), "Clear() must keep static map walls.");
            grid.WorldToCell(new Vec2(2.5f, 0f), out int bx, out int by);
            Assert(grid.IsBaseWall(bx, by) && !grid.IsBaseWall(dx, dy), "Base-wall query distinguishes map walls from dynamic walls.");

            // Re-rasterizing a different map replaces the base layer
            var empty = new MapDefinitionBuilder("Empty", new RectF(-10f, -10f, 20f, 20f)).Build();
            WallRasterizer.Rasterize(empty, grid);
            Assert(IsWalkable(grid, new Vec2(2.5f, 0f)), "Loading another map must drop the previous map's walls.");

            TestLog.Log("[PASS] Test 4: Static map walls survive dynamic resets; reloading replaces them.");
        }

        private void ValidatePlayableBounds()
        {
            var def = new MapDefinitionBuilder("Bounds", new RectF(-6f, -4f, 12f, 8f)).Build();
            var grid = new StaticNavGrid(20, 20, 1f);
            WallRasterizer.Rasterize(def, grid);

            Assert(IsWalkable(grid, new Vec2(5.5f, 3.5f)), "Cell inside the bounds stays open.");
            Assert(!IsWalkable(grid, new Vec2(6.5f, 0f)), "Cell right of the bounds is blocked.");
            Assert(!IsWalkable(grid, new Vec2(0f, -4.5f)), "Cell below the bounds is blocked.");
            Assert(grid.HasPlayableBounds && grid.PlayableBounds == def.PlayableBounds, "Grid reports the map's playable bounds.");

            // Wider bounds on reload must reopen cells the old bounds blocked
            var wide = new MapDefinitionBuilder("Wide", new RectF(-9f, -9f, 18f, 18f)).Build();
            WallRasterizer.Rasterize(wide, grid);
            Assert(IsWalkable(grid, new Vec2(6.5f, 0f)), "Reloading with wider bounds reopens cells.");

            TestLog.Log("[PASS] Test 5: Playable bounds block outside cells and are replaced on reload.");
        }

        private void ValidatePartitionSizing()
        {
            var asymmetric = new MapDefinitionBuilder("Asym", new RectF(-20f, -18f, 44f, 36f)).Build();
            var cells = asymmetric.PartitionCells(1f);
            // |x| up to 24 -> 2 * (24 + 2) = 52; |y| up to 18 -> 2 * (18 + 2) = 40
            Assert(cells.X == 52 && cells.Y == 40, $"Partition cells expected 52x40, got {cells.X}x{cells.Y}.");
            Assert(cells.X % 2 == 0 && cells.Y % 2 == 0, "Partition cell counts must be even so cell edges stay on whole units.");

            TestLog.Log("[PASS] Test 6: Partition size covers the bounds symmetrically, independent of the camera.");
        }

        private void ValidateFloor1Layout()
        {
            var def = Floor1Layout.Definition;
            var grid = Rasterized(def);
            Assert(def.TryGetSector(Floor1Layout.SquareSectorId, out var hub), "Floor1 has a Hub sector.");
            Assert(grid.TryGetRegion(hub.TargetPoint, out int hubRegion), "Hub centre is walkable.");

            // (a) one connected floor, (c) every walkable cell belongs to a real sector
            var sectorCells = new int[256];
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    if (!grid.IsCellWalkable(x, y)) continue;
                    var world = grid.CellToWorld(x, y);
                    byte sectorId = def.FindSector(world).Id;
                    Assert(grid.TryGetRegion(world, out int region) && region == hubRegion, $"(a) Walkable cell at {world} (sector {sectorId}) is not connected to the Hub.");
                    Assert(sectorId != 0, $"(c) Walkable cell at {world} lies in no sector.");
                    sectorCells[sectorId]++;
                }
            }
            for (int i = 0; i < def.Sectors.Count; i++)
            {
                var sector = def.Sectors[i];
                Assert(sectorCells[sector.Id] > 0, $"(a) Sector {sector.Name} has no walkable cells.");
                for (int j = i + 1; j < def.Sectors.Count; j++)
                {
                    Assert(!PartsOverlap(sector, def.Sectors[j]), $"(c) Sectors {sector.Name} and {def.Sectors[j].Name} overlap.");
                }
            }

            // (b) every node and POI is reachable from the Hub
            for (int i = 0; i < def.ResourceNodes.Count; i++)
            {
                var n = def.ResourceNodes[i];
                Assert(grid.TryGetRegion(n.Position, out int r) && r == hubRegion, $"(b) Node '{n.Key}' at {n.Position} is not reachable from the Hub.");
            }
            for (int i = 0; i < def.Pois.Count; i++)
            {
                var p = def.Pois[i];
                Assert(grid.TryGetRegion(p.Position, out int r) && r == hubRegion, $"(b) POI '{p.Key}' at {p.Position} is not reachable from the Hub.");
            }

            // (l) the lairs (Epic 10 Part 3, K2.1; Q5): rats in the Overgrowth, beetles in the Deep Seam, both shrouded at the
            // start; every place a pack may rest is walkable and reached from the Hub; each lair has a node in its kind's
            // sight (a stray meets it) and one past its leash (the sector stays partly workable), and the sector's door lies
            // past the leash (the way in isn't held)
            Assert(def.Lairs.Count == 4, $"(l) Floor1 has four lairs, not {def.Lairs.Count}.");
            ValidateLair(def, grid, hubRegion, Floor1Layout.RatWarren, Simpiens.Simulation.Creatures.CreatureKind.BurrowRat, Floor1Layout.OvergrowthSectorId);
            ValidateLair(def, grid, hubRegion, Floor1Layout.BeetleHollow, Simpiens.Simulation.Creatures.CreatureKind.StoneBeetle, Floor1Layout.DeepSeamSectorId);
            ValidateOldStair(def, grid, hubRegion);

            // (d) doorways: every connected pair of neighbouring sectors shares a door at least 3 cells wide;
            // the frontier sectors are reached only through the near work sectors
            int doors = 0;
            for (int i = 0; i < def.Sectors.Count; i++)
            {
                for (int j = i + 1; j < def.Sectors.Count; j++)
                {
                    int width = DoorWidth(grid, def.Sectors[i], def.Sectors[j]);
                    if (width == 0) continue;
                    Assert(width >= 3, $"(d) Door between {def.Sectors[i].Name} and {def.Sectors[j].Name} is only {width} cells wide.");
                    doors++;
                }
            }
            int buildingDoors = 0; // the buildings' main doors join a building to its zone, not two zones (Epic PLACES plan 2, M.3)
            for (int i = 0; i < Floor1Layout.Doors.Count; i++) if (IsBuildingDoor(def, Floor1Layout.Doors[i])) buildingDoors++;
            Assert(buildingDoors == 2 && doors == Floor1Layout.Doors.Count - buildingDoors, $"(d) Expected {Floor1Layout.Doors.Count - buildingDoors} doorways between zones, found {doors}.");

            // The hazard sectors (Epic 10 G2) are dead ends, each opening onto its work room only, and only they hurt. The
            // Drowned Gallery (G5, D11) lies beyond the Sump, through it alone
            def.TryGetSector(Floor1Layout.SumpSectorId, out var sump);
            def.TryGetSector(Floor1Layout.GlowCavesSectorId, out var caves);
            def.TryGetSector(Floor1Layout.DrownedGallerySectorId, out var gallery);
            def.TryGetSector(Floor1Layout.OreQuarrySectorId, out var quarry);
            def.TryGetSector(Floor1Layout.HerbGroveSectorId, out var grove);
            for (int i = 0; i < def.Sectors.Count; i++)
            {
                var s = def.Sectors[i];
                bool hazard = s.Id == Floor1Layout.SumpSectorId || s.Id == Floor1Layout.GlowCavesSectorId || s.Id == Floor1Layout.DrownedGallerySectorId;
                Assert(s.Hazard.IsHazardous == hazard, $"(h) {s.Name} {(hazard ? "must" : "must not")} be hazardous.");
                if (s.Id != Floor1Layout.OreQuarrySectorId && s.Id != Floor1Layout.SumpSectorId && s.Id != Floor1Layout.DrownedGallerySectorId) Assert(DoorWidth(grid, sump, s) == 0, $"(h) The Sump must open only onto the Ore Quarry and the Drowned Gallery, not {s.Name}.");
                if (s.Id != Floor1Layout.HerbGroveSectorId && s.Id != Floor1Layout.GlowCavesSectorId) Assert(DoorWidth(grid, caves, s) == 0, $"(h) The Glow Caves must open only onto the Herb Grove, not {s.Name}.");
                if (s.Id != Floor1Layout.SumpSectorId && s.Id != Floor1Layout.DrownedGallerySectorId) Assert(DoorWidth(grid, gallery, s) == 0, $"(h) The Drowned Gallery must open only onto the Sump, not {s.Name}.");
            }
            Assert(DoorWidth(grid, sump, quarry) >= 3 && DoorWidth(grid, caves, grove) >= 3 && DoorWidth(grid, gallery, sump) >= 3, "(h) Each hazard sector has its door.");

            // (g) The Drowned Gallery (D11): charted, too dangerous to go alone where the Sump and the Glow Caves are not, even
            // with gear's halving; its one rich glowstone seam is the only node in it
            Assert(gallery.StartsExplored, "(g) The Drowned Gallery starts charted: the player sees where to send a party.");
            Assert(gallery.Hazard.DamagePerSecond > Vitality.LoneHazardLimit, "(g) The Drowned Gallery's hazard is past the lone limit.");
            Assert(sump.Hazard.DamagePerSecond <= Vitality.LoneHazardLimit && caves.Hazard.DamagePerSecond <= Vitality.LoneHazardLimit, "(g) The Sump and the Glow Caves are within the lone limit.");
            int galleryNodes = 0;
            for (int i = 0; i < def.ResourceNodes.Count; i++)
            {
                var n = def.ResourceNodes[i];
                if (def.FindSector(n.Position).Id != Floor1Layout.DrownedGallerySectorId) continue;
                galleryNodes++;
                Assert(n.Key == Floor1Layout.GallerySeam && n.Item == ItemType.Glowstone && n.Yield == Floor1Layout.GallerySeamYield, $"(g) The Drowned Gallery's node is its glowstone seam, not '{n.Key}'.");
            }
            Assert(galleryNodes == 1, $"(g) The Drowned Gallery holds one node (found {galleryNodes}).");
            def.TryGetSector(Floor1Layout.GardenSectorId, out var garden);
            def.TryGetSector(Floor1Layout.DeepSeamSectorId, out var seam);
            def.TryGetSector(Floor1Layout.OvergrowthSectorId, out var overgrowth);
            Assert(DoorWidth(grid, seam, garden) == 0 && DoorWidth(grid, garden, overgrowth) == 0, "(d) The Garden must not open onto a frontier sector.");
            Assert(!seam.StartsExplored && !overgrowth.StartsExplored && garden.StartsExplored && hub.StartsExplored, "Frontier sectors start shrouded; near sectors explored.");

            // (i) The workshop row and the guildhall (Epic 10 Part 2, D4): safe and charted, the only facilities (D7: nobody
            // explores them); the row opens onto the Road Gate and the guildhall, the guildhall onto the row alone; the two
            // stations stand, reachable, in the row
            def.TryGetSector(Floor1Layout.WorkshopRowSectorId, out var workshops);
            def.TryGetSector(Floor1Layout.GuildhallSectorId, out var guildhall);
            def.TryGetSector(Floor1Layout.RoadGateSectorId, out var gate);
            Assert(workshops.StartsExplored && guildhall.StartsExplored && !workshops.Hazard.IsHazardous && !guildhall.Hazard.IsHazardous, "(i) The workshop row and the guildhall are charted and safe.");
            Assert(DoorWidth(grid, gate, workshops) >= 3 && DoorWidth(grid, workshops, guildhall) >= 3, "(i) The workshop row opens onto the Road Gate and the guildhall.");
            for (int i = 0; i < def.Sectors.Count; i++)
            {
                var s = def.Sectors[i];
                bool facility = s.Id == Floor1Layout.WorkshopRowSectorId || s.Id == Floor1Layout.GuildhallSectorId;
                Assert(s.Facility == facility, $"(i) {s.Name} {(facility ? "must" : "must not")} be a facility.");
                if (!facility) Assert(DoorWidth(grid, guildhall, s) == 0, $"(i) The guildhall must open only onto the workshop row, not {s.Name}.");
            }
            // (t) The square (Epic PLACES plan 2, M.3, D11): three rectangles, charted and safe; the tavern hall stands in it; the Garden
            // opens onto it alone
            Assert(hub.PartCount == 3 && hub.StartsExplored && !hub.Hazard.IsHazardous, "(t) The square: three rectangles, charted and safe.");
            Assert(def.TryGetBuilding(Floor1Layout.TavernHall, out var hall) && hall.SectorId == Floor1Layout.SquareSectorId, "(t) The tavern hall stands in the square.");
            Assert(DoorWidth(grid, hub, garden) >= 3, "(t) The square opens onto the Garden.");
            for (int i = 0; i < def.Sectors.Count; i++)
            {
                var s = def.Sectors[i];
                if (s.Id == Floor1Layout.SquareSectorId || s.Id == Floor1Layout.GardenSectorId) continue;
                Assert(DoorWidth(grid, garden, s) == 0, $"(t) The Garden opens onto the square alone, not {s.Name}.");
            }
            var kinds = new HashSet<StationKind>();
            int dummies = 0;
            for (int i = 0; i < def.Stations.Count; i++)
            {
                var station = def.Stations[i];
                // The workshop row's stations; the drill yard and its training dummies in the guildhall (Epic 11, S3.4; Epic PLACES plan 4, Y.1)
                bool inHall = station.Kind == StationKind.Bar || station.Kind == StationKind.Kitchen || station.Kind == StationKind.BrewBarrel;
                bool inGuild = station.Kind == StationKind.DrillYard || station.Kind == StationKind.TrainingDummy;
                int home = inGuild ? Floor1Layout.GuildhallSectorId : inHall ? Floor1Layout.SquareSectorId : Floor1Layout.WorkshopRowSectorId;
                Assert(!inHall || hall.Contains(station.Position), $"(i) Station '{station.Key}' stands in the tavern hall.");
                Assert(def.FindSector(station.Position).Id == home, $"(i) Station '{station.Key}' stands in sector {home}.");
                Assert(grid.TryGetRegion(station.Position, out int r) && r == hubRegion, $"(i) Station '{station.Key}' at {station.Position} is reachable from the Hub.");
                if (station.Kind == StationKind.TrainingDummy) { Assert(station.Radius > 0f, $"(i) Station '{station.Key}': a radius."); dummies++; kinds.Add(station.Kind); }
                else Assert(station.Radius > 0f && kinds.Add(station.Kind), $"(i) Station '{station.Key}': a radius, and the only {station.Kind}.");
            }
            Assert(kinds.Contains(StationKind.Forge) && kinds.Contains(StationKind.Still) && kinds.Contains(StationKind.DrillYard) && kinds.Contains(StationKind.Bar)
                && kinds.Contains(StationKind.Kitchen) && kinds.Contains(StationKind.BrewBarrel) && dummies == Floor1Layout.YardDummies.Count
                && def.Stations.Count == 6 + Floor1Layout.YardDummies.Count,
                "(i) Floor 1 has a forge and a still (Q2), the guildhall's drill yard and three training dummies (Epic 11, S3.4; Epic PLACES plan 4, Y.1), and the tavern hall's bar, kitchen and barrel (Epic PLACES plan 2).");

            // (e) building twice gives identical walkability and region labels
            var again = Rasterized(def);
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    Assert(grid.IsCellWalkable(x, y) == again.IsCellWalkable(x, y), $"(e) Walkability differs at cell ({x},{y}) between builds.");
                    var world = grid.CellToWorld(x, y);
                    bool a = grid.TryGetRegion(world, out int ra);
                    bool b = again.TryGetRegion(world, out int rb);
                    Assert(a == b && ra == rb, $"(e) Region label differs at cell ({x},{y}) between builds.");
                }
            }

            var cells = def.PartitionCells(1f);
            TestLog.Log($"[PASS] Test 7: Floor1 ({cells.X}x{cells.Y}) is one connected floor: {def.Sectors.Count} sectors, {doors} doorways >= 3 cells, {def.Stations.Count} stations, all entries reachable, deterministic.");
        }

        /// <summary>
        /// Floor 1 as the live map (Epic MAP Phase 3): enough spawn points and bunks, named doors that really are
        /// doors, and a hearth whose gathering ring keeps clear of every doorway and of the stall, so a crowd at
        /// the fire never jams a door. Bunks sit clear of the gate-to-hub lane through the Bunkhouse.
        /// </summary>
        private void ValidateFloor1LiveUse()
        {
            var def = Floor1Layout.Definition;
            const float HearthGatherRing = 2.0f;   // TravelToAnchorAction's perimeter distance
            const float DoorApron = 3.0f;          // room in front of a door that must stay clear
            const float LaneClearance = 1.5f;

            var grid = Rasterized(def);

            for (int i = 0; i < def.Sectors.Count; i++)
            {
                Assert(def.Sectors[i].Id < 64, $"Sector {def.Sectors[i].Name} id {def.Sectors[i].Id} must fit the 64-bit explored mask.");
            }

            for (int i = 0; i < Floor1Layout.Doors.Count; i++)
            {
                var door = Floor1Layout.Doors[i];
                Assert(grid.WorldToCell(door, out int dx, out int dy) && grid.IsCellWalkable(dx, dy), $"Door {i} at {door} is open.");
                bool joinsX = def.FindSector(door + Vec2.Left).Id != def.FindSector(door + Vec2.Right).Id;
                bool joinsY = def.FindSector(door + Vec2.Down).Id != def.FindSector(door + Vec2.Up).Id;
                Assert(joinsX || joinsY || IsBuildingDoor(def, door), $"Door {i} at {door} joins two sectors, or a building to its zone.");
            }

            int spawns = CountPois(def, PoiKind.SpawnPoint, Floor1Layout.RoadGateSectorId, grid);
            Assert(spawns == Floor1Layout.SpawnPointCount, $"Floor1 has {Floor1Layout.SpawnPointCount} spawn points in the Road Gate (found {spawns}).");
            int bunks = CountBeds(def, guild: false, Floor1Layout.SquareSectorId, grid); // bunks are furniture (Epic PLACES plan 1, F.2), in the square's bunkhouse (plan 2, M.3)
            Assert(bunks == Floor1Layout.BunkCount, $"Floor1 has {Floor1Layout.BunkCount} bunks in the bunkhouse (found {bunks}).");
            // A sleeper holds its bunk about 8 hours of the 24-hour day (Epic 10 Part 2, T2.3, D21): a bunk per resident
            Assert(bunks >= Simpiens.Core.Session.OutpostSession.DefaultCrawlerCount,
                $"Floor1 has a bunk per resident ({bunks} for {Simpiens.Core.Session.OutpostSession.DefaultCrawlerCount}).");
            // The guild's barracks (Epic 10 Part 2, W5.2, D62): a bunk kept for each member, in the guildhall
            int barracks = CountBeds(def, guild: true, Floor1Layout.GuildhallSectorId, grid);
            Assert(barracks == Floor1Layout.GuildBunkCount && barracks >= Simpiens.Simulation.Economy.GuildTuning.Default.MaxMembers,
                $"Floor1 has {Floor1Layout.GuildBunkCount} bunks in the guildhall's barracks, one per member (found {barracks}).");

            Assert(def.TryGetPoi(Floor1Layout.Hearth, out var hearth) && def.FindSector(hearth.Position).Id == Floor1Layout.SquareSectorId, "The hearth is in the Hub.");
            Assert(def.TryGetPoi(Floor1Layout.Stall, out var stall), "Floor1 has the stall.");
            float keepOut = HearthGatherRing + DoorApron;
            for (int i = 0; i < Floor1Layout.Doors.Count; i++)
            {
                float d = Vec2.Distance(hearth.Position, Floor1Layout.Doors[i]);
                Assert(d >= keepOut, $"The hearth's gathering ring must keep clear of door {i} at {Floor1Layout.Doors[i]} ({d:F1} < {keepOut:F1}).");
            }
            Assert(Vec2.Distance(hearth.Position, stall.Position) >= keepOut, "The hearth's gathering ring keeps clear of the stall.");

            // Walking lanes across the Hub: every pair of Hub doors, and every Hub door to the stall
            var hubDoors = new List<Vec2>();
            for (int i = 0; i < Floor1Layout.Doors.Count; i++)
            {
                var door = Floor1Layout.Doors[i];
                if (IsBuildingDoor(def, door)) continue; // a building's door, inside the square
                if (def.FindSector(door + new Vec2(-1f, -1f)).Id == Floor1Layout.SquareSectorId || def.FindSector(door + new Vec2(1f, 1f)).Id == Floor1Layout.SquareSectorId)
                {
                    hubDoors.Add(door);
                }
            }
            Assert(hubDoors.Count == 4, $"The Hub has 4 doors (found {hubDoors.Count}).");
            float laneKeepOut = HearthGatherRing + 1.0f;
            for (int i = 0; i < hubDoors.Count; i++)
            {
                float toStall = DistanceToSegment(hearth.Position, hubDoors[i], stall.Position);
                Assert(toStall >= laneKeepOut, $"The hearth ring keeps clear of the lane from {hubDoors[i]} to the stall ({toStall:F1} < {laneKeepOut:F1}).");
                for (int j = i + 1; j < hubDoors.Count; j++)
                {
                    float d = DistanceToSegment(hearth.Position, hubDoors[i], hubDoors[j]);
                    Assert(d >= laneKeepOut, $"The hearth ring keeps clear of the lane from {hubDoors[i]} to {hubDoors[j]} ({d:F1} < {laneKeepOut:F1}).");
                }
            }

            // No through-route crosses a bunkhouse now (Epic PLACES plan 2, M.3): its bunks keep clear of the way in from its door
            var door5 = Floor1Layout.HubBunkhouseDoor;
            var laneFrom = door5 + new Vec2(-3f, -1f);
            var laneTo = door5 + new Vec2(3f, -1f); // the strip inside the door, post to post
            for (int i = 0; i < def.Beds.Count; i++)
            {
                var p = def.Beds[i];
                float d = DistanceToSegment(p.Position, laneFrom, laneTo);
                Assert(p.Guild || d >= LaneClearance, $"Bunk '{p.Key}' at {p.Position} sits {d:F1} from the way in from the bunkhouse's door (needs {LaneClearance}).");
                // On the 24-hour day a sleeper lies in its bunk for hours, and paths don't see pawns: a bunk against the north
                // wall blocks the walkable strip there, the way to the hub door (Epic 10 Part 2, T4.2: it walled a crawler in)
                Assert(grid.WorldToCell(p.Position, out int bx, out int by) && grid.IsCellWalkable(bx, by + 1),
                    $"Bunk '{p.Key}' at {p.Position} sits against the wall, in the way to the hub door.");
            }

            TestLog.Log($"[PASS] Test 8: Floor1 is ready to go live: {spawns} spawn points, {bunks} bunks and {barracks} in the barracks, {Floor1Layout.Doors.Count} named doors, hearth ring clear of doors and stall.");
        }

        /// <summary>The map's beds for residents or the guild (Epic PLACES plan 1, F.2), each in its sector, walkable and 1.5 from the next.</summary>
        private static int CountBeds(MapDefinition def, bool guild, byte sectorId, StaticNavGrid grid)
        {
            int count = 0;
            for (int i = 0; i < def.Beds.Count; i++)
            {
                var p = def.Beds[i];
                if (p.Guild != guild) continue;
                Assert(def.FindSector(p.Position).Id == sectorId, $"Bed '{p.Key}' at {p.Position} lies in sector {sectorId}.");
                Assert(grid.WorldToCell(p.Position, out int x, out int y) && grid.IsCellWalkable(x, y), $"Bed '{p.Key}' at {p.Position} is walkable.");
                for (int j = 0; j < i; j++)
                {
                    if (def.Beds[j].Guild == guild) Assert(Vec2.Distance(p.Position, def.Beds[j].Position) >= 1.5f, $"Beds '{def.Beds[j].Key}' and '{p.Key}' are at least 1.5 apart.");
                }
                count++;
            }
            return count;
        }

        private static int CountPois(MapDefinition def, PoiKind kind, byte sectorId, StaticNavGrid grid)
        {
            int count = 0;
            for (int i = 0; i < def.Pois.Count; i++)
            {
                var p = def.Pois[i];
                if (p.Kind != kind) continue;
                Assert(def.FindSector(p.Position).Id == sectorId, $"POI '{p.Key}' at {p.Position} lies in sector {sectorId}.");
                Assert(grid.WorldToCell(p.Position, out int x, out int y) && grid.IsCellWalkable(x, y), $"POI '{p.Key}' at {p.Position} is walkable.");
                for (int j = 0; j < i; j++)
                {
                    var q = def.Pois[j];
                    if (q.Kind == kind) Assert(Vec2.Distance(p.Position, q.Position) >= 1.5f, $"POIs '{q.Key}' and '{p.Key}' are at least 1.5 apart.");
                }
                count++;
            }
            return count;
        }

        private static float DistanceToSegment(Vec2 point, Vec2 a, Vec2 b)
        {
            Vec2 ab = b - a;
            float t = ab.SqrMagnitude > 0f ? SimMath.Clamp01(Vec2.Dot(point - a, ab) / ab.SqrMagnitude) : 0f;
            return Vec2.Distance(point, a + ab * t);
        }

        /// <summary>The pens-only Dev Map: each of the 10 pens is a closed room holding its props.</summary>
        private void ValidateDevMapLayout()
        {
            var def = DevMapLayout.Definition;
            var grid = Rasterized(def);
            Assert(def.Sectors.Count == 11, $"The Dev Map has the 10 pen sectors and the building yard, got {def.Sectors.Count}.");

            const int pens = 10;
            var penRegions = new int[pens + 1];
            for (int i = 0; i < pens; i++)
            {
                var pen = def.Sectors[i];
                Assert(grid.TryGetRegion(pen.TargetPoint + new Vec2(0f, 1.5f), out penRegions[i]), $"Pen {pen.Name} interior is walkable.");
                for (int j = 0; j < i; j++)
                {
                    Assert(penRegions[i] != penRegions[j], $"Pens {def.Sectors[j].Name} and {pen.Name} must be sealed from each other.");
                }
            }
            for (int i = 0; i < def.ResourceNodes.Count; i++)
            {
                var n = def.ResourceNodes[i];
                byte sectorId = def.FindSector(n.Position).Id;
                Assert(sectorId >= 1 && sectorId <= 10, $"Node '{n.Key}' at {n.Position} is not inside a pen.");
                Assert(grid.TryGetRegion(n.Position, out int r) && r == penRegions[sectorId - 1], $"Node '{n.Key}' is not reachable inside its pen.");
            }

            // The building yard (Epic PLACES plan 1, B.2): sealed from every pen, its building and lot inside it
            Assert(def.TryGetSector(DevMapLayout.BuildingYardSectorId, out var yard) && grid.TryGetRegion(yard.TargetPoint, out penRegions[pens]), "The building yard is walkable.");
            for (int j = 0; j < pens; j++) Assert(penRegions[pens] != penRegions[j], $"The building yard is sealed from {def.Sectors[j].Name}.");
            Assert(def.Buildings.Count == 2 && def.TryGetBuilding(DevMapLayout.YardBarracks, out var barracks) && !barracks.IsLot && barracks.SectorId == yard.Id
                && def.TryGetBuilding(DevMapLayout.YardLot, out var lot) && lot.IsLot && lot.SectorId == yard.Id, "The yard holds its barracks and its empty lot.");

            TestLog.Log("[PASS] Test 9: Dev Map: 10 sealed pens, every prop inside and reachable within its pen; the building yard sealed, its barracks and lot inside.");
        }

        private static StaticNavGrid Rasterized(MapDefinition def)
        {
            var cells = def.PartitionCells(1f);
            var grid = new StaticNavGrid(cells.X, cells.Y, 1f);
            WallRasterizer.Rasterize(def, grid);
            grid.EnsureRegions();
            return grid;
        }

        /// <summary>Walkable cell pairs straddling the shared edge of two sectors (0 when they don't touch or no door).</summary>
        /// <summary>The door width between two zones, summed over their rectangles (Epic PLACES plan 2, M.2: a zone may have several).</summary>
        private static int DoorWidth(StaticNavGrid grid, in SectorDefinition a, in SectorDefinition b)
        {
            int width = 0;
            for (int i = 0; i < a.PartCount; i++)
                for (int j = 0; j < b.PartCount; j++) width += DoorWidth(grid, a.Part(i), b.Part(j));
            return width;
        }

        private static bool PartsOverlap(in SectorDefinition a, in SectorDefinition b)
        {
            for (int i = 0; i < a.PartCount; i++)
                for (int j = 0; j < b.PartCount; j++) if (a.Part(i).Overlaps(b.Part(j))) return true;
            return false;
        }

        /// <summary>Whether a door lies on a building's edge: the building's main door, joining it to its zone.</summary>
        private static bool IsBuildingDoor(MapDefinition def, Vec2 door)
        {
            for (int b = 0; b < def.Buildings.Count; b++)
                for (int d = 0; d < def.Buildings[b].Doors.Count; d++) if (def.Buildings[b].Doors[d] == door) return true;
            return false;
        }

        private static int DoorWidth(StaticNavGrid grid, RectF a, RectF b)
        {
            int width = 0;
            if (SimMath.Approximately(a.XMax, b.XMin) || SimMath.Approximately(b.XMax, a.XMin))
            {
                float edge = SimMath.Approximately(a.XMax, b.XMin) ? a.XMax : a.XMin;
                float yMin = SimMath.Max(a.YMin, b.YMin), yMax = SimMath.Min(a.YMax, b.YMax);
                for (float y = yMin + 0.5f; y < yMax; y += 1f)
                {
                    if (IsWalkable(grid, new Vec2(edge - 0.5f, y)) && IsWalkable(grid, new Vec2(edge + 0.5f, y))) width++;
                }
            }
            else if (SimMath.Approximately(a.YMax, b.YMin) || SimMath.Approximately(b.YMax, a.YMin))
            {
                float edge = SimMath.Approximately(a.YMax, b.YMin) ? a.YMax : a.YMin;
                float xMin = SimMath.Max(a.XMin, b.XMin), xMax = SimMath.Min(a.XMax, b.XMax);
                for (float x = xMin + 0.5f; x < xMax; x += 1f)
                {
                    if (IsWalkable(grid, new Vec2(x, edge - 0.5f)) && IsWalkable(grid, new Vec2(x, edge + 0.5f))) width++;
                }
            }
            return width;
        }

        private void ValidateLair(MapDefinition def, StaticNavGrid grid, int hubRegion, string key, Simpiens.Simulation.Creatures.CreatureKind kind, byte sectorId)
        {
            Assert(def.TryGetLair(key, out var lair) && lair.Kind == kind, $"(l) Lair '{key}' holds {kind}.");
            var sector = def.FindSector(lair.Position);
            Assert(sector.Id == sectorId && !sector.StartsExplored, $"(l) Lair '{key}' lies in shrouded sector {sectorId}, not {sector.Name}.");
            for (int slot = 0; slot < Simpiens.Simulation.Creatures.CreatureService.MaxPack; slot++)
            {
                var place = Simpiens.Simulation.Creatures.CreatureService.PlaceOf(lair.Position, slot);
                Assert(def.FindSector(place).Id == sectorId && grid.TryGetRegion(place, out int r) && r == hubRegion, $"(l) Lair '{key}''s place {slot} at {place} is walkable, in its sector, reached from the Hub.");
            }
            var definition = Simpiens.Simulation.Creatures.CreatureCatalog.Get(kind);
            bool inSight = false, pastLeash = false;
            for (int i = 0; i < def.ResourceNodes.Count; i++)
            {
                var n = def.ResourceNodes[i];
                if (def.FindSector(n.Position).Id != sectorId) continue;
                float d = Vec2.Distance(n.Position, lair.Position);
                if (d <= definition.Sight) inSight = true;
                if (d > definition.Leash) pastLeash = true;
            }
            Assert(inSight && pastLeash, $"(l) Lair '{key}' has a node in its kind's sight ({inSight}) and one past its leash ({pastLeash}).");
            for (int d = 0; d < Floor1Layout.Doors.Count; d++)
            {
                var door = Floor1Layout.Doors[d];
                bool opensOnIt = def.FindSector(door + new Vec2(0f, 0.5f)).Id == sectorId || def.FindSector(door - new Vec2(0f, 0.5f)).Id == sectorId
                    || def.FindSector(door + new Vec2(0.5f, 0f)).Id == sectorId || def.FindSector(door - new Vec2(0.5f, 0f)).Id == sectorId;
                if (!opensOnIt) continue;
                Assert(Vec2.Distance(door, lair.Position) > definition.Leash, $"(l) Lair '{key}' holds its sector's door at {door}.");
            }
        }

        /// <summary>
        /// (o) The Old Stair (Epic 10 Part 3, K10.1b, Q13): a shrouded sector at the floor's west edge, reached only through the
        /// Deep Seam; the sealed gate in it; the spinners' web and the Gatekeeper's lair, every place walkable and reached from the
        /// Hub, the gate's lair guarding the gate; its survey point out of every lair's reach and out of the web's sight and roam,
        /// while the way from the door to the gate crosses the web's reach; and no door held by any lair's reach.
        /// </summary>
        private void ValidateOldStair(MapDefinition def, StaticNavGrid grid, int hubRegion)
        {
            Assert(def.TryGetSector(Floor1Layout.OldStairSectorId, out var stair) && !stair.StartsExplored && !stair.Facility && stair.Hazard.Kind == HazardKind.None,
                "(o) The Old Stair is a shrouded sector, neither a facility nor a hazard.");
            Assert(stair.Bounds.XMin <= def.PlayableBounds.XMin, "(o) The Old Stair lies at the floor's west edge.");
            Assert(def.TryGetPoi(Floor1Layout.DescentGate, out var gate) && gate.Kind == PoiKind.DescentGate && def.FindSector(gate.Position).Id == stair.Id, "(o) The sealed gate is in the Old Stair.");
            Assert(def.TryGetLair(Floor1Layout.SpinnerWeb, out var web) && web.Kind == Simpiens.Simulation.Creatures.CreatureKind.CaveSpinner && !web.GuardsGate, "(o) The spinners' web.");
            Assert(def.TryGetLair(Floor1Layout.GateLair, out var keeper) && keeper.Kind == Simpiens.Simulation.Creatures.CreatureKind.Gatekeeper && keeper.GuardsGate, "(o) The Gatekeeper's lair guards the gate.");
            Assert(Vec2.Distance(keeper.Position, gate.Position) <= Simpiens.Simulation.Creatures.LairReach.Of(keeper), "(o) The gate lies within its keeper's reach.");
            int guarding = 0;
            for (int i = 0; i < def.Lairs.Count; i++) if (def.Lairs[i].GuardsGate) guarding++;
            Assert(guarding == 1, $"(o) One lair guards the gate, not {guarding}.");
            foreach (var lair in new[] { web, keeper })
            {
                var kind = Simpiens.Simulation.Creatures.CreatureCatalog.Get(lair.Kind);
                Assert(def.FindSector(lair.Position).Id == stair.Id, $"(o) {lair.Key} lies in the Old Stair.");
                for (int slot = 0; slot < kind.PackMax; slot++)
                {
                    var place = Simpiens.Simulation.Creatures.CreatureService.PlaceOf(lair.Position, slot);
                    Assert(def.FindSector(place).Id == stair.Id && grid.TryGetRegion(place, out int r) && r == hubRegion, $"(o) {lair.Key}'s place {slot} at {place} is walkable, in the Old Stair, reached from the Hub.");
                }
            }

            // The survey point (where a scout goes, its target point): out of every lair's reach, and out of the web's sight even from
            // the farthest a spinner roams (K10.6 found the centre, the target of a sector with no anchor radius, in the web's reach)
            var survey = stair.TargetPoint;
            Assert(survey == stair.Anchor, "(o) The Old Stair's scouts go to its anchor, inside the door.");
            Assert(grid.TryGetRegion(survey, out int sr) && sr == hubRegion, "(o) The survey point is reached from the Hub.");
            for (int i = 0; i < def.Lairs.Count; i++)
                Assert(!Simpiens.Simulation.Creatures.LairReach.Holds(def.Lairs[i], survey), $"(o) The survey point lies out of {def.Lairs[i].Key}'s reach.");
            var spinner = Simpiens.Simulation.Creatures.CreatureCatalog.Get(web.Kind);
            float roam = (float)(spinner.Leash * Simpiens.Simulation.Creatures.CreatureService.RoamShareOfLeash);
            Assert(Vec2.Distance(survey, web.Position) - roam >= spinner.Sight, $"(o) A spinner roaming its farthest ({roam}) can't see the survey point ({Vec2.Distance(survey, web.Position):0.0} from its heart, sight {spinner.Sight}).");

            // The way to the gate: the door, and the straight line from it to the keeper crossing the web's reach
            int stairDoors = 0;
            Vec2 stairDoor = default;
            for (int d = 0; d < Floor1Layout.Doors.Count; d++)
            {
                var door = Floor1Layout.Doors[d];
                bool west = def.FindSector(door - new Vec2(0.5f, 0f)).Id == stair.Id, east = def.FindSector(door + new Vec2(0.5f, 0f)).Id == Floor1Layout.DeepSeamSectorId;
                bool opens = west || def.FindSector(door + new Vec2(0.5f, 0f)).Id == stair.Id || def.FindSector(door + new Vec2(0f, 0.5f)).Id == stair.Id || def.FindSector(door - new Vec2(0f, 0.5f)).Id == stair.Id;
                if (!opens) continue;
                Assert(west && east, $"(o) The Old Stair's door at {door} opens on the Deep Seam.");
                stairDoors++;
                stairDoor = door;
            }
            Assert(stairDoors == 1, $"(o) The Old Stair has one door, not {stairDoors}.");
            bool crosses = false;
            for (int k = 0; k <= 20; k++)
            {
                var p = stairDoor + (keeper.Position - stairDoor) * (k / 20f);
                if (Simpiens.Simulation.Creatures.LairReach.Holds(web, p)) crosses = true;
            }
            Assert(crosses, "(o) The way from the door to the gate crosses the web's reach: the spinners hold the approach.");
            for (int i = 0; i < def.Lairs.Count; i++)
                for (int d = 0; d < Floor1Layout.Doors.Count; d++)
                    Assert(!Simpiens.Simulation.Creatures.LairReach.Holds(def.Lairs[i], Floor1Layout.Doors[d]), $"(o) {def.Lairs[i].Key} doesn't hold the door at {Floor1Layout.Doors[d]}.");
            TestLog.Log($"[PASS] (o) The Old Stair: shrouded at the floor's west edge behind the Deep Seam; the gate and its keeper; the web holding the approach, the survey point {Vec2.Distance(survey, web.Position):0.0} from its heart, out of its reach and sight.");
        }

        private static bool IsWalkable(StaticNavGrid grid, Vec2 world)
        {
            return grid.WorldToCell(world, out int x, out int y) && grid.IsCellWalkable(x, y);
        }

        private static void ExpectThrows(Action action, string what)
        {
            try
            {
                action();
            }
            catch (Exception)
            {
                return;
            }
            throw new Exception($"[MapDefinitionValidator] Expected the builder to reject {what}.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception($"[MapDefinitionValidator] Assertion failed: {message}");
        }
    }
}
