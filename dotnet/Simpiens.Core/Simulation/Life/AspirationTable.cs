using System;
using System.Collections.Generic;
using Simpiens.Cognition.Planning;

namespace Simpiens.Simulation.Life
{
    /// <summary>Long-term personal aspiration held by a resident (Epic LIFE-3, L7.0, Q2). Never reuse ids.</summary>
    public enum AspirationKind : byte
    {
        None = 0,
        BecomeAnArtisan = 1,
        MasterACraft = 2,
        JoinTheGuild = 3,
        EarnAName = 4,
        BuildAFortune = 5,
        FindACompanion = 6,
    }

    /// <summary>Lifecycle stage of a resident's aspiration stored in <see cref="CrawlerLife"/>.</summary>
    public enum AspirationStage : byte
    {
        None = 0,
        Active = 1,
        Fulfilled = 2,
    }

    /// <summary>One aspiration row in <see cref="AspirationTable"/> (Epic LIFE-3, L7.0, Q2).</summary>
    public sealed class AspirationDefinition
    {
        public AspirationDefinition(
            AspirationKind id,
            string name,
            string displayName,
            uint targetValue,
            Motive primaryMotive,
            float motiveWeight,
            PetitionKind preferredPetition,
            Want wantHint)
        {
            Id = id;
            Name = name;
            DisplayName = displayName;
            TargetValue = targetValue;
            PrimaryMotive = primaryMotive;
            MotiveWeight = motiveWeight;
            PreferredPetition = preferredPetition;
            WantHint = wantHint;
        }

        public AspirationKind Id { get; }
        public string Name { get; }
        public string DisplayName { get; }
        public uint TargetValue { get; }
        public Motive PrimaryMotive { get; }
        public float MotiveWeight { get; }
        public PetitionKind PreferredPetition { get; }
        public Want WantHint { get; }

        public override string ToString() => Name;
    }

    /// <summary>
    /// Immutable table of long-term resident aspirations (Epic LIFE-3, L7.0, Q2).
    /// Callers outside <see cref="AspirationTable"/> and <see cref="AspirationRules"/> read helpers here rather than switching on literals.
    /// </summary>
    public static class AspirationTable
    {
        public const int Capacity = 7;

        private static readonly AspirationDefinition[] ById = Build();
        private static readonly AspirationDefinition[] AllRows = Array.FindAll(ById, r => r != null);

        private static AspirationDefinition[] Build()
        {
            var rows = new[]
            {
                new AspirationDefinition(AspirationKind.BecomeAnArtisan, "BecomeAnArtisan", "Become an artisan", 6u, Motive.Growth, 1.15f, PetitionKind.HireAtStation, Want.None),
                new AspirationDefinition(AspirationKind.MasterACraft, "MasterACraft", "Master a craft", 6u, Motive.Growth, 1.18f, PetitionKind.SponsorTechnique, Want.None),
                new AspirationDefinition(AspirationKind.JoinTheGuild, "JoinTheGuild", "Join the guild", 5u, Motive.Gear, 1.14f, PetitionKind.RecruitToGuild, Want.None),
                new AspirationDefinition(AspirationKind.EarnAName, "EarnAName", "Earn a name", 2u, Motive.Gear, 1.16f, PetitionKind.PostHunt, Want.None),
                new AspirationDefinition(AspirationKind.BuildAFortune, "BuildAFortune", "Build a fortune", 120u, Motive.Income, 1.12f, PetitionKind.RestockPersonalGood, Want.TreatMyself),
                new AspirationDefinition(AspirationKind.FindACompanion, "FindACompanion", "Find a companion", 2u, Motive.Company, 1.15f, PetitionKind.RestockPersonalGood, Want.SeeAFriend),
            };
            var byId = new AspirationDefinition[Capacity];
            foreach (var row in rows)
            {
                int id = (byte)row.Id;
                if (id == 0 || id >= Capacity) throw new ArgumentException($"AspirationKind {row.Name} has id {id}; expected 1..{Capacity - 1}.");
                if (byId[id] != null) throw new ArgumentException($"Two aspirations share id {id}.");
                byId[id] = row;
            }
            return byId;
        }

        public static IReadOnlyList<AspirationDefinition> All => AllRows;

        public static AspirationDefinition Get(AspirationKind kind) => (byte)kind < Capacity ? ById[(byte)kind] : null;

        public static string NameOf(AspirationKind kind) => Get(kind)?.Name ?? "None";

        public static string DisplayNameOf(AspirationKind kind) => Get(kind)?.DisplayName ?? string.Empty;

        public static uint TargetOf(AspirationKind kind) => Get(kind)?.TargetValue ?? 0u;

        /// <summary>
        /// Gentle motive multiplier for an active aspiration (returns 1.0f for survival, duty, unweighted, or non-matching motives).
        /// </summary>
        public static float MotiveWeightOf(AspirationKind kind, Motive motive, ActivityFamily family)
        {
            if (kind == AspirationKind.None || family == ActivityFamily.Unweighted) return 1.0f;
            if (motive == Motive.Hunger || motive == Motive.Rest || motive == Motive.Duty || motive == Motive.Aid || motive == Motive.Leave)
                return 1.0f;
            var row = Get(kind);
            if (row == null || row.PrimaryMotive != motive) return 1.0f;
            return row.MotiveWeight;
        }
    }
}
