using System;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Evaluators;
using Simpiens.Cognition.Groups;
using Simpiens.Cognition.Inventory;
using Simpiens.Cognition.Memory;
using Simpiens.Cognition.Planning;
using Simpiens.Entities;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Spatial;
using Simpiens.Diagnostics;
using ZLogger;

namespace Simpiens.Cognition
{
    /// <summary>
    /// Pure C# authoritative data representation of an agent's internal state.
    /// Completely decoupled from Unity GameObjects and MonoBehaviours to enable
    /// headless simulation, save/load serialization, and off-screen execution.
    /// </summary>
    public class AgentState : ISocialAgent
    {
        public const float DefaultBaseSpeed = 2.0f;
        public const float FixedTickDeltaTime = 0.1f;

        // Identity & Transform
        public EntityId AgentId { get; set; }
        public Vec2 Position { get; set; }
        public Vec2 Velocity { get; set; }
        public float BaseSpeed { get; set; } = DefaultBaseSpeed;

        // Biological Drives & Needs
        public AgentNeeds Needs { get; set; } = AgentNeeds.Default;
        public float Hunger
        {
            get => Needs.Hunger;
            set => Needs = new AgentNeeds(value, Needs.Energy, Needs.Social);
        }
        public float Energy
        {
            get => Needs.Energy;
            set => Needs = new AgentNeeds(Needs.Hunger, value, Needs.Social);
        }
        public float Social
        {
            get => Needs.Social;
            set => Needs = new AgentNeeds(Needs.Hunger, Needs.Energy, value);
        }
        public float Frustration { get; set; } = 0f;

        /// <summary>What this agent has done this session (a field, so the simulation records into it in place).</summary>
        public AgentActivity Activity = AgentActivity.Empty;

        // Inventory & Economic Primitives
        public AgentInventory Inventory { get; set; }

        public bool HasFoodInInventory
        {
            // Any food in the pack. Setting it true without food packs a ration (a quirk kept on purpose: a plot's harvest; AGENTS.md, items), false
            // takes one food out
            get => Inventory.HasAny(Simpiens.Simulation.Items.ItemCategory.Food);
            set
            {
                if (Inventory == null) return;
                if (value)
                {
                    if (!Inventory.HasAny(Simpiens.Simulation.Items.ItemCategory.Food))
                    {
                        Inventory.TryAddItem(new ItemInstance(ItemType.Ration, 1, 5), out _);
                    }
                }
                else
                {
                    var food = Inventory.FirstHeld(Simpiens.Simulation.Items.ItemCategory.Food);
                    if (food != ItemType.None) Inventory.TryRemoveItem(food, 1);
                }
            }
        }

        // Epistemic & Relational Memory
        public AgentMemory Memory { get; set; }

        // Sociopolitical Collective Standing
        /// <summary>
        /// This crawler's copy of its memberships, for cognition (Epic 10 G4, D1). The group registry owns them; the copy is
        /// refreshed every tick (AgentRuntime) and after any change main-thread code makes, and it is not saved.
        /// </summary>
        public MembershipSet Memberships { get; set; }

        /// <summary>Its part in the guild's expedition (Epic 10 G5), a copy refreshed every tick as the memberships are; not saved.</summary>
        public ExpeditionOrder Expedition { get; set; }

        /// <summary>Its part in its station's work (Epic 10 Part 2, W1.3), a copy refreshed every tick as the expedition's is; not saved.</summary>
        public StationOrder Station { get; set; }

        /// <summary>The bunk the guild keeps for it in the barracks (Epic 10 Part 2, W5.2), a copy refreshed every tick as the expedition's is; not saved.</summary>
        public KeptBunk Bunk { get; set; }

        /// <summary>
        /// It did a tick of a station's work this tick (W1.3, D15): its handler marks it, during the simulation's tick, and
        /// the state's own tick, after it, drains the station's rate and clears it. Not saved: it lasts a tick.
        /// </summary>
        public bool WorkedStation { get; set; }

        /// <summary>
        /// A muster call rouses this sleeper (Epic 10 Part 2, T5): it has slept past the tired line, and its party is
        /// mustering. On the 24-hour day a party sent at night or at dawn found its members asleep; as RimWorld's drafted
        /// colonists wake, a member who is rested enough answers. One below the tired line sleeps on, needs first (Part 1's Q6).
        /// </summary>
        /// <summary>
        /// A payment of <paramref name="amount"/> at <paramref name="tick"/> (a bounty, a hunt's share, an expedition's share): at
        /// half <paramref name="comfortablePurse"/> or more it is a windfall (Epic LIFE-1 plan 3, R.5, D33), recorded in its life
        /// record with the thought that it earned a rest. True for a windfall.
        /// </summary>
        public bool NoteWindfall(uint amount, uint tick, int comfortablePurse)
        {
            if (comfortablePurse <= 0 || amount < (uint)(comfortablePurse / 2)) return false;
            _life.RecordWindfall(tick);
            Think(Simpiens.Simulation.Life.Thought.EarnedARest, tick);
            return true;
        }

        /// <summary>
        /// The part of its day its routine is in at <paramref name="tick"/> (Epic LIFE-1 plan 3, R.1, D29), as its context computes
        /// it: from its chronotype, its diligence and an artisan's shifts.
        /// </summary>
        public Simpiens.Simulation.Life.RoutineBlock RoutineBlockAt(uint tick) =>
            Simpiens.Simulation.Life.Routine.BlockAt(_life.Chronotype, Personality.Diligence, AgentId, tick, Station.Shifts);

        /// <summary>Its routine day at <paramref name="tick"/> (Epic LIFE-1 plan 3, R.7), as its context computes it.</summary>
        public Simpiens.Simulation.Life.Routine RoutineAt(uint tick) => Simpiens.Simulation.Life.Routine.Of(_life.Chronotype, Personality.Diligence, AgentId, tick);

        /// <summary>
        /// Called in from its day off (Epic LIFE-1 plan 3, R.9, D36): a member keeping to its orders on a rest day (its plan its
        /// orders', under an expedition's stage or on shift) has a work day instead, so the day off's safe zones never fight its
        /// orders. True when it was called in.
        /// </summary>
        public bool CallInIfKeepingOrders(uint tick)
        {
            if (!(Expedition.IsActive || Station.IsActive) || !HasActivePlan || ActiveGoal == null || ActiveGoal.Motive != Simpiens.Cognition.Planning.Motive.Duty) return false;
            var routine = RoutineAt(tick);
            if (_life.IntentionFor(routine.Day) != Simpiens.Simulation.Life.DayIntention.Rest) return false;
            Simpiens.Simulation.Life.IntentionRules.CallIn(ref _life, routine.Day);
            return true;
        }

        /// <summary>The intention it holds for its routine day at <paramref name="tick"/>: a work day before one is drawn (D34).</summary>
        public Simpiens.Simulation.Life.DayIntention IntentionAt(uint tick) => _life.IntentionFor(RoutineAt(tick).Day);

        /// <summary>
        /// Whether its intention for its routine day at <paramref name="tick"/> is due (Epic LIFE-1 plan 3, R.7, D34): once a routine
        /// day, at its first tick awake outside its night (on waking from its night's sleep, most days). The outpost's first
        /// routine day (0) has no night's sleep before it, everyone waking at 06:00 at the session's start, so it is a work day
        /// (R.8: a resident who took up a bounty that morning and drew a day off at its waking hour left it unfinished). A drifter
        /// draws none.
        /// </summary>
        public bool IntentionDue(uint tick, out long day)
        {
            day = -1;
            if (IsDrifter || IsExhaustionCollapsed || VisualState == AgentVisualState.Sleeping || VisualState == AgentVisualState.Resting) return false;
            var routine = RoutineAt(tick);
            day = routine.Day;
            return routine.Day >= 1 && _life.IntentionDay != routine.Day + 1 && routine.BlockAt(tick) != Simpiens.Simulation.Life.RoutineBlock.Night;
        }

        /// <summary>
        /// Draws and begins its intention for routine day <paramref name="day"/> (D34): its odds from its weariness, a windfall within
        /// the last game day, its purse against <paramref name="purseTarget"/>, its passions and its wants.
        /// </summary>
        public Simpiens.Simulation.Life.DayIntention DrawIntention(long day, uint tick, ulong seed, in Simpiens.Simulation.Life.RhythmTuning rhythm, int purseTarget, bool partnerResting = false)
        {
            bool passion = false;
            var traits = Traits;
            for (int s = 0; s < Simpiens.Simulation.Skills.SkillTable.Capacity && !passion; s++)
                passion = traits.PassionFor((Simpiens.Simulation.Skills.Skill)s) != Simpiens.Simulation.Skills.Passion.None;
            bool want = false;
            for (int w = 0; w < Simpiens.Simulation.Life.CrawlerLife.WantCapacity && !want; w++) want = _life.WantAt(w).Want != 0;
            int gold = Inventory != null ? Inventory.Gold : 0;
            var odds = Simpiens.Simulation.Life.IntentionRules.For(rhythm, _life.Weariness, Simpiens.Simulation.Life.IntentionRules.WindfallWithinADay(_life.LastWindfall, tick),
                purseTarget > 0 && gold > purseTarget, passion, want, partnerResting);
            var intention = Simpiens.Simulation.Life.IntentionRules.IsOutpostRestDay(rhythm, day) ? Simpiens.Simulation.Life.DayIntention.Rest // Q11's switch (D37)
                : Simpiens.Simulation.Life.IntentionRules.Draw(odds, seed, AgentId, day);
            Simpiens.Simulation.Life.IntentionRules.Begin(ref _life, intention, day, tick); // drawn as it got up: when it woke (Epic PLACES plan 1, G.3)
            return intention;
        }

        /// <summary>
        /// Whether a sleeper (in a bunk or rough) is up at <paramref name="tick"/>: rested or too hungry to sleep on, at the
        /// session's lines; in its routine's night it dozes on at full energy until its waking hour, and only hunger's line wakes
        /// it (Epic LIFE-1 plan 3, R.3, D31). The longest sleep is the intent's.
        /// </summary>
        public bool WakesAt(in Simpiens.Simulation.Economy.DayTuning day, uint tick) =>
            RoutineBlockAt(tick) == Simpiens.Simulation.Life.RoutineBlock.Night ? Hunger >= day.WakeHunger : day.Wakes(Energy, Hunger);

        public bool IsCalledFromSleep => Expedition.Stage == Simpiens.Simulation.Guild.ExpeditionStage.Muster && Energy >= Considerations.TiredEnergy;
        public IdentityTag Identity { get; set; } = IdentityTag.Default;

        /// <summary>Stable traits (review §3.2). Neutral by default; set once at spawn.</summary>
        public Simpiens.Cognition.Contracts.AgentPersonality Personality { get; set; }

        /// <summary>
        /// What the crawler looks like (Epic UI-Beta B1): drawn at spawn on its own random salt and saved; views read it.
        /// No decision reads it (CognitionReadsNoLookTests) until lineage traits are designed (Q5). Unset for a crawler built by hand.
        /// </summary>
        public Simpiens.Simulation.People.CrawlerLook Look { get; set; }

        /// <summary>
        /// Its skills (Epic 10 Part 3, K9.1): the experience of each, drawn at spawn and raised by practice on the main thread
        /// (<see cref="Practise"/>); saved in its record. Cognition reads a copy.
        /// </summary>
        public Simpiens.Simulation.Skills.SkillSet Skills { get; set; }

        /// <summary>
        /// Adds practice in <paramref name="skill"/>, up to <paramref name="ceiling"/>; true when a level was gained, with the
        /// level it now has. Main thread. Internal (Epic 10 Part 3, K9.8a): practice enters through the simulation's
        /// <see cref="Simpiens.Simulation.Skills.ISkillPractice"/>, by the work done; tests set a skill by hand here.
        /// </summary>
        internal bool Practise(Simpiens.Simulation.Skills.Skill skill, int experience, out int level, int ceiling = Simpiens.Simulation.Skills.SkillRules.MaxLevel)
        {
            var skills = Skills;
            bool gained = skills.Practise(skill, experience, out level, ceiling);
            Skills = skills;
            return gained;
        }

        /// <summary>
        /// What it last practised at its own work and when (Epic 11, S3.1, D9): a learner nearby at the same work may be taught
        /// by it within the hour. Work in progress, not saved: after a load nobody mentors until they practise again.
        /// </summary>
        public Simpiens.Simulation.Skills.SkillWork LastPracticed { get; internal set; }
        public uint LastPracticedAt { get; internal set; }

        /// <summary>When it last drilled at a yard (Epic 11, S3.4, D10), for the station window's "drilled today". Not saved.</summary>
        public uint LastDrilledAt { get; internal set; }

        /// <summary>
        /// Who it has become (Epic 11, A3, D1): its passions, teachers, deeds and, later, its techniques, calling, epithet,
        /// earned traits and scars. Written on the main thread, saved in its record; cognition reads a copy.
        /// </summary>
        public Simpiens.Simulation.Skills.CrawlerTraits Traits { get; set; }

        /// <summary>
        /// Who it is living as (Epic LIFE-1, L0.8, D6): its thoughts and the crawlers they name, and room for wants, fun and the
        /// day's rhythm. Written on the main thread only, saved whole in its record, copied for cognition.
        /// </summary>
        public Simpiens.Simulation.Life.CrawlerLife Life { get => _life; set => _life = value; }

        private Simpiens.Simulation.Life.CrawlerLife _life;

        /// <summary>Eases its boredom by <paramref name="amount"/> (Epic LIFE-1 plan 2, L2.5): an activity's fill. Main thread.</summary>
        internal void Entertain(float amount) => _life.Bore(-amount);

        /// <summary>A spell of free time ended (Epic LIFE-1 plan 2, L2.7, D15): its group tired, its venue tried. Main thread.</summary>
        internal void Spent(int varietyGroup, int venue, int tire)
        {
            _life.Tire(varietyGroup, tire);
            _life.MarkTried(venue);
        }

        /// <summary>It woke from a night's sleep (L2.7): every variety group eased. Main thread.</summary>
        internal void EaseVariety(int amount) => _life.EaseVariety(amount);

        /// <summary>Set when it wakes from a bunk's sleep, taken by the runtime that tick: a want may arise then (plan 2, W.2). Unsaved.</summary>
        public bool JustWoke { get; set; }

        /// <summary>
        /// Wants <paramref name="want"/> from <paramref name="tick"/> (Epic LIFE-1 plan 2, W.2, D20): the one entry, on the main
        /// thread, naming the activity, the venue (its index, or -1) and the friend it is for. Returns whether it was held.
        /// </summary>
        internal bool Want(Simpiens.Simulation.Life.Want want, uint tick, Simpiens.Simulation.Life.Activity activity = Simpiens.Simulation.Life.Activity.None, int venue = -1, EntityId friend = default)
        {
            var row = Simpiens.Simulation.Life.WantTable.Get(want);
            if (row == null) return false;
            var slot = new Simpiens.Simulation.Life.WantSlot
            {
                Want = (ushort)want,
                Activity = (byte)activity,
                Venue = (byte)(venue >= 0 ? venue + 1 : 0),
                ExpiresAt = tick + (uint)(row.Hours * Simpiens.Simulation.DayClock.TicksPerHour),
                Friend = friend,
            };
            return Simpiens.Simulation.Life.WantRules.Add(ref _life, slot);
        }

        /// <summary>Clears the wants run out at <paramref name="tick"/>, thinking each one's thought (W.2). Main thread.</summary>
        internal void ExpireWants(uint tick)
        {
            System.Span<Simpiens.Simulation.Life.WantSlot> expired = stackalloc Simpiens.Simulation.Life.WantSlot[Simpiens.Simulation.Life.CrawlerLife.WantCapacity];
            int n = Simpiens.Simulation.Life.WantRules.Expire(ref _life, tick, expired);
            for (int i = 0; i < n; i++)
            {
                var row = Simpiens.Simulation.Life.WantTable.Get((Simpiens.Simulation.Life.Want)expired[i].Want);
                if (row != null && row.Expired != Simpiens.Simulation.Life.Thought.None) Think(row.Expired, tick, expired[i].Friend);
            }
        }

        /// <summary>A spell of <paramref name="activity"/> at venue <paramref name="venue"/> ended: the wants it answers come true, each thinking its thought (W.3). Main thread.</summary>
        internal void FulfilWants(Simpiens.Simulation.Life.Activity activity, int venue, uint tick)
        {
            System.Span<Simpiens.Simulation.Life.WantSlot> fulfilled = stackalloc Simpiens.Simulation.Life.WantSlot[Simpiens.Simulation.Life.CrawlerLife.WantCapacity];
            int n = Simpiens.Simulation.Life.WantRules.Fulfil(ref _life, activity, venue, tick, fulfilled);
            for (int i = 0; i < n; i++)
            {
                var row = Simpiens.Simulation.Life.WantTable.Get((Simpiens.Simulation.Life.Want)fulfilled[i].Want);
                if (row != null && row.Fulfilled != Simpiens.Simulation.Life.Thought.None) Think(row.Fulfilled, tick);
            }
        }

        /// <summary>It talked with <paramref name="friend"/>: a want to see it comes true (W.3). Main thread.</summary>
        internal void Saw(EntityId friend, uint tick)
        {
            if (Simpiens.Simulation.Life.WantRules.Saw(ref _life, friend, tick)) Think(Simpiens.Simulation.Life.Thought.SawAFriend, tick, friend);
        }

        /// <summary>Clears a matching personal-good or gift want on the main thread (Epic LIFE-2, L5.3).</summary>
        internal bool FulfilGoodWant(EntityId recipient, uint tick) =>
            Simpiens.Simulation.Life.WantRules.FulfilGood(ref _life, recipient, tick, out _);

        /// <summary>Records a loved or partner gift as a keepsake in <see cref="Life"/> (Epic LIFE-2, L5.4). Main thread.</summary>
        internal bool RecordKeepsake(EntityId from, Simpiens.Simulation.Economy.ItemType item, byte grade, uint tick, bool isLoved, bool isPartner) =>
            Simpiens.Simulation.Life.KeepsakeRules.Record(ref _life, from, item, grade, tick, isLoved, isPartner);

        /// <summary>Records mutual courtship with <paramref name="peer"/> (Epic LIFE-2, L6.0). Main thread.</summary>
        internal void SetCourting(EntityId peer, uint tick) => _life.SetCourting(peer, tick);

        /// <summary>Records mutual partnership with <paramref name="peer"/> (Epic LIFE-2, L6.0). Main thread.</summary>
        internal void SetPartner(EntityId peer, uint tick) => _life.SetPartner(peer, tick);

        /// <summary>Clears courtship/partnership, optionally starting the bereavement cooldown (Epic LIFE-2, L6.0). Main thread.</summary>
        internal void ClearPartner(uint tick, bool bereaved) => _life.ClearPartner(tick, bereaved);

        /// <summary>Records the tick of a bond action or declined romance offer (Epic LIFE-2, L6.0). Main thread.</summary>
        internal void RecordBondAction(uint tick) => _life.RecordBondAction(tick);

        /// <summary>Counts a peer gift delivered (Epic LIFE-2, L6.0). Main thread.</summary>
        internal void RecordGiftGiven() => _life.RecordGiftGiven();

        /// <summary>Sets the crawler's active aspiration (Epic LIFE-3, L7.0). Main thread.</summary>
        internal void SetAspiration(Simpiens.Simulation.Life.AspirationKind kind, uint tick, bool keepFollowOnFlag = false) => _life.SetAspiration(kind, tick, keepFollowOnFlag);

        /// <summary>Updates aspiration progress value (Epic LIFE-3, L7.0). Main thread.</summary>
        internal void SetAspirationProgress(uint progress) => _life.SetAspirationProgress(progress);

        /// <summary>Sets a bit flag on the crawler's aspiration record (Epic LIFE-3, L7.0). Main thread.</summary>
        internal void SetAspirationFlag(ushort flag) => _life.SetAspirationFlag(flag);

        /// <summary>Marks the active aspiration fulfilled (Epic LIFE-3, L7.0). Main thread.</summary>
        internal void FulfilAspiration(uint tick, uint targetProgress) => _life.FulfilAspiration(tick, targetProgress);

        /// <summary>Opens a concrete resident-to-patron petition (Epic LIFE-3, L7.0). Main thread.</summary>
        internal void OpenPetition(Simpiens.Simulation.Life.PetitionKind kind, uint target, uint tick) => _life.OpenPetition(kind, target, tick);

        /// <summary>Resolves a petition as Granted, Declined, or Expired (Epic LIFE-3, L7.0). Main thread.</summary>
        internal void ResolvePetition(Simpiens.Simulation.Life.PetitionState state, uint tick) => _life.ResolvePetition(state, tick);

        /// <summary>Sets the visiting drifter's archetype (Epic LIFE-3, L8.0). Main thread.</summary>
        internal void SetDrifterArchetype(Simpiens.Simulation.Life.DrifterArchetype archetype) => _life.SetDrifterArchetype(archetype);

        /// <summary>
        /// Thinks <paramref name="thought"/> at <paramref name="tick"/>, naming <paramref name="subject"/> where its row names a
        /// crawler (Epic LIFE-1, L1.2, D7; the epic's A5): the one entry, called where the event happens, on the main thread.
        /// Holding, stacking and expiry are <see cref="Simpiens.Simulation.Life.ThoughtRules"/>'. Returns whether it was held.
        /// </summary>
        internal bool Think(Simpiens.Simulation.Life.Thought thought, uint tick, EntityId subject = default)
        {
            var life = Life;
            if (!Simpiens.Simulation.Life.ThoughtRules.Think(ref life, thought, subject, tick)) return false;
            Life = life;
            return true;
        }

        /// <summary>
        /// Counts one <paramref name="deed"/> in its traits record (Epic 11, S0.5, A7): where the deed happens, on the main thread;
        /// then judges its legend: an epithet the count earns (S6.1, D27), naming <paramref name="kind"/> (a creature slain) or
        /// <paramref name="subject"/> (a crawler) where its form does, and a trait (S6.3, D29). The runtime tells the chronicle.
        /// </summary>
        internal void AddDeed(Simpiens.Simulation.Skills.Deed deed, byte kind = 0, EntityId subject = default)
        {
            var traits = Traits;
            traits.Add(deed);
            Simpiens.Simulation.Skills.EpithetRules.Judge(ref traits, deed, kind, subject);
            Simpiens.Simulation.Skills.EarnedTraitRules.Judge(ref traits, deed, Personality); // and a trait it earns (S6.3, D29)
            Traits = traits;
        }

        /// <summary>
        /// A downing survived marks it (Epic 11, S6.2, D28): the scar what downed it leaves (<see cref="DownedBy"/>, with
        /// <see cref="DownedDetail"/> its kind), in the next free place on its face. The runtime tells the chronicle.
        /// </summary>
        internal void TakeScar()
        {
            var traits = Traits;
            if (traits.AddScar(Simpiens.Simulation.Skills.ScarTable.For(DownedBy, DownedDetail))) Traits = traits;
        }

        /// <summary>The crawler's given name (Epic UI-Beta B1): drawn at spawn to fit its body frame, never shared, saved. Null for a crawler built by hand.</summary>
        public string GivenName { get; set; }

        /// <summary>Why the current intent was chosen (main-thread copy of AgentIntent.Decision).</summary>
        public Simpiens.Cognition.Contracts.DecisionSummary LastDecision { get; set; }

        /// <summary>Most recent decision with ranked GOAP goal alternatives (read-only UI telemetry; never saved).</summary>
        public Simpiens.Cognition.Contracts.DecisionSummary LastRankedDecision { get; set; }

        // GOAP Deliberative Planning State
        public GoapPlan ActivePlan { get; } = new GoapPlan(16);
        public GoapPlan ScratchPlan { get; } = new GoapPlan(16);
        public GoapGoal ActiveGoal { get; set; }

        /// <summary>
        /// The goal of the last plan adopted (Epic LIFE-1, L0.7, D5): kept when the plan ends or a reflex cuts it short, so the
        /// next choice can commit to it. Work in progress: not saved, empty after a load. Read by the crawler's own evaluation,
        /// which nothing writes while it runs (as <see cref="ActivePlan"/>).
        /// </summary>
        public GoapGoal LastGoal { get; set; }
        public bool HasActivePlan => !ActivePlan.IsEmpty && !ActivePlan.IsFinished;

        // Intent Execution Tracking
        public bool HasActiveIntent { get; set; }
        public AgentIntent CurrentIntent { get; set; }
        public bool IsEvaluating { get; set; }
        public int NavigationalStalls { get; set; }
        public bool IsExhaustionCollapsed { get; set; }

        // Visual / Psychological Emotion Timers
        public float TantrumTimer { get; set; }
        public float YieldingTimer { get; set; }
        public float GossipTimer { get; set; }
        public float SharingTimer { get; set; }
        public float RallyTimer { get; set; }
        public float DefiantTimer { get; set; }
        public uint LastEvaluatedDirectiveTick { get; set; }

        // Scout bounty progress: set on the main thread by ScoutIntentHandler once the claimant
        // physically enters the bounty's target sector; consumed by the Scout delivery at a stall.
        public ushort ScoutReportBountyId { get; set; }
        public uint ScoutReportTick { get; set; }

        /// <summary>
        /// A drifter's departure tick: past it, it heads for the Road Gate and leaves (Epic 10 G1). 0 for a resident,
        /// who never leaves. Saved.
        /// </summary>
        public uint DepartsAtTick { get; set; }

        public bool IsDrifter => DepartsAtTick > 0;

        /// <summary>Health, 0 to 100 (Epic 10 G2): hazard sectors take it, bunks and herbs give it back. Saved.</summary>
        public float Health { get; set; } = Vitality.MaxHealth;

        /// <summary>
        /// The health taken from it in its last tick (Epic 10 Part 2, S3, D71): today by a hazard sector, after its gear's
        /// resistance. The view shows it as a red coat. Never saved, and nothing decides on it: the runtime writes it
        /// every tick, so after a load it is right again from the first tick.
        /// </summary>
        public float HurtThisTick { get; set; }

        /// <summary>
        /// The last tick a creature swung at it, hit or miss (Epic 10 Part 3, K2.2, D13), and which: K2.3's flight reads
        /// them. Not saved, as <see cref="HurtThisTick"/> isn't: after a load a crawler decides afresh.
        /// </summary>
        public uint StruckAtTick { get; set; }
        public EntityId StruckBy { get; set; }

        /// <summary>
        /// The first tick it may swing again in a fight (Epic 10 Part 3, K3.3; the combat rule's D8: the swing's timer is its
        /// owner's). Unsaved: a fight is work in progress, and a crawler decides afresh after a load.
        /// </summary>
        public long NextSwingAt { get; set; }

        /// <summary>At 0 health a crawler is downed: it limps to a bunk and heals until <see cref="Vitality.RecoveredAt"/>. Saved.</summary>
        public bool IsDowned { get; set; }

        /// <summary>
        /// Downed in danger, the tick it bleeds out (Epic 10 Part 3, K5.1, Q3): it lies where it fell, collapsed, until
        /// rescued, back on its feet, or dead. 0 while it isn't bleeding (on its feet, or downed in safety, limping). Saved.
        /// </summary>
        public uint BleedsOutAt { get; set; }

        /// <summary>
        /// Carrying (Epic 10 Part 3, K5.2, A7): on the fallen, who carries it; on its rescuer, whom it carries. Coupled only
        /// while the rescuer's carry runs; not saved (work in progress: after a load the fallen lies where it was).
        /// </summary>
        public EntityId CarriedBy { get; set; }
        public EntityId Carrying { get; set; }

        /// <summary>Collapsed in danger, its clock running (K5.1).</summary>
        public bool IsCollapsed => IsDowned && BleedsOutAt != 0;

        /// <summary>What downed it, and the cause's detail (the hazard's or the creature's kind): what it dies of if it bleeds out (K5.1). Saved.</summary>
        public Simpiens.Simulation.DeathCause DownedBy { get; set; }
        public byte DownedDetail { get; set; }

        /// <summary>
        /// Set on the main thread when the crawler walks out by the Road Gate; the session host removes it at the end of
        /// the tick. Never saved: a save is captured between ticks, after the removal.
        /// </summary>
        public bool HasLeft { get; set; }

        /// <summary>
        /// What it died of, and the cause's detail (Epic 10 Part 3, K5.4a): set with <see cref="HasLeft"/> by a death, read by
        /// the host as it removes the crawler at the end of the tick. Not saved: a crawler is gone before any save sees it.
        /// </summary>
        public Simpiens.Simulation.DeathCause DiedOf { get; set; }
        public byte DiedDetail { get; set; }

        public bool IsInTantrum => TantrumTimer > 0f;
        public bool IsYielding => YieldingTimer > 0f;
        public bool IsGossiping => GossipTimer > 0f;
        public bool IsSharing => SharingTimer > 0f;
        public bool IsRallying => RallyTimer > 0f;
        public bool IsDefiant => DefiantTimer > 0f;
        public bool IsStarvationPanicking => Needs.Hunger >= MentalBreakEvaluator.StarvationThreshold && !HasFoodInInventory && !HasKnownFood();

        public float LastGossipTimestamp { get; set; } = -10f;
        public float LastYieldTimestamp { get; set; } = -10f;
        public float LastTantrumTimestamp { get; set; } = -10f;

        private AgentVisualState _baseVisualState = AgentVisualState.Idle;
        public AgentVisualState VisualState
        {
            get
            {
                if (IsExhaustionCollapsed) return AgentVisualState.Resting;
                if (TantrumTimer > 0f || IsStarvationPanicking) return AgentVisualState.Panicking;
                // Asleep in a bunk: the brief social poses below don't sit the sleeper up
                if (_baseVisualState == AgentVisualState.Sleeping) return AgentVisualState.Sleeping;
                if (DefiantTimer > 0f) return AgentVisualState.Defiant;
                if (YieldingTimer > 0f) return AgentVisualState.Yielding;
                if (SharingTimer > 0f) return AgentVisualState.Sharing;
                if (GossipTimer > 0f) return AgentVisualState.Gossiping;
                if (RallyTimer > 0f) return AgentVisualState.Rallying;
                return _baseVisualState;
            }
            set => _baseVisualState = value;
        }

        public AgentState(EntityId id, AgentInventory inventory = null, AgentMemory memory = null)
        {
            AgentId = id;
            Inventory = inventory ?? new AgentInventory(AgentInventory.DefaultCapacity, startingGold: Simpiens.Simulation.Economy.EconomyTuning.InventoryDefaultGold);
            Memory = memory ?? new AgentMemory();
        }

        /// <summary>
        /// Advance biological drives and emotion timers on fixed logical tick delta, at the default economy's pace.
        /// </summary>
        public void Tick(float dt) => Tick(dt, Simpiens.Simulation.Economy.EconomyTuning.Default.Day);

        /// <summary>
        /// Advance biological drives and emotion timers on fixed logical tick delta, at the session's pace
        /// (<see cref="Simpiens.Simulation.Economy.DayTuning"/>, Epic 10 Part 2, milestone T).
        /// </summary>
        public void Tick(float dt, in Simpiens.Simulation.Economy.DayTuning day)
        {
            if (YieldingTimer > 0f) YieldingTimer -= dt;
            if (SharingTimer > 0f) SharingTimer -= dt;
            if (GossipTimer > 0f) GossipTimer -= dt;
            if (RallyTimer > 0f) RallyTimer -= dt;
            if (DefiantTimer > 0f) DefiantTimer -= dt;

            if (TantrumTimer > 0f)
            {
                TantrumTimer -= dt;
                if (TantrumTimer <= 0f)
                {
                    TantrumTimer = 0f;
                    VisualState = AgentVisualState.Idle;
                }
                else
                {
                    VisualState = AgentVisualState.Panicking;
                    return;
                }
            }

            // Biological drive decay
            // Every step cast to float: Unity's Mono keeps a scalar chain's intermediates at double precision, CoreCLR
            // doesn't, and needs compared against thresholds then parted the golden seeds (Epic CORE F1, Epic 10 G2)
            float hunger = SimMath.Min(100f, (float)(Needs.Hunger + (float)(dt * day.HungerPerSecond)));
            float energy = Needs.Energy;

            bool inBunk = HasActivePlan && ActivePlan.CurrentAction is Simpiens.Cognition.Planning.Actions.SleepAtBunkAction;
            if (IsExhaustionCollapsed || inBunk || (HasActivePlan && ActivePlan.CurrentAction is Simpiens.Cognition.Planning.Actions.RestAction))
            {
                // A bunk restores energy faster than resting where you stand (Epic MAP Phase 3 rest anchor)
                float rate = inBunk && !IsExhaustionCollapsed ? day.BunkRecoveryPerSecond : day.RestRecoveryPerSecond;
                energy = SimMath.Min(100f, (float)(energy + (float)(dt * rate)));
                if (IsExhaustionCollapsed && energy >= 30f)
                {
                    SimLog.Drives.ZLogInformation($"{SimLog.Agent(AgentId)} recovered from exhaustion collapse (energy {energy:F0})");
                    IsExhaustionCollapsed = false;
                    VisualState = AgentVisualState.Idle;
                }
            }
            else if (VisualState == AgentVisualState.Walking)
            {
                energy = SimMath.Max(0f, (float)(energy - (float)(dt * day.EnergyWalkingPerSecond)));
            }
            else if (VisualState == AgentVisualState.Harvesting)
            {
                // Work tires as walking does on the 24-hour day (Epic 10 Part 2, T2.4); a station's work less (W1.3, D15)
                float rate = WorkedStation ? day.EnergyCraftingPerSecond : day.EnergyWorkingPerSecond;
                energy = SimMath.Max(0f, (float)(energy - (float)(dt * rate)));
            }
            else
            {
                energy = SimMath.Max(0f, (float)(energy - (float)(dt * day.EnergyStandingPerSecond)));
            }
            WorkedStation = false;

            // Health (Epic 10 G2): heals slowly anywhere, fast asleep in a bunk; a downed crawler gets up at RecoveredAt.
            // Hazard damage is the runtime's (it knows the map)
            bool sleepingInBunk = inBunk || CurrentIntent is SleepAtBunkIntent;
            Health = SimMath.Min(Vitality.MaxHealth, (float)(Health + (float)(dt * (sleepingInBunk ? day.BunkHealPerSecond : day.RestingHealPerSecond))));
            if (IsDowned && Health >= Vitality.RecoveredAt)
            {
                IsDowned = false;
                SimLog.Drives.ZLogInformation($"{SimLog.Agent(AgentId)} is back on its feet (health {Health:F0})");
            }

            float social = SimMath.Max(0f, (float)(Needs.Social - (float)(dt * day.SocialPerSecond)));
            Needs = new AgentNeeds(hunger, energy, social);
            Frustration = SimMath.Max(0f, (float)(Frustration - (float)(dt * day.FrustrationEasePerSecond))); // on the day's pace (Epic LIFE-1, L1.4, F6)

            // Boredom (Epic LIFE-1 plan 2, L2.1, D11): held asleep, eased at the hearth while relaxing there (the fireside's row,
            // L2.2), rising otherwise
            bool asleep = IsExhaustionCollapsed || inBunk || (HasActivePlan && ActivePlan.CurrentAction is Simpiens.Cognition.Planning.Actions.RestAction);
            if (!asleep)
            {
                bool fireside = HasActivePlan && ActivePlan.CurrentAction is Simpiens.Cognition.Planning.Actions.RelaxAtAnchorAction;
                _life.Bore(fireside ? -(float)(dt * Simpiens.Simulation.DayClock.PerSecond(Simpiens.Simulation.Life.ActivityTable.Get(Simpiens.Simulation.Life.Activity.Fireside).FunPerHour))
                    : (float)(dt * day.BoredomPerSecond));
            }

            // Weariness (Epic LIFE-1 plan 3, R.5, D33): rises at work (a harvest, a station's work, a fight or a hunt, an
            // expedition's work among them) on the day's pace; only a day off clears it (R.7)
            if (!asleep && (VisualState == AgentVisualState.Harvesting || CurrentIntent is FightIntent || CurrentIntent is HuntIntent))
                _life.Weary((float)(dt * day.WearinessPerSecond));

            // Emergency preemption check
            bool emergencyExhaustion = energy <= MentalBreakEvaluator.ExhaustionThreshold;
            if (emergencyExhaustion)
            {
                if (!IsExhaustionCollapsed)
                {
                    SimLog.Drives.ZLogInformation($"{SimLog.Agent(AgentId)} collapsed from exhaustion (hunger {hunger:F0}, social {social:F0})");
                }
                IsExhaustionCollapsed = true;
                VisualState = AgentVisualState.Resting;
            }
        }

        // A social pose replaces the base pose, except a bunk sleeper's (only waking ends that)
        private void SetSocialVisual(AgentVisualState state)
        {
            if (_baseVisualState != AgentVisualState.Sleeping) _baseVisualState = state;
        }

        public void TriggerGossipVisual(float timestamp = 0f, float duration = 1.5f)
        {
            LastGossipTimestamp = timestamp;
            GossipTimer = duration > 0f ? duration : 1.5f;
            SetSocialVisual(AgentVisualState.Gossiping);
        }

        public void TriggerYieldVisual(float timestamp = 0f, float duration = 1.2f)
        {
            LastYieldTimestamp = timestamp;
            YieldingTimer = duration > 0f ? duration : 1.2f;
            SetSocialVisual(AgentVisualState.Yielding);
        }

        public void TriggerTantrumVisual(float timestamp = 0f, float duration = 2.5f)
        {
            SimLog.Drives.ZLogInformation($"{SimLog.Agent(AgentId)} tantrum (frustration {Frustration:F0})");
            LastTantrumTimestamp = timestamp;
            TantrumTimer = duration > 0f ? duration : 2.5f;
            VisualState = AgentVisualState.Panicking;
        }

        public void TriggerSharingVisual(float duration = 1.2f)
        {
            SharingTimer = duration > 0f ? duration : 1.2f;
            SetSocialVisual(AgentVisualState.Sharing);
        }

        public void TriggerRallyVisual(float duration = 2.0f)
        {
            RallyTimer = duration;
            SetSocialVisual(AgentVisualState.Rallying);
        }

        public void TriggerDefiantVisual(float duration = 1.5f)
        {
            DefiantTimer = duration;
            SetSocialVisual(AgentVisualState.Defiant);
        }

        public void TriggerReliefVisual()
        {
            if (IsExhaustionCollapsed) IsExhaustionCollapsed = false;
            if (TantrumTimer > 0f) TantrumTimer = 0f;
            VisualState = AgentVisualState.Idle;
        }

        public void CollapseFromExhaustion()
        {
            Energy = 0f;
            IsExhaustionCollapsed = true;
            VisualState = AgentVisualState.Resting;
        }

        public void RelieveFrustration(float amount)
        {
            Frustration = SimMath.Max(0f, Frustration - amount);
        }

        /// <param name="resetVisual">False when the same evaluation immediately issues a replacement intent
        /// (reflex pre-emption, invalid step): resetting to Idle there only flashes Thinking > Idle > next state.</param>
        public void AbortActivePlan(bool resetVisual = true)
        {
            ActivePlan.Clear();
            ActiveGoal = null;
            CurrentIntent = null;
            if (resetVisual && !IsExhaustionCollapsed && TantrumTimer <= 0f && SharingTimer <= 0f && !IsStarvationPanicking)
            {
                VisualState = AgentVisualState.Idle;
            }
        }

        /// <summary>
        /// Whether a ration could be bought at a reachable stall at the last evaluation (main thread). A starving
        /// crawler standing at the stall with the gold for a ration used to panic instead of buying one, because
        /// only remembered food plots counted as known food (Epic MAP Phase 3).
        /// </summary>
        public bool CanBuyFoodAtStall { get; set; }

        public bool HasKnownFood(uint currentTick = 0)
        {
            if (HasFoodInInventory) return true;
            if (CanBuyFoodAtStall) return true;
            if (Memory == null || Memory.SpatialMemoryMap == null) return false;

            foreach (var kvp in Memory.SpatialMemoryMap)
            {
                var record = kvp.Value;
                if (record.Type == EntityType.Resource && record.ResourceKind.IsFoodYield() && !Memory.IsBlacklisted(record.EntityId, currentTick))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// This crawler's plain state for a save (Milestone 1 save/load). The current intent, plan, goal, last decision
        /// and visual state are work in progress and are left out: the crawler decides afresh after a load.
        /// </summary>
        public CrawlerRecord CaptureRecord()
        {
            return new CrawlerRecord
            {
                Id = AgentId,
                Position = Position,
                Needs = Needs,
                Frustration = Frustration,
                Activity = Activity,
                Identity = Identity,
                Personality = Personality,
                NavigationalStalls = NavigationalStalls,
                TantrumTimer = TantrumTimer,
                YieldingTimer = YieldingTimer,
                GossipTimer = GossipTimer,
                SharingTimer = SharingTimer,
                RallyTimer = RallyTimer,
                DefiantTimer = DefiantTimer,
                LastGossipTimestamp = LastGossipTimestamp,
                LastYieldTimestamp = LastYieldTimestamp,
                LastTantrumTimestamp = LastTantrumTimestamp,
                LastEvaluatedDirectiveTick = LastEvaluatedDirectiveTick,
                ScoutReportTick = ScoutReportTick,
                ScoutReportBountyId = ScoutReportBountyId,
                IsExhaustionCollapsed = IsExhaustionCollapsed,
                CanBuyFoodAtStall = CanBuyFoodAtStall,
                DepartsAtTick = DepartsAtTick,
                Health = Health,
                IsDowned = IsDowned,
                Look = Look,
                BleedsOutAt = BleedsOutAt,
                DownedBy = DownedBy,
                DownedDetail = DownedDetail,
                Skills = Skills,
                Traits = Traits,
                Life = Life
            };
        }

        /// <summary>
        /// Puts a saved record back (a load). The crawler must have been spawned with the record's id. Work in progress
        /// starts empty: no intent, plan, goal or last decision, and an idle visual state, so the crawler decides afresh.
        /// </summary>
        public void RestoreRecord(in CrawlerRecord record)
        {
            if (record.Id != AgentId)
            {
                throw new ArgumentException($"The record belongs to {record.Id}, not {AgentId}: spawn the crawler with its saved id.", nameof(record));
            }

            Position = record.Position;
            Needs = record.Needs;
            Frustration = record.Frustration;
            Activity = record.Activity;
            Identity = record.Identity;
            Personality = record.Personality;
            NavigationalStalls = record.NavigationalStalls;
            TantrumTimer = record.TantrumTimer;
            YieldingTimer = record.YieldingTimer;
            GossipTimer = record.GossipTimer;
            SharingTimer = record.SharingTimer;
            RallyTimer = record.RallyTimer;
            DefiantTimer = record.DefiantTimer;
            LastGossipTimestamp = record.LastGossipTimestamp;
            LastYieldTimestamp = record.LastYieldTimestamp;
            LastTantrumTimestamp = record.LastTantrumTimestamp;
            LastEvaluatedDirectiveTick = record.LastEvaluatedDirectiveTick;
            ScoutReportTick = record.ScoutReportTick;
            ScoutReportBountyId = record.ScoutReportBountyId;
            IsExhaustionCollapsed = record.IsExhaustionCollapsed;
            CanBuyFoodAtStall = record.CanBuyFoodAtStall;
            DepartsAtTick = record.DepartsAtTick;
            Health = record.Health;
            IsDowned = record.IsDowned;
            Look = record.Look;
            BleedsOutAt = record.BleedsOutAt;
            DownedBy = record.DownedBy;
            DownedDetail = record.DownedDetail;
            Skills = record.Skills;
            Traits = record.Traits;
            Life = record.Life;

            ActivePlan.Clear();
            ScratchPlan.Clear();
            ActiveGoal = null;
            LastGoal = null;
            CurrentIntent = null;
            HasActiveIntent = false;
            IsEvaluating = false;
            LastDecision = default;
            LastRankedDecision = default;
            _baseVisualState = AgentVisualState.Idle;
        }

        public AgentContext CreateContext(SharedWorldSnapshot snapshot, uint currentTick)
        {
            var memorySnapshot = Memory != null ? Memory.GetSnapshot(currentTick) : null;
            var inventorySnapshot = Inventory != null ? Inventory.GetSnapshot() : null;

            return new AgentContext(
                AgentId,
                Position,
                Needs,
                Frustration,
                snapshot,
                memorySnapshot,
                currentTick,
                Memberships.DirectiveMembership(snapshot, currentTick),
                Identity,
                inventorySnapshot,
                ScoutReportBountyId,
                Personality,
                DepartsAtTick,
                Health,
                IsDowned,
                Expedition,
                Station,
                Bunk,
                StruckAtTick,
                StruckBy,
                BleedsOutAt,
                Memberships.TryGet(Simpiens.Cognition.Groups.GroupType.TemporaryParty, out var party) ? party.GroupId : (byte)0,
                Skills,
                Traits,
                Memberships.TryGet(Simpiens.Cognition.Groups.GroupType.FactionGuild, out var guild) ? guild.GroupId : (byte)0,
                Life);
        }
    }
}
