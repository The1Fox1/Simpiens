using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Groups;
using Simpiens.Diagnostics;
using Simpiens.Intervention;
using Simpiens.Narrative;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Movement;
using Simpiens.Simulation.Social;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.World;
using ZLogger;

namespace Simpiens.Simulation
{
    public class ActiveIntentState
    {
        public AgentIntent Intent;
        public int CurrentWaypointIndex;
        public float ElapsedTime;

        // Motor Watchdog Tracking
        public Vec2 LastSampledPosition;
        public float TimeSinceLastProgress;
        public int StallCount;
        public bool UseRelaxedClearance;

        // Contention Tracking
        public EntityId ContestedCompetitorId;

        // Transient anti-reversal tracking for crowded FlowTurns steps (Epic PLACES F10; not saved)
        public Vec2 LastStepHeading;
        public bool HasLastStep;
        public int RecentReversals;
        public int IdleSteps;
    }

    public readonly struct AnchorData
    {
        public readonly EntityId EntityId;
        public readonly Vec2 Position;
        public readonly float Radius;

        public AnchorData(EntityId entityId, Vec2 position, float radius = 3.0f)
        {
            EntityId = entityId;
            Position = position;
            Radius = radius;
        }
    }

    /// <summary>
    /// Handles the real-time simulation tick, driven strictly by logical ticks (ISimulationClock at 10 Hz).
    /// Decoupled from Unity's render frames to guarantee multiplayer-ready determinism and consistent speeds.
    /// </summary>
    public partial class SimulationManager : ISimulationManager, IIntentExecutionContext, ISupplyHost, Simpiens.Simulation.Guild.IGuildHost, Simpiens.Simulation.Workshops.IWorkshopHost, Simpiens.Simulation.Creatures.ICreatureWorld, Simpiens.Simulation.Loot.IPileWorld, System.IDisposable
    {
        public const float FixedTickDeltaTime = 0.1f;
        float IIntentExecutionContext.FixedTickDeltaTime => FixedTickDeltaTime;
        private long _fallbackTick = 0;

        private readonly IWorldRegistry _worldRegistry;
        private readonly ISpatialPartition _spatialPartition;
        private readonly ISimulationClock _clock;
        private readonly IGroupRegistry _groupRegistry;
        private readonly INarrativeChronicleService _chronicleService;
        private readonly ISectorRegistry _sectors;
        private readonly IPlayerInterventionService _interventionService;
        private readonly IAgentRegistry _agentRegistry;
        private readonly IAgentConsequenceService _consequenceService;
        private readonly IEconomyLedger _economyLedger;
        private readonly IIntentHandlerRegistry _intentRegistry;
        private readonly ISupplyService _supplyService;
        private readonly Locomotion _locomotion;
        private readonly Market _market;
        private readonly Lodging _lodging;
        private readonly Seating _seating = new Seating(); // who sits where (Epic PLACES plan 1, F.6)
        private readonly Drilling _drilling = new Drilling(); // who drills at which dummy (Epic PLACES plan 4, Y.2)
        private readonly SocialDynamics _social;
        private EconomyTuning _economy = EconomyTuning.Default;

        private readonly ConcurrentQueue<AgentIntent> _intentQueue = new ConcurrentQueue<AgentIntent>();
        
        public static readonly EntityId PlayerEntityId = Simpiens.Simulation.WorldRegistry.PlayerEntityId;

        private readonly Dictionary<EntityId, ActiveIntentState> _activeIntents = new Dictionary<EntityId, ActiveIntentState>();
        // Deterministic ordering (ROADMAP §1A.1 rule 3): active intents execute in agent-id order, never Dictionary order
        private readonly List<EntityId> _activeIntentOrder = new List<EntityId>(64);
        private readonly List<AgentIntent> _pendingIntents = new List<AgentIntent>(64);
        private readonly List<EntityId> _keysToRemove = new List<EntityId>(64);

        public bool IsPaused { get; private set; }
        public IWorldRegistry WorldRegistry => _worldRegistry;
        public IAgentRegistry Agents => _agentRegistry;
        public IGroupRegistry GroupRegistry => _groupRegistry;
        public IGroupRegistry Groups => _groupRegistry;
        public INarrativeChronicleService Chronicle => _chronicleService;
        public INarrativeChronicleService ChronicleService => _chronicleService;
        public IEconomyLedger EconomyLedger => _economyLedger;
        public ISupplyService Supply => _supplyService;
        public EconomyTuning Economy => _economy;

        /// <summary>The player's guild (Epic 10 G4): its group, members' contracts and cooldowns.</summary>
        public Simpiens.Simulation.Guild.GuildService Guild { get; } = new Simpiens.Simulation.Guild.GuildService();

        private readonly Simpiens.Simulation.Workshops.WorkshopService _workshops = new Simpiens.Simulation.Workshops.WorkshopService();

        /// <summary>The loaded map's stations (Epic 10 Part 2): built or not, their orders and makes.</summary>
        public Simpiens.Simulation.Workshops.WorkshopService Workshops => _workshops.Follow(_sectors?.Map);

        private readonly Simpiens.Simulation.Places.BusinessService _businesses = new Simpiens.Simulation.Places.BusinessService();

        /// <summary>The loaded map's businesses (Epic PLACES plan 3): their owners, tills and shelves.</summary>
        public Simpiens.Simulation.Places.BusinessService Businesses => _businesses.Follow(_sectors?.Map);

        /// <summary>
        /// The businesses open with the session (Epic PLACES plan 3, B.2, D3): each draws its owner among the residents. The session host
        /// calls it once its crawlers stand, after the ledger's baseline; a load restores its owners instead.
        /// </summary>
        public void OpenBusinesses() => Businesses.DrawOwners(this, Workshops, _worldRegistry?.ActiveEntities, Seed, _clock != null ? (uint)_clock.CurrentTick : 0u);

        private readonly Simpiens.Simulation.Places.DecorService _decor = new Simpiens.Simulation.Places.DecorService();

        /// <summary>The loaded map's decor in place and each building's beauty from it (Epic PLACES plan 4, E.3).</summary>
        public Simpiens.Simulation.Places.DecorService Decor => _decor.Follow(_sectors?.Map);

        private readonly Simpiens.Simulation.Creatures.CreatureService _creatures = new Simpiens.Simulation.Creatures.CreatureService();

        /// <summary>The lairs and their creatures (Epic 10 Part 3, K2), following the loaded map.</summary>
        public Simpiens.Simulation.Creatures.CreatureService Creatures => _creatures.Follow(_sectors?.Map);

        /// <summary>The items on the ground (Epic 10 Part 3, K4.1): kills' drops, and bodies from K5.</summary>
        public Simpiens.Simulation.Loot.PileService Piles { get; } = new Simpiens.Simulation.Loot.PileService();

        /// <summary>The loaded map (immutable); null before one is loaded.</summary>
        public Simpiens.Simulation.World.MapDefinition Map => _sectors?.Map;

        /// <summary>
        /// The session's seed (Epic 11, S4.2, D15): what a crawler's pick of a technique at a band reached is drawn on. Set
        /// where the lairs are filled and on a load; 0 in a simulation built by hand until a test sets it.
        /// </summary>
        public ulong Seed { get; set; }

        /// <summary>Fills the map's lairs on <paramref name="seed"/> (a session's start, K2.1). Main thread.</summary>
        public void PopulateLairs(ulong seed)
        {
            Seed = seed;
            Creatures.Populate(this, seed);
            Piles.Begin(this, seed); // no piles at a session's start (K4.1)
        }

        /// <summary>The creatures' phase (seam A4), after the crawlers' runtime, then the piles' (K4.1: fading). Main thread.</summary>
        public void TickCreatures(uint tick)
        {
            Creatures.Tick(this, tick);
            Piles.Tick(this, tick);
            TickTheFallen(tick);
            _market.SettleHunts(Creatures, _agentRegistry, tick, (_economy ?? EconomyTuning.Default).ComfortablePurse); // a hunted lair emptied, or a hunt's quarry slain, pays its hunters (K6.1; Epic 11, S7.4)
        }

        /// <summary>
        /// The fallen (Epic 10 Part 3, K5.1, Q3), after every blow of the tick: a downed crawler in danger (a hazard sector, or
        /// the reach of a lair with a living creature) collapses where it lies and its clock starts, 2 game hours; out of
        /// danger (carried out, K5.2), or back on its feet, the clock stops. When it runs out, it dies of what downed it.
        /// In registration order; allocates nothing.
        /// </summary>
        private void TickTheFallen(uint tick)
        {
            var entities = _worldRegistry?.ActiveEntities;
            if (entities == null) return;
            // A carry holds only while the rescuer's carry runs for this fallen and the fallen is still down (K5.2b): however
            // it ended (struck, downed, gone, turned to something else), the two part where they are
            for (int i = 0; i < entities.Count; i++)
            {
                var agent = entities[i]?.Agent;
                if (agent == null) continue;
                if (agent.CarriedBy != default && !CarryHolds(_worldRegistry.GetEntity(agent.CarriedBy)?.Agent, agent)) agent.CarriedBy = default;
                if (agent.Carrying != default && !CarryHolds(agent, _worldRegistry.GetEntity(agent.Carrying)?.Agent)) agent.Carrying = default;
            }
            for (int i = 0; i < entities.Count; i++)
            {
                var node = entities[i];
                var agent = node?.Agent;
                if (agent == null || agent.HasLeft) continue;
                if (!agent.IsDowned || !InDanger(node.Position))
                {
                    if (agent.BleedsOutAt != 0)
                    {
                        agent.AddDeed(Simpiens.Simulation.Skills.Deed.DowningSurvived); // its clock stopped and it lives (Epic 11, S0.5)
                        agent.TakeScar(); // and it carries the mark (S6.2)
                        agent.Think(Simpiens.Simulation.Life.Thought.Downed, tick); // and remembers it (Epic LIFE-1, L1.2)
                    }
                    agent.BleedsOutAt = 0;
                    continue;
                }
                if (agent.BleedsOutAt == 0)
                {
                    agent.BleedsOutAt = tick + DayClock.Hours(BleedOutHours);
                    SimLog.Drives.ZLogInformation($"{SimLog.Agent(agent.AgentId)} collapsed in danger at {node.Position}: it bleeds out at t{agent.BleedsOutAt}");
                    continue;
                }
                if (tick >= agent.BleedsOutAt) Die(node, agent.DownedBy, agent.DownedDetail, agent.StruckBy);
            }
        }

        // The rescuer still carries the fallen: both here, its carry running for this one, the fallen still down
        private static bool CarryHolds(AgentState rescuer, AgentState fallen) =>
            rescuer != null && fallen != null && !rescuer.HasLeft && !fallen.HasLeft && fallen.IsDowned && !rescuer.IsDowned
            && rescuer.Carrying == fallen.AgentId && fallen.CarriedBy == rescuer.AgentId
            && rescuer.CurrentIntent is CarryIntent carry && carry.FallenId == fallen.AgentId;

        /// <summary>How long a crawler downed in danger lives, unrescued (Q3: 2 game hours).</summary>
        public const int BleedOutHours = 2;

        /// <summary>
        /// Danger for the fallen (K5.1, Q3): a hazard sector, or within the reach of a lair holding a living creature,
        /// charted or not (danger is the world's, not what crawlers know of it).
        /// </summary>
        /// <summary>
        /// Practice (Epic 10 Part 3, K9.2, Q18), the simulation's one entry for it: adds <paramref name="experience"/> of
        /// practice at <paramref name="work"/> to <paramref name="agent"/>'s skill for that work (the table's,
        /// <see cref="Simpiens.Simulation.Skills.SkillTable.SkillFor"/>), no higher than <paramref name="source"/>'s ceiling
        /// (K9.8a) and its mastery budget (Epic 11, D7). Work done beside a better hand at the same work is taught by it too (Epic 11, S3.1, D9). The crawler's passion for the skill multiplies it, and work at a passion eases frustration (Epic 11, D4). A level gained is logged; a band reached (Apprentice, Journeyman, Master) is told in the chronicle. Main
        /// thread.
        /// </summary>
        /// <inheritdoc/>
        public event Action<AgentState, Simpiens.Simulation.Skills.Skill, int, Simpiens.Simulation.Skills.PracticeSource> Practised;

        /// <summary>An item served at a venue, with its price (Epic LIFE-1 plan 2, T.5): the tavern's takings, observed. Nothing in the rules reads it.</summary>
        public event Action<EntityId, ItemType, uint> Served;

        void IIntentExecutionContext.RecordServed(EntityId crawler, ItemType item, uint price) => Served?.Invoke(crawler, item, price);

        public void Practise(AgentState agent, in Simpiens.Simulation.Skills.SkillWork work, int experience, in Simpiens.Simulation.Skills.PracticeSource source)
        {
            if (agent == null || experience <= 0) return;
            var skill = Simpiens.Simulation.Skills.SkillTable.SkillFor(work);
            if (skill == Simpiens.Simulation.Skills.Skill.None) return;
            uint now = (uint)(_clock?.CurrentTick ?? 0);
            if (source.Kind == Simpiens.Simulation.Skills.PracticeKind.Work)
            {
                // A better hand at the same work nearby teaches it (Epic 11, S3.1, D9), judged before this act raises it
                var mentor = FindMentor(agent, work, now);
                agent.LastPracticed = work;
                agent.LastPracticedAt = now;
                PractiseOwn(agent, work, skill, experience, source);
                if (mentor != null) Teach(mentor, agent, work, skill, experience, now);
                return;
            }
            PractiseOwn(agent, work, skill, experience, source);
        }

        // The practice itself: the passion, the challenge, the ceilings, the level and band told
        private void PractiseOwn(AgentState agent, in Simpiens.Simulation.Skills.SkillWork work, Simpiens.Simulation.Skills.Skill skill, int experience, in Simpiens.Simulation.Skills.PracticeSource source)
        {
            var before = agent.Skills.Band(skill);
            int had = agent.Skills.Experience(skill);
            // A passion speeds every source of practice, and work at it eases frustration (Epic 11, S1.2, Q7, D4); an act
            // below the crawler's level teaches it less (S1.3, Q8, D5)
            var passion = Simpiens.Simulation.Skills.PassionTable.Get(agent.Traits.PassionFor(skill));
            int challenge = Simpiens.Simulation.Skills.SkillRules.ChallengePercent(agent.Skills.Level(skill), source.Challenge);
            // Its techniques' practice beside the passion (Epic 11, S4.4, D14): a student learns faster, a hard driver slower
            int practice = Simpiens.Simulation.Skills.CrawlerTechniques.Get(agent.Traits, agent.Skills, skill, Simpiens.Simulation.Skills.TechniqueStat.Practice);
            experience = practice == 0
                ? (int)(((long)experience * passion.PracticePercent * challenge + 5000) / 10000)
                : (int)(((long)experience * passion.PracticePercent * challenge * (100 + practice) + 500000) / 1000000);
            if (passion.FrustrationEased > 0f) agent.RelieveFrustration(passion.FrustrationEased);
            // The mastery budget holds the skill beside the source's ceiling (Epic 11, S2.1, Q6, D7)
            int ceiling = Math.Min(source.Ceiling, Simpiens.Simulation.Skills.SkillRules.BudgetCeiling(agent.Skills, skill));
            bool gained = agent.Practise(skill, experience, out int level, ceiling);
            int granted = agent.Skills.Experience(skill) - had;
            if (granted > 0) Practised?.Invoke(agent, skill, granted, source);
            if (!gained) return;
            var band = Simpiens.Simulation.Skills.SkillRules.BandOf(level);
            SimLog.Simulation.ZLogInformation($"{SimLog.Agent(agent.AgentId)} reached {Simpiens.Simulation.Skills.SkillTable.NameOf(skill)} {level} ({Simpiens.Simulation.Skills.SkillRules.NameOf(band)})");
            if (band == before) return;
            uint tick = (uint)(_clock?.CurrentTick ?? 0);
            ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.SkillBandReached, agent.AgentId, default,
                GetSectorForPosition(agent.Position), tick, ChronicleIntensity.Notable, (byte)skill * 256 + (byte)band));
            agent.Think(Simpiens.Simulation.Life.Thought.GrewInMyCraft, tick); // Epic LIFE-1, L1.2
            PickTechnique(agent, skill, tick);
            JudgeCalling(agent, tick);
            TellTheAsk(agent, tick);
        }

        /// <summary>A band reached may earn another calling (Epic 11, S5.3, D21): judged again, and a change told in the chronicle.</summary>
        private void JudgeCalling(AgentState agent, uint tick)
        {
            var traits = agent.Traits;
            if (!Simpiens.Simulation.Skills.CallingRules.Rejudge(agent.Skills, ref traits, out _)) return;
            agent.Traits = traits;
            SimLog.Simulation.ZLogInformation($"{SimLog.Agent(agent.AgentId)} is now a {Simpiens.Simulation.Skills.CallingTable.NameOf(traits.Calling)}");
            if (traits.Calling == Simpiens.Simulation.Skills.Calling.None) return;
            ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.CallingEarned, agent.AgentId, default,
                GetSectorForPosition(agent.Position), tick, ChronicleIntensity.Notable, (byte)traits.Calling));
        }

        /// <summary>
        /// A band reached is a moment (Epic 11, S4.2, Q3, D15): the crawler picks one of the band's techniques by its nature,
        /// if its slot is empty, and the chronicle tells it.
        /// </summary>
        private void PickTechnique(AgentState agent, Simpiens.Simulation.Skills.Skill skill, uint tick)
        {
            var traits = agent.Traits;
            var picked = Simpiens.Simulation.Skills.TechniqueRules.FillReached(Seed, agent.AgentId, agent.Personality, agent.Skills, skill, ref traits);
            if (picked == Simpiens.Simulation.Skills.Technique.None) return;
            agent.Traits = traits;
            SimLog.Simulation.ZLogInformation($"{SimLog.Agent(agent.AgentId)} took up {Simpiens.Simulation.Skills.TechniqueTable.NameOf(picked)}");
            ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.TechniqueChosen, agent.AgentId, default,
                GetSectorForPosition(agent.Position), tick, ChronicleIntensity.Notable, (byte)picked));
        }

        /// <summary>
        /// The better hand that teaches <paramref name="learner"/> at <paramref name="work"/> now (Epic 11, S3.1, Q10, D9): a
        /// crawler whose effective level at the work stands at least <see cref="Simpiens.Simulation.Skills.SkillRules.MentorLead"/>
        /// above the learner's, who practised the same work within the hour, within
        /// <see cref="Simpiens.Simulation.Skills.SkillRules.MentorRange"/> units, on its feet; the best of them, the lowest id on a
        /// tie, so no order of the registry decides. Allocates nothing; null for none.
        /// </summary>
        private AgentState FindMentor(AgentState learner, in Simpiens.Simulation.Skills.SkillWork work, uint now)
        {
            var entities = _worldRegistry?.ActiveEntities;
            if (entities == null) return null;
            int needed = Simpiens.Simulation.Skills.CrawlerSkills.Level(learner, work) + Simpiens.Simulation.Skills.SkillRules.MentorLead;
            if (needed > Simpiens.Simulation.Skills.SkillRules.MaxLevel) return null;
            uint recent = (uint)(Simpiens.Simulation.Skills.SkillRules.MentorRecentHours * DayClock.TicksPerHour);
            float range = Simpiens.Simulation.Skills.SkillRules.MentorRange * Simpiens.Simulation.Skills.SkillRules.MentorRange;
            AgentState best = null;
            int bestLevel = 0;
            for (int i = 0; i < entities.Count; i++)
            {
                var other = entities[i]?.Agent;
                if (other == null || other == learner || other.HasLeft || other.IsDowned) continue;
                if (other.LastPracticedAt > now || now - other.LastPracticedAt > recent || !other.LastPracticed.Equals(work)) continue;
                int level = Simpiens.Simulation.Skills.CrawlerSkills.Level(other, work);
                if (level < needed || (other.Position - learner.Position).SqrMagnitude > range) continue;
                if (best != null && (level < bestLevel || (level == bestLevel && other.AgentId.CompareTo(best.AgentId) > 0))) continue;
                best = other;
                bestLevel = level;
            }
            return best;
        }

        /// <summary>
        /// A mentor's lesson (Epic 11, S3.1, D9): half the act's experience at source Mentor, to the mentor's level less two,
        /// multiplied by the learner's passion. The first lesson in a skill records the mentor as its first teacher (the traits
        /// record's slots), counts the mentor's "taught" deed and is told in the chronicle.
        /// </summary>
        private void Teach(AgentState mentor, AgentState learner, in Simpiens.Simulation.Skills.SkillWork work, Simpiens.Simulation.Skills.Skill skill, int experience, uint now)
        {
            // A mentor's techniques may teach more of the act (Epic 11, S4.4, D14: a Master's lessons)
            int share = Simpiens.Simulation.Skills.SkillRules.MentorPercent + Simpiens.Simulation.Skills.CrawlerTechniques.Get(mentor, work, Simpiens.Simulation.Skills.TechniqueStat.Teach);
            int lesson = experience * share / 100;
            if (lesson <= 0) return;
            int ceiling = Simpiens.Simulation.Skills.CrawlerSkills.Level(mentor, work) - Simpiens.Simulation.Skills.SkillRules.MentorCeilingBelow;
            int had = learner.Skills.Experience(skill);
            PractiseOwn(learner, work, skill, lesson, Simpiens.Simulation.Skills.PracticeSource.Mentor(ceiling));
            if (learner.Skills.Experience(skill) <= had) return;
            var traits = learner.Traits;
            if (!traits.RecordTeacher(skill, mentor.AgentId)) return;
            learner.Traits = traits;
            mentor.AddDeed(Simpiens.Simulation.Skills.Deed.Taught);
            SimLog.Simulation.ZLogInformation($"{SimLog.Agent(mentor.AgentId)} taught {SimLog.Agent(learner.AgentId)} {Simpiens.Simulation.Skills.SkillTable.NameOf(skill)}");
            ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.FirstLesson, learner.AgentId, mentor.AgentId,
                GetSectorForPosition(learner.Position), now, ChronicleIntensity.Notable, (byte)skill));
        }

        /// <summary>
        /// A member or an artisan that reached a band asks for a raise (Epic 11, S2.2, Q9, D8), told once: when its asking wage
        /// now stands above its contract's.
        /// </summary>
        private void TellTheAsk(AgentState agent, uint tick)
        {
            ushort wage, asking;
            if (Guild.TryGetContract(agent.AgentId, out var member))
            {
                wage = member.Wage;
                asking = Simpiens.Simulation.Guild.GuildRules.AskingWage(agent, Economy.Guild);
            }
            else if (Workshops.TryGetContract(agent.AgentId, out var artisan))
            {
                wage = artisan.Wage;
                asking = Simpiens.Simulation.Workshops.WorkshopService.AskingWage(this, agent);
            }
            else return;
            if (asking <= wage) return;
            SimLog.Economy.ZLogInformation($"{SimLog.Agent(agent.AgentId)} asks for a raise, from {wage}g to {asking}g a visit");
            ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.RaiseAsked, agent.AgentId, PlayerEntityId,
                GetSectorForPosition(agent.Position), tick, ChronicleIntensity.Notable, asking));
        }

        public bool HasLineOfSight(Vec2 from, Vec2 to)
        {
            var snapshot = _spatialPartition?.GetActiveSnapshot();
            return snapshot == null || snapshot.HasLineOfSight(from, to);
        }

        public bool InDanger(Vec2 position)
        {
            if (Vitality.HazardAt(Map, position).IsHazardous) return true;
            var lairs = Creatures.Lairs;
            int hour = DayClock.HourOfDay(_clock != null ? _clock.CurrentTick : 0);
            for (int i = 0; i < lairs.Count; i++)
            {
                if (lairs[i].Alive <= 0) continue;
                var def = lairs[i].Definition;
                if (Simpiens.Simulation.Creatures.LairReach.Holds(def, position)) return true;
                var kind = Simpiens.Simulation.Creatures.CreatureCatalog.Get(def.Kind);
                if (kind != null)
                {
                    float effective = Simpiens.Simulation.Creatures.CreatureCycleRules.EffectiveLeash(kind, Creatures.LeaderRank(i) > 0, hour);
                    if (effective > kind.Leash && !Creatures.IsSafeHub(position) && (position - def.Position).SqrMagnitude <= effective * effective) return true;
                }
            }
            return false;
        }

        void Simpiens.Simulation.Loot.IPileWorld.AddPile(WorldEntity entity)
        {
            if (entity != null) _worldRegistry?.Register(entity);
        }

        void Simpiens.Simulation.Loot.IPileWorld.RemovePile(EntityId id)
        {
            var entity = _worldRegistry?.GetEntity(id);
            if (entity != null) _worldRegistry.Unregister(entity);
        }

        // Gold on the ground (Epic 10 Part 3, K5.4b): a body's purse is held by the ledger's own account, as escrow is
        void Simpiens.Simulation.Loot.IPileWorld.GoldFaded(Simpiens.Simulation.Loot.LootPile pile, int gold)
        {
            _economyLedger?.FadeFromGround((uint)gold);
            SimLog.Economy.ZLogInformation($"{gold}g faded with {pile}");
        }

        void Simpiens.Simulation.Loot.IPileWorld.GoldDropped(Simpiens.Simulation.Loot.LootPile pile, int gold) => _economyLedger?.DropToGround((uint)gold);

        void Simpiens.Simulation.Loot.IPileWorld.GoldTaken(Simpiens.Simulation.Loot.LootPile pile, int gold) => _economyLedger?.TakeFromGround((uint)gold);

        void Simpiens.Simulation.Creatures.ICreatureWorld.AddCreature(WorldEntity entity)
        {
            if (entity == null) return;
            _worldRegistry?.Register(entity);
            SimLog.RegisterAgentName(entity.Id, entity.Name);
        }

        void Simpiens.Simulation.Creatures.ICreatureWorld.RemoveCreature(EntityId id)
        {
            var entity = _worldRegistry?.GetEntity(id);
            if (entity != null) _worldRegistry.Unregister(entity);
        }

        Simpiens.Simulation.Spatial.SharedWorldSnapshot Simpiens.Simulation.Creatures.ICreatureWorld.Snapshot => _spatialPartition?.GetActiveSnapshot();

        System.Collections.Generic.IReadOnlyList<WorldEntity> Simpiens.Simulation.Creatures.ICreatureWorld.Entities => _worldRegistry?.ActiveEntities;

        /// <summary>
        /// A creature's swing at a crawler (Epic 10 Part 3, K2.2, D13): the crawler notes who swung and when, hit or miss; a
        /// blow takes its mitigated harm from its health (the red coat shows it), wears what it wears against blows (D7), and
        /// at none downs it, as a hazard does (until K5 a downed crawler limps out; nobody dies).
        /// </summary>
        void Simpiens.Simulation.Creatures.ICreatureWorld.Strike(WorldEntity crawler, EntityId attacker, in Simpiens.Simulation.Combat.SwingOutcome outcome, uint tick)
        {
            var state = crawler?.Agent;
            if (state == null) return;
            state.StruckAtTick = tick;
            state.StruckBy = attacker;
            if (!outcome.Hit) return;
            state.Think(Simpiens.Simulation.Life.Thought.Hurt, tick); // a blow landed (Epic LIFE-1, L1.2)
            Simpiens.Simulation.Combat.CombatRules.WearOnBlowTaken(outcome, state.Inventory);
            float before = state.Health;
            state.Health = SimMath.Max(0f, (float)(state.Health - outcome.Damage));
            state.HurtThisTick = (float)(state.HurtThisTick + (before - state.Health));
            if (state.Health > 0f || state.IsDowned) return;
            state.IsDowned = true;
            state.DownedBy = Simpiens.Simulation.DeathCause.Creature; // what it dies of, if it bleeds out (K5.1)
            state.DownedDetail = Creatures.TryGet(attacker, out var striker) ? (byte)striker.Kind : (byte)0;
            state.Activity.TimesDowned++;
            SimLog.Drives.ZLogInformation($"{SimLog.Agent(state.AgentId)} was downed by {SimLog.Agent(attacker)} at {state.Position}");
            Chronicle?.RecordEvent(new Simpiens.Narrative.ChronicleEvent(Simpiens.Narrative.ChronicleEventType.CrawlerDowned, state.AgentId, attacker,
                GetSectorForPosition(state.Position), tick, Simpiens.Narrative.ChronicleIntensity.Crisis));
            TellRenown(Creatures.Credit(attacker, state.AgentId, death: false), attacker, state.AgentId, killed: false, tick); // its name (Epic 11, S7.1)
            Kindle(attacker, state.AgentId, tick); // its fallen's friends' grudges (S7.3)
        }

        /// <summary>
        /// Grudges (Epic 11, S7.3, D33): a named creature downed or killed <paramref name="fallen"/>, so each of its friends (warmth
        /// toward it at <see cref="Simpiens.Cognition.Vitality.GrudgeWarmth"/>) holding no grudge takes one against the creature,
        /// with the trait the act earns (told by its runtime), or again if it holds that trait already. A crawler with every trait
        /// slot taken has no room to hate. Main thread.
        /// </summary>
        private void Kindle(EntityId creatureId, EntityId fallen, uint tick)
        {
            if (!Creatures.TryGet(creatureId, out var creature) || !creature.IsNamed) return;
            var entities = _worldRegistry?.ActiveEntities;
            if (entities == null) return;
            for (int i = 0; i < entities.Count; i++)
            {
                var friend = entities[i]?.Agent;
                if (friend == null || friend.HasLeft || friend.AgentId == fallen || friend.Memory == null) continue;
                var aff = friend.Memory.GetAffinity(fallen, tick);
                bool isPartnerOrBereaved = (friend.Life.HasPartner && friend.Life.PartnerId == fallen)
                    || Simpiens.Simulation.Social.BondStageTable.IsPartner(aff.Stage)
                    || Simpiens.Simulation.Social.BondStageTable.IsBereaved(aff.Stage);
                if (!isPartnerOrBereaved && (friend.Traits.Grudge != default || aff.Warmth < Simpiens.Cognition.Vitality.GrudgeWarmth)) continue;
                var traits = friend.Traits;
                if (!Simpiens.Simulation.Skills.EarnedTraitRules.JudgeAct(ref traits, Simpiens.Simulation.Skills.TraitAct.FriendFelled)
                    && !Simpiens.Simulation.Skills.EarnedTraitRules.HoldsAct(traits, Simpiens.Simulation.Skills.TraitAct.FriendFelled)) continue;
                traits.SetGrudge(creature.Id, creature.LairIndex);
                friend.Traits = traits;
                SimLog.Simulation.ZLogInformation($"{SimLog.Agent(friend.AgentId)} holds a grudge against {Simpiens.Simulation.Creatures.CreatureCatalog.NameOf(creature.Kind)} {creature.Id}, for {SimLog.Agent(fallen)}");
            }
        }

        /// <summary>
        /// What a downing or a death did for the creature's name (Epic 11, S7.1, D31; <see cref="Simpiens.Simulation.Creatures.CreatureService.Credit"/>),
        /// told: <c>CreatureNamed</c> when it took one, <c>CreatureRankRose</c> when its rank rose.
        /// </summary>
        private void TellRenown(Simpiens.Simulation.Creatures.Renown renown, EntityId creatureId, EntityId crawler, bool killed, uint tick)
        {
            if (renown != Simpiens.Simulation.Creatures.Renown.Named && renown != Simpiens.Simulation.Creatures.Renown.RankRose) return;
            if (!Creatures.TryGet(creatureId, out var creature)) return;
            SimLog.Simulation.ZLogInformation($"{Simpiens.Simulation.Creatures.CreatureCatalog.NameOf(creature.Kind)} {creatureId} {(renown == Simpiens.Simulation.Creatures.Renown.Named ? "took its name from" : "rose in rank downing")} {SimLog.Agent(crawler)}: rank {creature.Rank}, {creature.Downed} downed");
            int extra = (byte)creature.Kind + 256 * creature.Rank + (killed ? 1024 : 0) + 2048 * creature.Downed;
            var type = renown == Simpiens.Simulation.Creatures.Renown.Named ? Simpiens.Narrative.ChronicleEventType.CreatureNamed : Simpiens.Narrative.ChronicleEventType.CreatureRankRose;
            Chronicle?.RecordEvent(new Simpiens.Narrative.ChronicleEvent(type, creatureId, crawler, GetSectorForPosition(creature.Position), tick,
                Simpiens.Narrative.ChronicleIntensity.Dramatic, extra));
        }

        void Simpiens.Simulation.Creatures.ICreatureWorld.CreatureHit(EntityId crawler, Simpiens.Simulation.Creatures.CreatureState creature, float damage)
            => _market.RecordHuntDamage(crawler, creature.LairIndex, creature.Id, damage);

        void Simpiens.Simulation.Creatures.ICreatureWorld.CreatureSlain(EntityId slayer, Simpiens.Simulation.Creatures.CreatureState creature, System.ReadOnlySpan<ItemInstance> drops, uint tick)
        {
            Piles.Drop(this, creature.Position, drops, 0, slayer, tick); // its loot, claimed for the slayer (K4.2)
            if (creature.IsNamed) SettleGrudges(creature.Id); // the grudges against it settled (Epic 11, S7.3)
            var killer = _worldRegistry?.GetEntity(slayer)?.Agent; // the slayer's deeds (Epic 11, S0.5)
            if (killer != null)
            {
                killer.AddDeed(Simpiens.Simulation.Skills.Deed.CreatureSlain, (byte)creature.Kind); // the kind, for its slayer's epithet (Epic 11, S6.1)
                killer.Think(Simpiens.Simulation.Life.Thought.AKill, tick); // Epic LIFE-1, L1.2
                if (creature.Definition != null && creature.Definition.IsBoss) killer.AddDeed(Simpiens.Simulation.Skills.Deed.BossSlain, (byte)creature.Kind);
                if (creature.IsNamed) killer.AddDeed(Simpiens.Simulation.Skills.Deed.NamedCreatureSlain, (byte)creature.Kind, creature.Victim); // the avenger, its victim's name (Epic 11, S7.5, D35)
                Workshops.Masterpieces.CountKill(killer.Inventory, creature.IsNamed, creature.Victim, creature.Rank); // on the masterpieces it wears (Epic 11, S8.3, D44)
            }
            if (creature.IsNamed)
                Chronicle?.RecordEvent(new Simpiens.Narrative.ChronicleEvent(Simpiens.Narrative.ChronicleEventType.NamedCreatureSlain, slayer, creature.Id,
                    GetSectorForPosition(creature.Position), tick, Simpiens.Narrative.ChronicleIntensity.Crisis, (byte)creature.Kind + 256 * creature.Rank));
            bool isBoss = creature.Definition != null && creature.Definition.IsBoss;
            if (isBoss || creature.IsNamed)
            {
                string legendName = creature.IsNamed && !string.IsNullOrEmpty(killer?.GivenName)
                    ? Simpiens.Simulation.Creatures.CreatureTitleTable.NameOf(
                        _worldRegistry?.GetEntity(creature.Victim)?.Agent?.GivenName ?? Simpiens.Simulation.Creatures.CreatureCatalog.NameOf(creature.Kind),
                        creature.Rank)
                    : Simpiens.Simulation.Creatures.CreatureCatalog.NameOf(creature.Kind);
                string slayerName = !string.IsNullOrEmpty(killer?.GivenName) ? killer.GivenName : SimLog.Agent(slayer);
                RunStats.RecordSlainLegend(legendName, creature.Kind, creature.Rank, isBoss, slayer, slayerName, FloorIndex, tick);
            }
            SimLog.Simulation.ZLogInformation($"{SimLog.Agent(slayer)} slew a {Simpiens.Simulation.Creatures.CreatureCatalog.NameOf(creature.Kind)} at {creature.Position}");
            Chronicle?.RecordEvent(new Simpiens.Narrative.ChronicleEvent(Simpiens.Narrative.ChronicleEventType.CreatureSlain, slayer, creature.Id,
                GetSectorForPosition(creature.Position), tick, Simpiens.Narrative.ChronicleIntensity.Dramatic, (byte)creature.Kind));
            // Its first: first blood, in the voice of its best skill (Epic 11, S6.4, D30)
            if (killer != null && killer.Traits.Count(Simpiens.Simulation.Skills.Deed.CreatureSlain) == 1)
                Chronicle?.RecordEvent(new Simpiens.Narrative.ChronicleEvent(Simpiens.Narrative.ChronicleEventType.FirstBlood, slayer, creature.Id,
                    GetSectorForPosition(creature.Position), tick, Simpiens.Narrative.ChronicleIntensity.Dramatic,
                    (byte)creature.Kind + 256 * (byte)Simpiens.Simulation.Skills.CallingRules.BestSkill(killer.Skills)));

            // The breach (Epic 10 Part 3, K10.4, Q13): the lair that guards the gate emptied for good (its keeper never returns)
            if ((WorldFlags & Simpiens.Simulation.World.WorldFlags.GateBreached) == 0 && Creatures.GuardsGateEmptyForGood(creature.LairIndex))
            {
                WorldFlags |= Simpiens.Simulation.World.WorldFlags.GateBreached;
                RunStats.RecordGateBreached(FloorIndex, tick, Simpiens.Simulation.Creatures.CreatureCatalog.NameOf(creature.Kind));
                SimLog.Simulation.ZLogInformation($"{SimLog.Agent(slayer)} slew the {Simpiens.Simulation.Creatures.CreatureCatalog.NameOf(creature.Kind)}: the descent gate is breached");
                Chronicle?.RecordEvent(new Simpiens.Narrative.ChronicleEvent(Simpiens.Narrative.ChronicleEventType.GateBreached, slayer, creature.Id,
                    GetSectorForPosition(creature.Position), tick, Simpiens.Narrative.ChronicleIntensity.Crisis, (byte)creature.Kind));
                if (IsFinalFloor && (WorldFlags & Simpiens.Simulation.World.WorldFlags.RunVictory) == 0)
                {
                    WorldFlags |= Simpiens.Simulation.World.WorldFlags.RunVictory;
                    RunStats.RecordVictory(FloorIndex, tick, $"Floor {FloorIndex}");
                    Chronicle?.RecordEvent(new Simpiens.Narrative.ChronicleEvent(Simpiens.Narrative.ChronicleEventType.FloorVictory, slayer, creature.Id,
                        GetSectorForPosition(creature.Position), tick, Simpiens.Narrative.ChronicleIntensity.Crisis, FloorIndex));
                }
            }
        }

        // A named creature slain (Epic 11, S7.3, D33): whoever hated it holds its trait still, and its grudge no more
        private void SettleGrudges(EntityId creatureId)
        {
            var entities = _worldRegistry?.ActiveEntities;
            if (entities == null) return;
            for (int i = 0; i < entities.Count; i++)
            {
                var crawler = entities[i]?.Agent;
                if (crawler == null || crawler.Traits.Grudge != creatureId) continue;
                var traits = crawler.Traits;
                traits.ClearGrudge();
                crawler.Traits = traits;
            }
        }

        /// <summary>What has happened to the world that stays happened (Epic 10 Part 3, K10.4): the gate's breach and victory. Saved in the world's block.</summary>
        public Simpiens.Simulation.World.WorldFlags WorldFlags { get; private set; }

        /// <summary>Lifetime run statistics, slain legends, and floor milestones (Epic 12, D1.2, Q7).</summary>
        public Simpiens.Simulation.Descent.RunStatsTracker RunStats { get; } = new Simpiens.Simulation.Descent.RunStatsTracker();

        /// <summary>Active megadungeon floor depth (1-based) and whether breaching its gate triggers run victory (Epic 12, D1.1).</summary>
        public int FloorIndex { get; set; } = 1;
        public bool IsFinalFloor { get; set; }

        private bool _descentRequested;
        private float? _descentStoryShare;

        internal bool ConsumeDescentRequest(out float? storyShare)
        {
            if (!_descentRequested)
            {
                storyShare = null;
                return false;
            }
            _descentRequested = false;
            storyShare = _descentStoryShare;
            _descentStoryShare = null;
            return true;
        }

        internal void ClearWorldFlagsForDescent() => WorldFlags = Simpiens.Simulation.World.WorldFlags.None;

        internal void RestoreChronicleForDescent(Simpiens.Simulation.Persistence.ChronicleSave save)
        {
            if (save != null) _chronicleService?.RestoreFrom(save);
        }

        internal uint RefundAllOpenBounties() => _market.RefundAllOpenBounties();

        internal void RestoreMarketForDescent(
            TradeStallData nextStall,
            Simpiens.Simulation.Persistence.LedgerSave ledger,
            uint loanBalance,
            uint loanTakenCount)
            => _market.RestoreForDescent(nextStall, ledger, loanBalance, loanTakenCount);

        /// <summary>True while the pile with <paramref name="id"/> lies on the ground (K4.3).</summary>
        public bool PileExists(EntityId id) => Piles.TryGet(id, out _);

        /// <summary>
        /// <paramref name="taker"/> picks over the pile (K4.3d): what the loot rule says it takes (<see cref="Simpiens.Simulation.Loot.LootRules"/>),
        /// if it may. The units taken; -1 when the pile is gone or not yet its to take. Gold on the ground comes with K5's
        /// bodies, and its ledger account with it: a kill's drop holds none.
        /// </summary>
        public int TakeFromPile(WorldEntity taker, EntityId pileId)
        {
            var inventory = taker?.Agent?.Inventory;
            uint tick = CurrentTick;
            if (inventory == null || !Piles.TryGet(pileId, out var pile) || !pile.MayTake(taker.Id, tick)) return -1;
            int units = Piles.Take(this, pileId, inventory, taker.Id, tick, out int gold, out int worn);
            if (units > 0 || gold > 0) SimLog.Economy.ZLogInformation($"{SimLog.Agent(taker.Id)} took {units} from {pileId} ({worn} worn, {gold}g)");
            return units;
        }

        /// <summary>The creature with <paramref name="id"/> (K3.3: a fight's quarry); false when there is none, or it is slain.</summary>
        public bool TryGetCreature(EntityId id, out Simpiens.Simulation.Creatures.CreatureState creature) => Creatures.TryGet(id, out creature) && creature.IsAlive;

        /// <summary>A crawler in a fight asks to swing at a creature this tick (K3.3); the creatures' phase decides it.</summary>
        public void SwingAtCreature(WorldEntity crawler, EntityId creature) => Creatures.AskSwing(crawler, creature);

        bool Simpiens.Simulation.Guild.IGuildHost.TryGetCrawler(EntityId crawlerId, out AgentState crawler)
        {
            crawler = null;
            if (_agentRegistry != null && _agentRegistry.TryGetAgent(crawlerId, out crawler)) return crawler != null;
            crawler = _worldRegistry?.GetEntity(crawlerId)?.Agent;
            return crawler != null;
        }

        int Simpiens.Simulation.Guild.IGuildHost.GetSectorForPosition(Vec2 position) => GetSectorForPosition(position);
        IReadOnlyList<Simpiens.Simulation.Creatures.LairState> Simpiens.Simulation.Guild.IGuildHost.Lairs => Creatures.Lairs;
        bool Simpiens.Simulation.Guild.IGuildHost.IsLairCharted(int lairIndex) => Creatures.IsCharted(lairIndex);
        int Simpiens.Simulation.Workshops.IWorkshopHost.GetSectorForPosition(Vec2 position) => GetSectorForPosition(position);
        bool Simpiens.Simulation.Workshops.IWorkshopHost.TryGetCrawler(EntityId crawlerId, out AgentState crawler) => ((Simpiens.Simulation.Guild.IGuildHost)this).TryGetCrawler(crawlerId, out crawler);

        bool Simpiens.Simulation.Guild.IGuildHost.TryGetSector(byte sectorId, out SectorDefinition sector)
        {
            sector = default;
            return _sectors != null && _sectors.TryGetSector(sectorId, out sector);
        }

        bool Simpiens.Simulation.Guild.IGuildHost.IsSectorCharted(byte sectorId) => _sectors != null && _sectors.IsExplored(sectorId);

        bool Simpiens.Simulation.Guild.IGuildHost.ChartSector(byte sectorId, EntityId by)
        {
            if (_sectors == null || !_sectors.TryGetSector(sectorId, out _)) return false;
            MarkSectorExplored(sectorId);
            var lairs = Creatures.Lairs;
            for (int l = 0; l < lairs.Count; l++)
            {
                if (GetSectorForPosition(lairs[l].Definition.Position) == sectorId)
                    Creatures.ChartLair(l, by);
            }
            return true;
        }

        bool Simpiens.Simulation.Guild.IGuildHost.TryGetNodePosition(EntityId resourceId, out Vec2 position)
        {
            var node = _worldRegistry?.GetEntity(resourceId);
            if (node == null) _dormantNodes.TryGetValue(resourceId, out node);
            position = node != null ? node.Position : default;
            return node != null;
        }

        /// <summary>The resource nodes in a sector, ready (in the registry) or dormant (set aside until they regrow), by id.</summary>
        void Simpiens.Simulation.Guild.IGuildHost.NodesIn(byte sectorId, List<EntityId> into)
        {
            into.Clear();
            foreach (var kvp in _resources)
            {
                var node = _worldRegistry?.GetEntity(kvp.Key);
                if (node == null) _dormantNodes.TryGetValue(kvp.Key, out node);
                if (node != null && GetSectorForPosition(node.Position) == sectorId) into.Add(kvp.Key);
            }
            into.Sort((a, b) => a.CompareTo(b)); // the dictionary's order is not the simulation's
        }

        public uint CaravanLoanBalance => _market.CaravanLoanBalance;
        public uint CaravanLoanTakenCount => _market.CaravanLoanTakenCount;

        TradeStallData ISupplyHost.PayLoanInstallment(TradeStallData stall, uint currentTick) => _market.PayLoanInstallment(stall, Economy, currentTick);

        TradeStallData ISupplyHost.PayWages(TradeStallData stall, uint currentTick) => Workshops.PayWages(this, Guild.PayWages(this, stall, currentTick), currentTick);

        bool ISupplyHost.StationStands(Simpiens.Simulation.Items.StationKind kind)
        {
            var workshops = Workshops;
            for (int i = 0; i < workshops.Count; i++) if (workshops[i].Kind == kind && workshops[i].Built) return true;
            return false;
        }

        bool ISupplyHost.StationWorks(Simpiens.Simulation.Items.StationKind kind)
        {
            var workshops = Workshops;
            bool artisan = Simpiens.Simulation.Items.StationTable.Get(kind).Worker == Simpiens.Simulation.Items.StationWorker.Artisan;
            for (int i = 0; i < workshops.Count; i++)
            {
                if (workshops[i].Kind != kind || !workshops[i].Built) continue;
                if (!artisan || workshops.ArtisanAt(i) != default) return true;
            }
            return false;
        }
        /// <summary>The outpost's masterpieces (Epic 11, S8.3), the workshops': the door the sale, the guild's gift and the piles share.</summary>
        public Simpiens.Simulation.Workshops.MasterpieceService Masterpieces => Workshops.Masterpieces;

        void Simpiens.Simulation.Loot.IPileWorld.MasterpieceTakenUp(ushort masterpiece, EntityId taker) => Workshops.Masterpieces.TakenUp(masterpiece, taker);

        Simpiens.Simulation.Workshops.CraftStep IIntentExecutionContext.WorkStation(int stationIndex) => Workshops.Work(this, stationIndex, _clock != null ? (uint)_clock.CurrentTick : 0u, Seed);

        public uint CurrentTick => _clock != null ? (uint)_clock.CurrentTick : (uint)_fallbackTick;
        public int IntentFaults { get; private set; }
        public string FirstIntentFault { get; private set; }
        internal Dictionary<EntityId, ActiveIntentState> ActiveIntents => _activeIntents;
        IReadOnlyDictionary<EntityId, ActiveIntentState> IIntentExecutionContext.ActiveIntents => _activeIntents;
        EntityId IIntentExecutionContext.PlayerEntityId => PlayerEntityId;

        int IIntentExecutionContext.GetSectorForPosition(Vec2 position) => GetSectorForPosition(position);

        public SimulationManager(
            IWorldRegistry worldRegistry,
            ISpatialPartition spatialPartition,
            ISimulationClock clock = null,
            IGroupRegistry groupRegistry = null,
            INarrativeChronicleService chronicleService = null,
            ISectorRegistry sectors = null,
            IPlayerInterventionService interventionService = null,
            IAgentRegistry agentRegistry = null,
            IAgentConsequenceService consequenceService = null,
            IEconomyLedger economyLedger = null,
            IIntentHandlerRegistry intentRegistry = null,
            ISupplyService supplyService = null)
        {
            _worldRegistry = worldRegistry;
            _spatialPartition = spatialPartition;
            _clock = clock;
            _locomotion = new Locomotion(_spatialPartition, _worldRegistry, _clock);
            _groupRegistry = groupRegistry;
            _chronicleService = chronicleService;
            _sectors = sectors;
            _social = new SocialDynamics(_worldRegistry, _groupRegistry, _sectors, _chronicleService, _clock);
            _interventionService = interventionService;
            _agentRegistry = agentRegistry ?? new Simpiens.Simulation.AgentRegistry();
            _consequenceService = consequenceService ?? new Simpiens.Cognition.AgentConsequenceService(_groupRegistry, _spatialPartition, _chronicleService);
            _economyLedger = economyLedger ?? new EconomyLedger();
            _market = new Market(_economyLedger, _sectors, _chronicleService);
            _lodging = new Lodging(_locomotion);
            _intentRegistry = intentRegistry ?? IntentHandlerRegistry.CreateDefault();
            _supplyService = supplyService ?? new SupplyService(); // keeps its own tuning until a session applies one

            if (_clock != null)
            {
                _clock.OnSimulationTick += HandleSimulationTick;
            }
        }

        public void Dispose()
        {
            if (_clock != null)
            {
                _clock.OnSimulationTick -= HandleSimulationTick;
            }
        }

        private void HandleSimulationTick(long currentTick)
        {
            SimulateTick(currentTick);
        }

        public void RecordStoryEvent(in ChronicleEvent evt)
        {
            _chronicleService?.RecordEvent(evt);
        }

        internal int GetSectorForPosition(Vec2 position)
        {
            return _sectors != null ? _sectors.GetSectorAt(position).Id : 0;
        }

        public void Pause()
        {
            IsPaused = true;
            _clock?.SetTimeMultiplier(0f);
        }

        public void Resume()
        {
            IsPaused = false;
            if (_clock != null && _clock.TimeMultiplier <= 0f)
            {
                _clock.SetTimeMultiplier(1f);
            }
        }

        public void EnqueueIntent(AgentIntent intent)
        {
            _intentQueue.Enqueue(intent);
        }

        public uint SessionEpoch { get; private set; } = 1;

        public Simpiens.Cognition.CognitionScheduler Cognition { get; } = new Simpiens.Cognition.CognitionScheduler();

        public void ProcessQueuedIntents()
        {
            // Cognition finishes in thread-pool order; apply this tick's arrivals in agent-id order instead
            _pendingIntents.Clear();
            while (_intentQueue.TryDequeue(out var queued))
            {
                if (queued == null) continue;
                if (queued.SessionEpoch != 0 && queued.SessionEpoch != SessionEpoch)
                {
                    // Decided before the last respawn: its agent is gone, and the id now belongs to a new one
                    SimLog.Cognition.ZLogDebug($"Dropped a {queued.GetType().Name} decided in session {queued.SessionEpoch} (now {SessionEpoch}) for {SimLog.Agent(queued.AgentId)}");
                    continue;
                }
                _pendingIntents.Add(queued);
            }
            StableSort.Sort(_pendingIntents, (a, b) => a.AgentId.CompareTo(b.AgentId));

            for (int p = 0; p < _pendingIntents.Count; p++)
            {
                var intent = _pendingIntents[p];
                Vec2 initialPos = Vec2.Zero;
                if (_worldRegistry != null)
                {
                    var node = _worldRegistry.GetEntity(intent.AgentId);
                    if (node != null) initialPos = node.Position;
                }

                // Main-thread copy of why this intent was chosen (single writer for AgentState)
                if (_agentRegistry != null && _agentRegistry.TryGetAgent(intent.AgentId, out var decidingAgent))
                {
                    decidingAgent.LastDecision = intent.Decision;
                    if (intent.Decision.Goal1 != null) decidingAgent.LastRankedDecision = intent.Decision;
                }

                // Register as the current active intent for this agent
                if (!_activeIntents.ContainsKey(intent.AgentId)) InsertSorted(_activeIntentOrder, intent.AgentId);
                _activeIntents[intent.AgentId] = new ActiveIntentState
                {
                    Intent = intent,
                    CurrentWaypointIndex = 0,
                    LastSampledPosition = initialPos
                };
            }
            _pendingIntents.Clear();
        }

        private sealed class EntityIdComparer : IComparer<EntityId>
        {
            public static readonly EntityIdComparer Instance = new EntityIdComparer();
            public int Compare(EntityId x, EntityId y) => x.CompareTo(y);
        }

        private static void InsertSorted(List<EntityId> sorted, EntityId id)
        {
            int index = sorted.BinarySearch(id, EntityIdComparer.Instance);
            if (index < 0) sorted.Insert(~index, id);
        }

        private static void RemoveSorted(List<EntityId> sorted, EntityId id)
        {
            int index = sorted.BinarySearch(id, EntityIdComparer.Instance);
            if (index >= 0) sorted.RemoveAt(index);
        }

        public bool AbortIntent(EntityId agentId)
        {
            ProcessQueuedIntents();

            if (_activeIntents.TryGetValue(agentId, out var state))
            {
                _activeIntents.Remove(agentId);
                RemoveSorted(_activeIntentOrder, agentId);
                CompleteIntent(state.Intent, IntentResult.Aborted);
                return true;
            }
            return false;
        }

        private void ProcessInfluenceEvent(in InfluenceEvent influence, uint currentTick)
        {
            SimLog.Intervention.ZLogDebug($"Applying player command {influence.CommandType}");
            switch (influence.CommandType)
            {
                case InfluenceCommandType.PostBounty:
                    ExecutePostBountyCommand(influence.PostBounty, currentTick);
                    break;

                case InfluenceCommandType.CancelBounty:
                    ExecuteCancelBountyCommand(influence.CancelBounty, currentTick);
                    break;

                case InfluenceCommandType.UpdateStallPrices:
                    ExecuteUpdateStallPricesCommand(influence.UpdateStallPrices);
                    break;

                case InfluenceCommandType.Playtest:
                    ExecutePlaytestCommand(influence.Playtest, currentTick);
                    break;
                case InfluenceCommandType.CalmCrawler:
                    ExecuteCalmCrawlerCommand(influence.CalmCrawler);
                    break;

                // The guild (Epic 10 G4): its service decides each by GuildRules and logs a refusal
                case InfluenceCommandType.Recruit:
                    Guild.Recruit(this, influence.Recruit.CrawlerId, influence.Recruit.Wage, currentTick);
                    break;

                // A crawler holds one role at a time (Epic 10 Part 2, D6, D8): a member's or an artisan's terms
                case InfluenceCommandType.Dismiss:
                    if (Workshops.IsArtisan(influence.Dismiss.CrawlerId)) Workshops.Dismiss(this, influence.Dismiss.CrawlerId, currentTick);
                    else Guild.Dismiss(this, influence.Dismiss.CrawlerId, currentTick);
                    break;

                case InfluenceCommandType.SetWage:
                    if (Workshops.IsArtisan(influence.SetWage.CrawlerId)) Workshops.SetWage(this, influence.SetWage.CrawlerId, influence.SetWage.Wage, currentTick);
                    else Guild.SetWage(this, influence.SetWage.CrawlerId, influence.SetWage.Wage, currentTick);
                    break;

                // Expeditions (Epic 10 G5)
                case InfluenceCommandType.DispatchExpedition:
                    Guild.Dispatch(this, influence.DispatchExpedition, currentTick);
                    break;

                case InfluenceCommandType.RecallExpedition:
                    Guild.Recall(this, influence.RecallExpedition.PartySlot, currentTick);
                    break;

                // The guildhall's parties (Epic 10 Part 2, W5)
                case InfluenceCommandType.FormParty:
                    Guild.FormParty(this, influence.FormParty, currentTick);
                    break;

                // Techniques (Epic 11, S4.6, D16): the patron proposes, the crawler disposes
                case InfluenceCommandType.SponsorTechnique:
                    Simpiens.Simulation.Guild.SponsorRules.Sponsor(Guild, Workshops, this, influence.SponsorTechnique.CrawlerId, influence.SponsorTechnique.Technique, currentTick);
                    break;

                case InfluenceCommandType.GiveGear:
                    Guild.GiveGear(this, influence.GiveGear.CrawlerId, influence.GiveGear.Item, currentTick, influence.GiveGear.Against, influence.GiveGear.ForFighting);
                    break;

                // The workshops (Epic 10 Part 2)
                case InfluenceCommandType.BuildStation:
                    Workshops.Build(this, influence.BuildStation.StationIndex, currentTick);
                    break;

                case InfluenceCommandType.HireArtisan:
                    Workshops.Hire(this, influence.HireArtisan.CrawlerId, influence.HireArtisan.StationIndex, influence.HireArtisan.Wage, currentTick);
                    break;

                case InfluenceCommandType.OrderStation:
                    Workshops.Order(this, influence.OrderStation.StationIndex, influence.OrderStation.Item, influence.OrderStation.Count, influence.OrderStation.Repair);
                    break;

                case InfluenceCommandType.SetShifts:
                    Workshops.SetShifts(this, influence.SetShifts.CrawlerId, influence.SetShifts.Shifts);
                    break;

                // Decor (Epic PLACES plan 4, E.5, D6)
                case InfluenceCommandType.PlaceDecor:
                    Decor.Place(this, influence.PlaceDecor.SlotIndex, influence.PlaceDecor.Kind, (uint)currentTick);
                    break;

                case InfluenceCommandType.TakeOutDecor:
                    Decor.TakeOut(influence.TakeOutDecor.SlotIndex, (uint)currentTick);
                    break;

                // Aspirations & petitions (Epic LIFE-3, L7.2, Q3)
                case InfluenceCommandType.AnswerPetition:
                    Simpiens.Simulation.Life.AspirationRules.AnswerPetition(this, influence.AnswerPetition.CrawlerId, influence.AnswerPetition.Grant, currentTick);
                    break;

                // Emergency caravan loan (Epic SHELL, SHL-1, D2)
                case InfluenceCommandType.RequestLoan:
                    if (!_market.RequestLoan(influence.RequestLoan.StallId, Economy, (uint)currentTick, out string loanRefusal))
                    {
                        SimLog.Intervention.ZLogWarning($"RequestLoan rejected: {loanRefusal}");
                    }
                    break;

                case InfluenceCommandType.RepayLoan:
                    if (!_market.RepayLoan(influence.RepayLoan.StallId, influence.RepayLoan.Amount, (uint)currentTick, out _, out string repayRefusal))
                    {
                        SimLog.Intervention.ZLogWarning($"RepayLoan rejected: {repayRefusal}");
                    }
                    break;

                // One-way descent to next floor (Epic 12, D1.4): drained atomically by SessionHost at end of tick
                case InfluenceCommandType.DescendToNextFloor:
                    _descentRequested = true;
                    _descentStoryShare = influence.Descend.StoryFollowerShare >= 0f ? influence.Descend.StoryFollowerShare : (float?)null;
                    break;
            }
        }

        /// <summary>
        /// A playtest tool, applied on the tick (2026-11-20): its standing with the player at its most, or downed where it stands
        /// as a stone beetle's blow would (its bleeding clock started: in danger it bleeds out unless carried out; out of danger
        /// the fallen's rule stops the clock at once, a downing survived with its scar, and it lies until it heals).
        /// </summary>
        private void ExecutePlaytestCommand(in Simpiens.Intervention.PlaytestCommand cmd, long currentTick)
        {
            var node = _worldRegistry?.GetEntity(cmd.CrawlerId);
            var agent = node?.Agent;
            if (agent == null || agent.HasLeft)
            {
                SimLog.Intervention.ZLogWarning($"Playtest {cmd.Action} rejected: no crawler {SimLog.Agent(cmd.CrawlerId)}");
                return;
            }
            uint tick = (uint)currentTick;
            switch (cmd.Action)
            {
                case Simpiens.Intervention.PlaytestAction.MaxStanding:
                    if (agent.Memory == null) return;
                    var was = agent.Memory.GetAffinity(Simpiens.Simulation.WorldRegistry.PlayerEntityId, tick);
                    agent.Memory.SetAffinity(Simpiens.Simulation.WorldRegistry.PlayerEntityId, new Simpiens.Cognition.Social.AffinityRecord(100, 100, 0, was.Respect, was.InteractionCount, tick));
                    SimLog.Intervention.ZLogInformation($"Playtest: {SimLog.Agent(node.Id)}'s warmth and trust toward the player at their most");
                    break;
                case Simpiens.Intervention.PlaytestAction.Down:
                    if (agent.IsDowned) return;
                    agent.Health = 0f;
                    agent.IsDowned = true;
                    agent.DownedBy = DeathCause.Creature;
                    agent.DownedDetail = (byte)Simpiens.Simulation.Creatures.CreatureKind.StoneBeetle;
                    agent.Activity.TimesDowned++;
                    agent.BleedsOutAt = tick + DayClock.Hours(BleedOutHours);
                    SimLog.Intervention.ZLogInformation($"Playtest: {SimLog.Agent(node.Id)} downed at {node.Position}");
                    _chronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.CrawlerDowned, node.Id, default, GetSectorForPosition(node.Position), tick, ChronicleIntensity.Crisis));
                    break;
            }
        }

        /// <summary>The dossier's Calm Frustration, applied on the tick: what Unity's dashboard did directly to the crawler.</summary>
        private void ExecuteCalmCrawlerCommand(in CalmCrawlerCommand cmd)
        {
            var node = _worldRegistry?.GetEntity(cmd.CrawlerId);
            var agent = node?.Agent;
            if (agent == null)
            {
                SimLog.Intervention.ZLogWarning($"Calm rejected: no crawler {SimLog.Agent(cmd.CrawlerId)}");
                return;
            }
            agent.Frustration = 0f;
            agent.RelieveFrustration(100f);
            agent.TriggerReliefVisual();
            SimLog.Intervention.ZLogInformation($"Player calmed {SimLog.Agent(node.Id)} (frustration -> 0)");
        }

        /// <summary>
        /// Applies a session's economy tuning (SwarmSpawner, on every respawn). The tuning is immutable, so the snapshot
        /// shares it by reference with background cognition. A null tuning falls back to the default.
        /// </summary>
        public void SetEconomy(EconomyTuning economy)
        {
            _economy = economy ?? EconomyTuning.Default;
            _supplyService?.Configure(_economy.Supply);
            _spatialPartition?.SetEconomy(_economy);
            _consequenceService?.SetPace(_economy.Day);
        }

        public void Tick()
        {
            if (_clock != null)
            {
                SimulateTick(_clock.CurrentTick);
            }
            else
            {
                _fallbackTick++;
                SimulateTick(_fallbackTick);
            }
        }

        public void Tick(long currentTick)
        {
            SimulateTick(currentTick);
        }

        public void SimulateTick(long tick)
        {
            if (IsPaused || (_clock != null && _clock.IsPaused)) return;

            SimLog.CurrentTick = tick;

            // Decisions dispatched on earlier ticks land now, in agent-id order, whatever order they finished in
            Cognition.ApplyDue(tick);

            // Register queued intents (cognition's decisions just applied, plus any enqueued directly)
            ProcessQueuedIntents();

            uint currentTick = (uint)tick;

            // Drain and process player interventions
            if (_interventionService != null)
            {
                while (_interventionService.TryDequeueInfluence(out var influence))
                {
                    ProcessInfluenceEvent(influence, currentTick);
                }
            }

            // Check bounty expirations
            _market.ExpireBounties(currentTick);

            // Tick group registry to handle directive expirations
            if (_groupRegistry != null)
            {
                _groupRegistry.Tick(currentTick);
            }

            // Execute active intents if registry is present. A handler that throws aborts its own intent only (ROADMAP
            // §1A.2 #17): the agents after it still run, every finished intent is removed once, and the fault is counted
            if (_worldRegistry != null)
            {
                _keysToRemove.Clear();

                try
                {
                    for (int k = 0; k < _activeIntentOrder.Count; k++)
                    {
                        var agentId = _activeIntentOrder[k];
                        if (!_activeIntents.TryGetValue(agentId, out var state)) continue;

                        // An agent whose node no longer exists is aborted
                        var node = _worldRegistry.GetEntity(agentId);
                        IntentResult result = IntentResult.Aborted;
                        if (node != null)
                        {
                            try
                            {
                                result = ExecuteIntent(node, state);
                            }
                            catch (Exception ex)
                            {
                                RecordIntentFault(ex, "executing", agentId, state.Intent, currentTick);
                                result = IntentResult.Aborted;
                            }
                        }

                        if (result != IntentResult.InProgress)
                        {
                            _keysToRemove.Add(agentId);
                            try
                            {
                                CompleteIntent(state.Intent, result);
                            }
                            catch (Exception ex)
                            {
                                RecordIntentFault(ex, "completing", agentId, state.Intent, currentTick);
                            }
                        }
                    }
                }
                finally
                {
                    int removeCount = _keysToRemove.Count;
                    for (int i = 0; i < removeCount; i++)
                    {
                        _activeIntents.Remove(_keysToRemove[i]);
                        RemoveSorted(_activeIntentOrder, _keysToRemove[i]);
                    }
                }
            }

            // Supply faucets (resource regrowth, stall caravan) in a fixed slot after intent execution
            _supplyService?.Tick(currentTick, this);

            // The guild's expedition moves on from where the intents left its members (Epic 10 G5)
            Guild.TickExpedition(this, currentTick);

            // The stations' crews: each one's order follows its artisan's shift (Epic 10 Part 2, W1.3)
            Workshops.TickShifts(this, currentTick);

            // The stations nobody works: a brew barrel's batch ferments by itself (Epic PLACES plan 2, T.4, D5)
            Workshops.TickUnworked(this, currentTick);

            // A business left to nobody finds its owner at 06:00 (Epic PLACES plan 3, B.2, D3)
            if (currentTick > 0 && currentTick % DayClock.TicksPerDay == 0) Businesses.DrawOwners(this, Workshops, _worldRegistry?.ActiveEntities, Seed, (uint)currentTick);

            // At the end of a business's hours its owner takes the day's takings past the reserve (B.3, D4)
            Businesses.Tick(this, Workshops, _worldRegistry?.ActiveEntities, (uint)currentTick);

            // Evaluate Hearth Dynamics, Proximity Bonding & Succession every 50 ticks
            if (currentTick % 50 == 0)
            {
                EvaluateHearthProximity(currentTick);
                EvaluateLeadershipSuccession(currentTick);
            }

            // Evaluate resident aspirations and patron petitions every 120 ticks (Epic LIFE-3, L7.2)
            if (currentTick > 0 && currentTick % Simpiens.Simulation.Life.AspirationRules.EvaluationIntervalTicks == 0)
            {
                Simpiens.Simulation.Life.AspirationRules.EvaluateTick(this, currentTick);
            }

            // Evaluate Wandering Bard evening tavern sets every 600 ticks (Epic LIFE-3, L8.2, A3)
            if (currentTick > 0 && currentTick % Simpiens.Simulation.Life.DrifterArchetypeRules.BardPulseIntervalTicks == 0)
            {
                Simpiens.Simulation.Life.DrifterArchetypeRules.EvaluateBardSets(this, (uint)currentTick);
            }

            _seating.Validate(_activeIntents); // a seat stays taken only while its holder sits there (Epic PLACES plan 1, F.6)
            _drilling.Validate(_activeIntents); // a dummy stays taken only while its holder drills there (Epic PLACES plan 4, Y.2)

            // Generate the thread-safe global snapshot for any cognitive agents that poll this frame
            if (_spatialPartition != null && _worldRegistry != null)
            {
                if (_sectors != null) _spatialPartition.SetExploredSectors(_sectors.ExploredMask);
                _spatialPartition.SetChartedLairs(Creatures.ChartedMask); // the lairs known to everyone (Epic 10 Part 3, K2.3)
                _spatialPartition.SetBossLairs(Creatures.BossMask); // the lairs whose boss lives (K10.2a)
                Creatures.NamedLairs(out ulong namedLow, out ulong namedHigh);
                _spatialPartition.SetNamedLairs(namedLow, namedHigh); // the lairs a named creature leads, by its rank (Epic 11, S7.2)
                ulong built = Workshops.BuiltMask;
                _spatialPartition.SetBuiltStations(built); // the stations standing: a drill yard (Epic 11, S3.4)
                _spatialPartition.SetOccupiedStations(_drilling.OccupiedMask); // the dummies with a crawler at them (Epic PLACES plan 4, Y.2)
                _spatialPartition.SetOpenVenues(Simpiens.Simulation.World.VenueRules.OpenMask(Map, currentTick, built, Workshops.KeptMask(this, (uint)currentTick))); // the venues open (Epic LIFE-1 plan 2, L2.3, T.4)
                _spatialPartition.SetPiles(Piles.Piles); // the items on the ground (K4.3b)
                _spatialPartition.SetBusinesses(Businesses); // the businesses' shelves (Epic PLACES plan 3, B.4)
                _spatialPartition.SetBeauty(Decor.Beauties); // each building's beauty (Epic PLACES plan 4, E.3)
                _spatialPartition.SetHunts(_market.Hunts); // the hunts' parties (K6.2)
                ValidateBunkOccupancy();
                _spatialPartition.SetOccupiedBunks(_lodging.OccupiedBunks);
                _spatialPartition.UpdateFromRegistry(_worldRegistry, _groupRegistry, _market.ActiveStalls, _market.ActiveBounties);
            }
        }

        private void RecordIntentFault(Exception ex, string phase, EntityId agentId, AgentIntent intent, long tick)
        {
            IntentFaults++;
            FirstIntentFault ??= $"t{tick}: {SimLog.Agent(agentId)} {intent?.GetType().Name} threw while {phase}: {ex.GetType().Name}: {ex.Message}";
            SimLog.Planning.ZLogError(ex, $"{SimLog.Agent(agentId)} {intent?.GetType().Name} threw while {phase}; its intent is removed");
        }

        internal IntentResult ExecuteIntent(WorldEntity node, ActiveIntentState state)
        {
            if (_intentRegistry != null)
            {
                return _intentRegistry.ExecuteIntent(node, state, this);
            }
            return IntentResult.Success;
        }

        private void CompleteIntent(AgentIntent intent, IntentResult result)
        {
            if (intent is HarvestResourceIntent hri)
            {
                hri.Path?.ReturnToPool();
            }
            else if (intent is WanderIntent wi)
            {
                wi.Path?.ReturnToPool();
            }
            else if (intent is PanicIntent pi)
            {
                pi.Path?.ReturnToPool();
            }
            else if (intent is ScoutIntent si)
            {
                si.Path?.ReturnToPool();
            }
            else if (intent is ShareResourceIntent sri)
            {
                sri.Path?.ReturnToPool();
            }
            else if (intent is LeaveOutpostIntent loi)
            {
                loi.Path?.ReturnToPool();
            }
            else if (intent is RetreatIntent ri)
            {
                ri.Path?.ReturnToPool();
            }
            else if (intent is FleeIntent fi)
            {
                fi.Path?.ReturnToPool();
            }
            else if (intent is SeekPeerIntent spi)
            {
                spi.Path?.ReturnToPool();
            }
            else if (intent is GiveGiftIntent ggi)
            {
                ggi.Path?.ReturnToPool();
            }
            else if (intent is CarryIntent ci)
            {
                ci.PathToFallen?.ReturnToPool();
                ci.PathOut?.ReturnToPool();
            }
            else if (intent is GiveMedicineIntent gmi)
            {
                gmi.Path?.ReturnToPool();
            }
            else if (intent is DrillIntent di)
            {
                di.Path?.ReturnToPool();
            }
            else if (intent is HuntIntent hi)
            {
                hi.Path?.ReturnToPool();
            }
            else if (intent is PickUpIntent pui)
            {
                pui.Path?.ReturnToPool();
            }
            else if (intent is WorkStationIntent wsi)
            {
                wsi.Path?.ReturnToPool();
            }
            else if (intent is RecreateIntent rci)
            {
                rci.Path?.ReturnToPool();
            }
            else if (intent is ServeIntent svi)
            {
                svi.Path?.ReturnToPool();
            }

            if (_consequenceService != null && _agentRegistry != null && _agentRegistry.TryGetAgent(intent.AgentId, out var agentState))
            {
                _consequenceService.ApplyConsequences(agentState, intent, result, _clock != null ? (uint)_clock.CurrentTick : 0);
            }

            intent?.OnComplete?.Invoke(result);
        }
    }
}
