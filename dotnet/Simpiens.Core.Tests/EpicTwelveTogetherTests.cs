using System;
using System.Collections.Generic;
using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Hosting;
using Simpiens.Intervention;
using Simpiens.Simulation;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Descent;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Guild;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.World;
using Simpiens.Testing.Environment;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Epic 12 Plan 4 (<c>D4.1</c>) — The full multi-floor campaign gate: proves Floor 1 -> Gatekeeper breach ->
    /// one-way Descent -> Floor 2 crafting/scouting/hazards -> Warden of the Deep -> Run Victory emerges live
    /// using strictly typed player commands (zero direct state injections), with continuous double-entry ledger
    /// conservation, Guild Scout expedition execution, and format-20 save/load determinism.
    /// </summary>
    public class EpicTwelveTogetherTests
    {
        private static readonly ulong CampaignSeed = ScenarioSeed.Or(13); // proven Gatekeeper breach seed from GateScenarioTests
        private const uint Reserve = 150u;

        private static IPlayerInterventionService Commands(LocalSimulation sim)
            => (IPlayerInterventionService)sim.Services.GetService(typeof(IPlayerInterventionService));

        private static void AssertLedgerConserved(LocalSimulation sim, string when)
        {
            uint stallGold = sim.Simulation.ActiveStalls.Count > 0 ? sim.Simulation.ActiveStalls[0].TreasuryGold : 0u;
            uint agentGold = 0u;
            for (int i = 0; i < sim.Host.CrawlerStates.Count; i++)
            {
                var st = sim.Host.CrawlerStates[i];
                if (st != null && st.Inventory != null && st.Inventory.Gold > 0)
                    agentGold += (uint)st.Inventory.Gold;
            }
            uint tillGold = sim.Simulation.Businesses?.TotalTill ?? 0u;
            bool ok = sim.Simulation.EconomyLedger.ValidateConservation(stallGold, agentGold, tillGold, out int discrepancy);
            Assert.True(ok, $"{when}: ledger conservation violated by {discrepancy}g (stall={stallGold}, agents={agentGold}, tills={tillGold}, escrow={sim.Simulation.EconomyLedger.TotalEscrowGold}, ground={sim.Simulation.EconomyLedger.TotalGroundGold}, faucets={sim.Simulation.EconomyLedger.TotalFaucetedGold}, sinks={sim.Simulation.EconomyLedger.TotalSinkedGold})");
        }

        [Fact]
        public void EpicTwelveTogether()
        {
            using var sim = LocalSimulation.Create(CampaignSeed);
            sim.Respawn(OutpostSession.SessionId);
            var commands = Commands(sim);
            var watch = new OutpostWatch(sim);

            // --- Floor 1: strictly typed player commands ---
            var f1Forge = new WorkshopPlayer(sim, StationKind.Forge, ItemType.IronBlade, batch: 4, reserve: Reserve);
            f1Forge.Also(ItemType.RingCoat, keep: 4);
            var f1Still = new WorkshopPlayer(sim, StationKind.Still, ItemType.HealingDraught, batch: 2, reserve: Reserve);
            var f1Decor = new DecorPlayer(sim, Floor1Layout.TavernHall, reserve: 80u);
            var f1Guild = new GuildPlayer(sim, targetSize: 4, reserve: Reserve);
            f1Guild.SendClears(new[] { CreatureKind.CaveSpinner, CreatureKind.Gatekeeper }, RetreatRule.Steady, draughts: 2, stockpile: 8);

            commands.QueueInfluence(InfluenceEvent.CreatePostBounty("Campaign",
                new PostBountyCommand(0, BountyType.ScoutSector, Floor1Layout.OldStairSectorId, ItemType.None, 1, 40, DayClock.Hours(48))));

            long f1Horizon = 18L * DayClock.TicksPerDay;
            while (sim.Clock.CurrentTick < f1Horizon && (sim.Simulation.WorldFlags & WorldFlags.GateBreached) == 0)
            {
                watch.Run(1);
            }
            Assert.True((sim.Simulation.WorldFlags & WorldFlags.GateBreached) != 0,
                $"Floor 1 Gatekeeper must be breached naturally within 18 days (tick={sim.Clock.CurrentTick}, deaths={watch.Deaths}, dispatches={f1Guild.Dispatches}).");
            AssertLedgerConserved(sim, "Floor 1 breach");

            // Preview descent and verify pre-descent format-20 save
            Assert.True(sim.Host.TryBuildDescentPlan(out var plan, out string planErr), planErr);
            Assert.True(plan.Descending.Any(c => c.Role == DescentRole.GuildMember), "Descending roster must include Guild members.");
            Assert.True(plan.SalvageRefundGold > 0u, "50% salvage refund must cover player-built stations and/or decor.");

            byte[] preDescentBytes = SaveFile.Encode(sim.Host.Capture());
            Assert.True(SaveFile.TryDecode(preDescentBytes, out var preDecoded, out string preDecErr), preDecErr);
            Assert.Equal(20, preDecoded.Header.FormatVersion);
            Assert.Equal(1, preDecoded.Header.FloorIndex);

            int preStock = 0;
            for (int g = 0; g < TradeStallData.GoodsCapacity; g++)
            {
                var good = sim.Simulation.ActiveStalls[0].GoodAt(g);
                if (good.Item != ItemType.None) preStock += good.Stock;
            }
            long preTick = sim.Clock.CurrentTick;
            uint preTreasury = sim.Simulation.ActiveStalls[0].TreasuryGold;

            // Stop Floor 1 players before issuing Descend command
            f1Forge.Stop();
            f1Still.Stop();
            f1Decor.Stop();
            f1Guild.Stop();

            commands.QueueInfluence(InfluenceEvent.CreateDescend("Campaign"));
            watch.Run(1);

            // --- Post-Descent invariants on Floor 2 ---
            Assert.Equal(2, sim.Host.CurrentFloorIndex);
            Assert.Same(Floor2Layout.Definition, sim.Host.ActiveMap);
            Assert.Equal(preTick + 1, sim.Clock.CurrentTick);
            Assert.Equal(preTreasury + plan.OpenBountyRefundGold + plan.SalvageRefundGold, sim.Simulation.ActiveStalls[0].TreasuryGold);
            Assert.Equal(1, sim.Simulation.RunStats.FloorsCleared);
            Assert.Equal(plan.SalvageRefundGold, sim.Simulation.RunStats.TotalSalvageRefundGold);
            Assert.Contains(sim.Host.CrawlerNames, n => n.StartsWith("SwarmAgent_F2_", StringComparison.Ordinal));
            AssertLedgerConserved(sim, "Immediately after Floor 2 descent");

            int postStock = 0;
            for (int g = 0; g < TradeStallData.GoodsCapacity; g++)
            {
                var good = sim.Simulation.ActiveStalls[0].GoodAt(g);
                if (good.Item != ItemType.None) postStock += good.Stock;
            }
            Assert.Equal(preStock, postStock);

            // --- Floor 2: strictly typed player commands (crafting, Guild Scout order, Frost Cistern gather, clears) ---
            var f2Forge = new WorkshopPlayer(sim, StationKind.Forge, ItemType.IronBlade, batch: 2, reserve: Reserve, maxStock: 4);
            f2Forge.Also(ItemType.DarkstoneBlade, keep: 4);
            f2Forge.Also(ItemType.DarkstonePlate, keep: 4);
            f2Forge.Also(ItemType.WarmCloak, keep: 4);
            f2Forge.Also(ItemType.RingCoat, keep: 4);
            var f2Still = new WorkshopPlayer(sim, StationKind.Still, ItemType.GreaterDraught, batch: 2, reserve: Reserve, maxStock: 10);
            f2Still.Also(ItemType.HealingDraught, keep: 4);

            // Post Scout bounties on Crypt Catacombs & Deep Sanctum (leave ObsidianVein uncharted so SanctumGuard is the sole ObsidianGolem on approach)
            commands.QueueInfluence(InfluenceEvent.CreatePostBounty("Campaign",
                new PostBountyCommand(0, BountyType.ScoutSector, Floor2Layout.CryptCatacombsSectorId, ItemType.None, 1, 45, DayClock.Hours(96))));
            commands.QueueInfluence(InfluenceEvent.CreatePostBounty("Campaign",
                new PostBountyCommand(0, BountyType.ScoutSector, Floor2Layout.DeepSanctumSectorId, ItemType.None, 1, 60, DayClock.Hours(144))));

            // Dispatch a typed 2-member Guild Scout order before starting the clear loop
            bool scoutDispatched = false;
            bool midFloor2SaveChecked = false;
            var guild = sim.Simulation.Guild;
            long f2Horizon = sim.Clock.CurrentTick + 30L * DayClock.TicksPerDay;
            EntityId[] pair = new EntityId[2];
            int golemClears = 0, wardenAttempts = 0;
            float lowestWardenHp = float.MaxValue;
            bool p1WasOut = false;

            GuildPlayer f2Guild = null;
            while (sim.Clock.CurrentTick < f2Horizon && (sim.Simulation.WorldFlags & WorldFlags.RunVictory) == 0)
            {
                if (!scoutDispatched && guild.Members.Count >= 2 && !guild.Parties[0].IsOut)
                {
                    byte scoutSector = !sim.Sectors.IsExplored(Floor2Layout.DeepSanctumSectorId) ? Floor2Layout.DeepSanctumSectorId
                        : !sim.Sectors.IsExplored(Floor2Layout.CryptCatacombsSectorId) ? Floor2Layout.CryptCatacombsSectorId
                        : (byte)0;
                    if (scoutSector != 0)
                    {
                        pair[0] = guild.Members[0].CrawlerId;
                        pair[1] = guild.Members[1].CrawlerId;
                        commands.QueueInfluence(InfluenceEvent.CreateFormParty("Campaign", new FormPartyCommand(1, pair)));
                        watch.Run(1);
                        var order = new DispatchExpeditionCommand(1, scoutSector, 1, RetreatRule.Steady, draughts: 0, kind: ExpeditionKind.Scout);
                        commands.QueueInfluence(InfluenceEvent.CreateDispatchExpedition("Campaign", order));
                        watch.Run(1);
                        scoutDispatched = guild.Parties[0].IsOut && guild.Parties[0].Expedition.Kind == ExpeditionKind.Scout;
                    }
                }
                else if (scoutDispatched && f2Guild == null && !guild.Parties[0].IsOut)
                {
                    f2Guild = new GuildPlayer(sim, targetSize: 8, reserve: Reserve);
                    f2Guild.SendClears(new[] { CreatureKind.ObsidianGolem, CreatureKind.WardenOfTheDeep }, RetreatRule.Steady, draughts: 2, stockpile: 8);
                    f2Guild.SendSecondParty(Floor2Layout.FrostCisternSectorId, goal: 4, RetreatRule.Steady, outfit: true, draughts: 1);
                }

                // Track Floor 2 lair clears and lowest Warden HP reached
                var p1 = guild.Parties[0];
                if (p1.IsOut && !p1WasOut && p1.Expedition.IsClear)
                {
                    var lairDef = sim.Simulation.Creatures.Lairs[p1.Expedition.LairIndex].Definition;
                    if (lairDef.Kind == CreatureKind.ObsidianGolem) golemClears++;
                    else if (lairDef.GuardsGate) wardenAttempts++;
                }
                if (p1.IsOut && p1.Expedition.IsClear && sim.Simulation.Creatures.Lairs[p1.Expedition.LairIndex].Definition.GuardsGate)
                {
                    var wl = sim.Simulation.Creatures.Lairs[p1.Expedition.LairIndex];
                    if (wl.MemberIn(0) != default && sim.Simulation.Creatures.TryGet(wl.MemberIn(0), out var wardenNow))
                        lowestWardenHp = Math.Min(lowestWardenHp, wardenNow.Health);
                }
                p1WasOut = p1.IsOut;

                // Mid-Floor-2 byte-identical format-20 save/load + +300-tick determinism check
                if (!midFloor2SaveChecked && sim.Sectors.IsExplored(Floor2Layout.DeepSanctumSectorId) && sim.Simulation.Workshops.IndexOf(StationKind.Forge) is int fIdx && fIdx >= 0 && sim.Simulation.Workshops[fIdx].Built)
                {
                    VerifySaveRoundTripAndDeterminism(sim, extraTicks: 300);
                    midFloor2SaveChecked = true;
                }

                watch.Run(1);
                if (sim.Clock.CurrentTick % 500 == 0)
                    AssertLedgerConserved(sim, $"Floor 2 tick {sim.Clock.CurrentTick}");
            }

            watch.Finish();

            Assert.True(scoutDispatched, "Campaign must dispatch at least one typed 1-2 member Guild Scout order on Floor 2.");
            var stallEnd = sim.Simulation.ActiveStalls[0];
            var wardenLair = sim.Simulation.Creatures.Lairs.FirstOrDefault(l => l.Definition.GuardsGate);
            float wardenHp = wardenLair != null && wardenLair.MemberIn(0) != default && sim.Simulation.Creatures.TryGet(wardenLair.MemberIn(0), out var wNow) ? wNow.Health : 0f;
            int draughtStock = stallEnd.SellStockOf(ItemType.HealingDraught) + stallEnd.SellStockOf(ItemType.GreaterDraught);
            int glowStock = stallEnd.StockOf(ItemType.Glowstone);
            int darkstoneArmed = guild.Members.Count(m => sim.Host.CrawlerStates.FirstOrDefault(c => c.AgentId == m.CrawlerId)?.Inventory?.GetEquipped(EquipmentSlot.Weapon).Type == ItemType.DarkstoneBlade);
            int darkstoneArmoured = guild.Members.Count(m => sim.Host.CrawlerStates.FirstOrDefault(c => c.AgentId == m.CrawlerId)?.Inventory?.GetEquipped(EquipmentSlot.Body).Type == ItemType.DarkstonePlate);
            Assert.True((sim.Simulation.WorldFlags & WorldFlags.RunVictory) != 0,
                $"Floor 2 Warden of the Deep must be defeated naturally within 30 days on Floor 2 (tick={sim.Clock.CurrentTick}, " +
                $"treasury={stallEnd.TreasuryGold}g, guild={guild.Members.Count}, p1={f2Guild?.DispatchesOf(1) ?? 0} [golem={golemClears}, warden={wardenAttempts}, lowestHp={(lowestWardenHp < float.MaxValue ? lowestWardenHp.ToString("0") : "unseen")}], " +
                $"p2={f2Guild?.DispatchesOf(2) ?? 0}, forge={f2Forge.Orders}/{f2Forge.AlsoOrders}, still={f2Still.Orders}/{f2Still.AlsoOrders}, " +
                $"draughts={draughtStock}, glowstone={glowStock}, darkstoneBlade={darkstoneArmed}, darkstonePlate={darkstoneArmoured}, " +
                $"wardenHp={wardenHp:0}, sanctumExplored={sim.Sectors.IsExplored(Floor2Layout.DeepSanctumSectorId)}, deaths={watch.Deaths}).");
            Assert.True(midFloor2SaveChecked, "Mid-Floor-2 format-20 save/load determinism check must execute.");

            // --- Campaign closure assertions ---
            var stats = sim.Simulation.RunStats;
            Assert.Equal(2, stats.FloorsCleared);
            Assert.True(stats.BossesSlain >= 2, $"Expected >= 2 bosses slain, got {stats.BossesSlain}.");
            Assert.Contains(stats.SlainLegends, s => s.Kind == CreatureKind.Gatekeeper && s.FloorIndex == 1 && s.IsBoss);
            Assert.Contains(stats.SlainLegends, s => s.Kind == CreatureKind.WardenOfTheDeep && s.FloorIndex == 2 && s.IsBoss);
            Assert.Contains(stats.Milestones, m => m.Kind == FloorMilestoneKind.GateBreached);
            Assert.Contains(stats.Milestones, m => m.Kind == FloorMilestoneKind.Descended);
            Assert.Contains(stats.Milestones, m => m.Kind == FloorMilestoneKind.FloorArrived);
            Assert.Contains(stats.Milestones, m => m.Kind == FloorMilestoneKind.BossSlain);
            Assert.Contains(stats.Milestones, m => m.Kind == FloorMilestoneKind.Victory);

            AssertLedgerConserved(sim, "Campaign victory");
            Assert.Equal(0, watch.IntentFaults);
            Assert.Equal(0, watch.FogLeaks);

            // Post-victory format-20 save/load preserves RunVictory and RunStats byte-identically
            byte[] victoryBytes = SaveFile.Encode(sim.Host.Capture());
            Assert.True(SaveFile.TryReadPreview(victoryBytes, out var victoryPreview, out string vpErr), vpErr);
            Assert.True(victoryPreview.RunVictory);
            Assert.Equal(2, victoryPreview.FloorIndex);

            using var restored = LocalSimulation.Create(CampaignSeed);
            restored.Respawn(OutpostSession.SessionId);
            Assert.True(SaveFile.TryDecode(victoryBytes, out var vDecoded, out string vdErr), vdErr);
            Assert.True(restored.Host.TryRestore(vDecoded, out string vrErr), vrErr);
            Assert.True((restored.Simulation.WorldFlags & WorldFlags.RunVictory) != 0);
            Assert.Equal(victoryBytes, SaveFile.Encode(restored.Host.Capture()));
            Assert.Equal(stats.FloorsCleared, restored.Simulation.RunStats.FloorsCleared);
            Assert.Equal(stats.BossesSlain, restored.Simulation.RunStats.BossesSlain);
        }

        [Fact]
        public void MultiFloorSaveLoadDeterminismAndFormat19Rejection()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(20);

            // Quick descent check on Floor 2 -> save -> reload -> +600 ticks exact WorldStateHash match
            var service = sim.Simulation.Creatures;
            var web = service.Lairs.First(l => l.Definition.Key == Floor1Layout.SpinnerWeb);
            for (int slot = 0; slot < web.Pack; slot++)
                if (web.MemberIn(slot) != default) service.Slay((ICreatureWorld)sim.Simulation, web.MemberIn(slot), (uint)sim.Clock.CurrentTick);
            var gate = service.Lairs.First(l => l.Definition.GuardsGate);
            Assert.True(service.TryGet(gate.MemberIn(0), out var keeper));
            keeper.Health = 1f;
            var hero = sim.Host.CrawlerStates.First(c => !c.IsDrifter);
            var heroEntity = sim.Registry.GetEntity(hero.AgentId);
            for (int t = 0; t < 200 && (sim.Simulation.WorldFlags & WorldFlags.GateBreached) == 0; t++)
            {
                hero.Position = keeper.Position + new Vec2(1.3f, 0f);
                hero.NextSwingAt = 0;
                service.AskSwing(heroEntity, keeper.Id);
                sim.Step(1);
            }
            Assert.True((sim.Simulation.WorldFlags & WorldFlags.GateBreached) != 0);

            Commands(sim).QueueInfluence(InfluenceEvent.CreateDescend("Test"));
            sim.Step(10);
            Assert.Equal(2, sim.Host.CurrentFloorIndex);

            byte[] encoded = SaveFile.Encode(sim.Host.Capture());
            Assert.True(SaveFile.TryReadPreview(encoded, out var preview, out string pErr), pErr);
            Assert.Equal(20, preview.FormatVersion);
            Assert.Equal(2, preview.FloorIndex);
            Assert.False(preview.RunVictory);
            Assert.Equal(FloorCatalog.Floor2Id, preview.FloorId);

            long saveTick = sim.Clock.CurrentTick;
            var savedHash = WorldStateHash.Capture(saveTick, sim.Host, sim.Simulation, sim.Sectors, includeWork: false);
            using var restoredA = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            restoredA.Respawn(OutpostSession.SessionId);
            Assert.True(SaveFile.TryDecode(encoded, out var decodedA, out string dErrA), dErrA);
            Assert.True(restoredA.Host.TryRestore(decodedA, out string rErrA), rErrA);
            var restoredAtSave = WorldStateHash.Capture(saveTick, restoredA.Host, restoredA.Simulation, restoredA.Sectors, includeWork: false);
            Assert.True(savedHash.Total == restoredAtSave.Total, savedHash.DescribeDifference(restoredAtSave));

            using var restoredB = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            restoredB.Respawn(OutpostSession.SessionId);
            Assert.True(SaveFile.TryDecode(encoded, out var decodedB, out string dErrB), dErrB);
            Assert.True(restoredB.Host.TryRestore(decodedB, out string rErrB), rErrB);

            restoredA.Step(600);
            restoredB.Step(600);
            var h1 = WorldStateHash.Capture(saveTick + 600, restoredA.Host, restoredA.Simulation, restoredA.Sectors, includeWork: false);
            var h2 = WorldStateHash.Capture(saveTick + 600, restoredB.Host, restoredB.Simulation, restoredB.Sectors, includeWork: false);
            Assert.True(h1.Total == h2.Total, h1.DescribeDifference(h2));

            // Format 19 payload rejected cleanly
            var legacy = SaveSerializer.Deserialize<SessionSave>(SaveSerializer.Serialize(decodedA));
            legacy.Header.FormatVersion = 19;
            Assert.False(restoredA.Host.TryRestore(legacy, out string legacyErr));
            Assert.Contains("format 19", legacyErr);
        }

        private static void VerifySaveRoundTripAndDeterminism(LocalSimulation sim, int extraTicks)
        {
            long saveTick = sim.Clock.CurrentTick;
            byte[] encoded = SaveFile.Encode(sim.Host.Capture());
            var savedHash = WorldStateHash.Capture(saveTick, sim.Host, sim.Simulation, sim.Sectors, includeWork: false);

            using var restoredA = LocalSimulation.Create(sim.Simulation.Seed);
            restoredA.Respawn(OutpostSession.SessionId);
            Assert.True(SaveFile.TryDecode(encoded, out var decodedA, out string dErrA), dErrA);
            Assert.True(restoredA.Host.TryRestore(decodedA, out string rErrA), rErrA);
            Assert.Equal(encoded, SaveFile.Encode(restoredA.Host.Capture()));
            var atSave = WorldStateHash.Capture(saveTick, restoredA.Host, restoredA.Simulation, restoredA.Sectors, includeWork: false);
            Assert.True(savedHash.Total == atSave.Total, savedHash.DescribeDifference(atSave));

            using var restoredB = LocalSimulation.Create(sim.Simulation.Seed);
            restoredB.Respawn(OutpostSession.SessionId);
            Assert.True(SaveFile.TryDecode(encoded, out var decodedB, out string dErrB), dErrB);
            Assert.True(restoredB.Host.TryRestore(decodedB, out string rErrB), rErrB);

            restoredA.Step(extraTicks);
            restoredB.Step(extraTicks);
            var hA = WorldStateHash.Capture(saveTick + extraTicks, restoredA.Host, restoredA.Simulation, restoredA.Sectors, includeWork: false);
            var hB = WorldStateHash.Capture(saveTick + extraTicks, restoredB.Host, restoredB.Simulation, restoredB.Sectors, includeWork: false);
            Assert.True(hA.Total == hB.Total, hA.DescribeDifference(hB));
        }
    }
}
