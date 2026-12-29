using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Groups;
using Simpiens.Diagnostics;
using Simpiens.Narrative;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.World;
using ZLogger;

namespace Simpiens.Simulation.Workshops
{
    /// <summary>
    /// What the workshops need from the simulation: the stall they work from and pay from (Q7), the ledger, the crawlers
    /// they hire, the groups their crews are, and the guild (one role at a time, D6).
    /// </summary>
    public interface IWorkshopHost : Simpiens.Simulation.Skills.ISkillPractice
    {
        IReadOnlyList<TradeStallData> ActiveStalls { get; }
        void UpdateStall(TradeStallData stall);
        IEconomyLedger EconomyLedger { get; }
        INarrativeChronicleService ChronicleService { get; }
        EconomyTuning Economy { get; }
        int GetSectorForPosition(Vec2 position);
        bool TryGetCrawler(EntityId crawlerId, out AgentState crawler);
        IGroupRegistry Groups { get; }
        Simpiens.Simulation.Guild.GuildService Guild { get; }

        /// <summary>The businesses (Epic PLACES plan 3, S.1): a business's owner employs its staff, and its till pays them.</summary>
        Simpiens.Simulation.Places.BusinessService Businesses { get; }
    }

    /// <summary>
    /// The outpost's stations (Epic 10 Part 2, W0.5, D5): one <see cref="StationState"/> per station of the loaded map,
    /// in the map's order, owned here as the guild's state is by its service, and saved in its own block. It follows
    /// the map the simulation loads; a respawn starts every station unbuilt. Main thread only.
    /// </summary>
    public sealed class WorkshopService
    {
        /// <summary>The ledger's sink for building stations (D10).</summary>
        public const string ConstructionSinkName = "Construction";

        private MapDefinition _map;
        private StationState[] _stations = Array.Empty<StationState>();

        // The artisans' contracts in hire order (the order wages are paid in), and who can't be hired again yet (D9)
        private readonly List<ArtisanContract> _artisans = new List<ArtisanContract>(4);
        private readonly Dictionary<EntityId, uint> _cooldowns = new Dictionary<EntityId, uint>();
        private readonly List<ArtisanContract> _quitting = new List<ArtisanContract>(4);

        /// <summary>The masterpieces made at the stations, and their provenance (Epic 11, S8.1, D40), saved in this block.</summary>
        public MasterpieceService Masterpieces { get; } = new MasterpieceService();

        /// <summary>The loaded map's stations.</summary>
        public int Count => _stations.Length;

        /// <summary>The <paramref name="index"/>-th station's state, a copy.</summary>
        public StationState this[int index] => _stations[index];

        /// <summary>Which stations stand (bit i = station i, Epic 11, S3.4): published in the snapshot, so cognition finds a built drill yard.</summary>
        public ulong BuiltMask
        {
            get
            {
                ulong mask = 0;
                for (int i = 0; i < _stations.Length && i < 64; i++) if (_stations[i].Built) mask |= 1UL << i;
                return mask;
            }
        }

        /// <summary>Where the <paramref name="index"/>-th station stands, and what kind it is.</summary>
        public StationDefinition DefinitionAt(int index) => _map.Stations[index];

        /// <summary>Lays out <paramref name="map"/>'s stations, none built, unless it is the map already followed. Returns this.</summary>
        public WorkshopService Follow(MapDefinition map)
        {
            if (ReferenceEquals(map, _map)) return this;
            _map = map;
            int count = map != null ? map.Stations.Count : 0;
            _stations = count == 0 ? Array.Empty<StationState>() : new StationState[count];
            for (int i = 0; i < count; i++) _stations[i] = StationState.Unbuilt(map.Stations[i].Kind);
            return this;
        }

        /// <summary>Forgets every station (a respawn or a load); the next <see cref="Follow"/> lays the map's out afresh.</summary>
        public void Reset()
        {
            _map = null;
            _stations = Array.Empty<StationState>();
            _artisans.Clear();
            _cooldowns.Clear();
            Masterpieces.Reset();
        }

        /// <summary>Every artisan's contract, in hire order.</summary>
        public IReadOnlyList<ArtisanContract> Artisans => _artisans;

        public bool IsArtisan(EntityId crawlerId) => IndexOfArtisan(crawlerId) >= 0;

        public bool TryGetContract(EntityId crawlerId, out ArtisanContract contract)
        {
            int i = IndexOfArtisan(crawlerId);
            contract = i >= 0 ? _artisans[i] : default;
            return i >= 0;
        }

        /// <summary>Who works the station at <paramref name="index"/>; default when nobody does.</summary>
        public EntityId ArtisanAt(int index)
        {
            for (int i = 0; i < _artisans.Count; i++)
            {
                if (_artisans[i].StationIndex == index) return _artisans[i].CrawlerId;
            }
            return default;
        }

        /// <summary>Whether the station at <paramref name="index"/> stands in a business (Epic PLACES plan 3, S.3): its owner's to build, staff and order.</summary>
        public bool IsBusinessStation(int index) => Simpiens.Simulation.Places.BusinessService.OfStation(_map, index) >= 0;

        /// <summary>How many hands work the station at <paramref name="index"/> (Epic PLACES plan 3, S.1: two at the bar).</summary>
        public int CrewAt(int index)
        {
            int count = 0;
            for (int i = 0; i < _artisans.Count; i++) if (_artisans[i].StationIndex == index) count++;
            return count;
        }

        /// <summary>The tick before which <paramref name="crawlerId"/> can't be hired again (0 when it can).</summary>
        public uint CooldownUntil(EntityId crawlerId) => _cooldowns.TryGetValue(crawlerId, out uint until) ? until : 0;

        /// <summary>The station with <paramref name="key"/> on the map, or -1.</summary>
        public int IndexOf(string key)
        {
            for (int i = 0; i < _stations.Length; i++)
            {
                if (_map.Stations[i].Key == key) return i;
            }
            return -1;
        }

        /// <summary>The first station of <paramref name="kind"/>, or -1.</summary>
        public int IndexOf(StationKind kind)
        {
            for (int i = 0; i < _stations.Length; i++)
            {
                if (_stations[i].Kind == kind) return i;
            }
            return -1;
        }

        /// <summary>The rule's verdict on building the station at <paramref name="index"/> now, without acting.</summary>
        public WorkshopRules.Check CanBuild(IWorkshopHost host, int index)
        {
            bool hasStall = host?.ActiveStalls != null && host.ActiveStalls.Count > 0;
            return WorkshopRules.CheckBuild(this, index, hasStall, hasStall ? host.ActiveStalls[0].TreasuryGold : 0, Tuning(host));
        }

        /// <summary>
        /// Builds the station at <paramref name="index"/> (D10): the stall pays the construction, which leaves the economy
        /// as the <see cref="ConstructionSinkName"/> sink, and the station stands, ready for an artisan and an order.
        /// Refused, it changes nothing.
        /// </summary>
        public WorkshopRules.Check Build(IWorkshopHost host, int index, uint tick)
        {
            var check = CanBuild(host, index);
            if (check != WorkshopRules.Check.Ok)
            {
                SimLog.Economy.ZLogWarning($"Build refused for station {index}: {check} ({WorkshopRules.Describe(check, this, index, Tuning(host))})");
                return check;
            }
            uint cost = Tuning(host).CostOf(_stations[index].Kind);
            var stall = host.ActiveStalls[0];
            host.UpdateStall(stall.WithTreasury(stall.TreasuryGold - cost));
            host.EconomyLedger?.RecordSink(cost, ConstructionSinkName);
            _stations[index].Built = true;

            var station = _map.Stations[index];
            SimLog.Economy.ZLogInformation($"The {_stations[index].Kind} was built at {station.Key} for {cost}g (treasury now {stall.TreasuryGold - cost}g)");
            host.ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.StationBuilt, default, WorldRegistry.PlayerEntityId,
                host.GetSectorForPosition(station.Position), tick, ChronicleIntensity.Notable, (byte)_stations[index].Kind));
            return WorkshopRules.Check.Ok;
        }

        private static WorkshopTuning Tuning(IWorkshopHost host) => host?.Economy?.Workshops ?? WorkshopTuning.Default;

        /// <summary>The asking wage's raises, the guild's rows (Epic 11, S2.2, D8).</summary>
        private static GuildTuning Raises(IWorkshopHost host) => host?.Economy?.Guild ?? GuildTuning.Default;

        /// <summary>What <paramref name="crawler"/> asks a visit at a station now (Epic 11, S2.2, D8): its reservation wage raised for its best band.</summary>
        public static ushort AskingWage(IWorkshopHost host, AgentState crawler) => WorkshopRules.AskingWage(crawler, Tuning(host), Raises(host));

        /// <summary>The rule's verdict on hiring <paramref name="crawlerId"/> at the station at <paramref name="index"/> for <paramref name="wage"/> now, without acting.</summary>
        public WorkshopRules.Check CanHire(IWorkshopHost host, EntityId crawlerId, int index, ushort wage, uint tick, EntityId employer = default)
        {
            host.TryGetCrawler(crawlerId, out var crawler);
            var businesses = host.Businesses;
            int business = businesses != null ? businesses.IndexOfStation(index) : -1;
            return WorkshopRules.CheckHire(this, host.Guild, crawler, index, wage, tick, Tuning(host), Raises(host), employer, business >= 0 ? businesses[business].Owner : default);
        }

        /// <summary>
        /// Hires <paramref name="crawlerId"/> to work the station at <paramref name="index"/> for <paramref name="wage"/>
        /// a visit (D9, D11): it joins the station's crew, a Workshop group led by its employer and anchored at the station,
        /// made with the station's first hire; it keeps its settlement; its contract starts. No fee changes hands.
        /// Refused, it changes nothing. Its employer (Epic PLACES plan 3, S.1, D7) is the patron by default, or a business's
        /// owner: every station of the business shares one crew, the owner's, and an owner hired at its own station is that
        /// crew's leader already.
        /// </summary>
        public WorkshopRules.Check Hire(IWorkshopHost host, EntityId crawlerId, int index, ushort wage, uint tick, EntityId employer = default)
        {
            if (employer == WorldRegistry.PlayerEntityId) employer = default;
            var check = CanHire(host, crawlerId, index, wage, tick, employer);
            if (check != WorkshopRules.Check.Ok)
            {
                SimLog.Economy.ZLogWarning($"Hire refused for {SimLog.Agent(crawlerId)} at station {index}: {check}");
                return check;
            }
            host.TryGetCrawler(crawlerId, out var crawler);
            var tuning = Tuning(host);
            ref var station = ref _stations[index];
            var place = _map.Stations[index];
            var groups = host.Groups;
            var contract = new ArtisanContract(crawlerId, (byte)index, wage, tick, employer: employer);
            if (groups != null)
            {
                station.CrewGroupId = CrewFor(groups, index, contract.EmployerId);
                bool leads = station.CrewGroupId != 0 && groups.TryGetGroup(station.CrewGroupId, out var crewData) && crewData.LeaderId == crawlerId;
                if (station.CrewGroupId != 0 && !leads) groups.AddMember(station.CrewGroupId, crawlerId, RoleRank.Follower, tuning.InitialAllegiance);
                crawler.Memberships = groups.GetMemberships(crawlerId);
                if (!contract.ForPatron && host.TryGetCrawler(contract.Employer, out var owner) && owner != null) owner.Memberships = groups.GetMemberships(contract.Employer);
            }
            _artisans.Add(contract);
            _cooldowns.Remove(crawlerId);

            SimLog.Economy.ZLogInformation($"{SimLog.Agent(crawlerId)} took up work at the {station.Kind} for {wage}g a visit");
            host.ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.ArtisanHired, crawlerId, contract.EmployerId,
                host.GetSectorForPosition(place.Position), tick, ChronicleIntensity.Dramatic, wage));
            return WorkshopRules.Check.Ok;
        }

        /// <summary>
        /// The crew a hand at the station at <paramref name="index"/> joins (D7): the station's own when its leader is the employer; for a
        /// business's owner, the crew it leads at another of the business's stations; else a new one, led by the employer and anchored
        /// at the station. A crawler leads one crew at most (one group per kind), so a business has one.
        /// </summary>
        private byte CrewFor(IGroupRegistry groups, int index, EntityId employerId)
        {
            byte own = _stations[index].CrewGroupId;
            if (own != 0 && groups.TryGetGroup(own, out var ownData) && ownData.LeaderId == employerId) return own;
            if (employerId != WorldRegistry.PlayerEntityId)
            {
                for (int i = 0; i < _stations.Length; i++)
                {
                    byte crew = _stations[i].CrewGroupId;
                    if (crew != 0 && groups.TryGetGroup(crew, out var data) && data.LeaderId == employerId) return crew;
                }
            }
            return groups.CreateGroup(GroupType.Workshop, employerId, _map.Stations[index].Position, initialCohesion: 100);
        }

        /// <summary>
        /// A business's station stands from the start (Epic PLACES plan 3, B.2, D6: the tavern's bar, raised with the business's first
        /// owner): built, at no cost and with no news. Nothing if it stands.
        /// </summary>
        internal void Raise(int index)
        {
            if ((uint)index < (uint)_stations.Length) _stations[index].Built = true;
        }

        /// <summary>
        /// A business passes from <paramref name="from"/> to <paramref name="to"/> (B.2, D3): every contract <paramref name="from"/>
        /// employed now names <paramref name="to"/>, whose own becomes its own hand at no wage, and its crew's leadership passes too.
        /// With nobody to take it (<paramref name="to"/> default), its crew is disbanded and its stations have none. <paramref name="from"/>'s
        /// own contract ends with it (<see cref="Forget"/>).
        /// </summary>
        internal void HandOver(IWorkshopHost host, EntityId from, EntityId to)
        {
            var groups = host?.Groups;
            byte crew = 0;
            for (int s = 0; s < _stations.Length && crew == 0; s++)
            {
                byte id = _stations[s].CrewGroupId;
                if (id != 0 && groups != null && groups.TryGetGroup(id, out var data) && data.LeaderId == from) crew = id;
            }
            for (int i = 0; i < _artisans.Count; i++)
            {
                if (_artisans[i].ForPatron || _artisans[i].Employer != from || _artisans[i].CrawlerId == from) continue;
                _artisans[i] = _artisans[i].WithEmployer(to);
            }
            if (groups == null || crew == 0) return;
            if (to != default && groups.TransferLeadership(crew, to))
            {
                if (host.TryGetCrawler(to, out var heir) && heir != null) heir.Memberships = groups.GetMemberships(to);
                return;
            }
            groups.DisbandGroup(crew);
            for (int s = 0; s < _stations.Length; s++) if (_stations[s].CrewGroupId == crew) _stations[s].CrewGroupId = 0;
        }

        /// <summary>The player lets an artisan go: it leaves its crew only, loses trust, and can't be hired again for a while.</summary>
        public WorkshopRules.Check Dismiss(IWorkshopHost host, EntityId crawlerId, uint tick)
        {
            var check = WorkshopRules.CheckDismiss(this, crawlerId);
            if (check != WorkshopRules.Check.Ok) return check;
            var tuning = Tuning(host);
            TryGetContract(crawlerId, out var contract);
            Leave(host, crawlerId, tick, tuning);
            if (host.TryGetCrawler(crawlerId, out var crawler))
            {
                crawler.Memory?.RecordInteraction(contract.EmployerId, 0, tuning.DismissTrust, 0, 0, tick);
            }
            SimLog.Economy.ZLogInformation($"{SimLog.Agent(crawlerId)} was let go from the {_stations[contract.StationIndex].Kind}");
            host.ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.ArtisanDismissed, crawlerId, contract.EmployerId,
                host.GetSectorForPosition(_map.Stations[contract.StationIndex].Position), tick, ChronicleIntensity.Notable, (byte)_stations[contract.StationIndex].Kind));
            return WorkshopRules.Check.Ok;
        }

        /// <summary>The player sets an artisan's wage per caravan visit.</summary>
        public WorkshopRules.Check SetWage(IWorkshopHost host, EntityId crawlerId, ushort wage, uint tick)
        {
            var check = WorkshopRules.CheckSetWage(this, crawlerId, wage, Tuning(host));
            if (check != WorkshopRules.Check.Ok) return check;
            int i = IndexOfArtisan(crawlerId);
            _artisans[i] = _artisans[i].WithWage(wage);
            SimLog.Economy.ZLogInformation($"{SimLog.Agent(crawlerId)}'s wage at the {_stations[_artisans[i].StationIndex].Kind} is now {wage}g a visit");
            return WorkshopRules.Check.Ok;
        }

        /// <summary>
        /// The caravan's visit pays every artisan's wage from <paramref name="stall"/>, after the guild's members, in hire
        /// order, each in full or not at all (D9), as a member's is: a paid artisan's trust, warmth and allegiance rise (paid below
        /// its asking wage, an unpaid wage's trust and warmth instead, Epic 11, D8); an unpaid one's fall, and its unpaid visits count up. Then an artisan quits below the trust floor or after too
        /// many unpaid visits in a row, leaving its crew only. Wages are conserved transfers. Returns the stall as it is after.
        /// The patron's artisans only: a business's staff are paid at its closing (<see cref="PayStaff"/>; Epic PLACES plan 3, S.3, D7).
        /// </summary>
        public TradeStallData PayWages(IWorkshopHost host, TradeStallData stall, uint tick)
        {
            if (_artisans.Count == 0 || host.ActiveStalls.Count == 0 || stall.StallEntityId != host.ActiveStalls[0].StallEntityId) return stall;
            if (Pay(host, default, ref stall, tick)) host.UpdateStall(stall);
            Quit(host, default, tick);
            return stall;
        }

        /// <summary>
        /// A business's staff are paid at its closing, once a day (Epic PLACES plan 3, S.3, D7), from its till: every hand
        /// <paramref name="employer"/> employs but itself, as the patron's artisans are at the caravan's visit; then the unpaid and
        /// the distrustful quit. Returns the till as it is after.
        /// </summary>
        public TradeStallData PayStaff(IWorkshopHost host, EntityId employer, TradeStallData till, uint tick)
        {
            if (employer == default || _artisans.Count == 0) return till;
            Pay(host, employer, ref till, tick);
            Quit(host, employer, tick);
            return till;
        }

        // Pays from account every contract employer employs (default: the patron's), in hire order, each in full or not at all; whether any was paid
        private bool Pay(IWorkshopHost host, EntityId employerOf, ref TradeStallData account, uint tick)
        {
            var tuning = Tuning(host);
            var groups = host.Groups;
            bool changed = false;
            for (int i = 0; i < _artisans.Count; i++)
            {
                var contract = _artisans[i];
                if (contract.Employer != employerOf || contract.OwnHand) continue; // an owner at its own station draws no wage (D7)
                if (!host.TryGetCrawler(contract.CrawlerId, out var artisan)) continue;
                byte crew = _stations[contract.StationIndex].CrewGroupId;
                EntityId employer = contract.EmployerId;
                bool paid = account.TreasuryGold >= contract.Wage && artisan.Inventory != null;
                if (paid)
                {
                    if (host.EconomyLedger != null) host.EconomyLedger.TryPayFromStall(account.StallEntityId, ref account, artisan.Inventory, contract.Wage, StallPayment.ArtisanWage);
                    else
                    {
                        account = account.WithTreasury(account.TreasuryGold - contract.Wage);
                        artisan.Inventory.AddGold(contract.Wage);
                    }
                    changed = true;
                    // Paid below what it asks (Epic 11, S2.2, Q9, D8): taken as an unpaid wage's trust and warmth, no unpaid visit counted
                    ushort asking = WorkshopRules.AskingWage(artisan, tuning, Raises(host));
                    if (contract.Wage < asking)
                    {
                        artisan.Memory?.RecordInteraction(employer, tuning.Unpaid.Warmth, tuning.Unpaid.Trust, 0, tuning.Unpaid.Respect, tick);
                        artisan.Think(Simpiens.Simulation.Life.Thought.RaiseUnpaid, tick); // Epic LIFE-1, L1.2
                        SimLog.Economy.ZLogWarning($"{SimLog.Agent(contract.CrawlerId)} was paid {contract.Wage}g at the {_stations[contract.StationIndex].Kind}, below the {asking}g it asks");
                    }
                    else
                    {
                        artisan.Memory?.RecordInteraction(employer, tuning.Paid.Warmth, tuning.Paid.Trust, 0, tuning.Paid.Respect, tick);
                        artisan.Think(Simpiens.Simulation.Life.Thought.PaidInFull, tick); // Epic LIFE-1, L1.2
                        if (crew != 0) groups?.UpdateAllegiance(contract.CrawlerId, crew, tuning.PaidAllegiance);
                    }
                    _artisans[i] = contract.WithUnpaidVisits(0);
                }
                else
                {
                    artisan.Memory?.RecordInteraction(employer, tuning.Unpaid.Warmth, tuning.Unpaid.Trust, 0, tuning.Unpaid.Respect, tick);
                    artisan.Think(Simpiens.Simulation.Life.Thought.WageUnpaid, tick); // Epic LIFE-1, L1.2
                    if (crew != 0) groups?.UpdateAllegiance(contract.CrawlerId, crew, tuning.UnpaidAllegiance);
                    _artisans[i] = contract.WithUnpaidVisits((byte)Math.Min(byte.MaxValue, contract.UnpaidVisits + 1));
                    SimLog.Economy.ZLogWarning($"{SimLog.Agent(contract.CrawlerId)} went unpaid at the {_stations[contract.StationIndex].Kind} ({contract.Wage}g; its employer's account holds {account.TreasuryGold}g), {_artisans[i].UnpaidVisits} visit(s) in a row");
                    host.ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.ArtisanUnpaid, contract.CrawlerId, employer,
                        host.GetSectorForPosition(_map.Stations[contract.StationIndex].Position), tick, ChronicleIntensity.Notable, (byte)_stations[contract.StationIndex].Kind));
                }
                if (groups != null) artisan.Memberships = groups.GetMemberships(contract.CrawlerId);
            }
            return changed;
        }

        // Quitting, in hire order, of employer's hands: below the trust floor, or after too many unpaid visits (or closings) in a row
        private void Quit(IWorkshopHost host, EntityId employerOf, uint tick)
        {
            var tuning = Tuning(host);
            _quitting.Clear();
            for (int i = 0; i < _artisans.Count; i++)
            {
                var contract = _artisans[i];
                if (contract.Employer != employerOf || contract.OwnHand || !host.TryGetCrawler(contract.CrawlerId, out var artisan)) continue;
                var (trust, _) = Simpiens.Simulation.Guild.GuildRules.Standing(artisan, contract.EmployerId, tick);
                if (trust < tuning.QuitTrust || contract.UnpaidVisits >= tuning.MaxUnpaidVisits) _quitting.Add(contract);
            }
            for (int i = 0; i < _quitting.Count; i++)
            {
                var contract = _quitting[i];
                var kind = _stations[contract.StationIndex].Kind;
                Leave(host, contract.CrawlerId, tick, tuning);
                SimLog.Economy.ZLogInformation($"{SimLog.Agent(contract.CrawlerId)} quit the {kind} ({contract.UnpaidVisits} unpaid visit(s) in a row)");
                host.ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.ArtisanQuit, contract.CrawlerId, contract.EmployerId,
                    host.GetSectorForPosition(_map.Stations[contract.StationIndex].Position), tick, ChronicleIntensity.Dramatic, (byte)kind));
            }
        }

        /// <summary>
        /// An artisan walks out on its shift's order (D13: it deserted the crew's directive, Epic 8): it quits the station
        /// as an unpaid one does, keeping its settlement, and the chronicle tells of it.
        /// </summary>
        public void Desert(IWorkshopHost host, EntityId crawlerId, uint tick)
        {
            if (!TryGetContract(crawlerId, out var contract)) return;
            var kind = _stations[contract.StationIndex].Kind;
            Leave(host, crawlerId, tick, Tuning(host));
            SimLog.Economy.ZLogInformation($"{SimLog.Agent(crawlerId)} walked out of the {kind}: it wouldn't work its shift");
            host.ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.ArtisanQuit, crawlerId, contract.EmployerId,
                host.GetSectorForPosition(_map.Stations[contract.StationIndex].Position), tick, ChronicleIntensity.Dramatic, (byte)kind));
        }

        /// <summary>Ends an artisan's contract (quitting or dismissal): it leaves its crew only, and can't be hired again for a while.</summary>
        internal void Leave(IWorkshopHost host, EntityId crawlerId, uint tick, in WorkshopTuning tuning)
        {
            int i = IndexOfArtisan(crawlerId);
            if (i < 0) return;
            byte crew = _stations[_artisans[i].StationIndex].CrewGroupId;
            _artisans.RemoveAt(i);
            _cooldowns[crawlerId] = tick + tuning.RehireCooldownTicks;
            var groups = host.Groups;
            // An owner leaving its own station keeps leading its crew (D7); its business's hand-over is B.2's
            if (groups != null && crew != 0 && !(groups.TryGetGroup(crew, out var crewData) && crewData.LeaderId == crawlerId))
            {
                groups.RemoveMember(crew, crawlerId);
                if (host.TryGetCrawler(crawlerId, out var crawler)) crawler.Memberships = groups.GetMemberships(crawlerId);
            }
        }

        /// <summary>A crawler who left the outpost works no station; its contract ends with it (the groups already let it go).</summary>
        public void Forget(EntityId crawlerId)
        {
            int i = IndexOfArtisan(crawlerId);
            if (i >= 0) _artisans.RemoveAt(i);
            _cooldowns.Remove(crawlerId);
        }

        private int IndexOfArtisan(EntityId crawlerId)
        {
            for (int i = 0; i < _artisans.Count; i++)
            {
                if (_artisans[i].CrawlerId == crawlerId) return i;
            }
            return -1;
        }

        /// <summary>
        /// <paramref name="crawlerId"/>'s part in its station's work at <paramref name="tick"/> (D13): on shift when it is an
        /// artisan, not on a break, its station stands with an order, and the tick falls in one of its blocks. An artisan off
        /// shift gets its shifts alone (Epic LIFE-1 plan 3, R.1: its routine's working block); default for anyone else.
        /// </summary>
        public Simpiens.Cognition.Contracts.StationOrder OrderFor(EntityId crawlerId, uint tick)
        {
            int i = IndexOfArtisan(crawlerId);
            if (i < 0) return default;
            if (!IsOnShift(_artisans[i], tick)) return Simpiens.Cognition.Contracts.StationOrder.OffShift(_artisans[i].Shifts);
            var place = _map.Stations[_artisans[i].StationIndex];
            return new Simpiens.Cognition.Contracts.StationOrder(_artisans[i].StationIndex, place.Position, place.Radius, _artisans[i].Shifts);
        }

        private bool IsOnShift(in ArtisanContract contract, uint tick)
        {
            if (contract.OnBreak || contract.StationIndex >= _stations.Length) return false;
            var station = _stations[contract.StationIndex];
            // A station that doesn't craft (the bar, Epic LIFE-1 plan 2, T.4) is kept on shift without an order: its keeper keeps the counter
            bool work = station.HasOrder || Simpiens.Simulation.Items.StationTable.Get(station.Kind).Work != Simpiens.Simulation.Items.StationWork.Craft;
            return station.Built && work && ShiftBlocks.Covers(contract.Shifts, tick);
        }

        /// <summary>
        /// Which stations are kept now (bit i = station i, Epic LIFE-1 plan 2, T.4): an artisan on shift standing within its
        /// station's reach. A venue at a station that takes an artisan (the tavern) is open only while it is kept.
        /// </summary>
        public ulong KeptMask(IWorkshopHost host, uint tick)
        {
            ulong mask = 0;
            for (int i = 0; i < _artisans.Count; i++)
            {
                var contract = _artisans[i];
                if (contract.StationIndex >= 64 || !IsOnShift(contract, tick) || host == null || !host.TryGetCrawler(contract.CrawlerId, out var crawler)) continue;
                var place = _map.Stations[contract.StationIndex];
                if ((crawler.Position - place.Position).SqrMagnitude <= place.Radius * place.Radius) mask |= 1UL << contract.StationIndex;
            }
            return mask;
        }

        /// <summary>
        /// Keeps each crew's standing order with its artisan's shift (D13), once a tick on the main thread, as the guild
        /// keeps its expedition's: on shift, the crew's directive is to work the station, issued at the start of each block
        /// and expiring at its end, so each block's order is judged anew (Epic 8); off shift, or on a break, there is none.
        /// First, overwork (D15, D16): an artisan on shift at the break line breaks down, and one on a break is back once
        /// rested.
        /// </summary>
        public void TickShifts(IWorkshopHost host, uint tick)
        {
            var groups = host?.Groups;
            if (groups == null) return;
            var tuning = Tuning(host);
            for (int i = 0; i < _artisans.Count; i++)
            {
                if (host.TryGetCrawler(_artisans[i].CrawlerId, out var crawler) && crawler != null)
                {
                    if (_artisans[i].OnBreak)
                    {
                        if (crawler.Energy >= tuning.RestedEnergy) _artisans[i] = _artisans[i].WithOnBreak(false);
                    }
                    else if (IsOnShift(_artisans[i], tick))
                    {
                        // On shift without a gap: three blocks in a row break it whatever its energy, the break line sooner (D35)
                        ushort run = (ushort)Math.Min(ushort.MaxValue, _artisans[i].ShiftRunTicks + 1);
                        _artisans[i] = _artisans[i].WithShiftRun(run);
                        if (run >= tuning.BreakAfterTicks || crawler.Energy <= tuning.BreakEnergy) BreakDown(host, i, crawler, tick, tuning);
                    }
                    else if (_artisans[i].ShiftRunTicks != 0)
                    {
                        _artisans[i] = _artisans[i].WithShiftRun(0);
                    }
                }
            }

            // Each crew's order (Epic PLACES plan 3, S.1): it stands while any of its hands is on shift, issued by its leader at the
            // first such hand's station, and binds only the hands on shift (GroupData.DirectiveBinds); with none on shift there is none
            for (int i = 0; i < _artisans.Count; i++)
            {
                var contract = _artisans[i];
                byte crew = contract.StationIndex < _stations.Length ? _stations[contract.StationIndex].CrewGroupId : (byte)0;
                if (crew == 0 || FirstOfCrew(crew) != i || !groups.TryGetGroup(crew, out var group)) continue;
                int working = OnShiftInCrew(crew, tick);
                bool ordered = group.ActiveDirective.Type == DirectiveType.WorkStation;
                if (working >= 0)
                {
                    if (ordered && group.ActiveDirective.IsActive(tick)) continue;
                    var place = _map.Stations[_artisans[working].StationIndex];
                    uint blockEnd = tick - tick % ShiftBlocks.TicksEach + ShiftBlocks.TicksEach - 1;
                    groups.SetDirective(crew, new GroupDirective(DirectiveType.WorkStation, crew, group.LeaderId,
                        place.Position, default, tick, blockEnd, place.Radius));
                }
                else if (ordered)
                {
                    groups.ClearDirective(crew);
                }
            }
        }

        /// <summary>The first contract (in hire order) whose station's crew is <paramref name="crew"/>.</summary>
        private int FirstOfCrew(byte crew)
        {
            for (int i = 0; i < _artisans.Count; i++)
                if (_artisans[i].StationIndex < _stations.Length && _stations[_artisans[i].StationIndex].CrewGroupId == crew) return i;
            return -1;
        }

        /// <summary>The first of <paramref name="crew"/>'s hands on shift now, or -1.</summary>
        private int OnShiftInCrew(byte crew, uint tick)
        {
            for (int i = 0; i < _artisans.Count; i++)
                if (_artisans[i].StationIndex < _stations.Length && _stations[_artisans[i].StationIndex].CrewGroupId == crew && IsOnShift(_artisans[i], tick)) return i;
            return -1;
        }

        /// <summary>
        /// An artisan worked past the end of its strength (D16): it breaks down, panicking as a tantrum does, loses trust and
        /// warmth toward the player, and works no shift until rested. Repeated breaks bring it under the quit line, and it
        /// quits at a caravan visit (W1.2's rule).
        /// </summary>
        private void BreakDown(IWorkshopHost host, int index, AgentState crawler, uint tick, in WorkshopTuning tuning)
        {
            var contract = _artisans[index];
            _artisans[index] = contract.WithOnBreak(true);
            if (!contract.OwnHand) crawler.Memory?.RecordInteraction(contract.EmployerId, tuning.Break.Warmth, tuning.Break.Trust, 0, tuning.Break.Respect, tick);
            crawler.TriggerTantrumVisual();
            var kind = _stations[contract.StationIndex].Kind;
            SimLog.Economy.ZLogInformation($"{SimLog.Agent(contract.CrawlerId)} broke down at the {kind}: overworked, {contract.ShiftRunTicks / DayClock.TicksPerHour} h on shift at energy {crawler.Energy:F0}");
            host.ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.ArtisanBrokeDown, contract.CrawlerId, contract.EmployerId,
                host.GetSectorForPosition(_map.Stations[contract.StationIndex].Position), tick, ChronicleIntensity.Dramatic, (byte)kind));
        }

        /// <summary>
        /// The player's order (D32): <paramref name="count"/> makes of <paramref name="item"/> at the station at
        /// <paramref name="index"/>, through <see cref="WorkshopRules.CheckOrder"/>; none, or a count of 0, cancels.
        /// </summary>
        public WorkshopRules.Check Order(IWorkshopHost host, int index, ItemType item, ushort count, bool repair = false)
        {
            var check = WorkshopRules.CheckOrder(this, index, item, count, repair);
            if (check != WorkshopRules.Check.Ok)
            {
                SimLog.Economy.ZLogWarning($"Order refused at station {index}: {count} {ItemCatalog.NameOf(item)}{(repair ? " to mend" : string.Empty)} ({check})");
                return check;
            }
            SetOrder(host, index, item, count, repair);
            SimLog.Economy.ZLogInformation($"The {_stations[index].Kind} is ordered to {(repair ? "mend" : "make")} {count} {ItemCatalog.NameOf(item)}");
            return WorkshopRules.Check.Ok;
        }

        /// <summary>The player sets which blocks of the day an artisan works (D12), through <see cref="WorkshopRules.CheckSetShifts"/>.</summary>
        public WorkshopRules.Check SetShifts(IWorkshopHost host, EntityId crawlerId, byte shifts)
        {
            var check = WorkshopRules.CheckSetShifts(this, crawlerId, shifts);
            if (check != WorkshopRules.Check.Ok) return check;
            int i = IndexOfArtisan(crawlerId);
            _artisans[i] = _artisans[i].WithShifts(shifts);
            SimLog.Economy.ZLogInformation($"{SimLog.Agent(crawlerId)} works {ShiftBlocks.CountOf(shifts)} blocks a day at the {_stations[_artisans[i].StationIndex].Kind}");
            return WorkshopRules.Check.Ok;
        }

        /// <summary>
        /// A business's hand keeps its hours (Epic PLACES plan 3, S.2, S.3): set by its owner when it opens or hires, past the player's
        /// rule, which refuses a business's staff. False for one who works no station, or a mask past the day's blocks.
        /// </summary>
        internal bool KeepHours(EntityId crawlerId, byte shifts)
        {
            int i = IndexOfArtisan(crawlerId);
            if (i < 0 || (shifts & ~ShiftBlocks.All) != 0) return false;
            _artisans[i] = _artisans[i].WithShifts(shifts);
            return true;
        }

        /// <summary>
        /// Orders <paramref name="count"/> makes of <paramref name="item"/> at a built station whose recipe it is; the
        /// same item again changes how many are left, the current make included. Another item, or none (a cancel), gives
        /// a started make's inputs back to the stall. Refused while a finished make waits for room.
        /// </summary>
        public bool SetOrder(IWorkshopHost host, int index, ItemType item, ushort count, bool repair = false)
        {
            if ((uint)index >= (uint)_stations.Length) return false;
            ref var station = ref _stations[index];
            if (!station.Built || station.HeldOutput > 0) return false;
            bool cancel = item == ItemType.None || count == 0;
            if (!cancel)
            {
                var recipe = RecipeBook.For(item);
                if (recipe == null || recipe.Station != station.Kind) return false;
            }
            if (!cancel && item == station.Order && repair == station.Repair)
            {
                station.Remaining = count;
                return true;
            }
            if (station.InputsTaken) GiveBackInputs(host, index, station.Order, station.Repair);
            station.Order = cancel ? ItemType.None : item;
            station.Repair = !cancel && repair;
            station.Remaining = cancel ? (ushort)0 : count;
            station.Progress = 0;
            station.InputsTaken = false;
            return true;
        }

        /// <summary>
        /// The grade of what <paramref name="artisan"/> makes at a station of <paramref name="kind"/> (W4's practice, now its
        /// skill: Epic 10 Part 3, K9.3c, Q20): its band in the station's skill. Standard for a Novice, Fine for an
        /// Apprentice, Masterwork from Journeyman; Standard with no artisan. Its techniques' grade counts levels toward it,
        /// within 0 and 10 (Epic 11, S4.4, D14: Fine Temper, Fast Forge).
        /// </summary>
        public static byte GradeOf(AgentState artisan, StationKind kind)
        {
            if (artisan == null) return Grades.Standard;
            int level = LevelOf(artisan, kind) + Simpiens.Simulation.Skills.CrawlerTechniques.Get(artisan, Simpiens.Simulation.Skills.SkillWork.Make(kind), Simpiens.Simulation.Skills.TechniqueStat.Grade);
            return Simpiens.Simulation.Skills.SkillRules.GradeOf(level < 0 ? 0 : level > Simpiens.Simulation.Skills.SkillRules.MaxLevel ? Simpiens.Simulation.Skills.SkillRules.MaxLevel : level);
        }

        /// <summary>
        /// How fast <paramref name="artisan"/> works a station of <paramref name="kind"/>'s makes: its level's pace (K9.3c), times
        /// its techniques' pace at the station (Epic 11, S4.4, D14); the pace before skills with no artisan.
        /// </summary>
        public static float PaceOf(AgentState artisan, StationKind kind)
        {
            float factor = Simpiens.Simulation.Skills.SkillRules.MakeFactor(LevelOf(artisan, kind));
            int pace = Simpiens.Simulation.Skills.CrawlerTechniques.Get(artisan, Simpiens.Simulation.Skills.SkillWork.Make(kind), Simpiens.Simulation.Skills.TechniqueStat.Pace);
            return pace == 0 ? factor : (float)(factor * Simpiens.Simulation.Skills.CrawlerTechniques.Factor(pace));
        }

        /// <summary>An artisan's effective level at a station of <paramref name="kind"/>'s makes (Epic 10 Part 3, K9.8a); 0 with no artisan or no such skill.</summary>
        public static int LevelOf(AgentState artisan, StationKind kind) =>
            Simpiens.Simulation.Skills.CrawlerSkills.Level(artisan, Simpiens.Simulation.Skills.SkillWork.Make(kind));

        /// <summary>
        /// A keep-stocked order between makes, with the stall holding its keep level already (Epic PLACES plan 2, D6): no make starts.
        /// A make under way finishes, and a held one is stocked when there is room.
        /// </summary>
        private static bool ShelfFull(IWorkshopHost host, in StationState station, in TradeStallData stall) =>
            station.Remaining == WorkshopRules.KeepStocked && !station.InputsTaken && station.HeldOutput == 0
            && stall.StockOf(station.Order) >= WorkshopRules.KeepLevel(host?.Economy, station.Order);

        /// <summary>
        /// One tick of work at every built station that crafts with no worker (Epic PLACES plan 2, T.4, D5: the brew barrel, whose
        /// batch ferments by itself), on the main thread, in map order, once a tick: <see cref="Crafting.Work"/> at Standard grade
        /// and the pace before skills, on the session's stall. Nothing is practised: nobody works it.
        /// </summary>
        public void TickUnworked(IWorkshopHost host, uint tick)
        {
            if (host == null) return;
            for (int i = 0; i < _stations.Length; i++)
            {
                ref var station = ref _stations[i];
                if (!station.Built || !station.HasOrder) continue;
                var row = StationTable.Get(station.Kind);
                if (row.Work != StationWork.Craft || row.Worker != StationWorker.None) continue;
                // Its account, read afresh: an earlier station may have moved it (a business's shelf, or the session's stall: B.4)
                if (!TryGetAccount(host, i, out var stall, out int business) || ShelfFull(host, station, stall)) continue;
                var item = station.Order;
                var step = Crafting.Work(ref station, ref stall, out bool stallChanged);
                if (stallChanged) SetAccount(host, business, stall);
                if (step == CraftStep.Made) SimLog.Economy.ZLogInformation($"The {station.Kind} made {ItemCatalog.NameOf(item)} by itself at t{tick}");
            }
        }

        /// <summary>
        /// One tick of an artisan's work at the station, on the session's stall (<see cref="Crafting.Work"/>). At
        /// <paramref name="tick"/>, on the session's <paramref name="seed"/>, a finished make at Masterwork may be inspired
        /// (Epic 11, S8.2).
        /// </summary>
        public CraftStep Work(IWorkshopHost host, int index, uint tick = 0, ulong seed = 0)
        {
            // What the station draws on and stocks: the session's one stall (Q7), or its business's shelf (Epic PLACES plan 3, B.4)
            if ((uint)index >= (uint)_stations.Length || !TryGetAccount(host, index, out var stall, out int business)) return CraftStep.Idle;
            ref var station = ref _stations[index];
            var item = station.Order;
            // The make is at its artisan's grade and pace, by its skill at the station, and a finished one is practice
            // (W4, D55; Epic 10 Part 3, K9.2, K9.3c)
            AgentState hand = null;
            for (int i = 0; i < _artisans.Count && hand == null; i++)
            {
                if (_artisans[i].StationIndex == index) host.TryGetCrawler(_artisans[i].CrawlerId, out hand);
            }
            if (ShelfFull(host, station, stall)) return CraftStep.Idle; // a keep-stocked order with the shelf full (D6)
            uint made = station.Made;
            bool holding = station.HeldOutput > 0;
            byte grade = GradeOf(hand, station.Kind);
            var step = Crafting.Work(ref station, ref stall, out bool stallChanged, grade, PaceOf(hand, station.Kind));
            if (station.Made > made && hand != null)
            {
                host.Practise(hand, Simpiens.Simulation.Skills.SkillWork.Make(station.Kind), Simpiens.Simulation.Skills.SkillRules.MakeExperience,
                    Simpiens.Simulation.Skills.PracticeSource.WorkAt(RecipeBook.For(item)?.Challenge ?? Simpiens.Simulation.Skills.SkillRules.MaxLevel)); // by the recipe's challenge (Epic 11, S1.3)
                hand.AddDeed(Simpiens.Simulation.Skills.Deed.Make); // a make is a deed (Epic 11, S0.5)
                Inspire(host, hand, index, item, grade, held: step == CraftStep.Holding, tick, seed);
            }
            else if (holding && step == CraftStep.Made) Masterpieces.Shelve(index); // a held make stocked: its masterpiece on the shelf
            if (stallChanged) SetAccount(host, business, stall);
            if (step == CraftStep.Made) SimLog.Economy.ZLogInformation($"The {station.Kind} made {ItemCatalog.NameOf(item)} ({station.Remaining} left in the order)");
            return step;
        }

        /// <summary>
        /// Inspiration (Epic 11, S8.2, D41): a finished make of a worn piece at Masterwork may come out a masterpiece, by
        /// <see cref="InspirationRules"/>: its record (on the shelf, or held here while the stall has no room), its maker's
        /// deed and the chronicle's line. The piece itself is stocked among its good's Masterwork pieces; a sale or a gift
        /// hands it out first.
        /// </summary>
        private void Inspire(IWorkshopHost host, AgentState maker, int index, ItemType item, byte grade, bool held, uint tick, ulong seed)
        {
            if (grade < Grades.Masterwork || !Grades.Graded(item) || InspirationRules.InspiredLately(Masterpieces, maker.AgentId, tick)) return;
            var kind = _stations[index].Kind;
            var skill = Simpiens.Simulation.Skills.SkillTable.SkillFor(Simpiens.Simulation.Skills.SkillWork.Make(kind));
            bool grieving = InspirationRules.TryGrief(maker, tick, out var fallen);
            float chance = InspirationRules.ChanceFor(grade, maker.Traits.PassionFor(skill), grieving);
            if (!InspirationRules.Roll(seed, maker.AgentId, tick, chance, item, out byte adjective, out byte noun)) return;
            var record = new MasterpieceRecord
            {
                Item = item, Station = kind, StationIndex = (byte)index, Place = held ? MasterpiecePlace.Held : MasterpiecePlace.Shelf,
                Form = grieving ? MasterpieceForm.Grief : MasterpieceForm.Plain, Adjective = adjective, Noun = noun, MadeAt = tick,
                Maker = maker.AgentId, NamedFor = grieving ? fallen : default
            };
            ushort id = Masterpieces.Add(record);
            if (id == 0) return;
            maker.AddDeed(Simpiens.Simulation.Skills.Deed.MasterpieceMade);
            if (host is SimulationManager mgr) mgr.RunStats.RecordMasterpieceCrafted();
            maker.Think(Simpiens.Simulation.Life.Thought.MadeAMasterpiece, tick); // Epic LIFE-1, L1.2
            SimLog.Economy.ZLogInformation($"{SimLog.Agent(maker.AgentId)}, inspired{(grieving ? " in grief" : "")}, made masterpiece {id} at the {kind}: {ItemCatalog.NameOf(item)}");
            host.ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.MasterpieceMade, maker.AgentId, record.NamedFor,
                host.GetSectorForPosition(_map.Stations[index].Position), tick, ChronicleIntensity.Dramatic, MasterpieceNames.Pack(record)));
        }

        public void CaptureTo(WorkshopSave save)
        {
            if (save == null) throw new ArgumentNullException(nameof(save));
            save.Stations = (StationState[])_stations.Clone();
            save.Artisans = _artisans.ToArray();
            var cooldowns = new IdTickRecord[_cooldowns.Count];
            int n = 0;
            foreach (var kvp in _cooldowns) cooldowns[n++] = new IdTickRecord { Id = kvp.Key, Tick = kvp.Value };
            Array.Sort(cooldowns, (a, b) => a.Id.CompareTo(b.Id));
            save.Cooldowns = cooldowns;
            save.Masterpieces = Masterpieces.Capture();
        }

        /// <summary>
        /// Puts a save's stations back, after the map is followed: each station whose kind matches the map's, in the
        /// map's order; then the artisans' contracts, in hire order, and the cooldowns. A save without the block leaves
        /// every station unbuilt and nobody hired.
        /// </summary>
        public void RestoreFrom(WorkshopSave save)
        {
            for (int i = 0; i < _stations.Length; i++) _stations[i] = StationState.Unbuilt(_stations[i].Kind);
            _artisans.Clear();
            _cooldowns.Clear();
            Masterpieces.Restore(save?.Masterpieces);
            var saved = save?.Stations;
            if (saved == null) return;
            for (int i = 0; i < _stations.Length && i < saved.Length; i++)
            {
                if (saved[i].Kind == _stations[i].Kind) _stations[i] = saved[i];
            }
            if (save.Artisans != null)
            {
                for (int i = 0; i < save.Artisans.Length; i++)
                {
                    if (save.Artisans[i].StationIndex < _stations.Length) _artisans.Add(save.Artisans[i]);
                }
            }
            if (save.Cooldowns != null)
            {
                for (int i = 0; i < save.Cooldowns.Length; i++) _cooldowns[save.Cooldowns[i].Id] = save.Cooldowns[i].Tick;
            }
        }

        private static void GiveBackInputs(IWorkshopHost host, int index, ItemType order, bool repair)
        {
            var recipe = RecipeBook.For(order);
            if (recipe == null || !TryGetAccount(host, index, out var stall, out int business)) return;
            if (repair && stall.Trades(order)) stall = stall.WithWorn(order, (byte)Math.Min(byte.MaxValue, stall.WornOf(order) + 1)); // the worn piece back on the shelf
            for (int i = 0; i < recipe.InputCount; i++)
            {
                var input = recipe.GetInput(i);
                if (stall.Trades(input.Item)) stall = stall.WithStock(input.Item, (ushort)Math.Min(ushort.MaxValue, stall.StockOf(input.Item) + Crafting.InputCount(input, repair)));
            }
            SetAccount(host, business, stall);
        }

        /// <summary>
        /// The account the station at <paramref name="index"/> draws its inputs from and stocks its makes into (Epic PLACES plan 3, B.4, D5):
        /// its business's shelf for a business's station (<paramref name="business"/> its index), else the session's one stall (Q7; -1).
        /// False with neither.
        /// </summary>
        private static bool TryGetAccount(IWorkshopHost host, int index, out TradeStallData account, out int business)
        {
            business = host?.Businesses?.IndexOfStation(index) ?? -1;
            if (business >= 0)
            {
                account = host.Businesses[business].Account;
                return true;
            }
            account = default;
            if (host?.ActiveStalls == null || host.ActiveStalls.Count == 0) return false;
            account = host.ActiveStalls[0];
            return true;
        }

        /// <summary>Writes an account back where <see cref="TryGetAccount"/> found it.</summary>
        private static void SetAccount(IWorkshopHost host, int business, in TradeStallData account)
        {
            if (business >= 0) host.Businesses.At(business).Account = account;
            else host.UpdateStall(account);
        }
    }
}
