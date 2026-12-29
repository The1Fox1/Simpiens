using System;
using System.Collections.Generic;
using Simpiens.Cognition.Social;

namespace Simpiens.Simulation.Social
{
    /// <summary>One relationship stage's immutable row in <see cref="BondStageTable"/> (Epic LIFE-2, L6.0, A2).</summary>
    public sealed class BondStageDefinition
    {
        public BondStageDefinition(
            BondStage id,
            string name,
            string label,
            float leisureMultiplier,
            float altruismBonus,
            float rescuePriorityBonus,
            bool grantsWithPartnerThought = false,
            bool isProtectedByHysteresis = false,
            bool isHostile = false,
            bool isRescueWorthy = false,
            bool isRomantic = false)
        {
            Id = id;
            Name = name;
            Label = label;
            LeisureMultiplier = leisureMultiplier;
            AltruismBonus = altruismBonus;
            RescuePriorityBonus = rescuePriorityBonus;
            GrantsWithPartnerThought = grantsWithPartnerThought;
            IsProtectedByHysteresis = isProtectedByHysteresis;
            IsHostile = isHostile;
            IsRescueWorthy = isRescueWorthy;
            IsRomantic = isRomantic;
        }

        public BondStage Id { get; }
        public string Name { get; }
        public string Label { get; }
        public float LeisureMultiplier { get; }
        public float AltruismBonus { get; }
        public float RescuePriorityBonus { get; }
        public bool GrantsWithPartnerThought { get; }
        public bool IsProtectedByHysteresis { get; }
        public bool IsHostile { get; }
        public bool IsRescueWorthy { get; }
        public bool IsRomantic { get; }

        public override string ToString() => Name;
    }

    /// <summary>
    /// Immutable table of relationship stages (Epic LIFE-2, L6.0, A2).
    /// Callers outside <see cref="BondStageTable"/> and <see cref="BondRules"/> read helpers here rather than switching on <see cref="BondStage"/> literals.
    /// </summary>
    public static class BondStageTable
    {
        public const int Capacity = 9;

        private static readonly BondStageDefinition[] ById = Build();
        private static readonly BondStageDefinition[] AllRows = Array.FindAll(ById, r => r != null);

        private static BondStageDefinition[] Build()
        {
            var rows = new[]
            {
                new BondStageDefinition(BondStage.Acquaintance, "Acquaintance", "Acquaintance", 1.00f, 0f, 0f),
                new BondStageDefinition(BondStage.Friend, "Friend", "Friend", 1.25f, 0f, 4f, isRescueWorthy: true),
                new BondStageDefinition(BondStage.CloseFriend, "CloseFriend", "Close friend", 1.35f, 8f, 10f, isProtectedByHysteresis: true, isRescueWorthy: true),
                new BondStageDefinition(BondStage.Rival, "Rival", "Rival", 0.75f, -8f, 0f, isHostile: true),
                new BondStageDefinition(BondStage.Courting, "Courting", "Courting", 1.40f, 10f, 12f, isProtectedByHysteresis: true, isRescueWorthy: true, isRomantic: true),
                new BondStageDefinition(BondStage.Partner, "Partner", "Partner", 1.50f, 16f, 20f, grantsWithPartnerThought: true, isProtectedByHysteresis: true, isRescueWorthy: true, isRomantic: true),
                new BondStageDefinition(BondStage.ExPartner, "ExPartner", "Ex-partner", 0.90f, -4f, 0f),
                new BondStageDefinition(BondStage.Bereaved, "Bereaved", "Bereaved", 1.00f, 0f, 0f),
            };
            var byId = new BondStageDefinition[Capacity];
            foreach (var row in rows)
            {
                int id = (byte)row.Id;
                if (id == 0 || id >= Capacity) throw new ArgumentException($"BondStage {row.Name} has id {id}; expected 1..{Capacity - 1}.");
                if (byId[id] != null) throw new ArgumentException($"Two bond stages share id {id}.");
                byId[id] = row;
            }
            return byId;
        }

        /// <summary>Every defined bond stage (excluding None), in id order.</summary>
        public static IReadOnlyList<BondStageDefinition> All => AllRows;

        public static BondStageDefinition Get(BondStage stage) => (byte)stage < Capacity ? ById[(byte)stage] : null;

        public static string LabelOf(BondStage stage) => Get(stage)?.Label ?? string.Empty;

        /// <summary>Compact inline dossier badge text; omits None and Acquaintance to keep affinity rows scannable.</summary>
        public static string BadgeOf(BondStage stage) => stage is BondStage.None or BondStage.Acquaintance ? string.Empty : LabelOf(stage);

        /// <summary>True when this relationship draws a subtle fog-safe arc on the map for the selected crawler.</summary>
        public static bool HasMapBondArc(BondStage stage) => stage is BondStage.Partner or BondStage.Courting or BondStage.CloseFriend or BondStage.Rival;

        public static float LeisureMultiplierOf(BondStage stage) => Get(stage)?.LeisureMultiplier ?? 1.0f;

        public static float AltruismBonusOf(BondStage stage) => Get(stage)?.AltruismBonus ?? 0f;

        public static float RescuePriorityBonusOf(BondStage stage) => Get(stage)?.RescuePriorityBonus ?? 0f;

        public static bool IsRescueWorthy(BondStage stage) => Get(stage)?.IsRescueWorthy ?? false;

        public static bool IsHostile(BondStage stage) => Get(stage)?.IsHostile ?? false;

        public static bool GrantsWithPartnerThought(BondStage stage) => Get(stage)?.GrantsWithPartnerThought ?? false;

        public static bool IsProtectedByHysteresis(BondStage stage) => Get(stage)?.IsProtectedByHysteresis ?? false;

        public static bool IsPartner(BondStage stage) => stage == BondStage.Partner;

        public static bool IsCourting(BondStage stage) => stage == BondStage.Courting;

        public static bool IsPartnerOrCourting(BondStage stage) => Get(stage)?.IsRomantic ?? false;

        public static bool IsBereaved(BondStage stage) => stage == BondStage.Bereaved;

        /// <summary>Compact companion progress score for FindACompanion (0 = none/acquaintance, 1 = friend, 2+ = close friend/courting/partner).</summary>
        public static int CompanionScoreOf(BondStage stage) =>
            IsPartner(stage) ? 4 : IsCourting(stage) ? 3 : stage == BondStage.CloseFriend ? 2 : stage == BondStage.Friend ? 1 : 0;

        /// <summary>Story Director score bonus for non-partner bonds/rivalries to descending crawlers (Epic 12, D1.3).</summary>
        public static int DescentStoryBonusOf(BondStage stage) =>
            stage == BondStage.Rival ? 30 : stage == BondStage.CloseFriend ? 25 : stage == BondStage.Friend ? 12 : 0;

        /// <summary>Human-readable Story Director reason for a descending follower's bond to <paramref name="peerName"/> (Epic 12, D1.3).</summary>
        public static string DescentStoryReasonOf(BondStage stage, string peerName) =>
            stage == BondStage.Rival ? $"Rival of {peerName}" : stage == BondStage.CloseFriend ? $"Close friend of {peerName}" : stage == BondStage.Friend ? $"Friend of {peerName}" : null;
    }
}
