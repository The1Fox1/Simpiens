using System;
using System.Collections.Generic;
using Simpiens.Simulation;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Descent;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.People;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.Workshops;
using Simpiens.Simulation.World;
using static System.FormattableString;

namespace Simpiens.Presentation.Dashboard
{
    public enum LegendsTab : byte
    {
        Veterans = 0,
        Masterpieces = 1,
        SlainFoes = 2,
        Fallen = 3,
        Milestones = 4,
    }

    public readonly struct VeteranLegendRow
    {
        public readonly EntityId Id;
        public readonly string Name;
        public readonly string RoleText;
        public readonly string BestSkillText;
        public readonly int BestSkillLevel;
        public readonly int Kills;
        public readonly int Scars;
        public readonly bool HasEpithet;
        public readonly string StandingText;

        public VeteranLegendRow(EntityId id, string name, string roleText, string bestSkillText, int bestSkillLevel,
            int kills, int scars, bool hasEpithet, string standingText)
        {
            Id = id;
            Name = name;
            RoleText = roleText;
            BestSkillText = bestSkillText;
            BestSkillLevel = bestSkillLevel;
            Kills = kills;
            Scars = scars;
            HasEpithet = hasEpithet;
            StandingText = standingText;
        }
    }

    public readonly struct MasterpieceLegendRow
    {
        public readonly ushort Id;
        public readonly string Title;
        public readonly string ItemName;
        public readonly string MakerName;
        public readonly string LocationText;
        public readonly int Kills;

        public MasterpieceLegendRow(ushort id, string title, string itemName, string makerName, string locationText, int kills)
        {
            Id = id;
            Title = title;
            ItemName = itemName;
            MakerName = makerName;
            LocationText = locationText;
            Kills = kills;
        }
    }

    public readonly struct SlainLegendRow
    {
        public readonly string Name;
        public readonly string KindTag;
        public readonly string SlayerName;
        public readonly int FloorIndex;
        public readonly long Day;

        public SlainLegendRow(string name, string kindTag, string slayerName, int floorIndex, long day)
        {
            Name = name;
            KindTag = kindTag;
            SlayerName = slayerName;
            FloorIndex = floorIndex;
            Day = day;
        }
    }

    public readonly struct FallenLegendRow
    {
        public readonly string Name;
        public readonly string CauseText;
        public readonly long Day;

        public FallenLegendRow(string name, string causeText, long day)
        {
            Name = name;
            CauseText = causeText;
            Day = day;
        }
    }

    public readonly struct MilestoneLegendRow
    {
        public readonly string Title;
        public readonly string Detail;
        public readonly int FloorIndex;
        public readonly long Day;

        public MilestoneLegendRow(string title, string detail, int floorIndex, long day)
        {
            Title = title;
            Detail = detail;
            FloorIndex = floorIndex;
            Day = day;
        }
    }

    /// <summary>
    /// Engine-free aggregation model for the 5-tab Hall of Legends window (Epic 12, D3.2, Q7).
    /// Refreshed lazily on open or tab switch; zero steady-frame allocations.
    /// </summary>
    public sealed class HallOfLegendsModel
    {
        private readonly List<VeteranLegendRow> _veterans = new List<VeteranLegendRow>(24);
        private readonly List<MasterpieceLegendRow> _masterpieces = new List<MasterpieceLegendRow>(16);
        private readonly List<SlainLegendRow> _slainFoes = new List<SlainLegendRow>(16);
        private readonly List<FallenLegendRow> _fallen = new List<FallenLegendRow>(16);
        private readonly List<MilestoneLegendRow> _milestones = new List<MilestoneLegendRow>(16);
        private readonly Dictionary<ushort, string> _carriedBy = new Dictionary<ushort, string>(16);

        public LegendsTab ActiveTab { get; set; } = LegendsTab.Veterans;
        public string OutpostName { get; private set; } = string.Empty;
        public string CurrentFloorLabel { get; private set; } = "Floor 1";
        public string DaysElapsedText { get; private set; } = "Day 1";
        public int FloorsCleared { get; private set; }
        public int TotalVeterans => _veterans.Count;
        public int TotalMasterpieces => _masterpieces.Count;
        public int TotalSlainFoes => _slainFoes.Count;
        public int TotalFallen => _fallen.Count;

        public IReadOnlyList<VeteranLegendRow> Veterans => _veterans;
        public IReadOnlyList<MasterpieceLegendRow> Masterpieces => _masterpieces;
        public IReadOnlyList<SlainLegendRow> SlainFoes => _slainFoes;
        public IReadOnlyList<FallenLegendRow> Fallen => _fallen;
        public IReadOnlyList<MilestoneLegendRow> Milestones => _milestones;

        public void Refresh(DashboardContext context)
        {
            _veterans.Clear();
            _masterpieces.Clear();
            _slainFoes.Clear();
            _fallen.Clear();
            _milestones.Clear();
            _carriedBy.Clear();

            if (context == null) return;

            OutpostName = string.IsNullOrWhiteSpace(context.OutpostName) ? "Outpost" : context.OutpostName;
            int floorIndex = context.Host?.CurrentFloorIndex ?? context.Simulation?.FloorIndex ?? 1;
            CurrentFloorLabel = FloorCatalog.TryGetByIndex(floorIndex, out var floor)
                ? floor.DisplayName.Replace(": ", " · ", StringComparison.Ordinal)
                : Invariant($"Floor {floorIndex}");
            long nowTick = context.Clock?.CurrentTick ?? 0;
            DaysElapsedText = Invariant($"Day {DayClock.Day(nowTick)}");

            var sim = context.Simulation;
            FloorsCleared = sim?.RunStats?.FloorsCleared ?? 0;

            BuildVeteransAndLocations(context);
            BuildMasterpieces(context);
            BuildSlainFoes(sim?.RunStats);
            BuildFallen(context);
            BuildMilestones(sim?.RunStats);
        }

        private void BuildVeteransAndLocations(DashboardContext context)
        {
            var entities = context.Registry?.ActiveEntities;
            if (entities == null) return;
            var sim = context.Simulation;

            for (int i = 0; i < entities.Count; i++)
            {
                var entity = entities[i];
                var agent = entity?.Agent;
                if (agent == null || agent.HasLeft || agent.IsDrifter) continue;

                // Track masterpiece ownership while scanning residents
                var inv = agent.Inventory;
                if (inv != null)
                {
                    string ownerName = context.FriendlyName(agent.AgentId, agent.GivenName ?? entity.Name);
                    for (int s = 0; s < inv.Capacity; s++)
                    {
                        var item = inv.GetSlot(s);
                        if (!item.IsEmpty && item.Masterpiece > 0) _carriedBy[item.Masterpiece] = ownerName;
                    }
                    var slots = EquipmentSlots.All;
                    for (int s = 0; s < slots.Count; s++)
                    {
                        var equipped = inv.GetEquipped(slots[s].Id);
                        if (!equipped.IsEmpty && equipped.Masterpiece > 0) _carriedBy[equipped.Masterpiece] = ownerName;
                    }
                }

                var (bestSkill, bestLevel) = SkillTexts.BestSkill(agent.Skills);

                string name = context.LegendName(agent.AgentId, entity.Name);
                string calling = agent.Traits.Calling != Calling.None ? CallingTable.NameOf(agent.Traits.Calling) : "Resident";
                string bestText = bestLevel > 0 && bestSkill != Skill.None
                    ? Invariant($"{SkillTable.NameOf(bestSkill)} {bestLevel}")
                    : "Untrained";
                int kills = agent.Traits.Count(Deed.CreatureSlain);
                int scars = agent.Traits.ScarCount;
                bool hasEpithet = agent.Traits.Epithet != Epithet.None;
                string standing = sim?.Guild?.IsMember(agent.AgentId) == true ? "Guild"
                    : sim?.Workshops?.IsArtisan(agent.AgentId) == true ? "Artisan"
                    : "Resident";

                _veterans.Add(new VeteranLegendRow(agent.AgentId, name, calling, bestText, bestLevel, kills, scars, hasEpithet, standing));
            }

            _veterans.Sort((a, b) =>
            {
                int cmp = b.Kills.CompareTo(a.Kills);
                if (cmp != 0) return cmp;
                cmp = b.BestSkillLevel.CompareTo(a.BestSkillLevel);
                if (cmp != 0) return cmp;
                cmp = b.HasEpithet.CompareTo(a.HasEpithet);
                if (cmp != 0) return cmp;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
        }

        private void BuildMasterpieces(DashboardContext context)
        {
            var records = context.Simulation?.Workshops?.Masterpieces;
            if (records == null || records.Count == 0) return;

            for (int i = records.Count - 1; i >= 0; i--)
            {
                var rec = records[i];
                string title = MasterpieceTexts.NameOf(context, rec.Id);
                string itemName = ItemTexts.Of(rec.Item).MerchantName;
                string makerName = context.GivenNameOf(rec.Maker);
                string location;
                if (_carriedBy.TryGetValue(rec.Id, out string owner))
                    location = $"Carried by {owner}";
                else if (rec.Place == MasterpiecePlace.Shelf)
                    location = "Stall stock";
                else if (rec.Place == MasterpiecePlace.Held)
                    location = "Held at workshop";
                else
                    location = "Lost or carried elsewhere";

                _masterpieces.Add(new MasterpieceLegendRow(rec.Id, title, itemName, makerName, location, rec.Kills));
            }
        }

        private void BuildSlainFoes(RunStatsTracker stats)
        {
            if (stats == null) return;
            var slain = stats.SlainLegends;
            for (int i = slain.Count - 1; i >= 0; i--)
            {
                var s = slain[i];
                string tag = s.IsBoss ? "Boss" : s.Rank > 0 ? Invariant($"Nemesis R{s.Rank}") : CreatureCatalog.NameOf(s.Kind);
                long day = DayClock.Day(s.Tick);
                _slainFoes.Add(new SlainLegendRow(s.Name, tag, s.SlayerName, s.FloorIndex, day));
            }
        }

        private void BuildFallen(DashboardContext context)
        {
            var departed = context.Departed?.Departed;
            if (departed == null) return;
            for (int i = departed.Count - 1; i >= 0; i--)
            {
                var d = departed[i];
                if (!d.Died) continue;
                string name = string.IsNullOrWhiteSpace(d.GivenName) ? "Unknown crawler" : d.GivenName;
                string cause = DossierModel.DeathText(d);
                long day = d.Tick > 0 ? DayClock.Day(d.Tick) : 1;
                _fallen.Add(new FallenLegendRow(name, cause, day));
            }
        }

        private void BuildMilestones(RunStatsTracker stats)
        {
            if (stats == null) return;
            _milestones.Add(new MilestoneLegendRow(
                "Campaign Totals",
                Invariant($"Floors cleared: {stats.FloorsCleared} · Bosses slain: {stats.BossesSlain} · Nemeses slain: {stats.NamedCreaturesSlain} · Salvage refunded: {stats.TotalSalvageRefundGold}g"),
                0,
                0));

            var list = stats.Milestones;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var m = list[i];
                string title = m.Kind switch
                {
                    FloorMilestoneKind.GateBreached => "Gate Breached",
                    FloorMilestoneKind.BossSlain => "Boss Slain",
                    FloorMilestoneKind.Descended => "Outpost Descended",
                    FloorMilestoneKind.FloorArrived => "New Floor Reached",
                    FloorMilestoneKind.Victory => "Campaign Victory",
                    _ => "Milestone",
                };
                _milestones.Add(new MilestoneLegendRow(title, m.Detail ?? string.Empty, m.FloorIndex, DayClock.Day(m.Tick)));
            }
        }
    }
}
