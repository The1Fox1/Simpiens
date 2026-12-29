using System.Collections.Generic;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Art.Baked;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Dressing
{
    /// <summary>
    /// How the map is dressed (Epic PLACES plan 4, phase L; the Claude Doc "A Living Floor"): what each of the map's tiles is drawn with,
    /// and the layers laid between the map and the crawlers. Built once per map beside the <see cref="MapTileLayer"/> it dresses, from
    /// the map alone, so the same map is dressed the same on every build; its art resolved once per catalogue. Presentation only:
    /// nothing the simulation reads, saves or hashes.
    /// </summary>
    public sealed class DressingLayer
    {
        /// <summary>How often a cell of a ground draws one of its featured variants (a crack, a stone, a vein, a patch), where its patches allow, in percent.</summary>
        public const int FeaturedShare = 55;

        /// <summary>The value noise over a ground's cells: the darkest a cell's tint goes (255 is none), and the noise's lattice in cells.</summary>
        public const int DarkestValue = 198, ValueScale = 9, FeatureScale = 5;

        /// <summary>How a hazard zone's ground leans toward danger (Epic 10 G2's red), multiplied into its tint: the danger reads before the label.</summary>
        public static readonly Rgba DangerLean = new Rgba(1f, 0.8f, 0.76f);

        private readonly Rgba32[] _tint; // per tile: what its sprite is tinted with
        private readonly GroundKind[] _ground; // per tile: its zone's ground, for a floor cell of flagstone in a zone with a ground line
        private readonly byte[] _variant; // per tile: which of its ground's variants
        private readonly bool[] _flip; // per tile: its sprite mirrored
        private readonly GroundKind[] _wallKind; // per tile: a stone wall's zone's ground, where it is dressed (L.5)
        private readonly byte[] _wallVariant; // per tile: a stone wall's dressed variant, 0 for plain
        private readonly bool[] _wallPillar; // per tile: a wall corner, doorway jamb, or wall end (ART-4B Wave 3D)
        private readonly Dictionary<long, int> _byCell = new Dictionary<long, int>(); // each cell's tile
        private readonly List<Fringe> _fringes = new List<Fringe>(); // where a ground reaches over a weaker neighbour (L.2)
        private readonly List<WallFoot> _shadows = new List<WallFoot>(); // the walls' foot shadows, a band a floor cell's walled side (L.2)
        private ArtId[,] _fringeArt; // by GroundKind, then side
        private readonly ArtId[] _shadowArt = new ArtId[4]; // by side
        private readonly List<ScatterPiece> _pieces; // the scatter (L.4)
        private readonly int[] _pieceTile; // per piece: the tile it lies on
        private readonly bool[] _pieceStands; // per piece: whether it stands among the props
        private readonly float[] _pieceSway; // per piece: where in its sway's loop it is at the scene's time 0, or -1 where it doesn't sway (L.6)
        private ArtId[] _pieceArt; // per piece: its art in the catalogue resolved
        private readonly IReadOnlyList<LandmarkDefinition> _landmarks; // the set pieces (L.7)
        private readonly bool[] _landmarkStands; // per landmark: whether it stands among the props
        private ArtId[] _landmarkArt; // per landmark: its art in the catalogue resolved
        private ArtCatalog _catalog;
        private ArtId[] _art; // per tile: a floor's, rock's or standing wall's art in the catalogue resolved
        private ArtId[] _low; // per tile: a wall's stub

        private DressingLayer(MapTileLayer tiles, bool everyKind)
        {
            Tiles = tiles;
            Salt = DressingKit.HashOf(tiles.Map.Name);
            var map = tiles.Map;
            var list = tiles.Tiles;
            _tint = new Rgba32[list.Count];
            _ground = new GroundKind[list.Count];
            _variant = new byte[list.Count];
            _flip = new bool[list.Count];
            _wallKind = new GroundKind[list.Count];
            _wallVariant = new byte[list.Count];
            _wallPillar = new bool[list.Count];
            for (int i = 0; i < list.Count; i++) _byCell[Key(list[i].X, list[i].Y)] = i;
            Clear = ClearMask.Build(tiles);
            bool hasGrounds = everyKind;
            for (int s = 0; s < map.Sectors.Count && !hasGrounds; s++)
                if (map.GroundOf(map.Sectors[s].Id).Kind != GroundKind.None) hasGrounds = true;
            var biome = FloorBiome.For(map);
            for (int i = 0; i < list.Count; i++)
            {
                var tile = list[i];
                _tint[i] = Rgba32.From(tile.Tint);
                if (!biome.IsDefault)
                {
                    if (tile.Kind == TileKind.Rock) { _tint[i] = biome.RockTint; continue; }
                    if (tile.Kind == TileKind.Wall)
                    {
                        if (tile.Material == (byte)Simpiens.Simulation.Places.WallMaterial.Stone) _tint[i] = biome.StoneWallTint;
                        continue;
                    }
                }
                if (hasGrounds && tile.Kind == TileKind.Floor && tile.Material == (byte)Simpiens.Simulation.Places.FloorMaterial.Planks)
                {
                    _variant[i] = (byte)(DressingKit.Hash(tile.X, tile.Y, Salt ^ 0xB0ADu) % BuildingSprites.PlankVariants);
                    int value = 236 + DressingKit.Noise(tile.X, tile.Y, ValueScale, Salt ^ 0x4C11u) * (255 - 236) / 255;
                    var baseTint = _tint[i];
                    _tint[i] = Worn(new Rgba32(
                        (byte)(baseTint.R * value / 255),
                        (byte)(baseTint.G * value / 255),
                        (byte)(baseTint.B * value / 255),
                        baseTint.A), Clear.Wear(tile.X, tile.Y));
                    continue;
                }
                // The ground (L.1): a zone's own floor of flagstone, where the map gives the zone a ground line; a building's floor keeps its material
                if (tile.Kind != TileKind.Floor || tile.Material != (byte)Simpiens.Simulation.Places.FloorMaterial.Flagstone) continue;
                if (!MapTileLayer.TryGetSectorIndex(map, tiles.CellCentre(tile.X, tile.Y), out int sector)) continue;
                var ground = map.GroundOf(map.Sectors[sector].Id);
                if (ground.Kind == GroundKind.None) continue;
                _ground[i] = ground.Kind;
                _variant[i] = VariantAt(tile.X, tile.Y);
                _flip[i] = (DressingKit.Hash(tile.X, tile.Y, Salt ^ 0xF11Bu) & 1u) != 0;
                _tint[i] = biome.MultiplyFloor(Worn(GroundTint(tile.X, tile.Y, map.Sectors[sector].Hazard.Kind), Clear.Wear(tile.X, tile.Y)));
            }
            DressWalls(everyKind);
            FindWallPillars();
            FindFringes();
            FindShadows();
            _pieces = ScatterField.Place(tiles, Clear, Salt, everyKind);
            _pieceTile = new int[_pieces.Count];
            _pieceStands = new bool[_pieces.Count];
            _pieceSway = new float[_pieces.Count];
            for (int i = 0; i < _pieces.Count; i++)
            {
                _pieceTile[i] = TileAt(_pieces[i].CellX, _pieces[i].CellY);
                var look = ScatterSprites.LookOf(_pieces[i].Kind, _pieces[i].Class);
                _pieceStands[i] = look?.Stands ?? false;
                _pieceSway[i] = look?.Sways == true ? AmbientLife.SwayOffset(_pieces[i].At) : -1f;
            }
            _landmarks = map.Landmarks;
            _landmarkStands = new bool[_landmarks.Count];
            for (int i = 0; i < _landmarks.Count; i++)
                _landmarkStands[i] = _landmarks[i].Row?.Stands ?? true;
            Ambient = AmbientLife.Build(tiles, Clear, Salt, everyKind);
            Fauna = AmbientFauna.Build(tiles, Clear, Salt);
        }

        /// <summary>The floor's ambient life (L.6): motes over the grounds, smoke over the hearths.</summary>
        public AmbientLife Ambient { get; }

        /// <summary>Presentation-only 3-species ambient fauna (Epic LIFE-3, L8.4, A4): Garden fireflies, lamp moths, and outskirt mice.</summary>
        public AmbientFauna Fauna { get; }

        /// <summary>The scatter (L.4): the small things lying and standing on the zones' grounds.</summary>
        public IReadOnlyList<ScatterPiece> Pieces => _pieces;

        /// <summary>How many stone walls in a hundred are dressed for their zone (L.5); the rest stand plain.</summary>
        public const int DressedWallShare = 65;

        /// <summary>
        /// The walls' dressing (L.5): each stone wall takes the ground of the zone it faces (its east, then north, then their corner's floor,
        /// in isometric the faces drawn; then the others), where that ground's row is live; by a hash, half are dressed, in one of its variants.
        /// </summary>
        private void DressWalls(bool everyKind)
        {
            var list = Tiles.Tiles;
            for (int i = 0; i < list.Count; i++)
            {
                var tile = list[i];
                if (tile.Kind != TileKind.Wall || tile.Material != (byte)Simpiens.Simulation.Places.WallMaterial.Stone) continue;
                byte sector = 0;
                foreach (var (dx, dy) in Facing)
                {
                    sector = Clear.SectorOf(tile.X + dx, tile.Y + dy);
                    if (sector != 0 && Clear.IsGround(tile.X + dx, tile.Y + dy)) break;
                    sector = 0;
                }
                if (sector == 0) continue;
                var kind = Map.GroundOf(sector).Kind;
                var row = DressingTable.Get(kind);
                if (row == null || (!row.Live && !everyKind)) continue;
                _wallKind[i] = kind;
                uint h = DressingKit.Hash(tile.X, tile.Y, Salt ^ 0x3A11u);
                _wallVariant[i] = h % 100 < DressedWallShare ? (byte)(1 + h / 100 % WallSprites.Variants) : (byte)0;
            }
        }

        /// <summary>Where a wall looks for the zone it belongs to: the floor its drawn faces look onto first.</summary>
        private static readonly (int Dx, int Dy)[] Facing = { (1, 0), (0, 1), (1, 1), (-1, 0), (0, -1), (-1, -1), (1, -1), (-1, 1) };

        /// <summary>A stone wall's dressed ground (L.5): None where it stands plain for want of a live ground.</summary>
        public GroundKind WallKindOf(int tile) => _wallKind[tile];

        /// <summary>A stone wall's dressed variant (L.5): 0 for plain.</summary>
        public int WallVariantOf(int tile) => _wallVariant[tile];

        /// <summary>True when wall tile <paramref name="tile"/> is an architectural corner, wall end, or doorway jamb (ART-4B Wave 3D).</summary>
        public bool IsWallPillar(int tile) => _wallPillar[tile];

        /// <summary>Marks wall corners, wall ends, and doorway jambs for isometric architectural piers (ART-4B Wave 3D).</summary>
        private void FindWallPillars()
        {
            var list = Tiles.Tiles;
            var map = Map;
            var doorCells = new HashSet<long>();
            for (int d = 0; d < Clear.Doorways.Count; d++)
            {
                var cell = Clear.Doorways[d];
                doorCells.Add(Key(cell.X, cell.Y));
            }
            for (int b = 0; b < map.Buildings.Count; b++)
            {
                var doors = map.Buildings[b].Doors;
                for (int d = 0; d < doors.Count; d++)
                {
                    int dx = SimMath.RoundToInt(doors[d].X - Tiles.Origin.X);
                    int dy = SimMath.RoundToInt(doors[d].Y - Tiles.Origin.Y);
                    doorCells.Add(Key(dx, dy));
                }
            }
            bool SameWall(int x, int y, byte material)
            {
                int idx = TileAt(x, y);
                return idx >= 0 && list[idx].Kind == TileKind.Wall && list[idx].Material == material;
            }
            for (int i = 0; i < list.Count; i++)
            {
                var tile = list[i];
                if (tile.Kind != TileKind.Wall) continue;
                byte mat = tile.Material;
                bool n = SameWall(tile.X, tile.Y + 1, mat);
                bool s = SameWall(tile.X, tile.Y - 1, mat);
                bool e = SameWall(tile.X + 1, tile.Y, mat);
                bool w = SameWall(tile.X - 1, tile.Y, mat);
                int count = (n ? 1 : 0) + (s ? 1 : 0) + (e ? 1 : 0) + (w ? 1 : 0);
                bool corner = (n || s) && (e || w);
                bool end = count <= 1;
                bool jamb = doorCells.Contains(Key(tile.X + 1, tile.Y))
                    || doorCells.Contains(Key(tile.X - 1, tile.Y))
                    || doorCells.Contains(Key(tile.X, tile.Y + 1))
                    || doorCells.Contains(Key(tile.X, tile.Y - 1));
                _wallPillar[i] = corner || end || jamb;
            }
        }

        /// <summary>A ground reaching into a cell from one of its sides (L.2): the cell's tile, the side, and the ground that reaches in.</summary>
        public readonly struct Fringe
        {
            public Fringe(int tile, FloorSide side, GroundKind ground)
            {
                Tile = tile;
                Side = side;
                Ground = ground;
            }

            public int Tile { get; }
            public FloorSide Side { get; }
            public GroundKind Ground { get; }
        }

        /// <summary>A wall's foot shadow (L.2): the floor cell's tile, and the side of it the wall stands on.</summary>
        public readonly struct WallFoot
        {
            public WallFoot(int tile, FloorSide side)
            {
                Tile = tile;
                Side = side;
            }

            public int Tile { get; }
            public FloorSide Side { get; }
        }

        /// <summary>Where a ground reaches over a weaker neighbour (L.2).</summary>
        public IReadOnlyList<Fringe> Fringes => _fringes;

        /// <summary>The walls' foot shadows (L.2): a band on each side of a floor cell where a wall or rock stands.</summary>
        public IReadOnlyList<WallFoot> Shadows => _shadows;

        /// <summary>The tile at cell (<paramref name="x"/>, <paramref name="y"/>), or -1 where the map has none.</summary>
        public int TileAt(int x, int y) => _byCell.TryGetValue(Key(x, y), out int i) ? i : -1;

        /// <summary>The cell one step to <paramref name="side"/> of (<paramref name="x"/>, <paramref name="y"/>).</summary>
        public static (int X, int Y) Beside(int x, int y, FloorSide side) => side switch
        {
            FloorSide.East => (x + 1, y),
            FloorSide.West => (x - 1, y),
            FloorSide.North => (x, y + 1),
            _ => (x, y - 1),
        };

        /// <summary>
        /// The fringes (L.2): wherever two grounds meet on open floor, side by side across a cell's edge, the one of higher priority
        /// (<see cref="GroundSprites.Priority"/>) reaches over the other's cell along that edge.
        /// </summary>
        private void FindFringes()
        {
            var list = Tiles.Tiles;
            for (int i = 0; i < list.Count; i++)
            {
                var here = _ground[i];
                if (here == GroundKind.None) continue;
                for (int side = 0; side < 4; side++)
                {
                    var (x, y) = Beside(list[i].X, list[i].Y, (FloorSide)side);
                    int there = TileAt(x, y);
                    if (there < 0 || _ground[there] == GroundKind.None || _ground[there] == here) continue;
                    if (GroundSprites.Priority(_ground[there]) > GroundSprites.Priority(here)) _fringes.Add(new Fringe(i, (FloorSide)side, _ground[there]));
                }
            }
        }

        /// <summary>The walls' foot shadows (L.2): a band on every side of a floor cell whose neighbour there is wall or rock.</summary>
        private void FindShadows()
        {
            var list = Tiles.Tiles;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Kind != TileKind.Floor) continue;
                for (int side = 0; side < 4; side++)
                {
                    var (x, y) = Beside(list[i].X, list[i].Y, (FloorSide)side);
                    int there = TileAt(x, y);
                    if (there >= 0 && list[there].Kind != TileKind.Floor) _shadows.Add(new WallFoot(i, (FloorSide)side));
                }
            }
        }

        private static readonly Rgba32 White = new Rgba32(255, 255, 255, 255);

        private static long Key(int x, int y) => ((long)x << 32) | (uint)y;

        /// <summary>Where nothing is scattered and where the ground is worn (L.3).</summary>
        public ClearMask Clear { get; }

        /// <summary>A worn cell's value, in percent: on a walk line, and beside one (L.3, LF6: trodden ground a shade darker).</summary>
        public const int WornValue = 80, BesideWornValue = 90;

        /// <summary><paramref name="tint"/> a shade darker where the ground is worn (L.3).</summary>
        private static Rgba32 Worn(Rgba32 tint, int wear) => wear switch
        {
            2 => DressingKit.Scale(tint, WornValue),
            1 => DressingKit.Scale(tint, BesideWornValue),
            _ => tint,
        };

        /// <summary>What the map's dressing is salted with: a hash of its name, so a map is dressed the same on every build and two maps differently.</summary>
        public uint Salt { get; }

        /// <summary>
        /// Which variant of its ground cell (<paramref name="x"/>, <paramref name="y"/>) draws (L.1): a featured one now and then where a slow
        /// noise says its patches lie, so cracks and stones gather; otherwise one of the plain ones, by a hash of the cell.
        /// </summary>
        private byte VariantAt(int x, int y)
        {
            uint h = DressingKit.Hash(x, y, Salt ^ 0x0A21u);
            bool featured = DressingKit.Noise(x, y, FeatureScale, Salt ^ 0xFEA7u) > 160 && h % 100 < FeaturedShare;
            return (byte)(featured ? GroundSprites.PlainVariants + (int)(h / 100 % (GroundSprites.Variants - GroundSprites.PlainVariants)) : (int)(h / 100 % GroundSprites.PlainVariants));
        }

        /// <summary>A ground cell's tint (L.1): its value moved by a slow noise, so a zone reads as patches, not a wash; leaning toward danger (or icy cyan for BitingChill) in a hazard.</summary>
        private Rgba32 GroundTint(int x, int y, HazardKind hazard)
        {
            int value = DarkestValue + DressingKit.Noise(x, y, ValueScale, Salt ^ 0x7A1Eu) * (255 - DarkestValue) / 255;
            if (hazard == HazardKind.None) return new Rgba32((byte)value, (byte)value, (byte)value);
            var lean = FloorBiome.HazardLean(hazard);
            return new Rgba32((byte)SimMath.RoundToInt(value * lean.R), (byte)SimMath.RoundToInt(value * lean.G), (byte)SimMath.RoundToInt(value * lean.B));
        }

        /// <summary>Tile <paramref name="tile"/>'s ground: None for rock, a wall, a building's floor or a zone with no ground line (drawn as before the living floor).</summary>
        public GroundKind GroundOf(int tile) => _ground[tile];

        /// <summary>Which of its ground's variants tile <paramref name="tile"/> draws.</summary>
        public int VariantOf(int tile) => _variant[tile];

        /// <summary>Whether tile <paramref name="tile"/>'s sprite is drawn mirrored.</summary>
        public bool Flip(int tile) => _flip[tile];

        /// <summary>The map's tiles this layer dresses.</summary>
        public MapTileLayer Tiles { get; }

        public MapDefinition Map => Tiles.Map;

        /// <summary>
        /// Dresses <paramref name="tiles"/>. With <paramref name="everyKind"/>, every ground's scatter is placed, live or under review: the
        /// review sheet's swatches (L.0).
        /// </summary>
        public static DressingLayer Build(MapTileLayer tiles, bool everyKind = false) => new DressingLayer(tiles ?? throw new System.ArgumentNullException(nameof(tiles)), everyKind);

        /// <summary>Resolves the art each tile is drawn with in <paramref name="catalog"/>, unless it is the catalogue resolved already.</summary>
        public void Resolve(ArtCatalog catalog)
        {
            if (ReferenceEquals(catalog, _catalog)) return;
            _catalog = catalog;
            var floorBy = new ArtId[3];
            var wallBy = new ArtId[3];
            var lowBy = new ArtId[3];
            for (int m = 0; m < floorBy.Length; m++) floorBy[m] = catalog.Id(ArtKeys.TileFloorOf((Simpiens.Simulation.Places.FloorMaterial)m)); // a building's floor by its material (Epic PLACES plan 1, B.3)
            var planksBy = new ArtId[BuildingSprites.PlankVariants];
            for (int v = 0; v < planksBy.Length; v++) planksBy[v] = catalog.Id(ArtKeys.TileFloorPlanksVariant(v));
            for (int m = 0; m < wallBy.Length; m++)
            {
                wallBy[m] = catalog.Id(ArtKeys.TileWallOf((Simpiens.Simulation.Places.WallMaterial)m));
                lowBy[m] = catalog.Id(ArtKeys.TileWallLowOf((Simpiens.Simulation.Places.WallMaterial)m));
            }
            ArtId stonePillarLow = ArtId.None, timberPillarLow = ArtId.None;
            bool hasStonePillar = catalog.TryId(ArtKeys.TileWallStonePillar, out var stonePillar) && catalog.TryId(ArtKeys.TileWallLowStonePillar, out stonePillarLow);
            bool hasTimberPillar = catalog.TryId(ArtKeys.TileWallTimberPillar, out var timberPillar) && catalog.TryId(ArtKeys.TileWallLowTimberPillar, out timberPillarLow);
            var rock = catalog.Id(ArtKeys.TileRock);
            var grounds = new ArtId[byte.MaxValue + 1, GroundSprites.Variants]; // by GroundKind (a byte), then variant (L.1)
            foreach (var kind in GroundSprites.Kinds)
                for (int v = 0; v < GroundSprites.Variants; v++) grounds[(int)kind, v] = catalog.Id(ArtKeys.Ground(kind, v));
            _fringeArt = new ArtId[byte.MaxValue + 1, 4];
            foreach (var kind in GroundSprites.Kinds)
                for (int side = 0; side < 4; side++) _fringeArt[(int)kind, side] = catalog.Id(ArtKeys.Fringe(kind, (FloorSide)side));
            for (int side = 0; side < 4; side++) _shadowArt[side] = catalog.Id(ArtKeys.WallFoot((FloorSide)side));
            Ambient.Resolve(catalog);
            Fauna.Resolve(catalog);
            _pieceArt = new ArtId[_pieces.Count];
            for (int i = 0; i < _pieces.Count; i++) _pieceArt[i] = catalog.Id(ArtKeys.Scatter(_pieces[i].Kind, _pieces[i].Class, _pieces[i].Variant));
            _landmarkArt = new ArtId[_landmarks.Count];
            for (int i = 0; i < _landmarks.Count; i++)
            {
                var row = _landmarks[i].Row;
                _landmarkArt[i] = row != null ? catalog.Id(ArtKeys.Landmark(row.ArtKey)) : catalog.Missing;
            }
            var list = Tiles.Tiles;
            _art = new ArtId[list.Count];
            _low = new ArtId[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var tile = list[i];
                int material = tile.Material < wallBy.Length ? tile.Material : 0;
                switch (tile.Kind)
                {
                    case TileKind.Floor:
                        _art[i] = _ground[i] != GroundKind.None
                            ? grounds[(int)_ground[i], _variant[i]]
                            : material == (int)Simpiens.Simulation.Places.FloorMaterial.Planks
                                ? planksBy[_variant[i] < planksBy.Length ? _variant[i] : 0]
                                : floorBy[material];
                        break;
                    case TileKind.Rock: _art[i] = rock; break;
                    default:
                        if (_wallPillar[i] && material == (int)Simpiens.Simulation.Places.WallMaterial.Stone && hasStonePillar)
                        {
                            _art[i] = stonePillar;
                            _low[i] = stonePillarLow;
                        }
                        else if (_wallPillar[i] && material == (int)Simpiens.Simulation.Places.WallMaterial.Timber && hasTimberPillar)
                        {
                            _art[i] = timberPillar;
                            _low[i] = timberPillarLow;
                        }
                        else
                        {
                            bool dressed = _wallVariant[i] > 0; // a stone wall dressed for its zone (L.5)
                            _art[i] = dressed ? catalog.Id(ArtKeys.WallDressed(_wallKind[i], low: false, _wallVariant[i])) : wallBy[material];
                            _low[i] = dressed ? catalog.Id(ArtKeys.WallDressed(_wallKind[i], low: true, _wallVariant[i])) : lowBy[material];
                        }
                        break;
                }
            }
        }

        /// <summary>The art tile <paramref name="tile"/> is drawn with: a floor's or rock's, or a wall's standing full height.</summary>
        public ArtId Art(int tile) => _art[tile];

        /// <summary>A wall tile's stub, drawn where the cutaway lowers it.</summary>
        public ArtId Low(int tile) => _low[tile];

        /// <summary>What tile <paramref name="tile"/>'s sprite is tinted with.</summary>
        public Rgba32 Tint(int tile) => _tint[tile];

        /// <summary>
        /// Adds the layers laid over the floor through <paramref name="pen"/>, each faded with the fog over its sector, from the scene's
        /// time <paramref name="viewSeconds"/>.
        /// </summary>
        public void Draw(ScenePen pen, FogOfWar fog, float viewSeconds, long tick = 0, BakedArtOverlays overlays = null, WorldViewFrame frame = null)
        {
            int before = pen.Items.Count;
            AddEdges(pen);
            AddScatter(pen, fog, viewSeconds);
            AddLandmarks(pen, fog, viewSeconds, overlays);
            Ambient.Draw(pen, fog, viewSeconds);
            Fauna.Draw(pen, fog, viewSeconds, tick, Map, frame);
            LastDrawn = pen.Items.Count - before;
        }

        /// <summary>
        /// The set pieces (L.7), hidden by the fog over an uncharted zone as all else is: what stands is sorted among the props by depth;
        /// what lies flat (a drain grate) is a floor mark under whoever walks over it.
        /// </summary>
        private void AddLandmarks(ScenePen pen, FogOfWar fog, float viewSeconds, BakedArtOverlays overlays)
        {
            for (int i = 0; i < _landmarks.Count; i++)
            {
                var landmark = _landmarks[i];
                float shown = fog.Visibility(landmark.Position, viewSeconds);
                if (shown <= 0f) continue;
                var tint = shown < 1f ? new Rgba32(255, 255, 255, (byte)(255 * shown)) : White;
                if (overlays != null && overlays.TryResolve(_landmarkArt[i], viewSeconds, out var ov))
                {
                    bool stands = _landmarkStands[i];
                    if (stands && ov.ShadowSprite >= 0)
                    {
                        ref var shad = ref pen.AddSprite(DrawRole.Shadow, 0f, ov.ShadowSprite, landmark.Position.X, landmark.Position.Y, ov.Width, ov.Height, tint, ov.Sheet);
                        shad.PivotX = ov.PivotX;
                        shad.PivotY = ov.PivotY;
                        shad.FlipX = landmark.Flip;
                        shad.SnapToPixel = true;
                    }
                    ref var body = ref pen.AddSprite(stands ? DrawRole.Prop : DrawRole.FloorMark, stands ? pen.Projection.Depth(landmark.Position) : 0f, ov.BodySprite, landmark.Position.X, landmark.Position.Y, ov.Width, ov.Height, tint, ov.Sheet);
                    body.PivotX = ov.PivotX;
                    body.PivotY = ov.PivotY;
                    body.FlipX = landmark.Flip;
                    body.SnapToPixel = true;
                    continue;
                }
                var art = _catalog.Piece(_landmarkArt[i], viewSeconds);
                ref var item = ref _landmarkStands[i]
                    ? ref pen.Add(DrawRole.Prop, pen.Projection.Depth(landmark.Position), art, landmark.Position, tint)
                    : ref pen.Add(DrawRole.FloorMark, 0f, art, landmark.Position, tint);
                item.FlipX = landmark.Flip;
            }
        }

        /// <summary>
        /// The scatter (L.4), hidden by the fog over an uncharted zone as what stands there is, tinted as the cell it lies on (its patches,
        /// its wear, a hazard's red): what stands is sorted among the props by depth; what lies is a floor mark, under whoever walks over it.
        /// </summary>
        private void AddScatter(ScenePen pen, FogOfWar fog, float viewSeconds)
        {
            for (int i = 0; i < _pieces.Count; i++)
            {
                var piece = _pieces[i];
                float shown = fog.Visibility(piece.At, viewSeconds);
                if (shown <= 0f) continue;
                var tint = _pieceTile[i] >= 0 ? _tint[_pieceTile[i]] : White;
                if (shown < 1f) tint = new Rgba32(tint.R, tint.G, tint.B, (byte)(tint.A * shown));
                var art = _catalog.Piece(_pieceArt[i], _pieceSway[i] < 0f ? 0f : viewSeconds + _pieceSway[i]); // a plant sways with the wind's wave where it stands (L.6)
                ref var item = ref _pieceStands[i] ? ref pen.Add(DrawRole.Prop, pen.Projection.Depth(piece.At), art, piece.At, tint) : ref pen.Add(DrawRole.FloorMark, 0f, art, piece.At, tint);
                item.FlipX = piece.Flip;
            }
        }

        /// <summary>How many items the last <see cref="Draw"/> added, before the view's culling.</summary>
        public int LastDrawn { get; private set; }

        /// <summary>
        /// The edges (L.2), drawn with the floor after its tiles, as its tiles are (under the fog's cloud, never snapped): each fringe over its
        /// cell, tinted as the cell; then each wall's foot shadow over its cell.
        /// </summary>
        private void AddEdges(ScenePen pen)
        {
            for (int i = 0; i < _fringes.Count; i++)
            {
                var fringe = _fringes[i];
                var tile = Tiles.Tiles[fringe.Tile];
                pen.Add(DrawRole.Floor, 0f, _catalog.Piece(_fringeArt[(int)fringe.Ground, (int)fringe.Side], 0f), Tiles.CellCentre(tile.X, tile.Y), _tint[fringe.Tile]);
            }
            for (int i = 0; i < _shadows.Count; i++)
            {
                var tile = Tiles.Tiles[_shadows[i].Tile];
                pen.Add(DrawRole.Floor, 0f, _catalog.Piece(_shadowArt[(int)_shadows[i].Side], 0f), Tiles.CellCentre(tile.X, tile.Y), White);
            }
        }
    }
}
