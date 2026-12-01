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
        private readonly Rgba32[] _tint; // per tile: what its sprite is tinted with
        private ArtCatalog _catalog;
        private ArtId[] _art; // per tile: a floor's, rock's or standing wall's art in the catalogue resolved
        private ArtId[] _low; // per tile: a wall's stub

        private DressingLayer(MapTileLayer tiles)
        {
            Tiles = tiles;
            var list = tiles.Tiles;
            _tint = new Rgba32[list.Count];
            for (int i = 0; i < list.Count; i++) _tint[i] = Rgba32.From(list[i].Tint);
        }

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
            var list = Tiles.Tiles;
            _art = new ArtId[list.Count];
            _low = new ArtId[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var tile = list[i];
                int material = tile.Material < wallBy.Length ? tile.Material : 0;
                switch (tile.Kind)
                {
                    case TileKind.Floor: _art[i] = floorBy[material]; break;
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
