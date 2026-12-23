using System;
using System.Collections.Generic;

namespace Simpiens.Simulation.Life
{
    /// <summary>Concrete resident-to-patron petition kinds (Epic LIFE-3, L7.0, Q3). Never reuse ids.</summary>
    public enum PetitionKind : byte
    {
        None = 0,
        HireAtStation = 1,
        RecruitToGuild = 2,
        PostHunt = 3,
        SponsorTechnique = 4,
        RestockPersonalGood = 5,
    }

    /// <summary>Lifecycle state of a crawler's petition stored in <see cref="CrawlerLife"/>.</summary>
    public enum PetitionState : byte
    {
        None = 0,
        Open = 1,
        Granted = 2,
        Declined = 3,
        Expired = 4,
    }

    /// <summary>One petition definition row in <see cref="PetitionTable"/> (Epic LIFE-3, L7.0, Q3).</summary>
    public sealed class PetitionDefinition
    {
        public PetitionDefinition(
            PetitionKind id,
            string name,
            string title,
            string verb,
            uint expiryTicks,
            uint cooldownTicks,
            int grantWarmth,
            int grantTrust,
            int declineWarmth,
            int declineTrust)
        {
            Id = id;
            Name = name;
            Title = title;
            Verb = verb;
            ExpiryTicks = expiryTicks;
            CooldownTicks = cooldownTicks;
            GrantWarmth = grantWarmth;
            GrantTrust = grantTrust;
            DeclineWarmth = declineWarmth;
            DeclineTrust = declineTrust;
        }

        public PetitionKind Id { get; }
        public string Name { get; }
        public string Title { get; }
        public string Verb { get; }
        public uint ExpiryTicks { get; }
        public uint CooldownTicks { get; }
        public int GrantWarmth { get; }
        public int GrantTrust { get; }
        public int DeclineWarmth { get; }
        public int DeclineTrust { get; }

        public override string ToString() => Name;
    }

    /// <summary>Immutable table of concrete resident-to-patron petitions (Epic LIFE-3, L7.0, Q3).</summary>
    public static class PetitionTable
    {
        public const int Capacity = 6;
        public const uint DefaultExpiryTicks = DayClock.TicksPerDay * 2;
        public const uint DefaultCooldownTicks = DayClock.TicksPerDay * 3;

        private static readonly PetitionDefinition[] ById = Build();
        private static readonly PetitionDefinition[] AllRows = Array.FindAll(ById, r => r != null);

        private static PetitionDefinition[] Build()
        {
            var rows = new[]
            {
                new PetitionDefinition(PetitionKind.HireAtStation, "HireAtStation", "Station hire", "asked to be hired at a workshop", DefaultExpiryTicks, DefaultCooldownTicks, 8, 10, -2, -3),
                new PetitionDefinition(PetitionKind.RecruitToGuild, "RecruitToGuild", "Guild oath", "asked to join the guild", DefaultExpiryTicks, DefaultCooldownTicks, 8, 10, -2, -3),
                new PetitionDefinition(PetitionKind.PostHunt, "PostHunt", "Hunt request", "asked for a hunt bounty", DefaultExpiryTicks, DefaultCooldownTicks, 8, 10, -2, -3),
                new PetitionDefinition(PetitionKind.SponsorTechnique, "SponsorTechnique", "Technique sponsorship", "asked for training sponsorship", DefaultExpiryTicks, DefaultCooldownTicks, 8, 10, -2, -3),
                new PetitionDefinition(PetitionKind.RestockPersonalGood, "RestockPersonalGood", "Stall restock", "asked the stall to restock a keepsake", DefaultExpiryTicks, DefaultCooldownTicks, 8, 10, -2, -3),
            };
            var byId = new PetitionDefinition[Capacity];
            foreach (var row in rows)
            {
                int id = (byte)row.Id;
                if (id == 0 || id >= Capacity) throw new ArgumentException($"PetitionKind {row.Name} has id {id}; expected 1..{Capacity - 1}.");
                if (byId[id] != null) throw new ArgumentException($"Two petitions share id {id}.");
                byId[id] = row;
            }
            return byId;
        }

        public static IReadOnlyList<PetitionDefinition> All => AllRows;

        public static PetitionDefinition Get(PetitionKind kind) => (byte)kind < Capacity ? ById[(byte)kind] : null;

        public static string NameOf(PetitionKind kind) => Get(kind)?.Name ?? "None";

        public static string TitleOf(PetitionKind kind) => Get(kind)?.Title ?? string.Empty;

        public static string VerbOf(PetitionKind kind) => Get(kind)?.Verb ?? string.Empty;
    }
}
