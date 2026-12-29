using System.Collections.Generic;
using System.Text;
using Simpiens.Cognition.Social;
using Simpiens.Entities;
using Simpiens.Intervention;
using Simpiens.Presentation.Art.People;
using Simpiens.Simulation.People;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Social;
using static System.FormattableString;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>
    /// The selected crawler's dossier (Unity's third column): name and title, state, the four drives, the GOAP goal and
    /// action, and its affinities.
    /// </summary>
    public sealed class DossierModel
    {
        /// <summary>The name shown for the player in a crawler's affinities (trades and bounties are with the outpost; Unity printed the id's first characters).</summary>
        public const string PlayerName = "You (the outpost)";

        public const string EmptyText = "Select a crawler to inspect their drives, skills, and bonds.";

        /// <summary>The name shown for a peer no longer in the world (Unity printed six characters of its id).</summary>
        public const string UnknownName = "Unknown";

        private static readonly System.Comparison<AffinityRow> WarmestFirst = (a, b) =>
        {
            int byWarmth = b.Warmth.CompareTo(a.Warmth);
            return byWarmth != 0 ? byWarmth : string.CompareOrdinal(a.Name, b.Name);
        };

        private readonly DashboardContext _context;
        private readonly GuildModel _guild;
        private readonly MoodTracker _moods;
        private CrawlerLook _describedLook;
        private CrawlerStanding _describedStanding;
        private string _describedJob = string.Empty;
        private Mood _moodShown;
        private int _healthShown = -1;
        private string _reasonShown = string.Empty;
        private readonly List<string> _affinities = new List<string>(32);
        private readonly List<AffinityRow> _rows = new List<AffinityRow>(32);
        private readonly List<AffinityRow> _shownRows = new List<AffinityRow>(32);
        private readonly Dictionary<EntityId, CachedAffinity> _affinityCache = new Dictionary<EntityId, CachedAffinity>(32);
        private readonly StringBuilder _tipBuilder = new StringBuilder(160);
        private EntityId _affinityCacheOwner;

        private struct CachedAffinity
        {
            public AffinityRecord Record;
            public string PeerName;
            public string ChemLabel;
            public bool HasPeerAgent;
            public Simpiens.Simulation.Life.TasteTag PeerTasteLike;
            public string Line;
            public string Tip;
        }

        internal DossierModel(DashboardContext context, GuildModel guild = null, MoodTracker moods = null)
        {
            _context = context;
            _guild = guild;
            _moods = moods ?? new MoodTracker();
        }

        /// <summary>Whether the crawler has a look to show (Epic UI-Beta B3): every crawler in play does; one built by hand may not.</summary>
        public bool HasPortrait { get; private set; }

        /// <summary>The portrait the header shows: its look, its mood now, its standing (the frame) and its helm.</summary>
        public PortraitKey Portrait { get; private set; }

        /// <summary>How it feels (<see cref="MoodRule"/>, held by the dashboard's tracker).</summary>
        public Mood Mood { get; private set; }

        /// <summary>"Human, average build. Resident."</summary>
        public string Description { get; private set; } = string.Empty;

        /// <summary>"Content. Health 100%."</summary>
        public string MoodLine { get; private set; } = string.Empty;

        /// <summary>"Today: a day off." (Epic LIFE-1 plan 3, V.1, D38), shown after the mood; empty on a working day.</summary>
        public string IntentionLine { get; private set; } = string.Empty;

        /// <summary>How a crawler feels and its health, in words: "Content. Health 100%.", or "Hurt. Downed."</summary>
        public static string MoodText(Mood mood, float health, bool downed) => MoodText(mood, health, downed, string.Empty);

        /// <summary>
        /// How it feels, with the reason a life's mood reads as it does (Epic LIFE-1, L1.6, D10): "Low: Ama died. Health 100%.",
        /// "Happy: rescued by Bram. Health 100%."; the body's moods keep their plain words.
        /// </summary>
        public static string MoodText(Mood mood, float health, bool downed, string reason)
        {
            string feeling = (mood is Mood.Happy or Mood.Low or Mood.Grieving) && reason.Length > 0 ? $"{mood}: {reason}" : mood.ToString();
            return downed ? $"{feeling}. Downed." : Invariant($"{feeling}. Health {(int)System.MathF.Round(health)}%.");
        }

        /// <summary>A standing in words.</summary>
        public static string StandingText(CrawlerStanding standing) => standing switch
        {
            CrawlerStanding.Drifter => "Drifter",
            CrawlerStanding.GuildMember => "Guild member",
            _ => "Resident",
        };

        /// <summary>The crawler's groups (Epic 10 G4): "Settlement: led by Mara · Guild: member, 5g a visit", or "No groups".</summary>
        public string Groups { get; private set; } = string.Empty;

        /// <summary>Whether it would sign on with the guild now, in words; empty for a member.</summary>
        public string RecruitText { get; private set; } = string.Empty;

        /// <summary>The Recruit button works only when the guild's rule would let it sign on now.</summary>
        public bool CanRecruit { get; private set; }

        /// <summary>True when the camera is following the crawler shown in this dossier (Epic LIFE-2, L6.4).</summary>
        public bool IsFollowing { get; private set; }

        /// <summary>True when the Follow toggle button is usable (living crawler shown).</summary>
        public bool CanFollow => HasCrawler && !IsDead;

        public string FollowText => IsFollowing ? "Following" : "Follow";

        /// <summary>Recruit: a recruit command at the default wage; it signs on the next tick.</summary>
        public void Recruit()
        {
            if (CanRecruit) _guild?.Recruit(CrawlerId);
        }

        /// <summary>False: the empty state shows instead.</summary>
        public bool HasCrawler { get; private set; }

        /// <summary>Its mind (Epic LIFE-1, L1.5, D10): mood, band, its terms and thoughts; the dossier's Mind tab. Read when asked for, once a tick.</summary>
        public MindModel Mind
        {
            get
            {
                if (_mindAt != _lifeTick) { _mind.Refresh(_lifeAgent, _lifeTick, _context.GivenNameOf); _mindAt = _lifeTick; }
                return _mind;
            }
        }

        /// <summary>
        /// Its day (Epic LIFE-1, L1.5, D10): the thoughts it began and the chronicle's dramatic lines about it since midnight; the
        /// dossier's Today tab. Read when asked for, once a tick, so a closed tab never scans the chronicle.
        /// </summary>
        public DayLogModel Today
        {
            get
            {
                if (_todayAt != _lifeTick) { _today.Refresh(_lifeAgent, _lifeTick, _context.Chronicle, _context.Formatter, _context.GivenNameOf); _todayAt = _lifeTick; }
                return _today;
            }
        }

        private readonly MindModel _mind = new MindModel();
        private readonly DayLogModel _today = new DayLogModel();
        private Simpiens.Cognition.AgentState _lifeAgent;
        private long _lifeTick = -1, _mindAt = -2, _todayAt = -2;

        /// <summary>
        /// The crawler shown is dead (Epic 10 Part 3, K5.8c): its dossier from the departed list, its portrait greyed, its
        /// death in place of its description; nothing to do for it.
        /// </summary>
        public bool IsDead { get; private set; }
        public const string DeadBadge = "DEAD";
        public EntityId CrawlerId { get; private set; }

        public string Name { get; private set; } = string.Empty;
        public AgentVisualState State { get; private set; }
        public string Badge { get; private set; } = string.Empty;

        /// <summary>Health, 0 to 100 (Epic 10 G2); a downed crawler's badge reads <see cref="DownedBadge"/>.</summary>
        public float Health { get; private set; }
        public const string DownedBadge = "DOWNED";

        /// <summary>
        /// What it wears and each piece's wear, a row for each slot in the table's display order (Epic 10 G3's protection and
        /// W1.6b's tool, every slot since Epic 10 Part 3, K1.5): "Hard Hat 64%", "Hazard Gear 80%"; none worn reads <see cref="NoGear"/>.
        /// </summary>
        public WornPieces Equipment { get; } = new WornPieces();

        /// <summary>Its skills, the best four first (Epic 10 Part 3, K9.5): "Smithing 5 · Foraging 4 · Melee 1 · Mining 1"; so a recruit's show before it is signed.</summary>
        public string Skills { get; private set; } = string.Empty;

        /// <summary>
        /// Its skills as the dossier lists them, each with its passion (Epic 11, S1.6): the best four, and every skill it loves
        /// even at 0 (its nature); a flame marks keen and burning.
        /// </summary>
        public System.Collections.Generic.IReadOnlyList<SkillTexts.Shown> SkillsShown => _skillsShown;
        private readonly System.Collections.Generic.List<SkillTexts.Shown> _skillsShown = new System.Collections.Generic.List<SkillTexts.Shown>(Simpiens.Simulation.Skills.SkillTable.Capacity);
        public const string NoGear = "None";

        /// <summary>A skill the mastery budget holds (Epic 11, S2.5, D7): "Foraging held at 5: two crafts past Apprentice"; empty when none is.</summary>
        public string SkillHeld { get; private set; } = string.Empty;

        /// <summary>
        /// Who taught it (Epic 11, S3.5, D9): each skill's first teacher from its traits record, "Mining taught by Bram", the
        /// departed named from the departed roll; joined by " · ", empty when nobody taught it.
        /// </summary>
        public string Taught { get; private set; } = string.Empty;

        /// <summary>The techniques it holds (Epic 11, S4.9, D18), by name in the skills' order: "Shield Wall · Seam Student"; empty for none.</summary>
        public string Techniques { get; private set; } = string.Empty;

        /// <summary>Each technique with its skill and what it does, a line each, for the line's tooltip: "Shield Wall (Melee): +3 defense, 15% less damage".</summary>
        public string TechniquesTip { get; private set; } = string.Empty;

        /// <summary>
        /// Its legend in a line (Epic 11, S6.6, D36): the epithet and why, the earned traits, the scars, joined by " · ":
        /// "Beetlebane, 3 creatures slain · Battle-Hardened · a scar"; empty for none.
        /// </summary>
        public string Legend { get; private set; } = string.Empty;

        /// <summary>The legend line's tip, a line each: "Beetlebane: for three creatures slain", "Battle-Hardened: +1 defense, after two downings survived", "A beetle's claw across the left cheek".</summary>
        public string LegendTip { get; private set; } = string.Empty;

        /// <summary>The gear line's tip: the stories of the masterpieces it wears (Epic 11, S8.5, D45); empty for none.</summary>
        public string GearTip => Equipment.Stories;

        /// <summary>A guild member's calling's part in a party (Epic 11, S5.8): its badge at the portrait's corner; none for the rest.</summary>
        public Simpiens.Simulation.Skills.PartyRole Role { get; private set; }

        /// <summary>
        /// One of the patron's people (a guild member or an artisan): the sway's second button is Sponsor, which opens its
        /// technique tree (Epic 11, S4.11, D25), rather than Recruit.
        /// </summary>
        public bool IsOurs { get; private set; }

        /// <summary>
        /// The sponsorship open to it (Epic 11, S4.9, D18; the tree since S4.11, D25): "2 techniques open to sponsor, from 20g.",
        /// or why none is: the reason the dossier's offer (the other technique at the top band of its best skill) is refused,
        /// "Sponsor Shield Wall? Not yet: trust 40 of 50."; empty for one not of the patron's people.
        /// </summary>
        public string SponsorText { get; private set; } = string.Empty;

        /// <summary>The techniques line's tip ends with this: a click on it opens the tree.</summary>
        public const string TreeHint = "Click for the technique tree.";

        /// <summary>The line under the skills: who taught it, then a skill the budget holds; empty when neither.</summary>
        public string SkillNotes => Taught.Length == 0 ? SkillHeld : SkillHeld.Length == 0 ? Taught : Taught + " · " + SkillHeld;

        /// <summary>A member's or artisan's asking wage above its wage (Epic 11, S2.5, D8): "asks 7g"; empty otherwise.</summary>
        public string Asks { get; private set; } = string.Empty;

        public float Hunger { get; private set; }
        public float Energy { get; private set; }
        public float Social { get; private set; }
        public float Frustration { get; private set; }

        public string Goal { get; private set; } = string.Empty;

        /// <summary>Empty for a resident; for a drifter (Epic 10 G1), when it moves on: "drifter, leaves in 3 min".</summary>
        public string Residency { get; private set; } = string.Empty;
        public string Action { get; private set; } = string.Empty;

        /// <summary>Where it stands now (Epic PLACES plan 4, W.1, D9): "At the Tavern Hall", "In the Outpost Square".</summary>
        public string Place { get; private set; } = string.Empty;

        /// <summary>
        /// "Name: W:+3 | T:+1 | F:0 | R:+2 (4x)", warmest first and then by name (review S8: the memory's own order is a
        /// dictionary's, so the list reshuffled as relationships changed).
        /// </summary>
        public IReadOnlyList<string> Affinities => _affinities;

        /// <summary>The affinities as rows (Epic UI-Beta B4): the peer, its face when it is a crawler with a look, and the line.</summary>
        public IReadOnlyList<AffinityRow> AffinityRows => _shownRows;

        public static string Percent(float value) => Invariant($"{value:F0}%");

        /// <summary>The playtest tools work on a living crawler shown, with a queue to send to (development builds show them).</summary>
        public bool CanPlaytest => HasCrawler && !IsDead && _context.Intervention != null;

        /// <summary>Down works on one on its feet.</summary>
        public bool CanDown => CanPlaytest && Badge != DownedBadge;

        /// <summary>Playtest: its warmth and trust toward the player at their most, on the next tick.</summary>
        public void MaxStanding()
        {
            if (CanPlaytest) _context.Intervention.QueueInfluence(InfluenceEvent.CreatePlaytest("Player", CrawlerId, PlaytestAction.MaxStanding));
        }

        /// <summary>Playtest: downed where it stands, on the next tick.</summary>
        public void Down()
        {
            if (CanDown) _context.Intervention.QueueInfluence(InfluenceEvent.CreatePlaytest("Player", CrawlerId, PlaytestAction.Down));
        }

        /// <summary>The Calm Frustration button works only with a crawler shown and a queue to send to.</summary>
        public bool CanCalm => HasCrawler && !IsDead && _context.Intervention != null;

        /// <summary>True when the resident has an open petition and a command queue is available (Epic LIFE-3, L7.4).</summary>
        public bool CanAnswerPetition => HasCrawler && !IsDead && _context.Intervention != null && Mind.HasOpenPetition;

        /// <summary>Answers the resident's open petition through <see cref="InfluenceCommandType.AnswerPetition"/> (Epic LIFE-3, L7.4).</summary>
        public void AnswerPetition(bool grant)
        {
            if (!CanAnswerPetition) return;
            _context.Intervention.QueueInfluence(InfluenceEvent.CreateAnswerPetition("Player", CrawlerId, grant));
        }

        /// <summary>Calm Frustration: queues a <see cref="CalmCrawlerCommand"/>; the crawler calms on the next tick (Unity changed it at once, from the UI).</summary>
        public void Calm()
        {
            if (!CanCalm) return;
            _context.Intervention.QueueInfluence(InfluenceEvent.CreateCalmCrawler("Player", CrawlerId));
        }

        public void Refresh(EntityId crawler, bool following = false)
        {
            var node = crawler != default ? _context.Registry?.GetEntity(crawler) : null;
            var agent = node?.Agent;
            HasCrawler = agent != null;
            IsDead = false;
            IsFollowing = HasCrawler && following;
            CrawlerId = HasCrawler ? node.Id : default;
            _affinities.Clear();
            _shownRows.Clear();
            Equipment.Refresh(null);
            Skills = string.Empty;
            _skillsShown.Clear();
            SkillHeld = string.Empty;
            Asks = string.Empty;
            Taught = string.Empty;
            Place = string.Empty;
            Techniques = TechniquesTip = SponsorText = Legend = LegendTip = string.Empty;
            IsOurs = false;
            Role = Simpiens.Simulation.Skills.PartyRole.None;
            long now = _context.Clock?.CurrentTick ?? 0;
            if (!ReferenceEquals(agent, _lifeAgent)) _mindAt = _todayAt = -2; // another crawler: read afresh
            _lifeAgent = agent;
            _lifeTick = now;
            if (!HasCrawler)
            {
                if (crawler != default) ShowTheDead(crawler);
                return;
            }

            string friendly = _context.FriendlyName(node.Id, node.Name);
            // Its calling's title (Epic 11, S5.7, D24: "Bram the Warden"), else the identity's placeholder title
            string title = CallingTexts.Title(agent.Skills, agent.Traits);
            if (title.Length == 0) title = _context.Identity != null ? _context.Identity.GetFriendlyTitle(node.Id) : string.Empty;
            Name = Simpiens.Simulation.Skills.EpithetRules.NameWith(friendly, _context.EpithetOf(agent.Traits), title) + _context.DebugSuffix(node.Name); // its epithet (Epic 11, S6.6, D36)
            Residency = Stay(agent.DepartsAtTick, _context.Clock?.CurrentTick ?? 0, agent.Life.DrifterArchetype);
            if (Residency.Length > 0) Name += " · " + Residency;

            State = agent.VisualState;
            Badge = agent.IsDowned ? DownedBadge : State.ToString().ToUpperInvariant();
            Health = agent.Health;
            Describe(node.Id, agent);
            Equipment.Refresh(agent.Inventory, _context); // a masterpiece by its name, its story in the gear line's tip (Epic 11, S8.5)
            Skills = SkillTexts.Best(agent.Skills, 4);
            SkillTexts.BestShown(agent.Skills, agent.Traits, 4, keepPassions: true, _skillsShown);
            SkillHeld = SkillTexts.Held(agent.Skills);
            Taught = TaughtBy(agent.Traits);
            Asks = AsksOf(agent);
            DescribeTechniques(agent);
            DescribeLegend(agent.Traits, agent.AgentId);
            Hunger = agent.Hunger;
            Energy = agent.Energy;
            Social = agent.Social;
            Frustration = agent.Frustration;

            Goal = PlanText.Goal(agent.ActiveGoal);
            Action = PlanText.Action(agent.HasActivePlan ? agent.ActivePlan.CurrentAction : null);
            Place = PlaceTexts.Of(_context.Sectors?.Map, node.Position);

            Groups = _guild != null ? _guild.GroupsOf(node.Id) : string.Empty;
            RecruitText = _guild != null ? _guild.RecruitText(node.Id) : string.Empty;
            CanRecruit = _guild != null && _guild.CanRecruit(node.Id);

            var map = agent.Memory?.AffinityMap;
            if (map == null) return;
            if (_affinityCacheOwner != node.Id)
            {
                _affinityCache.Clear();
                _affinityCacheOwner = node.Id;
            }
            ulong seed = _context.Simulation?.Seed ?? 0UL;
            uint nowTick = (uint)(_context.Clock?.CurrentTick ?? 0);
            _rows.Clear();
            foreach (var pair in map)
            {
                var peer = _context.Registry.GetEntity(pair.Key);
                string peerName = pair.Key == WorldRegistry.PlayerEntityId ? PlayerName
                    : peer != null ? _context.FriendlyName(peer.Id, peer.Name)
                    : DepartedName(pair.Key);
                var rel = pair.Value;
                var peerAgent = peer?.Agent;
                bool hasPeerAgent = peerAgent != null;
                bool face = hasPeerAgent && peerAgent.Look.IsComplete;
                var portrait = face ? PortraitKey.Of(peer.Id, peerAgent, _moods, nowTick) : default;
                string chemLabel = string.Empty;
                if (hasPeerAgent && rel.HasKnownFact(KnownFact.ChemistryFelt))
                {
                    float chem = PairChemistry.Score(seed, agent.AgentId, peerAgent.AgentId, agent.Personality, peerAgent.Personality, agent.Traits, peerAgent.Traits);
                    chemLabel = PairChemistry.Label(chem);
                }
                Simpiens.Simulation.Life.TasteTag peerTasteLike = hasPeerAgent && rel.HasKnownFact(KnownFact.Taste)
                    ? peerAgent.Life.TasteLike
                    : Simpiens.Simulation.Life.TasteTag.None;
                if (!_affinityCache.TryGetValue(pair.Key, out var cached)
                    || cached.Record != rel
                    || cached.HasPeerAgent != hasPeerAgent
                    || cached.PeerTasteLike != peerTasteLike
                    || !string.Equals(cached.PeerName, peerName, System.StringComparison.Ordinal)
                    || !string.Equals(cached.ChemLabel, chemLabel, System.StringComparison.Ordinal))
                {
                    string stageBadge = BondStageTable.BadgeOf(rel.Stage);
                    string stagePrefix = stageBadge.Length > 0 ? $" [{stageBadge}]" : string.Empty;
                    string inlineChem = chemLabel is "clicks" or "prickly" ? " · " + chemLabel : string.Empty;
                    string line = Invariant($"{peerName}{stagePrefix}: W:{rel.Warmth:+0;-#;0} | T:{rel.Trust:+0;-#;0} | F:{rel.Fear:+0;-#;0} | R:{rel.Respect:+0;-#;0} ({rel.InteractionCount}x){inlineChem}");
                    string tip = FormatAffinityTip(peerName, rel, chemLabel, hasPeerAgent, _tipBuilder, peerTasteLike);
                    cached = new CachedAffinity { Record = rel, PeerName = peerName, ChemLabel = chemLabel, HasPeerAgent = hasPeerAgent, PeerTasteLike = peerTasteLike, Line = line, Tip = tip };
                    _affinityCache[pair.Key] = cached;
                }
                _rows.Add(new AffinityRow(pair.Key, rel.Warmth, peerName, cached.Line, face, portrait, cached.Tip));
            }
            _rows.Sort(WarmestFirst);
            for (int i = 0; i < _rows.Count; i++)
            {
                _affinities.Add(_rows[i].Line);
                _shownRows.Add(_rows[i]);
            }
        }

        // The techniques it holds, and the sponsorship on offer to one of the patron's people (Epic 11, S4.9, D18)
        private void DescribeTechniques(Simpiens.Cognition.AgentState agent)
        {
            System.Span<Simpiens.Simulation.Skills.Technique> held = stackalloc Simpiens.Simulation.Skills.Technique[Simpiens.Simulation.Skills.CrawlerTraits.TechniqueSlots];
            int count = Simpiens.Simulation.Skills.CrawlerTechniques.Held(agent.Traits, held);
            var names = new System.Text.StringBuilder();
            var tip = new System.Text.StringBuilder();
            for (int i = 0; i < count; i++)
            {
                var row = Simpiens.Simulation.Skills.TechniqueTable.Get(held[i]);
                if (row == null) continue;
                if (names.Length > 0) { names.Append(" · "); tip.Append('\n'); }
                names.Append(row.DisplayName);
                tip.Append(row.DisplayName).Append(" (").Append(Simpiens.Simulation.Skills.SkillTable.Get(row.Skill)?.DisplayName).Append("): ").Append(row.Words);
            }
            Techniques = names.ToString();
            if (tip.Length > 0) tip.Append('\n').Append(TreeHint);
            TechniquesTip = tip.ToString();

            var sim = _context.Simulation;
            var host = sim as Simpiens.Simulation.Guild.IGuildHost;
            if (sim == null || host == null) return;
            bool member = sim.Guild.TryGetContract(agent.AgentId, out _);
            Role = member ? Simpiens.Simulation.Skills.CallingTable.RoleOf(agent.Traits.Calling) : Simpiens.Simulation.Skills.PartyRole.None;
            IsOurs = member || (sim.Workshops != null && sim.Workshops.IsArtisan(agent.AgentId));
            if (!IsOurs) return;
            var offer = Simpiens.Simulation.Guild.SponsorRules.Offer(agent.Skills, agent.Traits, out _);
            if (offer == Simpiens.Simulation.Skills.Technique.None)
            {
                SponsorText = "No technique to sponsor yet.";
                return;
            }
            uint tick = (uint)(_context.Clock?.CurrentTick ?? 0);
            int open = TechniqueTreeModel.OpenCount(sim, agent, tick, out ushort cheapest);
            if (open > 0)
            {
                SponsorText = Invariant($"{open} technique{(open == 1 ? string.Empty : "s")} open to sponsor, from {cheapest}g.");
                return;
            }
            // None open: why the dossier's offer is refused
            var check = Simpiens.Simulation.Guild.SponsorRules.CheckSponsor(sim.Guild, sim.Workshops, host, agent.AgentId, offer, tick, out ushort price);
            SponsorText = Invariant($"Sponsor {Simpiens.Simulation.Skills.TechniqueTable.Get(offer).DisplayName}? ") + Simpiens.Simulation.Guild.SponsorRules.Describe(check, agent, offer, price, sim.Economy.Guild, tick);
        }

        // Its legend (Epic 11, S6.6, D36): the epithet and the deeds that earned it, the earned traits and what they do, the scars
        private void DescribeLegend(in Simpiens.Simulation.Skills.CrawlerTraits traits, EntityId crawler)
        {
            var line = new System.Text.StringBuilder();
            var tip = new System.Text.StringBuilder();
            void Part(string shown, string tipped)
            {
                if (line.Length > 0) line.Append(" · ");
                if (tip.Length > 0) tip.Append('\n');
                line.Append(shown);
                tip.Append(tipped);
            }
            var epithet = Simpiens.Simulation.Skills.EpithetTable.Get(traits.Epithet);
            string words = _context.EpithetOf(traits);
            if (epithet != null && words.Length > 0)
            {
                var deed = Simpiens.Simulation.Skills.DeedTable.Get(epithet.Deed);
                Part(deed != null ? Invariant($"{words}, {epithet.Count} {(epithet.Count == 1 ? deed.One.Substring(deed.One.IndexOf(' ') + 1) : deed.DisplayName)}") : words,
                    deed != null ? $"{words}: for {deed.CountOf(epithet.Count)}" : words);
            }
            for (int i = 0; i < Simpiens.Simulation.Skills.CrawlerTraits.EarnedTraitSlots; i++)
            {
                var trait = Simpiens.Simulation.Skills.EarnedTraitTable.Get(traits.TraitAt(i));
                if (trait == null) continue;
                if (trait.Act != Simpiens.Simulation.Skills.TraitAct.None) // an act's trait: whom it hates (Epic 11, S7.7, D37)
                {
                    Part(trait.Words, traits.Grudge != default
                        ? $"{trait.Words}: against {_context.FriendlyName(traits.Grudge, "a named creature")}, it {trait.ActWords}"
                        : $"{trait.Words}: its foe is slain");
                    continue;
                }
                var deed = Simpiens.Simulation.Skills.DeedTable.Get(trait.Deed);
                Part(trait.Words, $"{trait.Words}: {trait.EffectWords}{(deed != null ? ", after " + deed.CountOf(trait.Count) : string.Empty)}");
            }
            int scars = traits.ScarCount;
            if (scars > 0)
            {
                var described = new System.Text.StringBuilder();
                for (int i = 0; i < scars; i++)
                {
                    string scar = Simpiens.Simulation.Skills.ScarTable.Describe(traits.ScarAt(i), i);
                    if (scar.Length == 0) continue;
                    if (described.Length > 0) described.Append('\n');
                    described.Append(char.ToUpperInvariant(scar[0])).Append(scar, 1, scar.Length - 1);
                }
                Part(scars == 1 ? "a scar" : Invariant($"{scars} scars"), described.ToString());
            }
            // What it made (Epic 11, S8.5, D45): its masterpieces by name, from their records
            string made = MasterpieceTexts.MadeBy(_context, crawler);
            if (made.Length > 0) Part(made, char.ToUpperInvariant(made[0]) + made.Substring(1) + ", inspired.");
            Legend = line.ToString();
            LegendTip = tip.ToString();
        }

        // Each skill's first teacher (Epic 11, S3.5): a living teacher by its name here, the departed by the roll's
        private string TaughtBy(in Simpiens.Simulation.Skills.CrawlerTraits traits)
        {
            var parts = new System.Collections.Generic.List<string>(Simpiens.Simulation.Skills.CrawlerTraits.TeacherSlots);
            for (int i = 0; i < Simpiens.Simulation.Skills.CrawlerTraits.TeacherSlots; i++)
            {
                var record = traits.TeacherAt(i);
                if (record.Skill == Simpiens.Simulation.Skills.Skill.None || record.Teacher == default) continue;
                var skill = Simpiens.Simulation.Skills.SkillTable.Get(record.Skill);
                if (skill == null) continue;
                parts.Add($"{skill.DisplayName} taught by {TeacherName(record.Teacher)}");
            }
            return string.Join(" · ", parts);
        }

        private string DepartedName(EntityId id)
        {
            var departed = _context.Departed?.Departed;
            for (int i = departed != null ? departed.Count - 1 : -1; i >= 0; i--)
                if (departed[i].Id == id && !string.IsNullOrEmpty(departed[i].GivenName)) return departed[i].GivenName;
            return UnknownName;
        }

        private string TeacherName(EntityId teacher)
        {
            var node = _context.Registry?.GetEntity(teacher);
            if (node?.Agent != null) return _context.FriendlyName(teacher, node.Agent.GivenName ?? UnknownName);
            var departed = _context.Departed?.Departed;
            for (int i = departed != null ? departed.Count - 1 : -1; i >= 0; i--)
                if (departed[i].Id == teacher && !string.IsNullOrEmpty(departed[i].GivenName)) return departed[i].GivenName;
            return _context.FriendlyName(teacher, UnknownName);
        }

        // A member's or artisan's asking wage against its contract's (Epic 11, S2.5, D8)
        private string AsksOf(Simpiens.Cognition.AgentState agent)
        {
            var sim = _context.Simulation;
            if (sim == null) return string.Empty;
            if (sim.Guild.TryGetContract(agent.AgentId, out var member))
                return SkillTexts.Asks(member.Wage, Simpiens.Simulation.Guild.GuildRules.AskingWage(agent, sim.Economy.Guild));
            if (sim.Workshops != null && sim.Workshops.TryGetContract(agent.AgentId, out var artisan))
                return SkillTexts.Asks(artisan.Wage, Simpiens.Simulation.Workshops.WorkshopRules.AskingWage(agent, sim.Economy.Workshops, sim.Economy.Guild));
            return string.Empty;
        }

        // The header (Epic UI-Beta B3): the portrait's key, and its words, rebuilt only when they change
        // The dossier of the dead (K5.8c): who it was, greyed, and what it died of, from the departed list
        private void ShowTheDead(EntityId id)
        {
            var departed = _context.Departed?.Departed;
            if (departed == null) return;
            Simpiens.Simulation.People.DepartedCrawler dead = null;
            for (int i = departed.Count - 1; i >= 0 && dead == null; i--) if (departed[i].Id == id && departed[i].Died) dead = departed[i];
            if (dead == null) return;
            HasCrawler = true;
            IsDead = true;
            CrawlerId = id;
            Name = (dead.GivenName ?? _context.FriendlyName(id, "Unknown")) + " · died";
            Description = DeathText(dead);
            MoodLine = "At rest.";
            HasPortrait = dead.Look.IsComplete;
            Portrait = new PortraitKey(dead.Look, Simpiens.Presentation.Art.People.Mood.Content, CrawlerStanding.Resident, default, greyed: true);
            State = AgentVisualState.Idle;
            Badge = DeadBadge;
            Health = Hunger = Energy = Social = Frustration = 0f;
            Goal = "Free time";
            Action = "Gone";
            Residency = string.Empty;
            Groups = string.Empty;
            RecruitText = string.Empty;
            CanRecruit = false;
        }

        /// <summary>What the departed list says of a death: "Downed by a stone beetle; bled out, Day 2 · 14:20" (K5.8c).</summary>
        public static string DeathText(Simpiens.Simulation.People.DepartedCrawler dead)
        {
            string when = dead.Tick > 0 ? ", " + OutpostClock.Text(dead.Tick) : string.Empty;
            switch (dead.Cause)
            {
                case Simpiens.Simulation.DeathCause.Creature:
                    string kind = Simpiens.Simulation.Creatures.CreatureCatalog.Get((Simpiens.Simulation.Creatures.CreatureKind)dead.CauseDetail)?.DisplayName ?? "creature";
                    return $"Downed by a {kind.ToLowerInvariant()}; bled out{when}.";
                case Simpiens.Simulation.DeathCause.Hazard:
                    return $"Downed by {HazardWords((Simpiens.Simulation.World.HazardKind)dead.CauseDetail)}; bled out{when}.";
                default:
                    return $"Gone{when}.";
            }
        }

        private static string HazardWords(Simpiens.Simulation.World.HazardKind kind) => kind switch
        {
            Simpiens.Simulation.World.HazardKind.FoulAir => "foul air",
            Simpiens.Simulation.World.HazardKind.FallingRock => "falling rock",
            Simpiens.Simulation.World.HazardKind.Flooding => "the flood",
            Simpiens.Simulation.World.HazardKind.BitingChill => "biting chill",
            _ => "danger",
        };

        private void Describe(EntityId id, Simpiens.Cognition.AgentState agent)
        {
            var look = agent.Look;
            var standing = WorldViewFrame.StandingOf(agent);
            HasPortrait = look.IsComplete;
            Portrait = PortraitKey.Of(id, agent, _moods, _context.Clock?.CurrentTick ?? 0);
            Mood = Portrait.Mood;
            string job = JobTexts.Of(_context.Simulation, id); // a business's job in place of its standing (Epic PLACES plan 3, L.1, D12)
            if (!look.Equals(_describedLook) || standing != _describedStanding || job != _describedJob || Description.Length == 0)
            {
                _describedLook = look;
                _describedStanding = standing;
                _describedJob = job;
                string who = job.Length > 0 ? job : StandingText(standing);
                var lineage = LookCatalog.Lineage(look.Lineage);
                Description = HasPortrait
                    ? $"{lineage?.Name ?? "Unknown"}, {LookCatalog.Option(LookGene.Build, look.Build)?.Name ?? "unknown"} build. {who}."
                    : who + ".";
            }
            int health = (int)System.MathF.Round(agent.Health);
            if (Mood != _moodShown || health != _healthShown || MoodLine.Length == 0 || Mind.ReasonInLine != _reasonShown)
            {
                _moodShown = Mood;
                _healthShown = health;
                _reasonShown = Mind.ReasonInLine;
                MoodLine = MoodText(Mood, agent.Health, agent.IsDowned, Mind.ReasonInLine);
            }
            IntentionLine = LifeTexts.TodayLine(agent.IntentionAt((uint)(_context.Clock?.CurrentTick ?? 0)));
        }

        /// <summary>
        /// Equipment in words, by its catalog name: what is left of its life (its definition's durability), rounded up so
        /// equipment that still works never reads 0%.
        /// </summary>
        public static string GearText(in ItemInstance gear) => gear.IsEmpty ? NoGear : Invariant($"{PieceName(gear)}, {LifeLeft(gear)}% left");

        /// <summary>What is left of a piece's life, in percent, rounded up so equipment that still works never reads 0 (a grade's life is its whole, Epic 10 Part 2, D56).</summary>
        public static int LifeLeft(in ItemInstance gear)
        {
            var definition = ItemCatalog.Get(gear.Type);
            ushort life = definition?.Equipment != null ? definition.Equipment.DurabilityAt(gear.Quality) : (ushort)0;
            return life > 0 ? (gear.Durability * 100 + life - 1) / life : 100;
        }

        /// <summary>A piece's name, by its catalog name, its grade before it when graded (Epic 10 Part 2, W4): "Fine Hard Hat".</summary>
        public static string PieceName(in ItemInstance gear)
        {
            var definition = ItemCatalog.Get(gear.Type);
            string name = definition?.DisplayName ?? ItemCatalog.NameOf(gear.Type);
            return gear.Quality != Grades.Standard ? Grades.NameOf(gear.Quality) + " " + name : name;
        }

        /// <summary>A drifter's stay in words, in game time (Epic 10 Part 2, T6; Epic LIFE-3, L8.2 archetype title); empty for a resident.</summary>
        public static string Stay(uint departsAtTick, long now, Simpiens.Simulation.Life.DrifterArchetype archetype = default)
        {
            if (departsAtTick == 0) return string.Empty;
            string label = Simpiens.Simulation.Life.DrifterArchetypeTable.DisplayNameOf(archetype);
            string arch = !string.Equals(label, "Drifter", System.StringComparison.Ordinal) ? " (" + label + ")" : string.Empty;
            long left = departsAtTick - now;
            if (left <= 0) return "drifter, leaving" + arch;
            return "drifter, leaves in " + OutpostClock.Span(left) + arch;
        }

        /// <summary>Formats learned social facts (excluding the internal ChemistryFelt bit) as a comma-separated list (Epic LIFE-2, L4.6).</summary>
        public static string FormatKnownFacts(KnownFact facts, StringBuilder scratch = null)
        {
            KnownFact visible = facts & ~KnownFact.ChemistryFelt;
            if (visible == KnownFact.None) return string.Empty;
            var sb = scratch ?? new StringBuilder(64);
            sb.Clear();
            AppendFact(sb, visible, KnownFact.Passion, "craft");
            AppendFact(sb, visible, KnownFact.Taste, "tastes");
            AppendFact(sb, visible, KnownFact.Want, "wants");
            AppendFact(sb, visible, KnownFact.Mood, "mood");
            AppendFact(sb, visible, KnownFact.Deed, "deeds");
            AppendFact(sb, visible, KnownFact.PartnerStatus, "partner");
            AppendFact(sb, visible, KnownFact.Gifted, "gifts");
            return sb.ToString();
        }

        private static void AppendFact(StringBuilder sb, KnownFact mask, KnownFact bit, string word)
        {
            if ((mask & bit) == 0) return;
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(word);
        }

        /// <summary>Builds the tooltip for one peer affinity row: felt chemistry, learned social facts, known favourite taste, and last conversation topic (Epic LIFE-2, L4.6/L6.4).</summary>
        public static string FormatAffinityTip(string peerName, in AffinityRecord rel, string chemLabel, bool hasPeerAgent, StringBuilder scratch = null,
            Simpiens.Simulation.Life.TasteTag peerTasteLike = Simpiens.Simulation.Life.TasteTag.None)
        {
            bool hasChem = hasPeerAgent && rel.HasKnownFact(KnownFact.ChemistryFelt);
            bool hasFacts = (rel.KnownFacts & ~KnownFact.ChemistryFelt) != KnownFact.None;
            var lastTopic = ConversationTable.LastTopicOf(rel.TalkFlags);
            var topicRow = lastTopic != ConversationTopic.None ? ConversationTable.Get(lastTopic) : null;
            bool hasTaste = peerTasteLike != Simpiens.Simulation.Life.TasteTag.None;
            if (!hasChem && !hasFacts && !hasTaste && topicRow == null) return string.Empty;

            var sb = scratch ?? new StringBuilder(160);
            sb.Clear();
            if (hasChem)
            {
                string chemLine = chemLabel switch
                {
                    "clicks" => "Chemistry: clicks - easy rapport",
                    "easy" => "Chemistry: easy company",
                    "prickly" => "Chemistry: prickly - rubs the wrong way",
                    _ => "Chemistry: neutral"
                };
                sb.Append(chemLine);
            }
            if (hasTaste)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append("Likes: ").Append(Simpiens.Simulation.Life.TasteTable.DisplayNameOf(peerTasteLike));
            }
            if (hasFacts)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append("Knows their: ");
                int start = sb.Length;
                AppendFactAfter(sb, start, rel.KnownFacts, KnownFact.Passion, "craft");
                AppendFactAfter(sb, start, rel.KnownFacts, KnownFact.Taste, "tastes");
                AppendFactAfter(sb, start, rel.KnownFacts, KnownFact.Want, "wants");
                AppendFactAfter(sb, start, rel.KnownFacts, KnownFact.Mood, "mood");
                AppendFactAfter(sb, start, rel.KnownFacts, KnownFact.Deed, "deeds");
                AppendFactAfter(sb, start, rel.KnownFacts, KnownFact.PartnerStatus, "partner");
                AppendFactAfter(sb, start, rel.KnownFacts, KnownFact.Gifted, "gifts");
            }
            if (topicRow != null)
            {
                if (sb.Length > 0) sb.Append('\n');
                var outcome = ConversationTable.LastOutcomeOf(rel.TalkFlags);
                sb.Append("Last talk: ").Append(topicRow.VerbFor(outcome)).Append(' ').Append(peerName).Append('.');
            }
            return sb.ToString();
        }

        private static void AppendFactAfter(StringBuilder sb, int startLen, KnownFact mask, KnownFact bit, string word)
        {
            if ((mask & bit) == 0) return;
            if (sb.Length > startLen) sb.Append(", ");
            sb.Append(word);
        }

        /// <summary>One affinity: the peer (the player, a crawler, or one no longer in the world), its face if it has one, its line, and its social tooltip.</summary>
        public readonly struct AffinityRow
        {
            public AffinityRow(EntityId peerId, float warmth, string name, string line, bool hasPortrait = false, PortraitKey portrait = default, string tip = "")
            {
                PeerId = peerId;
                Warmth = warmth;
                Name = name;
                Line = line;
                HasPortrait = hasPortrait;
                Portrait = portrait;
                Tip = tip ?? string.Empty;
            }

            public EntityId PeerId { get; }
            public float Warmth { get; }
            public string Name { get; }
            public string Line { get; }
            public bool HasPortrait { get; }
            public PortraitKey Portrait { get; }
            public string Tip { get; }
        }
    }
}
