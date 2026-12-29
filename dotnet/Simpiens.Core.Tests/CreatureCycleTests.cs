using System;
using System.Collections.Generic;
using System.Linq;
using Simpiens.Cognition;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Hosting;
using Simpiens.Simulation;
using Simpiens.Simulation.Combat;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.World;
using Simpiens.Testing.Environment;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Epic LIFE-3 Plan 2 (L8.1, Q5, A1): Dragon's Dogma-style creature day/night cycles and active nocturnal hunting.
    /// Verifies off-cycle sight/rest/roam reduction, provocation while tucked in, expanded night sight/leash, active stalking
    /// strictly outside safe hub sectors, live Floor 1 day/night contrast, and format-18 save/load byte identity.
    /// </summary>
    public class CreatureCycleTests
    {
        private sealed class FakeWorld : ICreatureWorld
        {
            public readonly List<WorldEntity> List = new List<WorldEntity>();
            public SharedWorldSnapshot Snapshot => null;
            public IReadOnlyList<WorldEntity> Entities => List;
            public void AddCreature(WorldEntity entity) => List.Add(entity);
            public void RemoveCreature(EntityId id) => List.RemoveAll(e => e.Id == id);
            public void Strike(WorldEntity crawler, EntityId attacker, in SwingOutcome outcome, uint tick) { }
            public void CreatureSlain(EntityId slayer, CreatureState creature, ReadOnlySpan<Simpiens.Simulation.Economy.ItemInstance> drops, uint tick) { }
            public void CreatureHit(EntityId crawler, CreatureState creature, float damage) { }
            public void Practise(AgentState agent, in Simpiens.Simulation.Skills.SkillWork work, int experience, in Simpiens.Simulation.Skills.PracticeSource source) { }
        }

        private static WorldEntity MakeCrawler(Vec2 pos, uint idSeed = 100u)
        {
            var id = new EntityId(idSeed, 1u, 1u, 1u);
            var agent = new AgentState(id) { Position = pos, Health = 100f };
            return new WorldEntity(id, EntityType.Pawn, pos, 0.35f, 2f, name: "Tester", agent: agent);
        }

        [Fact]
        public void OffCycleSightShrinksAndNightSightExpands()
        {
            // Open arena with a single nocturnal BurrowRat lair (base sight 5, base leash 6)
            var b = new MapDefinitionBuilder("CycleArena", new RectF(-20f, -20f, 40f, 40f));
            b.Sector(1, "Wild", "Wild", new RectF(-20f, -20f, 40f, 40f));
            b.Lair("lair.rat", CreatureKind.BurrowRat, Vec2.Zero);
            var map = b.Build();

            // Daytime (12:00): rat sight shrinks to 5 * 0.55 = 2.75. Crawler at 4.0 goes unnoticed!
            uint noonTick = (uint)DayClock.Hours(6); // day starts at 06:00 -> +6h = 12:00
            Assert.Equal(12, DayClock.HourOfDay(noonTick));
            var dayWorld = new FakeWorld();
            var dayService = new CreatureService().Follow(map);
            dayService.Populate(dayWorld, 42UL);
            var dayRat = dayService.Creatures[0];
            dayRat.Position = Vec2.Zero;
            dayRat.RestUntil = noonTick + 5000u;
            dayWorld.List.Add(MakeCrawler(new Vec2(4.0f, 0f)));
            dayService.Tick(dayWorld, noonTick);
            Assert.Equal(CreatureMode.Rest, dayRat.Mode);

            // Nighttime (23:00): rat sight expands to 5 * 1.35 = 6.75 and leash to 6 * 1.5 = 9.0. Crawler at 6.0 IS noticed!
            uint nightTick = (uint)DayClock.Hours(17); // 06:00 + 17h = 23:00
            Assert.Equal(23, DayClock.HourOfDay(nightTick));
            var nightWorld = new FakeWorld();
            var nightService = new CreatureService().Follow(map);
            nightService.Populate(nightWorld, 42UL);
            var nightRat = nightService.Creatures[0];
            nightRat.Position = Vec2.Zero;
            nightRat.RestUntil = nightTick + 5000u;
            nightWorld.List.Add(MakeCrawler(new Vec2(6.0f, 0f)));
            nightService.Tick(nightWorld, nightTick);
            Assert.Equal(CreatureMode.Chase, nightRat.Mode);
        }

        [Fact]
        public void DiurnalBeetleActiveByDayAndTuckedInAtNight()
        {
            // Diurnal StoneBeetle (base sight 4, base leash 6)
            var b = new MapDefinitionBuilder("BeetleArena", new RectF(-20f, -20f, 40f, 40f));
            b.Sector(1, "Wild", "Wild", new RectF(-20f, -20f, 40f, 40f));
            b.Lair("lair.beetle", CreatureKind.StoneBeetle, Vec2.Zero);
            var map = b.Build();

            // At 12:00 (active diurnal), sight = 4.0 -> sees crawler at 3.5
            uint noonTick = (uint)DayClock.Hours(6);
            var dayWorld = new FakeWorld();
            var dayService = new CreatureService().Follow(map);
            dayService.Populate(dayWorld, 77UL);
            var dayBeetle = dayService.Creatures[0];
            dayBeetle.Position = Vec2.Zero;
            dayBeetle.RestUntil = noonTick + 5000u;
            dayWorld.List.Add(MakeCrawler(new Vec2(3.5f, 0f)));
            dayService.Tick(dayWorld, noonTick);
            Assert.Equal(CreatureMode.Chase, dayBeetle.Mode);

            // At 23:00 (off-cycle diurnal), sight = 4 * 0.55 = 2.2 -> ignores crawler at 3.5
            uint nightTick = (uint)DayClock.Hours(17);
            var nightWorld = new FakeWorld();
            var nightService = new CreatureService().Follow(map);
            nightService.Populate(nightWorld, 77UL);
            var nightBeetle = nightService.Creatures[0];
            nightBeetle.Position = Vec2.Zero;
            nightBeetle.RestUntil = nightTick + 5000u;
            nightWorld.List.Add(MakeCrawler(new Vec2(3.5f, 0f)));
            nightService.Tick(nightWorld, nightTick);
            Assert.Equal(CreatureMode.Rest, nightBeetle.Mode);
        }

        [Fact]
        public void OffCycleCreatureStillRetaliatesWhenProvoked()
        {
            var b = new MapDefinitionBuilder("ProvokeArena", new RectF(-20f, -20f, 40f, 40f));
            b.Sector(1, "Wild", "Wild", new RectF(-20f, -20f, 40f, 40f));
            b.Lair("lair.rat", CreatureKind.BurrowRat, Vec2.Zero);
            var map = b.Build();

            uint noonTick = (uint)DayClock.Hours(6);
            var world = new FakeWorld();
            var service = new CreatureService().Follow(map);
            service.Populate(world, 42UL);
            var rat = service.Creatures[0];
            rat.Position = Vec2.Zero;
            rat.RestUntil = noonTick + 5000u;
            var crawler = MakeCrawler(new Vec2(0.7f, 0f)); // in melee reach
            world.List.Add(crawler);
            service.AskSwing(crawler, rat.Id);
            service.Tick(world, noonTick);
            Assert.Equal(CreatureMode.Chase, rat.Mode);
            Assert.Equal(crawler.Id, rat.Target);
        }

        [Fact]
        public void NightHunterActivelyProwlsOutsideHubAndNeverEntersSafeHub()
        {
            // Two adjacent sectors: safe Hub (x: -10..0, has Stall) and Wild (x: 0..20, has CaveSpinner lair at x=2)
            var b = new MapDefinitionBuilder("BorderArena", new RectF(-10f, -10f, 30f, 20f));
            b.Sector(1, "Hub", "Safe hub", new RectF(-10f, -10f, 10f, 20f));
            b.Sector(2, "Wild", "Outer wild", new RectF(0f, -10f, 20f, 20f));
            b.Poi("hub.stall", PoiKind.Stall, new Vec2(-5f, 0f), 2f);
            b.Lair("lair.spinner", CreatureKind.CaveSpinner, new Vec2(2f, 0f));
            var map = b.Build();

            uint nightTick = (uint)DayClock.Hours(17); // 23:00
            var world = new FakeWorld();
            var service = new CreatureService().Follow(map);
            service.Populate(world, 99UL);
            Assert.True(service.IsSafeHub(new Vec2(-2f, 0f)));
            Assert.False(service.IsSafeHub(new Vec2(9.5f, 0f)));

            var spinner = service.Creatures[0];
            spinner.Position = new Vec2(2f, 0f);
            spinner.RestUntil = nightTick; // ready to choose prowl/roam right now

            // Place a crawler inside the safe hub (distance 4, well within night sight 8.1) -> MUST BE IGNORED!
            var safeCrawler = MakeCrawler(new Vec2(-2f, 0f), idSeed: 101u);
            world.List.Add(safeCrawler);
            service.Tick(world, nightTick);
            Assert.NotEqual(CreatureMode.Chase, spinner.Mode);
            Assert.NotEqual(safeCrawler.Id, spinner.Target);

            // Now place a crawler in Wild at x=10.5 (distance 8.5 from heart at x=2: past night sight 8.1, inside expanded night leash 9.0!)
            spinner.Mode = CreatureMode.Rest;
            spinner.Position = new Vec2(2f, 0f);
            spinner.RestUntil = nightTick + 1u;
            var wildCrawler = MakeCrawler(new Vec2(10.5f, 0f), idSeed: 102u);
            world.List.Add(wildCrawler);
            service.Tick(world, nightTick + 1u);
            Assert.Equal(CreatureMode.Roam, spinner.Mode);
            Assert.True(Vec2.Distance(spinner.Goal, wildCrawler.Position) < 0.01f,
                $"Night-hunting CaveSpinner should prowl toward wild crawler ({wildCrawler.Position}), not {spinner.Goal}.");
        }

        [Fact]
        public void CreaturesKeepTheirHours()
        {
            // Live DoD on Floor 1 across a full 24h day (10,080 ticks): nocturnal vs diurnal activity separation,
            // zero safe-hub intrusions, and byte-identical format-18 save/load mid-night.
            using var sim = LocalSimulation.Create(424242UL);
            sim.Respawn(OutpostSession.SessionId);
            var map = sim.Host.Current.Map;
            var creatures = sim.Simulation.Creatures;

            // Confirm Floor 1 safe hub sectors are protected
            Assert.True(creatures.IsSafeHub(new Vec2(0f, 0f)), "Outpost Square is safe hub.");
            Assert.True(creatures.IsSafeHub(new Vec2(5f, 23f)), "Garden is safe hub.");
            Assert.True(creatures.IsSafeHub(new Vec2(2f, -15f)), "Road Gate is safe hub.");
            Assert.True(creatures.IsSafeHub(new Vec2(-3f, -21f)), "Workshop Row is safe hub.");
            Assert.True(creatures.IsSafeHub(new Vec2(12f, -25f)), "Guildhall is safe hub.");
            Assert.False(creatures.IsSafeHub(new Vec2(-15f, 15f)), "Deep Seam is wild.");
            Assert.False(creatures.IsSafeHub(new Vec2(20f, 15f)), "Overgrowth is wild.");

            int nocturnalDayActive = 0, nocturnalDayTotal = 0;
            int nocturnalNightActive = 0, nocturnalNightTotal = 0;
            int diurnalDayActive = 0, diurnalDayTotal = 0;
            int diurnalNightActive = 0, diurnalNightTotal = 0;

            uint fullDay = (uint)DayClock.TicksPerDay;
            uint saveAt = (uint)DayClock.Hours(17); // 23:00 (deep night)
            byte[] savedBytes = null;
            WorldStateSample hashAfterSave = default;

            var watch = new OutpostWatch(sim);
            for (uint t = 1; t <= fullDay; t++)
            {
                watch.Run(1);
                int hour = DayClock.HourOfDay(sim.Clock.CurrentTick);
                bool deepDay = hour >= 9 && hour <= 17;
                bool deepNight = hour >= 22 || hour <= 4;

                foreach (var c in creatures.Creatures)
                {
                    if (!c.IsAlive || c.Definition == null) continue;
                    Assert.False(creatures.IsSafeHub(c.Position),
                        $"Creature {c.Kind} {c.Id} intruded into safe hub at {c.Position} (sector {map.FindSector(c.Position).Name}) at t{sim.Clock.CurrentTick}.");

                    bool active = c.Mode == CreatureMode.Roam || c.Mode == CreatureMode.Chase;
                    if (c.Definition.Cycle == ActivityCycle.Nocturnal)
                    {
                        if (deepDay) { nocturnalDayTotal++; if (active) nocturnalDayActive++; }
                        else if (deepNight) { nocturnalNightTotal++; if (active) nocturnalNightActive++; }
                    }
                    else if (c.Definition.Cycle == ActivityCycle.Diurnal)
                    {
                        if (deepDay) { diurnalDayTotal++; if (active) diurnalDayActive++; }
                        else if (deepNight) { diurnalNightTotal++; if (active) diurnalNightActive++; }
                    }
                }

                if (t == saveAt)
                {
                    var captured = sim.Host.Capture();
                    Assert.Equal(SessionSaveHeader.CurrentFormatVersion, captured.Header.FormatVersion);
                    Assert.True(captured.Header.FormatVersion >= 18);
                    savedBytes = SaveSerializer.Serialize(captured);
                    hashAfterSave = WorldStateHash.Capture(sim.Clock.CurrentTick, sim.Host, sim.Simulation, sim.Sectors, includeWork: false);
                }
            }
            watch.Finish();

            float nocDayShare = (float)nocturnalDayActive / Math.Max(1, nocturnalDayTotal);
            float nocNightShare = (float)nocturnalNightActive / Math.Max(1, nocturnalNightTotal);
            float diuDayShare = (float)diurnalDayActive / Math.Max(1, diurnalDayTotal);
            float diuNightShare = (float)diurnalNightActive / Math.Max(1, diurnalNightTotal);

            Assert.True(nocNightShare > nocDayShare * 3.0f && nocNightShare > 0.08f,
                $"Nocturnal creatures should be far more active at night than day (night={nocNightShare:P1}, day={nocDayShare:P1}).");
            Assert.True(diuDayShare > diuNightShare * 1.5f && diuDayShare > 0.03f,
                $"Diurnal StoneBeetles should be far more active by day than night (day={diuDayShare:P1}, night={diuNightShare:P1}).");

            // Restore the mid-night save into a fresh simulation and confirm byte-for-byte format-18 round-trip
            using var reloaded = LocalSimulation.Create(424242UL);
            reloaded.Respawn(OutpostSession.SessionId);
            Assert.True(reloaded.Host.TryRestore(SaveSerializer.Deserialize<SessionSave>(savedBytes), out string refusal), $"Save refused: {refusal}");
            Assert.Equal(savedBytes, SaveSerializer.Serialize(reloaded.Host.Capture()));
            Assert.Null(hashAfterSave.DescribeDifference(WorldStateHash.Capture(reloaded.Clock.CurrentTick, reloaded.Host, reloaded.Simulation, reloaded.Sectors, includeWork: false)));
        }
    }
}
