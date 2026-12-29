using Simpiens.Simulation;
using static System.FormattableString;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>
    /// Summary data model for the Run Victory / Campaign Complete modal (Epic 12, D3.2, Q7).
    /// </summary>
    public sealed class VictoryModalModel
    {
        public string OutpostName { get; private set; } = string.Empty;
        public string SeedText { get; private set; } = string.Empty;
        public long DaysElapsed { get; private set; } = 1;
        public int FloorsCleared { get; private set; }
        public int BossesSlain { get; private set; }
        public int NamedSlain { get; private set; }
        public int MasterpiecesCrafted { get; private set; }
        public int LivingVeterans { get; private set; }
        public int FallenCount { get; private set; }
        public uint TotalSalvageRefundGold { get; private set; }
        public string TopVeteranSummary { get; private set; } = "None";
        public bool CanContinue => true;

        public void Refresh(DashboardContext context)
        {
            if (context == null) return;
            OutpostName = string.IsNullOrWhiteSpace(context.OutpostName) ? "Outpost" : context.OutpostName;
            var sim = context.Simulation;
            SeedText = Invariant($"Seed {sim?.Seed ?? 0UL}");
            DaysElapsed = DayClock.Day(context.Clock?.CurrentTick ?? 0);

            var stats = sim?.RunStats;
            FloorsCleared = stats?.FloorsCleared ?? 0;
            BossesSlain = stats?.BossesSlain ?? 0;
            NamedSlain = stats?.NamedCreaturesSlain ?? 0;
            MasterpiecesCrafted = stats?.MasterpiecesCrafted ?? (sim?.Workshops?.Masterpieces?.Count ?? 0);
            TotalSalvageRefundGold = stats?.TotalSalvageRefundGold ?? 0;

            var legends = new HallOfLegendsModel();
            legends.Refresh(context);
            LivingVeterans = legends.TotalVeterans;
            FallenCount = legends.TotalFallen;
            if (legends.Veterans.Count > 0)
            {
                var top = legends.Veterans[0];
                TopVeteranSummary = Invariant($"{top.Name} ({top.RoleText} · {top.BestSkillText} · {top.Kills} kills)");
            }
            else
            {
                TopVeteranSummary = "None";
            }
        }
    }
}
