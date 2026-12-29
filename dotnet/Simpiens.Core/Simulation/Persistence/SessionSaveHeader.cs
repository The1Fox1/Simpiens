using MemoryPack;

namespace Simpiens.Simulation.Persistence
{
    /// <summary>Which kind of slot wrote a save file (Epic SHELL, SHL-1, D5).</summary>
    public enum SaveSlotKind : byte
    {
        Manual = 0,
        Quick = 1,
        Auto = 2,
    }

    /// <summary>
    /// The first block of a session save: what the save is, and whether this build can load it. A load refuses a
    /// save whose format version, session or map fingerprint differs; saves are not migrated (Milestone 1).
    /// The seed, the tick and the id allocator's counter are all a save needs to resume randomness and entity ids,
    /// because <see cref="SimRandom"/> keeps no stream state.
    /// </summary>
    [MemoryPackable]
    public sealed partial class SessionSaveHeader
    {
        /// <summary>Bumped whenever a saved type's layout changes: unmanaged records are saved as memory copies.</summary>
        public const int CurrentFormatVersion = 20; // 20: Multi-floor metadata (FloorIndex, FloorId, MapBaseEntityIdCounter), RunStatsSave & WorldFlags.RunVictory (Epic 12, D1.2); 19: Emergency caravan loan state in EconomySave + SavePreview container header & outpost/slot metadata (Epic SHELL, SHL-1); 18: TradeStallData.GoodsCapacity 32 -> 48 for L5 personal goods (Epic LIFE-2 plan 2; CrawlerLife stays 512B, AffinityRecord stays 12B); 17: the decor in place (Epic PLACES plan 4, E.5, D1, D6); 16: the businesses' block, and an artisan contract's employer (Epic PLACES plan 3, B.1, S.1; the epic's one raise); 15: a crawler's life record, 512 bytes (Epic LIFE-1, L0.8; the life core's one raise); 2: drifters (Epic 10 G1); 3: health, danger tallies and the stall's glowstone (Epic 10 G2); 4: worn gear, the stall's gear (Epic 10 G3); 5: three equipment slots (item system I4); 6: the stall's goods table (item system I5); 7: looks, given names and the departed (Epic UI-Beta B1); 8: memberships only in the groups' block, several per crawler (Epic 10 G4.3); 9: the expedition and its party, a group's parent, the ledger's shares, guild deliveries (Epic 10 G5.3); 10: the stations (Epic 10 Part 2, W0.5); 11: equipment by the slot table, a record for each of 16 slot ids (Epic 10 Part 3, K1.1; the PR's one raise); 12: a crawler's traits record, 256 bytes (Epic 11, S0.4; plan 1's one raise); 13: a creature's name, rank and foe, a hunt's quarry (Epic 11, S7.1; plan 3's one raise); 14: an item instance's masterpiece mark in place of its item id, and the masterpieces' records (Epic 11, S8.1; plan 4's one raise)

        public int FormatVersion { get; set; } = CurrentFormatVersion;
        public string BuildVersion { get; set; }
        public string SessionId { get; set; }
        public ulong MapFingerprint { get; set; }
        public ulong Seed { get; set; }
        public long Tick { get; set; }
        public long EntityIdCounter { get; set; }

        /// <summary>Player-chosen outpost name, slot metadata, and wall-clock write time (0 on deterministic in-memory captures).</summary>
        public string OutpostName { get; set; }
        public string SlotName { get; set; }
        public SaveSlotKind SlotKind { get; set; }
        public long SavedUtcTicks { get; set; }

        /// <summary>Active megadungeon floor and base id allocator counter before that floor's static entities spawned (Epic 12, D1.2).</summary>
        public int FloorIndex { get; set; } = 1;
        public string FloorId { get; set; }
        public long MapBaseEntityIdCounter { get; set; }
    }
}
