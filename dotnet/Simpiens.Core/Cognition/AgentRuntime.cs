using Simpiens.Diagnostics;
using ZLogger;
using System;
using System.Collections.Generic;
using System.Threading;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Evaluators;
using Simpiens.Cognition.Groups;
using Simpiens.Cognition.Planning;
using Simpiens.Entities;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Cognition.Inventory;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Spatial;

namespace Simpiens.Cognition
{
    /// <summary>
    /// One crawler's tick, engine-free (Epic CORE C5): its drives and emotion timers, group membership, reflexive
    /// pre-emption, the dispatch of its next decision, and perception while it is busy. It used to live in the
    /// <c>AutonomousAgent</c> MonoBehaviour, which also copied the rendered transform into the simulation's position
    /// every tick (ROADMAP §1A.2 #16); now the simulation owns the position and views only read it. Main thread.
    /// </summary>
    public sealed class AgentRuntime : IDisposable
    {
        public const int DefaultVisionRadius = 6;

        /// <summary>Ticks between looks around while carrying out an intent (walking, harvesting, sleeping).</summary>
        public const uint BusyPerceptionIntervalTicks = 5;

        public const float FixedTickDeltaTime = 0.1f;

        private readonly ISpatialPartition _spatialPartition;
        private readonly ICognitiveEvaluator[] _evaluators;
        private readonly ISimulationManager _simulationManager;
        private readonly ISimulationClock _clock;
        private readonly IGoapPlanner _planner;
        private readonly ActionGraph _actionGraph;
        private readonly List<GoapGoal> _goals;
        private readonly IAgentCognitionService _cognitionService;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private long _lastBusyPerceptionTick = -BusyPerceptionIntervalTicks;
        private bool _disposed;

        /// <summary>The fallen mate the guild last sent it for that it answered (Epic 10 Part 3, K7.2c): it drops what it does once per order.</summary>
        private EntityId _answeredCarry;

        /// <summary>The tick before which its intention needn't be looked at again (Epic LIFE-1 plan 3, G.2): the next waking once drawn.</summary>
        private long _intentionCheckAt;

        /// <summary>True once it answered its clear's fight (Epic 10 Part 3, K8.2b): it drops its march once, to fight as its weapon fights.</summary>
        private bool _answeredFight;

        public AgentRuntime(
            AgentState state,
            ISpatialPartition spatialPartition,
            ICognitiveEvaluator[] evaluators,
            ISimulationManager simulationManager,
            ISimulationClock clock,
            IGoapPlanner planner = null,
            ActionGraph actionGraph = null,
            List<GoapGoal> goals = null,
            IAgentCognitionService cognitionService = null)
        {
            State = state ?? throw new ArgumentNullException(nameof(state));
            _spatialPartition = spatialPartition;
            _evaluators = evaluators;
            _simulationManager = simulationManager;
            _clock = clock;
            _planner = planner;
            _actionGraph = actionGraph;
            _goals = goals;
            _cognitionService = cognitionService ?? new AgentCognitionService();

            _simulationManager?.Agents?.RegisterAgent(State);
        }

        public AgentState State { get; }

        public EntityId AgentId => State.AgentId;

        /// <summary>Current logical tick, or -1 without a clock (headless). Read-only, for views.</summary>
        public long CurrentSimTick => _clock != null ? _clock.CurrentTick : -1;

        public bool IsDisposed => _disposed;

        /// <summary>One fixed tick of this crawler, after the simulation's own tick.</summary>
        public void Tick(long currentTick)
        {
            if (_disposed) return;
            if (_simulationManager != null && _simulationManager.IsPaused) return;
            if (_clock != null && _clock.IsPaused) return;

            // Advance biological drives and emotion timers on fixed logical tick dt
            var day = _simulationManager != null ? _simulationManager.Economy.Day : Simpiens.Simulation.Economy.EconomyTuning.Default.Day;
            bool wasCollapsed = State.IsExhaustionCollapsed;
            State.Tick(FixedTickDeltaTime, day);
            if (State.Memory != null) State.Memory.TrustFadeTicks = day.TrustFadeTicks;

            // Keep the crawler's copy of its memberships synced with the authoritative group registry (cognition reads the copy)
            if (_simulationManager?.Groups != null)
            {
                State.Memberships = _simulationManager.Groups.GetMemberships(State.AgentId);
            }
            // And of its part in the guild's expedition (Epic 10 G5)
            State.Expedition = _simulationManager?.Guild != null ? _simulationManager.Guild.OrderFor(State.AgentId, Simpiens.Simulation.Skills.CallingTable.RoleOf(State.Traits.Calling)) : default; // its calling's role (Epic 11, S5.4)
            // And of its station's work, on shift (Epic 10 Part 2, W1.3)
            State.Station = _simulationManager?.Workshops != null ? _simulationManager.Workshops.OrderFor(State.AgentId, (uint)currentTick) : default;
            // And of an order it is to serve at a business's tables, on shift at its bar (Epic PLACES plan 3, V.2)
            if (State.Station.IsActive && _simulationManager?.Businesses != null) State.Station = State.Station.WithServe(_simulationManager.Businesses.ServeFor(State.AgentId));
            // And of the bunk the guild keeps for it (Epic 10 Part 2, W5.2)
            State.Bunk = _simulationManager?.Guild != null ? _simulationManager.Guild.KeptBunkFor(State.AgentId) : default;

            // Danger (Epic 10 G2): a hazard sector takes health; at 0 the crawler is downed. Getting up again is the state's.
            // Equipment's resistance stops part of the damage: hazard gear's against any hazard (G3), a respirator's or a hard
            // hat's against its kind (Epic 10 Part 2, W3, D47); equipment that wears per hazard tick
            // loses a unit for every tick in danger, and at 0 it is gone
            TellLegend(currentTick);

            bool wasDowned = State.IsDowned;
            var hazard = Vitality.HazardAt(_spatialPartition?.GetActiveSnapshot()?.Map, State.Position);
            State.HurtThisTick = 0f;
            if (hazard.IsHazardous)
            {
                State.Activity.HazardTicks++;
                var inventory = State.Inventory;
                float resistance = CrawlerStats.HazardResistance(inventory, hazard.Kind);
                bool geared = resistance > 0f;
                float damagePerSecond = geared ? (float)(hazard.DamagePerSecond * (float)(1f - resistance)) : hazard.DamagePerSecond;
                damagePerSecond *= Simpiens.Simulation.Skills.CrawlerSkills.ScoutHazardScale(State);
                float before = State.Health;
                State.Health = SimMath.Max(0f, (float)(State.Health - (float)(damagePerSecond * FixedTickDeltaTime)));
                float taken = before - State.Health;
                State.HurtThisTick = taken;
                State.Activity.HazardDamage += taken;
                if (geared)
                {
                    State.Activity.GearedHazardTicks++;
                    State.Activity.GearedHazardDamage += taken;
                }
                // Every piece that wears by exposure wears, whichever slot it is in (Epic 10 Part 3, K1.3): a hard hat and
                // hazard gear worn together both
                if (inventory != null)
                {
                    System.Span<Simpiens.Simulation.Economy.ItemType> broke = stackalloc Simpiens.Simulation.Economy.ItemType[EquipmentSlots.Capacity];
                    inventory.WearBy(WearRule.PerHazardTick, broke, out int brokeCount);
                    for (int b = 0; b < brokeCount && b < broke.Length; b++)
                    {
                        State.Activity.GearWornOut++;
                        SimLog.Drives.ZLogInformation($"{SimLog.Agent(State.AgentId)}'s {ItemCatalog.NameOf(broke[b])} wore out in {hazard.Kind} at {State.Position}");
                        RecordStory(ChronicleEventType.GearWornOut, ChronicleIntensity.Notable);
                    }
                }
                if (State.Health <= 0f && !State.IsDowned)
                {
                    State.IsDowned = true;
                    State.DownedBy = Simpiens.Simulation.DeathCause.Hazard; // what it dies of, if it bleeds out (Epic 10 Part 3, K5.1)
                    State.DownedDetail = (byte)hazard.Kind;
                    State.Activity.TimesDowned++;
                    SimLog.Drives.ZLogInformation($"{SimLog.Agent(State.AgentId)} was downed by {hazard.Kind} at {State.Position}");
                    RecordStory(ChronicleEventType.CrawlerDowned, ChronicleIntensity.Crisis);
                }
            }
            if (wasDowned && !State.IsDowned) RecordStory(ChronicleEventType.CrawlerRecovered, ChronicleIntensity.Notable);
            bool hurtInDanger = !State.IsDowned && hazard.IsHazardous && State.Health < Vitality.RetreatBelow;
            // Tending to itself; resting counts only out of danger (a downed crawler must not rest in a hazard sector)
            bool tending = State.CurrentIntent is RetreatIntent || State.CurrentIntent is TreatWoundsIntent || State.CurrentIntent is SleepAtBunkIntent
                || (State.CurrentIntent is IdleIntent && (!hazard.IsHazardous || State.IsCollapsed)); // collapsed, it lies where it fell (Epic 10 Part 3, K5.1)

            // Struck by a creature (Epic 10 Part 3, K2.3, D19): on its feet, it drops what it does and flees, or fights back (K3.3)
            bool struck = !State.IsDowned && Vitality.StruckRecently(State.StruckAtTick, (uint)currentTick);

            // Reflexive preemption check
            bool emergencyExhaustion = State.Energy <= MentalBreakEvaluator.ExhaustionThreshold;
            bool emergencyStarvation = State.Hunger >= MentalBreakEvaluator.StarvationThreshold && !State.HasFoodInInventory && !State.HasKnownFood();

            if (emergencyExhaustion)
            {
                State.IsExhaustionCollapsed = true;
                State.VisualState = AgentVisualState.Resting;
            }
            if (!wasCollapsed && State.IsExhaustionCollapsed) State.Think(Simpiens.Simulation.Life.Thought.SleptOnTheFloor, (uint)currentTick); // collapsed where it stood (Epic LIFE-1, L1.2)
            FeelMood(currentTick);
            if (State.JustWoke)
            {
                // Woken: old wants run out, and a new one may arise (Epic LIFE-1 plan 2, W.2, D20)
                State.JustWoke = false;
                State.ExpireWants((uint)currentTick);
                if (_simulationManager != null) Wanting.OnWaking(State, _spatialPartition?.GetActiveSnapshot(), _simulationManager.Economy, _simulationManager.Seed, (uint)currentTick);
            }
            // Its intention for the day (Epic LIFE-1 plan 3, R.7, D34): once a routine day, awake outside its night, after a new
            // want may have arisen
            if (_simulationManager != null && currentTick >= _intentionCheckAt && State.IntentionDue((uint)currentTick, out long routineDay))
            {
                var economy = _simulationManager.Economy ?? Simpiens.Simulation.Economy.EconomyTuning.Default;
                int target = Simpiens.Cognition.Planning.Rhythm.PurseTarget(economy, State.Personality, State.Life, _spatialPartition?.GetActiveSnapshot());
                bool partnerResting = false;
                if (State.Life.HasPartner)
                {
                    var partner = _simulationManager.Agents?.GetAgent(State.Life.PartnerId);
                    partnerResting = partner != null && !partner.HasLeft && partner.IntentionAt((uint)currentTick) == Simpiens.Simulation.Life.DayIntention.Rest;
                }
                var intention = State.DrawIntention(routineDay, (uint)currentTick, _simulationManager.Seed, economy.Life.Rhythm, target, partnerResting);
                // A day off begun with a work plan in hand (awake at its waking hour, as on the first morning) drops it, so it chooses
                // afresh under the day off and walks into no danger on a working day's plan (plan 3's R.8, D35); orders are kept
                if (intention == Simpiens.Simulation.Life.DayIntention.Rest && State.HasActivePlan && State.ActiveGoal != null
                    && State.ActiveGoal.Family == Simpiens.Cognition.Planning.ActivityFamily.Work && !State.IsEvaluating)
                {
                    _simulationManager.AbortIntent(State.AgentId);
                    State.AbortActivePlan();
                    State.CurrentIntent = null;
                    State.HasActiveIntent = false;
                }
            }
            // Drawn for this routine day (or none due): not looked at again until the next waking, a cache of what the routine says (unsaved,
            // so a load looks again and finds the same)
            if (_simulationManager != null && currentTick >= _intentionCheckAt && State.Life.IntentionDay != 0)
            {
                var routine = State.RoutineAt((uint)currentTick);
                if (State.Life.IntentionDay == routine.Day + 1) _intentionCheckAt = routine.NextWake;
            }
            // A member keeping to its orders on its day off is called in (plan 3's R.9, D36)
            if (State.CallInIfKeepingOrders((uint)currentTick))
                SimLog.Cognition.ZLogDebug($"{SimLog.Agent(State.AgentId)} was called in from its day off to keep its orders");

            // Sent for a fallen mate (Epic 10 Part 3, K7.2c, D42): once its last decision has landed, it drops what it does
            var carry = State.Expedition.Carry;
            bool sentToCarry = !State.IsDowned && carry != default && carry != _answeredCarry && !State.IsEvaluating;
            // The clear's fight begun (K8.2b): it leaves its march to the lair's heart once, so a shooter holds off at range
            if (!State.Expedition.IsFighting) _answeredFight = false;
            bool toTheFight = !State.IsDowned && State.Expedition.IsFighting && !_answeredFight && !State.IsEvaluating;

            bool shouldPreempt = false;
            if (emergencyExhaustion && !(State.CurrentIntent is IdleIntent))
            {
                shouldPreempt = true;
            }
            else if (struck && !(State.CurrentIntent is FleeIntent) && !(State.CurrentIntent is FightIntent) && !(State.CurrentIntent is HuntIntent) // a hunter struck hunts on (K6.2)
                && !(State.Expedition.IsActive && (State.CurrentIntent is CarryIntent || State.CurrentIntent is GiveMedicineIntent))) // a mate's rescue under orders goes on (K7.2c)
            {
                // Before hunger: a crawler that starves while it is bitten runs first and eats after
                shouldPreempt = true;
            }
            else if (sentToCarry)
            {
                _answeredCarry = carry;
                shouldPreempt = !(State.CurrentIntent is CarryIntent) && !(State.CurrentIntent is GiveMedicineIntent);
            }
            else if (toTheFight)
            {
                _answeredFight = true;
                shouldPreempt = !(State.CurrentIntent is HuntIntent) && !(State.CurrentIntent is FightIntent) && !(State.CurrentIntent is FleeIntent)
                    && !(State.CurrentIntent is CarryIntent) && !(State.CurrentIntent is GiveMedicineIntent);
            }
            else if (emergencyStarvation && !(State.CurrentIntent is PanicIntent) && !tending)
            {
                // Not while it tends to itself: a starving crawler retreating from a hazard sector was stopped every tick
                // and stayed in it all day (Epic 10 G2)
                shouldPreempt = true;
            }
            else if ((State.IsDowned || hurtInDanger) && !tending)
            {
                if (hurtInDanger) State.Activity.Retreats++;
                shouldPreempt = true;
            }

            if (State.HasActiveIntent && shouldPreempt)
            {
                if (_simulationManager != null)
                {
                    _simulationManager.AbortIntent(State.AgentId);
                }
                State.AbortActivePlan();
                State.CurrentIntent = null;
                State.HasActiveIntent = false;

                if (State.IsExhaustionCollapsed)
                {
                    State.VisualState = AgentVisualState.Resting;
                }
                else if (emergencyStarvation && State.TantrumTimer <= 0f)
                {
                    State.VisualState = AgentVisualState.Panicking;
                }

                if (!State.IsEvaluating)
                {
                    BeginEvaluation();
                }
                return;
            }

            if (!State.IsEvaluating && State.HasActiveIntent)
            {
                PerceiveWhileBusy();
                return;
            }
            if (State.IsEvaluating) return;

            BeginEvaluation();
        }

        private void BeginEvaluation()
        {
            _cognitionService?.BeginEvaluation(
                State,
                _spatialPartition,
                _simulationManager,
                _clock,
                _planner,
                _actionGraph,
                _goals,
                _evaluators,
                _cts.Token);
        }

        public bool HasKnownFood()
        {
            return State.HasKnownFood(_clock != null ? (uint)_clock.CurrentTick : 0);
        }

        /// <summary>A tantrum, recorded in the chronicle.</summary>
        public void TriggerTantrumVisual(float timestamp = 0f)
        {
            State.TriggerTantrumVisual(timestamp);
            RecordStory(ChronicleEventType.TantrumStarted, ChronicleIntensity.Dramatic);
        }

        /// <summary>
        /// Mood's weight on frustration (Epic LIFE-1, L1.4, D9): a breaking or low mood adds to it a game hour, a good or happy
        /// one eases it, as the session's life tuning says; held from 0 to 100. Frustration weighs against compliance, so an
        /// unhappy crawler defies orders sooner, and shows on its face.
        /// </summary>
        private void FeelMood(long currentTick)
        {
            var life = _simulationManager != null ? _simulationManager.Economy.Life : Simpiens.Simulation.Economy.EconomyTuning.Default.Life;
            var band = Simpiens.Simulation.Life.MoodRules.BandOf(Simpiens.Simulation.Life.MoodRules.Of(State.Needs, State.Health, State.IsDowned, State.Life, currentTick));
            float perHour = life.MoodFrustrationPerHour(band);
            if (perHour == 0f) return;
            State.Frustration = SimMath.Clamp(State.Frustration + DayClock.PerSecond(perHour) * FixedTickDeltaTime, 0f, 100f);
        }

        /// <summary>An exhaustion collapse, recorded in the chronicle.</summary>
        public void CollapseFromExhaustion()
        {
            State.CollapseFromExhaustion();
            RecordStory(ChronicleEventType.ExhaustionCollapsed, ChronicleIntensity.Crisis);
        }

        // What its traits record has changed that the chronicle hasn't been told (Epic 11, S6.1): told once, here, on the main thread
        private void TellLegend(long currentTick)
        {
            var traits = State.Traits;
            if (traits.News == Simpiens.Simulation.Skills.LegendNews.None) return;
            if ((traits.News & Simpiens.Simulation.Skills.LegendNews.Epithet) != 0 && traits.Epithet != Simpiens.Simulation.Skills.Epithet.None)
            {
                State.Think(Simpiens.Simulation.Life.Thought.EarnedAName, (uint)currentTick); // a name earned (Epic LIFE-1, L1.2)
                _simulationManager?.RecordStoryEvent(new ChronicleEvent(ChronicleEventType.EpithetEarned, State.AgentId, traits.EpithetSubject, 0, (uint)currentTick,
                    ChronicleIntensity.Dramatic, (byte)Simpiens.Simulation.Skills.CallingRules.BestSkill(State.Skills) * 65536 + (byte)traits.Epithet * 256 + traits.EpithetKind)); // its best skill's voice (S6.4)
            }
            if ((traits.News & Simpiens.Simulation.Skills.LegendNews.Scar) != 0 && traits.ScarCount > 0)
            {
                int slot = traits.ScarCount - 1;
                _simulationManager?.RecordStoryEvent(new ChronicleEvent(ChronicleEventType.ScarTaken, State.AgentId, default, 0, (uint)currentTick,
                    ChronicleIntensity.Notable, (int)traits.ScarAt(slot) * 256 + slot));
            }
            // The trait last earned (one deed earns one; two in a tick is told as the later), with whom it hates for an act's (S7.3)
            if ((traits.News & Simpiens.Simulation.Skills.LegendNews.Trait) != 0 && traits.TraitCount > 0)
            {
                var trait = traits.TraitAt(traits.TraitCount - 1);
                bool act = Simpiens.Simulation.Skills.EarnedTraitTable.Get(trait)?.Act != Simpiens.Simulation.Skills.TraitAct.None;
                _simulationManager?.RecordStoryEvent(new ChronicleEvent(ChronicleEventType.TraitEarned, State.AgentId, act ? traits.Grudge : default, 0, (uint)currentTick,
                    ChronicleIntensity.Notable, (byte)trait));
            }
            traits.ClearNews(Simpiens.Simulation.Skills.LegendNews.Epithet | Simpiens.Simulation.Skills.LegendNews.Scar | Simpiens.Simulation.Skills.LegendNews.Trait);
            State.Traits = traits;
        }

        private void RecordStory(ChronicleEventType type, ChronicleIntensity intensity)
        {
            uint tick = _clock != null ? (uint)_clock.CurrentTick : 0;
            _simulationManager?.RecordStoryEvent(new ChronicleEvent(type, State.AgentId, default, 0, tick, intensity));
        }

        /// <summary>
        /// Agents also see while they walk, not only between intents: on a walled floor a long walk would otherwise
        /// pass food, bunks and doors unseen (Epic MAP Phase 3). Main thread, never while a background evaluation
        /// is reading the memory; every BusyPerceptionIntervalTicks.
        /// </summary>
        private void PerceiveWhileBusy()
        {
            if (_spatialPartition == null || _clock == null || State.Memory == null) return;
            long tick = _clock.CurrentTick;
            // (a clock rewound by a respawn starts a new agent anyway; tick < last only after a rewind)
            if (tick >= _lastBusyPerceptionTick && tick - _lastBusyPerceptionTick < BusyPerceptionIntervalTicks) return;
            var snapshot = _spatialPartition.GetActiveSnapshot();
            if (snapshot == null) return;
            _lastBusyPerceptionTick = tick;
            State.Memory.UpdateMemory(snapshot, GridPoint.RoundToInt(State.Position), DefaultVisionRadius, (uint)tick,
                surveySectorId: BountyQueries.SurveyingSector(snapshot, State.AgentId));
        }

        /// <summary>Stops the crawler: cancels its decision in flight and leaves the agent registry.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _cts.Cancel();
            _cts.Dispose();
            _simulationManager?.Agents?.UnregisterAgent(State.AgentId);
        }
    }
}
