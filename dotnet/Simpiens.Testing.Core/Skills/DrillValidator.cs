using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Planning;
using Simpiens.Core.Session.Layouts;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Guild;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.Workshops;
using Simpiens.Simulation.World;
using Simpiens.Testing.Environment;

namespace Simpiens.Testing.Skills
{
    /// <summary>
    /// The drill yard and its training dummies (Epic 11, S3.4, Q10, D10; Epic PLACES plan 4, Y.1–Y.2, D8): the yard (200g)
    /// and three training dummies (50g each) on Floor 1's guildhall, built into the Construction sink, with no artisan and no
    /// recipes; a guild member drills at a free built dummy, one crawler a dummy; a game hour's drill practises the fight work
    /// of what it wields, 30 at source Yard, times its passion, to 5. Runs as a test (ValidatorTests).
    /// </summary>
    public class DrillValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[DrillValidator] Beginning drill yard and dummy validation...");
            ValidateTheDummiesAreStations();
            ValidateWhoWouldDrill();
            ValidateAnHoursDrill();
            TestLog.Log("<color=green>[DrillValidator] ALL 3 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private static void ValidateTheDummiesAreStations()
        {
            var (sim, ledger) = Outpost(300);
            int yard = sim.Workshops.IndexOf(StationKind.DrillYard);
            int d0 = FirstDummy(sim.Workshops);
            Assert(yard >= 0 && Floor1Layout.Definition.Stations[yard].Key == Floor1Layout.DrillYard, "Floor 1's guildhall holds a drill yard's place.");
            Assert(d0 >= 0 && Floor1Layout.Definition.Stations[d0].Key == Floor1Layout.YardDummy(0), "And its first training dummy.");
            for (int i = 0; i < Floor1Layout.YardDummies.Count; i++)
            {
                int di = sim.Workshops.IndexOf(Floor1Layout.YardDummy(i));
                Assert(di >= 0 && sim.Workshops[di].Kind == StationKind.TrainingDummy, $"Dummy {i} stands in Floor 1's stations.");
                Assert(Floor1Layout.Definition.FindSector(Floor1Layout.Definition.Stations[di].Position).Id == Floor1Layout.GuildhallSectorId, $"Dummy {i} in the guildhall.");
            }
            Assert(Floor1Layout.Definition.TryGetVenue(Floor1Layout.YardVenue, out var venue) && venue.Seats.Count == Floor1Layout.YardDummies.Count, "The yard's venue seats are its dummies.");
            for (int i = 0; i < Floor1Layout.YardDummies.Count; i++) Assert(venue.Seats[i] == Floor1Layout.YardDummies[i], $"Seat {i} at dummy {i}.");

            Assert(sim.Economy.Workshops.CostOf(StationKind.DrillYard) == 200 && sim.Economy.Workshops.CostOf(StationKind.TrainingDummy) == 50
                && sim.Economy.Workshops.CostOf(StationKind.Forge) == 300, "A dummy costs 50g, the yard 200g, the forge 300g.");
            Assert(sim.Workshops.Build(sim, d0, 0) == WorkshopRules.Check.Ok && sim.ActiveStalls[0].TreasuryGold == 250, "A dummy built for 50g.");
            Assert(sim.Workshops.Build(sim, yard, 0) == WorkshopRules.Check.Ok && sim.ActiveStalls[0].TreasuryGold == 50, "The yard built for 200g.");
            Assert(ledger.GetSinkTotal(WorkshopService.ConstructionSinkName) == 250, "Paid into the Construction sink.");
            Assert((sim.Workshops.BuiltMask & (1UL << d0)) != 0 && (sim.Workshops.BuiltMask & (1UL << yard)) != 0, "The built mask holds both, for the snapshot.");

            var crawler = HeadlessEntities.Crawler(new WorldRegistry(), sim, null, Vec2.Zero, id: EntityId.Generate()).Agent;
            Assert(WorkshopRules.CheckHire(sim.Workshops, sim.Guild, crawler, d0, 5, 0, sim.Economy.Workshops, sim.Economy.Guild) == WorkshopRules.Check.NoArtisanHere,
                "A dummy takes no artisan.");
            Assert(WorkshopRules.CheckOrder(sim.Workshops, d0, ItemType.IronBlade, 1) == WorkshopRules.Check.NotThisStationsRecipe, "And makes nothing.");
            Assert(WorkshopRules.Describe(WorkshopRules.Check.CannotPay, sim.Workshops, d0, sim.Economy.Workshops) == "The stall can't pay the 50g to build the dummy.", "Its refusal names its own 50g cost.");
            Assert(WorkshopRules.Describe(WorkshopRules.Check.CannotPay, sim.Workshops, yard, sim.Economy.Workshops) == "The stall can't pay the 200g to build the drill yard.", "The yard's names 200g.");
            TestLog.Log("[PASS] Test 1: the dummies and drill yard are stations in the guildhall, built for 50g and 200g, with no artisan and no recipe.");
        }

        private static void ValidateWhoWouldDrill()
        {
            var map = Floor1Layout.Definition;
            int yard = -1, d0 = -1, d1 = -1;
            for (int i = 0; i < map.Stations.Count; i++)
            {
                if (map.Stations[i].Kind == StationKind.DrillYard) yard = i;
                else if (map.Stations[i].Kind == StationKind.TrainingDummy) { if (d0 < 0) d0 = i; else if (d1 < 0) d1 = i; }
            }
            var yardOnly = Snapshot(map, 1UL << yard);
            Assert(!Drill.WouldDrill(Context(yardOnly)) && !Drill.TryFindDummy(Context(yardOnly), out _, out _, out _),
                "Not with only the drill yard built: drilling needs a built dummy.");

            var oneBuilt = Snapshot(map, 1UL << d0);
            Assert(Drill.WouldDrill(Context(oneBuilt)), "A member, fed and rested, with a dummy standing, would drill.");
            Assert(Drill.TryFindDummy(Context(oneBuilt), out int found, out var at, out _) && found == d0 && at == map.Stations[d0].Position, "It finds the free built dummy.");

            // Two built dummies: a taken dummy is passed over; both taken -> nobody can drill; both free -> nearest wins
            var twoBuilt = Snapshot(map, (1UL << d0) | (1UL << d1));
            twoBuilt.SetOccupiedStations(1UL << d0);
            Assert(Drill.TryFindDummy(Context(twoBuilt), out int second, out var atSecond, out _) && second == d1 && atSecond == map.Stations[d1].Position,
                "A taken dummy is passed over for a free one.");
            twoBuilt.SetOccupiedStations((1UL << d0) | (1UL << d1));
            Assert(!Drill.TryFindDummy(Context(twoBuilt), out _, out _, out _) && !Drill.WouldDrill(Context(twoBuilt)),
                "With every built dummy taken, nobody drills.");

            twoBuilt.SetOccupiedStations(0);
            var nearSecond = new AgentContext(EntityId.Generate(), map.Stations[d1].Position, new AgentNeeds(20f, 90f, 100f), 0f, twoBuilt, null, 100,
                inventory: new Simpiens.Cognition.Inventory.AgentInventory(), guildGroupId: 1);
            Assert(Drill.TryFindDummy(nearSecond, out int nearest, out _, out _) && nearest == d1, "When two built dummies are free, the nearest is chosen.");

            var unbuilt = Snapshot(map, 0);
            Assert(!Drill.WouldDrill(Context(unbuilt)), "Not with no dummy built.");
            Assert(!Drill.WouldDrill(Context(oneBuilt, guild: 0)), "Not a resident outside the guild.");
            Assert(!Drill.WouldDrill(Context(oneBuilt, hunger: 60f)) && !Drill.WouldDrill(Context(oneBuilt, energy: 40f)), "Not hungry or tired: needs come first.");
            Assert(!Drill.WouldDrill(Context(oneBuilt, expedition: new ExpeditionOrder(ExpeditionStage.Muster, 1, default, Vec2.Zero))), "Not on an expedition: orders come first.");
            Assert(!Drill.WouldDrill(Context(oneBuilt, station: new StationOrder(0, Vec2.Zero, 1f))), "Not on a shift.");
            var veteran = default(SkillSet);
            veteran.Set(Skill.Melee, SkillRules.YardCeiling);
            Assert(!Drill.WouldDrill(Context(oneBuilt, skills: veteran)), "Not at the yard's ceiling: it teaches to 5.");
            var archer = new Simpiens.Cognition.Inventory.AgentInventory();
            archer.TryEquip(new ItemInstance(ItemType.Sling, 1, 12, durability: 100));
            Assert(Drill.WorkOf(archer).Equals(SkillWork.Fight(ranged: true)) && Drill.WorkOf(new Simpiens.Cognition.Inventory.AgentInventory()).Equals(SkillWork.Fight(ranged: false)),
                "A sling drills shooting; the unarmed drill blows.");
            TestLog.Log("[PASS] Test 2: a guild member drills at a free dummy, passes over a taken one, never over orders or needs.");
        }

        private static void ValidateAnHoursDrill()
        {
            var registry = new WorldRegistry();
            var sectors = new SectorRegistry();
            sectors.Load(Floor1Layout.Definition); // the map, and its stations, are the sectors' (as a respawn loads them)
            var sim = new SimulationManager(registry, null, sectors: sectors);
            sim.SetEconomy(EconomyTuning.Default);
            int d0 = FirstDummy(sim.Workshops);
            int d1 = d0 + 1;
            var at0 = Floor1Layout.Definition.Stations[d0].Position;
            var at1 = Floor1Layout.Definition.Stations[d1].Position;
            var told = new List<(AgentState Who, Skill Skill, int Experience, PracticeSource Source)>();
            sim.Practised += (who, skill, experience, source) => told.Add((who, skill, experience, source));

            // One crawler holds d0 while drilling; a second trying d0 fails (TargetMissing), while one on d1 runs concurrently
            var first = Member(registry, sim, at0, Passion.None, 0);
            var rival = Member(registry, sim, at0, Passion.None, 0);
            var second = Member(registry, sim, at1, Passion.None, 0);

            var s0 = new ActiveIntentState { Intent = new DrillIntent(first.Node.Id, d0, null), CurrentWaypointIndex = 0, LastSampledPosition = first.Node.Position };
            var sRival = new ActiveIntentState { Intent = new DrillIntent(rival.Node.Id, d0, null), CurrentWaypointIndex = 0, LastSampledPosition = rival.Node.Position };
            var s1 = new ActiveIntentState { Intent = new DrillIntent(second.Node.Id, d1, null), CurrentWaypointIndex = 0, LastSampledPosition = second.Node.Position };

            Assert(sim.ExecuteIntent(first.Node, s0) == IntentResult.InProgress, "First crawler starts drilling at dummy 0.");
            Assert(sim.TryGetDrillHolder(d0, out var holder) && holder == first.Node.Id && (sim.OccupiedDrillMask & (1UL << d0)) != 0, "Dummy 0 is held while it drills.");
            Assert(sim.ExecuteIntent(rival.Node, sRival) == IntentResult.TargetMissing, "A second crawler cannot claim the same dummy while held.");
            Assert(sim.ExecuteIntent(second.Node, s1) == IntentResult.InProgress, "A second crawler can drill at dummy 1 concurrently.");
            Assert(sim.TryGetDrillHolder(d1, out var secondHolder) && secondHolder == second.Node.Id, "Dummy 1 is held by the second crawler.");

            Assert(sim.RunToCompletion(first.Node, s0, DayClock.TicksPerHour + 5) == IntentResult.Success, "First crawler's hour ends.");
            Assert(sim.RunToCompletion(second.Node, s1, DayClock.TicksPerHour + 5) == IntentResult.Success, "Second crawler's hour ends.");
            Assert(!sim.TryGetDrillHolder(d0, out _) && !sim.TryGetDrillHolder(d1, out _), "Dummies are freed once their hour ends.");

            // Once freed, another crawler can drill at d0; burning passion gets double XP, level 5 gets none
            var burning = Member(registry, sim, at0, Passion.Burning, 0);
            var near = Member(registry, sim, at0, Passion.Burning, 5);
            foreach (var m in new[] { burning, near })
            {
                var state = new ActiveIntentState { Intent = new DrillIntent(m.Node.Id, d0, null), CurrentWaypointIndex = 0, LastSampledPosition = m.Node.Position };
                Assert(sim.RunToCompletion(m.Node, state, DayClock.TicksPerHour + 5) == IntentResult.Success, "A game hour's drill ends.");
            }
            Assert(first.Agent.Skills.Experience(Skill.Melee) == SkillRules.YardExperiencePerHour, $"An hour's drill: 30 at melee ({first.Agent.Skills.Experience(Skill.Melee)}).");
            Assert(told.TrueForAll(t => t.Source.Kind == PracticeKind.Yard && t.Source.Ceiling == SkillRules.YardCeiling), "Told at source Yard, to 5.");
            Assert(told.FindAll(t => t.Who == first.Agent).Count == SkillRules.YardLotsPerHour, "In six lots.");
            Assert(burning.Agent.Skills.Experience(Skill.Melee) == 2 * SkillRules.YardExperiencePerHour, "Burning for melee, twice that.");
            Assert(near.Agent.Skills.Experience(Skill.Melee) == SkillRules.ExperienceFor(SkillRules.YardCeiling), "At 5, the yard teaches nothing more.");
            Assert(first.Agent.LastDrilledAt == sim.CurrentTick && first.Agent.VisualState == Simpiens.Entities.AgentVisualState.Idle, "It marks when it drilled, and stands down.");
            TestLog.Log("[PASS] Test 3: one crawler a dummy; a game hour's drill practises the work of what it wields, 30 at source Yard, times its passion, to 5.");
        }

        private static int FirstDummy(WorkshopService workshops) => workshops.IndexOf(StationKind.TrainingDummy);

        private static (SimulationManager, EconomyLedger) Outpost(uint treasury)
        {
            var world = new WorldRegistry();
            var ledger = new EconomyLedger();
            var sectors = new SectorRegistry();
            sectors.Load(Floor1Layout.Definition);
            var sim = new SimulationManager(world, null, sectors: sectors, economyLedger: ledger);
            sim.SetEconomy(EconomyTuning.Default);
            sim.RegisterTradeStall(TestStalls.Stall(EntityId.Generate(), Vec2.Zero, treasuryGold: treasury));
            ledger.RecordFaucet(treasury, "InitialSeed");
            return (sim, ledger);
        }

        private static SharedWorldSnapshot Snapshot(MapDefinition map, ulong built)
        {
            var snapshot = new SharedWorldSnapshot(8, 8, 8f, 4, null);
            snapshot.SetMap(map);
            snapshot.SetBuiltStations(built);
            return snapshot;
        }

        private static AgentContext Context(SharedWorldSnapshot snapshot, byte guild = 1, float hunger = 20f, float energy = 90f, ExpeditionOrder expedition = default,
            StationOrder station = default, SkillSet skills = default)
            => new AgentContext(EntityId.Generate(), Vec2.Zero, new AgentNeeds(hunger, energy, 100f), 0f, snapshot, null, 100,
                inventory: new Simpiens.Cognition.Inventory.AgentInventory(), expedition: expedition, station: station, skills: skills, guildGroupId: guild);

        private static (WorldEntity Node, AgentState Agent) Member(WorldRegistry registry, SimulationManager sim, Vec2 at, Passion passion, int level)
        {
            var crawler = HeadlessEntities.Crawler(registry, sim, null, at, id: EntityId.Generate());
            var skills = default(SkillSet);
            skills.Set(Skill.Melee, level);
            crawler.Agent.Skills = skills;
            var traits = default(CrawlerTraits);
            traits.SetPassion(Skill.Melee, passion);
            crawler.Agent.Traits = traits;
            return (crawler.Node, crawler.Agent);
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[DrillValidator] FAILED: " + message);
        }
    }
}
