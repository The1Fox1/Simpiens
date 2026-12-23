using System;
using Simpiens.Cognition.Social;
using Simpiens.Narrative;

namespace Simpiens.Simulation.Social
{
    /// <summary>
    /// What two crawlers talked about (Epic LIFE-2, L4.2). Stored in the low nibble of
    /// <see cref="AffinityRecord.TalkFlags"/> and packed into <see cref="ChronicleEvent.ExtraData"/>. Never reuse ids.
    /// </summary>
    public enum ConversationTopic : byte
    {
        None = 0,
        MapShare = 1,
        WorkAndCraft = 2,
        TasteAndWants = 3,
        VentAndComfort = 4,
        BoastAndDeeds = 5,
        GossipThirdParty = 6,
        HeartToHeart = 7
    }

    /// <summary>How a conversation landed between the two crawlers (Epic LIFE-2, L4.2).</summary>
    public enum ConversationOutcome : byte
    {
        None = 0,
        Warm = 1,
        Neutral = 2,
        Awkward = 3
    }

    /// <summary>
    /// One conversation topic's data row (Epic LIFE-2, L4.2, A2): eligibility gates, chronicle weight,
    /// outcome affinity deltas, social refill, and the <see cref="KnownFact"/> flags learned.
    /// </summary>
    public sealed class ConversationDefinition
    {
        public ConversationDefinition(
            ConversationTopic id,
            string name,
            string warmVerb,
            string neutralVerb,
            string awkwardVerb,
            int baseWeight,
            sbyte minWarmth,
            sbyte minTrust,
            ChronicleIntensity intensity,
            float socialFill,
            sbyte warmWarmth, sbyte warmTrust, sbyte warmRespect,
            sbyte neutralWarmth, sbyte neutralTrust, sbyte neutralRespect,
            sbyte awkwardWarmth, sbyte awkwardTrust, sbyte awkwardRespect,
            KnownFact learnsFacts)
        {
            Id = id;
            Name = name;
            WarmVerb = warmVerb;
            NeutralVerb = neutralVerb;
            AwkwardVerb = awkwardVerb;
            BaseWeight = baseWeight;
            MinWarmth = minWarmth;
            MinTrust = minTrust;
            Intensity = intensity;
            SocialFill = socialFill;
            WarmWarmth = warmWarmth;
            WarmTrust = warmTrust;
            WarmRespect = warmRespect;
            NeutralWarmth = neutralWarmth;
            NeutralTrust = neutralTrust;
            NeutralRespect = neutralRespect;
            AwkwardWarmth = awkwardWarmth;
            AwkwardTrust = awkwardTrust;
            AwkwardRespect = awkwardRespect;
            LearnsFacts = learnsFacts;
        }

        public ConversationTopic Id { get; }
        public string Name { get; }
        public string WarmVerb { get; }
        public string NeutralVerb { get; }
        public string AwkwardVerb { get; }
        public int BaseWeight { get; }
        public sbyte MinWarmth { get; }
        public sbyte MinTrust { get; }
        public ChronicleIntensity Intensity { get; }
        public float SocialFill { get; }

        public sbyte WarmWarmth { get; }
        public sbyte WarmTrust { get; }
        public sbyte WarmRespect { get; }
        public sbyte NeutralWarmth { get; }
        public sbyte NeutralTrust { get; }
        public sbyte NeutralRespect { get; }
        public sbyte AwkwardWarmth { get; }
        public sbyte AwkwardTrust { get; }
        public sbyte AwkwardRespect { get; }
        public KnownFact LearnsFacts { get; }

        public string VerbFor(ConversationOutcome outcome) => outcome switch
        {
            ConversationOutcome.Warm => WarmVerb,
            ConversationOutcome.Awkward => AwkwardVerb,
            _ => NeutralVerb,
        };

        public void DeltasFor(ConversationOutcome outcome, out sbyte warmth, out sbyte trust, out sbyte fear, out sbyte respect)
        {
            switch (outcome)
            {
                case ConversationOutcome.Warm:
                    warmth = WarmWarmth;
                    trust = WarmTrust;
                    fear = -4;
                    respect = WarmRespect;
                    break;
                case ConversationOutcome.Awkward:
                    warmth = AwkwardWarmth;
                    trust = AwkwardTrust;
                    fear = 0;
                    respect = AwkwardRespect;
                    break;
                default:
                    warmth = NeutralWarmth;
                    trust = NeutralTrust;
                    fear = -2;
                    respect = NeutralRespect;
                    break;
            }
        }

        public override string ToString() => Name;
    }

    /// <summary>
    /// Static immutable table of conversation topics and packing helpers (Epic LIFE-2, L4.2, A2).
    /// </summary>
    public static class ConversationTable
    {
        public const int Capacity = 16;

        public const byte FlagHadWarmTalk = 1 << 6;
        public const byte FlagHadHeartToHeart = 1 << 7;

        private static readonly ConversationDefinition[] ById = Build();
        private static readonly ConversationDefinition[] AllRows = Array.FindAll(ById, r => r != null);

        private static ConversationDefinition[] Build()
        {
            var rows = new[]
            {
                new ConversationDefinition(
                    ConversationTopic.MapShare, "MapShare",
                    "shared a good route tip with", "shared a route tip with", "talked past",
                    baseWeight: 28, minWarmth: -10, minTrust: -10, ChronicleIntensity.Trivial, socialFill: 22f,
                    warmWarmth: 5, warmTrust: 10, warmRespect: 3,
                    neutralWarmth: 3, neutralTrust: 7, neutralRespect: 2,
                    awkwardWarmth: -1, awkwardTrust: -1, awkwardRespect: 0,
                    KnownFact.None),

                new ConversationDefinition(
                    ConversationTopic.WorkAndCraft, "WorkAndCraft",
                    "talked craft warmly with", "talked shop with", "had a stiff exchange about work with",
                    baseWeight: 26, minWarmth: -15, minTrust: -15, ChronicleIntensity.Trivial, socialFill: 22f,
                    warmWarmth: 5, warmTrust: 10, warmRespect: 4,
                    neutralWarmth: 3, neutralTrust: 6, neutralRespect: 2,
                    awkwardWarmth: -1, awkwardTrust: -1, awkwardRespect: 0,
                    KnownFact.Passion),

                new ConversationDefinition(
                    ConversationTopic.TasteAndWants, "TasteAndWants",
                    "traded favourite stories with", "talked about their tastes with", "struggled to find common ground with",
                    baseWeight: 22, minWarmth: 0, minTrust: 0, ChronicleIntensity.Notable, socialFill: 25f,
                    warmWarmth: 7, warmTrust: 7, warmRespect: 1,
                    neutralWarmth: 4, neutralTrust: 5, neutralRespect: 0,
                    awkwardWarmth: -2, awkwardTrust: -1, awkwardRespect: 0,
                    KnownFact.Taste | KnownFact.Want),

                new ConversationDefinition(
                    ConversationTopic.VentAndComfort, "VentAndComfort",
                    "comforted", "lent an ear to", "fumbled comforting",
                    baseWeight: 34, minWarmth: 5, minTrust: 5, ChronicleIntensity.Notable, socialFill: 26f,
                    warmWarmth: 8, warmTrust: 9, warmRespect: 2,
                    neutralWarmth: 5, neutralTrust: 6, neutralRespect: 1,
                    awkwardWarmth: -2, awkwardTrust: -1, awkwardRespect: 0,
                    KnownFact.Mood),

                new ConversationDefinition(
                    ConversationTopic.BoastAndDeeds, "BoastAndDeeds",
                    "recounted deeds eagerly with", "swapped tales of the delve with", "bragged awkwardly to",
                    baseWeight: 20, minWarmth: -5, minTrust: -10, ChronicleIntensity.Notable, socialFill: 22f,
                    warmWarmth: 5, warmTrust: 6, warmRespect: 6,
                    neutralWarmth: 3, neutralTrust: 4, neutralRespect: 3,
                    awkwardWarmth: -2, awkwardTrust: -1, awkwardRespect: -2,
                    KnownFact.Deed),

                new ConversationDefinition(
                    ConversationTopic.GossipThirdParty, "GossipThirdParty",
                    "traded lively outpost news with", "traded outpost news with", "got a cold shoulder over rumours from",
                    baseWeight: 18, minWarmth: 5, minTrust: 10, ChronicleIntensity.Notable, socialFill: 24f,
                    warmWarmth: 5, warmTrust: 6, warmRespect: 1,
                    neutralWarmth: 3, neutralTrust: 4, neutralRespect: 0,
                    awkwardWarmth: -2, awkwardTrust: -2, awkwardRespect: -1,
                    KnownFact.PartnerStatus),

                new ConversationDefinition(
                    ConversationTopic.HeartToHeart, "HeartToHeart",
                    "had a warm heart-to-heart with", "spoke candidly with", "cut a personal talk short with",
                    baseWeight: 24, minWarmth: 35, minTrust: 25, ChronicleIntensity.Notable, socialFill: 30f,
                    warmWarmth: 10, warmTrust: 10, warmRespect: 3,
                    neutralWarmth: 5, neutralTrust: 6, neutralRespect: 1,
                    awkwardWarmth: -3, awkwardTrust: -2, awkwardRespect: 0,
                    KnownFact.ChemistryFelt | KnownFact.Taste | KnownFact.Mood),
            };

            var byId = new ConversationDefinition[Capacity];
            foreach (var row in rows)
            {
                int id = (byte)row.Id;
                if (id == 0 || id >= Capacity) throw new ArgumentException($"ConversationTopic {row.Name} has id {id}; topics have ids 1..{Capacity - 1}.");
                if (byId[id] != null) throw new ArgumentException($"Two conversation topics have id {id}.");
                byId[id] = row;
            }
            return byId;
        }

        public static System.Collections.Generic.IReadOnlyList<ConversationDefinition> All => AllRows;

        public static ConversationDefinition Get(ConversationTopic topic) => (byte)topic < Capacity ? ById[(byte)topic] : null;

        public static string NameOf(ConversationTopic topic) => Get(topic)?.Name ?? "None";

        /// <summary>Packs topic and outcome into <see cref="ChronicleEvent.ExtraData"/> (0 remains legacy gossip).</summary>
        public static float PackExtra(ConversationTopic topic, ConversationOutcome outcome) =>
            (byte)topic * 16 + (byte)outcome;

        /// <summary>Decodes <see cref="ChronicleEvent.ExtraData"/> into topic and outcome; false when 0 (legacy gossip).</summary>
        public static bool TryUnpackExtra(float extraData, out ConversationTopic topic, out ConversationOutcome outcome)
        {
            int packed = (int)extraData;
            if (packed <= 0)
            {
                topic = ConversationTopic.None;
                outcome = ConversationOutcome.None;
                return false;
            }
            topic = (ConversationTopic)((packed >> 4) & 0x0F);
            outcome = (ConversationOutcome)(packed & 0x0F);
            return Get(topic) != null && outcome != ConversationOutcome.None;
        }

        /// <summary>Updates <see cref="AffinityRecord.TalkFlags"/> preserving sticky history flags (warm / heart-to-heart).</summary>
        public static byte UpdateTalkFlags(byte previous, ConversationTopic topic, ConversationOutcome outcome)
        {
            byte sticky = (byte)(previous & (FlagHadWarmTalk | FlagHadHeartToHeart));
            if (outcome == ConversationOutcome.Warm) sticky |= FlagHadWarmTalk;
            if (topic == ConversationTopic.HeartToHeart && outcome != ConversationOutcome.Awkward) sticky |= FlagHadHeartToHeart;
            return (byte)(sticky | (((byte)outcome & 0x03) << 4) | ((byte)topic & 0x0F));
        }

        public static ConversationTopic LastTopicOf(byte talkFlags) => (ConversationTopic)(talkFlags & 0x0F);
        public static ConversationOutcome LastOutcomeOf(byte talkFlags) => (ConversationOutcome)((talkFlags >> 4) & 0x03);

        public static bool IsHeartToHeart(ConversationTopic topic) => topic == ConversationTopic.HeartToHeart;
    }
}
