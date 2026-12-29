using Simpiens.Narrative;

namespace Simpiens.Presentation.Dashboard
{
    public enum ChronicleFilter : byte
    {
        All = 0,
        Milestones = 1,
        Combat = 2,
        Economy = 3,
        Guild = 4,
        Social = 5,
    }

    public enum ChronicleTier : byte
    {
        Routine = 0,
        Notable = 1,
        Crisis = 2,
    }

    /// <summary>
    /// Signal tiers and category filters for the chronicle list (Epic UI-6, UI6-2).
    /// </summary>
    public static class ChronicleCategories
    {
        public static readonly ChronicleFilter[] Filters =
        {
            ChronicleFilter.All,
            ChronicleFilter.Milestones,
            ChronicleFilter.Combat,
            ChronicleFilter.Economy,
            ChronicleFilter.Guild,
            ChronicleFilter.Social,
        };

        public static string Label(ChronicleFilter filter) => filter switch
        {
            ChronicleFilter.All => "All",
            ChronicleFilter.Milestones => "Milestones",
            ChronicleFilter.Combat => "Combat",
            ChronicleFilter.Economy => "Economy",
            ChronicleFilter.Guild => "Guild",
            ChronicleFilter.Social => "Social",
            _ => "All",
        };

        public static bool IsChatter(ChronicleEventType type) => type is ChronicleEventType.CampfireGossip or ChronicleEventType.CampfireCompanionship;

        public static ChronicleTier TierOf(ChronicleEvent evt) => evt.EventType switch
        {
            ChronicleEventType.CrawlerDied or
            ChronicleEventType.CrawlerDowned or
            ChronicleEventType.ExpeditionDowned or
            ChronicleEventType.StarvationPanic or
            ChronicleEventType.ExhaustionCollapsed or
            ChronicleEventType.TantrumStarted or
            ChronicleEventType.ArtisanBrokeDown or
            ChronicleEventType.UpkeepUnpaid or
            ChronicleEventType.GuildUnpaid or
            ChronicleEventType.ArtisanUnpaid or
            ChronicleEventType.GroupSchism or
            ChronicleEventType.GateBreached or
            ChronicleEventType.OutpostDescended or
            ChronicleEventType.FloorVictory or
            ChronicleEventType.CreatureNamed or
            ChronicleEventType.CreatureRankRose => ChronicleTier.Crisis,

            ChronicleEventType.CampfireGossip or
            ChronicleEventType.CampfireCompanionship or
            ChronicleEventType.AltruisticFoodShare or
            ChronicleEventType.ResourceYielded or
            ChronicleEventType.ResourceClaimed or
            ChronicleEventType.ResourceRegrown or
            ChronicleEventType.DirectiveComplied or
            ChronicleEventType.TradeTransaction or
            ChronicleEventType.CrawlerRecovered => ChronicleTier.Routine,

            _ => ChronicleTier.Notable,
        };

        public static bool Matches(ChronicleFilter filter, ChronicleEvent evt) => filter switch
        {
            ChronicleFilter.All => true,

            ChronicleFilter.Milestones =>
                TierOf(evt) == ChronicleTier.Crisis ||
                (evt.EventType == ChronicleEventType.GiftGiven && evt.Intensity >= ChronicleIntensity.Dramatic) ||
                (evt.EventType == ChronicleEventType.BondChanged && evt.Intensity >= ChronicleIntensity.Notable) ||
                evt.EventType is ChronicleEventType.GateBreached
                    or ChronicleEventType.OutpostDescended
                    or ChronicleEventType.FloorVictory
                    or ChronicleEventType.PartnerFormed
                    or ChronicleEventType.PartnerEnded
                    or ChronicleEventType.AspirationFulfilled
                    or ChronicleEventType.PetitionRaised
                    or ChronicleEventType.PetitionAnswered
                    or ChronicleEventType.LoanTaken
                    or ChronicleEventType.NamedCreatureSlain
                    or ChronicleEventType.MasterpieceMade
                    or ChronicleEventType.CallingEarned
                    or ChronicleEventType.EpithetEarned
                    or ChronicleEventType.ScarTaken
                    or ChronicleEventType.TraitEarned
                    or ChronicleEventType.FirstBlood
                    or ChronicleEventType.SkillBandReached
                    or ChronicleEventType.RaiseAsked
                    or ChronicleEventType.FirstLesson
                    or ChronicleEventType.TechniqueChosen
                    or ChronicleEventType.TechniqueSponsored
                    or ChronicleEventType.CrawlerRescued
                    or ChronicleEventType.SupplyCaravanArrived
                    or ChronicleEventType.NewcomerArrived
                    or ChronicleEventType.StationBuilt
                    or ChronicleEventType.BountyFulfilled
                    or ChronicleEventType.ExpeditionReturned
                    or ChronicleEventType.ExpeditionTurnedBack
                    or ChronicleEventType.GroupFormed
                    or ChronicleEventType.LeadershipAssumed
                    or ChronicleEventType.LeadershipChallenged
                    or ChronicleEventType.GroupSchism,

            ChronicleFilter.Combat => evt.EventType is
                ChronicleEventType.CrawlerDowned or
                ChronicleEventType.CrawlerRecovered or
                ChronicleEventType.CrawlerDied or
                ChronicleEventType.CrawlerRescued or
                ChronicleEventType.CreatureSlain or
                ChronicleEventType.GateBreached or
                ChronicleEventType.FirstBlood or
                ChronicleEventType.CreatureNamed or
                ChronicleEventType.CreatureRankRose or
                ChronicleEventType.NamedCreatureSlain or
                ChronicleEventType.ScarTaken or
                ChronicleEventType.ExpeditionSent or
                ChronicleEventType.ExpeditionTurnedBack or
                ChronicleEventType.ExpeditionReturned or
                ChronicleEventType.ExpeditionDowned,

            ChronicleFilter.Economy => evt.EventType is
                ChronicleEventType.ResourceYielded or
                ChronicleEventType.ResourceClaimed or
                ChronicleEventType.ResourceRegrown or
                ChronicleEventType.TradeTransaction or
                ChronicleEventType.BountyPosted or
                ChronicleEventType.BountyClaimed or
                ChronicleEventType.BountyFulfilled or
                ChronicleEventType.BountyExpired or
                ChronicleEventType.SupplyCaravanArrived or
                ChronicleEventType.UpkeepUnpaid or
                ChronicleEventType.LoanTaken or
                ChronicleEventType.LoanRepaid or
                ChronicleEventType.StationBuilt or
                ChronicleEventType.ArtisanHired or
                ChronicleEventType.ArtisanUnpaid or
                ChronicleEventType.ArtisanQuit or
                ChronicleEventType.ArtisanDismissed or
                ChronicleEventType.ArtisanBrokeDown or
                ChronicleEventType.GearWornOut or
                ChronicleEventType.ToolWornOut or
                ChronicleEventType.RaiseAsked or
                ChronicleEventType.TechniqueSponsored or
                ChronicleEventType.MasterpieceMade,

            ChronicleFilter.Guild => evt.EventType is
                ChronicleEventType.GuildJoined or
                ChronicleEventType.GuildUnpaid or
                ChronicleEventType.GuildQuit or
                ChronicleEventType.GuildDismissed or
                ChronicleEventType.ExpeditionSent or
                ChronicleEventType.ExpeditionTurnedBack or
                ChronicleEventType.ExpeditionReturned or
                ChronicleEventType.ExpeditionDowned or
                ChronicleEventType.RaiseAsked or
                ChronicleEventType.DirectiveIssued or
                ChronicleEventType.DirectiveComplied or
                ChronicleEventType.BountyPosted or
                ChronicleEventType.BountyClaimed or
                ChronicleEventType.BountyFulfilled or
                ChronicleEventType.BountyExpired or
                ChronicleEventType.TechniqueChosen or
                ChronicleEventType.TechniqueSponsored or
                ChronicleEventType.CallingEarned,

            ChronicleFilter.Social => evt.EventType is
                ChronicleEventType.CampfireGossip or
                ChronicleEventType.CampfireCompanionship or
                ChronicleEventType.AltruisticFoodShare or
                ChronicleEventType.TantrumStarted or
                ChronicleEventType.ExhaustionCollapsed or
                ChronicleEventType.StarvationPanic or
                ChronicleEventType.GroupFormed or
                ChronicleEventType.LeadershipAssumed or
                ChronicleEventType.LeadershipChallenged or
                ChronicleEventType.GroupSchism or
                ChronicleEventType.DrifterArrived or
                ChronicleEventType.DrifterLeft or
                ChronicleEventType.NewcomerArrived or
                ChronicleEventType.FirstLesson or
                ChronicleEventType.CrawlerRescued or
                ChronicleEventType.CrawlerDied or
                ChronicleEventType.EpithetEarned or
                ChronicleEventType.CallingEarned or
                ChronicleEventType.TraitEarned or
                ChronicleEventType.ScarTaken or
                ChronicleEventType.SkillBandReached or
                ChronicleEventType.GiftGiven or
                ChronicleEventType.BondChanged or
                ChronicleEventType.PartnerFormed or
                ChronicleEventType.PartnerEnded or
                ChronicleEventType.AspirationFulfilled or
                ChronicleEventType.PetitionRaised or
                ChronicleEventType.PetitionAnswered,

            _ => true,
        };
    }
}
