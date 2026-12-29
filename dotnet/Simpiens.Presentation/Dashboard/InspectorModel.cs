using Simpiens.Presentation.Art.People;
using Simpiens.Simulation;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>
    /// The map inspector (Epic UI-Beta B4, Q10): a card at the bottom left of the map view while a crawler (or, since Epic
    /// 10 Part 3's K2.5, a creature) is selected and the panels are hidden. Its portrait, name, state, how it feels, health and needs, and what it is doing, read live as
    /// the dossier reads them; Open dossier and Follow go through the dashboard model. It decides nothing.
    /// </summary>
    public sealed class InspectorModel
    {
        private readonly DashboardContext _context;
        private readonly MoodTracker _moods;

        internal InspectorModel(DashboardContext context, MoodTracker moods)
        {
            _context = context;
            _moods = moods;
        }

        /// <summary>Shown: a crawler is selected on the map, with the panels hidden.</summary>
        public bool IsShown { get; private set; }

        public EntityId CrawlerId { get; private set; }
        public bool HasPortrait { get; private set; }
        public PortraitKey Portrait { get; private set; }
        public string Name { get; private set; } = string.Empty;
        public Simpiens.Entities.AgentVisualState State { get; private set; }
        public string Badge { get; private set; } = string.Empty;
        public string MoodLine { get; private set; } = string.Empty;

        /// <summary>The day's intention, as the dossier says it beside the mood ("Today: a day off."; Epic PLACES plan 1, G.2); empty on a working day or for a creature.</summary>
        public string IntentionLine { get; private set; } = string.Empty;
        public float Health { get; private set; }
        public float Hunger { get; private set; }
        public float Energy { get; private set; }
        public float Social { get; private set; }
        public float Frustration { get; private set; }
        public string Action { get; private set; } = string.Empty;

        /// <summary>Compact one-line summary of why the crawler chose its current goal (Epic UI-6, UI6-2; §3A #10b); empty for creatures.</summary>
        public string WhyLine { get; private set; } = string.Empty;

        /// <summary>Where the crawler stands now (Epic PLACES plan 4, W.1, D9).</summary>
        public string Place { get; private set; } = string.Empty;

        /// <summary>The camera follows it.</summary>
        public bool Following { get; private set; }

        /// <summary>The Follow button's words.</summary>
        public string FollowText => Following ? "Stop following" : "Follow";

        /// <summary>
        /// A creature is shown (Epic 10 Part 3, K2.5): its kind's card in place of a portrait, its kind's name, what it is
        /// doing, its health; no needs, and no dossier.
        /// </summary>
        public bool IsCreature { get; private set; }

        /// <summary>The creature's kind, while one is shown.</summary>
        public Simpiens.Simulation.Creatures.CreatureKind CreatureKind { get; private set; }

        /// <summary>The trade caravan merchant card is shown (Epic LIFE-3, L8.3, A2): read-only portrait, banter, brings and buys.</summary>
        public bool IsCaravan { get; private set; }

        private ulong _caravanSeed;
        private uint _caravanEpoch;
        private bool _hasCaravanCache;
        private Simpiens.Simulation.Economy.CaravanPersona _caravanPersona;
        private Simpiens.Simulation.People.CrawlerLook _caravanLook;
        private string _caravanBrings = string.Empty;
        private string _caravanBuys = string.Empty;
        private Simpiens.Simulation.Economy.CaravanStage _caravanBanterStage;
        private uint _caravanBanterVisit = uint.MaxValue;
        private string _caravanMoodCached = string.Empty;

        /// <summary>
        /// Re-reads <paramref name="crawler"/>, <paramref name="creature"/>, or the caravan merchant when <paramref name="caravan"/> is true;
        /// none selected (or panels shown) hides the card.
        /// </summary>
        public void Refresh(EntityId crawler, bool following, EntityId creature = default, bool caravan = false)
        {
            IsCreature = false;
            IsCaravan = false;
            if (caravan && crawler == default && creature == default)
            {
                RefreshCaravan(following);
                return;
            }
            if (crawler == default && creature != default)
            {
                RefreshCreature(creature, following);
                return;
            }
            var node = crawler != default ? _context.Registry?.GetEntity(crawler) : null;
            var agent = node?.Agent;
            IsShown = agent != null;
            if (!IsShown) return;
            CrawlerId = node.Id;
            Following = following;
            Name = _context.LegendName(node.Id, node.Name); // with its epithet (Epic 11, S6.6)
            State = agent.VisualState;
            Badge = agent.IsDowned ? DossierModel.DownedBadge : State.ToString().ToUpperInvariant();
            HasPortrait = agent.Look.IsComplete;
            Portrait = PortraitKey.Of(node.Id, agent, _moods, _context.Clock?.CurrentTick ?? 0);
            MoodLine = DossierModel.MoodText(Portrait.Mood, agent.Health, agent.IsDowned);
            IntentionLine = LifeTexts.TodayLine(agent.IntentionAt((uint)(_context.Clock?.CurrentTick ?? 0)));
            if (agent.IsDrifter)
            {
                string arch = Simpiens.Simulation.Life.DrifterArchetypeTable.DisplayNameOf(agent.Life.DrifterArchetype);
                if (arch != "Drifter")
                    IntentionLine = IntentionLine.Length > 0 ? arch + " · " + IntentionLine : arch;
            }
            Health = agent.Health;
            Hunger = agent.Hunger;
            Energy = agent.Energy;
            Social = agent.Social;
            Frustration = agent.Frustration;
            Action = PlanText.Action(agent.HasActivePlan ? agent.ActivePlan.CurrentAction : null);
            WhyLine = DecisionTexts.HeadlineOf(agent);
            Place = PlaceTexts.Of(_context.Sectors?.Map, node.Position);
        }

        // The trade caravan merchant (Epic LIFE-3, L8.3, A2): read-only seeded persona, banter, brought goods and exports; zero steady-frame allocations.
        private void RefreshCaravan(bool following)
        {
            var sim = _context.Simulation;
            var map = _context.Sectors?.Map;
            long tick = _context.Clock?.CurrentTick ?? 0;
            if (sim == null || map?.CaravanRoute == null)
            {
                IsShown = false;
                return;
            }
            uint interval = sim.Economy.Supply.RestockIntervalTicks;
            var state = Simpiens.Simulation.Economy.Caravan.At(tick, interval, map.CaravanRoute);
            if (!state.IsOnTheMap)
            {
                IsShown = false;
                return;
            }
            ulong seed = sim.Seed;
            uint epoch = sim.SessionEpoch;
            if (!_hasCaravanCache || _caravanSeed != seed || _caravanEpoch != epoch)
            {
                _caravanSeed = seed;
                _caravanEpoch = epoch;
                _caravanPersona = Simpiens.Simulation.Economy.CaravanPersona.For(seed);
                _caravanLook = Simpiens.Simulation.People.CrawlerLook.Generate(_caravanPersona.LookSeed, Simpiens.Simulation.Economy.CaravanPersona.SyntheticId);
                Simpiens.Simulation.Economy.CaravanPersona.SummarizeTrade(sim.Economy.Supply, out string brings, out string buys);
                _caravanBrings = "Brings: " + brings;
                _caravanBuys = "Buys: " + buys;
                _caravanBanterVisit = uint.MaxValue;
                _hasCaravanCache = true;
            }
            uint visit = interval > 0 ? (uint)(tick / interval) : 0u;
            if (_caravanBanterVisit != visit || _caravanBanterStage != state.Stage)
            {
                _caravanBanterVisit = visit;
                _caravanBanterStage = state.Stage;
                _caravanMoodCached = $"{_caravanPersona.Title} - \"{_caravanPersona.Banter(state.Stage, visit)}\"";
            }

            IsShown = true;
            IsCaravan = true;
            CrawlerId = Simpiens.Simulation.Economy.CaravanPersona.SyntheticId;
            Following = following;
            Name = _caravanPersona.Name;
            HasPortrait = _caravanLook.IsComplete;
            Portrait = new PortraitKey(_caravanLook, Mood.Content, CrawlerStanding.Drifter, default);
            Badge = state.Stage switch
            {
                Simpiens.Simulation.Economy.CaravanStage.Arriving => "ARRIVING",
                Simpiens.Simulation.Economy.CaravanStage.Leaving => "LEAVING",
                _ => "TRADING",
            };
            State = state.Stage == Simpiens.Simulation.Economy.CaravanStage.Trading
                ? Simpiens.Entities.AgentVisualState.Sharing
                : Simpiens.Entities.AgentVisualState.Walking;
            MoodLine = _caravanMoodCached;
            IntentionLine = string.Empty;
            Place = string.Empty;
            Health = 100f;
            Hunger = Energy = Social = Frustration = 0f;
            Action = _caravanBrings;
            WhyLine = _caravanBuys;
        }

        // A creature (K2.5): its kind, its lair's room, what it does (after whom), its health against its kind's
        private void RefreshCreature(EntityId id, bool following)
        {
            var node = _context.Registry?.GetEntity(id);
            var creature = node?.Creature;
            var kind = creature?.Definition;
            IsShown = kind != null;
            WhyLine = string.Empty;
            if (!IsShown) return;
            IsCreature = true;
            IntentionLine = string.Empty;
            Place = string.Empty;
            CreatureKind = creature.Kind;
            CrawlerId = node.Id;
            Following = following;
            HasPortrait = false;
            int hour = DayClock.HourOfDay(_context.Clock?.CurrentTick ?? 0);
            Name = creature.IsNamed ? _context.FriendlyName(creature.Id, kind.DisplayName) : kind.DisplayName; // a named one by its name (Epic 11, S7.7)
            State = StateOf(creature.Mode);
            Badge = BadgeOf(creature.Mode, kind, creature.IsNamed, hour);
            var map = _context.Sectors?.Map;
            string room = map != null && creature.LairIndex >= 0 && creature.LairIndex < map.Lairs.Count ? map.FindSector(map.Lairs[creature.LairIndex].Position).Name : null;
            MoodLine = creature.IsNamed ? NamedLine(creature, kind, room) : room != null ? $"Wild. Its lair is in {room}." : "Wild.";
            float whole = creature.MaxHealth;
            Health = whole > 0f ? 100f * creature.Health / whole : 0f;
            Hunger = Energy = Social = Frustration = 0f;
            Action = ActionOf(creature, kind, hour);
        }

        // A named creature's line (Epic 11, S7.7, D37): its kind and title, whom it downed first and how many since, its foe
        private string NamedLine(Simpiens.Simulation.Creatures.CreatureState creature, Simpiens.Simulation.Creatures.CreatureDefinition kind, string room)
        {
            var line = new System.Text.StringBuilder(96);
            line.Append("A ").Append(kind.DisplayName.ToLowerInvariant()).Append(", a ").Append(Simpiens.Simulation.Creatures.CreatureTitleTable.WordOf(creature.Rank).ToLowerInvariant());
            if (room != null) line.Append(" of ").Append(room);
            line.Append(". It downed ").Append(_context.GivenNameOf(creature.Victim));
            if (creature.Downed > 1) line.Append(creature.Downed == 2 ? " and one more" : $" and {creature.Downed - 1} more");
            line.Append('.');
            if (creature.Foe != default) line.Append(" Its foe: ").Append(_context.GivenNameOf(creature.Foe)).Append('.');
            return line.ToString();
        }

        /// <summary>A creature's badge by what it does (K2.5).</summary>
        public static string BadgeOf(Simpiens.Simulation.Creatures.CreatureMode mode) => mode switch
        {
            Simpiens.Simulation.Creatures.CreatureMode.Roam => "ROAMING",
            Simpiens.Simulation.Creatures.CreatureMode.Chase => "HUNTING",
            Simpiens.Simulation.Creatures.CreatureMode.Flee => "FLEEING",
            Simpiens.Simulation.Creatures.CreatureMode.Home => "HOMEWARD",
            _ => "RESTING",
        };

        /// <summary>Cycle-aware creature badge (Epic LIFE-3, L8.1): DORMANT when off-cycle resting, PROWLING when night-hunting.</summary>
        public static string BadgeOf(Simpiens.Simulation.Creatures.CreatureMode mode, Simpiens.Simulation.Creatures.CreatureDefinition kind, bool isNamed, int hour)
        {
            if (kind != null)
            {
                if (mode == Simpiens.Simulation.Creatures.CreatureMode.Rest
                    && Simpiens.Simulation.Creatures.CreatureCycleRules.IsOffCycle(kind.Cycle, hour))
                    return "DORMANT";
                if (mode == Simpiens.Simulation.Creatures.CreatureMode.Roam
                    && Simpiens.Simulation.Creatures.CreatureCycleRules.IsNightHunting(kind, isNamed, hour))
                    return "PROWLING";
            }
            return BadgeOf(mode);
        }

        // The badge's colour: the crawlers' state colours, by what reads alike
        private static Simpiens.Entities.AgentVisualState StateOf(Simpiens.Simulation.Creatures.CreatureMode mode) => mode switch
        {
            Simpiens.Simulation.Creatures.CreatureMode.Roam => Simpiens.Entities.AgentVisualState.Walking,
            Simpiens.Simulation.Creatures.CreatureMode.Chase => Simpiens.Entities.AgentVisualState.Panicking,
            Simpiens.Simulation.Creatures.CreatureMode.Flee => Simpiens.Entities.AgentVisualState.Yielding,
            Simpiens.Simulation.Creatures.CreatureMode.Home => Simpiens.Entities.AgentVisualState.Walking,
            _ => Simpiens.Entities.AgentVisualState.Resting,
        };

        private string ActionOf(Simpiens.Simulation.Creatures.CreatureState creature, Simpiens.Simulation.Creatures.CreatureDefinition kind, int hour)
        {
            switch (creature.Mode)
            {
                case Simpiens.Simulation.Creatures.CreatureMode.Roam:
                    return Simpiens.Simulation.Creatures.CreatureCycleRules.IsNightHunting(kind, creature.IsNamed, hour)
                        ? "Prowling in the dark"
                        : "Roaming near its lair";
                case Simpiens.Simulation.Creatures.CreatureMode.Chase:
                    var quarry = _context.Registry?.GetEntity(creature.Target);
                    return quarry != null ? $"Hunting {_context.FriendlyName(quarry.Id, quarry.Name)}" : "Hunting";
                case Simpiens.Simulation.Creatures.CreatureMode.Flee: return "Fleeing to its lair, hurt";
                case Simpiens.Simulation.Creatures.CreatureMode.Home: return "Going back to its lair";
                default:
                    return kind != null && Simpiens.Simulation.Creatures.CreatureCycleRules.IsOffCycle(kind.Cycle, hour)
                        ? "Tucked in, resting"
                        : "Resting in its lair";
            }
        }
    }
}
