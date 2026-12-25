using System;
using System.Collections.Generic;
using Simpiens.Intervention;
using Simpiens.Simulation;
using Simpiens.Simulation.Life;

namespace Simpiens.Hosting
{
    /// <summary>
    /// A scripted player for resident petitions (Epic LIFE-3, L7.5): acts exclusively through the typed command
    /// <see cref="InfluenceEvent.CreateAnswerPetition"/>, watching living non-drifter crawlers for open petitions and
    /// answering at most one per tick with a retry backoff if a grant is refused (e.g., unaffordable or full).
    /// </summary>
    public sealed class PetitionPlayer
    {
        public const string SourceId = "PetitionPlayer";
        public const long DefaultRetryBackoffTicks = 240;

        private readonly LocalSimulation _sim;
        private readonly IPlayerInterventionService _commands;
        private readonly bool _grant;
        private readonly long _retryBackoffTicks;
        private readonly Dictionary<EntityId, long> _lastAttempt = new Dictionary<EntityId, long>(16);
        private EntityId _pendingCrawler;
        private bool _hasPending;

        public PetitionPlayer(LocalSimulation sim, bool grant = true, long retryBackoffTicks = DefaultRetryBackoffTicks)
        {
            _sim = sim ?? throw new ArgumentNullException(nameof(sim));
            _commands = (IPlayerInterventionService)sim.Services.GetService(typeof(IPlayerInterventionService));
            _grant = grant;
            _retryBackoffTicks = Math.Max(1L, retryBackoffTicks);
            sim.Host.TickCompleted += Act;
        }

        /// <summary>Total petition answers queued, total confirmed granted, and tick of the first queued answer (-1 until one is sent).</summary>
        public int Answered { get; private set; }
        public int Granted { get; private set; }
        public long FirstAnswerTick { get; private set; } = -1;

        public void Stop() => _sim.Host.TickCompleted -= Act;

        private void Act(long tick)
        {
            if (_commands == null) return;
            var crawlers = _sim.Host.CrawlerStates;

            // Observe the outcome of the previous tick's answer command before sending another
            if (_hasPending)
            {
                _hasPending = false;
                for (int i = 0; i < crawlers.Count; i++)
                {
                    if (crawlers[i].AgentId != _pendingCrawler) continue;
                    var state = crawlers[i].Life.PetitionState;
                    if (!crawlers[i].Life.HasOpenPetition && state == PetitionState.Granted) Granted++;
                    break;
                }
                _pendingCrawler = default;
            }

            for (int i = 0; i < crawlers.Count; i++)
            {
                var crawler = crawlers[i];
                if (crawler.HasLeft || crawler.IsDrifter || !crawler.Life.HasOpenPetition) continue;
                if (_lastAttempt.TryGetValue(crawler.AgentId, out long last) && tick - last < _retryBackoffTicks) continue;

                _commands.QueueInfluence(InfluenceEvent.CreateAnswerPetition(SourceId, crawler.AgentId, _grant));
                _lastAttempt[crawler.AgentId] = tick;
                _pendingCrawler = crawler.AgentId;
                _hasPending = true;
                Answered++;
                if (FirstAnswerTick < 0) FirstAnswerTick = tick;
                return;
            }
        }
    }
}
