using System;
using System.Collections.Generic;
using System.Linq;
using Simpiens.Cognition;
using Simpiens.Cognition.Inventory;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Hosting;
using Simpiens.Intervention;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Guild;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.World;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Epic 12 Plan 2 (D2.5): Floor 2 ("The Sunken Galleries") geometry &amp; scarce food, BitingChill + WarmCloak,
    /// Tier-2 items/recipes/economy, Skill.Scouting + primer/techniques/callings, Guild Scout order, and WardenOfTheDeep Victory.
    /// </summary>
    public class FloorTwoAndScoutingTests
    {
        private static LocalSimulation Outpost()
        {
            var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(20);
            return sim;
        }

        private static IPlayerInterventionService Commands(LocalSimulation sim)
            => (IPlayerInterventionService)sim.Services.GetService(typeof(IPlayerInterventionService));

        private static void BreachFloor1AndDescend(LocalSimulation sim)
        {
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
            sim.Step(1);
            Assert.Equal(2, sim.Host.CurrentFloorIndex);
        }

        [Fact]
        public void Floor2LayoutPassesAllGeometryNavReachabilityAndLairValidators()
        {
            var map = Floor2Layout.Definition;
            Assert.Equal("Floor2", map.Name);
            Assert.NotEqual(SaveFingerprint.Of(Floor1Layout.Definition), SaveFingerprint.Of(map));

            var report = Simpiens.Testing.World.MapMeasure.Measure(map, Floor2Layout.PlazaSectorId);
            foreach (var zone in report.Zones)
                if (zone.Id != 0) Assert.True(zone.Walk >= 0f, $"{zone.Name} can be walked to from Sunken Plaza.");

            // Scarcer free food than Floor 1
            int f1Food = Floor1Layout.Definition.ResourceNodes.Count(n => n.Item == ItemType.Ration);
            int f2Food = map.ResourceNodes.Count(n => n.Item == ItemType.Ration);
            Assert.True(f2Food < f1Food, $"Expected scarcer food on Floor 2 ({f2Food} < {f1Food}).");
            Assert.Equal(2, f2Food);

            // BitingChill hazards, Tier-2 nodes, Floor 2 creatures & final boss gate
            Assert.True(map.Sectors.Count(s => s.Hazard.Kind == HazardKind.BitingChill) >= 3);
            Assert.Contains(map.ResourceNodes, n => n.Item == ItemType.DarkstoneOre);
            Assert.Contains(map.ResourceNodes, n => n.Item == ItemType.PaleMoss);
            Assert.Contains(map.Lairs, l => l.Kind == CreatureKind.CryptStalker);
            Assert.Contains(map.Lairs, l => l.Kind == CreatureKind.ObsidianGolem);
            Assert.Contains(map.Lairs, l => l.Kind == CreatureKind.WardenOfTheDeep && l.GuardsGate);

            // Live spawn on Floor 2 succeeds with all stations, buildings, lairs, and POIs intact
            using var sim = Outpost();
            BreachFloor1AndDescend(sim);
            Assert.Same(map, sim.Host.ActiveMap);
            Assert.Contains(sim.Simulation.Creatures.Lairs, l => l.Definition.Kind == CreatureKind.WardenOfTheDeep);
            Assert.True(sim.Simulation.ActiveStalls[0].Trades(ItemType.DarkstoneOre));
            Assert.True(sim.Simulation.ActiveStalls[0].Trades(ItemType.PaleMoss));
            Assert.True(sim.Simulation.ActiveStalls[0].Trades(ItemType.WarmCloak));
            Assert.True(sim.Simulation.ActiveStalls[0].Trades(ItemType.WardenCore));
        }

        [Fact]
        public void BitingChillHazardAndWarmCloakResistanceWorkEndToEnd()
        {
            Assert.Equal(StatKind.ChillResistance, CrawlerStats.StatAgainst(HazardKind.BitingChill));
            var inv = new AgentInventory(4, 0);
            Assert.Equal(0f, CrawlerStats.HazardResistance(inv, HazardKind.BitingChill));

            var cloak = new ItemInstance(ItemType.WarmCloak, 1, 75, quality: Grades.Standard, durability: 1800);
            Assert.True(inv.TryEquip(cloak));
            Assert.Equal(0.75f, CrawlerStats.HazardResistance(inv, HazardKind.BitingChill), 3);

            // Live chill damage reduction inside Frost Cistern on Floor 2
            using var sim = Outpost();
            BreachFloor1AndDescend(sim);
            var cistern = Floor2Layout.Definition.Sectors.First(s => s.Id == Floor2Layout.FrostCisternSectorId);
            var spot = cistern.Part(0).Center;
            var crawlers = sim.Host.CrawlerStates.Where(c => !c.IsDrifter).Take(2).ToList();
            var bare = crawlers[0];
            var cloaked = crawlers[1];
            bare.Position = spot;
            cloaked.Position = spot;
            bare.Health = 100f;
            cloaked.Health = 100f;
            cloaked.Inventory.TryEquip(new ItemInstance(ItemType.WarmCloak, 1, 75, quality: Grades.Standard, durability: 1800));
            sim.Step(10); // 1 second

            float bareLoss = 100f - bare.Health;
            float cloakedLoss = 100f - cloaked.Health;
            Assert.True(bareLoss > 0.5f, $"Bare crawler must take BitingChill damage ({bareLoss}).");
            Assert.True(cloakedLoss < bareLoss * 0.4f, $"WarmCloak must drastically cut BitingChill damage ({cloakedLoss} vs {bareLoss}).");
        }

        [Fact]
        public void Tier2ItemsRecipesAndFloor2EconomyWorkEndToEnd()
        {
            ItemType[] items =
            {
                ItemType.DarkstoneOre, ItemType.PaleMoss, ItemType.WarmCloak, ItemType.DarkstoneBlade,
                ItemType.DarkstonePlate, ItemType.Warbow, ItemType.GreaterDraught, ItemType.ScoutingPrimer, ItemType.WardenCore
            };
            foreach (var item in items) Assert.True(ItemCatalog.IsDefined(item), $"{item} must be defined.");

            Assert.NotNull(RecipeBook.For(ItemType.WarmCloak));
            Assert.NotNull(RecipeBook.For(ItemType.DarkstoneBlade));
            Assert.NotNull(RecipeBook.For(ItemType.DarkstonePlate));
            Assert.NotNull(RecipeBook.For(ItemType.Warbow));
            Assert.NotNull(RecipeBook.For(ItemType.GreaterDraught));

            // Floor 2 economy scales up prices/upkeep and keeps all Floor 1 + Floor 2 goods inside GoodsCapacity (48)
            var goods = new List<StallGood>(TradeStallData.GoodsCapacity);
            EconomyTuning.Floor2.StallGoods(goods);
            Assert.True(goods.Count <= TradeStallData.GoodsCapacity, $"Stall goods {goods.Count} exceeded capacity {TradeStallData.GoodsCapacity}.");
            Assert.True(EconomyTuning.Floor2.Supply.UpkeepPerVisit > EconomyTuning.Default.Supply.UpkeepPerVisit);
            Assert.True(EconomyTuning.Floor2.StartingGold > EconomyTuning.Default.StartingGold);
            Assert.Equal(StallRole.None, EconomyTuning.Default.Terms(ItemType.DarkstoneOre).StallRole);
            Assert.Equal(StallRole.Buys, EconomyTuning.Floor2.Terms(ItemType.DarkstoneOre).StallRole);
        }

        [Fact]
        public void SkillScoutingPrimerPracticeTechniquesAndCallingWorkEndToEnd()
        {
            Assert.True(SkillTable.IsDefined(Skill.Scouting));
            Assert.Equal(Skill.Scouting, SkillTable.SkillFor(SkillWork.Scout()));
            Assert.Equal(Skill.Scouting, SkillTable.SkillFor(ItemCatalog.Get(ItemType.ScoutingPrimer).Manual.Work));
            Assert.Equal(Calling.Scout, CallingTable.For(Skill.Scouting, Technique.KeenEye));
            Assert.Equal(Calling.Pathfinder, CallingTable.For(Skill.Scouting, Technique.Trailblazer));
            Assert.Equal(PartyRole.Scout, CallingTable.RoleOf(Calling.Scout));
            Assert.Equal(PartyRole.Scout, CallingTable.RoleOf(Calling.Pathfinder));

            using var sim = Outpost();
            var crawler = sim.Host.CrawlerStates.First(c => !c.IsDrifter);
            var skills = crawler.Skills;
            SkillRules.RaiseAtLeast(ref skills, Skill.Scouting, 6);
            crawler.Skills = skills;
            var traits = crawler.Traits;
            traits.SetTechnique(Skill.Scouting, SkillBand.Apprentice, Technique.KeenEye);
            crawler.Traits = traits;

            Assert.Equal(6, CrawlerSkills.Level(crawler, SkillWork.Scout()));
            Assert.True(CrawlerSkills.ScoutSurveyDurationScale(crawler) < 0.75f);

            // While on a Scout expedition, creature sight & hazard damage both scale down
            crawler.Expedition = new Simpiens.Cognition.Contracts.ExpeditionOrder(ExpeditionStage.Work, Floor1Layout.DeepSeamSectorId, default, default, ExpeditionKind.Scout);
            Assert.True(CrawlerSkills.IsActivelyScouting(crawler));
            Assert.True(CrawlerSkills.ScoutSightScale(crawler) < 0.75f);
            Assert.True(CrawlerSkills.ScoutHazardScale(crawler) < 0.9f);
        }

        [Fact]
        public void GuildScoutOrderChartsUnchartedSectorAndPracticesScouting()
        {
            using var sim = Outpost();
            var mgr = (SimulationManager)sim.Simulation;
            var stall = mgr.ActiveStalls[0];
            if (stall.TreasuryGold < 1000u)
            {
                mgr.EconomyLedger.RecordFaucet(1000u - stall.TreasuryGold, "TestGrant");
                mgr.UpdateStall(stall.WithTreasury(1000u));
            }

            var candidates = sim.Host.CrawlerStates.Where(c => !c.IsDrifter && mgr.Businesses.IndexOfOwner(c.AgentId) < 0).Take(3).ToList();
            foreach (var c in candidates) c.Memory.RecordInteraction(WorldRegistry.PlayerEntityId, 100, 100, 0, 0, (uint)sim.Clock.CurrentTick);

            var commands = Commands(sim);
            foreach (var c in candidates)
                commands.QueueInfluence(InfluenceEvent.CreateRecruit("Test", c.AgentId, GuildRules.AskingWage(c, mgr.Economy.Guild)));
            sim.Step(2);

            // 3-member party must be refused for Scout order (max 2)
            Span<EntityId> trio = stackalloc EntityId[] { candidates[0].AgentId, candidates[1].AgentId, candidates[2].AgentId };
            commands.QueueInfluence(InfluenceEvent.CreateFormParty("Test", new FormPartyCommand(1, trio)));
            sim.Step(1);
            var scoutCmd = new DispatchExpeditionCommand(1, Floor1Layout.DeepSeamSectorId, 1, RetreatRule.Steady, kind: ExpeditionKind.Scout);
            Assert.Equal(GuildRules.Check.BadParty, mgr.Guild.CanDispatch(mgr, scoutCmd));

            // 2-member party succeeds, charts Deep Seam + its Beetle Hollow lair, and practises Scouting
            Span<EntityId> duo = stackalloc EntityId[] { candidates[0].AgentId, candidates[1].AgentId };
            commands.QueueInfluence(InfluenceEvent.CreateFormParty("Test", new FormPartyCommand(1, duo)));
            sim.Step(1);
            Assert.False(((IGuildHost)mgr).IsSectorCharted(Floor1Layout.DeepSeamSectorId));
            Assert.Equal(GuildRules.Check.Ok, mgr.Guild.Dispatch(mgr, scoutCmd, (uint)sim.Clock.CurrentTick));

            int xpBefore = candidates[0].Skills.Experience(Skill.Scouting);
            var home = mgr.ActiveStalls[0].Position;
            var deepSeam = Floor1Layout.Definition.Sectors.First(s => s.Id == Floor1Layout.DeepSeamSectorId);

            // Drive muster -> march -> work -> return deterministically by positioning the pair
            candidates[0].Position = home; candidates[1].Position = home;
            sim.Step(2);
            Assert.Equal(ExpeditionStage.March, mgr.Guild.Parties[0].Record.Stage);

            candidates[0].Position = deepSeam.TargetPoint; candidates[1].Position = deepSeam.TargetPoint;
            sim.Step(2);
            Assert.Equal(ExpeditionStage.Work, mgr.Guild.Parties[0].Record.Stage);

            for (int t = 0; t < 200 && mgr.Guild.Parties[0].Record.Stage == ExpeditionStage.Work; t++) sim.Step(1);
            Assert.Equal(ExpeditionStage.Return, mgr.Guild.Parties[0].Record.Stage);

            candidates[0].Position = home; candidates[1].Position = home;
            sim.Step(2);
            Assert.False(mgr.Guild.Parties[0].IsOut);
            Assert.True(((IGuildHost)mgr).IsSectorCharted(Floor1Layout.DeepSeamSectorId));
            int beetleLairIdx = mgr.Creatures.Lairs.ToList().FindIndex(l => l.Definition.Key == Floor1Layout.BeetleHollow);
            Assert.True(beetleLairIdx >= 0 && mgr.Creatures.IsCharted(beetleLairIdx));
            Assert.True(candidates[0].Skills.Experience(Skill.Scouting) > xpBefore);
        }

        [Fact]
        public void BreachingFloor2WardenOfTheDeepTriggersRunVictoryAndSavesCleanly()
        {
            using var sim = Outpost();
            BreachFloor1AndDescend(sim);

            var service = sim.Simulation.Creatures;
            var sanctumGuard = service.Lairs.First(l => l.Definition.Key == Floor2Layout.SanctumGuard);
            for (int slot = 0; slot < sanctumGuard.Pack; slot++)
                if (sanctumGuard.MemberIn(slot) != default) service.Slay((ICreatureWorld)sim.Simulation, sanctumGuard.MemberIn(slot), (uint)sim.Clock.CurrentTick);

            var gate = service.Lairs.First(l => l.Definition.GuardsGate);
            Assert.True(service.TryGet(gate.MemberIn(0), out var warden) && warden.Kind == CreatureKind.WardenOfTheDeep);
            warden.Health = 1f;
            var hero = sim.Host.CrawlerStates.First(c => !c.IsDrifter);
            var heroEntity = sim.Registry.GetEntity(hero.AgentId);
            for (int t = 0; t < 200 && (sim.Simulation.WorldFlags & WorldFlags.RunVictory) == 0; t++)
            {
                hero.Position = warden.Position + new Vec2(1.3f, 0f);
                hero.NextSwingAt = 0;
                service.AskSwing(heroEntity, warden.Id);
                sim.Step(1);
            }

            Assert.True((sim.Simulation.WorldFlags & WorldFlags.GateBreached) != 0);
            Assert.True((sim.Simulation.WorldFlags & WorldFlags.RunVictory) != 0);
            Assert.Equal(2, sim.Simulation.RunStats.FloorsCleared);
            Assert.True(sim.Simulation.RunStats.VictoryTick > 0u);

            var events = new List<ChronicleEvent>();
            sim.Chronicle.GetAllRecentEvents(events, 512);
            Assert.Contains(events, e => e.EventType == ChronicleEventType.FloorVictory);

            // Format-20 save preview & restore preserve RunVictory on Floor 2
            byte[] encoded = SaveFile.Encode(sim.Host.Capture());
            Assert.True(SaveFile.TryReadPreview(encoded, out var preview, out string err), err);
            Assert.Equal(2, preview.FloorIndex);
            Assert.True(preview.RunVictory);

            using var restored = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            restored.Respawn(OutpostSession.SessionId);
            Assert.True(SaveFile.TryDecode(encoded, out var decoded, out string decErr), decErr);
            Assert.True(restored.Host.TryRestore(decoded, out string resErr), resErr);
            Assert.True((restored.Simulation.WorldFlags & WorldFlags.RunVictory) != 0);
            Assert.Equal(2, restored.Host.CurrentFloorIndex);
        }
    }
}
