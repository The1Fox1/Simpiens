using System;
using System.Collections.Generic;
using Simpiens.Simulation;
using Simpiens.Core.Session.Layouts;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.Workshops;

namespace Simpiens.Testing.Economy
{
    /// <summary>
    /// The player decorates (Epic PLACES plan 4, E.5, D6): a piece bought for a free slot it fits, paid from the stall's treasury
    /// into the Decor sink, its building's beauty computed again; every refusal (no such slot or kind, a piece that doesn't fit, a
    /// slot taken, no stall, a treasury short) changing nothing; a piece taken out with no refund; decor's prices; and a save's
    /// decor checked against the map before a load. Runs as a test (ValidatorTests).
    /// </summary>
    public class DecorCommandValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[DecorCommandValidator] Beginning decor command validation...");
            ValidatePrices();
            ValidateABuy();
            ValidateRefusals();
            ValidateATakeOut();
            ValidateASavesDecor();
            TestLog.Log("<color=green>[DecorCommandValidator] ALL 5 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void ValidatePrices()
        {
            var tuning = DecorTuning.Default;
            foreach (var row in DecorTable.All) Assert(tuning.PriceOf(row.Kind) > 0, $"{row.Kind} has a price.");
            Assert(tuning.PriceOf(DecorKind.None) == 0 && tuning.PriceOf((DecorKind)200) == 0, "No kind, or one past the table, has none.");
            Assert(tuning.WithPrice(DecorKind.Rug, 99).PriceOf(DecorKind.Rug) == 99 && tuning.PriceOf(DecorKind.Rug) == 45, "A copy changes a price; the default keeps its own.");
            Assert(EconomyTuning.Default.WithDecor(tuning.WithPrice(DecorKind.Rug, 0)).Decor.PriceOf(DecorKind.Rug) == 0 && EconomyTuning.Default.Decor.PriceOf(DecorKind.Rug) == 45,
                "A session's economy carries decor's prices.");
            TestLog.Log("[PASS] Test 1: Decor's prices: every kind priced, a copy's own, carried by the session's economy.");
        }

        private void ValidateABuy()
        {
            var map = Floor1Layout.Definition;
            var host = new Host(300u);
            var decor = new DecorService().Follow(map);
            int west = Slot(map, "tavern.decor.west"), tavern = map.DecorSlots[west].Building;
            int before = decor.BeautyOf(tavern);
            Assert(decor.CanPlace(host, west, DecorKind.Trophy) == DecorRules.Check.Ok, "A trophy may go up on the tavern hall's empty west wall.");
            Assert(decor.Place(host, west, DecorKind.Trophy, 10u) == DecorRules.Check.Ok, "It is bought.");
            Assert(decor.PieceIn(west) == DecorKind.Trophy && host.Stalls[0].TreasuryGold == 240u && host.Ledger.GetSinkTotal(DecorService.SinkName) == 60u,
                $"The trophy stands, the treasury paid 60g ({host.Stalls[0].TreasuryGold}g left) and the gold left as the Decor sink ({host.Ledger.GetSinkTotal(DecorService.SinkName)}g).");
            Assert(decor.BeautyOf(tavern) > before, $"The tavern hall's beauty is computed again: {before} to {decor.BeautyOf(tavern)}.");
            int corner = Slot(map, "tavern.decor.corner"), east = Slot(map, "tavern.decor.east");
            decor.Place(host, corner, DecorKind.Plant, 11u);
            decor.Place(host, east, DecorKind.Torch, 12u);
            Assert(decor.BeautyOf(tavern) >= PlaceRules.Pleasant, $"Its three empty slots filled, the tavern hall is pleasant ({decor.BeautyOf(tavern)}).");
            Assert(decor.VenueBeauty(VenueOf(map, Floor1Layout.TavernVenue)) == decor.BeautyOf(tavern), "Its venue is as pleasant.");
            TestLog.Log($"[PASS] Test 2: A buy: the piece stands, the treasury pays into the Decor sink, the beauty rises; the tavern hall's three empty slots make it pleasant ({decor.BeautyOf(tavern)}).");
        }

        private void ValidateRefusals()
        {
            var map = Floor1Layout.Definition;
            var decor = new DecorService().Follow(map);
            var host = new Host(300u);
            int west = Slot(map, "tavern.decor.west"), rug = Slot(map, "tavern.decor.rug");
            void Refused(DecorRules.Check expected, Host h, int slot, DecorKind kind, string what)
            {
                uint gold = h.Stalls.Count > 0 ? h.Stalls[0].TreasuryGold : 0u;
                var piece = decor.PieceIn(slot);
                var check = decor.Place(h, slot, kind, 1u);
                Assert(check == expected, $"{what}: {expected} ({check}).");
                Assert(decor.PieceIn(slot) == piece && (h.Stalls.Count == 0 || h.Stalls[0].TreasuryGold == gold) && h.Ledger.GetSinkTotal(DecorService.SinkName) == 0u, $"{what} changes nothing.");
                Assert(DecorRules.Describe(check, kind, 60).Length > 0, $"{what} is explained.");
            }
            Refused(DecorRules.Check.NoSuchSlot, host, 99, DecorKind.Lantern, "A slot the map hasn't");
            Refused(DecorRules.Check.NoSuchKind, host, west, DecorKind.None, "No kind");
            Refused(DecorRules.Check.NoSuchKind, new Host(300u, EconomyTuning.Default.WithDecor(DecorTuning.Default.WithPrice(DecorKind.Trophy, 0))), west, DecorKind.Trophy, "A kind that can't be bought");
            Refused(DecorRules.Check.DoesNotFit, host, west, DecorKind.Rug, "A rug on a wall");
            Refused(DecorRules.Check.SlotTaken, host, rug, DecorKind.Plant, "A slot that holds a piece");
            Refused(DecorRules.Check.NoStall, new Host(null), west, DecorKind.Lantern, "No stall");
            Refused(DecorRules.Check.CannotAfford, new Host(59u), west, DecorKind.Trophy, "A treasury short of the price");
            Assert(DecorRules.Describe(DecorRules.Check.Ok).Length == 0, "Ok needs no words.");
            TestLog.Log("[PASS] Test 3: Every refusal changes nothing and is explained.");
        }

        private void ValidateATakeOut()
        {
            var map = Floor1Layout.Definition;
            var decor = new DecorService().Follow(map);
            int door = Slot(map, "tavern.decor.door"), west = Slot(map, "tavern.decor.west"), tavern = map.DecorSlots[door].Building;
            int before = decor.BeautyOf(tavern), worth = PlaceRules.PiecesBeauty(map, tavern, decor.Pieces);
            Assert(decor.TakeOut(door, 5u) == DecorRules.Check.Ok && decor.PieceIn(door) == DecorKind.None, "The lantern by the tavern's door is taken out.");
            Assert(PlaceRules.PiecesBeauty(map, tavern, decor.Pieces) == worth - 2, "The hall's pieces are worth a lantern less.");
            int rug = Slot(map, "tavern.decor.rug");
            decor.TakeOut(rug, 5u);
            Assert(decor.BeautyOf(tavern) < before, $"With its rug out too, its beauty is computed again ({before} to {decor.BeautyOf(tavern)}).");
            Assert(decor.TakeOut(door, 6u) == DecorRules.Check.SlotEmpty && decor.TakeOut(west, 6u) == DecorRules.Check.SlotEmpty && decor.TakeOut(99, 6u) == DecorRules.Check.NoSuchSlot,
                "Nothing to take out of an empty slot, nor of one the map hasn't.");
            var host = new Host(100u);
            Assert(decor.Place(host, door, DecorKind.Lantern, 7u) == DecorRules.Check.Ok && host.Stalls[0].TreasuryGold == 75u, "A slot emptied takes a piece again, bought anew: no refund was given.");
            TestLog.Log("[PASS] Test 4: A take-out: the piece gone with no refund, the beauty computed again; nothing to take from an empty slot.");
        }

        private void ValidateASavesDecor()
        {
            var map = Floor1Layout.Definition;
            int west = Slot(map, "tavern.decor.west"), rug = Slot(map, "tavern.decor.rug");
            var pieces = new byte[map.DecorSlots.Count];
            for (int i = 0; i < pieces.Length; i++) pieces[i] = (byte)map.DecorSlots[i].Piece;
            Assert(DecorService.Check(new DecorSave { Pieces = pieces }, map) == null && DecorService.Check(null, map) == null, "The map's own pieces fit; a save with no decor block fits.");
            Assert(DecorService.Check(new DecorSave { Pieces = new byte[pieces.Length + 1] }, map) != null, "A save with another count of slots doesn't fit.");
            var odd = (byte[])pieces.Clone();
            odd[west] = 200;
            Assert(DecorService.Check(new DecorSave { Pieces = odd }, map) != null, "A kind this game hasn't doesn't fit.");
            var misplaced = (byte[])pieces.Clone();
            misplaced[west] = (byte)DecorKind.Rug;
            Assert(DecorService.Check(new DecorSave { Pieces = misplaced }, map) != null, "A rug on a wall doesn't fit.");

            var decor = new DecorService().Follow(map);
            decor.TakeOut(rug, 1u);
            decor.Place(new Host(300u), west, DecorKind.Banner, 2u);
            var save = new DecorSave();
            decor.CaptureTo(save);
            var bytes = SaveSerializer.Serialize(save);
            var back = new DecorService().Follow(map);
            back.RestoreFrom(SaveSerializer.Deserialize<DecorSave>(bytes));
            var again = new DecorSave();
            back.CaptureTo(again);
            var second = SaveSerializer.Serialize(again);
            Assert(bytes.Length == second.Length && bytes.AsSpan().SequenceEqual(second), "The decor restored from its save captures the same bytes.");
            Assert(back.PieceIn(rug) == DecorKind.None && back.PieceIn(west) == DecorKind.Banner && back.BeautyOf(map.DecorSlots[west].Building) == decor.BeautyOf(map.DecorSlots[west].Building),
                "The rug taken out stays out, the banner bought stands, and the beauty is computed again.");
            back.RestoreFrom(null);
            Assert(back.PieceIn(rug) == DecorKind.Rug && back.PieceIn(west) == DecorKind.None, "A save with no decor block keeps the map's first pieces.");
            TestLog.Log("[PASS] Test 5: A save's decor: checked against the map before a load, restored to the same bytes with the beauty computed again.");
        }

        private static int Slot(Simpiens.Simulation.World.MapDefinition map, string key)
        {
            for (int i = 0; i < map.DecorSlots.Count; i++) if (map.DecorSlots[i].Key == key) return i;
            throw new InvalidOperationException($"[DecorCommandValidator] FAILED: no slot '{key}'.");
        }

        private static int VenueOf(Simpiens.Simulation.World.MapDefinition map, string key)
        {
            for (int i = 0; i < map.Venues.Count; i++) if (map.Venues[i].Key == key) return i;
            throw new InvalidOperationException($"[DecorCommandValidator] FAILED: no venue '{key}'.");
        }

        /// <summary>A stall with <paramref name="treasury"/> in it (none for null), a ledger, and the session's economy.</summary>
        private sealed class Host : IWorkshopHost
        {
            public readonly List<TradeStallData> Stalls = new List<TradeStallData>(1);
            public readonly EconomyLedger Ledger = new EconomyLedger();
            private readonly EconomyTuning _economy;

            public Host(uint? treasury, EconomyTuning economy = null)
            {
                if (treasury.HasValue) Stalls.Add(new TradeStallData(new EntityId(1u, 0u, 0u, 1u), Vec2.Zero, treasuryGold: treasury.Value, interactionRadius: 2f));
                _economy = economy ?? EconomyTuning.Default;
            }

            public IReadOnlyList<TradeStallData> ActiveStalls => Stalls;
            public void Practise(Simpiens.Cognition.AgentState agent, in Simpiens.Simulation.Skills.SkillWork work, int experience, in Simpiens.Simulation.Skills.PracticeSource source) { }
            public IEconomyLedger EconomyLedger => Ledger;
            public Simpiens.Narrative.INarrativeChronicleService ChronicleService => null;
            public EconomyTuning Economy => _economy;
            public int GetSectorForPosition(Vec2 position) => 0;
            public IGroupRegistry Groups => null;
            public Simpiens.Simulation.Guild.GuildService Guild => null;
            public Simpiens.Simulation.Places.BusinessService Businesses => null;

            public bool TryGetCrawler(EntityId crawlerId, out Simpiens.Cognition.AgentState crawler)
            {
                crawler = null;
                return false;
            }

            public void UpdateStall(TradeStallData stall)
            {
                for (int i = 0; i < Stalls.Count; i++) if (Stalls[i].StallEntityId == stall.StallEntityId) Stalls[i] = stall;
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[DecorCommandValidator] FAILED: " + message);
        }
    }
}
