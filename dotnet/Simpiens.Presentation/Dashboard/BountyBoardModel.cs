using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Planning;
using Simpiens.Intervention;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using static System.FormattableString;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>A contract on the board, as Unity's bounty card showed it.</summary>
    public readonly struct BountyRow
    {
        public readonly ushort BountyId;
        public readonly string Title;
        public readonly BountyStatus Status;
        public readonly string StatusText;
        public readonly string Details;
        public readonly string Reward;
        public readonly bool CanCancel;
        public readonly string Diagnostic;

        public BountyRow(ushort bountyId, string title, BountyStatus status, string details, string reward, bool canCancel, string diagnostic = "")
        {
            BountyId = bountyId;
            Title = title;
            Status = status;
            StatusText = status.ToString().ToUpperInvariant();
            Details = details;
            Reward = reward;
            CanCancel = canCancel;
            Diagnostic = diagnostic ?? string.Empty;
        }
    }

    /// <summary>
    /// The public bounty board (Unity's bounty window): the active contracts, and the form that posts one. Scout offers
    /// only uncharted sectors; Gather offers every sector, marking uncharted ones. The board checks what the simulation
    /// would refuse (<see cref="BountyRules"/>, the treasury) so the player gets the reason. Post and Cancel queue typed
    /// commands; nothing changes here until the simulation applies them.
    /// </summary>
    public sealed class BountyBoardModel : IDashboardWindow
    {
        public const string AllChartedText = "Every sector is charted: there is nothing left to scout.";
        public const string AwaitsChartSuffix = " (claimable once charted)";
        public const int MinQuantity = 1, MaxQuantity = 10, DefaultQuantity = 1;
        public const int MinReward = 10, MaxReward = 100, DefaultReward = 25;
        /// <summary>A bounty's life in game hours (Epic 10 Part 2, T6: on the 24-hour day, 4 to 24 hours, 12 offered).</summary>
        public const int MinDuration = 4, MaxDuration = 24, DefaultDuration = 12;

        private readonly DashboardContext _context;
        private readonly List<int> _sectorIds = new List<int>(16);
        private readonly List<string> _sectorLabels = new List<string>(16);
        private readonly List<EntityId> _quarries = new List<EntityId>(16); // a hunt's choice's quarry (Epic 11, S7.7); empty for a lair's
        private long _choicesNamed;
        private readonly List<BountyRow> _rows = new List<BountyRow>(16);
        private BountyType _choicesType = BountyType.None;
        private ulong _choicesMask;
        private int _choicesZoneCount = -1;
        private ulong _choicesLairs;
        private BountyType _type = BountyType.GatherResource;

        internal BountyBoardModel(DashboardContext context) => _context = context;

        public bool IsOpen { get; private set; }

        public BountyType Type => _type;

        /// <summary>
        /// Picks the contract's type: Scout, or Gather for anything else. The sector choices are rebuilt for it (Scout
        /// offers only uncharted sectors), which can change the picked sector and the feedback (review S9: the side
        /// effect is a call, not a setter).
        /// </summary>
        public void SetType(BountyType type)
        {
            _type = type == BountyType.ScoutSector || type == BountyType.Hunt ? type : BountyType.GatherResource;
            RebuildSectorChoices();
        }

        /// <summary>A hunt's targets are lairs (Epic 10 Part 3, K6.3): the picker's choices are lair indices, the charted lairs with a creature in them.</summary>
        public bool TargetsLairs => _type == BountyType.Hunt;

        /// <summary>The target picker's label: a hunt's lair, any other bounty's sector.</summary>
        public string TargetLabel => TargetsLairs ? "Lair:" : "Sector:";

        public const string NoLairText = "No charted lair has a creature in it: there is nothing to hunt.";

        /// <summary>Item and quantity only mean something for Gather (Unity hid them for Scout).</summary>
        public bool ShowsItem => _type == BountyType.GatherResource;

        public ItemType Item { get; set; } = GatherItems[0];

        /// <summary>The chosen gather item's icon (graphics V4).</summary>
        public string ItemIcon => ItemIcons.Of(Item);

        /// <summary>
        /// What a Gather bounty can ask for: the resources that aren't hazardous (iron ore, medicinal herbs), in id order
        /// (item system I6). Hazardous salvage (glowstone) is left to the crawlers who venture.
        /// </summary>
        public static System.Collections.Generic.IReadOnlyList<ItemType> GatherItems => _gatherItems;

        private static readonly ItemType[] _gatherItems = BuildGatherItems();

        private static ItemType[] BuildGatherItems()
        {
            var items = new System.Collections.Generic.List<ItemType>();
            foreach (var item in Simpiens.Simulation.Items.ItemCatalog.InCategory(Simpiens.Simulation.Items.ItemCategory.Resource))
            {
                // Not a hazard's, and not a creature's (Epic 10 Part 3, K4.2): no node yields it to gather
                if (!Simpiens.Simulation.Items.ItemCatalog.Is(item, Simpiens.Simulation.Items.ItemCategory.Hazardous)
                    && !Simpiens.Simulation.Items.ItemCatalog.Is(item, Simpiens.Simulation.Items.ItemCategory.Creature)) items.Add(item);
            }
            return items.ToArray();
        }
        public int Quantity { get; set; } = DefaultQuantity;
        public int Reward { get; set; } = DefaultReward;
        public int Duration { get; set; } = DefaultDuration;

        /// <summary>The sector picker's ids and labels, in map order, for the current type.</summary>
        public IReadOnlyList<int> SectorChoiceIds => _sectorIds;
        public IReadOnlyList<string> SectorChoiceLabels => _sectorLabels;

        /// <summary>The picked sector's index in the choices, or -1.</summary>
        public int SelectedSectorIndex { get; set; } = -1;

        /// <summary>"Charted" or "Uncharted" for the picked sector.</summary>
        public string SectorState
        {
            get
            {
                if (TargetsLairs) return SelectedSectorIndex >= 0 && SelectedSectorIndex < _sectorIds.Count ? "Charted" : string.Empty;
                if (SelectedSectorIndex < 0 || SelectedSectorIndex >= _sectorIds.Count || !_context.Zones.TryGetZone(_sectorIds[SelectedSectorIndex], out var zone)) return string.Empty;
                return zone.IsExplored ? "Charted" : "Uncharted";
            }
        }

        public bool CanPost => _sectorIds.Count > 0;

        public IReadOnlyList<BountyRow> Contracts => _rows;
        public string CountBadge { get; private set; } = "0 ACTIVE";

        /// <summary>Advisory diagnostic hint for the currently configured bounty form (Epic UI-6, UI6-3).</summary>
        public string FormHint { get; private set; } = string.Empty;

        public Feedback Feedback { get; private set; } = Feedback.None;

        public static string QuantityText(int quantity) => Invariant($"{quantity} Unit{(quantity > 1 ? "s" : "")}");
        public static string RewardText(int gold) => Invariant($"{gold} Gold");
        public static string DurationText(int hours) => OutpostClock.Span(hours * (long)DayClock.TicksPerHour);

        public static string FormatType(BountyType type) => type switch
        {
            BountyType.GatherResource => "Gather Salvage",
            BountyType.ScoutSector => "Scout Sector",
            BountyType.Hunt => "Hunt a Lair",
            _ => "Directive"
        };

        public void Open()
        {
            IsOpen = true;
            RebuildSectorChoices(force: true);
            Refresh();
        }

        public void Close() => IsOpen = false;

        /// <summary>Selects a sector in the picker; false when the current type doesn't offer it.</summary>
        public bool SelectSector(int sectorId)
        {
            RebuildSectorChoices();
            int index = _sectorIds.IndexOf(sectorId);
            if (index < 0) return false;
            SelectedSectorIndex = index;
            return true;
        }

        /// <summary>Selects a specific named creature in the Hunt picker; false if not listed.</summary>
        public bool SelectHuntQuarry(EntityId quarry)
        {
            if (quarry == default || !TargetsLairs) return false;
            RebuildSectorChoices();
            int index = _quarries.IndexOf(quarry);
            if (index < 0) return false;
            SelectedSectorIndex = index;
            return true;
        }

        /// <summary>Selects a specific lair index in the Hunt picker; false if not listed.</summary>
        public bool SelectHuntLair(int lairIndex)
        {
            if (lairIndex < 0 || !TargetsLairs) return false;
            RebuildSectorChoices();
            for (int i = 0; i < _sectorIds.Count; i++)
            {
                if (_sectorIds[i] == lairIndex && _quarries[i] == default)
                {
                    SelectedSectorIndex = i;
                    return true;
                }
            }
            for (int i = 0; i < _sectorIds.Count; i++)
            {
                if (_sectorIds[i] == lairIndex)
                {
                    SelectedSectorIndex = i;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Selects the first active lair sitting inside <paramref name="sectorId"/> for Hunt bounties.</summary>
        public bool SelectHuntForSector(int sectorId)
        {
            if (!TargetsLairs || _context.Sectors == null || _context.Simulation?.Creatures == null) return false;
            RebuildSectorChoices();
            var lairs = _context.Simulation.Creatures.Lairs;
            for (int i = 0; i < _sectorIds.Count; i++)
            {
                int lairIdx = _sectorIds[i];
                if (lairIdx < 0 || lairIdx >= lairs.Count) continue;
                if (_context.Sectors.GetSectorAt(lairs[lairIdx].Definition.Position).Id == sectorId)
                {
                    SelectedSectorIndex = i;
                    return true;
                }
            }
            return false;
        }

        public void Refresh()
        {
            int active = _context.Simulation?.ActiveBounties?.Count ?? 0;
            CountBadge = Invariant($"{active} ACTIVE");
            if (!IsOpen) return;

            RebuildSectorChoices(); // a scout's report may have charted a sector while the board is open
            RefreshFormHint();
            _rows.Clear();
            var bounties = _context.Simulation?.ActiveBounties;
            if (bounties == null) return;
            for (int i = 0; i < bounties.Count; i++) _rows.Add(ToRow(bounties[i]));
        }

        private BountyRow ToRow(in BountyContract bounty)
        {
            string sectorName = _context.Zones.TryGetZone(bounty.TargetSectorId, out var zone) ? zone.Name : Invariant($"Sector {bounty.TargetSectorId}");
            int hunters = 0, lairIndex = -1;
            string task = bounty.Type == BountyType.GatherResource
                ? Invariant($"{bounty.TargetQuantity}x {ItemTexts.Of(bounty.TargetItemType).MerchantName} from {sectorName}")
                : bounty.Type == BountyType.Hunt ? HuntTask(bounty, sectorName, out hunters, out lairIndex)
                : $"Explore & Scout {sectorName}";
            bool canCancel = bounty.Status == BountyStatus.Open || bounty.Status == BountyStatus.Claimed;
            string diagnostic = DiagnoseBounty(in bounty, hunters, lairIndex);
            return new BountyRow(bounty.BountyId, Invariant($"#{bounty.BountyId} - {FormatType(bounty.Type)}"), bounty.Status,
                $"{task} | Expires in {OutpostClock.Span(bounty.ExpirationTick - (_context.Clock?.CurrentTick ?? 0))}", RewardText(bounty.RewardGold), canCancel, diagnostic);
        }

        // A hunt's line (K6.3): the lair's kind, its sector and how many have joined
        private string HuntTask(in BountyContract bounty, string sectorName, out int hunters, out int lairIndex)
        {
            var hunts = _context.Simulation?.Hunts;
            hunters = 0;
            lairIndex = -1;
            string kind = "creature";
            if (hunts != null)
            {
                for (int i = 0; i < hunts.Count; i++)
                {
                    if (hunts[i].BountyId != bounty.BountyId) continue;
                    hunters = hunts[i].Count;
                    lairIndex = hunts[i].LairIndex;
                    kind = hunts[i].Quarry != default ? _context.FriendlyName(hunts[i].Quarry, "a named creature") // its quarry by name (Epic 11, S7.7)
                        : LairWords.Pack(_context.Simulation?.Creatures?.Lairs, hunts[i].LairIndex);
                }
            }
            return Invariant($"Hunt {kind} of {sectorName} · {hunters} of {HuntRecord.MaxClaimants} hunters");
        }

        /// <summary>Updates <see cref="FormHint"/> for the currently configured draft form.</summary>
        public void RefreshFormHint()
        {
            FormHint = string.Empty;
            if (!CanPost || SelectedSectorIndex < 0 || SelectedSectorIndex >= _sectorIds.Count) return;

            var entities = _context.Registry?.ActiveEntities;
            if (entities == null) return;

            ushort reward = (ushort)Clamp(Reward, MinReward, MaxReward);
            if (TargetsLairs)
            {
                FormHint = DiagnoseHuntLair(_sectorIds[SelectedSectorIndex], draftForm: true);
                return;
            }

            byte sectorId = (byte)_sectorIds[SelectedSectorIndex];
            var item = _type == BountyType.GatherResource ? Item : ItemType.None;
            byte quantity = (byte)Clamp(Quantity, MinQuantity, MaxQuantity);
            var preview = new BountyContract(0, _type, sectorId, item, quantity, reward, 0, 1);

            if (_type == BountyType.GatherResource && _context.Sectors != null && !_context.Sectors.IsExplored(sectorId))
            {
                FormHint = "Note: sector is uncharted — post a Scout bounty first before crawlers can claim this.";
                return;
            }

            CountRewardAcceptance(in preview, out int total, out int accept, out float minAccept);
            if (total > 0 && accept == 0)
            {
                FormHint = Invariant($"Note: reward too low for fair trust (~{(int)Math.Ceiling(minAccept)}g+; 0/{total} find {reward}g fair).");
                return;
            }

            if (_type == BountyType.GatherResource && _context.Sectors != null
                && _context.Sectors.TryGetSector(sectorId, out var sector) && sector.Hazard.IsHazardous)
            {
                if (!AnyCrawlerCanWorkHazard(sector.Hazard))
                    FormHint = "Note: hazardous sector — forge hazard gear or send a guild expedition.";
            }
        }

        public string DiagnoseBounty(in BountyContract bounty, int hunters, int lairIndex)
        {
            if (bounty.Status != BountyStatus.Open) return string.Empty;

            if (bounty.Type == BountyType.Hunt)
            {
                return hunters > 0 ? string.Empty : DiagnoseHuntLair(lairIndex, draftForm: false);
            }

            if (bounty.Type == BountyType.GatherResource && _context.Sectors != null && !_context.Sectors.IsExplored(bounty.TargetSectorId))
            {
                return "Waiting: uncharted sector (post a Scout bounty first)";
            }

            if (bounty.Type == BountyType.GatherResource && _context.Sectors != null
                && _context.Sectors.TryGetSector(bounty.TargetSectorId, out var sector) && sector.Hazard.IsHazardous)
            {
                if (!AnyCrawlerCanWorkHazard(sector.Hazard))
                    return "Unclaimed: hazard needs gear or a guild expedition";
            }

            CountRewardAcceptance(in bounty, out int total, out int accept, out float minAccept);
            if (total > 0 && accept == 0)
            {
                return Invariant($"Low reward: reward too low for trust (fair ~{(int)Math.Ceiling(minAccept)}g)");
            }

            return string.Empty;
        }

        private void CountRewardAcceptance(in BountyContract bounty, out int total, out int accept, out float minAccept)
        {
            total = 0;
            accept = 0;
            minAccept = float.MaxValue;
            var entities = _context.Registry?.ActiveEntities;
            if (entities == null) return;
            var economy = _context.Simulation?.Economy ?? EconomyTuning.Default;
            for (int i = 0; i < entities.Count; i++)
            {
                var agent = entities[i]?.Agent;
                if (agent == null || agent.HasLeft || agent.IsDrifter || agent.IsDowned) continue;
                total++;
                float min = Considerations.BountyMinimum(agent.Personality, economy, bounty);
                if (min < minAccept) minAccept = min;
                if (bounty.RewardGold >= min) accept++;
            }
            if (total == 0) minAccept = 0f;
        }

        private bool AnyCrawlerCanWorkHazard(in Simpiens.Simulation.World.SectorHazard hazard)
        {
            var entities = _context.Registry?.ActiveEntities;
            if (entities == null) return false;
            for (int i = 0; i < entities.Count; i++)
            {
                var agent = entities[i]?.Agent;
                if (agent == null || agent.HasLeft || agent.IsDrifter || agent.IsDowned) continue;
                bool venture = agent.Personality.RiskTolerancePercent >= Vitality.VentureRiskTolerancePercent;
                if (Vitality.WouldEnter(venture, hazard, agent.Inventory)) return true;
            }
            return false;
        }

        private string DiagnoseHuntLair(int lairIndex, bool draftForm)
        {
            var entities = _context.Registry?.ActiveEntities;
            if (entities == null) return string.Empty;

            int armed = 0, boldArmed = 0, braves = 0;
            var creatures = _context.Simulation?.Creatures;
            bool checkBraves = lairIndex >= 0 && creatures != null && lairIndex < creatures.Lairs.Count;
            bool bossAlive = checkBraves && creatures.IsBossAlive(lairIndex);
            int leaderRank = checkBraves ? creatures.LeaderRank(lairIndex) : 0;

            for (int i = 0; i < entities.Count; i++)
            {
                var agent = entities[i]?.Agent;
                if (agent == null || agent.HasLeft || agent.IsDrifter) continue;
                if (!Vitality.IsArmed(agent.Inventory)) continue;
                armed++;
                if (agent.Personality.RiskTolerancePercent < Vitality.VentureRiskTolerancePercent) continue;
                boldArmed++;
                if (checkBraves && Vitality.BravesLair(
                    creatures.Lairs[lairIndex].Definition, bossAlive, agent.Skills, agent.Inventory,
                    agent.Traits, agent.Health, agent.Personality.RiskTolerancePercent, agent.IsDowned, leaderRank,
                    agent.Traits.GrudgeLair == lairIndex && leaderRank > 0))
                {
                    braves++;
                }
            }

            if (armed == 0)
                return draftForm ? "Note: no resident holds a weapon yet (forge blades or bows)." : "No hunters: no resident holds a weapon (forge blades or bows)";
            if (boldArmed == 0)
                return draftForm ? "Note: no bold resident holds a weapon yet." : "No hunters: no bold resident is armed";
            if (checkBraves && braves == 0)
                return draftForm ? "Note: lair looks too tough for solo hunters — consider a guild clear." : "No hunters: lair too tough for solo hunters (send a guild clear)";
            return string.Empty;
        }


        // Which named creatures live in the charted lairs, and at what rank: the hunt's choices change with them (Epic 11, S7.7)
        private static long NamedSignature(Simpiens.Simulation.Creatures.CreatureService creatures, ulong lairs)
        {
            long signature = 0;
            if (creatures == null) return signature;
            var list = creatures.Creatures;
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (!c.IsNamed || !c.IsAlive || c.LairIndex < 0 || c.LairIndex >= 64 || (lairs & (1UL << c.LairIndex)) == 0) continue;
                signature = signature * 31 + c.Id.GetHashCode() * 4 + c.Rank;
            }
            return signature;
        }

        /// <summary>
        /// Fills the sector picker from the loaded map, only when the map, the type or the charted sectors changed,
        /// keeping the current choice while it is still offered.
        /// </summary>
        private void RebuildSectorChoices(bool force = false)
        {
            var zones = _context.Zones.GetAllZones();
            ulong mask = 0UL;
            for (int i = 0; i < zones.Count; i++)
            {
                if (zones[i].IsExplored && zones[i].ZoneId < 64) mask |= 1UL << zones[i].ZoneId;
            }
            // A hunt's choices follow the charted lairs and which hold a creature (K6.3)
            var creatures = _context.Simulation?.Creatures;
            ulong lairs = 0UL;
            if (creatures != null)
            {
                for (int i = 0; i < creatures.Lairs.Count && i < 64; i++) if (creatures.IsCharted(i) && creatures.Lairs[i].Alive > 0) lairs |= 1UL << i;
            }
            long named = NamedSignature(creatures, lairs); // and its named quarries (Epic 11, S7.7)
            if (!force && _type == _choicesType && mask == _choicesMask && zones.Count == _choicesZoneCount && lairs == _choicesLairs && named == _choicesNamed) return;
            _choicesType = _type;
            _choicesMask = mask;
            _choicesZoneCount = zones.Count;
            _choicesLairs = lairs;
            _choicesNamed = named;

            int previous = SelectedSectorIndex >= 0 && SelectedSectorIndex < _sectorIds.Count ? _sectorIds[SelectedSectorIndex] : -1;
            var previousQuarry = SelectedSectorIndex >= 0 && SelectedSectorIndex < _quarries.Count ? _quarries[SelectedSectorIndex] : default;
            _sectorIds.Clear();
            _sectorLabels.Clear();
            _quarries.Clear();
            for (int i = 0; TargetsLairs && creatures != null && i < creatures.Lairs.Count; i++)
            {
                if ((lairs & (1UL << i)) == 0) continue;
                var heart = creatures.Lairs[i].Definition.Position;
                string where = _context.Sectors != null && _context.Zones.TryGetZone(_context.Sectors.GetSectorAt(heart).Id, out var lairZone) ? lairZone.Name : "the floor";
                _sectorIds.Add(i);
                _quarries.Add(default);
                string pack = LairWords.Pack(creatures.Lairs, i); // K10.5d: a boss by its name
                _sectorLabels.Add(Invariant($"{char.ToUpperInvariant(pack[0])}{pack.Substring(1)} of {where}"));
                // Each named creature living there, as a hunt's quarry beside its lair (Epic 11, S7.7, D37)
                var list = creatures.Creatures;
                for (int c = 0; c < list.Count; c++)
                {
                    if (!list[c].IsNamed || !list[c].IsAlive || list[c].LairIndex != i) continue;
                    _sectorIds.Add(i);
                    _quarries.Add(list[c].Id);
                    _sectorLabels.Add(Invariant($"{_context.FriendlyName(list[c].Id, "A named creature")}, of {where}"));
                }
            }
            for (int i = 0; !TargetsLairs && i < zones.Count; i++)
            {
                var zone = zones[i];
                if (zone.IsFacility) continue; // the player's own (BountyRules.TargetCheck.Facility)
                if (_type == BountyType.ScoutSector && zone.IsExplored) continue;
                _sectorIds.Add(zone.ZoneId);
                _quarries.Add(default);
                _sectorLabels.Add(zone.IsExplored || _type == BountyType.ScoutSector ? zone.Name : zone.Name + AwaitsChartSuffix);
            }
            int keep = -1;
            for (int i = 0; previous >= 0 && i < _sectorIds.Count && keep < 0; i++) if (_sectorIds[i] == previous && _quarries[i] == previousQuarry) keep = i;
            SelectedSectorIndex = _sectorIds.Count == 0 ? -1 : keep >= 0 ? keep : 0;
            if (!CanPost && _type == BountyType.ScoutSector) Feedback = new Feedback(AllChartedText, FeedbackTone.Error);
            if (!CanPost && TargetsLairs) Feedback = new Feedback(NoLairText, FeedbackTone.Error);
        }

        /// <summary>Posts the form's contract: checked here first, then queued as a <see cref="PostBountyCommand"/>.</summary>
        public void Post()
        {
            RebuildSectorChoices();
            int choice = SelectedSectorIndex;
            if (choice < 0 || choice >= _sectorIds.Count)
            {
                Feedback = new Feedback(_type == BountyType.ScoutSector && _sectorIds.Count == 0 ? AllChartedText : TargetsLairs ? NoLairText : "Pick a target sector.", FeedbackTone.Error);
                return;
            }
            byte sectorId = TargetsLairs ? (byte)0 : (byte)_sectorIds[choice];
            byte lairIndex = TargetsLairs ? (byte)_sectorIds[choice] : PostBountyCommand.NoLair;
            var quarry = TargetsLairs ? _quarries[choice] : default; // a named creature, if the choice names one (Epic 11, S7.7)

            // The simulation enforces the same rule; checking here gives the player the reason
            var target = TargetsLairs ? BountyRules.TargetCheck.Ok : BountyRules.CheckTarget(_type, sectorId, _context.Sectors);
            if (target != BountyRules.TargetCheck.Ok)
            {
                Feedback = new Feedback(BountyRules.Describe(target, sectorId, _context.Sectors), FeedbackTone.Error);
                return;
            }

            var item = _type == BountyType.GatherResource ? Item : ItemType.None;
            byte quantity = (byte)Clamp(Quantity, MinQuantity, MaxQuantity);
            ushort reward = (ushort)Clamp(Reward, MinReward, MaxReward);
            uint duration = DayClock.Hours(Clamp(Duration, MinDuration, MaxDuration));

            EntityId stallId = default;
            if (_context.TryGetStall(out var stall))
            {
                stallId = stall.StallEntityId;
                if (stall.TreasuryGold < reward)
                {
                    Feedback = new Feedback(Invariant($"Insufficient treasury gold ({stall.TreasuryGold}g available, need {reward}g)."), FeedbackTone.Error);
                    return;
                }
            }

            if (_context.Intervention == null)
            {
                Feedback = new Feedback("No intervention queue available.", FeedbackTone.Error);
                return;
            }
            var command = new PostBountyCommand(0, _type, sectorId, item, quantity, reward, duration, Vec2.Zero, stallId, lairIndex, quarry);
            _context.Intervention.QueueInfluence(InfluenceEvent.CreatePostBounty("Player", command));
            Feedback = new Feedback(Invariant($"Posted {FormatType(_type)} contract for {reward}g reward."), FeedbackTone.Ok);
        }

        public void Cancel(ushort bountyId)
        {
            if (_context.Intervention == null) return;
            _context.Intervention.QueueInfluence(InfluenceEvent.CreateCancelBounty("Player", bountyId));
            Feedback = new Feedback(Invariant($"Dispatched cancellation for contract #{bountyId}."), FeedbackTone.Notice);
        }

        /// <summary>A new session: the old map's choices mean nothing.</summary>
        internal void Reset()
        {
            Feedback = Feedback.None;
            SelectedSectorIndex = -1;
            RebuildSectorChoices(force: true);
        }

        private static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
    }
}
