using Simpiens.Presentation.Art.Baked;
using Simpiens.Presentation.Dressing;
namespace Simpiens.Presentation.Art
{
    /// <summary>
    /// Isometric's art as data (graphics V1; M3 design D5): the placeholders on 32x16 tiles. Floor tiles are centred on
    /// their cells; walls, props and crawlers stand on their feet, at one art pixel per pixel of their 16x16 sprites
    /// (sizes here are art pixels). Everything is drawn from the world sheet, one batch.
    /// </summary>
    public static class IsometricArtTable
    {
        /// <summary>A 16x16 sprite's feet: the bottom of its last drawn row (row 14).</summary>
        public const float FeetPivot = 15f / 16f;

        /// <summary>A shot's pivot: centred so trajectory rotation spins around the bolt/spit itself (elevation is carried by <see cref="DrawItem.Z"/>).</summary>
        public const float ShotPivot = 0.5f;

        /// <summary>A legacy 16x16 sprite standing in the Tactics Ogre 64x32 world, scaled crisply at integer 2x until ART-4 replaces it.</summary>
        private const float Standing = 32f;
        private const float LegacyScale = 2f;
        private const DrawSheet Sheet = DrawSheet.World;

        public static ArtCatalog Catalog { get; } = Build();

        private static ArtCatalog Build()
        {
            const int tileW = IsometricSprites.TileWidth, tileH = IsometricSprites.TileHeight;
            var art = new ArtCatalog.Builder("isometric")
            {
                NameOffset = Vec2.Zero, NameHeight = 1.55f, // over the head of a 32x48 Tactics Ogre crawler (ART-3)
                CarryOffset = Vec2.Zero, CarryHeight = 1.65f, // centred over the head
                BadgeOffset = new Vec2(-0.36f, 0.36f), BadgeHeight = 1.32f, // a role badge beside the head, to its left on screen (Epic 11, S5.8)
                ThoughtOffset = new Vec2(0.36f, -0.36f), ThoughtHeight = 1.32f, // what it is doing, beside the head to its right on screen (Epic LIFE-1 plan 3, V.4)
                RideOffset = Vec2.Zero, RideHeight = 0.72f, // a carried crawler across the shoulders (Epic 10 Part 3, K5.8a)
                // Along the counter's front edge, neatly spaced with crisp wares (ART-3)
                DisplaySlots = new[] { (new Vec2(-0.46f, 0.46f), 0.46f), (new Vec2(-0.15f, 0.15f), 0.46f), (new Vec2(0.15f, -0.15f), 0.46f), (new Vec2(0.46f, -0.46f), 0.46f) },
                DisplayPicture = ItemPicture.Carried,
            };
            foreach (var kind in GroundSprites.Kinds) // the grounds' tiles, by variant (Epic PLACES plan 4, L.1)
                for (int v = 0; v < GroundSprites.Variants; v++) art.Add(ArtKeys.Ground(kind, v), Sheet, new[] { GroundSprites.Name(kind, v, isometric: true) }, tileW, tileH);
            foreach (var kind in GroundSprites.Kinds) // and their fringes where two grounds meet (L.2)
                for (int side = 0; side < 4; side++) art.Add(ArtKeys.Fringe(kind, (FloorSide)side), Sheet, new[] { GroundSprites.FringeName(kind, (FloorSide)side, isometric: true) }, tileW, tileH);
            for (int side = 0; side < 4; side++) art.Add(ArtKeys.WallFoot((FloorSide)side), Sheet, new[] { ShadowSprites.Name((FloorSide)side, isometric: true) }, tileW, tileH); // the walls' foot shadows (L.2)
            foreach (var kind in GroundSprites.Kinds) // the stone walls dressed for their zone's ground (L.5), risen as the plain wall
                for (int v = 1; v <= WallSprites.Variants; v++)
                {
                    art.Add(ArtKeys.WallDressed(kind, low: false, v), Sheet, new[] { WallSprites.Name(kind, WallShape.Full, v) }, tileW, tileH + IsometricSprites.WallRise, pivotY: IsometricSprites.BlockPivotY(tileH, IsometricSprites.WallRise));
                    art.Add(ArtKeys.WallDressed(kind, low: true, v), Sheet, new[] { WallSprites.Name(kind, WallShape.Low, v) }, tileW, tileH + IsometricSprites.LowWallRise, pivotY: IsometricSprites.BlockPivotY(tileH, IsometricSprites.LowWallRise));
                }
            for (int size = 0; size < AmbientSprites.SmokeSizes; size++) // ambient life's smoke and motes (L.6), scaled crisply to 64x32
            {
                var sprite = SpriteFor(AmbientSprites.SmokeName(size));
                art.Add(ArtKeys.Smoke(size), Sheet, new[] { sprite.Name }, sprite.Width * LegacyScale, sprite.Height * LegacyScale);
            }
            foreach (var kind in GroundSprites.Kinds)
                for (int v = 0; v < AmbientSprites.MoteVariants; v++)
                {
                    var sprite = SpriteFor(AmbientSprites.MoteName(kind, v));
                    art.Add(ArtKeys.Mote(kind, v), Sheet, new[] { sprite.Name }, sprite.Width * LegacyScale, sprite.Height * LegacyScale);
                }
            // Presentation-only 3-species ambient fauna (Epic LIFE-3, L8.4, A4)
            art.Add(ArtKeys.FaunaFirefly, Sheet, AmbientFaunaSprites.FireflyFrames, 3f * LegacyScale, 3f * LegacyScale, framesPerSecond: 2f)
               .Add(ArtKeys.FaunaMoth, Sheet, AmbientFaunaSprites.MothFrames, 3f * LegacyScale, 2f * LegacyScale, framesPerSecond: 8f)
               .Add(ArtKeys.FaunaMouse, Sheet, AmbientFaunaSprites.MouseFrames, 4f * LegacyScale, 2f * LegacyScale, pivotY: 0.85f, framesPerSecond: 10f);
            foreach (var kind in GroundSprites.Kinds) // the scatter (L.4), scaled cleanly 2x to 64x32 until ART-4 native scatter
                foreach (var look in ScatterSprites.LooksOf(kind))
                    for (int v = 0; v < look.Variants; v++)
                    {
                        var sprite = ScatterSprites.Get(kind, look.Class, v);
                        art.Add(ArtKeys.Scatter(kind, look.Class, v), Sheet, ScatterSprites.FramesOf(kind, look, v), sprite.Width * LegacyScale, sprite.Height * LegacyScale, pivotY: look.Stands ? (sprite.Height - 0.5f) / sprite.Height : 0.5f,
                            framesPerSecond: look.Sways ? AmbientLife.SwayFramesPerSecond : 0f); // a plant sways in the wind (L.6)
                    }
            art.Add(ArtKeys.TileFloor, Sheet, new[] { "Iso_Floor" }, tileW, tileH)
               .Add(ArtKeys.TileRock, Sheet, new[] { "Iso_Rock" }, tileW, tileH);
            AddOrBaked(art, ArtKeys.TileWall, new[] { "Iso_Wall" }, tileW, tileH + IsometricSprites.WallRise, pivotY: IsometricSprites.BlockPivotY(tileH, IsometricSprites.WallRise));
            AddOrBaked(art, ArtKeys.TileWallLow, new[] { "Iso_Wall_Low" }, tileW, tileH + IsometricSprites.LowWallRise, pivotY: IsometricSprites.BlockPivotY(tileH, IsometricSprites.LowWallRise));
            // Buildings' walls and floors (Epic PLACES plan 1, B.3): risen as the stone's, a lot's foundations low
            AddOrBaked(art, ArtKeys.TileWallTimber, new[] { BuildingSprites.IsoTimberWall }, tileW, tileH + IsometricSprites.WallRise, pivotY: IsometricSprites.BlockPivotY(tileH, IsometricSprites.WallRise));
            AddOrBaked(art, ArtKeys.TileWallLowTimber, new[] { BuildingSprites.IsoTimberWallLow }, tileW, tileH + IsometricSprites.LowWallRise, pivotY: IsometricSprites.BlockPivotY(tileH, IsometricSprites.LowWallRise));
            AddOrBaked(art, ArtKeys.TileWallStonePillar, new[] { "Iso_Wall" }, tileW, tileH + IsometricSprites.WallRise, pivotY: IsometricSprites.BlockPivotY(tileH, IsometricSprites.WallRise));
            AddOrBaked(art, ArtKeys.TileWallLowStonePillar, new[] { "Iso_Wall_Low" }, tileW, tileH + IsometricSprites.LowWallRise, pivotY: IsometricSprites.BlockPivotY(tileH, IsometricSprites.LowWallRise));
            AddOrBaked(art, ArtKeys.TileWallTimberPillar, new[] { BuildingSprites.IsoTimberWall }, tileW, tileH + IsometricSprites.WallRise, pivotY: IsometricSprites.BlockPivotY(tileH, IsometricSprites.WallRise));
            AddOrBaked(art, ArtKeys.TileWallLowTimberPillar, new[] { BuildingSprites.IsoTimberWallLow }, tileW, tileH + IsometricSprites.LowWallRise, pivotY: IsometricSprites.BlockPivotY(tileH, IsometricSprites.LowWallRise));
            art.Add(ArtKeys.TileWallFoundations, Sheet, new[] { BuildingSprites.IsoFoundations }, tileW, tileH + BuildingSprites.FoundationsRise, pivotY: IsometricSprites.BlockPivotY(tileH, BuildingSprites.FoundationsRise))
               .Add(ArtKeys.TileFloorPlanks, Sheet, new[] { BuildingSprites.IsoPlankFloor }, tileW, tileH)
               .Add(ArtKeys.TileFloorPlanksVariant(1), Sheet, new[] { BuildingSprites.PlankName(true, 1) }, tileW, tileH)
               .Add(ArtKeys.TileFloorPlanksVariant(2), Sheet, new[] { BuildingSprites.PlankName(true, 2) }, tileW, tileH)
               .Add(ArtKeys.TileFloorPlanksVariant(3), Sheet, new[] { BuildingSprites.PlankName(true, 3) }, tileW, tileH)
               .Add(ArtKeys.TileFloorBare, Sheet, new[] { BuildingSprites.IsoBareFloor }, tileW, tileH);
            AddOrBaked(art, ArtKeys.DecorSign, new[] { BuildingSprites.Sign }, Standing, Standing, pivotY: FeetPivot); // B.4: standing as the hearth does
            // Furniture (Epic PLACES plan 1, F.5): standing as the hearth does, the bench two cells wide
            AddOrBaked(art, ArtKeys.Furniture("table"), new[] { FurnitureSprites.Table }, Standing, Standing, pivotY: FeetPivot);
            AddOrBaked(art, ArtKeys.Furniture("stool"), new[] { FurnitureSprites.Stool }, Standing, Standing, pivotY: FeetPivot);
            AddOrBaked(art, ArtKeys.Furniture("chair"), new[] { FurnitureSprites.Chair }, Standing, Standing, pivotY: FeetPivot);
            AddOrBaked(art, ArtKeys.Furniture("bench"), new[] { FurnitureSprites.Bench }, 2f * Standing, Standing, pivotY: FeetPivot);
            // Decor (Epic PLACES plan 4, E.1): standing as furniture does; the rug seen from above
            AddOrBaked(art, ArtKeys.Decor("lantern"), new[] { DecorSprites.Lantern }, Standing, Standing, pivotY: FeetPivot);
            AddOrBaked(art, ArtKeys.Decor("torch"), new[] { DecorSprites.Torch }, Standing, Standing, pivotY: FeetPivot);
            AddOrBaked(art, ArtKeys.Decor("banner"), new[] { DecorSprites.Banner }, Standing, Standing, pivotY: FeetPivot);
            AddOrBaked(art, ArtKeys.Decor("rug"), new[] { DecorSprites.IsoRug }, DecorSprites.IsoRugWidth, DecorSprites.IsoRugHeight); // native 2:1 iso rug (ART-1, zero affine shear)
            AddOrBaked(art, ArtKeys.Decor("plant"), new[] { DecorSprites.Plant }, Standing, Standing, pivotY: FeetPivot);
            AddOrBaked(art, ArtKeys.Decor("trophy"), new[] { DecorSprites.Trophy }, Standing, Standing, pivotY: FeetPivot);
            AddOrBaked(art, ArtKeys.PropHearth, new[] { "Anchor_Campfire_0", "Anchor_Campfire_1" }, 36f, 36f, pivotY: FeetPivot,
                framesPerSecond: TopDownArtTable.HearthFramesPerSecond); // crisp flame frames proportional to 32x48 crawlers (ART-3)
            AddOrBaked(art, ArtKeys.PropBunk, new[] { "Iso_Bunk" }, IsometricSprites.BunkWidth, IsometricSprites.BunkHeight + IsometricSprites.BunkRise,
                pivotY: IsometricSprites.BlockPivotY(IsometricSprites.BunkHeight, IsometricSprites.BunkRise));
            AddOrBaked(art, ArtKeys.PropStall, new[] { "Iso_Stall" }, IsometricSprites.StallWidth, IsometricSprites.StallHeight + IsometricSprites.StallRise,
                pivotY: IsometricSprites.BlockPivotY(IsometricSprites.StallHeight, IsometricSprites.StallRise));
            AddOrBaked(art, ArtKeys.PropForge, new[] { "Iso_Forge" }, IsometricSprites.ForgeWidth, IsometricSprites.ForgeHeight + IsometricSprites.ForgeRise,
                pivotY: IsometricSprites.BlockPivotY(IsometricSprites.ForgeHeight, IsometricSprites.ForgeRise));
            AddOrBaked(art, ArtKeys.PropStill, new[] { "Iso_Still" }, IsometricSprites.StillWidth, IsometricSprites.StillHeight + IsometricSprites.StillRise,
                pivotY: IsometricSprites.BlockPivotY(IsometricSprites.StillHeight, IsometricSprites.StillRise));
            AddOrBaked(art, ArtKeys.PropBrewBarrel, new[] { HallSprites.BrewBarrel }, Standing, Standing, pivotY: FeetPivot); // Epic PLACES plan 2, V.1
            AddOrBaked(art, ArtKeys.PropKitchen, new[] { HallSprites.Kitchen }, Standing, Standing, pivotY: FeetPivot); // Epic PLACES plan 2, V.1
            AddOrBaked(art, ArtKeys.PropTrainingDummy, new[] { HallSprites.TrainingDummy }, Standing, Standing, pivotY: FeetPivot); // Epic PLACES plan 4, Y.1
            AddOrBaked(art, ArtKeys.PropStationPlot, new[] { "Iso_StationPlot" }, IsometricSprites.PlotWidth, IsometricSprites.PlotHeight);
            AddOrBaked(art, ArtKeys.PropDrillYard, new[] { "Iso_DrillYard" }, IsometricSprites.DrillYardWidth, IsometricSprites.DrillYardHeight + IsometricSprites.DrillYardRise,
                pivotY: IsometricSprites.BlockPivotY(IsometricSprites.DrillYardHeight, IsometricSprites.DrillYardRise)); // Epic 11, S3.4
            AddOrBaked(art, ArtKeys.PropBar, new[] { "Iso_Bar" }, IsometricSprites.BarWidth, IsometricSprites.BarHeight + IsometricSprites.BarRise,
                pivotY: IsometricSprites.BlockPivotY(IsometricSprites.BarHeight, IsometricSprites.BarRise)); // Epic LIFE-1 plan 2, T.3
            AddOrBaked(art, ArtKeys.PropCairn, new[] { "Prop_Cairn" }, Standing, Standing, pivotY: FeetPivot); // a body (Epic 10 Part 3, K5.8b), standing as the hearth does
            art.Add(ArtKeys.CrawlerShadow, Sheet, new[] { "Iso_Shadow" }, IsometricSprites.Shadow.Width, IsometricSprites.Shadow.Height)
               .Add(ArtKeys.SelectionRing, Sheet, new[] { "Iso_Selection_Ring" }, IsometricSprites.SelectionRing.Width, IsometricSprites.SelectionRing.Height);
            AddOrBaked(art, ArtKeys.PropCaravan, HazardSprites.Names(CaravanSprites.Name, CaravanSprites.Frames), 48f, 48f, pivotY: FeetPivot, framesPerSecond: TopDownArtTable.CaravanFramesPerSecond);
            // The hazards' animations (Epic 10 Part 2, the stretch, D69): puffs and pebbles stand, ripples lie on the floor
            art.Add(ArtKeys.FxFoulAir, Sheet, HazardSprites.Names(HazardSprites.PuffName, HazardSprites.PuffFrames), HazardSprites.Size * LegacyScale, HazardSprites.Size * LegacyScale, pivotY: 1f, framesPerSecond: HazardEffects.PuffFramesPerSecond)
               .Add(ArtKeys.FxFallingRock, Sheet, HazardSprites.Names(HazardSprites.RockName, HazardSprites.RockFrames), Standing, Standing, pivotY: FeetPivot, framesPerSecond: HazardEffects.RockFramesPerSecond)
               .Add(ArtKeys.FxFlood, Sheet, HazardSprites.Names(HazardSprites.IsoRippleName, HazardSprites.RippleFrames), HazardSprites.IsoRippleWidth * LegacyScale, HazardSprites.IsoRippleHeight * LegacyScale, framesPerSecond: HazardEffects.RippleFramesPerSecond)
               .Add(ArtKeys.FxBitingChill, Sheet, HazardSprites.Names(HazardSprites.ChillName, HazardSprites.ChillFrames), HazardSprites.Size * LegacyScale, HazardSprites.Size * LegacyScale, pivotY: 1f, framesPerSecond: HazardEffects.PuffFramesPerSecond)
               // Shots in flight (Epic 10 Part 3, K8.4a): raised to a body's chest above the line they fly along
               .Add(ArtKeys.FxShot, Sheet, new[] { ShotSprites.ShotName }, ShotSprites.Size * LegacyScale, ShotSprites.Size * LegacyScale, pivotY: ShotPivot)
               .Add(ArtKeys.FxSpit, Sheet, new[] { ShotSprites.SpitName }, ShotSprites.Size * LegacyScale, ShotSprites.Size * LegacyScale, pivotY: ShotPivot)
               .Add(ArtKeys.FxBar, Sheet, new[] { BarSprites.Name }, 12f * LegacyScale, 1.5f * LegacyScale) // a boss's health bar (K10.5b)
               .Add(ArtKeys.BadgeFront, Sheet, new[] { BadgeSprites.Front }, BadgeSprites.Size * LegacyScale, BadgeSprites.Size * LegacyScale) // a role badge (Epic 11, S5.8)
               .Add(ArtKeys.BadgeBack, Sheet, new[] { BadgeSprites.Back }, BadgeSprites.Size * LegacyScale, BadgeSprites.Size * LegacyScale)
               .Add(ArtKeys.BadgeCarrier, Sheet, new[] { BadgeSprites.Carrier }, BadgeSprites.Size * LegacyScale, BadgeSprites.Size * LegacyScale)
               .Add(ArtKeys.BadgeLeader, Sheet, new[] { BadgeSprites.Leader }, BadgeSprites.Size * LegacyScale, BadgeSprites.Size * LegacyScale)
               .Add(ArtKeys.BadgeScout, Sheet, new[] { BadgeSprites.Scout }, BadgeSprites.Size * LegacyScale, BadgeSprites.Size * LegacyScale)
               .Add(ArtKeys.BadgeNamed, Sheet, new[] { BadgeSprites.Named }, BadgeSprites.Size * LegacyScale, BadgeSprites.Size * LegacyScale); // a named creature's mark (Epic 11, S7.7)
            AddOrBaked(art, ArtKeys.PropGate, new[] { GateSprites.Sealed }, 2f * Standing, 2f * Standing, pivotY: FeetPivot); // the descent gate (K10.5c), standing
            AddOrBaked(art, ArtKeys.PropGateOpen, new[] { GateSprites.Open }, 2f * Standing, 2f * Standing, pivotY: FeetPivot);
            art.Add(ArtKeys.Missing, Sheet, new[] { MissingArt.Name }, Standing, Standing, pivotY: FeetPivot);
            foreach (var (key, sprite) in TopDownArtTable.Nodes) AddOrBaked(art, key, new[] { sprite }, Standing, Standing, pivotY: FeetPivot);
            foreach (var (state, sprites) in TopDownArtTable.Crawlers) art.Add(ArtKeys.Crawler(state), Sheet, sprites, Standing, Standing, pivotY: FeetPivot);
            // What a crawler is doing with its free time (Epic LIFE-1 plan 3, V.4)
            foreach (Simpiens.Simulation.Life.Activity activity in System.Enum.GetValues(typeof(Simpiens.Simulation.Life.Activity)))
                if (activity != Simpiens.Simulation.Life.Activity.None)
                    art.Add(ArtKeys.Activity(activity), Sheet, new[] { ActivitySprites.Name(activity) }, ActivitySprites.Size * LegacyScale, ActivitySprites.Size * LegacyScale);
            foreach (var (key, framesPerSecond) in TopDownArtTable.Creatures)
            {
                float size = Standing * CreatureSprites.SizeOf(key) / CreatureSprites.Size; // a boss on its bigger canvas (K10.5a)
                AddOrBaked(art, ArtKeys.Creature(key), CreatureSprites.Names(key), size, size, pivotY: FeetPivot, framesPerSecond: framesPerSecond); // on their feet (K2.5)
            }
            foreach (var key in WornSprites.Keys)
                foreach (var (state, sprites) in TopDownArtTable.Crawlers)
                    art.Add(ArtKeys.CrawlerWearing(state, key), Sheet, new[] { WornSprites.Name(sprites[0], key), WornSprites.Name(sprites[1], key) }, Standing, Standing, pivotY: FeetPivot);
            // Items stand at the bottom of their canvas; the carried marker hangs centred
            foreach (var key in ItemSprites.Keys)
            {
                art.Add(ArtKeys.Item(key, ItemPicture.Map), Sheet, new[] { ItemSprites.MapName(key) }, ItemSprites.MapSize * LegacyScale, ItemSprites.MapSize * LegacyScale, pivotY: 1f);
                art.Add(ArtKeys.Item(key, ItemPicture.Carried), Sheet, new[] { ItemSprites.CarriedName(key) }, ItemSprites.CarriedSize * LegacyScale, ItemSprites.CarriedSize * LegacyScale);
            }
            // Set pieces (Epic PLACES plan 4, L.7): scaled cleanly 2x to 64x32 until ART-4 native landmarks
            foreach (var row in Simpiens.Simulation.World.LandmarkTable.All)
            {
                var sprite = LandmarkSprites.Named(LandmarkSpriteName(row.Kind));
                AddOrBaked(art, ArtKeys.Landmark(row.ArtKey), new[] { sprite.Name }, sprite.Width * LegacyScale, sprite.Height * LegacyScale,
                    pivotY: row.Stands ? (sprite.Height - 1.5f) / sprite.Height : 0.5f);
            }
            return art.Build();
        }

        /// <summary>Registers a baked studio Aseprite override when one matches <paramref name="key"/>; otherwise falls back to procedural sprites.</summary>
        private static void AddOrBaked(
            ArtCatalog.Builder art,
            string key,
            string[] fallbackSprites,
            float fallbackWidth,
            float fallbackHeight,
            float pivotX = 0.5f,
            float pivotY = 0.5f,
            float framesPerSecond = 0f,
            float pulseRate = 0f,
            float pulseAmplitude = 0f)
        {
            if (BakedSprites.TryGetOverride(key, out var baked))
            {
                var layer = BakedArtOverlays.PrimaryLayerOf(baked);
                if (layer != null && layer.FrameCount > 0)
                {
                    var names = new string[layer.FrameCount];
                    for (int f = 0; f < layer.FrameCount; f++)
                        names[f] = BakedAsset.SpriteName(baked.Id, layer.Name, f);
                    float fps = BakedArtOverlays.DefaultFpsOf(baked, layer);
                    art.Add(key, Sheet, names, baked.Width, baked.Height, pivotX: baked.PivotX, pivotY: baked.PivotY, framesPerSecond: fps);
                    return;
                }
            }
            art.Add(key, Sheet, fallbackSprites, fallbackWidth, fallbackHeight, pivotX: pivotX, pivotY: pivotY,
                framesPerSecond: framesPerSecond, pulseRate: pulseRate, pulseAmplitude: pulseAmplitude);
        }

        internal static string LandmarkSpriteName(Simpiens.Simulation.World.LandmarkKind kind) => kind switch
        {
            Simpiens.Simulation.World.LandmarkKind.Well => LandmarkSprites.Well,
            Simpiens.Simulation.World.LandmarkKind.Wheelbarrow => LandmarkSprites.Wheelbarrow,
            Simpiens.Simulation.World.LandmarkKind.MineCart => LandmarkSprites.MineCart,
            Simpiens.Simulation.World.LandmarkKind.CollapsedTimber => LandmarkSprites.CollapsedTimber,
            Simpiens.Simulation.World.LandmarkKind.MossyStump => LandmarkSprites.MossyStump,
            Simpiens.Simulation.World.LandmarkKind.RuinPillar => LandmarkSprites.RuinPillar,
            Simpiens.Simulation.World.LandmarkKind.Waystone => LandmarkSprites.Waystone,
            Simpiens.Simulation.World.LandmarkKind.DrainGrate => LandmarkSprites.DrainGrate,
            Simpiens.Simulation.World.LandmarkKind.CrystalSpire => LandmarkSprites.CrystalSpire,
            Simpiens.Simulation.World.LandmarkKind.TimberStack => LandmarkSprites.TimberStack,
            Simpiens.Simulation.World.LandmarkKind.WeaponRack => LandmarkSprites.WeaponRack,
            Simpiens.Simulation.World.LandmarkKind.FallenStatue => LandmarkSprites.FallenStatue,
            _ => throw new System.ArgumentOutOfRangeException(nameof(kind), kind, "No landmark sprite."),
        };

        /// <summary>An ambient sprite by its name (L.6).</summary>
        private static PixelSprite SpriteFor(string name)
        {
            foreach (var sprite in AmbientSprites.All) if (sprite.Name == name) return sprite;
            throw new System.ArgumentException("No ambient sprite " + name);
        }
    }
}
