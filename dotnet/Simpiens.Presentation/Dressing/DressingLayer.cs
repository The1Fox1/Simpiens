using Simpiens.Presentation.Art;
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
        public const int FeaturedShare = 45;

        /// <summary>The value noise over a ground's cells: the darkest a cell's tint goes (255 is none), and the noise's lattice in cells.</summary>
        public const int DarkestValue = 212, ValueScale = 7, FeatureScale = 5;

        /// <summary>How a hazard zone's ground leans toward danger (Epic 10 G2's red), multiplied into its tint: the danger reads before the label.</summary>
        public static readonly Rgba DangerLean = new Rgba(1f, 0.8f, 0.76f);

        private readonly Rgba32[] _tint; // per tile: what its sprite is tinted with
        private readonly GroundKind[] _ground; // per tile: its zone's ground, for a floor cell of flagstone in a zone with a ground line
        private readonly byte[] _variant; // per tile: which of its ground's variants
        private readonly bool[] _flip; // per tile: its sprite mirrored
        private ArtCatalog _catalog;
        private ArtId[] _art; // per tile: a floor's, rock's or standing wall's art in the catalogue resolved
        private ArtId[] _low; // per tile: a wall's stub

        private DressingLayer(MapTileLayer tiles)
        {
            Tiles = tiles;
            Salt = DressingKit.HashOf(tiles.Map.Name);
            var map = tiles.Map;
            var list = tiles.Tiles;
            _tint = new Rgba32[list.Count];
            _ground = new GroundKind[list.Count];
            _variant = new byte[list.Count];
            _flip = new bool[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var tile = list[i];
                _tint[i] = Rgba32.From(tile.Tint);
                // The ground (L.1): a zone's own floor of flagstone, where the map gives the zone a ground line; a building's floor keeps its material
                if (tile.Kind != TileKind.Floor || tile.Material != (byte)Simpiens.Simulation.Places.FloorMaterial.Flagstone) continue;
                if (!MapTileLayer.TryGetSectorIndex(map, tiles.CellCentre(tile.X, tile.Y), out int sector)) continue;
                var ground = map.GroundOf(map.Sectors[sector].Id);
                if (ground.Kind == GroundKind.None) continue;
                _ground[i] = ground.Kind;
                _variant[i] = VariantAt(tile.X, tile.Y);
                _flip[i] = (DressingKit.Hash(tile.X, tile.Y, Salt ^ 0xF11Bu) & 1u) != 0;
                _tint[i] = GroundTint(tile.X, tile.Y, map.Sectors[sector].Hazard.IsHazardous);
            }
        }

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

        /// <summary>A ground cell's tint (L.1): its value moved by a slow noise, so a zone reads as patches, not a wash; leaning toward danger in a hazard.</summary>
        private Rgba32 GroundTint(int x, int y, bool hazard)
        {
            int value = DarkestValue + DressingKit.Noise(x, y, ValueScale, Salt ^ 0x7A1Eu) * (255 - DarkestValue) / 255;
            if (!hazard) return new Rgba32((byte)value, (byte)value, (byte)value);
            return new Rgba32((byte)SimMath.RoundToInt(value * DangerLean.R), (byte)SimMath.RoundToInt(value * DangerLean.G), (byte)SimMath.RoundToInt(value * DangerLean.B));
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

        /// <summary>Dresses <paramref name="tiles"/>.</summary>
        public static DressingLayer Build(MapTileLayer tiles) => new DressingLayer(tiles ?? throw new System.ArgumentNullException(nameof(tiles)));

        /// <summary>Resolves the art each tile is drawn with in <paramref name="catalog"/>, unless it is the catalogue resolved already.</summary>
        public void Resolve(ArtCatalog catalog)
        {
            if (ReferenceEquals(catalog, _catalog)) return;
            _catalog = catalog;
            var floorBy = new ArtId[3];
            var wallBy = new ArtId[3];
            var lowBy = new ArtId[3];
            for (int m = 0; m < floorBy.Length; m++) floorBy[m] = catalog.Id(ArtKeys.TileFloorOf((Simpiens.Simulation.Places.FloorMaterial)m)); // a building's floor by its material (Epic PLACES plan 1, B.3)
            for (int m = 0; m < wallBy.Length; m++)
            {
                wallBy[m] = catalog.Id(ArtKeys.TileWallOf((Simpiens.Simulation.Places.WallMaterial)m));
                lowBy[m] = catalog.Id(ArtKeys.TileWallLowOf((Simpiens.Simulation.Places.WallMaterial)m));
            }
            var rock = catalog.Id(ArtKeys.TileRock);
            var grounds = new ArtId[byte.MaxValue + 1, GroundSprites.Variants]; // by GroundKind (a byte), then variant (L.1)
            foreach (var kind in GroundSprites.Kinds)
                for (int v = 0; v < GroundSprites.Variants; v++) grounds[(int)kind, v] = catalog.Id(ArtKeys.Ground(kind, v));
            var list = Tiles.Tiles;
            _art = new ArtId[list.Count];
            _low = new ArtId[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var tile = list[i];
                int material = tile.Material < wallBy.Length ? tile.Material : 0;
                switch (tile.Kind)
                {
                    case TileKind.Floor: _art[i] = _ground[i] != GroundKind.None ? grounds[(int)_ground[i], _variant[i]] : floorBy[material]; break;
                    case TileKind.Rock: _art[i] = rock; break;
                    default:
                        _art[i] = wallBy[material];
                        _low[i] = lowBy[material];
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
        public void Draw(ScenePen pen, FogOfWar fog, float viewSeconds)
        {
        }
    }
}
