using MemoryPack;

namespace Simpiens.Simulation.Persistence
{
    /// <summary>
    /// A whole session at one tick (Milestone 1 save/load): the header, then one block per owner. Every block is plain
    /// data in a fixed order (records sorted by id, crawlers in spawn order), so capturing the same state twice gives the
    /// same bytes whatever order its dictionaries were filled in.
    /// Not saved: work in progress (intents, plans, and the bunk claims and contention that depend on them: crawlers
    /// decide afresh after a load), derived state (snapshots, the spatial and nav grids, the agent and world registries),
    /// and what the session definition provides (the map and the economy tuning).
    /// </summary>
    [MemoryPackable]
    public sealed partial class SessionSave
    {
        public SessionSaveHeader Header { get; set; }

        /// <summary>One per crawler, in spawn order (the order they tick in).</summary>
        public CrawlerSave[] Crawlers { get; set; }

        public EconomySave Economy { get; set; }
        public WorldSave World { get; set; }
        public GroupSave Groups { get; set; }
        public ChronicleSave Chronicle { get; set; }

        /// <summary>The session host's: who comes in next (Epic 10 G1, drifters).</summary>
        public PopulationSave Population { get; set; }

        /// <summary>The player's guild: its group, members' contracts and cooldowns (Epic 10 G4).</summary>
        public GuildSave Guild { get; set; }

        /// <summary>The stations: built or not, their orders and makes in progress (Epic 10 Part 2).</summary>
        public WorkshopSave Workshops { get; set; }

        /// <summary>The businesses: their owners, tills and shelves (Epic PLACES plan 3, B.1; format 16).</summary>
        public BusinessSave Businesses { get; set; }

        /// <summary>The decor in place, the player's buys and take-outs since the map's first pieces (Epic PLACES plan 4, E.5; format 17).</summary>
        public DecorSave Decor { get; set; }

        /// <summary>Lifetime run statistics, slain legends, and floor milestones (Epic 12, D1.2; format 20).</summary>
        public RunStatsSave RunStats { get; set; }
    }

    /// <summary>
    /// The drifters' schedule (the next arrival's tick, -1 for none, and how many have come), and everyone who has left,
    /// sorted by id: the chronicle still names them after they go (Epic UI-Beta B1, plan D4).
    /// </summary>
    [MemoryPackable]
    public sealed partial class PopulationSave
    {
        public long NextDrifterTick { get; set; }
        public int DriftersArrived { get; set; }
        public DepartedSave[] Departed { get; set; }

        /// <summary>Newcomers due after residents' deaths, and how many have come (Epic 10 Part 3, K5.6; inside format 11).</summary>
        public uint[] NewcomersDue { get; set; }
        public int NewcomersArrived { get; set; }
    }

    /// <summary>A crawler who has left the session: who it was and what it looked like.</summary>
    [MemoryPackable]
    public sealed partial class DepartedSave
    {
        public EntityId Id { get; set; }
        public string GivenName { get; set; }
        public Simpiens.Simulation.People.CrawlerLook Look { get; set; }

        /// <summary>Whether it died and of what, and when it left (Epic 10 Part 3, K5.4a; inside format 11).</summary>
        public Simpiens.Simulation.DeathCause Cause { get; set; }
        public byte CauseDetail { get; set; }
        public uint Tick { get; set; }
    }
}
