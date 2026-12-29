using Simpiens.Simulation.Items;

namespace Simpiens.Simulation.Economy
{
    /// <summary>What the supply caravan does with an item: nothing, buys it from the stall (exports), or sells the stall more (supplies).</summary>
    public enum CaravanRole : byte
    {
        None = 0,
        Exports = 1,
        Supplies = 2
    }

    /// <summary>
    /// The caravan's terms for one item (item system I5). Exports: it buys up to <see cref="Limit"/> units a visit at
    /// <see cref="Price"/>, the "CaravanSalvageSales" faucet. Supplies: it tops the stall's stock up to
    /// <see cref="Limit"/> at <see cref="Price"/> a unit, paid from the treasury under the ledger flow <see cref="FlowName"/>.
    /// </summary>
    public readonly struct CaravanTerms
    {
        public readonly ItemType Item;
        public readonly CaravanRole Role;
        public readonly ushort Limit;
        public readonly ushort Price;
        public readonly string FlowName;

        /// <summary>Exports: units the caravan leaves the stall (a reserve for the forge, Epic 10 Part 3, K4.4, D25); it takes only what is past them.</summary>
        public readonly ushort Keep;

        /// <summary>Supplies: the station that must stand for the caravan to bring it (the tavern's menu, Epic LIFE-1 plan 2, T.3); none for always.</summary>
        public readonly Simpiens.Simulation.Items.StationKind ForStation;

        /// <summary>
        /// Supplies: the station whose work replaces the caravan's (Epic PLACES plan 2, T.6, D7: ale while no barrel works, stew while no
        /// kitchen has its cook); none for never. The caravan's wholesale is the fallback.
        /// </summary>
        public readonly Simpiens.Simulation.Items.StationKind ReplacedBy;

        public CaravanTerms(ItemType item, CaravanRole role, ushort limit, ushort price, string flowName = null, ushort keep = 0,
            Simpiens.Simulation.Items.StationKind forStation = Simpiens.Simulation.Items.StationKind.None,
            Simpiens.Simulation.Items.StationKind replacedBy = Simpiens.Simulation.Items.StationKind.None)
        {
            ForStation = forStation;
            ReplacedBy = replacedBy;
            Item = item;
            Role = role;
            Limit = limit;
            Price = price;
            FlowName = flowName;
            Keep = keep;
        }

        public static CaravanTerms Exports(ItemType item, ushort quota, ushort marketPrice, ushort keep = 0) => new CaravanTerms(item, CaravanRole.Exports, quota, marketPrice, keep: keep);
        public static CaravanTerms Supplies(ItemType item, ushort stockCap, ushort wholesaleCost, string flowName,
            Simpiens.Simulation.Items.StationKind forStation = Simpiens.Simulation.Items.StationKind.None,
            Simpiens.Simulation.Items.StationKind replacedBy = Simpiens.Simulation.Items.StationKind.None)
            => new CaravanTerms(item, CaravanRole.Supplies, stockCap, wholesaleCost, flowName, forStation: forStation, replacedBy: replacedBy);
    }

    /// <summary>
    /// The outpost's periodic economy (part of EconomyTuning): the supply caravan and the upkeep paid on its schedule.
    /// All durations are in logical simulation ticks (10 Hz). On each visit, in this order: the caravan buys what it
    /// exports from the stall, up to each quota (the "CaravanSalvageSales" faucet, review §3.3 D1), the stall pays its
    /// upkeep (the "OutpostUpkeep" sink, D2), and the caravan tops up what it supplies, food first, then the rest in id
    /// order (rations under "SupplyCaravan", hazard gear under "GearWholesale" since Epic 10 G3). Its terms are a table
    /// by item (item system I5), not a field per item.
    /// </summary>
    public readonly struct SupplyTuning
    {
        /// <summary>Ticks between supply caravan visits (2,520 = 6 game hours).</summary>
        public readonly uint RestockIntervalTicks;

        /// <summary>Gold the stall pays per visit to keep the outpost running; leaves the economy as "OutpostUpkeep".</summary>
        public readonly ushort UpkeepPerVisit;

        /// <summary>
        /// The working capital the upkeep leaves the stall (Epic PLACES plan 3, the producer's "Soften arrears", 2026-11-30): it pays its
        /// upkeep only from what its treasury holds past this, so a poor stall still has gold to buy the salvage the caravan will export.
        /// </summary>
        public readonly ushort WorkingCapital;

        private readonly CaravanTerms[] _items;

        public SupplyTuning(uint restockIntervalTicks, ushort upkeepPerVisit = 0, params CaravanTerms[] items)
        {
            RestockIntervalTicks = restockIntervalTicks;
            UpkeepPerVisit = upkeepPerVisit;
            _items = new CaravanTerms[ItemCatalog.Capacity];
            if (items != null)
            {
                for (int i = 0; i < items.Length; i++) _items[(byte)items[i].Item] = items[i];
            }
        }

        /// <summary>The caravan's terms for an item (role None when it doesn't trade it).</summary>
        public CaravanTerms Terms(ItemType item) => _items != null ? _items[(byte)item] : default;

        private SupplyTuning(in SupplyTuning from, ushort upkeepPerVisit, ushort workingCapital, CaravanTerms[] items)
        {
            RestockIntervalTicks = from.RestockIntervalTicks;
            UpkeepPerVisit = upkeepPerVisit;
            WorkingCapital = workingCapital;
            _items = items;
        }

        /// <summary>A copy with one item's terms set (role None stops the caravan trading it).</summary>
        public SupplyTuning With(in CaravanTerms terms)
        {
            var items = new CaravanTerms[ItemCatalog.Capacity];
            if (_items != null) System.Array.Copy(_items, items, _items.Length);
            items[(byte)terms.Item] = terms;
            return new SupplyTuning(this, UpkeepPerVisit, WorkingCapital, items);
        }

        /// <summary>A copy with its upkeep a visit and the working capital the upkeep leaves the stall.</summary>
        public SupplyTuning WithUpkeep(ushort upkeepPerVisit, ushort workingCapital) => new SupplyTuning(this, upkeepPerVisit, workingCapital, _items);

        /// <summary>
        /// The caravan on the 24-hour day (Epic 10 Part 2, milestone T): every 6 game hours, at 12:00, 18:00, 00:00 and 06:00
        /// (T4.1, D24), with 50g of upkeep a visit that leaves the stall 80g of working capital (§3.3 D2; 80g with none until Epic PLACES
        /// plan 3's F9). Salvage (T4.2b, D29): it pays about 20% above the stall's prices
        /// (ore 5g, herbs 6g) and takes lots of 16 ore and 12 herbs, so the stall can keep buying what a day's work brings in
        /// (ore, harvested more, filled the stall at 12). Glowstone, the reward for danger, keeps Part 1's price.
        /// </summary>
        public static SupplyTuning Default => new SupplyTuning(restockIntervalTicks: DayClock.Hours(6), upkeepPerVisit: 80,
            CaravanTerms.Supplies(ItemType.Ration, stockCap: 50, wholesaleCost: 2, SupplyService.CaravanSinkName),
            CaravanTerms.Exports(ItemType.IronOre, quota: 16, marketPrice: 6),
            CaravanTerms.Exports(ItemType.MedicinalHerb, quota: 12, marketPrice: 7),
            CaravanTerms.Supplies(ItemType.HazardGear, stockCap: 3, wholesaleCost: 20, SupplyService.GearSinkName),
            CaravanTerms.Exports(ItemType.Glowstone, quota: 2, marketPrice: 70),
            CaravanTerms.Supplies(ItemType.Cudgel, stockCap: 2, wholesaleCost: 6, SupplyService.GearSinkName), // Epic 10 Part 3, K3.1, Q10: with K3.3's buyers
            CaravanTerms.Supplies(ItemType.Sling, stockCap: 2, wholesaleCost: 5, SupplyService.GearSinkName), // K8.1, Q15
            // Creatures' materials (K4.4, D25): about 20% over the stall's price, past six of each kept for the forge
            CaravanTerms.Exports(ItemType.Hide, quota: 8, marketPrice: 6, keep: 6),
            CaravanTerms.Exports(ItemType.Chitin, quota: 8, marketPrice: 10, keep: 6),
            // The bosses' trophies (Epic 10 Part 3, K10): about 20% over the stall's price, none kept
            CaravanTerms.Exports(ItemType.MatriarchPelt, quota: 2, marketPrice: 44),
            CaravanTerms.Exports(ItemType.KeeperStone, quota: 1, marketPrice: 170),
            // Manuals (Epic 11, S3.2, D11): one primer of each on the shelf, 2g wholesale, so the stall's first visit pays 14g
            // for the set and after that only for what was sold. 8g at first: the 56g the first visit took, when the stall is at
            // its poorest, kept the crafting profile's stations unbuilt on 6 of 20 seeds (S3.6's re-measure)
            CaravanTerms.Supplies(ItemType.MeleePrimer, stockCap: 1, wholesaleCost: 2, SupplyService.ManualSinkName),
            CaravanTerms.Supplies(ItemType.RangedPrimer, stockCap: 1, wholesaleCost: 2, SupplyService.ManualSinkName),
            CaravanTerms.Supplies(ItemType.MiningPrimer, stockCap: 1, wholesaleCost: 2, SupplyService.ManualSinkName),
            CaravanTerms.Supplies(ItemType.ForagingPrimer, stockCap: 1, wholesaleCost: 2, SupplyService.ManualSinkName),
            CaravanTerms.Supplies(ItemType.SmithingPrimer, stockCap: 1, wholesaleCost: 2, SupplyService.ManualSinkName),
            CaravanTerms.Supplies(ItemType.AlchemyPrimer, stockCap: 1, wholesaleCost: 2, SupplyService.ManualSinkName),
            CaravanTerms.Supplies(ItemType.MedicinePrimer, stockCap: 1, wholesaleCost: 2, SupplyService.ManualSinkName),
            CaravanTerms.Supplies(ItemType.ScoutingPrimer, stockCap: 1, wholesaleCost: 2, SupplyService.ManualSinkName),
            // The tavern's menu (Epic LIFE-1 plan 2, T.3, D19): a visit's ale and stew, only while a tavern stands
            CaravanTerms.Supplies(ItemType.Ale, stockCap: 12, wholesaleCost: 2, SupplyService.TavernSinkName, Simpiens.Simulation.Items.StationKind.Bar,
                replacedBy: Simpiens.Simulation.Items.StationKind.BrewBarrel), // the barrel's ale replaces it (Epic PLACES plan 2, T.6)
            CaravanTerms.Supplies(ItemType.Stew, stockCap: 8, wholesaleCost: 4, SupplyService.TavernSinkName, Simpiens.Simulation.Items.StationKind.Bar,
                replacedBy: Simpiens.Simulation.Items.StationKind.Kitchen), // and the kitchen's stew
            // Personal goods & gifts (Epic LIFE-2, L5.1, Q4): modest shelf caps and light wholesale (12g total on Visit 1) so the stall stocks every taste without straining early treasuries
            CaravanTerms.Supplies(ItemType.SpicedCake, stockCap: 2, wholesaleCost: 1, SupplyService.PersonalSinkName),
            CaravanTerms.Supplies(ItemType.CarvedCharm, stockCap: 1, wholesaleCost: 2, SupplyService.PersonalSinkName),
            CaravanTerms.Supplies(ItemType.WovenScarf, stockCap: 2, wholesaleCost: 1, SupplyService.PersonalSinkName),
            CaravanTerms.Supplies(ItemType.GlassCurio, stockCap: 1, wholesaleCost: 2, SupplyService.PersonalSinkName),
            CaravanTerms.Supplies(ItemType.SilverBand, stockCap: 1, wholesaleCost: 2, SupplyService.PersonalSinkName),
            CaravanTerms.Supplies(ItemType.PressedBloom, stockCap: 2, wholesaleCost: 1, SupplyService.PersonalSinkName))
            // The producer's "Soften arrears. Reduce the rent for the player" (Epic PLACES plan 3, 2026-11-30): the upkeep a visit (80g
            // until then) and the working capital it leaves the stall
            .WithUpkeep(UpkeepDefault, WorkingCapitalDefault);

        /// <summary>The upkeep a visit and the working capital it leaves the stall, by default (Epic PLACES plan 3, F9).</summary>
        public const ushort UpkeepDefault = 50, WorkingCapitalDefault = 80;

        /// <summary>Scaled caravan and upkeep terms for Floor 2: The Sunken Galleries (Epic 12, D2.1, Q5).</summary>
        public static SupplyTuning Floor2 => Default
            .With(CaravanTerms.Supplies(ItemType.Ration, stockCap: 50, wholesaleCost: 4, SupplyService.CaravanSinkName))
            .With(CaravanTerms.Exports(ItemType.DarkstoneOre, quota: 16, marketPrice: 14, keep: 4))
            .With(CaravanTerms.Exports(ItemType.PaleMoss, quota: 12, marketPrice: 15, keep: 6))
            .With(CaravanTerms.Exports(ItemType.Glowstone, quota: 2, marketPrice: 80, keep: 3))
            .With(CaravanTerms.Exports(ItemType.WardenCore, quota: 1, marketPrice: 280))
            .WithUpkeep(upkeepPerVisit: 85, workingCapital: 100);

        /// <summary>The most gold the caravan can pay a stall for its exports in one visit.</summary>
        public uint MaxSalvagePaymentPerVisit
        {
            get
            {
                uint total = 0;
                var all = ItemCatalog.All;
                for (int i = 0; i < all.Count; i++)
                {
                    var terms = Terms(all[i].Id);
                    if (terms.Role == CaravanRole.Exports) total += (uint)terms.Limit * terms.Price;
                }
                return total;
            }
        }
    }
}
