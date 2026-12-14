using System.Collections.Generic;
using Simpiens.Cognition.Groups;
using Simpiens.Intervention;
using Simpiens.Simulation;
using Simpiens.Simulation.Guild;
using Simpiens.Simulation.Items;
using static System.FormattableString;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>One member's card in the guild roster (Epic 10 G4, D6).</summary>
    public sealed class GuildRosterRow
    {
        public EntityId CrawlerId { get; internal set; }
        public string Name { get; internal set; } = string.Empty;
        public string Doing { get; internal set; } = string.Empty;

        /// <summary>Where it stands now (Epic PLACES plan 4, W.1, D9).</summary>
        public string Place { get; internal set; } = string.Empty;
        public float Health { get; internal set; }
        public bool Downed { get; internal set; }
        /// <summary>What it wears, a row for each slot in the table's display order (Epic 10 Part 3, K1.5).</summary>
        public WornPieces Equipment { get; } = new WornPieces();
        public string Standing { get; internal set; } = string.Empty;
        public int UnpaidVisits { get; internal set; }

        /// <summary>Its two best skills (Epic 10 Part 3, K9.5): "Melee 4 · Mining 2"; who to put at a party's front and back.</summary>
        public string Skills { get; internal set; } = string.Empty;

        /// <summary>Its two best skills with their passions (Epic 11, S1.6): a flame on a skill it loves.</summary>
        public System.Collections.Generic.List<SkillTexts.Shown> SkillsShown { get; } = new System.Collections.Generic.List<SkillTexts.Shown>(2);

        /// <summary>Its calling's part in a party (Epic 11, S5.8): its badge at its face's corner.</summary>
        public Simpiens.Simulation.Skills.PartyRole Role { get; internal set; }

        /// <summary>"Bunk 3": the bunk kept for it in the barracks (Epic 10 Part 2, W5.2); empty when it has none.</summary>
        public string Bunk { get; internal set; } = string.Empty;

        /// <summary>Its face (Epic UI-Beta B4), when it has a look.</summary>
        public bool HasPortrait { get; internal set; }
        public Simpiens.Presentation.Art.People.PortraitKey Portrait { get; internal set; }

        /// <summary>The wage it is paid now.</summary>
        public int Wage { get; internal set; }

        /// <summary>Its asking wage above its wage (Epic 11, S2.5, D8): "asks 7g"; empty when it asks no more.</summary>
        public string Asks { get; internal set; } = string.Empty;

        /// <summary>Its party, 1 or 2, or 0 for none (Epic 10 Part 2, W5, D65), as the guild holds it.</summary>
        public byte Party { get; internal set; }

        /// <summary>The wage the slider sets; Apply sends it.</summary>
        public int PendingWage { get; set; }
    }

    /// <summary>
    /// The guild on screen (Epic 10 G4, D6): the roster window (a card per member, with its wage and Dismiss), the
    /// header's count, and what the dossier says about the selected crawler's groups and whether it would sign on. The
    /// rule is the core's (<see cref="GuildRules"/>); the player's actions leave as typed commands, applied on the next
    /// tick. Views decide nothing.
    /// </summary>
    public sealed class GuildModel : IDashboardWindow
    {
        public const string EmptyText = "No members yet. Recruit trusted crawlers from the dossier.";

        private readonly DashboardContext _context;
        private readonly List<GuildRosterRow> _rows = new List<GuildRosterRow>(8);

        private readonly Simpiens.Presentation.Art.People.MoodTracker _moods;

        internal GuildModel(DashboardContext context, Simpiens.Presentation.Art.People.MoodTracker moods = null)
        {
            _moods = moods ?? new Simpiens.Presentation.Art.People.MoodTracker();
            _context = context;
            Expedition = new ExpeditionModel(context, this);
        }

        /// <summary>The party builder and the tracker (Epic 10 G5).</summary>
        public ExpeditionModel Expedition { get; }

        public bool IsOpen { get; private set; }
        public IReadOnlyList<GuildRosterRow> Rows => _rows;

        /// <summary>"2/8": members out of the most, for the header.</summary>
        public string Count { get; private set; } = "0/8";

        /// <summary>"2 of 8 members · 11g in wages a visit", and what the barracks' lodging fees keep back: ", 2g back for bunks" (Epic 10 Part 2, W5.2).</summary>
        public string Status { get; private set; } = string.Empty;

        public Feedback Feedback { get; private set; } = Feedback.None;

        /// <summary>The window's tab (Epic 10 Part 2, W5.1): the members' cards, or the expeditions. Kept while the window closes.</summary>
        public bool ShowingExpeditions { get; private set; }

        public void ShowMembers() => ShowingExpeditions = false;

        public void ShowExpeditions()
        {
            ShowingExpeditions = true;
            Expedition.Refresh();
        }

        public void Open()
        {
            IsOpen = true;
            Feedback = Feedback.None;
            Refresh();
            for (int i = 0; i < _rows.Count; i++) _rows[i].PendingWage = _rows[i].Wage;
        }

        public void Close() => IsOpen = false;

        public void Refresh()
        {
            var guild = _context.Simulation?.Guild;
            var tuning = _context.Simulation?.Economy?.Guild ?? Simpiens.Simulation.Economy.GuildTuning.Default;
            int members = guild?.Members.Count ?? 0;
            Count = Invariant($"{members}/{tuning.MaxMembers}");
            if (!IsOpen || guild == null)
            {
                Expedition.Refresh(); // the tracker shows with the window closed
                return;
            }

            int wages = 0, lodging = 0;
            for (int i = 0; i < members; i++)
            {
                var contract = guild.Members[i];
                if (i == _rows.Count) _rows.Add(new GuildRosterRow { PendingWage = contract.Wage });
                var row = _rows[i];
                if (row.CrawlerId != contract.CrawlerId) row.PendingWage = contract.Wage; // a new member in this place
                row.Party = guild.PartyOf(contract.CrawlerId)?.Slot ?? 0;
                row.CrawlerId = contract.CrawlerId;
                row.Wage = contract.Wage;
                row.UnpaidVisits = contract.UnpaidVisits;
                row.Bunk = contract.HasBunk ? Invariant($"Bunk {contract.Bunk}") : string.Empty;
                wages += contract.Wage;
                lodging += contract.Wage - (int)GuildService.WagePaid(contract, tuning);
                var node = _context.Registry?.GetEntity(contract.CrawlerId);
                var agent = node?.Agent;
                row.Name = node != null ? _context.FriendlyName(node.Id, node.Name) : DossierModel.UnknownName;
                row.Asks = string.Empty;
                row.Role = Simpiens.Simulation.Skills.PartyRole.None;
                if (agent == null) continue;
                row.Role = Simpiens.Simulation.Skills.CallingTable.RoleOf(agent.Traits.Calling);
                row.Asks = SkillTexts.Asks(contract.Wage, GuildRules.AskingWage(agent, tuning));
                row.HasPortrait = agent.Look.IsComplete;
                row.Portrait = row.HasPortrait ? Simpiens.Presentation.Art.People.PortraitKey.Of(node.Id, agent, _moods, _context.Clock?.CurrentTick ?? 0) : default;
                // Its calling and its part in a party before what it does (Epic 11, S5.7, D24): "Warden (front) · Going to bed"
                // Its epithet before its title (Epic 11, S6.6, D36): the card's name line holds two skills beside the name, with no room for one
                row.Place = PlaceTexts.Of(_context.Sectors?.Map, node.Position);
                row.Doing = PlaceTexts.WithDoing(CallingTexts.Before(CallingTexts.Before(_context.EpithetOf(agent.Traits), CallingTexts.TitleWithRole(agent.Skills, agent.Traits)), PlanText.Action(agent.HasActivePlan ? agent.ActivePlan.CurrentAction : null)), row.Place);
                row.Health = agent.Health;
                row.Downed = agent.IsDowned;
                row.Equipment.Refresh(agent.Inventory, _context); // a masterpiece by its name (Epic 11, S8.5)
                var (trust, warmth) = GuildRules.Standing(agent, (uint)(_context.Clock?.CurrentTick ?? 0));
                row.Standing = Invariant($"Trust {trust} · Warmth {warmth}");
                row.Skills = SkillTexts.Best(agent.Skills, 2);
                SkillTexts.BestShown(agent.Skills, agent.Traits, 2, keepPassions: false, row.SkillsShown);
            }
            if (_rows.Count > members) _rows.RemoveRange(members, _rows.Count - members);
            Status = Invariant($"{members} of {tuning.MaxMembers} members · {wages}g in wages a visit") + (lodging > 0 ? Invariant($", {lodging}g back for bunks") : string.Empty);
            Expedition.Refresh();
        }

        /// <summary>Apply: a <see cref="SetWageCommand"/> for each member whose slider moved.</summary>
        public void ApplyWages()
        {
            if (_context.Intervention == null) return;
            int sent = 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].PendingWage == _rows[i].Wage) continue;
                _context.Intervention.QueueInfluence(InfluenceEvent.CreateSetWage("Player", _rows[i].CrawlerId, (ushort)_rows[i].PendingWage));
                sent++;
            }
            Feedback = sent > 0 ? new Feedback(Invariant($"{sent} wage(s) set for the next visit."), FeedbackTone.Ok) : Feedback.None;
        }

        /// <summary>
        /// A card's party button (Epic 10 Part 2, W5, D65): the member moves to the next party with room, or out of parties
        /// after the last, sent as a <see cref="FormPartyCommand"/> for the party it joins (which takes it out of its old one)
        /// or the party it leaves. A party out keeps its members.
        /// </summary>
        public void CycleParty(EntityId crawlerId)
        {
            var guild = _context.Simulation?.Guild;
            if (guild == null || _context.Intervention == null) return;
            var from = guild.PartyOf(crawlerId);
            if (from != null && from.IsOut)
            {
                Feedback = new Feedback(Invariant($"Party {from.Slot} is out: change it when it is home."), FeedbackTone.Notice);
                return;
            }
            int slot = from?.Slot ?? 0;
            for (int step = 1; step <= GuildService.PartySlots; step++)
            {
                int next = (slot + step) % (GuildService.PartySlots + 1);
                if (next == 0) break; // out of parties
                var to = guild.Parties[next - 1];
                if (to.IsOut || to.Members.Count >= DispatchExpeditionCommand.MaxMembers) continue;
                var members = new EntityId[to.Members.Count + 1];
                for (int i = 0; i < to.Members.Count; i++) members[i] = to.Members[i].CrawlerId;
                members[to.Members.Count] = crawlerId;
                _context.Intervention.QueueInfluence(InfluenceEvent.CreateFormParty("Player", new FormPartyCommand((byte)next, members)));
                Feedback = new Feedback(Invariant($"{_context.FriendlyName(crawlerId, DossierModel.UnknownName)} joins party {next}."), FeedbackTone.Ok);
                return;
            }
            if (from == null) return;
            var staying = new EntityId[from.Members.Count - 1];
            for (int i = 0, n = 0; i < from.Members.Count; i++)
            {
                if (from.Members[i].CrawlerId != crawlerId) staying[n++] = from.Members[i].CrawlerId;
            }
            _context.Intervention.QueueInfluence(InfluenceEvent.CreateFormParty("Player", new FormPartyCommand(from.Slot, staying)));
            Feedback = new Feedback(Invariant($"{_context.FriendlyName(crawlerId, DossierModel.UnknownName)} leaves party {from.Slot}."), FeedbackTone.Ok);
        }

        /// <summary>Dismiss: a <see cref="DismissCommand"/>; the member leaves on the next tick.</summary>
        public void Dismiss(EntityId crawlerId)
        {
            if (_context.Intervention == null) return;
            _context.Intervention.QueueInfluence(InfluenceEvent.CreateDismiss("Player", crawlerId));
            Feedback = new Feedback($"{_context.FriendlyName(crawlerId, DossierModel.UnknownName)} will be let go.", FeedbackTone.Ok);
        }

        // --- What the dossier shows about the selected crawler ---

        // A crew's line: a business's job with its wage (Epic PLACES plan 3, L.1), or the patron's artisan
        private string JobOrArtisan(EntityId crawlerId)
        {
            string job = JobTexts.Line(_context.Simulation, crawlerId);
            return job.Length > 0 ? job : "Workshop: artisan";
        }

        /// <summary>"Settlement: led by Mara · Guild: member, 5g a visit", or "No groups".</summary>
        public string GroupsOf(EntityId crawlerId)
        {
            var groups = _context.Simulation?.Groups;
            if (groups == null || crawlerId == default) return "No groups";
            var memberships = groups.GetMemberships(crawlerId);
            if (!memberships.HasAny) return "No groups";
            var parts = new List<string>(memberships.Count);
            for (int i = memberships.Count - 1; i >= 0; i--) // settlement first: it is where a crawler lives
            {
                var membership = memberships[i];
                if (!groups.TryGetGroup(membership.GroupId, out var group)) continue;
                parts.Add(group.Type switch
                {
                    GroupType.Settlement => membership.Role == RoleRank.Leader ? "Settlement: its leader"
                        : $"Settlement: led by {_context.FriendlyName(group.LeaderId, DossierModel.UnknownName)}",
                    GroupType.FactionGuild => _context.Simulation.Guild.TryGetContract(crawlerId, out var contract)
                        ? Invariant($"Guild: member, {contract.Wage}g a visit") : "Guild: member",
                    GroupType.Workshop => JobOrArtisan(crawlerId),
                    _ => "Party",
                });
            }
            return string.Join(" · ", parts);
        }

        /// <summary>
        /// Whether the selected crawler would sign on now, in words: "Will join (fee 20g)", or the rule's reason ("Not yet:
        /// trust 45 of 60, warmth 22 of 40"); empty for a member.
        /// </summary>
        public string RecruitText(EntityId crawlerId)
        {
            var check = Check(crawlerId, out var agent, out var tuning);
            if (check == GuildRules.Check.AlreadyMember) return string.Empty;
            if (check == GuildRules.Check.Ok) return Invariant($"Will join (fee {tuning.SigningFee}g, {tuning.DefaultWage}g a visit)");
            return GuildRules.Describe(check, _context.FriendlyName(crawlerId, DossierModel.UnknownName), agent, _context.Simulation.Guild, Tick, tuning);
        }

        public bool CanRecruit(EntityId crawlerId) => _context.Intervention != null && Check(crawlerId, out _, out _) == GuildRules.Check.Ok;

        /// <summary>Recruit: a <see cref="RecruitCommand"/> at the default wage; the crawler signs on the next tick if the rule still allows it.</summary>
        public void Recruit(EntityId crawlerId)
        {
            if (!CanRecruit(crawlerId)) return;
            var tuning = _context.Simulation.Economy.Guild;
            _context.Intervention.QueueInfluence(InfluenceEvent.CreateRecruit("Player", crawlerId, tuning.DefaultWage));
        }

        private uint Tick => (uint)(_context.Clock?.CurrentTick ?? 0);

        private GuildRules.Check Check(EntityId crawlerId, out Simpiens.Cognition.AgentState agent, out Simpiens.Simulation.Economy.GuildTuning tuning)
        {
            agent = _context.Registry?.GetEntity(crawlerId)?.Agent;
            var sim = _context.Simulation;
            tuning = sim?.Economy?.Guild ?? Simpiens.Simulation.Economy.GuildTuning.Default;
            if (sim is not IGuildHost host) return GuildRules.Check.NoCrawler;
            return sim.Guild.CanRecruit(host, crawlerId, tuning.DefaultWage, Tick);
        }
    }
}
