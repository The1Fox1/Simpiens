namespace Simpiens.Simulation.World
{
    /// <summary>
    /// What a zone's ground is (Epic PLACES plan 4, L.1; the living floor): a presentation hint, as the map's labels are. The client draws
    /// the zone's floor, its scatter and its walls by it; nothing the simulation reads, and the save's fingerprint doesn't hold it, so a
    /// new kind or a change of kind moves only pictures. A new kind is a value here (never reused) and its look in the client's tables.
    /// </summary>
    public enum GroundKind : byte
    {
        /// <summary>No ground line: the zone's flagstone tinted by its label, the look before the living floor.</summary>
        None = 0,
        /// <summary>Flagstones laid and worn smooth: the square, the workshop row, the guildhall.</summary>
        Worked = 1,
        /// <summary>Tilled soil between the plots, grass at the edges.</summary>
        Garden = 2,
        /// <summary>Packed dirt and gravel, broken stone: the quarry and the seam.</summary>
        Rubble = 3,
        /// <summary>Slick stone and standing water: the Sump and the flooded gallery.</summary>
        Damp = 4,
        /// <summary>Moss and loam over old stone: the grove and the overgrowth.</summary>
        Overgrown = 5,
        /// <summary>Dark stone with glowing veins: the glow caves.</summary>
        Crystal = 6,
        /// <summary>A road's packed earth and ruts: where the road meets the outpost.</summary>
        Dirt = 7,
        /// <summary>Old cut stone, cracked and worn: the stairwell at the floor's edge.</summary>
        Ancient = 8,
    }

    /// <summary>A zone's ground (L.1): its kind, and how thick its scatter lies in percent of its kind's own (100).</summary>
    public readonly struct GroundDefinition
    {
        public readonly byte SectorId;
        public readonly GroundKind Kind;
        /// <summary>The zone's scatter in percent of its kind's density: the overgrowth's thicker than the grove's (L.4).</summary>
        public readonly int Density;

        public GroundDefinition(byte sectorId, GroundKind kind, int density = 100)
        {
            SectorId = sectorId;
            Kind = kind;
            Density = density;
        }

        /// <summary>The most a zone's scatter may thicken past its kind's.</summary>
        public const int MaxDensity = 300;
    }
}
