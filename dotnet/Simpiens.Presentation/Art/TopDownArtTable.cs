using Simpiens.Presentation.Dressing;
using System.Collections.Generic;
using Simpiens.Entities;

namespace Simpiens.Presentation.Art
{
    /// <summary>
    /// Top-down's art as data (graphics V1; Epic CLIENT M0–M1): the generated 16x16 sprites at Unity's sizes, centred
    /// on their points. Sizes are in world units, at <see cref="TopDownProjection.BasePixelsPerUnit"/> art pixels each:
    /// crawlers 0.7 of a cell, resource nodes 0.8, the hearth, bunks and the ring 0.9. No shadow under crawlers.
    /// </summary>
    public static class TopDownArtTable
    {
        public const float CrawlerSize = 0.7f;
        public const float ResourceSize = 0.8f;
        public const float HearthSize = 0.9f;
        public const float BunkSize = 0.9f;

        /// <summary>The caravan's stride, both views (Epic 10 Part 2, D70).</summary>
        public const float CaravanFramesPerSecond = 4f;
        public const float SelectionRingSize = 0.9f;
        /// <summary>An item lying in the world (on the stall's counter), and the marker over its carrier: 8 texels at a whole 8 pixels.</summary>
        public const float ItemMapSize = 0.75f, CarriedSize = 0.5f;

        /// <summary>The hearth: a two-frame flame at 6 Hz and a subtle pulse (Unity's CampfireView).</summary>
        public const float HearthFramesPerSecond = 6f, HearthPulseRate = 4f, HearthPulseAmplitude = 0.03f;

        private const float Art = TopDownProjection.BasePixelsPerUnit;
        private const DrawSheet Sheet = DrawSheet.World;

        private static ArtCatalog Build()
        {
            var art = new ArtCatalog.Builder("top-down")
            {
                NameOffset = new Vec2(0f, 0.65f), NameHeight = 0f, // above the crawler (Unity's CameraController)
                CarryOffset = new Vec2(0.25f, 0.3f), CarryHeight = 0f, // over its pack, at its upper right
                BadgeOffset = new Vec2(-0.25f, 0.3f), BadgeHeight = 0f, // a role badge at its upper left (Epic 11, S5.8)
                ThoughtOffset = new Vec2(0f, 0.5f), ThoughtHeight = 0f, // what it is doing, over its head (Epic LIFE-1 plan 3, V.4)
                RideOffset = new Vec2(0f, 0.3f), RideHeight = 0f, // a carried crawler across its back, up the screen (Epic 10 Part 3, K5.8a)
                // On the stall's counter, its lower half: four goods as their 8x8 markers (a 12-px map sprite would cover it)
                DisplaySlots = new[] { (new Vec2(-0.69f, -0.22f), 0f), (new Vec2(-0.23f, -0.22f), 0f), (new Vec2(0.23f, -0.22f), 0f), (new Vec2(0.69f, -0.22f), 0f) },
                DisplayPicture = ItemPicture.Carried,
            };
            foreach (var kind in GroundSprites.Kinds) // the grounds' tiles, by variant (Epic PLACES plan 4, L.1)
                for (int v = 0; v < GroundSprites.Variants; v++) art.Add(ArtKeys.Ground(kind, v), Sheet, new[] { GroundSprites.Name(kind, v, isometric: false) }, 1f, 1f, Art);
            foreach (var kind in GroundSprites.Kinds) // and their fringes where two grounds meet (L.2)
                for (int side = 0; side < 4; side++) art.Add(ArtKeys.Fringe(kind, (FloorSide)side), Sheet, new[] { GroundSprites.FringeName(kind, (FloorSide)side, isometric: false) }, 1f, 1f, Art);
            for (int side = 0; side < 4; side++) art.Add(ArtKeys.WallFoot((FloorSide)side), Sheet, new[] { ShadowSprites.Name((FloorSide)side, isometric: false) }, 1f, 1f, Art); // the walls' foot shadows (L.2)
            foreach (var kind in GroundSprites.Kinds) // the stone walls dressed for their zone's ground (L.5): top-down's are flat, standing or not
                for (int v = 1; v <= WallSprites.Variants; v++)
                {
                    art.Add(ArtKeys.WallDressed(kind, low: false, v), Sheet, new[] { WallSprites.Name(kind, WallShape.Flat, v) }, 1f, 1f, Art);
                    art.Add(ArtKeys.WallDressed(kind, low: true, v), Sheet, new[] { WallSprites.Name(kind, WallShape.Flat, v) }, 1f, 1f, Art);
                }
            for (int size = 0; size < AmbientSprites.SmokeSizes; size++) // ambient life's smoke and motes (L.6), a pixel a pixel, hung at their height
            {
                var sprite = SpriteFor(AmbientSprites.SmokeName(size));
                art.Add(ArtKeys.Smoke(size), Sheet, new[] { sprite.Name }, sprite.Width / Art, sprite.Height / Art, Art);
            }
            foreach (var kind in GroundSprites.Kinds)
                for (int v = 0; v < AmbientSprites.MoteVariants; v++)
                {
                    var sprite = SpriteFor(AmbientSprites.MoteName(kind, v));
                    art.Add(ArtKeys.Mote(kind, v), Sheet, new[] { sprite.Name }, sprite.Width / Art, sprite.Height / Art, Art);
                }
            // Presentation-only 3-species ambient fauna (Epic LIFE-3, L8.4, A4)
            art.Add(ArtKeys.FaunaFirefly, Sheet, AmbientFaunaSprites.FireflyFrames, 3f / Art, 3f / Art, Art, framesPerSecond: 2f)
               .Add(ArtKeys.FaunaMoth, Sheet, AmbientFaunaSprites.MothFrames, 3f / Art, 2f / Art, Art, framesPerSecond: 8f)
               .Add(ArtKeys.FaunaMouse, Sheet, AmbientFaunaSprites.MouseFrames, 4f / Art, 2f / Art, Art, framesPerSecond: 10f);
            foreach (var kind in GroundSprites.Kinds) // the scatter (L.4), a pixel a pixel, centred on its point
                foreach (var look in ScatterSprites.LooksOf(kind))
                    for (int v = 0; v < look.Variants; v++)
                    {
                        var sprite = ScatterSprites.Get(kind, look.Class, v);
                        art.Add(ArtKeys.Scatter(kind, look.Class, v), Sheet, ScatterSprites.FramesOf(kind, look, v), sprite.Width / Art, sprite.Height / Art, Art,
                            framesPerSecond: look.Sways ? AmbientLife.SwayFramesPerSecond : 0f); // a plant sways in the wind (L.6)
                    }
            art.Add(ArtKeys.TileFloor, Sheet, new[] { "Map_Floor" }, 1f, 1f, Art)
               .Add(ArtKeys.TileRock, Sheet, new[] { "Map_Rock" }, 1f, 1f, Art)
               .Add(ArtKeys.TileWall, Sheet, new[] { "Obstacle_StoneWall" }, 1f, 1f, Art)
               .Add(ArtKeys.TileWallLow, Sheet, new[] { "Obstacle_StoneWall" }, 1f, 1f, Art) // top-down's walls are flat
               // Buildings' walls and floors (Epic PLACES plan 1, B.3)
               .Add(ArtKeys.TileWallTimber, Sheet, new[] { BuildingSprites.TimberWall }, 1f, 1f, Art)
               .Add(ArtKeys.TileWallLowTimber, Sheet, new[] { BuildingSprites.TimberWall }, 1f, 1f, Art)
               .Add(ArtKeys.TileWallFoundations, Sheet, new[] { BuildingSprites.Foundations }, 1f, 1f, Art)
               .Add(ArtKeys.TileFloorPlanks, Sheet, new[] { BuildingSprites.PlankFloor }, 1f, 1f, Art)
               .Add(ArtKeys.TileFloorPlanksVariant(1), Sheet, new[] { BuildingSprites.PlankName(false, 1) }, 1f, 1f, Art)
               .Add(ArtKeys.TileFloorPlanksVariant(2), Sheet, new[] { BuildingSprites.PlankName(false, 2) }, 1f, 1f, Art)
               .Add(ArtKeys.TileFloorPlanksVariant(3), Sheet, new[] { BuildingSprites.PlankName(false, 3) }, 1f, 1f, Art)
               .Add(ArtKeys.TileFloorBare, Sheet, new[] { BuildingSprites.BareFloor }, 1f, 1f, Art)
               .Add(ArtKeys.DecorSign, Sheet, new[] { BuildingSprites.Sign }, 1f, 1f, Art) // B.4
               // Furniture (Epic PLACES plan 1, F.5): a cell each, the bench two
               .Add(ArtKeys.Furniture("table"), Sheet, new[] { FurnitureSprites.Table }, 1f, 1f, Art)
               .Add(ArtKeys.Furniture("stool"), Sheet, new[] { FurnitureSprites.Stool }, 1f, 1f, Art)
               .Add(ArtKeys.Furniture("chair"), Sheet, new[] { FurnitureSprites.Chair }, 1f, 1f, Art)
               .Add(ArtKeys.Furniture("bench"), Sheet, new[] { FurnitureSprites.Bench }, 2f, 1f, Art)
               // Decor (Epic PLACES plan 4, E.1): a cell each; the rug seen from above
               .Add(ArtKeys.Decor("lantern"), Sheet, new[] { DecorSprites.Lantern }, 1f, 1f, Art)
               .Add(ArtKeys.Decor("torch"), Sheet, new[] { DecorSprites.Torch }, 1f, 1f, Art)
               .Add(ArtKeys.Decor("banner"), Sheet, new[] { DecorSprites.Banner }, 1f, 1f, Art)
               .Add(ArtKeys.Decor("rug"), Sheet, new[] { DecorSprites.Rug }, 2f, 1.375f, Art) // laid on the floor at its footprint (E.2)
               .Add(ArtKeys.Decor("plant"), Sheet, new[] { DecorSprites.Plant }, 1f, 1f, Art)
               .Add(ArtKeys.Decor("trophy"), Sheet, new[] { DecorSprites.Trophy }, 1f, 1f, Art)
               .Add(ArtKeys.PropHearth, Sheet, new[] { "Anchor_Campfire_0", "Anchor_Campfire_1" }, HearthSize, HearthSize, Art,
                   framesPerSecond: HearthFramesPerSecond, pulseRate: HearthPulseRate, pulseAmplitude: HearthPulseAmplitude)
               .Add(ArtKeys.PropBunk, Sheet, new[] { "Anchor_Bunk" }, BunkSize, BunkSize, Art)
               .Add(ArtKeys.PropStall, Sheet, new[] { "Prop_Stall" }, 2f, 1f, Art) // two cells by one
               .Add(ArtKeys.PropCairn, Sheet, new[] { "Prop_Cairn" }, 1f, 1f, Art) // a body (Epic 10 Part 3, K5.8b)
               // The stations (Epic 10 Part 2, W1.6a): a cell each at the art's own 16 pixels a unit, as isometric's
               .Add(ArtKeys.PropForge, Sheet, new[] { "Prop_Forge" }, 1f, 1f, Art)
               .Add(ArtKeys.PropStill, Sheet, new[] { "Prop_Still" }, 1f, 1f, Art)
               .Add(ArtKeys.PropStationPlot, Sheet, new[] { "Prop_StationPlot" }, 1f, 1f, Art)
               .Add(ArtKeys.PropDrillYard, Sheet, new[] { "Prop_DrillYard" }, 1f, 1f, Art) // Epic 11, S3.4
               .Add(ArtKeys.PropBar, Sheet, new[] { "Prop_Bar" }, 1f, 1f, Art) // Epic LIFE-1 plan 2, T.3; the bar since Epic PLACES plan 2, V.1
               .Add(ArtKeys.PropBrewBarrel, Sheet, new[] { HallSprites.BrewBarrel }, 1f, 1f, Art) // Epic PLACES plan 2, V.1
               .Add(ArtKeys.PropKitchen, Sheet, new[] { HallSprites.Kitchen }, 1f, 1f, Art) // Epic PLACES plan 2, V.1
               .Add(ArtKeys.PropTrainingDummy, Sheet, new[] { HallSprites.TrainingDummy }, 1f, 1f, Art) // Epic PLACES plan 4, Y.1
               .Add(ArtKeys.SelectionRing, Sheet, new[] { "Selection_Ring" }, SelectionRingSize, SelectionRingSize, Art)
               // The trade caravan (Epic 10 Part 2, the stretch, D70): a porter and its cart, walking
               .Add(ArtKeys.PropCaravan, Sheet, HazardSprites.Names(CaravanSprites.Name, CaravanSprites.Frames), 1f, 1f, Art, framesPerSecond: CaravanFramesPerSecond)
               // The hazards' animations (Epic 10 Part 2, the stretch, D69): their frames run at HazardEffects' rates
               .Add(ArtKeys.FxFoulAir, Sheet, HazardSprites.Names(HazardSprites.PuffName, HazardSprites.PuffFrames), 1.5f, 1.5f, Art, framesPerSecond: HazardEffects.PuffFramesPerSecond)
               .Add(ArtKeys.FxFallingRock, Sheet, HazardSprites.Names(HazardSprites.RockName, HazardSprites.RockFrames), 1f, 1f, Art, framesPerSecond: HazardEffects.RockFramesPerSecond)
               .Add(ArtKeys.FxFlood, Sheet, HazardSprites.Names(HazardSprites.RippleName, HazardSprites.RippleFrames), 1.5f, 1.5f, Art, framesPerSecond: HazardEffects.RippleFramesPerSecond)
               .Add(ArtKeys.FxBitingChill, Sheet, HazardSprites.Names(HazardSprites.ChillName, HazardSprites.ChillFrames), 1.5f, 1.5f, Art, framesPerSecond: HazardEffects.PuffFramesPerSecond)
               // Shots in flight (Epic 10 Part 3, K8.4a): eight pixels, at the art's sixteen a unit
               .Add(ArtKeys.FxShot, Sheet, new[] { ShotSprites.ShotName }, 0.5f, 0.5f, Art)
               .Add(ArtKeys.FxSpit, Sheet, new[] { ShotSprites.SpitName }, 0.5f, 0.5f, Art)
               // A boss's health bar (Epic 10 Part 3, K10.5b): twelve pixels by one and a half, for a creature a crawler's size
               .Add(ArtKeys.FxBar, Sheet, new[] { BarSprites.Name }, 0.75f, 0.1f, Art)
               // A guild member's role badge (Epic 11, S5.8): seven pixels, at the art's sixteen a unit
               .Add(ArtKeys.BadgeFront, Sheet, new[] { BadgeSprites.Front }, BadgeSprites.Size / 16f, BadgeSprites.Size / 16f, Art)
               .Add(ArtKeys.BadgeBack, Sheet, new[] { BadgeSprites.Back }, BadgeSprites.Size / 16f, BadgeSprites.Size / 16f, Art)
               .Add(ArtKeys.BadgeCarrier, Sheet, new[] { BadgeSprites.Carrier }, BadgeSprites.Size / 16f, BadgeSprites.Size / 16f, Art)
               .Add(ArtKeys.BadgeLeader, Sheet, new[] { BadgeSprites.Leader }, BadgeSprites.Size / 16f, BadgeSprites.Size / 16f, Art)
               .Add(ArtKeys.BadgeScout, Sheet, new[] { BadgeSprites.Scout }, BadgeSprites.Size / 16f, BadgeSprites.Size / 16f, Art)
               .Add(ArtKeys.BadgeNamed, Sheet, new[] { BadgeSprites.Named }, BadgeSprites.Size / 16f, BadgeSprites.Size / 16f, Art) // a named creature's mark (Epic 11, S7.7)
               // The descent gate (Epic 10 Part 3, K10.5c): two cells, sealed or breached
               .Add(ArtKeys.PropGate, Sheet, new[] { GateSprites.Sealed }, 2f, 2f, Art)
               .Add(ArtKeys.PropGateOpen, Sheet, new[] { GateSprites.Open }, 2f, 2f, Art)
               .Add(ArtKeys.Missing, Sheet, new[] { MissingArt.Name }, 1f, 1f, Art);
            foreach (var (key, sprite) in Nodes) art.Add(key, Sheet, new[] { sprite }, ResourceSize, ResourceSize, Art);
            foreach (var (state, sprites) in Crawlers) art.Add(ArtKeys.Crawler(state), Sheet, sprites, CrawlerSize, CrawlerSize, Art);
            // What a crawler is doing with its free time, over its head (Epic LIFE-1 plan 3, V.4): one icon an activity
            foreach (Simpiens.Simulation.Life.Activity activity in System.Enum.GetValues(typeof(Simpiens.Simulation.Life.Activity)))
                if (activity != Simpiens.Simulation.Life.Activity.None)
                    art.Add(ArtKeys.Activity(activity), Sheet, new[] { ActivitySprites.Name(activity) }, ActivitySprites.Size / 16f, ActivitySprites.Size / 16f, Art);
            // The creatures (Epic 10 Part 3, K2.5): a crawler's canvas at a crawler's size, so their pixels match
            // A boss on its bigger canvas at the same scale (K10.5a)
            foreach (var (key, framesPerSecond) in Creatures)
            {
                float size = CrawlerSize * CreatureSprites.SizeOf(key) / CreatureSprites.Size;
                art.Add(ArtKeys.Creature(key), Sheet, CreatureSprites.Names(key), size, size, Art, framesPerSecond: framesPerSecond);
            }
            foreach (var key in WornSprites.Keys)
                foreach (var (state, sprites) in Crawlers)
                    art.Add(ArtKeys.CrawlerWearing(state, key), Sheet, new[] { WornSprites.Name(sprites[0], key), WornSprites.Name(sprites[1], key) }, CrawlerSize, CrawlerSize, Art);
            foreach (var key in ItemSprites.Keys)
            {
                art.Add(ArtKeys.Item(key, ItemPicture.Map), Sheet, new[] { ItemSprites.MapName(key) }, ItemMapSize, ItemMapSize, Art);
                art.Add(ArtKeys.Item(key, ItemPicture.Carried), Sheet, new[] { ItemSprites.CarriedName(key) }, CarriedSize, CarriedSize, Art);
            }
            // Set pieces (Epic PLACES plan 4, L.7): a pixel a pixel, centred on their point
            foreach (var row in Simpiens.Simulation.World.LandmarkTable.All)
            {
                var sprite = LandmarkSprites.Named(IsometricArtTable.LandmarkSpriteName(row.Kind));
                art.Add(ArtKeys.Landmark(row.ArtKey), Sheet, new[] { sprite.Name }, sprite.Width / Art, sprite.Height / Art, Art);
            }
            return art.Build();
        }

        /// <summary>
        /// The resource nodes, by their items' art keys (rations grow on the berry bush); an item whose key has no row
        /// draws the missing art. Shared with isometric, which stands the same sprites on their feet.
        /// </summary>
        public static IReadOnlyList<(string Key, string Sprite)> Nodes { get; } = new[]
        {
            (ArtKeys.Node("ration"), "Resource_BerryBush"),
            (ArtKeys.Node("iron-ore"), "Resource_OreVein"),
            (ArtKeys.Node("medicinal-herb"), "Resource_HerbPatch"),
            (ArtKeys.Node("glowstone"), "Resource_Glowstone"),
            (ArtKeys.Node("darkstone-ore"), "Resource_DarkstoneVein"),
            (ArtKeys.Node("pale-moss"), "Resource_PaleMoss"),
        };

        /// <summary>
        /// Each creature kind's row, by its art key (Epic 10 Part 3, K2.5): how fast its frames run while it moves (a rat
        /// scuttles, a beetle plods); still, it holds its first. Derived from <see cref="Simpiens.Simulation.Creatures.CreatureCatalog.All"/>.
        /// </summary>
        public static IReadOnlyList<(string Key, float FramesPerSecond)> Creatures { get; } = BuildCreatures();

        private static (string Key, float FramesPerSecond)[] BuildCreatures()
        {
            var all = Simpiens.Simulation.Creatures.CreatureCatalog.All;
            var rows = new (string Key, float FramesPerSecond)[all.Count];
            for (int i = 0; i < all.Count; i++)
            {
                string key = all[i].ArtKey;
                float fps = key switch
                {
                    "burrow-rat" => 8f,
                    "stone-beetle" => 4f,
                    "cave-spinner" => 6f,
                    "matriarch" => 8f,
                    "gatekeeper" => 2f,
                    "crypt-stalker" => 8f,
                    "obsidian-golem" => 3f,
                    "warden-of-the-deep" => 2f,
                    _ => 6f,
                };
                rows[i] = (key, fps);
            }
            return rows;
        }

        /// <summary>Each crawler state's two frames (<see cref="CrawlerFrames"/>). Shared with isometric.</summary>
        public static IReadOnlyList<(AgentVisualState State, string[] Sprites)> Crawlers => CrawlerFrames.All;

        // Last: static fields initialize in the order they are written, and the build reads the rows above
        public static ArtCatalog Catalog { get; } = Build();

        /// <summary>An ambient sprite by its name (L.6).</summary>
        private static PixelSprite SpriteFor(string name)
        {
            foreach (var sprite in AmbientSprites.All) if (sprite.Name == name) return sprite;
            throw new System.ArgumentException("No ambient sprite " + name);
        }
    }
}
