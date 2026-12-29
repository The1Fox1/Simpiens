using MemoryPack;
using Simpiens.Simulation.Creatures;

namespace Simpiens.Simulation.Persistence
{
    /// <summary>Notable campaign milestone recorded in <see cref="RunStatsSave"/> (Epic 12, D1.2).</summary>
    public enum FloorMilestoneKind : byte
    {
        None = 0,
        FloorArrived = 1,
        BossSlain = 2,
        GateBreached = 3,
        Descended = 4,
        Victory = 5,
    }

    [MemoryPackable]
    public sealed partial class SlainLegendRecord
    {
        public string Name { get; set; }
        public CreatureKind Kind { get; set; }
        public byte Rank { get; set; }
        public bool IsBoss { get; set; }
        public EntityId SlayerId { get; set; }
        public string SlayerName { get; set; }
        public int FloorIndex { get; set; }
        public uint Tick { get; set; }
    }

    [MemoryPackable]
    public sealed partial class FloorMilestoneRecord
    {
        public int FloorIndex { get; set; }
        public FloorMilestoneKind Kind { get; set; }
        public uint Tick { get; set; }
        public string Detail { get; set; }
    }

    /// <summary>Lifetime run statistics and Hall of Legends records persisted in format-20 saves (Epic 12, D1.2, Q7).</summary>
    [MemoryPackable]
    public sealed partial class RunStatsSave
    {
        public int FloorsCleared { get; set; }
        public int BossesSlain { get; set; }
        public int NamedCreaturesSlain { get; set; }
        public int MasterpiecesCrafted { get; set; }
        public uint Floor1BreachedTick { get; set; }
        public uint DescendedTick { get; set; }
        public uint VictoryTick { get; set; }
        public uint TotalSalvageRefundGold { get; set; }
        public SlainLegendRecord[] SlainLegends { get; set; }
        public FloorMilestoneRecord[] Milestones { get; set; }
    }
}
