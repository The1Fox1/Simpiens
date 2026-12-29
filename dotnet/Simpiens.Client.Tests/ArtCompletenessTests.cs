using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Entities;
using Simpiens.Hosting;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Simulation;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.World;
using Simpiens.Testing.Sessions;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The art is complete (graphics V2): everything the frames carry that the scene draws has a visual in both view
    /// modes, every node on a shipped map has art of its own (not the missing art), and no catalogue row is dead.
    /// </summary>
    public class ArtCompletenessTests
    {
        public static TheoryData<string> Modes => new TheoryData<string> { "top-down", "isometric" };

        private static ArtCatalog Catalog(string mode) => mode == "top-down" ? ViewMode.TopDown.Catalog : ViewMode.Isometric.Catalog;

        /// <summary>The kinds the scene draws as entities; walls are the map's tiles, and the stall isn't an entity.</summary>
        private static readonly EntityType[] Drawn = { EntityType.Pawn, EntityType.Resource, EntityType.Anchor, EntityType.Bunk, EntityType.GuildBunk };

        [Theory]
        [MemberData(nameof(Modes))]
        public void EverythingTheFramesCarryHasArt(string mode)
        {
            var visuals = new EntityVisuals(Catalog(mode));
            foreach (var session in new[] { OutpostSession.SessionId, CanaryPenSession.SessionId })
            {
                using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed, s => s.AddSingleton<ISessionDefinition>(new CanaryPenSession()));
                sim.Respawn(session);
                var frame = TestFrames.Of(sim).Current;
                var seen = new HashSet<EntityType>();
                for (int i = 0; i < frame.Count; i++)
                {
                    ref readonly var entity = ref frame[i];
                    seen.Add(entity.Type);
                    if (entity.IsCrawler) Assert.False(visuals.Crawler(entity.VisualState).IsNone, $"{session}: a crawler {entity.VisualState} has no art.");
                    else if (entity.IsCreature) Assert.False(visuals.Creature(entity.Creature).IsNone, $"{session}: a {entity.Creature} has no art."); // Epic 10 Part 3, K2.5
                    else Assert.True(visuals.TryProp(entity, out _) == Drawn.Contains(entity.Type), $"{session}: {entity.Type} at {entity.Position}.");
                }
                if (session == OutpostSession.SessionId) Assert.Equal(Drawn.ToHashSet(), seen.Intersect(Drawn).ToHashSet()); // Floor 1 has every kind
            }
            foreach (AgentVisualState state in System.Enum.GetValues(typeof(AgentVisualState))) Assert.False(visuals.Crawler(state).IsNone, state.ToString());
        }

        /// <summary>Every station on a shipped map is drawn (Epic 10 Part 2, W1.6a): its own art once built, its plot before.</summary>
        [Theory]
        [MemberData(nameof(Modes))]
        public void EveryStationHasItsArtBuiltAndUnbuilt(string mode)
        {
            var visuals = new EntityVisuals(Catalog(mode));
            foreach (var map in new[] { Floor1Layout.Definition, Floor2Layout.Definition, DevMapLayout.Definition })
            {
                foreach (var station in map.Stations)
                {
                    Assert.False(visuals.Station(station.Kind, built: false).IsNone, $"{map.Name}: station '{station.Key}' has no plot.");
                    Assert.False(visuals.Station(station.Kind, built: true).IsNone, $"{map.Name}: station '{station.Key}' ({station.Kind}) has no art built.");
                    Assert.NotEqual(visuals.Station(station.Kind, built: false), visuals.Station(station.Kind, built: true));
                }
            }
            Assert.NotEmpty(Floor1Layout.Definition.Stations);
        }

        /// <summary>Every creature kind has art of its own (Epic 10 Part 3, K2.5), not the missing art, and every lair on a shipped map's kind with it.</summary>
        [Theory]
        [MemberData(nameof(Modes))]
        public void EveryCreatureKindHasItsOwnArt(string mode)
        {
            var catalog = Catalog(mode);
            var visuals = new EntityVisuals(catalog);
            foreach (var kind in Simpiens.Simulation.Creatures.CreatureCatalog.All)
            {
                var art = visuals.Creature(kind.Id);
                Assert.True(!art.IsNone && art != catalog.Missing, $"{mode}: {kind.Name} ('{kind.ArtKey}') has no art of its own.");
            }
            Assert.True(visuals.Creature(Simpiens.Simulation.Creatures.CreatureKind.None).IsNone);
            foreach (var map in new[] { Floor1Layout.Definition, Floor2Layout.Definition, DevMapLayout.Definition })
                foreach (var lair in map.Lairs) Assert.NotEqual(catalog.Missing, visuals.Creature(lair.Kind));
            Assert.NotEmpty(Floor1Layout.Definition.Lairs);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void EveryNodeOnAShippedMapHasItsOwnArt(string mode)
        {
            var catalog = Catalog(mode);
            var fallback = catalog.Missing;
            foreach (var map in new[] { Floor1Layout.Definition, Floor2Layout.Definition, DevMapLayout.Definition })
            {
                Assert.NotEmpty(map.ResourceNodes);
                foreach (var node in map.ResourceNodes)
                    Assert.True(catalog.Node(ItemCatalog.Get(node.Item)?.ArtKey) != fallback, $"{map.Name}: node '{node.Key}' yields {node.Item}, which has no node art (it draws the missing art).");
            }
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void EveryCatalogueRowIsUsed(string mode)
        {
            var catalog = Catalog(mode);
            var used = new HashSet<ArtId>
            {
                catalog.Id(ArtKeys.TileFloor), catalog.Id(ArtKeys.TileRock), catalog.Id(ArtKeys.TileWall), catalog.Id(ArtKeys.TileWallLow),
                catalog.Id(ArtKeys.PropHearth), catalog.Id(ArtKeys.PropBunk), catalog.Id(ArtKeys.SelectionRing), catalog.Missing,
            };
            if (catalog.TryId(ArtKeys.CrawlerShadow, out var shadow)) used.Add(shadow);
            foreach (var pk in new[] { ArtKeys.TileWallStonePillar, ArtKeys.TileWallLowStonePillar, ArtKeys.TileWallTimberPillar, ArtKeys.TileWallLowTimberPillar })
                if (catalog.TryId(pk, out var pid)) used.Add(pid);
            foreach (Simpiens.Simulation.Places.WallMaterial m in System.Enum.GetValues(typeof(Simpiens.Simulation.Places.WallMaterial)))
            {
                used.Add(catalog.Id(ArtKeys.TileWallOf(m))); // buildings' walls and floors (Epic PLACES plan 1, B.3)
                used.Add(catalog.Id(ArtKeys.TileWallLowOf(m)));
            }
            foreach (Simpiens.Simulation.Places.FloorMaterial m in System.Enum.GetValues(typeof(Simpiens.Simulation.Places.FloorMaterial))) used.Add(catalog.Id(ArtKeys.TileFloorOf(m)));
            for (int v = 0; v < BuildingSprites.PlankVariants; v++) used.Add(catalog.Id(ArtKeys.TileFloorPlanksVariant(v)));
            foreach (var kind in GroundSprites.Kinds) // the grounds' tiles (Epic PLACES plan 4, L.1)
                for (int v = 0; v < GroundSprites.Variants; v++) used.Add(catalog.Id(ArtKeys.Ground(kind, v)));
            foreach (var kind in GroundSprites.Kinds) // and their fringes (L.2)
                for (int side = 0; side < 4; side++) used.Add(catalog.Id(ArtKeys.Fringe(kind, (FloorSide)side)));
            for (int side = 0; side < 4; side++) used.Add(catalog.Id(ArtKeys.WallFoot((FloorSide)side))); // the walls' foot shadows (L.2)
            foreach (var kind in GroundSprites.Kinds) // the walls dressed (L.5)
                for (int v = 1; v <= WallSprites.Variants; v++) { used.Add(catalog.Id(ArtKeys.WallDressed(kind, false, v))); used.Add(catalog.Id(ArtKeys.WallDressed(kind, true, v))); }
            for (int size = 0; size < AmbientSprites.SmokeSizes; size++) used.Add(catalog.Id(ArtKeys.Smoke(size))); // ambient life (L.6)
            foreach (var kind in GroundSprites.Kinds)
                for (int v = 0; v < AmbientSprites.MoteVariants; v++) used.Add(catalog.Id(ArtKeys.Mote(kind, v)));
            used.Add(catalog.Id(ArtKeys.FaunaFirefly)); // ambient fauna (Epic LIFE-3, L8.4)
            used.Add(catalog.Id(ArtKeys.FaunaMoth));
            used.Add(catalog.Id(ArtKeys.FaunaMouse));
            foreach (var kind in GroundSprites.Kinds) // the scatter (L.4)
                foreach (var look in ScatterSprites.LooksOf(kind))
                    for (int v = 0; v < look.Variants; v++) used.Add(catalog.Id(ArtKeys.Scatter(kind, look.Class, v)));
            foreach (var row in Simpiens.Simulation.World.LandmarkTable.All) used.Add(catalog.Id(ArtKeys.Landmark(row.ArtKey))); // set pieces (L.7)
            used.Add(catalog.Id(ArtKeys.DecorSign)); // a building's sign (B.4)
            foreach (var row in Simpiens.Simulation.Places.FurnitureTable.All)
                if (row.Beds.Count == 0) used.Add(catalog.Id(ArtKeys.Furniture(row.ArtKey))); // furniture (F.5); a bunk is its bed's
            foreach (var row in Simpiens.Simulation.Places.DecorTable.All) used.Add(catalog.Id(ArtKeys.Decor(row.ArtKey))); // decor (Epic PLACES plan 4, E.1)
            used.Add(catalog.Id(ArtKeys.PropStall));
            used.Add(catalog.Id(ArtKeys.PropCaravan)); // the caravan walking the map (Epic 10 Part 2, D70)
            used.Add(new EntityVisuals(catalog).Cairn); // a body (Epic 10 Part 3, K5.8b)
            used.Add(catalog.Id(ArtKeys.FxShot)); // shots in flight (Epic 10 Part 3, K8.4a)
            used.Add(catalog.Id(ArtKeys.FxSpit));
            used.Add(catalog.Id(ArtKeys.FxBar)); // a boss's health bar (Epic 10 Part 3, K10.5b)
            foreach (Simpiens.Simulation.Skills.PartyRole role in System.Enum.GetValues(typeof(Simpiens.Simulation.Skills.PartyRole)))
                if (ArtKeys.Badge(role) != null) used.Add(catalog.Id(ArtKeys.Badge(role))); // a guild member's role badge (Epic 11, S5.8)
            used.Add(catalog.Id(ArtKeys.BadgeNamed)); // a named creature's mark (Epic 11, S7.7)
            foreach (Simpiens.Simulation.Life.Activity activity in System.Enum.GetValues(typeof(Simpiens.Simulation.Life.Activity)))
                if (activity != Simpiens.Simulation.Life.Activity.None) used.Add(catalog.Id(ArtKeys.Activity(activity))); // every activity has its icon (Epic LIFE-1 plan 3, V.4)
            used.Add(catalog.Id(ArtKeys.PropGate)); // the descent gate, sealed and breached (K10.5c)
            used.Add(catalog.Id(ArtKeys.PropGateOpen));
            foreach (Simpiens.Simulation.World.HazardKind kind in System.Enum.GetValues(typeof(Simpiens.Simulation.World.HazardKind)))
                if (kind != Simpiens.Simulation.World.HazardKind.None) used.Add(catalog.Id(ArtKeys.Hazard(kind))); // the hazards' animations (Epic 10 Part 2, D69)
            foreach (StationKind kind in System.Enum.GetValues(typeof(StationKind)))
                foreach (bool built in new[] { false, true }) used.Add(catalog.Id(ArtKeys.Station(kind, built)));
            foreach (var key in WornSprites.Keys)
                foreach (AgentVisualState state in System.Enum.GetValues(typeof(AgentVisualState))) used.Add(catalog.Id(ArtKeys.CrawlerWearing(state, key)));
            foreach (AgentVisualState state in System.Enum.GetValues(typeof(AgentVisualState))) used.Add(catalog.Id(ArtKeys.Crawler(state)));
            var visuals = new EntityVisuals(catalog);
            foreach (var kind in Simpiens.Simulation.Creatures.CreatureCatalog.All) used.Add(visuals.Creature(kind.Id)); // the creatures (Epic 10 Part 3, K2.5)
            foreach (var item in ItemCatalog.All)
            {
                used.Add(catalog.Node(item.ArtKey));
                used.Add(catalog.Picture(item.ArtKey, ItemPicture.Map));
                used.Add(catalog.Picture(item.ArtKey, ItemPicture.Carried));
            }
            var dead = catalog.Keys.Where(key => !used.Contains(catalog.Id(key))).ToList();
            Assert.True(dead.Count == 0, $"{mode}: rows nothing draws: {string.Join(", ", dead)}");
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void EveryItemCanStandInTheWorldAndBeCarried(string mode)
        {
            var catalog = Catalog(mode);
            foreach (var item in ItemCatalog.All)
            {
                foreach (var picture in new[] { ItemPicture.Map, ItemPicture.Carried })
                    Assert.True(catalog.Picture(item.ArtKey, picture) != catalog.Missing, $"{mode}: {item.Name} ('{item.ArtKey}') has no {picture} art.");
            }
        }

        [Fact]
        public void EveryItemHasAnIconAndTheIconsHaveNothingElse()
        {
            var icons = IconArtTable.Catalog;
            var used = new HashSet<ArtId> { icons.Missing };
            foreach (var item in ItemCatalog.All)
            {
                var icon = icons.Picture(item.ArtKey, ItemPicture.Icon);
                Assert.True(icon != icons.Missing, $"{item.Name} ('{item.ArtKey}') has no icon.");
                used.Add(icon);
                // A piece that comes in grades has an icon for each (Epic 10 Part 2, W4)
                for (byte grade = Grades.Fine; Grades.Graded(item.Id) && grade <= Grades.Masterwork; grade++)
                {
                    Assert.True(icons.TryId(ItemIcons.Of(item.Id, grade), out var graded) && graded != icon, $"{item.Name} has no {Grades.NameOf(grade)} icon.");
                    used.Add(graded);
                }
            }
            Assert.Equal(icons.Count, used.Count);
        }

        /// <summary>Items in the world (graphics V5): each view mode has the stall, a worn variant of every crawler state for each item worn on the head, and four display slots.</summary>
        [Theory]
        [MemberData(nameof(Modes))]
        public void TheStallAndWornGearHaveArt(string mode)
        {
            var catalog = Catalog(mode);
            var visuals = new EntityVisuals(catalog);
            Assert.False(visuals.Stall.IsNone);
            Assert.Equal(4, catalog.DisplaySlots.Count);
            foreach (var (key, look) in ItemArt.All)
            {
                if (look.Worn != Worn.Head) continue;
                var item = ItemCatalog.All.Single(i => i.ArtKey == key).Id;
                foreach (AgentVisualState state in System.Enum.GetValues(typeof(AgentVisualState)))
                    Assert.NotEqual(visuals.Crawler(state), visuals.Crawler(state, item));
            }
            Assert.Equal(visuals.Crawler(AgentVisualState.Idle), visuals.Crawler(AgentVisualState.Idle, Simpiens.Simulation.Economy.ItemType.None));
        }
    }
}
