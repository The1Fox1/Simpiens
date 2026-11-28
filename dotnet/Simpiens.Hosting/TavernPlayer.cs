using Simpiens.Intervention;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Workshops;

namespace Simpiens.Hosting
{
    /// <summary>
    /// A scripted player for the tavern (Epic LIFE-1 plan 2, T.6, D18): it acts only through the typed commands a real player
    /// sends, as <see cref="WorkshopPlayer"/> does. After every tick it builds the bar once the stall holds its price and the
    /// reserve besides; hires as its keeper the resident who likes the patron best among those who would take the work at its
    /// wage (the bar has no skill to hire for); and gives the keeper its shifts. Then, where the map's tavern hall has them and
    /// <c>ownKitchen</c> is on (Epic PLACES plan 2, D.1, D13), it builds the kitchen and the brew barrel, each when the stall
    /// holds its price and the reserve, hires a cook the same way and gives it the hours before and into the evening, and orders
    /// both to keep stocked: stew and ale made in the hall, the caravan's the fallback. The menu keeps the session's prices.
    /// It counts what the tavern serves (<c>SimulationManager.Served</c>). Shared by the Definition-of-Done scenarios, the
    /// soak and the console.
    /// </summary>
    public sealed class TavernPlayer
    {
        public const string SourceId = "TavernPlayer";

        private readonly LocalSimulation _sim;
        private readonly IPlayerInterventionService _commands;
        private readonly byte _shifts;
        private readonly ushort _wage;
        private readonly uint _reserve;
        private readonly bool _ownKitchen;

        /// <summary>The cook's hours (Epic PLACES plan 2, D.1): the afternoon and the evening's first block, 14:00 to 22:00, so stew is on the shelf when the bar opens.</summary>
        public const byte CookShifts = 0b001100;

        /// <param name="shifts">The blocks the keeper keeps the counter (<see cref="ShiftBlocks"/>): its opening hours, the evening's by
        /// default since the outpost sleeps at night (Epic LIFE-1 plan 3, D.2; the day shift before).</param>
        /// <param name="wage">The keeper's wage; the session's default wage when 0.</param>
        /// <param name="reserve">Gold it keeps in the treasury: it builds only when the stall holds the price and this besides.</param>
        /// <param name="ownKitchen">Whether it builds the hall's kitchen and barrel and hires a cook (Epic PLACES plan 2, D.1); off, it keeps
        /// a bar alone on the caravan's ale and stew, as the tavern did before.</param>
        public TavernPlayer(LocalSimulation sim, byte shifts = ShiftBlocks.EveningShift, ushort wage = 0, uint reserve = 0, bool ownKitchen = true)
        {
            _ownKitchen = ownKitchen;
            _sim = sim;
            _commands = (IPlayerInterventionService)sim.Services.GetService(typeof(IPlayerInterventionService));
            _shifts = shifts;
            _wage = wage != 0 ? wage : sim.Simulation.Economy.Workshops.DefaultWage;
            _reserve = reserve;
            sim.Host.TickCompleted += Act;
            sim.Simulation.Served += (crawler, item, price) =>
            {
                Served++;
                Takings += price;
                if (item == Simpiens.Simulation.Economy.ItemType.Ale) Ales++;
                else if (item == Simpiens.Simulation.Economy.ItemType.Stew) Suppers++;
            };
        }

        /// <summary>When it first saw the bar standing, and first hired its keeper; -1 until it has.</summary>
        public long BuiltTick { get; private set; } = -1;
        public long HireTick { get; private set; } = -1;

        /// <summary>When it first saw the kitchen and the barrel standing, and first hired its cook; -1 until it has (Epic PLACES plan 2, D.1).</summary>
        public long KitchenBuiltTick { get; private set; } = -1;
        public long BarrelBuiltTick { get; private set; } = -1;
        public long CookHireTick { get; private set; } = -1;

        /// <summary>What the tavern served, and its takings: every sale's price, to the treasury.</summary>
        public int Served { get; private set; }
        public int Ales { get; private set; }
        public int Suppers { get; private set; }
        public uint Takings { get; private set; }

        /// <summary>Stops acting (a scenario that takes over).</summary>
        public void Stop() => _sim.Host.TickCompleted -= Act;

        // One command a tick at most: each applies at the start of the next
        private void Act(long tick)
        {
            if (_commands == null) return;
            var workshops = _sim.Simulation.Workshops;
            var host = (IWorkshopHost)_sim.Simulation;
            int index = workshops.IndexOf(StationKind.Bar);
            if (index < 0) return;
            uint treasury = _sim.Simulation.ActiveStalls[0].TreasuryGold;

            if (!workshops[index].Built)
            {
                if (workshops.CanBuild(host, index) != WorkshopRules.Check.Ok) return;
                if (treasury < _sim.Simulation.Economy.Workshops.CostOf(StationKind.Bar) + _reserve) return;
                _commands.QueueInfluence(InfluenceEvent.CreateBuildStation(SourceId, (byte)index));
                return;
            }
            if (BuiltTick < 0) BuiltTick = tick;

            var keeper = workshops.ArtisanAt(index);
            if (keeper == default)
            {
                if (Hire(index, tick)) { if (HireTick < 0) HireTick = tick; }
                return;
            }

            if (workshops.TryGetContract(keeper, out var contract) && contract.Shifts != _shifts)
            {
                _commands.QueueInfluence(InfluenceEvent.CreateSetShifts(SourceId, keeper, _shifts));
                return;
            }

            if (!_ownKitchen) return;
            // The hall makes its own (Epic PLACES plan 2, D.1, D13): the kitchen and its cook, then the barrel, each ordered to keep stocked
            int kitchen = workshops.IndexOf(StationKind.Kitchen);
            if (kitchen >= 0)
            {
                if (!workshops[kitchen].Built)
                {
                    if (workshops.CanBuild(host, kitchen) == WorkshopRules.Check.Ok && treasury >= _sim.Simulation.Economy.Workshops.CostOf(StationKind.Kitchen) + _reserve)
                        _commands.QueueInfluence(InfluenceEvent.CreateBuildStation(SourceId, (byte)kitchen));
                    return;
                }
                if (KitchenBuiltTick < 0) KitchenBuiltTick = tick;
                var cook = workshops.ArtisanAt(kitchen);
                if (cook == default)
                {
                    if (Hire(kitchen, tick)) { if (CookHireTick < 0) CookHireTick = tick; }
                    return;
                }
                if (workshops.TryGetContract(cook, out var cooking) && cooking.Shifts != CookShifts)
                {
                    _commands.QueueInfluence(InfluenceEvent.CreateSetShifts(SourceId, cook, CookShifts));
                    return;
                }
                if (KeepStocked(kitchen, Simpiens.Simulation.Economy.ItemType.Stew)) return;
            }
            int barrel = workshops.IndexOf(StationKind.BrewBarrel);
            if (barrel >= 0)
            {
                if (!workshops[barrel].Built)
                {
                    if (workshops.CanBuild(host, barrel) == WorkshopRules.Check.Ok && treasury >= _sim.Simulation.Economy.Workshops.CostOf(StationKind.BrewBarrel) + _reserve)
                        _commands.QueueInfluence(InfluenceEvent.CreateBuildStation(SourceId, (byte)barrel));
                    return;
                }
                if (BarrelBuiltTick < 0) BarrelBuiltTick = tick;
                KeepStocked(barrel, Simpiens.Simulation.Economy.ItemType.Ale);
            }
        }

        // Hires for the station at index the resident who likes the patron best among those who would take the work at the wage
        private bool Hire(int index, long tick)
        {
            var workshops = _sim.Simulation.Workshops;
            var host = (IWorkshopHost)_sim.Simulation;
            var crawlers = _sim.Host.CrawlerStates;
            int best = -1, bestLiking = int.MinValue;
            for (int i = 0; i < crawlers.Count; i++)
            {
                if (workshops.CanHire(host, crawlers[i].AgentId, index, _wage, (uint)tick) != WorkshopRules.Check.Ok) continue;
                var affinity = crawlers[i].Memory != null ? crawlers[i].Memory.GetAffinity(Simpiens.Simulation.WorldRegistry.PlayerEntityId, (uint)tick) : default;
                int liking = affinity.Trust + affinity.Warmth;
                if (liking > bestLiking) { best = i; bestLiking = liking; }
            }
            if (best < 0) return false;
            _commands.QueueInfluence(InfluenceEvent.CreateHireArtisan(SourceId, crawlers[best].AgentId, (byte)index, _wage));
            return true;
        }

        // Orders the station to keep the item stocked unless it already does; true when it sent the order (one command a tick)
        private bool KeepStocked(int index, Simpiens.Simulation.Economy.ItemType item)
        {
            var station = _sim.Simulation.Workshops[index];
            if (station.Order == item && station.Remaining == WorkshopRules.KeepStocked) return false;
            if (station.HeldOutput > 0) return false; // an order waits for a held make to be stocked
            _commands.QueueInfluence(InfluenceEvent.CreateOrderStation(SourceId, (byte)index, item, WorkshopRules.KeepStocked));
            return true;
        }
    }
}
