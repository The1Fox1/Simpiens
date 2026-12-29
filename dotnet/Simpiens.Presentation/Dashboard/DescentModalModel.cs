using System;
using System.Collections.Generic;
using Simpiens.Core.Session;
using Simpiens.Intervention;
using Simpiens.Simulation;
using Simpiens.Simulation.Descent;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>
    /// Preview and confirmation model for the one-way Descent Packing modal (Epic 12, D3.2, Q2-Q4).
    /// Reads <see cref="SessionHost.TryBuildDescentPlan"/>; confirms strictly via typed commands.
    /// </summary>
    public sealed class DescentModalModel
    {
        private readonly List<DescentCandidate> _descending = new List<DescentCandidate>(16);

        public bool CanDescend { get; private set; }
        public string Refusal { get; private set; } = string.Empty;
        public int FromFloorIndex { get; private set; } = 1;
        public int ToFloorIndex { get; private set; } = 2;
        public string ToFloorName { get; private set; } = string.Empty;
        public string CalendarText { get; private set; } = string.Empty;

        public IReadOnlyList<DescentCandidate> Descending => _descending;
        public int GuildCount { get; private set; }
        public int ArtisanCount { get; private set; }
        public int PartnerCount { get; private set; }
        public int StoryFollowerCount { get; private set; }
        public int StayingCount { get; private set; }

        public uint CarriedTreasuryGold { get; private set; }
        public uint OpenBountyRefundGold { get; private set; }
        public uint SalvageRefundGold { get; private set; }
        public uint TotalArrivingTreasury { get; private set; }
        public uint CarriedLoanBalance { get; private set; }
        public int CarriedStockUnits { get; private set; }
        public int CarriedMasterpieces { get; private set; }
        public int NewArrivalsCount { get; private set; }

        public string WarningText =>
            $"One-way descent: you cannot return to Floor {FromFloorIndex}. Map, fog, bounties, buildings, stations, and decor reset (50% gold salvage refunded).";

        public void Refresh(SessionHost host, ISimulationClock clock = null)
        {
            _descending.Clear();
            GuildCount = 0;
            ArtisanCount = 0;
            PartnerCount = 0;
            StoryFollowerCount = 0;
            StayingCount = 0;
            CarriedTreasuryGold = 0;
            OpenBountyRefundGold = 0;
            SalvageRefundGold = 0;
            TotalArrivingTreasury = 0;
            CarriedLoanBalance = 0;
            CarriedStockUnits = 0;
            CarriedMasterpieces = 0;
            NewArrivalsCount = 0;
            CalendarText = OutpostClock.Text(clock?.CurrentTick ?? 0);

            if (host == null)
            {
                CanDescend = false;
                Refusal = "No active outpost host.";
                return;
            }

            FromFloorIndex = host.CurrentFloorIndex;
            if (!host.TryBuildDescentPlan(out var plan, out string refusal))
            {
                CanDescend = false;
                Refusal = refusal ?? "Cannot descend right now.";
                ToFloorIndex = FromFloorIndex + 1;
                ToFloorName = string.Empty;
                return;
            }

            CanDescend = true;
            Refusal = string.Empty;
            FromFloorIndex = plan.FromFloorIndex;
            ToFloorIndex = plan.ToFloorIndex;
            ToFloorName = plan.ToFloorName ?? $"Floor {plan.ToFloorIndex}";
            StayingCount = plan.Staying.Count;
            CarriedTreasuryGold = plan.CarriedTreasuryGold;
            OpenBountyRefundGold = plan.OpenBountyRefundGold;
            SalvageRefundGold = plan.SalvageRefundGold;
            TotalArrivingTreasury = plan.TotalArrivingTreasury;
            CarriedLoanBalance = plan.CarriedLoanBalance;
            CarriedStockUnits = plan.CarriedStockUnits;
            CarriedMasterpieces = plan.CarriedMasterpieces;
            NewArrivalsCount = plan.NewArrivalsCount;

            for (int i = 0; i < plan.Descending.Count; i++)
            {
                var c = plan.Descending[i];
                _descending.Add(c);
                switch (c.Role)
                {
                    case DescentRole.GuildMember: GuildCount++; break;
                    case DescentRole.HiredArtisan: ArtisanCount++; break;
                    case DescentRole.Partner: PartnerCount++; break;
                    case DescentRole.StoryFollower: StoryFollowerCount++; break;
                }
            }
        }

        public static string RoleLabel(DescentRole role) => role switch
        {
            DescentRole.GuildMember => "Guild",
            DescentRole.HiredArtisan => "Artisan",
            DescentRole.Partner => "Partner",
            DescentRole.StoryFollower => "Follower",
            _ => "Stays",
        };

        /// <summary>
        /// Queues the authoritative one-way descent command and resumes the clock if paused so relocation executes on the next tick.
        /// </summary>
        public bool ConfirmDescent(DashboardContext context)
        {
            if (context?.Intervention == null) return false;
            if (context.Host != null && !context.Host.CanDescend(out _, out _)) return false;
            context.Intervention.QueueInfluence(InfluenceEvent.CreateDescend("Player"));
            if (context.Clock != null && context.Clock.TimeMultiplier <= 0f)
                context.HostCommands?.Enqueue(HostCommand.Resume);
            return true;
        }
    }
}
