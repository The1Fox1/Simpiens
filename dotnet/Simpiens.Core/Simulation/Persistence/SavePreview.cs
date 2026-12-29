using MemoryPack;
using Simpiens.Simulation.World;

namespace Simpiens.Simulation.Persistence
{
    /// <summary>
    /// Lightweight summary block embedded directly inside each format-19 <c>.simsave</c> file immediately after the
    /// 24-byte <see cref="SaveFile"/> header (Epic SHELL, SHL-1, D5). Lets the Save/Load browser and Title Screen
    /// <c>Continue</c> inspect every file without reading or deserializing the full <see cref="SessionSave"/> payload.
    /// </summary>
    [MemoryPackable]
    public sealed partial class SavePreview
    {
        public int FormatVersion { get; set; } = SessionSaveHeader.CurrentFormatVersion;
        public string SessionId { get; set; }
        public ulong Seed { get; set; }
        public long Tick { get; set; }
        public int Day { get; set; }
        public int Hour { get; set; }
        public string OutpostName { get; set; }
        public string SlotName { get; set; }
        public SaveSlotKind SlotKind { get; set; }
        public long SavedUtcTicks { get; set; }
        public uint TreasuryGold { get; set; }
        public uint LoanBalance { get; set; }
        public int LivingCrawlers { get; set; }
        public int GuildMembers { get; set; }
        public bool GateBreached { get; set; }
        public bool InArrears { get; set; }
        public int FloorIndex { get; set; } = 1;
        public string FloorId { get; set; }
        public bool RunVictory { get; set; }

        public static SavePreview From(SessionSave save)
        {
            var header = save?.Header;
            long tick = header?.Tick ?? 0;
            uint treasury = 0;
            bool inArrears = false;
            var stalls = save?.Economy?.Stalls;
            if (stalls != null && stalls.Length > 0)
            {
                treasury = stalls[0].TreasuryGold;
                inArrears = stalls[0].InArrears;
            }
            var flags = (WorldFlags)(save?.World?.Flags ?? 0UL);
            return new SavePreview
            {
                FormatVersion = header?.FormatVersion ?? SessionSaveHeader.CurrentFormatVersion,
                SessionId = header?.SessionId ?? string.Empty,
                Seed = header?.Seed ?? 0UL,
                Tick = tick,
                Day = (int)DayClock.Day(tick),
                Hour = DayClock.HourOfDay(tick),
                OutpostName = string.IsNullOrWhiteSpace(header?.OutpostName) ? "Outpost" : header.OutpostName,
                SlotName = header?.SlotName ?? string.Empty,
                SlotKind = header?.SlotKind ?? SaveSlotKind.Manual,
                SavedUtcTicks = header?.SavedUtcTicks ?? 0L,
                TreasuryGold = treasury,
                LoanBalance = save?.Economy?.CaravanLoanBalance ?? 0u,
                LivingCrawlers = save?.Crawlers?.Length ?? 0,
                GuildMembers = save?.Guild?.Members?.Length ?? 0,
                GateBreached = (flags & WorldFlags.GateBreached) != 0,
                InArrears = inArrears,
                FloorIndex = header != null && header.FloorIndex > 0 ? header.FloorIndex : 1,
                FloorId = header?.FloorId ?? string.Empty,
                RunVictory = (flags & WorldFlags.RunVictory) != 0,
            };
        }
    }
}
