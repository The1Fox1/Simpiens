using System;

namespace Simpiens.Simulation.Places
{
    /// <summary>
    /// A kind of building (Epic PLACES, A1, plan 1's D4). Never reuse a value: plan 2 saves a building's state by its kind. None is
    /// an empty lot (D5).
    /// </summary>
    public enum BuildingKind : byte
    {
        None = 0,
        Bunkhouse = 1,
        Barracks = 2,
        /// <summary>The tavern hall (Epic PLACES plan 2, T.3, D9): it hosts the bar, the kitchen and the brew barrel.</summary>
        TavernHall = 3,
    }

    /// <summary>How big a building's lot is, from its footprint's area (D2): a kind stands only on a lot at least its row's size.</summary>
    public enum LotSize : byte
    {
        Small = 1,
        Medium = 2,
        Large = 3,
    }

    /// <summary>What a building's walls are drawn as (D9). A zone's walls are stone.</summary>
    public enum WallMaterial : byte
    {
        Stone = 0,
        Timber = 1,
        /// <summary>A lot's: a low course of stone where the walls will stand.</summary>
        Foundations = 2,
    }

    /// <summary>What a building's floor is drawn as (D9). A zone's floor is flagstone.</summary>
    public enum FloorMaterial : byte
    {
        Flagstone = 0,
        Planks = 1,
        /// <summary>A lot's: bare ground.</summary>
        Bare = 2,
    }

    /// <summary>
    /// One building kind's row (Epic PLACES, plan 1's D4; the epic's "every new system is a table"): its words, what it is for, the
    /// lot it needs, its walls and floor, its art key (the kind's name in kebab case), and the station kinds it hosts (plan 2's
    /// D8). Code asks the row, never the kind.
    /// </summary>
    public sealed class BuildingKindDefinition
    {
        private static readonly Simpiens.Simulation.Items.StationKind[] NoStations = new Simpiens.Simulation.Items.StationKind[0];

        public BuildingKindDefinition(BuildingKind kind, string word, string title, string description, LotSize size, WallMaterial walls, FloorMaterial floor, string artKey,
            params Simpiens.Simulation.Items.StationKind[] hosts)
            : this(kind, word, title, description, size, walls, floor, artKey, businessHours: 0, ownerWord: null, hosts)
        {
        }

        public BuildingKindDefinition(BuildingKind kind, string word, string title, string description, LotSize size, WallMaterial walls, FloorMaterial floor, string artKey,
            byte businessHours, string ownerWord, params Simpiens.Simulation.Items.StationKind[] hosts)
        {
            BusinessHours = businessHours;
            OwnerWord = ownerWord ?? string.Empty;
            _hosts = hosts ?? NoStations;
            Kind = kind;
            Word = word;
            Title = title;
            Description = description;
            Size = size;
            Walls = walls;
            Floor = floor;
            ArtKey = artKey;
        }

        public BuildingKind Kind { get; }

        /// <summary>The player's word inside a line: "bunkhouse", "empty lot".</summary>
        public string Word { get; }

        /// <summary>Its title, as its sign and the map's label say it: "Bunkhouse".</summary>
        public string Title { get; }

        /// <summary>What it is for, in a line.</summary>
        public string Description { get; }

        /// <summary>The smallest lot it stands on.</summary>
        public LotSize Size { get; }

        public WallMaterial Walls { get; }
        public FloorMaterial Floor { get; }

        /// <summary>Its art key's last part.</summary>
        public string ArtKey { get; }

        /// <summary>The station kinds a building of this kind may hold (Epic PLACES plan 2, D8); a station outside every building stands open-air in its zone.</summary>
        public System.Collections.Generic.IReadOnlyList<Simpiens.Simulation.Items.StationKind> Hosts => _hosts;

        private readonly Simpiens.Simulation.Items.StationKind[] _hosts;

        /// <summary>
        /// Whether a building of this kind is a business (Epic PLACES plan 3, D13; the epic's "business"): a resident owns and runs it, its
        /// stations, their staff, its venue and its own till and shelf (<see cref="BusinessService"/>): a kind with business hours.
        /// </summary>
        public bool IsBusiness => BusinessHours != 0;

        /// <summary>
        /// A business's hours (Epic PLACES plan 3, B.2, D3), a <see cref="Simpiens.Simulation.Workshops.ShiftBlocks"/> mask: its owner's
        /// working block at the station that serves, and its staff's; none for a building that is no business.
        /// </summary>
        public byte BusinessHours { get; }

        /// <summary>A business's owner in the player's words (Epic PLACES plan 3, L.1, D12): "innkeeper"; empty for a building that is no business.</summary>
        public string OwnerWord { get; }

        /// <summary>
        /// How many decor slots a building of this kind has at most (Epic PLACES plan 4, E.2, D3): the map places them, on its walls,
        /// in its corners and on its floor, each holding one piece that fits it. None on an empty lot.
        /// </summary>
        public byte DecorSlots { get; init; }

        /// <summary>Whether a building of this kind may hold a station of <paramref name="station"/>'s kind.</summary>
        public bool CanHost(Simpiens.Simulation.Items.StationKind station) => System.Array.IndexOf(_hosts, station) >= 0;

        public override string ToString() => Kind.ToString();
    }

    /// <summary>
    /// The building kinds, as a table (Epic PLACES, plan 1's D4). Static and immutable, as the station table is. A new kind is a
    /// <see cref="BuildingKind"/> value and a row here; its lots on the map; its look by its walls and floor.
    /// </summary>
    public static class BuildingTable
    {
        /// <summary>A footprint of this area or more is a medium lot (wall centre lines: 8 × 8).</summary>
        public const float MediumFrom = 64f;

        /// <summary>A footprint of this area or more is a large lot (16 × 8).</summary>
        public const float LargeFrom = 128f;

        private static readonly BuildingKindDefinition[] ById = Build();

        private static BuildingKindDefinition[] Build()
        {
            var rows = new[]
            {
                new BuildingKindDefinition(BuildingKind.None, "empty lot", "Empty Lot", "Foundations where a building may stand.",
                    LotSize.Small, WallMaterial.Foundations, FloorMaterial.Bare, "lot"),
                new BuildingKindDefinition(BuildingKind.Bunkhouse, "bunkhouse", "Bunkhouse", "Bunks where the outpost's residents sleep.",
                    LotSize.Medium, WallMaterial.Timber, FloorMaterial.Planks, "bunkhouse") { DecorSlots = 3 },
                new BuildingKindDefinition(BuildingKind.Barracks, "barracks", "Barracks", "The guild's bunks, one kept for each member.",
                    LotSize.Small, WallMaterial.Timber, FloorMaterial.Planks, "barracks") { DecorSlots = 2 },
                new BuildingKindDefinition(BuildingKind.TavernHall, "tavern hall", "Tavern Hall", "Where the outpost drinks, eats and plays dice of an evening.",
                    LotSize.Large, WallMaterial.Timber, FloorMaterial.Planks, "tavern-hall", businessHours: Simpiens.Simulation.Workshops.ShiftBlocks.EveningShift, ownerWord: "innkeeper", Simpiens.Simulation.Items.StationKind.Bar,
                    Simpiens.Simulation.Items.StationKind.Kitchen, Simpiens.Simulation.Items.StationKind.BrewBarrel) { DecorSlots = 6 },
            };
            int capacity = 0;
            foreach (var row in rows) capacity = Math.Max(capacity, (int)row.Kind + 1);
            var byId = new BuildingKindDefinition[capacity];
            foreach (var row in rows)
            {
                if (byId[(int)row.Kind] != null) throw new ArgumentException($"Two rows for {row.Kind}.");
                byId[(int)row.Kind] = row;
            }
            return byId;
        }

        /// <summary>The row of <paramref name="kind"/>; the empty lot's for a kind with no row.</summary>
        public static BuildingKindDefinition Get(BuildingKind kind) => (int)kind < ById.Length && ById[(int)kind] != null ? ById[(int)kind] : ById[0];

        /// <summary>Every row, in kind order (the empty lot first).</summary>
        public static System.Collections.Generic.IReadOnlyList<BuildingKindDefinition> All { get; } = Array.FindAll(ById, r => r != null);

        /// <summary>The lot a footprint makes, by its area (wall centre lines).</summary>
        public static LotSize SizeOf(RectF footprint)
        {
            float area = footprint.Width * footprint.Height;
            return area >= LargeFrom ? LotSize.Large : area >= MediumFrom ? LotSize.Medium : LotSize.Small;
        }
    }
}
