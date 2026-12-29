using System;
using System.Collections.Generic;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Persistence;

namespace Simpiens.Simulation.Descent
{
    /// <summary>
    /// Tracks lifetime campaign statistics, slain bosses/named creatures, and floor milestones for the Hall of Legends
    /// and Run Victory summary (Epic 12, D1.2, Q7). Owned by <see cref="SimulationManager"/> and carried across Descent.
    /// </summary>
    public sealed class RunStatsTracker
    {
        private readonly List<SlainLegendRecord> _slainLegends = new List<SlainLegendRecord>(16);
        private readonly List<FloorMilestoneRecord> _milestones = new List<FloorMilestoneRecord>(16);

        public int FloorsCleared { get; private set; }
        public int BossesSlain { get; private set; }
        public int NamedCreaturesSlain { get; private set; }
        public int MasterpiecesCrafted { get; private set; }
        public uint Floor1BreachedTick { get; private set; }
        public uint DescendedTick { get; private set; }
        public uint VictoryTick { get; private set; }
        public uint TotalSalvageRefundGold { get; private set; }

        public IReadOnlyList<SlainLegendRecord> SlainLegends => _slainLegends;
        public IReadOnlyList<FloorMilestoneRecord> Milestones => _milestones;

        public void RecordSlainLegend(string name, CreatureKind kind, byte rank, bool isBoss, EntityId slayerId, string slayerName, int floorIndex, uint tick)
        {
            if (isBoss) BossesSlain++;
            if (rank > 0) NamedCreaturesSlain++;
            _slainLegends.Add(new SlainLegendRecord
            {
                Name = string.IsNullOrWhiteSpace(name) ? CreatureCatalog.NameOf(kind) : name,
                Kind = kind,
                Rank = rank,
                IsBoss = isBoss,
                SlayerId = slayerId,
                SlayerName = string.IsNullOrWhiteSpace(slayerName) ? "Unknown" : slayerName,
                FloorIndex = floorIndex,
                Tick = tick,
            });
            if (isBoss)
            {
                AddMilestone(floorIndex, FloorMilestoneKind.BossSlain, tick, name);
            }
        }

        public void RecordMasterpieceCrafted() => MasterpiecesCrafted++;

        public void RecordGateBreached(int floorIndex, uint tick, string detail)
        {
            if (floorIndex == 1 && Floor1BreachedTick == 0) Floor1BreachedTick = tick;
            AddMilestone(floorIndex, FloorMilestoneKind.GateBreached, tick, detail);
        }

        public void RecordDescent(int fromFloorIndex, int toFloorIndex, string toFloorName, uint tick, uint salvageRefundGold)
        {
            FloorsCleared++;
            DescendedTick = tick;
            TotalSalvageRefundGold += salvageRefundGold;
            AddMilestone(fromFloorIndex, FloorMilestoneKind.Descended, tick, $"Descended to {toFloorName}");
            AddMilestone(toFloorIndex, FloorMilestoneKind.FloorArrived, tick, toFloorName);
        }

        public void RecordVictory(int floorIndex, uint tick, string floorName)
        {
            FloorsCleared++;
            if (VictoryTick == 0) VictoryTick = tick;
            AddMilestone(floorIndex, FloorMilestoneKind.Victory, tick, floorName);
        }

        public void AddMilestone(int floorIndex, FloorMilestoneKind kind, uint tick, string detail)
        {
            _milestones.Add(new FloorMilestoneRecord
            {
                FloorIndex = floorIndex,
                Kind = kind,
                Tick = tick,
                Detail = detail ?? string.Empty,
            });
        }

        public void Reset()
        {
            FloorsCleared = 0;
            BossesSlain = 0;
            NamedCreaturesSlain = 0;
            MasterpiecesCrafted = 0;
            Floor1BreachedTick = 0;
            DescendedTick = 0;
            VictoryTick = 0;
            TotalSalvageRefundGold = 0;
            _slainLegends.Clear();
            _milestones.Clear();
        }

        public RunStatsSave Capture() => new RunStatsSave
        {
            FloorsCleared = FloorsCleared,
            BossesSlain = BossesSlain,
            NamedCreaturesSlain = NamedCreaturesSlain,
            MasterpiecesCrafted = MasterpiecesCrafted,
            Floor1BreachedTick = Floor1BreachedTick,
            DescendedTick = DescendedTick,
            VictoryTick = VictoryTick,
            TotalSalvageRefundGold = TotalSalvageRefundGold,
            SlainLegends = _slainLegends.ToArray(),
            Milestones = _milestones.ToArray(),
        };

        public void Restore(RunStatsSave save)
        {
            Reset();
            if (save == null) return;
            FloorsCleared = save.FloorsCleared;
            BossesSlain = save.BossesSlain;
            NamedCreaturesSlain = save.NamedCreaturesSlain;
            MasterpiecesCrafted = save.MasterpiecesCrafted;
            Floor1BreachedTick = save.Floor1BreachedTick;
            DescendedTick = save.DescendedTick;
            VictoryTick = save.VictoryTick;
            TotalSalvageRefundGold = save.TotalSalvageRefundGold;
            if (save.SlainLegends != null)
            {
                for (int i = 0; i < save.SlainLegends.Length; i++)
                {
                    if (save.SlainLegends[i] != null) _slainLegends.Add(save.SlainLegends[i]);
                }
            }
            if (save.Milestones != null)
            {
                for (int i = 0; i < save.Milestones.Length; i++)
                {
                    if (save.Milestones[i] != null) _milestones.Add(save.Milestones[i]);
                }
            }
        }
    }
}
