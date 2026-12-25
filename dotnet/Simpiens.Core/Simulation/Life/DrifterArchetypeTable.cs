using System;
using System.Collections.Generic;

namespace Simpiens.Simulation.Life
{
    /// <summary>
    /// Archetype of a passing drifter stored at <see cref="CrawlerLife"/> byte 400 (Epic LIFE-3, L8.0, Q8, A3).
    /// Never reuse ids; 0 (<see cref="Traveller"/>) is also the default for residents and older format-18 saves.
    /// </summary>
    public enum DrifterArchetype : byte
    {
        Traveller = 0,
        ProspectingMiner = 1,
        WanderingBard = 2,
        RelicPeddler = 3,
    }

    /// <summary>One drifter archetype row in <see cref="DrifterArchetypeTable"/>.</summary>
    public sealed class DrifterArchetypeDefinition
    {
        public DrifterArchetypeDefinition(
            DrifterArchetype id,
            string name,
            string displayName,
            string arrivalWord,
            float drawWeight,
            int purseDeltaMin,
            int purseDeltaMax,
            float stayFactor,
            int startingMiningMin = 0,
            int startingMiningMax = 0)
        {
            Id = id;
            Name = name;
            DisplayName = displayName;
            ArrivalWord = arrivalWord;
            DrawWeight = drawWeight;
            PurseDeltaMin = purseDeltaMin;
            PurseDeltaMax = purseDeltaMax;
            StayFactor = stayFactor;
            StartingMiningMin = startingMiningMin;
            StartingMiningMax = startingMiningMax;
        }

        public DrifterArchetype Id { get; }
        public string Name { get; }
        public string DisplayName { get; }
        public string ArrivalWord { get; }
        public float DrawWeight { get; }
        /// <summary>Signed gold adjustment applied inside <see cref="Simpiens.Simulation.Economy.DrifterTuning"/> bounds.</summary>
        public int PurseDeltaMin { get; }
        public int PurseDeltaMax { get; }
        public float StayFactor { get; }
        public int StartingMiningMin { get; }
        public int StartingMiningMax { get; }

        public override string ToString() => Name;
    }

    /// <summary>
    /// Immutable table of passing drifter archetypes (Epic LIFE-3, L8.0, Q8, A3).
    /// Callers outside <see cref="DrifterArchetypeTable"/> and <see cref="DrifterArchetypeRules"/> read helpers here.
    /// </summary>
    public static class DrifterArchetypeTable
    {
        public const int Capacity = 4;

        private static readonly DrifterArchetypeDefinition[] ById = Build();

        private static DrifterArchetypeDefinition[] Build()
        {
            var rows = new[]
            {
                new DrifterArchetypeDefinition(DrifterArchetype.Traveller, "Traveller", "Drifter", "passing traveller", 0.34f, 0, 0, 1.00f),
                new DrifterArchetypeDefinition(DrifterArchetype.ProspectingMiner, "ProspectingMiner", "Prospecting Miner", "prospecting miner", 0.24f, -3, 0, 1.00f, startingMiningMin: 2, startingMiningMax: 4),
                new DrifterArchetypeDefinition(DrifterArchetype.WanderingBard, "WanderingBard", "Wandering Bard", "wandering bard", 0.22f, -3, 1, 1.05f),
                new DrifterArchetypeDefinition(DrifterArchetype.RelicPeddler, "RelicPeddler", "Relic Peddler", "relic peddler", 0.20f, 0, 2, 0.95f),
            };
            var byId = new DrifterArchetypeDefinition[Capacity];
            foreach (var row in rows)
            {
                int id = (byte)row.Id;
                if (id < 0 || id >= Capacity) throw new ArgumentException($"DrifterArchetype {row.Name} has id {id}; expected 0..{Capacity - 1}.");
                if (byId[id] != null) throw new ArgumentException($"Two drifter archetypes share id {id}.");
                byId[id] = row;
            }
            return byId;
        }

        public static IReadOnlyList<DrifterArchetypeDefinition> All => ById;

        public static DrifterArchetypeDefinition Get(DrifterArchetype archetype) =>
            (byte)archetype < Capacity ? ById[(byte)archetype] : ById[0];

        public static string NameOf(DrifterArchetype archetype) => Get(archetype).Name;

        public static string DisplayNameOf(DrifterArchetype archetype) => Get(archetype).DisplayName;

        public static string ArrivalWordOf(DrifterArchetype archetype) => Get(archetype).ArrivalWord;
    }
}
