using System;
using Simpiens.Core.Session;
using Simpiens.Simulation;

namespace Simpiens.Client
{
    /// <summary>
    /// Decides when rolling 3-slot autosaves fire (Epic SHELL, SHL-2, D6).
    /// Only triggers on <see cref="OutpostSession"/> during active play (never on the Title Screen or Dev Map),
    /// and resets cleanly on session switch or load so a freshly loaded run never immediately overwrites an autosave.
    /// </summary>
    public sealed class AutosaveScheduler
    {
        private bool _initialized;
        private long _lastDawnDay;
        private long _lastCaravanVisit;

        public void Reset(long tick, uint caravanIntervalTicks)
        {
            _lastDawnDay = DawnDay(tick);
            _lastCaravanVisit = VisitIndex(tick, caravanIntervalTicks);
            _initialized = true;
        }

        public bool ShouldAutosave(AutosaveCadence cadence, string sessionId, long tick, uint caravanIntervalTicks, bool onTitleScreen)
        {
            if (cadence == AutosaveCadence.Off || onTitleScreen) return false;
            if (!string.Equals(sessionId, OutpostSession.SessionId, StringComparison.Ordinal)) return false;

            long dawnDay = DawnDay(tick);
            long visit = VisitIndex(tick, caravanIntervalTicks);
            if (!_initialized)
            {
                _lastDawnDay = dawnDay;
                _lastCaravanVisit = visit;
                _initialized = true;
                return false;
            }

            switch (cadence)
            {
                case AutosaveCadence.DailyDawn:
                    if (dawnDay > _lastDawnDay)
                    {
                        _lastDawnDay = dawnDay;
                        return true;
                    }
                    return false;

                case AutosaveCadence.EveryTwoDays:
                    if (dawnDay >= _lastDawnDay + 2)
                    {
                        _lastDawnDay = dawnDay;
                        return true;
                    }
                    return false;

                case AutosaveCadence.CaravanVisits:
                    if (caravanIntervalTicks > 0 && visit > _lastCaravanVisit)
                    {
                        _lastCaravanVisit = visit;
                        return true;
                    }
                    return false;

                default:
                    return false;
            }
        }

        /// <summary>Day number rolling over at dawn (06:00, tick 0 / 10080 / 20160...).</summary>
        private static long DawnDay(long tick) => (tick <= 0 ? 0L : tick) / DayClock.TicksPerDay + 1L;

        private static long VisitIndex(long tick, uint caravanIntervalTicks)
            => caravanIntervalTicks > 0 && tick > 0 ? tick / caravanIntervalTicks : 0L;
    }
}
