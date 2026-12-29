using System.Collections.Generic;
using System.Globalization;
using Simpiens.Cognition;
using Simpiens.Core.Session;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.World;
namespace Simpiens.Testing.Environment
{
    /// <summary>
    /// One sample of the authoritative world, hashed (Epic MAP Phase 5 determinism check). FNV-1a over plain data
    /// only, in id order: each agent's position (to 1/1000 unit), needs (to 0.01), gold, inventory, health, look and
    /// given name, current intent and goal; stall stocks and treasuries; bounties; the charted-sector mask and the creatures in
    /// their lairs (Epic 10 Part 3, K2.4); ledger totals;
    /// groups (each active group's kind, leader, cohesion, directive and sorted roster, then each crawler's memberships:
    /// Epic 10 G4.2). No view state.
    /// Per-part hashes and per-agent descriptions name what differs when two samples disagree.
    /// </summary>
    public sealed class WorldStateSample
    {
        public long Tick;
        public ulong Total;
        public ulong Economy;
        public ulong Bounties;
        public ulong Map;

        /// <summary>Groups and memberships (Epic 10 G4.2); 0 in a baseline recorded before groups were hashed.</summary>
        public ulong Groups;
        public readonly List<string> AgentNames = new List<string>(16);
        public readonly List<ulong> AgentHashes = new List<ulong>(16);
        public readonly List<string> AgentLines = new List<string>(16);

        /// <summary>Where this sample first differs from <paramref name="other"/>, or null if identical.</summary>
        public string DescribeDifference(WorldStateSample other)
        {
            if (other == null) return "no sample to compare";
            if (Total == other.Total) return null;
            var parts = new List<string>(4);
            if (AgentNames.Count != other.AgentNames.Count) parts.Add($"agent count {AgentNames.Count} vs {other.AgentNames.Count}");
            for (int i = 0; i < AgentHashes.Count && i < other.AgentHashes.Count; i++)
            {
                if (AgentHashes[i] != other.AgentHashes[i])
                {
                    parts.Add($"{AgentNames[i]}: [{AgentLines[i]}] vs [{other.AgentLines[i]}]");
                    if (parts.Count >= 3) break;
                }
            }
            if (Economy != other.Economy) parts.Add("stalls or ledger");
            if (Bounties != other.Bounties) parts.Add("bounties");
            if (Map != other.Map) parts.Add("charted sectors or creatures");
            if (Groups != other.Groups) parts.Add("groups or memberships");
            return string.Join("; ", parts);
        }
    }

    public static class WorldStateHash
    {
        private const ulong Offset = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

        /// <param name="includeWork">False leaves out each agent's intent and goal: a load drops work in progress, so a
        /// world before a save and after its load compare equal without them (Milestone 1 save/load, D3).</param>
        public static WorldStateSample Capture(long tick, SessionHost host, ISimulationManager sim, ISectorRegistry sectors, bool includeWork = true)
        {
            var sample = new WorldStateSample { Tick = tick };

            // Crawlers in id order (stopped ones left out)
            var ordered = new List<int>(host != null ? host.Crawlers.Count : 0);
            if (host != null)
            {
                for (int i = 0; i < host.Crawlers.Count; i++)
                {
                    if (!host.Crawlers[i].IsDisposed) ordered.Add(i);
                }
                ordered.Sort((a, b) => host.CrawlerStates[a].AgentId.CompareTo(host.CrawlerStates[b].AgentId));
            }

            ulong total = Offset;
            Mix(ref total, (ulong)tick);
            Mix(ref total, host != null ? host.NextDrifterTick : -1L); // who comes in next (Epic 10 G1)
            for (int i = 0; i < ordered.Count; i++)
            {
                var s = host.CrawlerStates[ordered[i]];
                ulong h = Offset;
                Mix(ref h, s.AgentId.GetHashCode());
                Mix(ref h, Quantize(s.Position.X, 1000f));
                Mix(ref h, Quantize(s.Position.Y, 1000f));
                Mix(ref h, Quantize(s.Hunger, 100f));
                Mix(ref h, Quantize(s.Energy, 100f));
                Mix(ref h, Quantize(s.Social, 100f));
                Mix(ref h, (long)s.DepartsAtTick); // 0 for a resident; a drifter's departure (Epic 10 G1)
                var inv = s.Inventory;
                Mix(ref h, inv != null ? inv.Gold : -1);
                if (inv != null)
                {
                    Mix(ref h, inv.GetItemCount(ItemType.Ration));
                    Mix(ref h, inv.GetItemCount(ItemType.IronOre));
                    Mix(ref h, inv.GetItemCount(ItemType.MedicinalHerb));
                    Mix(ref h, inv.GetItemCount(ItemType.Glowstone)); // the rare salvage (Epic 10 G2)
                    // Equipment and its wear (G3): first the protective piece's durability, as G3 hashed its one gear slot (since
                    // Epic 10 Part 3's K1.1, the body's piece, else the head's); then every other slot only when filled, by its
                    // id (item system I4: the weapon 1, the tool 2), so hashes recorded before head and body existed still match
                    var body = Simpiens.Simulation.Items.EquipmentSlot.Body;
                    var head = Simpiens.Simulation.Items.EquipmentSlot.Head;
                    var protective = !inv.GetEquipped(body).IsEmpty ? body : head;
                    var protection = inv.GetEquipped(protective);
                    Mix(ref h, protection.IsEmpty ? -1 : protection.Durability);
                    if (protection.IsMasterpiece) Mix(ref h, protection.Masterpiece); // a masterpiece's mark (Epic 11, S8.1), once one is worn
                    var slots = Simpiens.Simulation.Items.EquipmentSlots.All;
                    for (int e = 0; e < slots.Count; e++)
                    {
                        var slot = slots[e].Id;
                        var equipped = inv.GetEquipped(slot);
                        if (slot == protective || equipped.IsEmpty) continue;
                        Mix(ref h, (int)slot);
                        Mix(ref h, (int)equipped.Type);
                        Mix(ref h, equipped.Durability);
                        if (equipped.IsMasterpiece) Mix(ref h, equipped.Masterpiece);
                    }
                }
                Mix(ref h, Quantize(s.Health, 100f)); // health (G2)
                // Who it is (Epic UI-Beta B1): its look and given name, drawn at spawn and saved
                var look = s.Look;
                for (int g = 0; g < Simpiens.Simulation.People.CrawlerLook.GeneCount; g++) Mix(ref h, (int)look[(Simpiens.Simulation.People.LookGene)g]);
                Mix(ref h, s.GivenName ?? "-");
                // Its skills (Epic 10 Part 3, K9.1): each one's experience, drawn at spawn, raised by practice and saved
                var skills = s.Skills;
                for (int k = 0; k < Simpiens.Simulation.Skills.SkillTable.Capacity; k++) Mix(ref h, skills.ExperienceAt(k));
                // Who it has become (Epic 11, S0.4): mixed once anything is written, so a record nothing has touched moves no hash
                var traits = s.Traits;
                if (!traits.IsEmpty)
                {
                    var words = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, int>(Simpiens.Simulation.Skills.CrawlerTraits.BytesOf(traits));
                    for (int w = 0; w < words.Length; w++) Mix(ref h, words[w]);
                }
                // Who it is living as (Epic LIFE-1, L0.8): mixed once anything is written, as the traits record is
                var life = s.Life;
                if (!life.IsEmpty)
                {
                    var words = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, int>(Simpiens.Simulation.Life.CrawlerLife.BytesOf(life));
                    for (int w = 0; w < words.Length; w++) Mix(ref h, words[w]);
                }
                string intent = !includeWork ? "-" : s.CurrentIntent != null ? s.CurrentIntent.GetType().Name : "none";
                string goal = !includeWork ? "-" : s.ActiveGoal != null ? s.ActiveGoal.Name : "none";
                Mix(ref h, intent);
                Mix(ref h, goal);

                sample.AgentNames.Add(host.CrawlerNames[ordered[i]]);
                sample.AgentHashes.Add(h);
                sample.AgentLines.Add(string.Format(CultureInfo.InvariantCulture,
                    "pos ({0:F3},{1:F3}) hunger {2:F2} energy {3:F2} gold {4} intent {5} goal {6}",
                    s.Position.X, s.Position.Y, s.Hunger, s.Energy, inv != null ? inv.Gold : -1, intent, goal));
                Mix(ref total, h);
            }

            // Stalls and the ledger
            ulong economy = Offset;
            if (sim != null)
            {
                var stalls = sim.ActiveStalls;
                for (int i = 0; i < stalls.Count; i++)
                {
                    var st = stalls[i];
                    Mix(ref economy, st.StallEntityId.GetHashCode());
                    Mix(ref economy, st.RationStock);
                    Mix(ref economy, st.OreStock);
                    Mix(ref economy, st.HerbStock);
                    Mix(ref economy, st.GlowstoneStock); // Epic 10 G2
                    Mix(ref economy, st.HazardGearStock); // Epic 10 G3
                    Mix(ref economy, st.TreasuryGold);
                }
                var ledger = sim.EconomyLedger;
                if (ledger != null)
                {
                    Mix(ref economy, ledger.TotalEscrowGold);
                    Mix(ref economy, ledger.TotalFaucetedGold);
                    Mix(ref economy, ledger.TotalSinkedGold);
                }
                // The masterpieces' records (Epic 11, S8.1), once any is made
                var masterpieces = sim.Workshops?.Masterpieces;
                for (int i = 0; masterpieces != null && i < masterpieces.Count; i++)
                {
                    var m = masterpieces[i];
                    Mix(ref economy, m.Id);
                    Mix(ref economy, (int)m.Item);
                    Mix(ref economy, (int)m.Place);
                    Mix(ref economy, (int)m.Form);
                    Mix(ref economy, m.Adjective);
                    Mix(ref economy, m.Noun);
                    Mix(ref economy, m.MadeAt);
                    Mix(ref economy, m.Maker.GetHashCode());
                    Mix(ref economy, m.NamedFor.GetHashCode());
                    Mix(ref economy, m.OwnerCount);
                    Mix(ref economy, m.LastOwner.GetHashCode());
                    Mix(ref economy, m.Kills);
                    Mix(ref economy, m.NamedSlain);
                }
                if (sim.CaravanLoanBalance > 0 || sim.CaravanLoanTakenCount > 0)
                {
                    Mix(ref economy, sim.CaravanLoanBalance);
                    Mix(ref economy, sim.CaravanLoanTakenCount);
                }
            }

            // Bounties (the manager keeps them sorted by id)
            ulong bounties = Offset;
            if (sim != null)
            {
                var list = sim.ActiveBounties;
                for (int i = 0; i < list.Count; i++)
                {
                    var b = list[i];
                    Mix(ref bounties, b.BountyId);
                    Mix(ref bounties, (int)b.Status);
                    Mix(ref bounties, b.ClaimantId.GetHashCode());
                }
            }

            ulong map = Offset;
            Mix(ref map, sectors != null ? sectors.ExploredMask : 0UL);

            // The lairs and their creatures (Epic 10 Part 3, K2.4): what a save holds of them, only on a map with lairs
            var creatures = sim?.Creatures;
            if (creatures != null && creatures.Lairs.Count > 0)
            {
                Mix(ref map, creatures.IdCounter);
                Mix(ref map, creatures.ChartedMask);
                for (int l = 0; l < creatures.Lairs.Count; l++)
                {
                    var lair = creatures.Lairs[l];
                    Mix(ref map, lair.Pack);
                    for (int slot = 0; slot < lair.Pack; slot++)
                    {
                        Mix(ref map, lair.MemberIn(slot).GetHashCode());
                        Mix(ref map, lair.ReturnAt(slot));
                    }
                }
                for (int i = 0; i < creatures.Creatures.Count; i++)
                {
                    var c = creatures.Creatures[i];
                    Mix(ref map, c.Id.GetHashCode());
                    Mix(ref map, (int)c.Kind);
                    Mix(ref map, c.LairIndex);
                    Mix(ref map, (int)c.Slot);
                    Mix(ref map, Quantize(c.Position.X, 1000f));
                    Mix(ref map, Quantize(c.Position.Y, 1000f));
                    Mix(ref map, Quantize(c.Health, 100f));
                    Mix(ref map, (int)c.Mode);
                    Mix(ref map, c.Target.GetHashCode());
                    Mix(ref map, c.NextSwingAt);
                    Mix(ref map, c.RestUntil);
                    Mix(ref map, Quantize(c.Goal.X, 1000f));
                    Mix(ref map, Quantize(c.Goal.Y, 1000f));
                    if (c.LastVisitAt != 0) Mix(ref map, c.LastVisitAt); // a boss's last visitor (K10.3c), once there was one
                    if (c.IsNamed) // its name (Epic 11, S7.1), once it has one
                    {
                        Mix(ref map, (int)c.Rank);
                        Mix(ref map, (int)c.Downed);
                        Mix(ref map, c.Victim.GetHashCode());
                    }
                    if (c.Foe != default) Mix(ref map, c.Foe.GetHashCode()); // its foe (S7.3), once it has one
                }
            }
            if (sim != null && sim.WorldFlags != Simpiens.Simulation.World.WorldFlags.None) Mix(ref map, (ulong)sim.WorldFlags); // the breach (K10.4), once it happened
            // The decor in place (Epic PLACES plan 4, E.5): a slot whose piece differs from the map's first, once the player changed one
            var decor = sim?.Decor;
            var decorSlots = sectors?.Map?.DecorSlots;
            for (int i = 0; decor != null && decorSlots != null && i < decorSlots.Count; i++)
            {
                if (decor.PieceIn(i) == decorSlots[i].Piece) continue;
                Mix(ref map, i);
                Mix(ref map, (int)decor.PieceIn(i));
            }

            // Groups by id, each with its sorted roster; then each crawler's memberships, in id order. A crawler's memberships
            // go as a count and then each one, so a crawler in several groups (Epic 10 G4.3) hashes as one in a single group did
            ulong groups = Offset;
            var registry = sim?.Groups;
            if (registry != null)
            {
                var roster = new List<EntityId>(16);
                for (int id = 1; id <= GroupRegistry.MaxGroups; id++)
                {
                    if (!registry.TryGetGroup((byte)id, out var group)) continue;
                    Mix(ref groups, id);
                    Mix(ref groups, (int)group.Type);
                    Mix(ref groups, group.LeaderId.GetHashCode());
                    Mix(ref groups, (int)group.Cohesion);
                    Mix(ref groups, (int)group.ActiveDirective.Type);
                    roster.Clear();
                    roster.AddRange(registry.GetMembers((byte)id));
                    roster.Sort((a, b) => a.CompareTo(b));
                    Mix(ref groups, roster.Count);
                    for (int m = 0; m < roster.Count; m++) Mix(ref groups, roster[m].GetHashCode());
                }
                for (int i = 0; i < ordered.Count; i++)
                {
                    var memberships = registry.GetMemberships(host.CrawlerStates[ordered[i]].AgentId);
                    Mix(ref groups, memberships.Count);
                    for (int m = 0; m < memberships.Count; m++)
                    {
                        var membership = memberships[m];
                        Mix(ref groups, (int)membership.GroupId);
                        Mix(ref groups, (int)membership.Role);
                        Mix(ref groups, (int)membership.Allegiance);
                        Mix(ref groups, (long)membership.JoinTick);
                    }
                }
            }

            // The guild's contracts (Epic 10 G4.6), only once a guild exists, so runs without one hash as before
            var guild = sim?.Guild;
            if (guild != null && (guild.GroupId != 0 || guild.Members.Count > 0))
            {
                Mix(ref groups, (int)guild.GroupId);
                for (int i = 0; i < guild.Members.Count; i++)
                {
                    var contract = guild.Members[i];
                    Mix(ref groups, contract.CrawlerId.GetHashCode());
                    Mix(ref groups, (int)contract.Wage);
                    Mix(ref groups, (int)contract.UnpaidVisits);
                    Mix(ref groups, (long)contract.JoinTick);
                    Mix(ref groups, (int)contract.Bunk); // its bunk in the barracks (Epic 10 Part 2, W5.2)
                }

                // Each party's expedition out (Epic 10 G5; per party since Epic 10 Part 2, W5), only while there is one
                for (int p = 0; p < guild.Parties.Count; p++)
                {
                    var party = guild.Parties[p];
                    var expedition = party.Expedition;
                    if (!expedition.IsActive) continue;
                    Mix(ref groups, (int)expedition.PartyGroupId);
                    Mix(ref groups, (int)expedition.TargetSectorId);
                    Mix(ref groups, (int)expedition.HaulItem);
                    Mix(ref groups, (int)expedition.Goal);
                    Mix(ref groups, (int)expedition.Rule);
                    Mix(ref groups, (int)expedition.Stage);
                    Mix(ref groups, expedition.TurnedBack ? 1 : 0);
                    Mix(ref groups, (long)expedition.DispatchTick);
                    Mix(ref groups, (long)expedition.StageTick);
                    for (int i = 0; i < party.Members.Count; i++)
                    {
                        var member = party.Members[i];
                        Mix(ref groups, member.CrawlerId.GetHashCode());
                        Mix(ref groups, member.NodeId.GetHashCode());
                        Mix(ref groups, (int)member.CarriedAtDispatch);
                        Mix(ref groups, (int)member.Status);
                    }
                }
            }

            // The items on the ground (Epic 10 Part 3, K4.1), only while there are any, so runs without piles hash as before
            var piles = sim?.Piles;
            if (piles != null && (piles.Piles.Count > 0 || piles.IdCounter > 0))
            {
                Mix(ref map, piles.IdCounter);
                for (int i = 0; i < piles.Piles.Count; i++)
                {
                    var pile = piles.Piles[i];
                    Mix(ref map, pile.Id.GetHashCode());
                    Mix(ref map, Quantize(pile.Position.X, 1000f));
                    Mix(ref map, Quantize(pile.Position.Y, 1000f));
                    Mix(ref map, pile.FadesAt);
                    Mix(ref map, pile.ClaimedFor.GetHashCode());
                    Mix(ref map, pile.ClaimUntil);
                    Mix(ref map, pile.Gold);
                    Mix(ref map, pile.BodyOf.GetHashCode()); // whose body (K5.4a)
                    for (int st = 0; st < pile.Count; st++)
                    {
                        var stack = pile.StackAt(st);
                        Mix(ref map, (int)stack.Type);
                        Mix(ref map, (int)stack.Quantity);
                        Mix(ref map, (int)stack.Quality);
                        Mix(ref map, (int)stack.Durability);
                    }
                }
            }

            Mix(ref total, economy);
            Mix(ref total, bounties);
            Mix(ref total, map);
            Mix(ref total, groups);
            // Multi-floor & Victory (Epic 12, D1.2): mixed only on Floor 2+ or after RunVictory so Floor 1 golden hashes remain exact.
            if (host != null && host.CurrentFloorIndex > 1) Mix(ref total, (ulong)host.CurrentFloorIndex);
            if (sim != null && (sim.WorldFlags & WorldFlags.RunVictory) != 0) Mix(ref total, (ulong)sim.WorldFlags);
            sample.Economy = economy;
            sample.Bounties = bounties;
            sample.Map = map;
            sample.Groups = groups;
            sample.Total = total;
            return sample;
        }

        private static long Quantize(float value, float scale) => (long)SimMath.Round(value * scale);

        private static void Mix(ref ulong h, ulong value)
        {
            for (int i = 0; i < 8; i++)
            {
                h ^= (value >> (i * 8)) & 0xFF;
                h *= Prime;
            }
        }

        private static void Mix(ref ulong h, long value) => Mix(ref h, unchecked((ulong)value));
        private static void Mix(ref ulong h, int value) => Mix(ref h, unchecked((ulong)(long)value));
        private static void Mix(ref ulong h, uint value) => Mix(ref h, (ulong)value);

        private static void Mix(ref ulong h, string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                h ^= value[i];
                h *= Prime;
            }
        }
    }
}
