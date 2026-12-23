using System;
namespace Simpiens.Cognition.Social
{
    /// <summary>
    /// Relationship stage between two crawlers (Epic LIFE-2, Q1/L6), stored in byte 5 of <see cref="AffinityRecord"/>
    /// (previously zeroed padding, keeping the struct 12 bytes and save format 17 unchanged). Never reuse ids.
    /// </summary>
    public enum BondStage : byte
    {
        None = 0,
        Acquaintance = 1,
        Friend = 2,
        CloseFriend = 3,
        Rival = 4,
        Courting = 5,
        Partner = 6,
        ExPartner = 7,
        Bereaved = 8
    }

    /// <summary>
    /// Social facts learned about a specific peer through conversations, rumours, or gifting (Epic LIFE-2, L4/L5),
    /// stored in byte 6 of <see cref="AffinityRecord"/>. Zero means nothing learned yet.
    /// </summary>
    [Flags]
    public enum KnownFact : byte
    {
        None = 0,
        Taste = 1 << 0,
        Passion = 1 << 1,
        Want = 1 << 2,
        Mood = 1 << 3,
        PartnerStatus = 1 << 4,
        Deed = 1 << 5,
        Gifted = 1 << 6,
        ChemistryFelt = 1 << 7
    }

    /// <summary>
    /// A zero-allocation, 12-byte unmanaged stack struct representing an agent's bilateral opinion of another entity.
    /// Operates across four orthogonal psychological axes plus LIFE-2 per-peer social state (stage, known facts, talk flags):
    /// - Warmth (-100 to +100): Affection, camaraderie, and altruism vs. hatred, animosity, and disgust.
    /// - Trust (-100 to +100): Reliability, honesty, and predictability vs. treachery, suspicion, and deceit.
    /// - Fear (0 to 100): Physical dread, intimidation, and terror vs. confidence, equality, or dominance.
    /// - Respect (-100 to +100): Admiration, prestige, and recognized competence vs. contempt, derision, and pity.
    /// </summary>
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public readonly struct AffinityRecord : IEquatable<AffinityRecord>
    {
        public readonly sbyte Warmth;
        public readonly sbyte Trust;
        public readonly sbyte Fear;
        public readonly sbyte Respect;
        public readonly byte InteractionCount;
        public readonly BondStage Stage;
        public readonly KnownFact KnownFacts;
        public readonly byte TalkFlags;
        public readonly uint LastInteractionTick;

        public static readonly AffinityRecord Neutral = new AffinityRecord(0, 0, 0, 0, 0, 0);

        public AffinityRecord(sbyte warmth, sbyte trust, sbyte fear, sbyte respect, byte interactionCount, uint lastInteractionTick)
            : this(warmth, trust, fear, respect, interactionCount, lastInteractionTick, BondStage.None, KnownFact.None, 0)
        {
        }

        public AffinityRecord(sbyte warmth, sbyte trust, sbyte fear, sbyte respect, byte interactionCount, uint lastInteractionTick,
            BondStage stage, KnownFact knownFacts, byte talkFlags)
        {
            Warmth = (sbyte)SimMath.Clamp(warmth, -100, 100);
            Trust = (sbyte)SimMath.Clamp(trust, -100, 100);
            Fear = (sbyte)SimMath.Clamp(fear, 0, 100);
            Respect = (sbyte)SimMath.Clamp(respect, -100, 100);
            InteractionCount = interactionCount;
            Stage = stage;
            KnownFacts = knownFacts;
            TalkFlags = talkFlags;
            LastInteractionTick = lastInteractionTick;
        }

        public bool IsTrusted => Trust >= 20;
        public bool IsDistrusted => Trust <= -20;
        public bool IsFeared => Fear >= 40;
        public bool IsWarm => Warmth >= 20;
        public bool IsHostile => Warmth <= -20;
        public bool IsRespected => Respect >= 30;
        public bool IsDisrespected => Respect <= -20;
        public bool HasKnownFact(KnownFact fact) => (KnownFacts & fact) == fact;

        /// <summary>
        /// Produces a mutated copy reflecting an interaction event with clamped bounded axes, preserving LIFE-2 social state.
        /// </summary>
        public AffinityRecord WithInteraction(sbyte deltaWarmth, sbyte deltaTrust, sbyte deltaFear, sbyte deltaRespect, uint currentTick)
        {
            int newWarmth = SimMath.Clamp(Warmth + deltaWarmth, -100, 100);
            int newTrust = SimMath.Clamp(Trust + deltaTrust, -100, 100);
            int newFear = SimMath.Clamp(Fear + deltaFear, 0, 100);
            int newRespect = SimMath.Clamp(Respect + deltaRespect, -100, 100);
            byte newCount = InteractionCount < byte.MaxValue ? (byte)(InteractionCount + 1) : byte.MaxValue;

            return new AffinityRecord((sbyte)newWarmth, (sbyte)newTrust, (sbyte)newFear, (sbyte)newRespect, newCount, currentTick, Stage, KnownFacts, TalkFlags);
        }

        public AffinityRecord WithStage(BondStage stage) =>
            new AffinityRecord(Warmth, Trust, Fear, Respect, InteractionCount, LastInteractionTick, stage, KnownFacts, TalkFlags);

        public AffinityRecord WithKnownFact(KnownFact fact) =>
            new AffinityRecord(Warmth, Trust, Fear, Respect, InteractionCount, LastInteractionTick, Stage, KnownFacts | fact, TalkFlags);

        public AffinityRecord WithSocialState(BondStage stage, KnownFact knownFacts, byte talkFlags) =>
            new AffinityRecord(Warmth, Trust, Fear, Respect, InteractionCount, LastInteractionTick, stage, knownFacts, talkFlags);

        /// <summary>
        /// Slowly decays extreme emotional valences back toward the baseline neutral state over elapsed simulation ticks.
        /// </summary>
        /// <summary>Ticks per step of 5 toward neutral, before the day's pace sets its own (Epic 10 Part 2, T4.3).</summary>
        public const uint DefaultRegressionPeriod = 1000;

        public AffinityRecord RegressTowardNeutral(uint currentTick, uint regressionPeriod = DefaultRegressionPeriod)
        {
            if (currentTick <= LastInteractionTick || regressionPeriod == 0)
            {
                return this;
            }

            uint elapsedTicks = currentTick - LastInteractionTick;
            uint intervals = elapsedTicks / regressionPeriod;
            if (intervals == 0)
            {
                return this;
            }

            int decayAmount = (int)intervals * 5;

            int newWarmth = RegressValue(Warmth, decayAmount);
            int newTrust = RegressValue(Trust, decayAmount);
            int newFear = SimMath.Max(0, Fear - decayAmount);
            int newRespect = RegressValue(Respect, decayAmount);

            uint remainder = elapsedTicks % regressionPeriod;
            uint newTick = currentTick - remainder;

            return new AffinityRecord((sbyte)newWarmth, (sbyte)newTrust, (sbyte)newFear, (sbyte)newRespect, InteractionCount, newTick, Stage, KnownFacts, TalkFlags);
        }

        private static int RegressValue(sbyte value, int amount)
        {
            if (value > 0)
            {
                return SimMath.Max(0, value - amount);
            }
            if (value < 0)
            {
                return SimMath.Min(0, value + amount);
            }
            return 0;
        }

        public bool Equals(AffinityRecord other)
        {
            return Warmth == other.Warmth &&
                   Trust == other.Trust &&
                   Fear == other.Fear &&
                   Respect == other.Respect &&
                   InteractionCount == other.InteractionCount &&
                   Stage == other.Stage &&
                   KnownFacts == other.KnownFacts &&
                   TalkFlags == other.TalkFlags &&
                   LastInteractionTick == other.LastInteractionTick;
        }

        public override bool Equals(object obj) => obj is AffinityRecord other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)Warmth;
                hash = (hash * 397) ^ (int)Trust;
                hash = (hash * 397) ^ (int)Fear;
                hash = (hash * 397) ^ (int)Respect;
                hash = (hash * 397) ^ (int)InteractionCount;
                hash = (hash * 397) ^ (int)Stage;
                hash = (hash * 397) ^ (int)KnownFacts;
                hash = (hash * 397) ^ (int)TalkFlags;
                hash = (hash * 397) ^ (int)LastInteractionTick;
                return hash;
            }
        }

        public static bool operator ==(AffinityRecord left, AffinityRecord right) => left.Equals(right);
        public static bool operator !=(AffinityRecord left, AffinityRecord right) => !left.Equals(right);

        public override string ToString()
        {
            return $"[Affinity: Warmth={Warmth}, Trust={Trust}, Fear={Fear}, Respect={Respect} | Count={InteractionCount}, Tick={LastInteractionTick}]";
        }
    }
}
