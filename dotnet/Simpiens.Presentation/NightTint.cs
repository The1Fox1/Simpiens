using Simpiens.Simulation;

namespace Simpiens.Presentation
{
    /// <summary>
    /// The night (Epic PLACES plan 4, N.1, D7; the epic's F3): presentation only, from the frames' tick. None by day (06:00 to 18:00);
    /// dusk deepens from 18:00 to 21:00; night holds from 21:00 to 05:00; dawn lifts it by 06:00. At its deepest the world is laid
    /// under a deep blue at <see cref="MaxAlpha"/>, light enough that crawlers and labels read; the labels and the dashboard are drawn
    /// over it, untinted.
    /// </summary>
    public static class NightTint
    {
        public const int DuskFrom = 18 * 60, NightFrom = 21 * 60, NightTo = 5 * 60, DawnBy = 6 * 60;

        /// <summary>The shade's opacity at the night's deepest.</summary>
        public const float MaxAlpha = 0.55f;

        /// <summary>The night's colour: a deep blue.</summary>
        public static readonly Rgba32 Colour = new Rgba32(16, 20, 54, 255);

        /// <summary>2D lightmap ambient colours across the 24-hour cycle (Epic ATMOSPHERE, ATM-1).</summary>
        public static readonly Rgba32 DayAmbient = new Rgba32(255, 255, 255, 255);
        public static readonly Rgba32 DuskAmbient = new Rgba32(214, 166, 128, 255);
        public static readonly Rgba32 NightAmbient = new Rgba32(66, 76, 122, 255);
        public static readonly Rgba32 DawnAmbient = new Rgba32(186, 174, 204, 255);

        /// <summary>The minute of the day at <paramref name="tick"/>, with its fraction (tick 0 is 06:00).</summary>
        public static float MinuteOf(long tick)
        {
            if (tick < 0) tick = 0;
            long inDay = tick % DayClock.TicksPerDay;
            float minute = DayClock.StartMinute + inDay / (float)DayClock.TicksPerMinute;
            return minute >= DayClock.MinutesPerDay ? minute - DayClock.MinutesPerDay : minute;
        }

        /// <summary>How deep the night is at <paramref name="minute"/> of the day, 0 (day) to 1 (night), easing through dusk and dawn.</summary>
        public static float Darkness(float minute)
        {
            if (minute >= DawnBy && minute < DuskFrom) return 0f;
            if (minute >= DuskFrom && minute < NightFrom) return Ease((minute - DuskFrom) / (NightFrom - DuskFrom));
            if (minute >= NightTo && minute < DawnBy) return Ease(1f - (minute - NightTo) / (DawnBy - NightTo));
            return 1f;
        }

        /// <summary>How deep the night is at <paramref name="tick"/>.</summary>
        public static float DarknessAt(long tick) => Darkness(MinuteOf(tick));

        /// <summary>The shade's colour at <paramref name="tick"/>: the night's colour at its opacity; clear by day.</summary>
        public static Rgba32 ShadeAt(long tick)
        {
            float darkness = DarknessAt(tick);
            return new Rgba32(Colour.R, Colour.G, Colour.B, (byte)SimMath.RoundToInt(darkness * MaxAlpha * 255f));
        }

        /// <summary>2D lightmap ambient colour at <paramref name="minute"/> of the day.</summary>
        public static Rgba32 Ambient(float minute)
        {
            if (minute >= DawnBy && minute < DuskFrom) return DayAmbient;
            if (minute >= DuskFrom && minute < NightFrom)
            {
                float p = (minute - DuskFrom) / (NightFrom - DuskFrom);
                return p < 0.5f
                    ? LerpColour(DayAmbient, DuskAmbient, Ease(p * 2f))
                    : LerpColour(DuskAmbient, NightAmbient, Ease((p - 0.5f) * 2f));
            }
            if (minute >= NightTo && minute < DawnBy)
            {
                float p = (minute - NightTo) / (DawnBy - NightTo);
                return p < 0.5f
                    ? LerpColour(NightAmbient, DawnAmbient, Ease(p * 2f))
                    : LerpColour(DawnAmbient, DayAmbient, Ease((p - 0.5f) * 2f));
            }
            return NightAmbient;
        }

        /// <summary>2D lightmap ambient colour at <paramref name="tick"/>.</summary>
        public static Rgba32 AmbientAt(long tick) => Ambient(MinuteOf(tick));

        private static Rgba32 LerpColour(Rgba32 a, Rgba32 b, float t) => new Rgba32(
            (byte)SimMath.RoundToInt(a.R + (b.R - a.R) * t),
            (byte)SimMath.RoundToInt(a.G + (b.G - a.G) * t),
            (byte)SimMath.RoundToInt(a.B + (b.B - a.B) * t),
            255);

        private static float Ease(float t) => t <= 0f ? 0f : t >= 1f ? 1f : t * t * (3f - 2f * t);
    }
}
