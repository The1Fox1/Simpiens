namespace Simpiens.Simulation.Creatures
{
    /// <summary>
    /// Pure Dragon's Dogma-style day/night activity multipliers for creatures (Epic LIFE-3, L8.0–L8.1, Q5, A1).
    /// Zero allocations and zero saved state: active vs tucked-in state derives strictly from <see cref="DayClock.HourOfDay(long)"/>
    /// and the creature's <see cref="CreatureDefinition"/>.
    /// </summary>
    public static class CreatureCycleRules
    {
        /// <summary>First hour of night (20:00) and first hour of day (06:00).</summary>
        public const int NightStartHour = 20;
        public const int DayStartHour = 6;

        /// <summary>Off-cycle (tucked-in) multipliers: long rests, tight home-hugging roam, reduced sight (never blind).</summary>
        public const float OffCycleRestFactor = 3.0f;
        public const float OffCycleRoamShare = 0.15f;
        public const float OffCycleSightFactor = 0.55f;

        /// <summary>Active diurnal daytime multipliers.</summary>
        public const float ActiveDiurnalRoamShare = 0.60f;

        /// <summary>Active nocturnal nighttime multipliers: quick rest, wide prowl, sharper night sight &amp; expanded hunting leash outside safe hub.</summary>
        public const float ActiveNocturnalRestFactor = 0.5f;
        public const float ActiveNocturnalRoamShare = 0.85f;
        public const float ActiveNocturnalSightFactor = 1.35f;
        public const float ActiveNocturnalLeashFactor = 1.50f;

        /// <summary>True during night hours (20:00–05:59).</summary>
        public static bool IsNightHour(int hour) => hour >= NightStartHour || hour < DayStartHour;

        /// <summary>True when <paramref name="cycle"/> is in its tucked-in / dormant hours.</summary>
        public static bool IsOffCycle(ActivityCycle cycle, int hour) => cycle switch
        {
            ActivityCycle.Diurnal => IsNightHour(hour),
            ActivityCycle.Nocturnal => !IsNightHour(hour),
            _ => false,
        };

        /// <summary>True when a nocturnal kind is in its active night hours.</summary>
        public static bool IsActiveNocturnal(ActivityCycle cycle, int hour) => cycle == ActivityCycle.Nocturnal && IsNightHour(hour);

        /// <summary>True when this creature actively stalks crawlers caught outside safe hub zones at night.</summary>
        public static bool IsNightHunting(CreatureDefinition kind, bool isNamed, int hour)
        {
            if (kind == null || !IsNightHour(hour)) return false;
            return kind.NightHunter || (isNamed && kind.Cycle == ActivityCycle.Nocturnal);
        }

        /// <summary>Sight range multiplier for <paramref name="cycle"/> at <paramref name="hour"/>.</summary>
        public static float SightFactor(ActivityCycle cycle, int hour)
        {
            if (IsOffCycle(cycle, hour)) return OffCycleSightFactor;
            if (IsActiveNocturnal(cycle, hour)) return ActiveNocturnalSightFactor;
            return 1.0f;
        }

        /// <summary>Rest duration multiplier for <paramref name="cycle"/> at <paramref name="hour"/>.</summary>
        public static float RestFactor(ActivityCycle cycle, int hour)
        {
            if (IsOffCycle(cycle, hour)) return OffCycleRestFactor;
            if (IsActiveNocturnal(cycle, hour)) return ActiveNocturnalRestFactor;
            return 1.0f;
        }

        /// <summary>Roam radius share of effective leash for <paramref name="cycle"/> at <paramref name="hour"/>.</summary>
        public static float RoamShare(ActivityCycle cycle, int hour)
        {
            if (IsOffCycle(cycle, hour)) return OffCycleRoamShare;
            if (IsActiveNocturnal(cycle, hour)) return ActiveNocturnalRoamShare;
            if (cycle == ActivityCycle.Diurnal) return ActiveDiurnalRoamShare;
            return CreatureService.RoamShareOfLeash;
        }

        /// <summary>Leash multiplier for <paramref name="kind"/> at <paramref name="hour"/> (expanded for active nocturnal &amp; night-hunting kinds).</summary>
        public static float LeashFactor(CreatureDefinition kind, bool isNamed, int hour)
        {
            if (kind == null) return 1.0f;
            if (IsActiveNocturnal(kind.Cycle, hour) || IsNightHunting(kind, isNamed, hour))
                return ActiveNocturnalLeashFactor;
            return 1.0f;
        }

        /// <summary>Effective sight distance in world units.</summary>
        public static float EffectiveSight(CreatureDefinition kind, int hour) =>
            kind != null ? kind.Sight * SightFactor(kind.Cycle, hour) : 0f;

        /// <summary>Effective leash radius in world units.</summary>
        public static float EffectiveLeash(CreatureDefinition kind, bool isNamed, int hour) =>
            kind != null ? kind.Leash * LeashFactor(kind, isNamed, hour) : 0f;
    }
}
