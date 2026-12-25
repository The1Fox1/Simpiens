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

        /// <summary>A 16x16 sprite standing, in art pixels.</summary>
        private const float Standing = 16f;
        private const DrawSheet Sheet = DrawSheet.World;

        public static ArtCatalog Catalog { get; } = Build();

        private static ArtCatalog Build()
        {
            const int tileW = IsometricSprites.TileWidth, tileH = IsometricSprites.TileHeight;
            var art = new ArtCatalog.Builder("isometric")
            {
                NameOffset = Vec2.Zero, NameHeight = 1.125f, // over the head: a 16-pixel sprite is one unit tall
                CarryOffset = Vec2.Zero, CarryHeight = 1.25f, // centred over the head
                BadgeOffset = new Vec2(-0.3f, 0.3f), BadgeHeight = 1f, // a role badge beside the head, to its left on screen (Epic 11, S5.8)
                ThoughtOffset = new Vec2(0.3f, -0.3f), ThoughtHeight = 1f, // what it is doing, beside the head to its right on screen (Epic LIFE-1 plan 3, V.4)
                RideOffset = Vec2.Zero, RideHeight = 0.55f, // a carried crawler across the shoulders (Epic 10 Part 3, K5.8a)
                // Along the counter's front edge, 12 px apart on screen ((s, -s) on the floor is horizontal), on its top (8 px up)
                DisplaySlots = new[] { (new Vec2(-0.5625f, 0.5625f), 0.5f), (new Vec2(-0.1875f, 0.1875f), 0.5f), (new Vec2(0.1875f, -0.1875f), 0.5f), (new Vec2(0.5625f, -0.5625f), 0.5f) },
                DisplayPicture = ItemPicture.Map,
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
            for (int size = 0; size < AmbientSprites.SmokeSizes; size++) // ambient life's smoke and motes (L.6), a pixel a pixel, hung at their height
            {
                var sprite = SpriteFor(AmbientSprites.SmokeName(size));
                art.Add(ArtKeys.Smoke(size), Sheet, new[] { sprite.Name }, sprite.Width, sprite.Height);
            }
            foreach (var kind in GroundSprites.Kinds)
                for (int v = 0; v < AmbientSprites.MoteVariants; v++)
                {
                    var sprite = SpriteFor(AmbientSprites.MoteName(kind, v));
                    art.Add(ArtKeys.Mote(kind, v), Sheet, new[] { sprite.Name }, sprite.Width, sprite.Height);
                }
            // Presentation-only 3-species ambient fauna (Epic LIFE-3, L8.4, A4)
            art.Add(ArtKeys.FaunaFirefly, Sheet, AmbientFaunaSprites.FireflyFrames, 3f, 3f, framesPerSecond: 2f)
               .Add(ArtKeys.FaunaMoth, Sheet, AmbientFaunaSprites.MothFrames, 3f, 2f, framesPerSecond: 8f)
               .Add(ArtKeys.FaunaMouse, Sheet, AmbientFaunaSprites.MouseFrames, 4f, 2f, pivotY: 0.85f, framesPerSecond: 10f);
            foreach (var kind in GroundSprites.Kinds) // the scatter (L.4), a pixel a pixel: what stands on its bottom row, what lies on its middle
                foreach (var look in ScatterSprites.LooksOf(kind))
                    for (int v = 0; v < look.Variants; v++)
                    {
                        var sprite = ScatterSprites.Get(kind, look.Class, v);
                        art.Add(ArtKeys.Scatter(kind, look.Class, v), Sheet, ScatterSprites.FramesOf(kind, look, v), sprite.Width, sprite.Height, pivotY: look.Stands ? (sprite.Height - 0.5f) / sprite.Height : 0.5f,
                            framesPerSecond: look.Sways ? AmbientLife.SwayFramesPerSecond : 0f); // a plant sways in the wind (L.6)
                    }
            art.Add(ArtKeys.TileFloor, Sheet, new[] { "Iso_Floor" }, tileW, tileH)
               .Add(ArtKeys.TileRock, Sheet, new[] { "Iso_Rock" }, tileW, tileH)
               .Add(ArtKeys.TileWall, Sheet, new[] { "Iso_Wall" }, tileW, tileH + IsometricSprites.WallRise, pivotY: IsometricSprites.BlockPivotY(tileH, IsometricSprites.WallRise))
               .Add(ArtKeys.TileWallLow, Sheet, new[] { "Iso_Wall_Low" }, tileW, tileH + IsometricSprites.LowWallRise, pivotY: IsometricSprites.BlockPivotY(tileH, IsometricSprites.LowWallRise))
               // Buildings' walls and floors (Epic PLACES plan 1, B.3): risen as the stone's, a lot's foundations low
               .Add(ArtKeys.TileWallTimber, Sheet, new[] { BuildingSprites.IsoTimberWall }, tileW, tileH + IsometricSprites.WallRise, pivotY: IsometricSprites.BlockPivotY(tileH, IsometricSprites.WallRise))
               .Add(ArtKeys.TileWallLowTimber, Sheet, new[] { BuildingSprites.IsoTimberWallLow }, tileW, tileH + IsometricSprites.LowWallRise, pivotY: IsometricSprites.BlockPivotY(tileH, IsometricSprites.LowWallRise))
               .Add(ArtKeys.TileWallFoundations, Sheet, new[] { BuildingSprites.IsoFoundations }, tileW, tileH + BuildingSprites.FoundationsRise, pivotY: IsometricSprites.BlockPivotY(tileH, BuildingSprites.FoundationsRise))
               .Add(ArtKeys.TileFloorPlanks, Sheet, new[] { BuildingSprites.IsoPlankFloor }, tileW, tileH)
               .Add(ArtKeys.TileFloorPlanksVariant(1), Sheet, new[] { BuildingSprites.PlankName(true, 1) }, tileW, tileH)
               .Add(ArtKeys.TileFloorPlanksVariant(2), Sheet, new[] { BuildingSprites.PlankName(true, 2) }, tileW, tileH)
               .Add(ArtKeys.TileFloorPlanksVariant(3), Sheet, new[] { BuildingSprites.PlankName(true, 3) }, tileW, tileH)
               .Add(ArtKeys.TileFloorBare, Sheet, new[] { BuildingSprites.IsoBareFloor }, tileW, tileH)
               .Add(ArtKeys.DecorSign, Sheet, new[] { BuildingSprites.Sign }, Standing, Standing, pivotY: FeetPivot) // B.4: standing as the hearth does
               // Furniture (Epic PLACES plan 1, F.5): standing as the hearth does, the bench two cells wide
               .Add(ArtKeys.Furniture("table"), Sheet, new[] { FurnitureSprites.Table }, Standing, Standing, pivotY: FeetPivot)
               .Add(ArtKeys.Furniture("stool"), Sheet, new[] { FurnitureSprites.Stool }, Standing, Standing, pivotY: FeetPivot)
               .Add(ArtKeys.Furniture("chair"), Sheet, new[] { FurnitureSprites.Chair }, Standing, Standing, pivotY: FeetPivot)
               .Add(ArtKeys.Furniture("bench"), Sheet, new[] { FurnitureSprites.Bench }, 2f * Standing, Standing, pivotY: FeetPivot)
               // Decor (Epic PLACES plan 4, E.1): standing as furniture does; the rug seen from above
               .Add(ArtKeys.Decor("lantern"), Sheet, new[] { DecorSprites.Lantern }, Standing, Standing, pivotY: FeetPivot)
               .Add(ArtKeys.Decor("torch"), Sheet, new[] { DecorSprites.Torch }, Standing, Standing, pivotY: FeetPivot)
               .Add(ArtKeys.Decor("banner"), Sheet, new[] { DecorSprites.Banner }, Standing, Standing, pivotY: FeetPivot)
               .Add(ArtKeys.Decor("rug"), Sheet, new[] { DecorSprites.Rug }, 2f * Standing, 1.375f * Standing) // laid on the floor at its footprint (E.2)
               .Add(ArtKeys.Decor("plant"), Sheet, new[] { DecorSprites.Plant }, Standing, Standing, pivotY: FeetPivot)
               .Add(ArtKeys.Decor("trophy"), Sheet, new[] { DecorSprites.Trophy }, Standing, Standing, pivotY: FeetPivot)
               .Add(ArtKeys.PropHearth, Sheet, new[] { "Anchor_Campfire_0", "Anchor_Campfire_1" }, Standing, Standing, pivotY: FeetPivot,
                   framesPerSecond: TopDownArtTable.HearthFramesPerSecond, pulseRate: TopDownArtTable.HearthPulseRate, pulseAmplitude: TopDownArtTable.HearthPulseAmplitude)
               .Add(ArtKeys.PropBunk, Sheet, new[] { "Iso_Bunk" }, IsometricSprites.BunkWidth, IsometricSprites.BunkHeight + IsometricSprites.BunkRise,
                   pivotY: IsometricSprites.BlockPivotY(IsometricSprites.BunkHeight, IsometricSprites.BunkRise))
               .Add(ArtKeys.PropStall, Sheet, new[] { "Iso_Stall" }, IsometricSprites.StallWidth, IsometricSprites.StallHeight + IsometricSprites.StallRise,
                   pivotY: IsometricSprites.BlockPivotY(IsometricSprites.StallHeight, IsometricSprites.StallRise))
               .Add(ArtKeys.PropForge, Sheet, new[] { "Iso_Forge" }, IsometricSprites.ForgeWidth, IsometricSprites.ForgeHeight + IsometricSprites.ForgeRise,
                   pivotY: IsometricSprites.BlockPivotY(IsometricSprites.ForgeHeight, IsometricSprites.ForgeRise))
               .Add(ArtKeys.PropStill, Sheet, new[] { "Iso_Still" }, IsometricSprites.StillWidth, IsometricSprites.StillHeight + IsometricSprites.StillRise,
                   pivotY: IsometricSprites.BlockPivotY(IsometricSprites.StillHeight, IsometricSprites.StillRise))
               .Add(ArtKeys.PropBrewBarrel, Sheet, new[] { HallSprites.BrewBarrel }, Standing, Standing, pivotY: FeetPivot) // Epic PLACES plan 2, V.1
               .Add(ArtKeys.PropKitchen, Sheet, new[] { HallSprites.Kitchen }, Standing, Standing, pivotY: FeetPivot) // Epic PLACES plan 2, V.1
               .Add(ArtKeys.PropTrainingDummy, Sheet, new[] { HallSprites.TrainingDummy }, Standing, Standing, pivotY: FeetPivot) // Epic PLACES plan 4, Y.1
               .Add(ArtKeys.PropStationPlot, Sheet, new[] { "Iso_StationPlot" }, IsometricSprites.PlotWidth, IsometricSprites.PlotHeight)
               .Add(ArtKeys.PropDrillYard, Sheet, new[] { "Iso_DrillYard" }, IsometricSprites.DrillYardWidth, IsometricSprites.DrillYardHeight + IsometricSprites.DrillYardRise,
                   pivotY: IsometricSprites.BlockPivotY(IsometricSprites.DrillYardHeight, IsometricSprites.DrillYardRise)) // Epic 11, S3.4
               .Add(ArtKeys.PropBar, Sheet, new[] { "Iso_Bar" }, IsometricSprites.BarWidth, IsometricSprites.BarHeight + IsometricSprites.BarRise,
                   pivotY: IsometricSprites.BlockPivotY(IsometricSprites.BarHeight, IsometricSprites.BarRise)) // Epic LIFE-1 plan 2, T.3
               .Add(ArtKeys.PropCairn, Sheet, new[] { "Prop_Cairn" }, Standing, Standing, pivotY: FeetPivot) // a body (Epic 10 Part 3, K5.8b), standing as the hearth does
               .Add(ArtKeys.CrawlerShadow, Sheet, new[] { "Iso_Shadow" }, IsometricSprites.Shadow.Width, IsometricSprites.Shadow.Height)
               .Add(ArtKeys.SelectionRing, Sheet, new[] { "Iso_Selection_Ring" }, IsometricSprites.SelectionRing.Width, IsometricSprites.SelectionRing.Height)
               .Add(ArtKeys.PropCaravan, Sheet, HazardSprites.Names(CaravanSprites.Name, CaravanSprites.Frames), Standing, Standing, pivotY: FeetPivot, framesPerSecond: TopDownArtTable.CaravanFramesPerSecond)
               // The hazards' animations (Epic 10 Part 2, the stretch, D69): puffs and pebbles stand, ripples lie on the floor
               .Add(ArtKeys.FxFoulAir, Sheet, HazardSprites.Names(HazardSprites.PuffName, HazardSprites.PuffFrames), HazardSprites.Size, HazardSprites.Size, pivotY: 1f, framesPerSecond: HazardEffects.PuffFramesPerSecond)
               .Add(ArtKeys.FxFallingRock, Sheet, HazardSprites.Names(HazardSprites.RockName, HazardSprites.RockFrames), Standing, Standing, pivotY: FeetPivot, framesPerSecond: HazardEffects.RockFramesPerSecond)
               .Add(ArtKeys.FxFlood, Sheet, HazardSprites.Names(HazardSprites.IsoRippleName, HazardSprites.RippleFrames), HazardSprites.IsoRippleWidth, HazardSprites.IsoRippleHeight, framesPerSecond: HazardEffects.RippleFramesPerSecond)
               // Shots in flight (Epic 10 Part 3, K8.4a): raised to a body's chest above the line they fly along
               .Add(ArtKeys.FxShot, Sheet, new[] { ShotSprites.ShotName }, ShotSprites.Size, ShotSprites.Size, pivotY: ShotPivot)
               .Add(ArtKeys.FxSpit, Sheet, new[] { ShotSprites.SpitName }, ShotSprites.Size, ShotSprites.Size, pivotY: ShotPivot)
               .Add(ArtKeys.FxBar, Sheet, new[] { BarSprites.Name }, 12f, 1.5f) // a boss's health bar (K10.5b), as top-down's
               .Add(ArtKeys.BadgeFront, Sheet, new[] { BadgeSprites.Front }, BadgeSprites.Size, BadgeSprites.Size) // a role badge (Epic 11, S5.8), as top-down's
               .Add(ArtKeys.BadgeBack, Sheet, new[] { BadgeSprites.Back }, BadgeSprites.Size, BadgeSprites.Size)
               .Add(ArtKeys.BadgeCarrier, Sheet, new[] { BadgeSprites.Carrier }, BadgeSprites.Size, BadgeSprites.Size)
               .Add(ArtKeys.BadgeLeader, Sheet, new[] { BadgeSprites.Leader }, BadgeSprites.Size, BadgeSprites.Size)
               .Add(ArtKeys.BadgeNamed, Sheet, new[] { BadgeSprites.Named }, BadgeSprites.Size, BadgeSprites.Size) // a named creature's mark (Epic 11, S7.7)
               .Add(ArtKeys.PropGate, Sheet, new[] { GateSprites.Sealed }, 2f * Standing, 2f * Standing, pivotY: FeetPivot) // the descent gate (K10.5c), standing
               .Add(ArtKeys.PropGateOpen, Sheet, new[] { GateSprites.Open }, 2f * Standing, 2f * Standing, pivotY: FeetPivot)
               .Add(ArtKeys.Missing, Sheet, new[] { MissingArt.Name }, Standing, Standing, pivotY: FeetPivot);
            foreach (var (key, sprite) in TopDownArtTable.Nodes) art.Add(key, Sheet, new[] { sprite }, Standing, Standing, pivotY: FeetPivot);
            foreach (var (state, sprites) in TopDownArtTable.Crawlers) art.Add(ArtKeys.Crawler(state), Sheet, sprites, Standing, Standing, pivotY: FeetPivot);
            // What a crawler is doing with its free time (Epic LIFE-1 plan 3, V.4), as top-down's
            foreach (Simpiens.Simulation.Life.Activity activity in System.Enum.GetValues(typeof(Simpiens.Simulation.Life.Activity)))
                if (activity != Simpiens.Simulation.Life.Activity.None)
                    art.Add(ArtKeys.Activity(activity), Sheet, new[] { ActivitySprites.Name(activity) }, ActivitySprites.Size, ActivitySprites.Size);
            foreach (var (key, framesPerSecond) in TopDownArtTable.Creatures)
            {
                float size = Standing * CreatureSprites.SizeOf(key) / CreatureSprites.Size; // a boss on its bigger canvas (K10.5a)
                art.Add(ArtKeys.Creature(key), Sheet, CreatureSprites.Names(key), size, size, pivotY: FeetPivot, framesPerSecond: framesPerSecond); // on their feet (K2.5)
            }
            foreach (var key in WornSprites.Keys)
                foreach (var (state, sprites) in TopDownArtTable.Crawlers)
                    art.Add(ArtKeys.CrawlerWearing(state, key), Sheet, new[] { WornSprites.Name(sprites[0], key), WornSprites.Name(sprites[1], key) }, Standing, Standing, pivotY: FeetPivot);
            // Items stand at the bottom of their canvas; the carried marker hangs centred
            foreach (var key in ItemSprites.Keys)
            {
                art.Add(ArtKeys.Item(key, ItemPicture.Map), Sheet, new[] { ItemSprites.MapName(key) }, ItemSprites.MapSize, ItemSprites.MapSize, pivotY: 1f);
                art.Add(ArtKeys.Item(key, ItemPicture.Carried), Sheet, new[] { ItemSprites.CarriedName(key) }, ItemSprites.CarriedSize, ItemSprites.CarriedSize);
            }
            // Set pieces (Epic PLACES plan 4, L.7): a pixel a pixel; standing ones on their base, flat ones centred
            foreach (var row in Simpiens.Simulation.World.LandmarkTable.All)
            {
                var sprite = LandmarkSprites.Named(LandmarkSpriteName(row.Kind));
                art.Add(ArtKeys.Landmark(row.ArtKey), Sheet, new[] { sprite.Name }, sprite.Width, sprite.Height,
                    pivotY: row.Stands ? (sprite.Height - 1.5f) / sprite.Height : 0.5f);
            }
            return art.Build();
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
