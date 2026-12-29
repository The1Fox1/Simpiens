using System.Collections.Generic;
using Simpiens.Intervention;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Workshops;

namespace Simpiens.Hosting
{
    /// <summary>
    /// A scripted player for the workshops (Epic 10 Part 2, W1.5a): it acts only through the typed commands a real player
    /// sends, as <see cref="GuildPlayer"/> does. After every tick it looks at what the station window shows (the
    /// workshops' own rules, read-only) and, for its station: builds it once the stall can pay; hires the first resident,
    /// in spawn order, who would take the work at its wage; gives the artisan its shifts (the day shift by default); and
    /// keeps an order for the station's make, ordering again when the last is done; pays its artisan's raise when its asking
    /// wage rises (Epic 11, S2.3), unless told to leave raises unpaid. Shared by the Definition-of-Done
    /// scenarios, the soak and the console.
    /// </summary>
    public sealed class WorkshopPlayer
    {
        public const string SourceId = "WorkshopPlayer";

        private readonly LocalSimulation _sim;
        private readonly IPlayerInterventionService _commands;
        private readonly StationKind _kind;
        private readonly ItemType _make;
        private readonly ushort _batch;
        private readonly byte _shifts;
        private readonly ushort _wage;
        private readonly uint _reserve;
        private readonly int _maxStock;
        private readonly List<EntityId> _hired = new List<EntityId>(2);
        private readonly List<ItemType> _also = new List<ItemType>(2);
        private readonly List<int> _keep = new List<int>(2);

        /// <param name="batch">How many makes each order asks for.</param>
        /// <param name="shifts">The blocks the artisan works (<see cref="ShiftBlocks"/>).</param>
        /// <param name="wage">The wage it offers; the session's default wage when 0.</param>
        /// <param name="reserve">Gold it keeps in the treasury (Epic 10 Part 2, W6): it builds only when the stall holds the cost and this besides.</param>
        /// <param name="maxStock">Optional shelf stock cap for the primary make (0 = unlimited).</param>
        public WorkshopPlayer(LocalSimulation sim, StationKind kind, ItemType make, ushort batch = 2, byte shifts = ShiftBlocks.DayShift, ushort wage = 0, uint reserve = 0, int maxStock = 0)
        {
            _reserve = reserve;
            _maxStock = maxStock;
            _sim = sim;
            _commands = (IPlayerInterventionService)sim.Services.GetService(typeof(IPlayerInterventionService));
            _kind = kind;
            _make = make;
            _batch = batch;
            _shifts = shifts;
            _wage = wage != 0 ? wage : sim.Simulation.Economy.Workshops.DefaultWage;
            sim.Host.TickCompleted += Act;
        }

        /// <summary>When it first saw its station standing, first hired, and first ordered; -1 until it has.</summary>
        public long BuiltTick { get; private set; } = -1;
        public long FirstHireTick { get; private set; } = -1;
        public long FirstOrderTick { get; private set; } = -1;

        /// <summary>Everyone it has hired, in order, and how many orders it has placed.</summary>
        public IReadOnlyList<EntityId> Hired => _hired;
        public int Orders { get; private set; }

        /// <summary>Orders to mend worn pieces it gave (Epic 10 Part 2, W4).</summary>
        public int Repairs { get; private set; }

        /// <summary>
        /// Makes <paramref name="make"/> too (Epic 10 Part 3, K4.4): with no order standing, it orders one of it, before its
        /// own make, whenever the stall holds the inputs for it and fewer than <paramref name="keep"/> are on the shelf (armour
        /// from a kill's materials; two crossbows for a party's bows, K8.5). The makes added first come first. Returns this player.
        /// </summary>
        public WorkshopPlayer Also(ItemType make, int keep = 1)
        {
            _also.Add(make);
            _keep.Add(keep);
            return this;
        }

        /// <summary>Orders placed for the makes added by <see cref="Also"/>.</summary>
        public int AlsoOrders { get; private set; }

        /// <summary>Stops acting (a scenario that takes over).</summary>
        public void Stop() => _sim.Host.TickCompleted -= Act;

        private bool _payRaises = true;

        /// <summary>Leaves raises unpaid (Epic 11, S2.3): the artisan keeps the wage it was hired for when it comes to ask more. Returns this player.</summary>
        public WorkshopPlayer LeaveRaisesUnpaid()
        {
            _payRaises = false;
            return this;
        }

        /// <summary>Raises it gave (Epic 11, S2.3: its artisan's wage set to what it asks), and when it first did; -1 until it has.</summary>
        public int RaisesPaid { get; private set; }
        public long FirstRaiseTick { get; private set; } = -1;

        // One command a tick at most: each applies at the start of the next, so the window it reads is up to date again
        private void Act(long tick)
        {
            if (_commands == null) return;
            var workshops = _sim.Simulation.Workshops;
            var host = (IWorkshopHost)_sim.Simulation;
            int index = workshops.IndexOf(_kind);
            if (index < 0) return;

            if (!workshops[index].Built)
            {
                if (workshops.CanBuild(host, index) != WorkshopRules.Check.Ok) return;
                if (_sim.Simulation.ActiveStalls[0].TreasuryGold < _sim.Simulation.Economy.Workshops.ConstructionCost + _reserve) return;
                _commands.QueueInfluence(InfluenceEvent.CreateBuildStation(SourceId, (byte)index));
                return;
            }
            if (BuiltTick < 0) BuiltTick = tick; // seen standing: a build command can be refused once applied (another spent the gold)

            var artisan = workshops.ArtisanAt(index);
            if (artisan == default)
            {
                // The best hand at this station among those who would take the work (Epic 10 Part 3, K9.4, Q21: the player
                // hires for skill), the first on a tie
                var crawlers = _sim.Host.CrawlerStates;
                var work = Simpiens.Simulation.Skills.SkillWork.Make(_kind);
                int best = -1;
                for (int i = 0; i < crawlers.Count; i++)
                {
                    if (workshops.CanHire(host, crawlers[i].AgentId, index, _wage, (uint)tick) != WorkshopRules.Check.Ok) continue;
                    if (best < 0 || Simpiens.Simulation.Skills.CrawlerSkills.Level(crawlers[i], work) > Simpiens.Simulation.Skills.CrawlerSkills.Level(crawlers[best], work)) best = i;
                }
                if (best < 0) return;
                _commands.QueueInfluence(InfluenceEvent.CreateHireArtisan(SourceId, crawlers[best].AgentId, (byte)index, _wage));
                _hired.Add(crawlers[best].AgentId);
                if (FirstHireTick < 0) FirstHireTick = tick;
                return;
            }

            if (workshops.TryGetContract(artisan, out var contract) && contract.Shifts != _shifts)
            {
                _commands.QueueInfluence(InfluenceEvent.CreateSetShifts(SourceId, artisan, _shifts));
                return;
            }

            // Its raise (Epic 11, S2.3, D8): the wage it asks, as the station window shows it, while the treasury holds the
            // reserve and the raise besides
            if (_payRaises && contract.CrawlerId == artisan && host.TryGetCrawler(artisan, out var hand))
            {
                ushort asking = WorkshopService.AskingWage(host, hand);
                if (asking > contract.Wage && _sim.Simulation.ActiveStalls[0].TreasuryGold >= _reserve + asking
                    && WorkshopRules.CheckSetWage(workshops, artisan, asking, _sim.Simulation.Economy.Workshops) == WorkshopRules.Check.Ok)
                {
                    _commands.QueueInfluence(InfluenceEvent.CreateSetWage(SourceId, artisan, asking));
                    RaisesPaid++;
                    if (FirstRaiseTick < 0) FirstRaiseTick = tick;
                    return;
                }
            }

            if (workshops[index].HasOrder) return;
            // Worn pieces of its make waiting on the shelf are mended first (Epic 10 Part 2, W4, D59): half the inputs, no glowstone
            int worn = _sim.Simulation.ActiveStalls.Count > 0 ? _sim.Simulation.ActiveStalls[0].WornOf(_make) : 0;
            if (worn > 0 && WorkshopRules.CheckOrder(workshops, index, _make, (ushort)worn, repair: true) == WorkshopRules.Check.Ok)
            {
                _commands.QueueInfluence(InfluenceEvent.CreateOrderStation(SourceId, (byte)index, _make, (ushort)worn, repair: true));
                Repairs++;
                return;
            }
            // A make added by Also, when the stall holds its inputs and none is on the shelf (K4.4)
            for (int i = 0; i < _also.Count; i++)
            {
                if (!HoldsInputsFor(_also[i]) || _sim.Simulation.ActiveStalls[0].SellStockOf(_also[i]) >= _keep[i]) continue;
                if (WorkshopRules.CheckOrder(workshops, index, _also[i], 1) != WorkshopRules.Check.Ok) continue;
                _commands.QueueInfluence(InfluenceEvent.CreateOrderStation(SourceId, (byte)index, _also[i], 1));
                AlsoOrders++;
                return;
            }
            if (_maxStock > 0 && _sim.Simulation.ActiveStalls.Count > 0 && _sim.Simulation.ActiveStalls[0].SellStockOf(_make) >= _maxStock) return;
            if (WorkshopRules.CheckOrder(workshops, index, _make, _batch) == WorkshopRules.Check.Ok)
            {
                _commands.QueueInfluence(InfluenceEvent.CreateOrderStation(SourceId, (byte)index, _make, _batch));
                Orders++;
                if (FirstOrderTick < 0) FirstOrderTick = tick;
            }
        }

        // The stall holds every input of one make of the item, as the station window shows
        private bool HoldsInputsFor(ItemType make)
        {
            var recipe = RecipeBook.For(make);
            if (recipe == null || _sim.Simulation.ActiveStalls.Count == 0) return false;
            var stall = _sim.Simulation.ActiveStalls[0];
            for (int i = 0; i < recipe.InputCount; i++)
            {
                var input = recipe.GetInput(i);
                if (stall.StockOf(input.Item) < input.Count) return false;
            }
            return true;
        }
    }
}
