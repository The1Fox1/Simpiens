using System;
using System.Collections.Generic;
using Simpiens.Simulation.Skills;

namespace Simpiens.Simulation.Life
{
    /// <summary>
    /// What kind of personal good a crawler delights in or dislikes (Epic LIFE-2, L5.0, Q4).
    /// Stored as a byte in <see cref="CrawlerLife"/> and associated on personal goods in <c>ItemCatalog</c>.
    /// Ids are persisted in saves: never reuse one.
    /// </summary>
    public enum TasteTag : byte
    {
        None = 0,
        Sweet = 1,
        Crafted = 2,
        Warm = 3,
        Curious = 4,
        Finer = 5,
        Wild = 6,
    }

    /// <summary>One taste tag's immutable row in <see cref="TasteTable"/>.</summary>
    public sealed class TasteDefinition
    {
        public TasteDefinition(TasteTag id, string name, string displayName, SkillLean lean, bool favoursCuriosity = false)
        {
            Id = id;
            Name = name;
            DisplayName = displayName;
            Lean = lean;
            FavoursCuriosity = favoursCuriosity;
        }

        public TasteTag Id { get; }
        public string Name { get; }
        public string DisplayName { get; }

        /// <summary>Personality lean that makes this taste likelier at spawn.</summary>
        public SkillLean Lean { get; }

        /// <summary>Whether high curiosity adds extra weight toward liking this taste.</summary>
        public bool FavoursCuriosity { get; }

        public override string ToString() => Name;
    }

    /// <summary>
    /// Immutable table of crawler tastes (Epic LIFE-2, L5.0, A2).
    /// A new taste is a <see cref="TasteTag"/> value and a row here; rules read the table rather than switching on tags.
    /// </summary>
    public static class TasteTable
    {
        public const int Capacity = 16;

        private static readonly TasteDefinition[] ById = Build();
        private static readonly TasteDefinition[] AllRows = Array.FindAll(ById, r => r != null);

        private static TasteDefinition[] Build()
        {
            var rows = new[]
            {
                new TasteDefinition(TasteTag.Sweet, "Sweet", "Sweet", SkillLean.Sociable),
                new TasteDefinition(TasteTag.Crafted, "Crafted", "Crafted", SkillLean.Diligent),
                new TasteDefinition(TasteTag.Warm, "Warm", "Warm", SkillLean.Loyal),
                new TasteDefinition(TasteTag.Curious, "Curious", "Curious", SkillLean.Cautious, favoursCuriosity: true),
                new TasteDefinition(TasteTag.Finer, "Finer", "Finer", SkillLean.Greedy),
                new TasteDefinition(TasteTag.Wild, "Wild", "Wild", SkillLean.Bold),
            };
            var byId = new TasteDefinition[Capacity];
            foreach (var row in rows)
            {
                int id = (byte)row.Id;
                if (id == 0 || id >= Capacity) throw new ArgumentException($"Taste {row.Name} has id {id}; tastes have ids 1..{Capacity - 1}.");
                if (byId[id] != null) throw new ArgumentException($"Two tastes share id {id}.");
                byId[id] = row;
            }
            return byId;
        }

        /// <summary>Every defined taste tag, in id order.</summary>
        public static IReadOnlyList<TasteDefinition> All => AllRows;

        /// <summary>The row for <paramref name="tag"/>, or null for None / unknown.</summary>
        public static TasteDefinition Get(TasteTag tag) => (byte)tag < Capacity ? ById[(byte)tag] : null;

        /// <summary>Player-facing word for <paramref name="tag"/>, or empty string for None.</summary>
        public static string DisplayNameOf(TasteTag tag) => Get(tag)?.DisplayName ?? string.Empty;
    }
}
