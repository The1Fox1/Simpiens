using Simpiens.Cognition;
using Simpiens.Cognition.Planning;
using Simpiens.Intervention;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.World;

namespace Simpiens.Simulation.Guild
{
    /// <summary>
    /// Who may sign on with the guild, and on what terms (Epic 10 G4, D2). The simulation enforces it when a command is
    /// applied; the dossier uses the same rule to explain a refusal before the player sends one, as the bounty board uses
    /// <see cref="BountyRules"/>. A future multiplayer server refuses the same commands.
    /// </summary>
    public static class GuildRules
    {
        public enum Check : byte
        {
            Ok = 0,
            /// <summary>No crawler with that id in the session.</summary>
            NoCrawler = 1,
            /// <summary>Drifters pass through; they don't sign on (Q7).</summary>
            Drifter = 2,
            Downed = 3,
            AlreadyMember = 4,
            /// <summary>Trust or warmth toward the player below the threshold (Q5).</summary>
            NotYetTrusted = 5,
            GuildFull = 6,
            /// <summary>It quit or was dismissed too recently.</summary>
            CoolingDown = 7,
            /// <summary>The wage is below the crawler's reservation wage.</summary>
            WageTooLow = 8,
            /// <summary>No stall to pay the fee from.</summary>
            NoStall = 9,
            /// <summary>The stall's treasury can't pay the signing fee.</summary>
            CannotPayFee = 10,
            NotMember = 11,
            /// <summary>A wage of 0, or above the most a wage may be.</summary>
            WageOutOfRange = 12,

            // Expeditions (Epic 10 G5)
            /// <summary>That party isn't out to recall.</summary>
            NoExpedition = 13,
            /// <summary>That party is already out: a party has one expedition at a time (D7; per party since Epic 10 Part 2, D66).</summary>
            ExpeditionOut = 14,
            /// <summary>Not one to four distinct members of the guild (to form a party), or a party none of them downed (to send it).</summary>
            BadParty = 15,
            /// <summary>Not a charted hazard sector with nodes to work.</summary>
            BadTarget = 16,
            /// <summary>A goal of 0, or above the most an order may ask.</summary>
            BadGoal = 17,
            /// <summary>The item isn't something worn.</summary>
            NotGear = 18,
            /// <summary>The stall has none of it to give.</summary>
            OutOfStock = 19,
            /// <summary>The member already wears something in that slot, with more than half its life left.</summary>
            AlreadyWearing = 20,

            // Workshops (Epic 10 Part 2)
            /// <summary>It works a station: one role at a time (Q4).</summary>
            WorksAStation = 21,

            // The guildhall's parties (Epic 10 Part 2, W5, D65)
            /// <summary>No party with that slot.</summary>
            BadSlot = 22,
            /// <summary>The party, or a member's party, is out: its members change once it is home.</summary>
            PartyOut = 23,
            /// <summary>Another party is out to that sector: one party to a sector (D66).</summary>
            SectorTaken = 24
        }

        /// <summary>The least wage per caravan visit a crawler of <paramref name="crawler"/>'s greed signs for: the reservation wage times its greed factor.</summary>
        public static ushort ReservationWage(AgentState crawler, in GuildTuning tuning)
        {
            float wage = tuning.ReservationWage * Considerations.TraitFactor(crawler.Personality.Greed, Considerations.GreedOnPrice);
            return (ushort)SimMath.Clamp(SimMath.RoundToInt(wage), 1, ushort.MaxValue);
        }

        /// <summary>
        /// What <paramref name="crawler"/> asks a visit (Epic 11, S2.2, Q9, D8): its reservation wage times its best band's
        /// raise (×1 to Apprentice, ×1.25 for a Journeyman, ×1.5 for a Master), within the most a wage may be. A recruit signs
        /// for no less; a member paid less at a visit takes it as an unpaid wage (trust and warmth), with no unpaid visit
        /// counted. The visit's pay and the dashboard read it.
        /// </summary>
        public static ushort AskingWage(AgentState crawler, in GuildTuning tuning) =>
            Raised(ReservationWage(crawler, tuning), Simpiens.Simulation.Skills.CrawlerSkills.BestBand(crawler), tuning, tuning.MaxWage);

        /// <summary><paramref name="wage"/> raised for <paramref name="band"/> by <paramref name="raises"/>' rows, rounded, at most <paramref name="most"/>.</summary>
        public static ushort Raised(ushort wage, Simpiens.Simulation.Skills.SkillBand band, in GuildTuning raises, ushort most)
        {
            int raised = (wage * raises.RaisePercent(band) + 50) / 100;
            return (ushort)SimMath.Clamp(raised, wage < most ? wage : most, most);
        }

        // --- Leadership (Epic 11, S5.1, Q11, D19) ---

        /// <summary>
        /// A party's captain among <paramref name="withParty"/> (D19): the one on its feet with the best effective Leadership,
        /// the lowest id on a tie; null for none. Derived each time it is asked, so nothing new is saved.
        /// </summary>
        public static AgentState Captain(System.Collections.Generic.IReadOnlyList<AgentState> withParty)
        {
            AgentState best = null;
            int bestLevel = -1;
            var lead = Simpiens.Simulation.Skills.SkillWork.Lead();
            for (int i = 0; withParty != null && i < withParty.Count; i++)
            {
                var c = withParty[i];
                if (c == null || c.HasLeft || c.IsDowned) continue;
                int level = Simpiens.Simulation.Skills.CrawlerSkills.Level(c, lead);
                if (best != null && (level < bestLevel || (level == bestLevel && c.AgentId.CompareTo(best.AgentId) > 0))) continue;
                best = c;
                bestLevel = level;
            }
            return best;
        }

        /// <summary>A captain's lesson at a trip's delivery (D19): <see cref="Simpiens.Simulation.Skills.SkillRules.LeadExperience"/> for each mate brought home besides itself.</summary>
        public static int LeadLesson(int broughtHome) => broughtHome > 1 ? Simpiens.Simulation.Skills.SkillRules.LeadExperience * (broughtHome - 1) : 0;

        /// <summary>A retreat rule's health line, steadied by its party's captain at <paramref name="captainLevel"/> (D19): 3% lower a level.</summary>
        public static float Steadied(float line, int captainLevel) =>
            captainLevel <= 0 ? line : (float)(line * Simpiens.Simulation.Skills.SkillRules.SteadyFactor(captainLevel));

        /// <summary>The crawler's trust and warmth toward the player now.</summary>
        public static (int Trust, int Warmth) Standing(AgentState crawler, uint tick) => Standing(crawler, WorldRegistry.PlayerEntityId, tick);

        /// <summary><paramref name="crawler"/>'s trust and warmth toward <paramref name="toward"/> (an employer: the player, or a business's owner, Epic PLACES plan 3, S.1).</summary>
        public static (int Trust, int Warmth) Standing(AgentState crawler, EntityId toward, uint tick)
        {
            if (crawler?.Memory == null) return (0, 0);
            var affinity = crawler.Memory.GetAffinity(toward, tick);
            return (affinity.Trust, affinity.Warmth);
        }

        /// <summary>
        /// Whether <paramref name="crawler"/> signs on at <paramref name="wage"/> now. Checked in a fixed order, so a
        /// refusal names the first reason: who it is, its trust, the guild's room, its cooldown, the wage, the fee.
        /// </summary>
        public static Check CheckRecruit(GuildService guild, AgentState crawler, ushort wage, uint tick, in GuildTuning tuning, bool hasStall, uint treasury)
        {
            if (crawler == null || crawler.HasLeft) return Check.NoCrawler;
            if (crawler.IsDrifter) return Check.Drifter;
            if (crawler.IsDowned) return Check.Downed;
            if (guild.IsMember(crawler.AgentId)) return Check.AlreadyMember;
            if (crawler.Memberships.Has(Simpiens.Cognition.Groups.GroupType.Workshop)) return Check.WorksAStation;
            var (trust, warmth) = Standing(crawler, tick);
            if (trust < tuning.RecruitTrust || warmth < tuning.RecruitWarmth) return Check.NotYetTrusted;
            if (guild.Members.Count >= tuning.MaxMembers) return Check.GuildFull;
            if (guild.CooldownUntil(crawler.AgentId) > tick) return Check.CoolingDown;
            if (wage == 0 || wage > tuning.MaxWage) return Check.WageOutOfRange;
            if (wage < AskingWage(crawler, tuning)) return Check.WageTooLow;
            if (!hasStall) return Check.NoStall;
            if (treasury < tuning.SigningFee) return Check.CannotPayFee;
            return Check.Ok;
        }

        public static Check CheckSetWage(GuildService guild, EntityId crawlerId, ushort wage, in GuildTuning tuning)
        {
            if (!guild.IsMember(crawlerId)) return Check.NotMember;
            if (wage == 0 || wage > tuning.MaxWage) return Check.WageOutOfRange;
            return Check.Ok;
        }

        public static Check CheckDismiss(GuildService guild, EntityId crawlerId) => guild.IsMember(crawlerId) ? Check.Ok : Check.NotMember;

        /// <summary>
        /// Whether a party may be formed as <paramref name="order"/> says (Epic 10 Part 2, W5, D65): one of the guild's slots;
        /// no more than four distinct members of the guild (none empties it); the party home, and each member's own party
        /// home. Checked in that order.
        /// </summary>
        public static Check CheckFormParty(GuildService guild, in FormPartyCommand order)
        {
            if (order.PartySlot < 1 || order.PartySlot > guild.Parties.Count) return Check.BadSlot;
            if (order.Count < 0 || order.Count > DispatchExpeditionCommand.MaxMembers) return Check.BadParty;
            for (int i = 0; i < order.Count; i++)
            {
                if (!guild.IsMember(order[i])) return Check.BadParty;
                for (int j = 0; j < i; j++)
                {
                    if (order[j] == order[i]) return Check.BadParty;
                }
            }
            var party = guild.Parties[order.PartySlot - 1];
            if (party.IsOut) return Check.PartyOut;
            for (int i = 0; i < order.Count; i++)
            {
                var from = guild.PartyOf(order[i]);
                if (from != null && from.IsOut) return Check.PartyOut;
            }
            return Check.Ok;
        }

        /// <summary>
        /// Whether a party may be sent (Epic 10 G5, D7): one of the guild's slots; the party not out already (two parties may
        /// be, Epic 10 Part 2, D66); formed, its members all in the guild and none downed; a charted hazard sector whose
        /// nodes yield <paramref name="sectorYield"/>, with no other party out there; a goal within the most an order asks; a
        /// stall to muster at and bring the haul to. Checked in that order.
        /// </summary>
        public static Check CheckDispatch(GuildService guild, IGuildHost host, in DispatchExpeditionCommand order, ItemType sectorYield, in GuildTuning tuning)
        {
            if (order.PartySlot < 1 || order.PartySlot > guild.Parties.Count) return Check.BadSlot;
            var party = guild.Parties[order.PartySlot - 1];
            if (party.IsOut) return Check.ExpeditionOut;
            var members = party.Members;
            if (members.Count < 1) return Check.BadParty;
            for (int i = 0; i < members.Count; i++)
            {
                var id = members[i].CrawlerId;
                if (!guild.IsMember(id) || !host.TryGetCrawler(id, out var crawler) || crawler.IsDowned) return Check.BadParty;
            }
            byte targetSector = order.TargetSectorId;
            if (order.Kind == ExpeditionKind.Clear)
            {
                // A clear (Epic 10 Part 3, K7.1, Q8): a charted lair with a creature in it; its sector is the lair's
                var lairs = host.Lairs;
                if (lairs == null || order.LairIndex >= lairs.Count || !host.IsLairCharted(order.LairIndex) || lairs[order.LairIndex].Alive == 0) return Check.BadTarget;
                targetSector = (byte)host.GetSectorForPosition(lairs[order.LairIndex].Definition.Position);
            }
            else if (order.Kind == ExpeditionKind.Scout)
            {
                // A guild scout order (Epic 12, D2.3, Q6): 1-2 members sent to chart an uncharted sector or reveal an uncharted lair
                if (party.Roster.Count > 2) return Check.BadParty;
                if (order.TargetSectorId <= 1 || !host.TryGetSector(order.TargetSectorId, out _)) return Check.BadTarget;
                bool hasUnchartedLair = false;
                var lairs = host.Lairs;
                for (int l = 0; lairs != null && l < lairs.Count; l++)
                {
                    if (!host.IsLairCharted(l) && host.GetSectorForPosition(lairs[l].Definition.Position) == order.TargetSectorId)
                    {
                        hasUnchartedLair = true;
                        break;
                    }
                }
                if (host.IsSectorCharted(order.TargetSectorId) && !hasUnchartedLair) return Check.BadTarget;
            }
            else if (!host.TryGetSector(order.TargetSectorId, out var sector) || !sector.Hazard.IsHazardous || !host.IsSectorCharted(order.TargetSectorId)
                || sectorYield == ItemType.None)
            {
                return Check.BadTarget;
            }
            for (int i = 0; i < guild.Parties.Count; i++)
            {
                var other = guild.Parties[i];
                if (other != party && other.IsOut && other.Expedition.TargetSectorId == targetSector) return Check.SectorTaken;
            }
            if (order.Goal == 0 || order.Goal > tuning.Expedition.MaxGoal) return Check.BadGoal;
            if (host.ActiveStalls.Count == 0) return Check.NoStall;
            return Check.Ok;
        }

        public static Check CheckRecall(GuildService guild, byte partySlot) =>
            partySlot >= 1 && partySlot <= guild.Parties.Count && guild.Parties[partySlot - 1].IsOut ? Check.Ok : Check.NoExpedition;

        /// <summary>
        /// True when the crawler wears, in any slot, a piece that cuts some hazard's harm and isn't worn to half its life (D12;
        /// every slot since Epic 10 Part 3, K1.3; by its stats, K1.4).
        /// </summary>
        public static bool WearsSoundProtection(Simpiens.Cognition.Inventory.IAgentInventory inventory)
        {
            if (inventory == null) return false;
            var slots = EquipmentSlots.All;
            for (int i = 0; i < slots.Count; i++)
            {
                var worn = inventory.GetEquipped(slots[i].Id);
                if (worn.IsEmpty || WornOut(worn)) continue;
                if (Outfitting.Score(null, OutfitNeed.EveryHazard, new WornSwap(slots[i].Id, worn)) > 0f) return true;
            }
            return false;
        }

        /// <summary>An empty slot, or a piece worn to half its life or less: it gets fresh gear (D12).</summary>
        public static bool WornOut(in ItemInstance worn)
        {
            if (worn.IsEmpty) return true;
            var equipment = ItemCatalog.Get(worn.Type)?.Equipment;
            return equipment == null || equipment.Durability == 0 || worn.Durability * 2 <= equipment.Durability;
        }

        /// <summary>
        /// Whether <paramref name="item"/> from the stall's stock may go to member <paramref name="crawlerId"/> (D12): a member,
        /// gear, in stock; and the member wears none in the slot it goes in, or the piece there is worn to half its life, or
        /// (given for a hazard, Epic 10 Part 2, D50) wearing it in place of that piece would outfit the member better against
        /// <paramref name="against"/>, by the stats of all it wears (<see cref="Outfitting"/>, Epic 10 Part 3, K1.4). A fight's gift
        /// is judged for a fight in reach or from range (K8.2c): which the member is armed for is the planner's.
        /// </summary>
        public static Check CheckGiveGear(GuildService guild, IGuildHost host, EntityId crawlerId, ItemType item, HazardKind against = HazardKind.None, bool forFighting = false)
        {
            if (!guild.IsMember(crawlerId)) return Check.NotMember;
            var equipment = ItemCatalog.Get(item)?.Equipment;
            if (equipment == null) return Check.NotGear;
            if (host.ActiveStalls.Count == 0) return Check.NoStall;
            if (host.ActiveStalls[0].SellStockOf(item) < 1) return Check.OutOfStock;
            if (!host.TryGetCrawler(crawlerId, out var crawler) || crawler.Inventory == null) return Check.NoCrawler;
            // The piece it would take the place of, by the rule the stall's sales share (Epic 10 Part 3, K1.1)
            if (!WornGear.TryReplacing(crawler.Inventory, item, out var replacing)) return Check.NotGear;
            var worn = crawler.Inventory.GetEquipped(replacing);
            var need = forFighting ? OutfitNeed.Against(against).AndFighting() : OutfitNeed.Against(against); // a fight's gift (Epic 10 Part 3, K7.4)
            var piece = Outfitting.NewPiece(item, host.ActiveStalls[0].BestGradeOf(item));
            if (WornOut(worn) || Outfitting.Gain(crawler.Inventory, need, replacing, piece) > 0f) return Check.Ok;
            // A fight's gift may arm a member to shoot instead (Epic 10 Part 3, K8.2c): a bow in place of a blade
            if (forFighting && Outfitting.Gain(crawler.Inventory, OutfitNeed.ForShooting, replacing, piece) > 0f) return Check.Ok;
            return Check.AlreadyWearing;
        }

        /// <summary>
        /// The piece from <paramref name="stock"/> (the stall, less what is promised) to give a member wearing
        /// <paramref name="worn"/> for <paramref name="slot"/> on a trip against <paramref name="hazard"/> (D50; slot by slot,
        /// Epic 10 Part 3, K1.4): the piece that most improves its outfit against the hazard over what the slot holds, or over
        /// the slot bare when what it holds is worn to half its life (D12). None when no piece gains, or for no hazard.
        /// </summary>
        public static ItemType GiftFor(in TradeStallData stock, Simpiens.Cognition.Inventory.IAgentInventory worn, EquipmentSlot slot, HazardKind hazard)
        {
            if (worn == null) return ItemType.None;
            var piece = worn.GetEquipped(slot);
            bool refresh = !piece.IsEmpty && WornOut(piece);
            return Outfitting.BestInStock(stock, worn, OutfitNeed.Against(hazard), slot, refresh, out _);
        }

        /// <summary>The piece in the stall's stock that best outfits a member bare in <paramref name="slot"/> against <paramref name="hazard"/>: what outfitting gives there (the party builder's words). None for none.</summary>
        public static ItemType BestForBare(in TradeStallData stock, EquipmentSlot slot, HazardKind hazard)
            => Outfitting.BestInStock(stock, null, OutfitNeed.Against(hazard), slot, overBare: true, out _);

        /// <summary>
        /// The gifts that outfit <paramref name="members"/> for a trip against <paramref name="hazard"/> from the stall's stock
        /// (D12, D50; slot by slot since Epic 10 Part 3, K1.4), the party builder's and the scripted player's alike, in two
        /// rounds so scarce stock goes to the unprotected first:
        /// <list type="bullet">
        /// <item><see cref="OutfitRound.Unprotected"/>: each member with no sound protection, in the order given, gets the one
        /// piece that outfits it best, whichever slot;</item>
        /// <item><see cref="OutfitRound.EverySlot"/>: then each member, every slot in the table's order not already given a
        /// piece, gets the piece <see cref="GiftFor"/> picks.</item>
        /// </list>
        /// A gift is planned only if the guild would give it now. Each is taken off <paramref name="stock"/> (the caller's copy
        /// of the stall), so the next sees what is left, and appended to <paramref name="gifts"/> at <paramref name="count"/>
        /// (as many as fit); a later round skips what an earlier one planned. <see cref="OutfitRound.Both"/> runs the two in turn.
        /// </summary>
        public static void PlanOutfit(GuildService guild, IGuildHost host, System.Collections.Generic.IReadOnlyList<EntityId> members, HazardKind hazard,
            OutfitRound round, ref TradeStallData stock, System.Span<GearGift> gifts, ref int count)
        {
            if (guild == null || host == null || members == null) return;
            var need = OutfitNeed.Against(hazard);
            var slots = EquipmentSlots.All;
            if (round == OutfitRound.Unprotected || round == OutfitRound.Both)
            {
                for (int i = 0; i < members.Count && count < gifts.Length; i++)
                {
                    if (!host.TryGetCrawler(members[i], out var crawler) || crawler.Inventory == null || WearsSoundProtection(crawler.Inventory)) continue;
                    var best = ItemType.None;
                    var bestSlot = default(EquipmentSlot);
                    float bestGain = 0f;
                    for (int s = 0; s < slots.Count; s++)
                    {
                        var piece = crawler.Inventory.GetEquipped(slots[s].Id);
                        var item = Outfitting.BestInStock(stock, crawler.Inventory, need, slots[s].Id, overBare: !piece.IsEmpty && WornOut(piece), out float gain);
                        if (item == ItemType.None || gain <= bestGain || CheckGiveGear(guild, host, members[i], item, hazard) != Check.Ok) continue;
                        best = item;
                        bestSlot = slots[s].Id;
                        bestGain = gain;
                    }
                    if (best == ItemType.None) continue;
                    gifts[count++] = new GearGift(members[i], best, bestSlot);
                    stock = stock.TakeBest(best, out _);
                }
            }
            if (round == OutfitRound.EverySlot || round == OutfitRound.Both)
            {
                for (int i = 0; i < members.Count; i++)
                {
                    if (!host.TryGetCrawler(members[i], out var crawler) || crawler.Inventory == null) continue;
                    for (int s = 0; s < slots.Count && count < gifts.Length; s++)
                    {
                        if (Planned(gifts, count, members[i], slots[s].Id)) continue;
                        var item = GiftFor(stock, crawler.Inventory, slots[s].Id, hazard);
                        if (item == ItemType.None || CheckGiveGear(guild, host, members[i], item, hazard) != Check.Ok) continue;
                        gifts[count++] = new GearGift(members[i], item, slots[s].Id);
                        stock = stock.TakeBest(item, out _);
                    }
                }
            }
        }

        /// <summary>The best piece in <paramref name="stock"/> for a bare <paramref name="slot"/> in a fight (Epic 10 Part 3, K7.3: the builder's words for a clear).</summary>
        public static ItemType BestForFight(in TradeStallData stock, EquipmentSlot slot, bool shooting = false)
            => Outfitting.BestInStock(stock, null, shooting ? OutfitNeed.ForShooting : OutfitNeed.ForFighting, slot, overBare: true, out _);

        /// <summary>The best weapon with a range in <paramref name="stock"/>, whichever slot takes it (Epic 10 Part 3, K8.2c: the builder's words); none if none.</summary>
        public static ItemType BestBow(in TradeStallData stock)
        {
            var slots = EquipmentSlots.All;
            for (int s = 0; s < slots.Count; s++)
            {
                var item = BestForFight(stock, slots[s].Id, shooting: true);
                if (item != ItemType.None && HasRange(item)) return item;
            }
            return ItemType.None;
        }

        /// <summary>True when <paramref name="item"/>'s equipment adds range (a sling, a crossbow).</summary>
        public static bool HasRange(ItemType item)
        {
            var equipment = ItemCatalog.Get(item)?.Equipment;
            if (equipment == null) return false;
            for (int i = 0; i < equipment.ModifierCount; i++)
            {
                var m = equipment.GetModifier(i);
                if (m.Stat == StatKind.Range && m.Op == ModifierOp.Add && m.Value > 0f) return true;
            }
            return false;
        }

        /// <summary>
        /// The gifts that arm <paramref name="members"/> for a clear from the stall's stock (Epic 10 Part 3, K7.1, D38), the
        /// party builder's and the scripted player's alike: each member in the order given, every slot in the table's order,
        /// the piece that adds the most for a fight over what it wears, as stock allows. <paramref name="shooters"/> members are
        /// armed to shoot (K8.2c, D47: <see cref="OutfitNeed.ForShooting"/>), the Back by calling first and then the back of the
        /// party (<see cref="Shooters"/>, Epic 11, S5.4), the rest to fight in reach.
        /// </summary>
        public static void PlanArms(GuildService guild, IGuildHost host, System.Collections.Generic.IReadOnlyList<EntityId> members,
            ref TradeStallData stock, System.Span<GearGift> gifts, ref int count, int shooters = 0)
        {
            if (guild == null || host == null || members == null) return;
            var slots = EquipmentSlots.All;
            // Who shoots (Epic 11, S5.4, D22): the Back by calling first, then the back of the list, as many as asked
            System.Span<Simpiens.Simulation.Skills.PartyRole> roles = stackalloc Simpiens.Simulation.Skills.PartyRole[members.Count];
            System.Span<bool> shoots = stackalloc bool[members.Count];
            for (int i = 0; i < members.Count; i++)
                roles[i] = host.TryGetCrawler(members[i], out var who) ? Simpiens.Simulation.Skills.CallingTable.RoleOf(who.Traits.Calling) : Simpiens.Simulation.Skills.PartyRole.None;
            Shooters(roles, shooters, shoots);
            for (int i = 0; i < members.Count; i++)
            {
                if (!host.TryGetCrawler(members[i], out var crawler) || crawler.Inventory == null) continue;
                var need = shoots[i] ? OutfitNeed.ForShooting : OutfitNeed.ForFighting;
                for (int s = 0; s < slots.Count && count < gifts.Length; s++)
                {
                    var item = Outfitting.BestInStock(stock, crawler.Inventory, need, slots[s].Id, overBare: false, out float gain);
                    if (item == ItemType.None || gain <= 0f || CheckGiveGear(guild, host, members[i], item, HazardKind.None, forFighting: true) != Check.Ok) continue;
                    gifts[count++] = new GearGift(members[i], item, slots[s].Id);
                    stock = stock.TakeBest(item, out _);
                }
            }
        }

        /// <summary>
        /// Which of a party's members are armed to shoot (Epic 11, S5.4, D22), into <paramref name="shoots"/>: those whose role
        /// is <see cref="Simpiens.Simulation.Skills.PartyRole.Back"/> first, in order, then the last in the list (the back of the
        /// party, K8.2c), <paramref name="shooters"/> in all at most. With no Back, the last <paramref name="shooters"/>, as before.
        /// </summary>
        public static void Shooters(System.ReadOnlySpan<Simpiens.Simulation.Skills.PartyRole> roles, int shooters, System.Span<bool> shoots)
        {
            int left = shooters < roles.Length ? shooters : roles.Length;
            for (int i = 0; i < roles.Length && i < shoots.Length; i++) shoots[i] = false;
            for (int i = 0; i < roles.Length && left > 0; i++)
            {
                if (roles[i] != Simpiens.Simulation.Skills.PartyRole.Back) continue;
                shoots[i] = true;
                left--;
            }
            for (int i = roles.Length - 1; i >= 0 && left > 0; i--)
            {
                if (shoots[i]) continue;
                shoots[i] = true;
                left--;
            }
        }

        /// <summary>
        /// Whether <paramref name="candidate"/>, at the squared distance <paramref name="distance"/> from the fallen, is sent to
        /// carry it before <paramref name="best"/> (K7.2c, D42): a Carrier by calling first (Epic 11, S5.4, D22), then the most
        /// health, then the nearest, then the lowest id; true against none.
        /// </summary>
        public static bool CarriesBefore(AgentState candidate, float distance, AgentState best, float bestDistance)
        {
            if (best == null) return true;
            bool carrier = Simpiens.Simulation.Skills.CallingTable.RoleOf(candidate.Traits.Calling) == Simpiens.Simulation.Skills.PartyRole.Carrier;
            bool bestCarrier = Simpiens.Simulation.Skills.CallingTable.RoleOf(best.Traits.Calling) == Simpiens.Simulation.Skills.PartyRole.Carrier;
            if (carrier != bestCarrier) return carrier;
            return candidate.Health > best.Health
                || (candidate.Health == best.Health && (distance < bestDistance || (distance == bestDistance && candidate.AgentId.CompareTo(best.AgentId) < 0)));
        }

        private static bool Planned(System.Span<GearGift> gifts, int count, EntityId crawler, EquipmentSlot slot)
        {
            for (int i = 0; i < count; i++)
            {
                if (gifts[i].Crawler == crawler && gifts[i].Slot == slot) return true;
            }
            return false;
        }

        /// <summary>
        /// How much of a hazard of <paramref name="kind"/> a piece of protection stops, from its definition (D47): its
        /// resistance to any hazard plus its kind's; 0 for no item, or one that isn't protection.
        /// </summary>
        public static float ProtectionAgainst(ItemType item, HazardKind kind)
        {
            var equipment = item != ItemType.None ? ItemCatalog.Get(item)?.Equipment : null;
            if (equipment == null) return 0f;
            var against = CrawlerStats.StatAgainst(kind);
            float stopped = 0f;
            for (int i = 0; i < equipment.ModifierCount; i++)
            {
                var modifier = equipment.GetModifier(i);
                if (modifier.Op == ModifierOp.Add && (modifier.Stat == StatKind.HazardResistance || (against != StatKind.None && modifier.Stat == against))) stopped += modifier.Value;
            }
            return stopped < CrawlerStats.MaxHazardResistance ? stopped : CrawlerStats.MaxHazardResistance;
        }

        /// <summary>The hazard of the sector <paramref name="sectorId"/>, from the loaded map; None for a safe sector or none found.</summary>
        public static HazardKind HazardOf(IGuildHost host, byte sectorId)
            => host != null && host.TryGetSector(sectorId, out var sector) ? sector.Hazard.Kind : HazardKind.None;

        /// <summary>A player-facing reason for a refusal (allocates; call only on the refusal path).</summary>
        public static string Describe(Check check, string name, AgentState crawler, GuildService guild, uint tick, in GuildTuning tuning)
        {
            switch (check)
            {
                case Check.NoCrawler: return "There is no such crawler here.";
                case Check.Drifter: return $"{name} is passing through: drifters don't sign on.";
                case Check.Downed: return $"{name} is downed; ask again once they're back on their feet.";
                case Check.AlreadyMember: return $"{name} is already in the guild.";
                case Check.WorksAStation: return $"{name} works a station: one role at a time.";
                case Check.NotYetTrusted:
                    var (trust, warmth) = Standing(crawler, tick);
                    return $"Not yet: trust {trust} of {tuning.RecruitTrust}, warmth {warmth} of {tuning.RecruitWarmth}.";
                case Check.GuildFull: return $"The guild is full ({guild.Members.Count} of {tuning.MaxMembers}).";
                case Check.CoolingDown:
                    uint left = guild.CooldownUntil(crawler.AgentId) - tick;
                    return $"{name} left the guild recently; they can sign again in {DayClock.SpanText(left)}.";
                case Check.WageTooLow: return $"{name} asks at least {AskingWage(crawler, tuning)}g a visit.";
                case Check.WageOutOfRange: return $"A wage is 1 to {tuning.MaxWage}g a visit.";
                case Check.NoStall: return "There is no stall to pay the signing fee from.";
                case Check.CannotPayFee: return $"The stall can't pay the {tuning.SigningFee}g signing fee.";
                case Check.NotMember: return $"{name} isn't in the guild.";
                case Check.NoExpedition: return "That party isn't out.";
                case Check.ExpeditionOut: return "That party is already out.";
                case Check.SectorTaken: return "Another party is out there: one party to a sector.";
                case Check.BadParty: return $"A party is one to {DispatchExpeditionCommand.MaxMembers} members of the guild; it goes with none of them downed.";
                case Check.BadSlot: return $"The guild has parties 1 to {guild.Parties.Count}.";
                case Check.PartyOut: return "That party is out: change it when it is home.";
                case Check.BadTarget: return "Send a party to a charted hazard sector with something to bring back.";
                case Check.BadGoal: return $"Ask for 1 to {tuning.Expedition.MaxGoal}.";
                case Check.NotGear: return "That isn't gear.";
                case Check.OutOfStock: return "The stall has none in stock.";
                case Check.AlreadyWearing: return $"{name} already wears gear.";
                default: return string.Empty;
            }
        }
    }

    /// <summary>A piece from the stall's stock for a member's slot (<see cref="GuildRules.PlanOutfit"/>): sent as a GiveGear command.</summary>
    public readonly struct GearGift
    {
        public GearGift(EntityId crawler, ItemType item, EquipmentSlot slot)
        {
            Crawler = crawler;
            Item = item;
            Slot = slot;
        }

        public EntityId Crawler { get; }
        public ItemType Item { get; }

        /// <summary>The slot it was planned for (the command wears it by the shared rule, <see cref="WornGear"/>).</summary>
        public EquipmentSlot Slot { get; }

        public override string ToString() => $"{Item} for {Crawler}'s {EquipmentSlots.NameOf(Slot)}";
    }

    /// <summary>The rounds of <see cref="GuildRules.PlanOutfit"/>: the unprotected's one piece each, then a piece for every slot, or both in turn.</summary>
    public enum OutfitRound : byte
    {
        Both = 0,
        Unprotected = 1,
        EverySlot = 2
    }
}
