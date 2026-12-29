using System.Collections.Generic;

namespace Simpiens.Simulation.Descent
{
    /// <summary>Why a crawler is descending to the next floor or staying behind (Epic 12, D1.3, Q3).</summary>
    public enum DescentRole : byte
    {
        GuildMember = 1,
        HiredArtisan = 2,
        Partner = 3,
        StoryFollower = 4,
        StaysBehind = 5,
    }

    /// <summary>One living resident evaluated for a floor relocation.</summary>
    public readonly struct DescentCandidate
    {
        public readonly EntityId CrawlerId;
        public readonly string GivenName;
        public readonly DescentRole Role;
        public readonly int StoryScore;
        public readonly string Reason;

        public DescentCandidate(EntityId crawlerId, string givenName, DescentRole role, int storyScore, string reason)
        {
            CrawlerId = crawlerId;
            GivenName = givenName ?? string.Empty;
            Role = role;
            StoryScore = storyScore;
            Reason = reason ?? string.Empty;
        }
    }

    /// <summary>Preview and execution blueprint for relocating from the current floor to the next (Epic 12, D1.3, Q2–Q4).</summary>
    public sealed class DescentPlan
    {
        public DescentPlan(
            int fromFloorIndex,
            int toFloorIndex,
            string toFloorId,
            string toFloorName,
            IReadOnlyList<DescentCandidate> descending,
            IReadOnlyList<DescentCandidate> staying,
            uint carriedTreasuryGold,
            uint openBountyRefundGold,
            uint salvageRefundGold,
            uint carriedLoanBalance,
            int carriedStockUnits,
            int carriedMasterpieces,
            int newArrivalsCount)
        {
            FromFloorIndex = fromFloorIndex;
            ToFloorIndex = toFloorIndex;
            ToFloorId = toFloorId;
            ToFloorName = toFloorName;
            Descending = descending;
            Staying = staying;
            CarriedTreasuryGold = carriedTreasuryGold;
            OpenBountyRefundGold = openBountyRefundGold;
            SalvageRefundGold = salvageRefundGold;
            CarriedLoanBalance = carriedLoanBalance;
            CarriedStockUnits = carriedStockUnits;
            CarriedMasterpieces = carriedMasterpieces;
            NewArrivalsCount = newArrivalsCount;
        }

        public int FromFloorIndex { get; }
        public int ToFloorIndex { get; }
        public string ToFloorId { get; }
        public string ToFloorName { get; }
        public IReadOnlyList<DescentCandidate> Descending { get; }
        public IReadOnlyList<DescentCandidate> Staying { get; }
        public uint CarriedTreasuryGold { get; }
        public uint OpenBountyRefundGold { get; }
        public uint SalvageRefundGold { get; }
        public uint CarriedLoanBalance { get; }
        public int CarriedStockUnits { get; }
        public int CarriedMasterpieces { get; }
        public int NewArrivalsCount { get; }

        public uint TotalArrivingTreasury => CarriedTreasuryGold + OpenBountyRefundGold + SalvageRefundGold;
    }
}
