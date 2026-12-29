using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Groups;
using Simpiens.Cognition.Inventory;
using Simpiens.Core.Session;
using Simpiens.Entities;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.People;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.Workshops;
using Simpiens.Simulation.World;

using Simpiens.Presentation.Art;

namespace Simpiens.Presentation
{
    /// <summary>A crawler's passing moments that the view shows over its state (<see cref="CrawlerAppearance.Desired"/>).</summary>
    [Flags]
    public enum CrawlerFlags : byte
    {
        None = 0,
        Tantrum = 1,
        StarvationPanic = 2,
        Yielding = 4,
        Sharing = 8,
        Gossiping = 16,
        /// <summary>Hurt this tick (Epic 10 Part 2, S3, D71): drawn as a blinking red coat over whatever state it shows (<see cref="HurtCoat"/>).</summary>
        Hurt = 32,
        /// <summary>Downed in danger, its clock running (Epic 10 Part 3, K5.8a): drawn lying where it fell.</summary>
        Collapsed = 64,
        /// <summary>Carried by a rescuer (K5.8a): drawn lying across its rescuer's back.</summary>
        Carried = 128,
    }

    /// <summary>
    /// Who a crawler is to the outpost (Epic UI-Beta B2): a guild member wears the guild's tabard on the map, and B3's
    /// portrait frame shows it (iron, bronze, blued steel).
    /// </summary>
    public enum CrawlerStanding : byte
    {
        Resident = 0,
        Drifter = 1,
        GuildMember = 2,
    }

    /// <summary>One entity as the view draws it at the end of a tick: plain data, with no reference into the simulation.</summary>
    public struct EntityView
    {
        public EntityId Id;
        public EntityType Type;
        public ItemType ResourceKind;
        public Vec2 Position;
        /// <summary>A crawler (it has an <see cref="AgentState"/>); the rest are props.</summary>
        public bool IsCrawler;
        public AgentVisualState VisualState;
        public CrawlerFlags Flags;
        /// <summary>A crawler's sector at the end of the tick (for scenes started by entering a zone); -1 for props or with no sectors captured.</summary>
        public int SectorId;
        /// <summary>What a crawler shows worn, slot by slot (graphics V5; every slot since Epic 10 Part 3, K1.5); nothing for props.</summary>
        public WornLook Worn;
        /// <summary>The first salvage a crawler holds, in id order (graphics V5): what it is seen carrying; None for none.</summary>
        public ItemType Carried;
        /// <summary>A crawler's look (Epic UI-Beta B2), its body drawn from it; default (no look) for props and for crawlers given none.</summary>
        public CrawlerLook Look;
        /// <summary>The scars a crawler bears (Epic 11, S6.7), drawn on its body; none for props.</summary>
        public Simpiens.Presentation.Art.People.ScarMarks Scars;
        /// <summary>Who a crawler is to the outpost (Epic UI-Beta B2); Resident for props.</summary>
        public CrawlerStanding Standing;

        /// <summary>What it is doing with its free time (Epic LIFE-1 plan 3, V.4): a begun spell's activity, the fireside at the hearth; none otherwise.</summary>
        public Simpiens.Simulation.Life.Activity Activity;
        /// <summary>One of the patron's people (Epic 11, S4.8): a guild member or a station's artisan; false for the rest and props.</summary>
        public bool Ours;
        /// <summary>A guild member's calling's part in a party (Epic 11, S5.8): its badge over its body; none for the rest and props.</summary>
        public Simpiens.Simulation.Skills.PartyRole Role;
        /// <summary>A creature's kind (Epic 10 Part 3, K2.5); None for crawlers and props.</summary>
        public Simpiens.Simulation.Creatures.CreatureKind Creature;
        /// <summary>What a creature is doing: resting at its place, roaming, chasing, fleeing, going home.</summary>
        public Simpiens.Simulation.Creatures.CreatureMode CreatureMode;
        /// <summary>The crawler a creature is after (its strike lunges at it); empty unless it chases.</summary>
        public EntityId CreatureTarget;
        /// <summary>A creature swung during this tick, hit or miss (Epic 10 Part 3, K2.5: its strike pose).</summary>
        public bool Striking;
        /// <summary>A crawler's health as a share of maximum (0..1, Epic ATMOSPHERE ATM-2); 1 for props.</summary>
        public float CrawlerHealth;
        /// <summary>A creature's health as a share of its whole (Epic 10 Part 3, K10.5b: a boss's health bar); 0 for the rest.</summary>
        public float CreatureHealth;
        /// <summary>A named creature's rank (Epic 11, S7.7, D37): its mark and its name over it; 0 for the rest.</summary>
        public byte CreatureRank;

        /// <summary>A creature (it has a kind), drawn as its kind (<see cref="EntityVisuals.Creature"/>).</summary>
        public readonly bool IsCreature => Creature != Simpiens.Simulation.Creatures.CreatureKind.None;

        /// <summary>A pile's top item (Epic 10 Part 3, K4.5a): its rarest stack, the first on a tie; none for anything else, or a purse alone.</summary>
        public ItemType PileItem;

        /// <summary>A pile that is a dead crawler's body (K5.8b): drawn as a cairn.</summary>
        public bool IsBody;
    }

    /// <summary>
    /// A station as the view draws it at the end of a tick (Epic 10 Part 2, W1.6a): where it stands, whether it is built,
    /// what it is making. Stations aren't entities; the view picks one by <see cref="StationPick"/>.
    /// </summary>
    public struct StationView
    {
        /// <summary>Its index in the map's stations, which is the index commands name.</summary>
        public int Index;
        public StationKind Kind;
        public Vec2 Position;
        public bool Built;
        /// <summary>What it has been ordered to make; None with no order.</summary>
        public ItemType Order;
        /// <summary>A make under way: its inputs taken, so the fire is lit.</summary>
        public bool Lit;
    }

    /// <summary>
    /// The world as the view draws it, at the end of one tick (Epic CLIENT, review A3): every entity in the world, in
    /// registration order (the creatures among them since Epic 10 Part 3, K2.5), and which sectors are charted. The views read frames, never the live simulation; a network
    /// client would fill the same structure from replicated state. Its buffers grow once and are reused.
    /// </summary>
    public sealed class WorldViewFrame
    {
        /// <summary>A notable symmetric bond link captured for selected-crawler map arcs (Epic LIFE-2, L6.5, Q10).</summary>
        public readonly struct BondLink
        {
            public readonly EntityId From;
            public readonly EntityId To;
            public readonly Simpiens.Cognition.Social.BondStage Stage;

            public BondLink(EntityId from, EntityId to, Simpiens.Cognition.Social.BondStage stage)
            {
                From = from;
                To = to;
                Stage = stage;
            }
        }

        private EntityView[] _entities = new EntityView[128];
        private BondLink[] _bonds = new BondLink[64];
        private TradeStallData[] _stalls = new TradeStallData[4];
        private StationView[] _stations = new StationView[4];
        private readonly Dictionary<EntityId, int> _index = new Dictionary<EntityId, int>(128);
        private readonly bool[] _charted = new bool[256];
        private readonly List<ChronicleEvent> _events = new List<ChronicleEvent>(8);
        private Simpiens.Simulation.Combat.ShotRecord[] _shots = new Simpiens.Simulation.Combat.ShotRecord[8];
        private readonly Simpiens.Simulation.Places.DecorKind[] _decor = new Simpiens.Simulation.Places.DecorKind[Simpiens.Simulation.World.MapDefinition.MaxDecorSlots];
        private readonly sbyte[] _beauty = new sbyte[Simpiens.Simulation.World.MapDefinition.MaxBuildings];
        private bool _knowsCharting;

        /// <summary>The tick the frame was captured at.</summary>
        public long Tick { get; private set; }
        /// <summary>Which world it shows: a respawn, a switch or a load starts a new epoch (entity ids repeat between them).</summary>
        public uint Epoch { get; private set; }
        /// <summary>Bit i set when sector i (ids below 64) is charted, as <see cref="ISectorRegistry.ExploredMask"/>.</summary>
        public ulong ChartedMask { get; private set; }
        public bool KnowsCharting => _knowsCharting;

        public int BondCount { get; private set; }

        public ref readonly BondLink Bond(int index) => ref _bonds[index];

        public int Count { get; private set; }

        /// <summary>The stalls at the end of the tick (graphics V5): plain copies, goods and stock included.</summary>
        public int StallCount { get; private set; }

        public ref readonly TradeStallData Stall(int index) => ref _stalls[index];

        /// <summary>The map's stations at the end of the tick (Epic 10 Part 2, W1.6a), in the map's order.</summary>
        public int StationCount { get; private set; }

        public ref readonly StationView Station(int index) => ref _stations[index];

        /// <summary>The shots loosed in the tick (Epic 10 Part 3, K8.4a), crawlers' and creatures', as the creatures' pass decided them.</summary>
        public int ShotCount { get; private set; }

        public ref readonly Simpiens.Simulation.Combat.ShotRecord Shot(int index) => ref _shots[index];

        /// <summary>The trade caravan at the end of the tick (Epic 10 Part 2, the stretch, D70): off the map, walking in or out, or at the stall.</summary>
        public CaravanState Caravan { get; private set; }

        /// <summary>
        /// What the chronicle recorded during this tick (oldest first): crawlers' interactions with each other among them,
        /// which start dynamic scenes (M3 design D9). Empty right after a rebuilt world.
        /// </summary>
        public IReadOnlyList<ChronicleEvent> Events => _events;

        public ref readonly EntityView this[int index] => ref _entities[index];

        public bool TryGetIndex(EntityId id, out int index) => _index.TryGetValue(id, out index);

        /// <summary>What has happened to the world that stays happened (Epic 10 Part 3, K10.5c): the gate's breach.</summary>
        public Simpiens.Simulation.World.WorldFlags WorldFlags { get; private set; }

        /// <summary>Whether the decor in place was captured (Epic PLACES plan 4, E.5); without it the map's first pieces stand.</summary>
        public bool KnowsDecor { get; private set; }

        /// <summary>The piece in the map's decor slot <paramref name="slot"/> at the end of the tick (none for an empty slot or one past the map's).</summary>
        public Simpiens.Simulation.Places.DecorKind DecorIn(int slot) => (uint)slot < (uint)_decor.Length ? _decor[slot] : Simpiens.Simulation.Places.DecorKind.None;

        /// <summary>The beauty of the map's building <paramref name="building"/> at the end of the tick (0 when the decor wasn't captured).</summary>
        public int BeautyOf(int building) => (uint)building < (uint)_beauty.Length ? _beauty[building] : 0;

        /// <summary>The descent gate is breached (K10.5c): drawn open, and its cutscene played once (K10.5d).</summary>
        public bool GateBreached => (WorldFlags & Simpiens.Simulation.World.WorldFlags.GateBreached) != 0;

        /// <summary>True when the final floor's boss has been defeated (Epic 12, D3.1).</summary>
        public bool RunVictory => (WorldFlags & Simpiens.Simulation.World.WorldFlags.RunVictory) != 0;

        /// <summary>1-based dungeon floor index captured for this frame (Epic 12, D3.1).</summary>
        public int FloorIndex { get; private set; } = 1;

        /// <summary>Whether the sector was charted; with no charting captured, its default (<see cref="SectorDefinition.StartsExplored"/>).</summary>
        public bool IsCharted(in SectorDefinition sector) => _knowsCharting ? _charted[sector.Id] : sector.StartsExplored;

        /// <summary>Whether the sector with this id was charted (false when no charting was captured).</summary>
        public bool IsCharted(int sectorId) => _knowsCharting && sectorId >= 0 && sectorId < _charted.Length && _charted[sectorId];

        /// <summary>
        /// True when <paramref name="position"/> (in <paramref name="sectorId"/>, if known) is visible through the fog
        /// in this frame (Producer Decision D1 = C). Doorways / fallback cells (<c>sectorId &lt;= 0</c>) are visible
        /// only when they touch at least one charted sector, or touch no named sector and the fallback sector is charted.
        /// </summary>
        public bool IsPositionCharted(MapDefinition map, int sectorId, Vec2 position)
        {
            if (sectorId > 0)
            {
                if (_knowsCharting) return IsCharted(sectorId);
                return map == null || (map.TryGetSector((byte)sectorId, out var sec) ? sec.StartsExplored : true);
            }
            if (map == null) return !_knowsCharting || (sectorId == 0 && IsCharted(0));

            var found = map.FindSector(position);
            if (found.Id > 0) return IsCharted(found);

            const float margin = 0.75f;
            bool touchedAny = false;
            var sectors = map.Sectors;
            for (int i = 0; i < sectors.Count; i++)
            {
                var sector = sectors[i];
                if (sector.Id == 0) continue;
                bool touches = false;
                for (int p = 0; p < sector.PartCount; p++)
                {
                    var part = sector.Part(p);
                    if (position.X >= part.XMin - margin && position.X <= part.XMax + margin
                        && position.Y >= part.YMin - margin && position.Y <= part.YMax + margin)
                    {
                        touches = true;
                        break;
                    }
                }
                if (!touches) continue;
                touchedAny = true;
                if (IsCharted(sector)) return true;
            }
            return !touchedAny && IsCharted(map.FallbackSector);
        }

        /// <summary>Same doorway-safe fog visibility check against a live <see cref="ISectorRegistry"/>.</summary>
        public static bool IsPositionExplored(ISectorRegistry sectors, int sectorId, Vec2 position)
        {
            if (sectors == null) return true;
            if (sectorId > 0) return sectors.IsExplored(sectorId);
            var map = sectors.Map;
            if (map == null) return sectors.IsExplored(sectors.Fallback.Id);

            var found = map.FindSector(position);
            if (found.Id > 0) return sectors.IsExplored(found.Id);

            const float margin = 0.75f;
            bool touchedAny = false;
            var list = map.Sectors;
            for (int i = 0; i < list.Count; i++)
            {
                var sector = list[i];
                if (sector.Id == 0) continue;
                bool touches = false;
                for (int p = 0; p < sector.PartCount; p++)
                {
                    var part = sector.Part(p);
                    if (position.X >= part.XMin - margin && position.X <= part.XMax + margin
                        && position.Y >= part.YMin - margin && position.Y <= part.YMax + margin)
                    {
                        touches = true;
                        break;
                    }
                }
                if (!touches) continue;
                touchedAny = true;
                if (sectors.IsExplored(sector.Id)) return true;
            }
            return !touchedAny && sectors.IsExplored(map.FallbackSector.Id);
        }

        /// <summary>The decor in place and each building's beauty (Epic PLACES plan 4, E.5), copied without allocating.</summary>
        private void CaptureDecor(Simpiens.Simulation.Places.DecorService decor)
        {
            KnowsDecor = decor != null;
            System.Array.Clear(_decor);
            System.Array.Clear(_beauty);
            if (decor == null) return;
            var pieces = decor.Pieces;
            for (int i = 0; i < pieces.Length && i < _decor.Length; i++) _decor[i] = pieces[i];
            var beauties = decor.Beauties;
            for (int i = 0; i < beauties.Length && i < _beauty.Length; i++) _beauty[i] = beauties[i];
        }

        /// <summary>
        /// Copies <paramref name="entities"/>, the charting of <paramref name="sectors"/> (null: unknown) and the tick's
        /// chronicle <paramref name="events"/> at <paramref name="tick"/>.
        /// </summary>
        public void Capture(IReadOnlyList<WorldEntity> entities, ISectorRegistry sectors, long tick, uint epoch, IReadOnlyList<ChronicleEvent> events = null, IReadOnlyList<TradeStallData> stalls = null, WorkshopService workshops = null,
            in CaravanState caravan = default, IReadOnlyList<Simpiens.Simulation.Combat.ShotRecord> shots = null, Simpiens.Simulation.World.WorldFlags flags = default,
            Simpiens.Simulation.Places.BusinessService businesses = null, Simpiens.Simulation.Places.DecorService decor = null, int floorIndex = 1)
        {
            Caravan = caravan;
            WorldFlags = flags;
            FloorIndex = floorIndex < 1 ? 1 : floorIndex;
            CaptureDecor(decor);
            ShotCount = 0;
            if (shots != null)
            {
                if (_shots.Length < shots.Count) Array.Resize(ref _shots, Math.Max(shots.Count, _shots.Length * 2));
                for (int i = 0; i < shots.Count; i++) _shots[ShotCount++] = shots[i];
            }
            StallCount = 0;
            if (stalls != null)
            {
                if (_stalls.Length < stalls.Count) Array.Resize(ref _stalls, Math.Max(stalls.Count, _stalls.Length * 2));
                for (int i = 0; i < stalls.Count; i++) _stalls[StallCount++] = stalls[i];
            }
            CaptureStations(workshops);

            Tick = tick;
            Epoch = epoch;
            _events.Clear();
            if (events != null) for (int i = 0; i < events.Count; i++) _events.Add(events[i]);
            _knowsCharting = sectors != null;
            ChartedMask = sectors != null ? sectors.ExploredMask : 0UL;
            Array.Clear(_charted, 0, _charted.Length);
            if (sectors != null)
            {
                // Only the map's sectors and the fallback can be charted
                var all = sectors.All;
                for (int i = 0; i < all.Count; i++) _charted[all[i].Id] = sectors.IsExplored(all[i].Id);
                _charted[sectors.Fallback.Id] = sectors.IsExplored(sectors.Fallback.Id);
            }

            _index.Clear();
            Count = 0;
            BondCount = 0;
            if (entities == null) return;
            if (_entities.Length < entities.Count) Array.Resize(ref _entities, Math.Max(entities.Count, _entities.Length * 2));
            for (int i = 0; i < entities.Count; i++)
            {
                var entity = entities[i];
                if (entity == null) continue;
                var agent = entity.Agent;
                var creature = entity.Creature; // a creature (Epic 10 Part 3, K2.5)
                _entities[Count] = new EntityView
                {
                    Id = entity.Id,
                    Type = entity.Type,
                    ResourceKind = entity.ResourceKind,
                    Position = entity.Position,
                    IsCrawler = agent != null,
                    VisualState = agent != null ? agent.VisualState : AgentVisualState.Idle,
                    Flags = agent != null ? FlagsOf(agent) : CrawlerFlags.None,
                    SectorId = (agent != null || creature != null) && sectors != null ? sectors.GetSectorAt(entity.Position).Id : -1,
                    Worn = agent?.Inventory != null ? WornLook.Of(agent.Inventory) : default,
                    Carried = agent == null ? ItemType.None : CarriedOf(agent, businesses),
                    Look = agent != null ? agent.Look : default,
                    Scars = agent != null ? Simpiens.Presentation.Art.People.ScarMarks.Of(agent.Traits) : default,
                    Standing = agent != null ? StandingOf(agent) : CrawlerStanding.Resident,
                    Activity = agent != null ? ActivityOf(agent) : Simpiens.Simulation.Life.Activity.None,
                    Ours = agent != null && (agent.Memberships.Has(GroupType.FactionGuild) || agent.Memberships.Has(GroupType.Workshop)),
                    Role = agent != null && agent.Memberships.Has(GroupType.FactionGuild) ? Simpiens.Simulation.Skills.CallingTable.RoleOf(agent.Traits.Calling) : Simpiens.Simulation.Skills.PartyRole.None,
                    Creature = creature != null ? creature.Kind : Simpiens.Simulation.Creatures.CreatureKind.None,
                    CreatureMode = creature != null ? creature.Mode : default,
                    CreatureTarget = creature != null ? creature.Target : default,
                    CrawlerHealth = agent != null ? (float)(agent.Health / Vitality.MaxHealth) : 1f,
                    CreatureHealth = creature?.Definition != null ? (float)(creature.Health / creature.MaxHealth) : 0f,
                    CreatureRank = creature != null ? creature.Rank : (byte)0,
                    Striking = creature != null && creature.SwungAtTick != 0 && creature.SwungAtTick == (uint)tick,
                    PileItem = entity.Pile != null ? TopItem(entity.Pile) : ItemType.None,
                    IsBody = entity.Pile != null && entity.Pile.IsBody,
                };
                _index[entity.Id] = Count;
                Count++;

                if (agent?.Memory?.AffinityMap != null)
                {
                    foreach (var pair in agent.Memory.AffinityMap)
                    {
                        if (agent.AgentId.CompareTo(pair.Key) >= 0) continue;
                        if (!Simpiens.Simulation.Social.BondStageTable.HasMapBondArc(pair.Value.Stage)) continue;
                        if (BondCount == _bonds.Length) Array.Resize(ref _bonds, _bonds.Length * 2);
                        _bonds[BondCount++] = new BondLink(agent.AgentId, pair.Key, pair.Value.Stage);
                    }
                }
            }
        }

        /// <summary>What <paramref name="agent"/> is doing with its free time (Epic LIFE-1 plan 3, V.4): a begun spell's activity, or the fireside while it relaxes at the hearth.</summary>
        public static Simpiens.Simulation.Life.Activity ActivityOf(Simpiens.Cognition.AgentState agent)
        {
            if (agent.CurrentIntent is Simpiens.Cognition.Contracts.RecreateIntent spell && spell.Begun) return spell.Activity;
            if (agent.HasActivePlan && agent.ActivePlan?.CurrentAction is Simpiens.Cognition.Planning.Actions.RelaxAtAnchorAction
                && agent.VisualState != Simpiens.Entities.AgentVisualState.Walking) return Simpiens.Simulation.Life.Activity.Fireside;
            return Simpiens.Simulation.Life.Activity.None;
        }

        // A pile's rarest stack, the first on a tie (K4.5a)
        private static ItemType TopItem(Simpiens.Simulation.Loot.LootPile pile)
        {
            var top = ItemType.None;
            var rarity = ItemRarity.Common;
            for (int i = 0; i < pile.Count; i++)
            {
                var item = pile.StackAt(i).Type;
                var definition = ItemCatalog.Get(item);
                if (definition == null || (top != ItemType.None && definition.Rarity <= rarity)) continue;
                top = item;
                rarity = definition.Rarity;
            }
            return top;
        }

        private void CaptureStations(WorkshopService workshops)
        {
            StationCount = 0;
            if (workshops == null) return;
            if (_stations.Length < workshops.Count) Array.Resize(ref _stations, Math.Max(workshops.Count, _stations.Length * 2));
            for (int i = 0; i < workshops.Count; i++)
            {
                var state = workshops[i];
                _stations[StationCount++] = new StationView
                {
                    Index = i,
                    Kind = state.Kind,
                    Position = workshops.DefinitionAt(i).Position,
                    Built = state.Built,
                    Order = state.HasOrder ? state.Order : ItemType.None,
                    Lit = state.Built && state.InputsTaken,
                };
            }
        }

        /// <summary>
        /// What a crawler carries for the carried marker: an order it carries to a business's table (Epic PLACES plan 3, L.1, D12: a
        /// tankard or a bowl), else the first resource in its pack.
        /// </summary>
        public static ItemType CarriedOf(AgentState agent, Simpiens.Simulation.Places.BusinessService businesses)
        {
            var serving = businesses != null ? businesses.CarriedBy(agent.AgentId) : ItemType.None;
            if (serving != ItemType.None) return serving;
            return agent.Inventory != null ? agent.Inventory.FirstHeld(ItemCategory.Resource) : ItemType.None;
        }

        /// <summary>A crawler's standing: a member of a guild (the player's, in the live outpost), a drifter, or a resident.</summary>
        public static CrawlerStanding StandingOf(AgentState agent)
            => agent.Memberships.Has(GroupType.FactionGuild) ? CrawlerStanding.GuildMember : agent.IsDrifter ? CrawlerStanding.Drifter : CrawlerStanding.Resident;

        /// <summary>A crawler's passing moments, as a frame captures them.</summary>
        public static CrawlerFlags FlagsOf(AgentState agent)
        {
            var flags = CrawlerFlags.None;
            if (agent.IsInTantrum) flags |= CrawlerFlags.Tantrum;
            if (agent.IsStarvationPanicking) flags |= CrawlerFlags.StarvationPanic;
            if (agent.IsYielding) flags |= CrawlerFlags.Yielding;
            if (agent.IsSharing) flags |= CrawlerFlags.Sharing;
            if (agent.IsGossiping) flags |= CrawlerFlags.Gossiping;
            if (agent.HurtThisTick > 0f) flags |= CrawlerFlags.Hurt;
            if (agent.IsCollapsed) flags |= CrawlerFlags.Collapsed;
            if (agent.CarriedBy != default) flags |= CrawlerFlags.Carried;
            return flags;
        }
    }

    /// <summary>
    /// The view's last two frames (review A3): captured when a tick completes, restarted when the world is rebuilt.
    /// Crawlers are drawn between them at <see cref="Alpha"/>, so they move smoothly between 10 Hz ticks; the picture
    /// runs one tick behind the simulation, the usual price of interpolation. Captures happen on the simulation's
    /// thread; if the simulation moves to its own thread, two buffers become three behind one swap and no reader changes.
    /// </summary>
    public sealed class WorldViewFrames : IDisposable
    {
        private WorldViewFrame _previous = new WorldViewFrame();
        private WorldViewFrame _current = new WorldViewFrame();
        private uint _epoch;
        private SessionHost _host;
        private IWorldRegistry _registry;
        private ISectorRegistry _sectors;
        private ISimulationClock _clock;
        private INarrativeChronicleService _chronicle;
        private ISimulationManager _simulation;
        private ulong _lastEventId;
        private readonly List<ChronicleEvent> _recent = new List<ChronicleEvent>(64);
        private readonly List<ChronicleEvent> _newEvents = new List<ChronicleEvent>(8);

        /// <summary>
        /// Raised after each frame is captured, and once after a rebuilt world's: on the simulation's thread, once per
        /// tick, so what reacts to it (dynamic scenes' triggers) sees every tick, whatever the frame rate.
        /// </summary>
        public event Action<WorldViewFrames> Captured;

        /// <summary>The frame of the tick before <see cref="Current"/> (the same frame right after a rebuild).</summary>
        public WorldViewFrame Previous => _previous;
        /// <summary>The frame of the last completed tick.</summary>
        public WorldViewFrame Current => _current;

        /// <summary>
        /// Which world the frames show (review A5): every respawn, switch or load starts a new one. Unique in the process,
        /// so a view cache keyed on it never mistakes another world (or another frames object) for its own; 0 before
        /// the first capture. View caches compare it instead of guessing from the tick or the map.
        /// </summary>
        public uint Epoch => _epoch;

        private static int s_lastEpoch;

        /// <summary>A move longer than this (world units) in one tick isn't drawn as a glide: a teleport, a load.</summary>
        public const float SnapDistance = 2f;

        private float _alpha = 1f;

        /// <summary>How far the clock is from <see cref="Previous"/> to <see cref="Current"/>: 0 draws the one, 1 the other.</summary>
        public float Alpha
        {
            get => _alpha;
            set => _alpha = SimMath.Clamp01(value);
        }

        /// <summary>
        /// Where the entity at <paramref name="currentIndex"/> in <see cref="Current"/> is drawn this frame: between its
        /// two last positions at <see cref="Alpha"/> when both frames show it in the same world and it moved less than
        /// <see cref="SnapDistance"/>; otherwise where it is now.
        /// </summary>
        public Vec2 DrawnPosition(int currentIndex)
        {
            ref readonly var now = ref _current[currentIndex];
            if (_alpha >= 1f || _previous.Epoch != _current.Epoch || !_previous.TryGetIndex(now.Id, out int before)) return now.Position;
            var from = _previous[before].Position;
            if ((now.Position - from).SqrMagnitude > SnapDistance * SnapDistance) return now.Position;
            return Vec2.Lerp(from, now.Position, _alpha);
        }

        /// <summary>Where the caravan is drawn this frame (Epic 10 Part 2, D70): between its last two ticks, as a crawler is.</summary>
        public Vec2 DrawnCaravanPosition()
        {
            var now = _current.Caravan;
            var before = _previous.Caravan;
            if (_alpha >= 1f || _previous.Epoch != _current.Epoch || !before.IsOnTheMap) return now.Position;
            if ((now.Position - before.Position).SqrMagnitude > SnapDistance * SnapDistance) return now.Position;
            return Vec2.Lerp(before.Position, now.Position, _alpha);
        }

        /// <summary>Where an entity is drawn this frame; false when the world doesn't have it.</summary>
        public bool TryGetDrawnPosition(EntityId id, out Vec2 position)
        {
            if (_current.TryGetIndex(id, out int index))
            {
                position = DrawnPosition(index);
                return true;
            }
            position = default;
            return false;
        }

        /// <summary>
        /// Captures the session's world from now on: after every completed tick, and afresh (a new epoch) on every
        /// respawn, switch or load. Captures once at once.
        /// </summary>
        /// <param name="simulation">Where the stalls (graphics V5) and the stations (Epic 10 Part 2) come from; none without it.</param>
        public void Follow(SessionHost host, IWorldRegistry registry, ISectorRegistry sectors, ISimulationClock clock, INarrativeChronicleService chronicle = null, ISimulationManager simulation = null)
        {
            Dispose();
            _simulation = simulation;
            _host = host;
            _registry = registry;
            _sectors = sectors;
            _clock = clock;
            _chronicle = chronicle;
            if (_host != null)
            {
                _host.TickCompleted += OnTickCompleted;
                _host.SessionChanged += OnSessionChanged;
            }
            Restart(_registry?.ActiveEntities, _sectors, _clock != null ? _clock.CurrentTick : 0, _simulation?.ActiveStalls, _simulation?.Workshops);
        }

        /// <summary>The next frame: <see cref="Current"/> becomes <see cref="Previous"/>, with the chronicle's new events.</summary>
        /// <param name="caravanInterval">The supply visits' interval the caravan keeps (Epic 10 Part 2, D70); 0: the simulation's.</param>
        public void Capture(IReadOnlyList<WorldEntity> entities, ISectorRegistry sectors, long tick, IReadOnlyList<TradeStallData> stalls = null, WorkshopService workshops = null, uint caravanInterval = 0)
        {
            CaptureFrame(entities, sectors, tick, TakeNewEvents(), stalls, workshops, caravanInterval);
            Captured?.Invoke(this);
        }

        /// <summary>A rebuilt world: a new epoch, and both frames show it, so nothing carries over from the old world (its chronicle's past included).</summary>
        public void Restart(IReadOnlyList<WorldEntity> entities, ISectorRegistry sectors, long tick, IReadOnlyList<TradeStallData> stalls = null, WorkshopService workshops = null, uint caravanInterval = 0)
        {
            _epoch = unchecked((uint)System.Threading.Interlocked.Increment(ref s_lastEpoch));
            _lastEventId = NewestEventId();
            CaptureFrame(entities, sectors, tick, null, stalls, workshops, caravanInterval);
            CaptureFrame(entities, sectors, tick, null, stalls, workshops, caravanInterval);
            Captured?.Invoke(this);
        }

        private void CaptureFrame(IReadOnlyList<WorldEntity> entities, ISectorRegistry sectors, long tick, IReadOnlyList<ChronicleEvent> events, IReadOnlyList<TradeStallData> stalls, WorkshopService workshops, uint caravanInterval = 0)
        {
            var next = _previous;
            _previous = _current;
            _current = next;
            // The caravan, where the simulation's schedule puts it at this tick (D70)
            var route = sectors?.Map?.CaravanRoute;
            uint interval = caravanInterval != 0 ? caravanInterval : _simulation?.Economy != null ? _simulation.Economy.Supply.RestockIntervalTicks : 0u;
            var caravan = route != null ? Simpiens.Simulation.Economy.Caravan.At(tick, interval, route) : default;
            _current.Capture(entities, sectors, tick, _epoch, events, stalls, workshops, caravan, _simulation?.Creatures?.ShotsThisTick, _simulation?.WorldFlags ?? default, _simulation?.Businesses, _simulation?.Decor, _simulation?.FloorIndex ?? 1);
        }

        /// <summary>The events the chronicle recorded since the last capture, oldest first (it holds the newest first).</summary>
        private List<ChronicleEvent> TakeNewEvents()
        {
            _newEvents.Clear();
            if (_chronicle == null) return _newEvents;
            _chronicle.GetAllRecentEvents(_recent, _recent.Capacity);
            for (int i = _recent.Count - 1; i >= 0; i--)
            {
                if (_recent[i].EventId <= _lastEventId) continue;
                _newEvents.Add(_recent[i]);
                _lastEventId = _recent[i].EventId;
            }
            return _newEvents;
        }

        private ulong NewestEventId()
        {
            if (_chronicle == null) return 0UL;
            _chronicle.GetAllRecentEvents(_recent, 1);
            return _recent.Count > 0 ? _recent[0].EventId : 0UL;
        }

        private void OnTickCompleted(long tick) => Capture(_registry?.ActiveEntities, _sectors, tick, _simulation?.ActiveStalls, _simulation?.Workshops);

        private void OnSessionChanged(ISessionDefinition session) => Restart(_registry?.ActiveEntities, _sectors, _clock != null ? _clock.CurrentTick : 0, _simulation?.ActiveStalls, _simulation?.Workshops);

        public void Dispose()
        {
            if (_host == null) return;
            _host.TickCompleted -= OnTickCompleted;
            _host.SessionChanged -= OnSessionChanged;
            _host = null;
        }
    }
}
