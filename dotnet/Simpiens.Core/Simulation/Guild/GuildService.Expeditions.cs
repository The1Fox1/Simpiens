using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Groups;
using Simpiens.Cognition.Inventory;
using Simpiens.Diagnostics;
using Simpiens.Intervention;
using Simpiens.Narrative;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.World;
using ZLogger;

namespace Simpiens.Simulation.Guild
{
    /// <summary>
    /// The guild's expeditions (Epic 10 G5, D7–D13). The player sends a party of members to a charted hazard sector; it
    /// musters at the stall, marches, works the sector's nodes, comes back and hands its haul to the stall's stock, and
    /// each member is paid a share. The party is a <see cref="GroupType.TemporaryParty"/> group inside the guild, led by
    /// the patron, with an <see cref="DirectiveType.Expedition"/> directive issued once at dispatch, whose target moves
    /// with the stage. The guild holds its parties in slots (<see cref="GuildParty"/>, Epic 10 Part 2, W5, D60), each
    /// with its own expedition: both may be out, never in the same sector (D66). A party is formed by the player and outlives its trips (D65): its
    /// group is made when it is formed and disbanded when it is emptied. Main thread: the stages are judged every tick
    /// after the intents run, from what the members' states show.
    /// </summary>
    public sealed partial class GuildService
    {
        /// <summary>The guild's party slots (D61): parties 1 and 2.</summary>
        public const int PartySlots = 2;

        private readonly GuildParty[] _parties = { new GuildParty(1), new GuildParty(2) };
        private readonly List<EntityId> _nodes = new List<EntityId>(8);
        private readonly List<EntityId> _readyNodes = new List<EntityId>(8);
        private readonly List<int> _claimOrder = new List<int>(DispatchExpeditionCommand.MaxMembers);

        /// <summary>The guild's parties, in slot order.</summary>
        public IReadOnlyList<GuildParty> Parties => _parties;

        /// <summary>True while a party is out.</summary>
        public bool HasExpedition
        {
            get
            {
                for (int i = 0; i < _parties.Length; i++)
                {
                    if (_parties[i].IsOut) return true;
                }
                return false;
            }
        }

        private readonly List<AgentState> _withParty = new List<AgentState>(DispatchExpeditionCommand.MaxMembers);

        /// <summary>
        /// The captain of <paramref name="party"/> (Epic 11, S5.1, D19): among its members with the party, on its feet, the best
        /// effective Leadership, the lowest id on a tie (<see cref="GuildRules.Captain"/>); null when none is. Main thread.
        /// </summary>
        public AgentState CaptainOf(IGuildHost host, GuildParty party)
        {
            _withParty.Clear();
            var roster = party?.Roster;
            for (int i = 0; roster != null && i < roster.Count; i++)
                if (roster[i].IsWithParty && host.TryGetCrawler(roster[i].CrawlerId, out var crawler)) _withParty.Add(crawler);
            return GuildRules.Captain(_withParty);
        }

        /// <summary>The retreat rule's health line for <paramref name="party"/>, steadied by its captain's Leadership (D19).</summary>
        public float RetreatLine(IGuildHost host, GuildParty party, in ExpeditionTuning tuning)
        {
            var captain = CaptainOf(host, party);
            int level = captain != null ? Simpiens.Simulation.Skills.CrawlerSkills.Level(captain, Simpiens.Simulation.Skills.SkillWork.Lead()) : 0;
            return GuildRules.Steadied(tuning.RetreatHealth(party.Record.Rule), level);
        }

        /// <summary>The party <paramref name="crawlerId"/> is on the roster of, or null.</summary>
        public GuildParty PartyOf(EntityId crawlerId)
        {
            for (int i = 0; i < _parties.Length; i++)
            {
                if (_parties[i].IndexOf(crawlerId) >= 0) return _parties[i];
            }
            return null;
        }

        /// <summary>The party whose group is <paramref name="groupId"/>, or null.</summary>
        public GuildParty PartyByGroup(byte groupId)
        {
            for (int i = 0; groupId != 0 && i < _parties.Length; i++)
            {
                if (_parties[i].GroupId == groupId) return _parties[i];
            }
            return null;
        }

        /// <summary>
        /// <paramref name="crawlerId"/>'s part in an expedition, for cognition (Epic 10 G5.4): the stage, the sector and, at
        /// work, its node. Default when it isn't with a party out.
        /// </summary>
        public Simpiens.Cognition.Contracts.ExpeditionOrder OrderFor(EntityId crawlerId, Simpiens.Simulation.Skills.PartyRole role = Simpiens.Simulation.Skills.PartyRole.None)
        {
            var party = PartyOf(crawlerId);
            if (party == null || !party.IsOut) return default;
            var member = party.Roster[party.IndexOf(crawlerId)];
            if (!member.IsWithParty) return default;
            return new Simpiens.Cognition.Contracts.ExpeditionOrder(party.Record.Stage, party.Record.TargetSectorId, member.NodeId, member.NodePosition,
                party.Record.Kind, party.Record.LairIndex, party.Focus, party.Carrier == crawlerId ? party.Fallen : default, role);
        }

        /// <summary>
        /// A member judged the order and refused it (D8, from cognition's directive evaluation): staying behind takes it off
        /// the party; deserting takes it out of the guild too, keeping its settlement. Main thread.
        /// </summary>
        public void RefuseOrder(IGuildHost host, EntityId crawlerId, bool deserted, uint tick)
        {
            var party = PartyOf(crawlerId);
            if (party == null || !party.IsOut) return;
            int i = party.IndexOf(crawlerId);
            if (!party.Roster[i].IsWithParty) return;
            var member = party.Roster[i];
            member.Status = deserted ? ExpeditionMemberStatus.Deserted : ExpeditionMemberStatus.StayedBehind;
            party.Roster[i] = member;
            LeaveParty(host, party, crawlerId);
            if (deserted)
            {
                Leave(host, crawlerId, tick, Tuning(host));
                if (host.TryGetCrawler(crawlerId, out var crawler))
                {
                    host.ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.GuildQuit, crawlerId, WorldRegistry.PlayerEntityId,
                        host.GetSectorForPosition(crawler.Position), tick, ChronicleIntensity.Dramatic));
                }
            }
            SimLog.Economy.ZLogInformation($"{SimLog.Agent(crawlerId)} {(deserted ? "deserted the guild rather than go" : "stayed behind")}");
        }

        /// <summary>True when <paramref name="crawlerId"/> is with a party out.</summary>
        public bool IsOnExpedition(EntityId crawlerId)
        {
            var party = PartyOf(crawlerId);
            return party != null && party.IsOut && party.Roster[party.IndexOf(crawlerId)].IsWithParty;
        }

        /// <summary>The rule's verdict on forming a party as <paramref name="order"/> says, without acting.</summary>
        public GuildRules.Check CanFormParty(in FormPartyCommand order) => GuildRules.CheckFormParty(this, order);

        /// <summary>
        /// Sets a party's members (D65), in the order given: a member in another party leaves it, one no longer named leaves
        /// this one, and the rest join its group (made now if it has none: a <see cref="GroupType.TemporaryParty"/> inside the
        /// guild, led by the patron), each at its guild allegiance. A party emptied is disbanded. Refused, it changes nothing.
        /// </summary>
        public GuildRules.Check FormParty(IGuildHost host, in FormPartyCommand order, uint tick)
        {
            var check = CanFormParty(order);
            if (check != GuildRules.Check.Ok)
            {
                LogRefusal(host, "Form party", order.Count > 0 ? order[0] : default, check, tick);
                return check;
            }
            var party = _parties[order.PartySlot - 1];

            // Who leaves: this party's members no longer named, and the named members' other parties
            for (int i = party.Roster.Count - 1; i >= 0; i--)
            {
                if (!Names(order, party.Roster[i].CrawlerId)) RemoveFromParty(host, party, party.Roster[i].CrawlerId);
            }
            for (int i = 0; i < order.Count; i++)
            {
                var from = PartyOf(order[i]);
                if (from != null && from != party) RemoveFromParty(host, from, order[i]);
            }

            // Who joins, then the roster in the order given
            var groups = host.Groups;
            var tuning = Tuning(host);
            if (order.Count > 0 && party.GroupId == 0 && groups != null)
            {
                var anchor = host.ActiveStalls.Count > 0 ? host.ActiveStalls[0].Position : Vec2.Zero;
                party.GroupId = groups.CreateGroup(GroupType.TemporaryParty, WorldRegistry.PlayerEntityId, anchor, 100, _groupId);
            }
            for (int i = 0; i < order.Count; i++)
            {
                var id = order[i];
                if (party.IndexOf(id) >= 0) continue;
                JoinParty(host, party, id, tuning);
            }
            party.Roster.Clear();
            for (int i = 0; i < order.Count; i++) party.Roster.Add(new ExpeditionMember(order[i], 0));
            if (party.Roster.Count == 0) DisbandParty(host, party);

            SimLog.Economy.ZLogInformation($"Party {party.Slot} is formed of {order.Count}{(party.GroupId != 0 ? $" (group {party.GroupId})" : string.Empty)}");
            return GuildRules.Check.Ok;
        }

        private static bool Names(in FormPartyCommand order, EntityId crawlerId)
        {
            for (int i = 0; i < order.Count; i++)
            {
                if (order[i] == crawlerId) return true;
            }
            return false;
        }

        /// <summary>The rule's verdict on <paramref name="order"/> now, without acting.</summary>
        public GuildRules.Check CanDispatch(IGuildHost host, in DispatchExpeditionCommand order)
            => GuildRules.CheckDispatch(this, host, order, SectorYield(host, order.TargetSectorId), Tuning(host));

        /// <summary>
        /// Sends a party (D7): its members, each with what it carries of the haul's item noted; the order's directive on
        /// the party's group; the muster. Refused, it changes nothing.
        /// </summary>
        public GuildRules.Check Dispatch(IGuildHost host, in DispatchExpeditionCommand order, uint tick)
        {
            var check = CanDispatch(host, order);
            var party = check == GuildRules.Check.Ok ? _parties[order.PartySlot - 1] : null;
            if (check == GuildRules.Check.Ok && party.GroupId == 0 && host.Groups != null) check = GuildRules.Check.BadParty; // no group to direct
            if (check != GuildRules.Check.Ok)
            {
                LogRefusal(host, "Dispatch", party != null && party.Roster.Count > 0 ? party.Roster[0].CrawlerId : default, check, tick);
                return check;
            }

            bool clear = order.Kind == ExpeditionKind.Clear;
            bool scout = order.Kind == ExpeditionKind.Scout;
            var haul = clear ? ClearHaul(host, order.LairIndex) : scout ? ItemType.None : SectorYield(host, order.TargetSectorId);
            party.Record = new ExpeditionRecord
            {
                DispatchTick = tick,
                StageTick = tick,
                PartyGroupId = party.GroupId,
                TargetSectorId = clear ? (byte)host.GetSectorForPosition(host.Lairs[order.LairIndex].Definition.Position) : order.TargetSectorId,
                HaulItem = haul,
                Goal = scout ? (byte)1 : order.Goal,
                Rule = order.Rule,
                Stage = ExpeditionStage.Muster,
                Draughts = order.Draughts,
                Kind = order.Kind,
                LairIndex = clear ? order.LairIndex : (byte)0,
            };
            party.Focus = party.Fallen = party.Carrier = default;
            for (int i = 0; i < party.Roster.Count; i++)
            {
                var id = party.Roster[i].CrawlerId;
                host.TryGetCrawler(id, out var crawler);
                int carried = crawler?.Inventory != null ? crawler.Inventory.GetItemCount(haul) : 0;
                party.Roster[i] = new ExpeditionMember(id, (ushort)Math.Min(ushort.MaxValue, carried));
            }
            Direct(host, party);

            SimLog.Economy.ZLogInformation($"The guild sent party {party.Slot}, {party.Roster.Count} strong, to sector {order.TargetSectorId} for {order.Goal} {haul} ({order.Rule}, {order.Draughts} draughts each)");
            host.ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.ExpeditionSent, party.Roster[0].CrawlerId, WorldRegistry.PlayerEntityId,
                order.TargetSectorId, tick, ChronicleIntensity.Dramatic, party.Roster.Count));
            return GuildRules.Check.Ok;
        }

        /// <summary>The player calls a party home (D7): before it sets out, the expedition ends; on the way or at work, it turns back.</summary>
        public GuildRules.Check Recall(IGuildHost host, byte partySlot, uint tick)
        {
            var check = GuildRules.CheckRecall(this, partySlot);
            if (check != GuildRules.Check.Ok)
            {
                LogRefusal(host, "Recall", default, check, tick);
                return check;
            }
            var party = _parties[partySlot - 1];
            SimLog.Economy.ZLogInformation($"The player recalled party {party.Slot} ({party.Record.Stage})");
            if (party.Record.Stage == ExpeditionStage.Muster) EndExpedition(host, party, tick);
            else if (party.Record.Stage == ExpeditionStage.March || party.Record.Stage == ExpeditionStage.Work) TurnBack(host, party, tick);
            return GuildRules.Check.Ok;
        }

        public GuildRules.Check CanGiveGear(IGuildHost host, EntityId crawlerId, ItemType item, HazardKind against = HazardKind.None, bool forFighting = false)
            => GuildRules.CheckGiveGear(this, host, crawlerId, item, against, forFighting);

        /// <summary>
        /// The player gives a member <paramref name="item"/> from the stall's stock (D12): the stock falls by one, the member
        /// wears it, no gold moves. The piece it replaces, worn down or replaced by gear better against the trip's hazard
        /// (Epic 10 Part 2, D50), is handed back (<see cref="Simpiens.Simulation.Workshops.Crafting.HandBack"/>): to the shelf
        /// of worn pieces for the forge to mend (D58), or, hazard gear, back into stock while sound.
        /// </summary>
        public GuildRules.Check GiveGear(IGuildHost host, EntityId crawlerId, ItemType item, uint tick, HazardKind against = HazardKind.None, bool forFighting = false)
        {
            var check = CanGiveGear(host, crawlerId, item, against, forFighting);
            if (check != GuildRules.Check.Ok)
            {
                LogRefusal(host, "Give gear", crawlerId, check, tick);
                return check;
            }
            host.TryGetCrawler(crawlerId, out var crawler);
            var equipment = ItemCatalog.Get(item).Equipment;
            var stall = host.ActiveStalls[0];
            WornGear.TryReplacing(crawler.Inventory, item, out var replacing);
            var worn = crawler.Inventory.GetEquipped(replacing);
            var masterpieces = host.Masterpieces;
            if (!worn.IsEmpty)
            {
                crawler.Inventory.Unequip(replacing);
                stall = masterpieces != null ? masterpieces.HandBack(stall, worn) : Simpiens.Simulation.Workshops.Crafting.HandBack(stall, worn); // a masterpiece back on the shelf whole (Epic 11, S8.3)
            }
            // The best grade on the shelf first (Epic 10 Part 2, D57), its life the grade's; a masterpiece first (Epic 11, S8.3, D43)
            stall = stall.TakeBest(item, out byte grade);
            ushort masterpiece = 0;
            var piece = masterpieces != null ? masterpieces.PieceFor(item, grade, (ushort)stall.SellPriceOf(item), out masterpiece)
                : new ItemInstance(item, 1, (ushort)stall.SellPriceOf(item), quality: grade, durability: equipment.DurabilityAt(grade));
            crawler.Inventory.TryEquip(piece);
            if (masterpiece != 0) masterpieces.HandOut(masterpiece, crawlerId);
            host.UpdateStall(stall);
            SimLog.Economy.ZLogInformation($"{SimLog.Agent(crawlerId)} was given {item} from the stall's stock{(worn.IsEmpty ? string.Empty : $" in place of {worn.Type}")}");
            return GuildRules.Check.Ok;
        }

        /// <summary>Moves every party out on (D9, D10), in slot order, every tick after the intents run.</summary>
        public void TickExpedition(IGuildHost host, uint tick)
        {
            for (int i = 0; i < _parties.Length; i++)
            {
                if (_parties[i].IsOut) TickParty(host, _parties[i], tick);
            }
        }

        /// <summary>
        /// Moves <paramref name="party"/>'s expedition on. First who is still with the party: a member who left the guild or
        /// the outpost, or deserted the order (cognition takes it off the party's roster), is gone, and a member downed
        /// after the muster limps home with it and loses trust. Then the stage: the muster waits for every member at the
        /// stall, fed and well, or its time; the march for the first member in the sector; the work for the goal, the
        /// nodes to be spent or the time; the way home for every member at the stall, or its time. On the way out and at
        /// work the retreat rule turns the party back.
        /// </summary>
        private void TickParty(IGuildHost host, GuildParty party, uint tick)
        {
            var tuning = Tuning(host).Expedition;
            var roster = party.Roster;

            int withParty = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                var member = roster[i];
                if (!member.IsWithParty) continue;
                if (!host.TryGetCrawler(member.CrawlerId, out var crawler) || crawler.HasLeft || !IsMember(member.CrawlerId))
                {
                    member.Status = ExpeditionMemberStatus.Left;
                    LeaveParty(host, party, member.CrawlerId);
                }
                else if (!InParty(host, party, member.CrawlerId))
                {
                    member.Status = ExpeditionMemberStatus.Deserted;
                }
                else if (crawler.IsDowned && member.Status == ExpeditionMemberStatus.Going && party.Record.Stage != ExpeditionStage.Muster)
                {
                    member.Status = ExpeditionMemberStatus.Downed;
                    crawler.Memory?.RecordInteraction(WorldRegistry.PlayerEntityId, 0, tuning.DownedTrust, 0, 0, tick);
                    SimLog.Economy.ZLogInformation($"{SimLog.Agent(member.CrawlerId)} was downed on the expedition");
                    host.ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.ExpeditionDowned, member.CrawlerId, WorldRegistry.PlayerEntityId,
                        host.GetSectorForPosition(crawler.Position), tick, ChronicleIntensity.Dramatic));
                }
                roster[i] = member;
                if (member.IsWithParty) withParty++;
            }
            if (withParty == 0)
            {
                if (party.Record.Stage != ExpeditionStage.Muster) party.Record.TurnedBack = true;
                EndExpedition(host, party, tick);
                return;
            }

            uint elapsed = tick - party.Record.StageTick;
            var home = host.ActiveStalls.Count > 0 ? host.ActiveStalls[0].Position : Vec2.Zero;
            if (party.Record.Stage != ExpeditionStage.Muster) ChooseCarrier(host, party);
            switch (party.Record.Stage)
            {
                case ExpeditionStage.Muster:
                    Provision(host, party, home, tuning);
                    if (AllWithParty(host, party, PartyTest.Mustered, home, tuning)) SetStage(host, party, ExpeditionStage.March, tick);
                    else if (elapsed >= tuning.MusterTicks)
                    {
                        // Whoever isn't there, fed and well, stays behind; the rest set out
                        for (int i = 0; i < roster.Count; i++)
                        {
                            var member = roster[i];
                            if (!member.IsWithParty || (host.TryGetCrawler(member.CrawlerId, out var c) && Mustered(c, home, tuning))) continue;
                            member.Status = ExpeditionMemberStatus.StayedBehind;
                            roster[i] = member;
                            LeaveParty(host, party, member.CrawlerId);
                            SimLog.Economy.ZLogInformation($"{SimLog.Agent(member.CrawlerId)} stayed behind: not at the muster, fed and well");
                        }
                        if (party.CountWithParty() == 0) EndExpedition(host, party, tick);
                        else SetStage(host, party, ExpeditionStage.March, tick);
                    }
                    break;

                case ExpeditionStage.March:
                    // The work starts when the first member reaches the sector, so nobody waits in danger for the rest; a clear's
                    // fight when the first reaches the lair's reach (Epic 10 Part 3, K7.1)
                    if (ShouldTurnBack(host, party, tuning)) TurnBack(host, party, tick);
                    else if (party.Record.IsClear ? AnyInLairReach(host, party) : AnyInSector(host, party))
                        SetStage(host, party, party.Record.IsClear ? ExpeditionStage.Fight : ExpeditionStage.Work, tick);
                    else if (elapsed >= tuning.MarchTicks) TurnBack(host, party, tick);
                    break;

                case ExpeditionStage.Fight:
                    // The lair emptied, the party goes home as ordered; short of it, the clear's retreat rule turns it back (K7.2b)
                    if (LairIsEmpty(host, party))
                    {
                        party.Record.Cleared = true;
                        SetStage(host, party, ExpeditionStage.Return, tick);
                    }
                    else if (ShouldTurnBackFromFight(host, party, tuning)) TurnBack(host, party, tick);
                    else if (elapsed >= tuning.WorkTicks) SetStage(host, party, ExpeditionStage.Return, tick);
                    else ChooseFocus(host, party);
                    break;

                case ExpeditionStage.Work:
                    if (party.Record.IsScout)
                    {
                        // A guild Scout order surveys the sector faster with higher Scouting skill (Epic 12, D2.3, Q6)
                        float bestScale = 1f;
                        for (int i = 0; i < roster.Count; i++)
                        {
                            if (!roster[i].IsWithParty || !host.TryGetCrawler(roster[i].CrawlerId, out var c)) continue;
                            float s = Simpiens.Simulation.Skills.CrawlerSkills.ScoutSurveyDurationScale(c);
                            if (s < bestScale) bestScale = s;
                        }
                        float baseSeconds = (host.Economy ?? EconomyTuning.Default).Day.Actions.SurveySeconds;
                        uint surveyTicks = (uint)Math.Max(20f, baseSeconds * 10f * bestScale);
                        if (ShouldTurnBack(host, party, tuning)) TurnBack(host, party, tick);
                        else if (elapsed >= surveyTicks)
                        {
                            party.Record.Cleared = true;
                            SetStage(host, party, ExpeditionStage.Return, tick);
                        }
                    }
                    // The goal met or the nodes spent, the party goes home as ordered; short of them, the retreat rule turns it back
                    else if (party.Gathered(host) >= party.Record.Goal || !FindReadyNodes(host, party)) SetStage(host, party, ExpeditionStage.Return, tick);
                    else if (ShouldTurnBack(host, party, tuning)) TurnBack(host, party, tick);
                    else if (elapsed >= tuning.WorkTicks) SetStage(host, party, ExpeditionStage.Return, tick);
                    break;

                case ExpeditionStage.Return:
                    if (AllWithParty(host, party, PartyTest.Home, home, tuning) || elapsed >= tuning.ReturnTicks)
                    {
                        SetStage(host, party, ExpeditionStage.Deliver, tick);
                        Deliver(host, party, tick, home, tuning);
                    }
                    break;
            }
        }

        /// <summary>
        /// The haul (D13): every member with the party at the stall hands over what it gathered of the haul's item, into
        /// the stall's stock without a sale, which closes its cycle. The members with the party split the share of its
        /// caravan value, paid from the stall as transfers (each in full or not at all, as wages), and with a haul each
        /// gains trust and allegiance. Then the expedition ends.
        /// </summary>
        private void Deliver(IGuildHost host, GuildParty party, uint tick, Vec2 home, in ExpeditionTuning tuning)
        {
            var roster = party.Roster;
            var item = party.Record.HaulItem;
            int haul = 0;
            if (!party.Record.IsScout && item != ItemType.None)
            {
                for (int i = 0; i < roster.Count; i++)
                {
                    var member = roster[i];
                    if (!member.IsWithParty || !host.TryGetCrawler(member.CrawlerId, out var crawler) || crawler.Inventory == null) continue;
                    if (Vec2.Distance(crawler.Position, home) > tuning.MusterRadius) continue; // not home: it keeps what it carries
                    int gathered = crawler.Inventory.GetItemCount(item) - member.CarriedAtDispatch;
                    if (gathered <= 0 || !crawler.Inventory.TryRemoveItem(item, gathered)) continue;
                    haul += gathered;
                    crawler.Activity.RecordGuildDelivery(tick);
                }
            }

            if (host.ActiveStalls.Count > 0 && !party.Record.IsScout && item != ItemType.None)
            {
                var stall = host.ActiveStalls[0];
                if (haul > 0) stall = stall.WithStock(item, (ushort)Math.Min(ushort.MaxValue, stall.StockOf(item) + haul));

                // The shares: what the caravan pays for the haul, times the members' share, split evenly; the remainder goes
                // one gold each to the first members sent
                var economy = host.Economy ?? EconomyTuning.Default;
                var terms = economy.Supply.Terms(item);
                uint value = terms.Role == CaravanRole.Exports ? terms.Price : stall.BuyPriceOf(item);
                uint pool = (uint)haul * value * tuning.SharePercent / 100u;
                int payees = party.CountWithParty();
                if (pool > 0 && payees > 0)
                {
                    uint each = pool / (uint)payees, remainder = pool % (uint)payees;
                    for (int i = 0; i < roster.Count; i++)
                    {
                        var member = roster[i];
                        if (!member.IsWithParty || !host.TryGetCrawler(member.CrawlerId, out var crawler) || crawler.Inventory == null) continue;
                        uint share = each + (remainder > 0 ? 1u : 0u);
                        if (remainder > 0) remainder--;
                        bool paid = host.EconomyLedger != null
                            ? host.EconomyLedger.TryPayFromStall(stall.StallEntityId, ref stall, crawler.Inventory, share, StallPayment.GuildShare)
                            : PayDirect(ref stall, crawler, share);
                        if (!paid) SimLog.Economy.ZLogWarning($"{SimLog.Agent(member.CrawlerId)}'s {share}g share went unpaid (the treasury holds {stall.TreasuryGold}g)");
                        else if (share > 0)
                        {
                            crawler.Think(Simpiens.Simulation.Life.Thought.AGoodPayday, tick); // an expedition's share (Epic LIFE-1, L1.2)
                            crawler.NoteWindfall(share, tick, (host.Economy ?? EconomyTuning.Default).ComfortablePurse); // a windfall (plan 3's R.5, D33)
                        }
                    }
                }
                host.UpdateStall(stall);
            }

            if (party.Record.IsScout && party.Record.Cleared)
            {
                // Chart the surveyed sector & reveal any lairs inside it, and practise Scouting for every returning member
                var reporter = party.FirstWithParty();
                host.ChartSector(party.Record.TargetSectorId, reporter);
                for (int i = 0; i < roster.Count; i++)
                {
                    if (!roster[i].IsWithParty || !host.TryGetCrawler(roster[i].CrawlerId, out var crawler)) continue;
                    host.Practise(crawler, Simpiens.Simulation.Skills.SkillWork.Scout(), Simpiens.Simulation.Skills.SkillRules.ScoutPractice,
                        Simpiens.Simulation.Skills.PracticeSource.WorkAt(Simpiens.Simulation.Skills.SkillRules.GatherChallenge));
                }
            }

            for (int i = 0; i < roster.Count && (haul > 0 || party.Record.Cleared); i++) // a cleared lair or scout survey is a haul (Epic 10 Part 3, D43; Epic 12, D2.3)
            {
                var member = roster[i];
                if (!member.IsWithParty || !host.TryGetCrawler(member.CrawlerId, out var crawler)) continue;
                crawler.Memory?.RecordInteraction(WorldRegistry.PlayerEntityId, 0, tuning.ReturnedTrust, 0, 0, tick);
                host.Groups?.UpdateAllegiance(member.CrawlerId, _groupId, tuning.ReturnedAllegiance);
                if (party.Record.Cleared) crawler.AddDeed(Simpiens.Simulation.Skills.Deed.ClearWon); // home from a won clear: a deed (Epic 11, S0.5)
            }

            // The captain led them home (Epic 11, S5.1, D19): Leadership for each mate brought home, at the trip's challenge
            var captain = CaptainOf(host, party);
            int lesson = GuildRules.LeadLesson(party.CountWithParty());
            if (captain != null && lesson > 0)
                host.Practise(captain, Simpiens.Simulation.Skills.SkillWork.Lead(), lesson, Simpiens.Simulation.Skills.PracticeSource.WorkAt(TripChallenge(host, party)));

            SimLog.Economy.ZLogInformation($"Party {party.Slot} came back with {haul} {item}{(party.Record.TurnedBack ? " (turned back)" : "")}");
            host.ChronicleService?.RecordEvent(new ChronicleEvent(party.Record.TurnedBack && haul == 0 ? ChronicleEventType.ExpeditionTurnedBack : ChronicleEventType.ExpeditionReturned,
                party.FirstWithParty(), WorldRegistry.PlayerEntityId, party.Record.TargetSectorId, tick, ChronicleIntensity.Dramatic, haul));
            EndExpedition(host, party, tick);
        }

        /// <summary>A trip's challenge to its captain (D19): a clear's, its lair's kind's; a gathering's, <see cref="Simpiens.Simulation.Skills.SkillRules.GatherChallenge"/>.</summary>
        public static int TripChallenge(IGuildHost host, GuildParty party)
        {
            if (party.Record.Kind == ExpeditionKind.Clear && host.Lairs != null && party.Record.LairIndex < host.Lairs.Count)
                return Simpiens.Simulation.Creatures.CreatureCatalog.Get(host.Lairs[party.Record.LairIndex].Definition.Kind)?.Challenge ?? Simpiens.Simulation.Skills.SkillRules.GatherChallenge;
            return Simpiens.Simulation.Skills.SkillRules.GatherChallenge;
        }

        /// <summary>
        /// At the muster the guild gives each member at the stall what the trip needs from the stall's stock: its rations
        /// (G5: members can't fund a trip themselves, and eat on the way), and the order's draughts (Epic 10 Part 2, W2,
        /// D44), up to what it carries already. No gold moves (D12).
        /// </summary>
        private void Provision(IGuildHost host, GuildParty party, Vec2 home, in ExpeditionTuning tuning)
        {
            if (host.ActiveStalls.Count == 0) return;
            var stall = host.ActiveStalls[0];
            bool changed = Give(host, party, ref stall, home, tuning, ItemCategory.Food, tuning.Rations);
            if (party.Record.Draughts > 0) changed |= Give(host, party, ref stall, home, tuning, ItemCategory.Medicine, party.Record.Draughts);
            if (changed) host.UpdateStall(stall);
        }

        /// <summary>Tops each member at the muster up to <paramref name="count"/> of the first <paramref name="group"/> the stall sells and holds.</summary>
        private static bool Give(IGuildHost host, GuildParty party, ref TradeStallData stall, Vec2 home, in ExpeditionTuning tuning, ItemCategory group, int count)
        {
            var item = ItemType.None;
            var members = ItemCatalog.InCategory(group);
            for (int i = 0; i < members.Count && item == ItemType.None; i++)
            {
                if (stall.SellStockOf(members[i]) > 0) item = members[i];
            }
            if (item == ItemType.None) return false;

            bool changed = false;
            var roster = party.Roster;
            for (int i = 0; i < roster.Count; i++)
            {
                var member = roster[i];
                if (!member.IsWithParty || !host.TryGetCrawler(member.CrawlerId, out var crawler) || crawler.Inventory == null) continue;
                if (Vec2.Distance(crawler.Position, home) > tuning.MusterRadius) continue;
                int given = Math.Min(count - crawler.Inventory.GetItemCount(item), stall.SellStockOf(item));
                if (given <= 0 || !crawler.Inventory.TryAddItem(new ItemInstance(item, (ushort)given, (ushort)stall.SellPriceOf(item)), out _)) continue;
                stall = stall.WithStock(item, (ushort)(stall.StockOf(item) - given));
                changed = true;
                SimLog.Economy.ZLogInformation($"{SimLog.Agent(member.CrawlerId)} was given {given} {item} from the stall's stock for the trip");
            }
            return changed;
        }

        private static bool PayDirect(ref TradeStallData stall, AgentState crawler, uint amount)
        {
            if (stall.TreasuryGold < amount) return false;
            stall = stall.WithTreasury(stall.TreasuryGold - amount);
            crawler.Inventory.AddGold((int)amount);
            return true;
        }

        /// <summary>
        /// The expedition ends (D65): the directive is cleared and the party stays formed. A member who stayed behind rejoins
        /// its group; one who deserted, or left the guild or the outpost, is off the roster; every part is reset. A party
        /// left with nobody is disbanded.
        /// </summary>
        private void EndExpedition(IGuildHost host, GuildParty party, uint tick)
        {
            var groups = host.Groups;
            if (groups != null && party.GroupId != 0) groups.ClearDirective(party.GroupId);
            var tuning = Tuning(host);
            var roster = party.Roster;
            for (int i = roster.Count - 1; i >= 0; i--)
            {
                var member = roster[i];
                bool stays = member.Status != ExpeditionMemberStatus.Deserted && member.Status != ExpeditionMemberStatus.Left && IsMember(member.CrawlerId)
                    && host.TryGetCrawler(member.CrawlerId, out var crawler) && !crawler.HasLeft;
                if (!stays)
                {
                    roster.RemoveAt(i);
                    continue;
                }
                if (member.Status == ExpeditionMemberStatus.StayedBehind) JoinParty(host, party, member.CrawlerId, tuning);
                roster[i] = new ExpeditionMember(member.CrawlerId, 0);
            }
            SimLog.Economy.ZLogInformation($"Party {party.Slot}'s expedition ended at t{tick} ({party.Record.Stage}, {(party.Record.TurnedBack ? "turned back" : "as ordered")})");
            party.Record = default;
            if (roster.Count == 0) DisbandParty(host, party);
        }

        /// <summary>A member joins <paramref name="party"/>'s group at its guild allegiance; its copy of its memberships follows.</summary>
        private void JoinParty(IGuildHost host, GuildParty party, EntityId crawlerId, in GuildTuning tuning)
        {
            var groups = host.Groups;
            if (groups == null || party.GroupId == 0) return;
            byte allegiance = groups.TryGetMembership(crawlerId, _groupId, out var guild) ? guild.Allegiance : tuning.InitialAllegiance;
            groups.AddMember(party.GroupId, crawlerId, RoleRank.Follower, allegiance);
            if (host.TryGetCrawler(crawlerId, out var crawler)) crawler.Memberships = groups.GetMemberships(crawlerId);
        }

        /// <summary>A member leaves a party that is home: off its roster and out of its group; a party emptied is disbanded.</summary>
        private void RemoveFromParty(IGuildHost host, GuildParty party, EntityId crawlerId)
        {
            int i = party.IndexOf(crawlerId);
            if (i < 0) return;
            party.Roster.RemoveAt(i);
            if (party.GroupId != 0) LeaveParty(host, party, crawlerId);
            if (party.Roster.Count == 0 && !party.IsOut) DisbandParty(host, party);
        }

        /// <summary>The party's group is disbanded and its slot freed.</summary>
        private static void DisbandParty(IGuildHost host, GuildParty party)
        {
            if (host.Groups != null && party.GroupId != 0) host.Groups.DisbandGroup(party.GroupId);
            party.Clear();
        }

        private void TurnBack(IGuildHost host, GuildParty party, uint tick)
        {
            party.Record.TurnedBack = true;
            SimLog.Economy.ZLogInformation($"Party {party.Slot} turned back from sector {party.Record.TargetSectorId} ({party.Record.Stage})");
            host.ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.ExpeditionTurnedBack, party.FirstWithParty(), WorldRegistry.PlayerEntityId,
                party.Record.TargetSectorId, tick, ChronicleIntensity.Notable));
            SetStage(host, party, ExpeditionStage.Return, tick);
        }

        private void SetStage(IGuildHost host, GuildParty party, ExpeditionStage stage, uint tick)
        {
            party.Record.Stage = stage;
            party.Record.StageTick = tick;
            if (stage == ExpeditionStage.Work && !party.Record.IsScout) ClaimNodes(host, party);
            Direct(host, party);
        }

        /// <summary>
        /// The party's directive, aimed at the stage's place (the stall, the sector, or a clear's lair) and issued afresh at each
        /// stage, so every member judges it again by compliance, as an artisan judges each block of its shift: a member who
        /// no longer complies stays behind or deserts, by the path dispatch uses (the producer, 2026-11-24: "Crawlers can
        /// absolutely disobey orders"; Epic LIFE-1 plan 2's O.2, D25, amending Epic 10's D8, which judged it once at dispatch).
        /// </summary>
        private static void Direct(IGuildHost host, GuildParty party)
        {
            var groups = host.Groups;
            if (groups == null || !party.IsOut) return;
            var target = host.ActiveStalls.Count > 0 ? host.ActiveStalls[0].Position : Vec2.Zero;
            var lairs = host.Lairs;
            if (party.Record.IsClear && (party.Record.Stage == ExpeditionStage.March || party.Record.Stage == ExpeditionStage.Fight) && lairs != null && party.Record.LairIndex < lairs.Count)
            {
                target = lairs[party.Record.LairIndex].Definition.Position; // a clear's: the lair's heart (K7.1)
            }
            else if ((party.Record.Stage == ExpeditionStage.March || party.Record.Stage == ExpeditionStage.Work) && host.TryGetSector(party.Record.TargetSectorId, out var sector))
            {
                target = sector.TargetPoint;
            }
            groups.SetDirective(party.GroupId, new GroupDirective(DirectiveType.Expedition, party.GroupId, WorldRegistry.PlayerEntityId,
                target, default, party.Record.StageTick, uint.MaxValue, Tuning(host).Expedition.MusterRadius));
        }

        /// <summary>Each member with the party takes a ready node of the haul's item, in member id order, sharing when there are fewer nodes than members.</summary>
        private void ClaimNodes(IGuildHost host, GuildParty party)
        {
            if (!FindReadyNodes(host, party)) return;
            var roster = party.Roster;
            _claimOrder.Clear();
            for (int i = 0; i < roster.Count; i++)
            {
                if (roster[i].IsWithParty) _claimOrder.Add(i);
            }
            // In member id order (an insertion sort: four at most, and no delegate)
            for (int k = 1; k < _claimOrder.Count; k++)
            {
                int index = _claimOrder[k], j = k - 1;
                while (j >= 0 && roster[_claimOrder[j]].CrawlerId.CompareTo(roster[index].CrawlerId) > 0)
                {
                    _claimOrder[j + 1] = _claimOrder[j];
                    j--;
                }
                _claimOrder[j + 1] = index;
            }
            for (int k = 0; k < _claimOrder.Count; k++)
            {
                var member = roster[_claimOrder[k]];
                member.NodeId = _readyNodes[k % _readyNodes.Count];
                host.TryGetNodePosition(member.NodeId, out member.NodePosition);
                roster[_claimOrder[k]] = member;
            }
        }

        /// <summary>Fills the target sector's ready nodes of the haul's item, by id; true when there is one.</summary>
        private bool FindReadyNodes(IGuildHost host, GuildParty party)
        {
            _readyNodes.Clear();
            host.NodesIn(party.Record.TargetSectorId, _nodes);
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (host.TryGetResource(_nodes[i], out var node) && !node.IsDormant && node.RemainingYield > 0 && node.YieldItem == party.Record.HaulItem) _readyNodes.Add(_nodes[i]);
            }
            return _readyNodes.Count > 0;
        }

        /// <summary>What the target sector's nodes yield (its first node's, by id), or None.</summary>
        private ItemType SectorYield(IGuildHost host, byte sectorId)
        {
            host.NodesIn(sectorId, _nodes);
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (host.TryGetResource(_nodes[i], out var node)) return node.YieldItem;
            }
            return ItemType.None;
        }

        /// <summary>
        /// The retreat rule (D10): a member downed, or below the rule's health. A member still carrying medicine (a draught,
        /// Epic 10 Part 2, W2, D43) doesn't count: it drinks at the treat line instead of turning the party back, so what the
        /// party carries is how long it keeps working.
        /// </summary>
        private bool ShouldTurnBack(IGuildHost host, GuildParty party, in ExpeditionTuning tuning)
        {
            float floor = RetreatLine(host, party, tuning); // steadied by its captain (Epic 11, S5.1, D19)
            var roster = party.Roster;
            for (int i = 0; i < roster.Count; i++)
            {
                var member = roster[i];
                if (member.Status == ExpeditionMemberStatus.Downed) return true;
                if (member.IsWithParty && host.TryGetCrawler(member.CrawlerId, out var crawler) && crawler.Health < floor
                    && !crawler.Inventory.HasAny(ItemCategory.Medicine)) return true;
            }
            return false;
        }

        // A clear (Epic 10 Part 3, K7.1, K7.2)

        /// <summary>What a clear brings back: the lair's kind's material, the first item of its loot table (hide, chitin).</summary>
        private static ItemType ClearHaul(IGuildHost host, byte lairIndex)
        {
            var lairs = host.Lairs;
            if (lairs == null || lairIndex >= lairs.Count) return ItemType.None;
            var kind = Simpiens.Simulation.Creatures.CreatureCatalog.Get(lairs[lairIndex].Definition.Kind);
            if (kind == null || !Simpiens.Simulation.Creatures.CreatureLoot.Tables.TryGet(kind.LootTableId, out var table)) return ItemType.None;
            for (int i = 0; i < table.EntryCount; i++)
            {
                var entry = table.GetEntry(i);
                if (entry.Kind == LootEntryKind.Item) return entry.Item;
            }
            return ItemType.None;
        }

        private static bool LairIsEmpty(IGuildHost host, GuildParty party)
        {
            var lairs = host.Lairs;
            return lairs == null || party.Record.LairIndex >= lairs.Count || lairs[party.Record.LairIndex].Alive == 0;
        }

        private static bool AnyInLairReach(IGuildHost host, GuildParty party)
        {
            var lairs = host.Lairs;
            if (lairs == null || party.Record.LairIndex >= lairs.Count) return false;
            var lair = lairs[party.Record.LairIndex].Definition;
            var roster = party.Roster;
            for (int i = 0; i < roster.Count; i++)
            {
                if (roster[i].IsWithParty && host.TryGetCrawler(roster[i].CrawlerId, out var crawler) && Simpiens.Simulation.Creatures.LairReach.Holds(lair, crawler.Position)) return true;
            }
            return false;
        }

        /// <summary>
        /// Focus fire (K7.2a, Q8): the party fights one creature at a time, the leader's choice: a named creature first, the
        /// highest rank (Epic 11, S7.4, D34); then the lair's living creature nearest its captain (Epic 11, S5.4, D22; the first
        /// member with the party until then), then the weakest, then the lowest id. Kept while it lives.
        /// </summary>
        private void ChooseFocus(IGuildHost host, GuildParty party)
        {
            if (party.Focus != default && host.TryGetCreature(party.Focus, out var held) && held.IsAlive) return;
            party.Focus = default;
            var lairs = host.Lairs;
            var leader = CaptainOf(host, party);
            if (lairs == null || party.Record.LairIndex >= lairs.Count || leader == null) return;
            var lair = lairs[party.Record.LairIndex];
            float bestDistance = float.MaxValue, bestHealth = float.MaxValue;
            int bestRank = 0;
            for (int slot = 0; slot < lair.Pack; slot++)
            {
                var id = lair.MemberIn(slot);
                if (id == default || !host.TryGetCreature(id, out var c) || !c.IsAlive) continue;
                if (c.Rank < bestRank) continue; // the named first (S7.4)
                float d = (c.Position - leader.Position).SqrMagnitude;
                bool better = c.Rank > bestRank || d < bestDistance || (d == bestDistance && (c.Health < bestHealth || (c.Health == bestHealth && c.Id.CompareTo(party.Focus) < 0)));
                if (!better) continue;
                bestRank = c.Rank;
                bestDistance = d;
                bestHealth = c.Health;
                party.Focus = c.Id;
            }
        }

        /// <summary>
        /// Rescue under orders (K7.2c, D42): one fallen member at a time (the first in the roster collapsed in danger), carried
        /// out by the mate the guild sends: with the party, on its feet and carrying nobody, a Carrier by calling first (Epic 11,
        /// S5.4, D22), then the most health, then the nearest, then the lowest id. The rest hold the line. Kept until the fallen is out of danger, up or gone, or its
        /// carrier falls or leaves; then the next.
        /// </summary>
        private static void ChooseCarrier(IGuildHost host, GuildParty party)
        {
            var roster = party.Roster;
            if (party.Fallen != default)
            {
                int carrierAt = party.IndexOf(party.Carrier);
                if (host.TryGetCrawler(party.Fallen, out var held) && !held.HasLeft && held.IsCollapsed
                    && carrierAt >= 0 && roster[carrierAt].IsWithParty && host.TryGetCrawler(party.Carrier, out var bearer) && !bearer.HasLeft && !bearer.IsDowned) return;
                party.Fallen = party.Carrier = default;
            }
            AgentState fallen = null;
            for (int i = 0; i < roster.Count && fallen == null; i++)
            {
                if (roster[i].IsWithParty && host.TryGetCrawler(roster[i].CrawlerId, out var f) && !f.HasLeft && f.IsCollapsed) fallen = f;
            }
            if (fallen == null) return;
            AgentState best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < roster.Count; i++)
            {
                if (!roster[i].IsWithParty || !host.TryGetCrawler(roster[i].CrawlerId, out var c) || c.HasLeft || c.IsDowned || c.Carrying != default) continue;
                float d = (c.Position - fallen.Position).SqrMagnitude;
                bool better = GuildRules.CarriesBefore(c, d, best, bestDistance);
                if (!better) continue;
                best = c;
                bestDistance = d;
            }
            if (best == null) return;
            party.Fallen = fallen.AgentId;
            party.Carrier = best.AgentId;
        }

        /// <summary>
        /// A clear's retreat rule (K7.2b, Q8): half its members down, or the health of those with the party, on average, past
        /// the rule's line. A downed member alone doesn't turn a fighting party back, as it does a gathering one: its mates
        /// carry it out (K7.2c). A member on its feet still carrying a draught isn't in the average (Epic 10 Part 3, K10.6, D69,
        /// as a gathering's D43): it drinks in the fight below the treat line instead, so what the party carries is how long it
        /// fights.
        /// </summary>
        private bool ShouldTurnBackFromFight(IGuildHost host, GuildParty party, in ExpeditionTuning tuning)
        {
            float floor = RetreatLine(host, party, tuning); // steadied by its captain (Epic 11, S5.1, D19)
            var roster = party.Roster;
            int with = 0, down = 0, judged = 0;
            float health = 0f;
            for (int i = 0; i < roster.Count; i++)
            {
                var member = roster[i];
                if (!member.IsWithParty || !host.TryGetCrawler(member.CrawlerId, out var crawler)) continue;
                with++;
                bool downed = member.Status == ExpeditionMemberStatus.Downed || crawler.IsDowned;
                if (downed) down++;
                if (!downed && HoldsDraught(crawler)) continue;
                judged++;
                health += crawler.Health;
            }
            return with == 0 || down * 2 >= with || (judged > 0 && health / judged < floor);
        }

        /// <summary>True when <paramref name="crawler"/> carries a made medicine, the kind it drinks in a fight (D69).</summary>
        private static bool HoldsDraught(AgentState crawler)
        {
            if (crawler.Inventory == null) return false;
            var medicines = ItemCatalog.InCategory(ItemCategory.Medicine);
            for (int i = 0; i < medicines.Count; i++)
                if (!medicines[i].IsSalvage() && crawler.Inventory.HasItem(medicines[i])) return true;
            return false;
        }

        /// <summary>At the stall, fed (below the muster's hunger, or carrying the trip's rations to eat on the way) and well.</summary>
        private static bool Mustered(AgentState crawler, Vec2 home, in ExpeditionTuning tuning) =>
            Vec2.Distance(crawler.Position, home) <= tuning.MusterRadius
            && (crawler.Hunger < tuning.MusterHunger || crawler.Inventory.CountOf(ItemCategory.Food) >= tuning.Rations)
            && crawler.Health >= tuning.MusterHealth && !crawler.IsDowned;

        private enum PartyTest : byte { Mustered, Home }

        private static bool AnyInSector(IGuildHost host, GuildParty party)
        {
            var roster = party.Roster;
            for (int i = 0; i < roster.Count; i++)
            {
                if (roster[i].IsWithParty && host.TryGetCrawler(roster[i].CrawlerId, out var crawler)
                    && host.GetSectorForPosition(crawler.Position) == party.Record.TargetSectorId) return true;
            }
            return false;
        }

        /// <summary>True when every member with the party passes <paramref name="test"/>: at the muster, or home at the stall.</summary>
        private static bool AllWithParty(IGuildHost host, GuildParty party, PartyTest test, Vec2 home, in ExpeditionTuning tuning)
        {
            var roster = party.Roster;
            for (int i = 0; i < roster.Count; i++)
            {
                var member = roster[i];
                if (!member.IsWithParty) continue;
                if (!host.TryGetCrawler(member.CrawlerId, out var crawler)) return false;
                bool passes = test switch
                {
                    PartyTest.Mustered => Mustered(crawler, home, tuning),
                    // A downed member limps to the bunks (D10), not the stall: the way home doesn't wait for it
                    _ => member.Status == ExpeditionMemberStatus.Downed || Vec2.Distance(crawler.Position, home) <= tuning.MusterRadius,
                };
                if (!passes) return false;
            }
            return true;
        }

        private static bool InParty(IGuildHost host, GuildParty party, EntityId crawlerId) =>
            host.Groups == null || host.Groups.TryGetMembership(crawlerId, party.GroupId, out _);

        private static void LeaveParty(IGuildHost host, GuildParty party, EntityId crawlerId)
        {
            var groups = host.Groups;
            if (groups == null) return;
            groups.RemoveMember(party.GroupId, crawlerId);
            if (host.TryGetCrawler(crawlerId, out var crawler)) crawler.Memberships = groups.GetMemberships(crawlerId);
        }

        private void ResetParties()
        {
            for (int i = 0; i < _parties.Length; i++) _parties[i].Clear();
        }
    }
}
