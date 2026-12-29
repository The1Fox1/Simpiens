using System;
using System.Collections.Generic;
using Simpiens.Simulation;
using Simpiens.Simulation.Persistence;
using Simpiens.Diagnostics;
using ZLogger;

namespace Simpiens.Simulation.Economy
{
    /// <summary>
    /// Pure C# authoritative double-entry ledger implementing IEconomyLedger.
    /// Eliminates gold minting bugs by enforcing that only locked escrow can be refunded.
    /// </summary>
    public class EconomyLedger : IEconomyLedger
    {
        private readonly Dictionary<ushort, uint> _bountyEscrows = new Dictionary<ushort, uint>(32);

        // Observation counters (economy soak). Written only where gold already moves; never read by the simulation.
        private readonly Dictionary<string, uint> _faucetTotals = new Dictionary<string, uint>(8);
        private readonly Dictionary<string, uint> _sinkTotals = new Dictionary<string, uint>(8);
        private uint _purchases, _purchaseGold, _sales, _saleGold;
        private uint _escrowLockedGold, _escrowReleasedGold, _escrowRefundedGold;
        private uint _fees, _feeGold, _wages, _wageGold, _shares, _shareGold, _artisanWages, _artisanWageGold, _ownerProfits, _ownerProfitGold;
        private uint _businessPurchaseGold, _businessArtisanWageGold;

        public uint BusinessPurchaseGold => _businessPurchaseGold;
        public uint BusinessArtisanWageGold => _businessArtisanWageGold;

        public EconomyFlowTotals Flows => new EconomyFlowTotals(
            _purchases, _purchaseGold, _sales, _saleGold, _escrowLockedGold, _escrowReleasedGold, _escrowRefundedGold,
            _fees, _feeGold, _wages, _wageGold, _shares, _shareGold, _artisanWages, _artisanWageGold, _ownerProfits, _ownerProfitGold);

        public uint GetFaucetTotal(string faucetName) =>
            faucetName != null && _faucetTotals.TryGetValue(faucetName, out var total) ? total : 0u;

        public uint GetSinkTotal(string sinkName) =>
            sinkName != null && _sinkTotals.TryGetValue(sinkName, out var total) ? total : 0u;

        public uint TotalEscrowGold { get; private set; }

        /// <summary>
        /// Gold lying in piles on the ground (Epic 10 Part 3, K5.4b: a body's purse), held by the ledger as escrow is, so
        /// conservation counts it. Not saved: a load derives it from the piles (<see cref="RestoreGroundGold"/>).
        /// </summary>
        public uint TotalGroundGold { get; private set; }

        /// <summary>The sink gold on the ground leaves by when its pile fades (K5.4b).</summary>
        public const string GroundFadeSinkName = "GoldFadedOnTheGround";

        /// <summary>The faucet and sink for the emergency caravan loan (Epic SHELL, SHL-1, D2).</summary>
        public const string CaravanLoanFaucetName = "CaravanLoan";
        public const string LoanRepaymentSinkName = "LoanRepayment";

        /// <summary>A purse put down in a pile (a body's): it leaves the purses and lies on the ground, still in circulation.</summary>
        public void DropToGround(uint amount) => TotalGroundGold += amount;

        /// <summary>Gold picked up from a pile into a purse: back in the purses.</summary>
        public void TakeFromGround(uint amount) => TotalGroundGold -= amount < TotalGroundGold ? amount : TotalGroundGold;

        /// <summary>Gold faded with its pile: it leaves the economy (<see cref="GroundFadeSinkName"/>).</summary>
        public void FadeFromGround(uint amount)
        {
            uint faded = amount < TotalGroundGold ? amount : TotalGroundGold;
            TotalGroundGold -= faded;
            RecordSink(faded, GroundFadeSinkName);
        }

        /// <summary>After a load, the gold the restored piles hold (derived, as the piles are the truth).</summary>
        public void RestoreGroundGold(uint amount) => TotalGroundGold = amount;
        public uint TotalFaucetedGold { get; private set; }
        public uint TotalSinkedGold { get; private set; }

        public bool HasEscrow(ushort bountyId)
        {
            return _bountyEscrows.ContainsKey(bountyId);
        }

        public uint GetEscrowAmount(ushort bountyId)
        {
            return _bountyEscrows.TryGetValue(bountyId, out var amount) ? amount : 0;
        }

        public bool TryLockEscrow(EntityId stallId, ushort bountyId, uint amount, ref TradeStallData stall)
        {
            if (stall.TreasuryGold < amount)
            {
                SimLog.Economy.ZLogDebug($"Ledger: escrow lock for bounty #{bountyId} refused ({amount}g > treasury {stall.TreasuryGold}g)");
                return false;
            }

            stall = stall.WithTreasury(stall.TreasuryGold - amount);
            _bountyEscrows[bountyId] = amount;
            TotalEscrowGold += amount;
            _escrowLockedGold += amount;
            SimLog.Economy.ZLogDebug($"Ledger: locked {amount}g escrow for bounty #{bountyId} from {SimLog.Agent(stallId)} (total escrow {TotalEscrowGold}g)");
            return true;
        }

        public bool TryReleaseEscrowToClaimant(ushort bountyId, EntityId claimantId, IAgentRegistry agentRegistry, out uint releasedAmount)
        {
            if (_bountyEscrows.TryGetValue(bountyId, out releasedAmount) && releasedAmount > 0)
            {
                _bountyEscrows.Remove(bountyId);
                TotalEscrowGold -= releasedAmount;
                _escrowReleasedGold += releasedAmount;
                SimLog.Economy.ZLogDebug($"Ledger: released {releasedAmount}g escrow of bounty #{bountyId} to {SimLog.Agent(claimantId)}");

                if (agentRegistry != null && agentRegistry.TryGetAgent(claimantId, out var agent))
                {
                    agent.Inventory?.AddGold((int)releasedAmount);
                }

                return true;
            }

            releasedAmount = 0;
            return false;
        }

        /// <summary>
        /// Releases a bounty's escrow in shares (Epic 10 Part 3, K6.1: a hunt's reward, by damage dealt): each claimant found is
        /// paid its share; the shares must add up to the escrow. False, paying nothing, when they don't or there is none.
        /// </summary>
        public bool TryReleaseEscrowSplit(ushort bountyId, ReadOnlySpan<EntityId> claimants, ReadOnlySpan<uint> shares, IAgentRegistry agentRegistry)
        {
            if (!_bountyEscrows.TryGetValue(bountyId, out uint escrow) || escrow == 0 || claimants.Length != shares.Length) return false;
            uint total = 0;
            for (int i = 0; i < shares.Length; i++) total += shares[i];
            if (total != escrow) return false;
            _bountyEscrows.Remove(bountyId);
            TotalEscrowGold -= escrow;
            _escrowReleasedGold += escrow;
            for (int i = 0; i < claimants.Length; i++)
            {
                if (agentRegistry != null && agentRegistry.TryGetAgent(claimants[i], out var agent)) agent.Inventory?.AddGold((int)shares[i]);
                SimLog.Economy.ZLogDebug($"Ledger: released {shares[i]}g of bounty #{bountyId}'s escrow to {SimLog.Agent(claimants[i])}");
            }
            return true;
        }

        public bool TryRefundEscrow(ushort bountyId, EntityId stallId, ref TradeStallData stall, out uint refundedAmount)
        {
            if (_bountyEscrows.TryGetValue(bountyId, out refundedAmount) && refundedAmount > 0)
            {
                _bountyEscrows.Remove(bountyId);
                TotalEscrowGold -= refundedAmount;
                _escrowRefundedGold += refundedAmount;

                stall = stall.WithTreasury(stall.TreasuryGold + refundedAmount);
                SimLog.Economy.ZLogDebug($"Ledger: refunded {refundedAmount}g escrow of bounty #{bountyId} to {SimLog.Agent(stallId)}");
                return true;
            }

            refundedAmount = 0;
            return false;
        }

        public bool TryExecuteStallPurchase(EntityId stallId, ref TradeStallData stall, EntityId buyerAgentId, IAgentRegistry agentRegistry, uint totalCost)
        {
            if (agentRegistry == null || !agentRegistry.TryGetAgent(buyerAgentId, out var agent))
            {
                return false;
            }
            return TryExecuteStallPurchase(stallId, ref stall, agent.Inventory, totalCost);
        }

        public bool TryExecuteStallPurchase(EntityId stallId, ref TradeStallData stall, Simpiens.Cognition.Inventory.AgentInventory buyer, uint totalCost)
        {
            if (buyer == null || buyer.Gold < totalCost)
            {
                return false;
            }

            buyer.Gold -= (int)totalCost;
            stall = stall.WithTreasury(stall.TreasuryGold + totalCost);
            _purchases++;
            _purchaseGold += totalCost;
            if (Simpiens.Simulation.Places.BusinessService.IsBusinessAccount(stallId))
                _businessPurchaseGold += totalCost;
            return true;
        }

        public bool TryExecuteStallSale(EntityId stallId, ref TradeStallData stall, EntityId sellerAgentId, IAgentRegistry agentRegistry, uint totalPayout)
        {
            if (stall.TreasuryGold < totalPayout)
            {
                return false;
            }

            if (agentRegistry == null || !agentRegistry.TryGetAgent(sellerAgentId, out var agent))
            {
                return false;
            }
            return TryExecuteStallSale(stallId, ref stall, agent.Inventory, totalPayout);
        }

        public bool TryExecuteStallSale(EntityId stallId, ref TradeStallData stall, Simpiens.Cognition.Inventory.AgentInventory seller, uint totalPayout)
        {
            if (seller == null || stall.TreasuryGold < totalPayout)
            {
                return false;
            }

            stall = stall.WithTreasury(stall.TreasuryGold - totalPayout);
            seller.AddGold((int)totalPayout);
            _sales++;
            _saleGold += totalPayout;
            return true;
        }

        public bool TryPayFromStall(EntityId stallId, ref TradeStallData stall, Simpiens.Cognition.Inventory.AgentInventory payee, uint amount, StallPayment kind)
        {
            if (payee == null || stall.TreasuryGold < amount) return false;
            stall = stall.WithTreasury(stall.TreasuryGold - amount);
            payee.AddGold((int)amount);
            if (kind == StallPayment.GuildFee)
            {
                _fees++;
                _feeGold += amount;
            }
            else if (kind == StallPayment.GuildShare)
            {
                _shares++;
                _shareGold += amount;
            }
            else if (kind == StallPayment.ArtisanWage)
            {
                _artisanWages++;
                _artisanWageGold += amount;
                if (Simpiens.Simulation.Places.BusinessService.IsBusinessAccount(stallId))
                    _businessArtisanWageGold += amount;
            }
            else if (kind == StallPayment.OwnerProfit)
            {
                _ownerProfits++;
                _ownerProfitGold += amount;
            }
            else // a guild wage; a sponsorship is counted with it (no new tally in the ledger's save)
            {
                _wages++;
                _wageGold += amount;
            }
            return true;
        }

        public bool TryTransferBetweenAgents(Simpiens.Cognition.Inventory.AgentInventory from, Simpiens.Cognition.Inventory.AgentInventory to, uint amount)
        {
            if (from == null || to == null || ReferenceEquals(from, to) || amount == 0 || from.Gold < amount) return false;
            from.Gold -= (int)amount;
            to.AddGold((int)amount);
            return true;
        }

        public void RecordFaucet(uint amount, string faucetName)
        {
            TotalFaucetedGold += amount;
            AddNamed(_faucetTotals, faucetName, amount);
            SimLog.Economy.ZLogDebug($"Ledger: faucet {faucetName} +{amount}g (total fauceted {TotalFaucetedGold}g)");
        }

        public void RecordSink(uint amount, string sinkName)
        {
            TotalSinkedGold += amount;
            AddNamed(_sinkTotals, sinkName, amount);
            SimLog.Economy.ZLogDebug($"Ledger: sink {sinkName} -{amount}g (total sunk {TotalSinkedGold}g)");
        }

        public void Reset()
        {
            _bountyEscrows.Clear();
            TotalEscrowGold = 0;
            TotalGroundGold = 0;
            TotalFaucetedGold = 0;
            TotalSinkedGold = 0;
            _faucetTotals.Clear();
            _sinkTotals.Clear();
            _purchases = _purchaseGold = _sales = _saleGold = 0;
            _escrowLockedGold = _escrowReleasedGold = _escrowRefundedGold = 0;
            _fees = _feeGold = _wages = _wageGold = _shares = _shareGold = _artisanWages = _artisanWageGold = _ownerProfits = _ownerProfitGold = 0;
            _businessPurchaseGold = _businessArtisanWageGold = 0;
        }

        public void CaptureTo(LedgerSave save)
        {
            if (save == null) throw new ArgumentNullException(nameof(save));

            save.Totals = new LedgerTotals
            {
                Escrow = TotalEscrowGold,
                Fauceted = TotalFaucetedGold,
                Sunk = TotalSinkedGold,
                Purchases = _purchases,
                PurchaseGold = _purchaseGold,
                Sales = _sales,
                SaleGold = _saleGold,
                EscrowLocked = _escrowLockedGold,
                EscrowReleased = _escrowReleasedGold,
                EscrowRefunded = _escrowRefundedGold,
                Fees = _fees,
                FeeGold = _feeGold,
                Wages = _wages,
                WageGold = _wageGold,
                Shares = _shares,
                ShareGold = _shareGold,
                ArtisanWages = _artisanWages,
                ArtisanWageGold = _artisanWageGold,
                OwnerProfits = _ownerProfits,
                OwnerProfitGold = _ownerProfitGold
            };

            var escrows = new EscrowRecord[_bountyEscrows.Count];
            int n = 0;
            foreach (var kvp in _bountyEscrows) escrows[n++] = new EscrowRecord(kvp.Key, kvp.Value);
            Array.Sort(escrows, (a, b) => a.BountyId.CompareTo(b.BountyId));
            save.Escrows = escrows;

            CaptureNamed(_faucetTotals, out var faucetNames, out var faucetTotals);
            save.FaucetNames = faucetNames;
            save.FaucetTotals = faucetTotals;
            CaptureNamed(_sinkTotals, out var sinkNames, out var sinkTotals);
            save.SinkNames = sinkNames;
            save.SinkTotals = sinkTotals;
        }

        public void RestoreFrom(LedgerSave save)
        {
            if (save == null) throw new ArgumentNullException(nameof(save));

            Reset();
            var t = save.Totals;
            TotalEscrowGold = t.Escrow;
            TotalFaucetedGold = t.Fauceted;
            TotalSinkedGold = t.Sunk;
            _purchases = t.Purchases;
            _purchaseGold = t.PurchaseGold;
            _sales = t.Sales;
            _saleGold = t.SaleGold;
            _escrowLockedGold = t.EscrowLocked;
            _escrowReleasedGold = t.EscrowReleased;
            _escrowRefundedGold = t.EscrowRefunded;
            _fees = t.Fees;
            _feeGold = t.FeeGold;
            _wages = t.Wages;
            _wageGold = t.WageGold;
            _shares = t.Shares;
            _shareGold = t.ShareGold;
            _artisanWages = t.ArtisanWages;
            _artisanWageGold = t.ArtisanWageGold;
            _ownerProfits = t.OwnerProfits;
            _ownerProfitGold = t.OwnerProfitGold;

            if (save.Escrows != null)
            {
                for (int i = 0; i < save.Escrows.Length; i++) _bountyEscrows[save.Escrows[i].BountyId] = save.Escrows[i].Amount;
            }
            RestoreNamed(_faucetTotals, save.FaucetNames, save.FaucetTotals);
            RestoreNamed(_sinkTotals, save.SinkNames, save.SinkTotals);
        }

        private static void RestoreNamed(Dictionary<string, uint> totals, string[] names, uint[] amounts)
        {
            if (names == null || amounts == null) return;
            for (int i = 0; i < names.Length && i < amounts.Length; i++) totals[names[i] ?? string.Empty] = amounts[i];
        }

        private static void CaptureNamed(Dictionary<string, uint> totals, out string[] names, out uint[] amounts)
        {
            names = new string[totals.Count];
            int n = 0;
            foreach (var kvp in totals) names[n++] = kvp.Key;
            Array.Sort(names, StringComparer.Ordinal);
            amounts = new uint[names.Length];
            for (int i = 0; i < names.Length; i++) amounts[i] = totals[names[i]];
        }

        private static void AddNamed(Dictionary<string, uint> totals, string name, uint amount)
        {
            string key = name ?? string.Empty;
            totals.TryGetValue(key, out var current);
            totals[key] = current + amount;
        }

        public bool ValidateConservation(uint currentTotalStallGold, uint currentTotalAgentGold, out int discrepancy) =>
            ValidateConservation(currentTotalStallGold, currentTotalAgentGold, 0, out discrepancy);

        public bool ValidateConservation(uint currentTotalStallGold, uint currentTotalAgentGold, uint currentTotalTillGold, out int discrepancy)
        {
            uint actualTotal = currentTotalStallGold + currentTotalAgentGold + currentTotalTillGold + TotalEscrowGold + TotalGroundGold;
            long expectedTotal = (long)TotalFaucetedGold - (long)TotalSinkedGold;
            discrepancy = (int)(actualTotal - expectedTotal);
            if (discrepancy != 0)
            {
                SimLog.Economy.ZLogError($"Ledger conservation violated by {discrepancy}g: stalls {currentTotalStallGold} + agents {currentTotalAgentGold} + tills {currentTotalTillGold} + escrow {TotalEscrowGold} + ground {TotalGroundGold} != faucets {TotalFaucetedGold} - sinks {TotalSinkedGold}");
            }
            return discrepancy == 0;
        }
    }
}
