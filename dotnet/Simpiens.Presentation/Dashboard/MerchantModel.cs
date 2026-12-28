using System;
using System.Collections.Generic;
using Simpiens.Cognition.Planning;
using Simpiens.Intervention;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using static System.FormattableString;

namespace Simpiens.Presentation.Dashboard
{
    public enum PriceVerdictTone : byte
    {
        Neutral = 0,
        Good = 1,
        Caution = 2,
        Bad = 3,
    }

    /// <summary>
    /// One priced good in the merchant terminal: the item, whether the stall buys or sells it, the slider's price and its
    /// range, from <see cref="MerchantModel.MinPrice"/> to <see cref="MaxPrice"/>.
    /// </summary>
    public sealed class MerchantRow
    {
        internal MerchantRow(ItemType item, StallRole role, int price, int maxPrice)
        {
            Item = item;
            Role = role;
            MaxPrice = maxPrice;
            Price = MerchantModel.Clamp(price, maxPrice);
        }

        public ItemType Item { get; }
        public StallRole Role { get; }
        public int Price { get; set; }

        /// <summary>The highest price the slider offers: four times the opening price or the stall's own, whichever is higher, at least 10 (Epic 10 Part 2, T6).</summary>
        public int MaxPrice { get; }

        /// <summary>The stall's stock of it in words, "10 in stock" (Epic 10 Part 2, W1.5a: shown in its row, as the goods outgrew one line).</summary>
        public string Stock { get; internal set; } = string.Empty;

        public string Label => ItemTexts.PriceLabel(Item, Role);
        public string Hint => ItemTexts.PriceHint(Item, Role);

        /// <summary>Live crawler price-acceptance verdict (Epic UI-6, UI6-3).</summary>
        public string PriceSignal { get; internal set; } = string.Empty;
        public PriceVerdictTone PriceTone { get; internal set; }

        /// <summary>The best grade on the shelf (Epic 10 Part 2, W4): what a sale hands out first.</summary>
        public byte Grade { get; internal set; }

        /// <summary>The good's icon (graphics V4), rimmed for the best grade in stock (W4).</summary>
        public string Icon => ItemIcons.Of(Item, Grade);
    }

    /// <summary>
    /// The merchant terminal (Unity's merchant window): the stall's state, and the prices the player sets, one row per
    /// good the stall trades (item system I6): the food it sells, then what it buys in id order, then the rest it sells
    /// (rations; ore, herbs, glowstone; hazard gear). Apply queues one <see cref="UpdateStallPricesCommand"/>; the stall
    /// changes on the next tick. The window works on one stall, picked by id when it opens (the outpost has one), and
    /// names it by the room it stands in (review S7).
    /// </summary>
    public sealed class MerchantModel : IDashboardWindow
    {
        public const int MinPrice = 1;

        /// <summary>
        /// A good's slider reaches four times its opening price, at least 10 (Epic 10 Part 2, T6): wide enough for a greedy
        /// stall's doubled rations or a generous one's 1.75 times the ore price, and fine enough to move a 5g price by one
        /// gold. A fixed 1-50 left the 24-hour day's 5g ore at the slider's far end.
        /// </summary>
        public static int MaxPriceFor(int openingPrice) => openingPrice * 4 < MinRangeTop ? MinRangeTop : openingPrice * 4;
        private const int MinRangeTop = 10;

        private readonly DashboardContext _context;
        private readonly EconomyLedgerModel _cashflow;
        private readonly List<MerchantRow> _rows = new List<MerchantRow>(8);

        internal MerchantModel(DashboardContext context, EconomyLedgerModel cashflow = null)
        {
            _context = context;
            _cashflow = cashflow ?? new EconomyLedgerModel(context);
        }

        /// <summary>Daily P&amp;L and caravan countdown shown in the stall header strip (Epic UI-6, UI6-3).</summary>
        public EconomyLedgerModel Cashflow => _cashflow;

        public bool IsOpen { get; private set; }

        /// <summary>The stall the window shows and prices, or default when none is open.</summary>
        public EntityId StallId { get; private set; }

        public string StallStatus { get; private set; } = string.Empty;
        public string Treasury { get; private set; } = string.Empty;
        public string Stock { get; private set; } = string.Empty;

        // Emergency Caravan Loan & Arrears Recovery Banner state (Epic SHELL, SHL-3, D2/D12)
        public bool ShowLoanBanner { get; private set; }
        public bool InArrears { get; private set; }
        public uint LoanBalance { get; private set; }
        public bool CanBorrowLoan { get; private set; }
        public bool CanRepayLoan { get; private set; }
        public string LoanHeadline { get; private set; } = string.Empty;
        public string LoanDetail { get; private set; } = string.Empty;
        public string BorrowButtonLabel { get; private set; } = string.Empty;
        public string RepayButtonLabel { get; private set; } = string.Empty;

        /// <summary>Raised after Apply queues updated prices (used by ObjectivesModel).</summary>
        public event Action OnPricesApplied;

        /// <summary>The priced goods, in the terminal's order: the stall's when one is open, the session's opening terms before.</summary>
        public IReadOnlyList<MerchantRow> Rows
        {
            get
            {
                if (_rows.Count == 0) LoadRows();
                return _rows;
            }
        }

        public Feedback Feedback { get; private set; } = Feedback.None;

        public static string PriceText(int gold) => Invariant($"{gold} Gold");

        public MerchantRow Row(ItemType item)
        {
            var rows = Rows;
            for (int i = 0; i < rows.Count; i++) if (rows[i].Item == item) return rows[i];
            return null;
        }

        public void Open()
        {
            IsOpen = true;
            StallId = _context.TryGetStall(out var stall) ? stall.StallEntityId : default;
            LoadRows();
            Refresh();
        }

        public void Close() => IsOpen = false;

        public void Refresh()
        {
            if (!IsOpen) return;
            var rows = Rows;
            var parts = new string[rows.Count];
            if (_context.TryGetStall(StallId, out var stall))
            {
                StallStatus = _context.StallLabel(stall);
                Treasury = stall.InArrears
                    ? Invariant($"Treasury: {stall.TreasuryGold} Gold (in arrears: buying export salvage only)")
                    : Invariant($"Treasury: {stall.TreasuryGold} Gold");
                for (int i = 0; i < rows.Count; i++)
                {
                    parts[i] = Invariant($"{stall.StockOf(rows[i].Item)} {ItemTexts.Of(rows[i].Item).StockWord}");
                    rows[i].Stock = StockText(stall, rows[i].Item);
                    string shelf = MasterpieceTexts.OnShelf(_context, rows[i].Item); // a masterpiece waiting (Epic 11, S8.5, D45)
                    if (shelf.Length > 0) rows[i].Stock += ", " + shelf;
                    rows[i].Grade = stall.BestGradeOf(rows[i].Item);
                }
                RefreshLoanState(stall);
            }
            else
            {
                StallStatus = "No active stall established";
                Treasury = "Treasury: 0 Gold";
                ShowLoanBanner = false;
                InArrears = false;
                LoanBalance = 0;
                CanBorrowLoan = false;
                CanRepayLoan = false;
                LoanHeadline = string.Empty;
                LoanDetail = string.Empty;
                for (int i = 0; i < rows.Count; i++)
                {
                    parts[i] = $"0 {ItemTexts.Of(rows[i].Item).StockWord}";
                    rows[i].Stock = "0 in stock";
                    rows[i].Grade = Grades.Standard;
                }
            }
            Stock = "Stock: " + string.Join(" | ", parts);
            for (int i = 0; i < rows.Count; i++) RefreshPriceSignal(rows[i]);
        }

        /// <summary>Re-evaluates how crawlers judge the current slider price for <paramref name="item"/>.</summary>
        public void RefreshPriceSignal(ItemType item)
        {
            var row = Row(item);
            if (row != null) RefreshPriceSignal(row);
        }

        private void RefreshPriceSignal(MerchantRow row)
        {
            row.PriceSignal = EvaluatePriceSignal(row.Item, row.Role, row.Price, out var tone);
            row.PriceTone = tone;
        }

        public string EvaluatePriceSignal(ItemType item, StallRole role, int price, out PriceVerdictTone tone)
        {
            tone = PriceVerdictTone.Neutral;
            var entities = _context.Registry?.ActiveEntities;
            if (entities == null || role == StallRole.None) return string.Empty;

            var economy = _context.Simulation?.Economy ?? EconomyTuning.Default;
            if (role == StallRole.Buys && _context.TryGetStall(StallId, out var stall))
            {
                if (!economy.StallHasRoom(stall, item, 1))
                {
                    if (stall.InArrears)
                    {
                        tone = PriceVerdictTone.Bad;
                        return "In arrears · not buying";
                    }
                    tone = PriceVerdictTone.Caution;
                    return "Shelf full · paused";
                }
            }
            int total = 0, willing = 0, desperate = 0;
            bool isFood = ItemCatalog.Is(item, ItemCategory.Food);
            for (int i = 0; i < entities.Count; i++)
            {
                var agent = entities[i]?.Agent;
                if (agent == null || agent.HasLeft) continue;
                total++;
                if (role == StallRole.Sells)
                {
                    if (isFood)
                    {
                        float calm = Considerations.CalmRationValue(agent.Personality, economy);
                        if (price <= (int)MathF.Round(calm)) willing++;
                        if (price <= (int)MathF.Round(calm * 1.5f)) desperate++;
                    }
                    else
                    {
                        float calm = Considerations.CalmGearValue(agent.Personality, economy, item);
                        if (price <= (int)MathF.Round(calm)) willing++;
                    }
                }
                else
                {
                    if (price >= Considerations.MinimumSalePrice(agent.Personality, economy, item)) willing++;
                }
            }
            if (total == 0) return string.Empty;

            if (role == StallRole.Sells)
            {
                if (willing == total) { tone = PriceVerdictTone.Good; return "Fair · all buy"; }
                if (willing >= (total + 1) / 2) { tone = PriceVerdictTone.Neutral; return Invariant($"{willing}/{total} buy"); }
                if (willing > 0) { tone = PriceVerdictTone.Caution; return Invariant($"Steep · {willing}/{total} buy"); }
                if (isFood && desperate > 0) { tone = PriceVerdictTone.Bad; return "Gouging · hungry only"; }
                tone = PriceVerdictTone.Bad;
                return isFood ? "Too high · nobody buys" : Invariant($"Too high · 0/{total} buy");
            }

            if (willing == total) { tone = PriceVerdictTone.Good; return "Fair · all sell"; }
            if (willing >= (total + 1) / 2) { tone = PriceVerdictTone.Neutral; return Invariant($"{willing}/{total} sell"); }
            if (willing > 0) { tone = PriceVerdictTone.Caution; return Invariant($"Low · {willing}/{total} sell"); }
            tone = PriceVerdictTone.Bad;
            return Invariant($"Too low · 0/{total} sell");
        }

        /// <summary>"3 in stock", with the best grade on the shelf and the worn pieces waiting (W4): "3 in stock, best Fine, 2 worn".</summary>
        public static string StockText(in Simpiens.Simulation.Economy.TradeStallData stall, ItemType item)
        {
            string text = Invariant($"{stall.StockOf(item)} in stock");
            byte grade = stall.BestGradeOf(item);
            if (grade != Grades.Standard) text += ", best " + Grades.NameOf(grade);
            int worn = stall.WornOf(item);
            if (worn > 0) text += Invariant($", {worn} worn");
            return text;
        }

        private void RefreshLoanState(in TradeStallData stall)
        {
            var economy = _context.Simulation?.Economy ?? EconomyTuning.Default;
            var loan = economy.Loan;
            uint balance = _context.Simulation?.CaravanLoanBalance ?? 0u;
            uint working = economy.Supply.WorkingCapital;
            InArrears = stall.InArrears;
            LoanBalance = balance;
            ShowLoanBanner = stall.InArrears || stall.TreasuryGold < loan.LowTreasuryThreshold || balance > 0;
            CanBorrowLoan = balance == 0 && (stall.InArrears || stall.TreasuryGold < loan.LowTreasuryThreshold);
            CanRepayLoan = balance > 0 && stall.TreasuryGold > 0;
            BorrowButtonLabel = Invariant($"Borrow {loan.Principal}g");
            RepayButtonLabel = balance > 0 ? Invariant($"Repay Early ({Math.Min(balance, stall.TreasuryGold)}g)") : "Repay Early";

            if (balance > 0)
            {
                LoanHeadline = Invariant($"ACTIVE CARAVAN LOAN · {balance}g remaining");
                LoanDetail = Invariant($"Auto-garnished up to {loan.InstallmentPerVisit}g per visit above {working}g working capital. Raise ration margin or pay early.");
            }
            else if (stall.InArrears)
            {
                LoanHeadline = "IN ARREARS · Buying export salvage only";
                LoanDetail = Invariant($"Borrow {loan.Principal}g ({loan.RepayTotal}g owed, 20% flat) to clear arrears immediately, or sell export salvage.");
            }
            else if (stall.TreasuryGold < loan.LowTreasuryThreshold)
            {
                LoanHeadline = Invariant($"LOW TREASURY ({stall.TreasuryGold}g) · Emergency loan available");
                LoanDetail = Invariant($"Borrow {loan.Principal}g ({loan.RepayTotal}g owed, up to {loan.InstallmentPerVisit}g/visit) to protect caravan upkeep.");
            }
            else
            {
                LoanHeadline = string.Empty;
                LoanDetail = string.Empty;
            }
        }

        public void RequestLoan()
        {
            if (_context.Intervention == null)
            {
                Feedback = new Feedback("No intervention queue available.", FeedbackTone.Error);
                return;
            }
            if (!CanBorrowLoan)
            {
                Feedback = new Feedback("Not eligible for an emergency caravan loan right now.", FeedbackTone.Notice);
                return;
            }
            _context.Intervention.QueueInfluence(InfluenceEvent.CreateRequestLoan("Player", StallId));
            Feedback = new Feedback("Emergency caravan loan requested.", FeedbackTone.Ok);
        }

        public void RepayLoan()
        {
            if (_context.Intervention == null)
            {
                Feedback = new Feedback("No intervention queue available.", FeedbackTone.Error);
                return;
            }
            if (!CanRepayLoan)
            {
                Feedback = new Feedback("No active loan balance to repay.", FeedbackTone.Notice);
                return;
            }
            _context.Intervention.QueueInfluence(InfluenceEvent.CreateRepayLoan("Player", 0u, StallId));
            Feedback = new Feedback("Loan repayment queued.", FeedbackTone.Ok);
        }

        /// <summary>Queues every row's price for the stall.</summary>
        public void Apply()
        {
            if (_context.Intervention == null)
            {
                Feedback = new Feedback("No intervention queue available.", FeedbackTone.Error);
                return;
            }
            var rows = Rows;
            var prices = new UpdateStallPricesCommand(StallId);
            var parts = new string[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                ushort price = (ushort)Clamp(rows[i].Price, rows[i].MaxPrice);
                prices = prices.With(rows[i].Item, price);
                parts[i] = Invariant($"{ItemTexts.Of(rows[i].Item).ShortWord} {price}g");
            }
            _context.Intervention.QueueInfluence(InfluenceEvent.CreateUpdateStallPrices("Player", prices));
            Feedback = new Feedback("Rates updated: " + string.Join(" | ", parts), FeedbackTone.Ok);
            OnPricesApplied?.Invoke();
        }

        /// <summary>The rows from the open stall's goods, or the session's opening terms before a stall opens.</summary>
        private void LoadRows()
        {
            var goods = new List<StallGood>(TradeStallData.GoodsCapacity);
            if (_context.TryGetStall(StallId, out var stall) || _context.TryGetStall(out stall))
            {
                for (int i = 0; i < TradeStallData.GoodsCapacity; i++)
                {
                    var good = stall.GoodAt(i);
                    if (good.Item != ItemType.None) goods.Add(good);
                }
            }
            else
            {
                (_context.Simulation?.Economy ?? EconomyTuning.Default).StallGoods(goods);
            }

            _rows.Clear();
            // The food it sells, then what it buys in id order, then the rest it sells
            AddRows(goods, g => g.Role == StallRole.Sells && ItemCatalog.Is(g.Item, ItemCategory.Food));
            AddRows(goods, g => g.Role == StallRole.Buys);
            AddRows(goods, g => g.Role == StallRole.Sells && !ItemCatalog.Is(g.Item, ItemCategory.Food));
        }

        private void AddRows(List<StallGood> goods, System.Func<StallGood, bool> which)
        {
            var picked = new List<StallGood>();
            for (int i = 0; i < goods.Count; i++) if (which(goods[i])) picked.Add(goods[i]);
            picked.Sort((a, b) => a.Item.CompareTo(b.Item));
            var economy = _context.Simulation?.Economy ?? EconomyTuning.Default;
            for (int i = 0; i < picked.Count; i++)
            {
                // The range covers the opening price and the stall's own, so a price the player raised is never cut back
                int opening = economy.Terms(picked[i].Item).StallPrice;
                _rows.Add(new MerchantRow(picked[i].Item, picked[i].Role, picked[i].Price, MaxPriceFor(opening > picked[i].Price ? opening : picked[i].Price)));
            }
        }

        internal static int Clamp(int price, int maxPrice) => price < MinPrice ? MinPrice : price > maxPrice ? maxPrice : price;
    }
}
